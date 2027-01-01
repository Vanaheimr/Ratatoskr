/*
 * Copyright (c) 2010-2026 GraphDefined GmbH <achim.friedland@graphdefined.com>
 * This file is part of Ratatoskr <https://www.github.com/Vanaheimr/Ratatoskr>
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

#region Usings

using System.Net.Sockets;

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Ratatoskr.Server;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Tests
{

    /// <summary>
    /// A finished S2S branch leaves no connection open, whoever established it
    /// and however far it had come.
    /// </summary>
    /// <remarks>
    /// The far end considers a connection usable until it is closed, and goes
    /// on sending over it. All of that is lost, and nobody learns of it. For
    /// accepted connections that stand, <see cref="TcpFederationTests"/> has
    /// had a test for long. These are the others: the one that comes in at the
    /// very moment of the shutdown, and the ones we dialled ourselves.
    /// </remarks>
    [TestFixture(TcpTlsMode.None)]
    [TestFixture(TcpTlsMode.StartTls)]
    [TestFixture(TcpTlsMode.Direct)]
    public class TcpServerLinksShutdownTests
    {

        #region Data

        private readonly TcpTlsMode          _mode;
        private readonly InternalErrorGuard  _guard  = new();

        private XMPPServer                   _server = null!;
        private TcpListener                  _peer   = null!;

        public TcpServerLinksShutdownTests(TcpTlsMode mode)
        {
            _mode = mode;
        }

        #endregion

        #region SetUp / TearDown

        [SetUp]
        public void OneServerAndAPeer()
        {

            _guard.Reset();

            _server = _guard.Watched(new XMPPServer("alone.example"));
            _server.Start();

            _peer   = new TcpListener(System.Net.IPAddress.Loopback, 0);
            _peer.Start();

        }

        [TearDown]
        public async Task CleanUp()
        {

            _peer.Dispose();

            await _server.DisposeAsync();

            _guard.AssertClean();

        }

        #endregion

        #region Helper functions

        /// <summary>
        /// Keeps what comes after an await until the test lets it go.
        /// </summary>
        /// <remarks>
        /// Whoever is created under it continues here after every await. That
        /// stretches a window of microseconds to any length, without a switch
        /// for it in the server.
        /// </remarks>
        private sealed class HeldContext : SynchronizationContext
        {

            private readonly List<(SendOrPostCallback, Object?)> _held = [];

            public Int32 Count
            {
                get
                {
                    lock (_held)
                        return _held.Count;
                }
            }

            public override void Post(SendOrPostCallback callback, Object? state)
            {
                lock (_held)
                    _held.Add((callback, state));
            }

            public void Release()
            {

                (SendOrPostCallback, Object?)[] held;

                lock (_held)
                {
                    held = [.. _held];
                    _held.Clear();
                }

                foreach (var (callback, state) in held)
                    ThreadPool.QueueUserWorkItem(_ => callback(state));

            }

        }

        private TcpServerLinks LinksWithPeer(Int32                                                     port,
                                             System.Net.Security.RemoteCertificateValidationCallback?  validator   = null)
        {

            var links = new TcpServerLinks(_server, mode: _mode);

            links.AddPeer("peer.example", "127.0.0.1", port, _mode, validator);

            return links;

        }

        private Int32 PeerPort
            => ((System.Net.IPEndPoint) _peer.LocalEndpoint).Port;

        /// <summary>
        /// Does the far end hang up within five seconds?
        /// </summary>
        private static async Task<Boolean> HangsUpAsync(TcpClient connection)
        {

            var buffer    = new Byte[8192];
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

            try
            {

                while (await connection.GetStream().ReadAsync(buffer, cts.Token) > 0)
                { }

                return true;

            }
            catch (OperationCanceledException)
            {
                return false;
            }
            catch (IOException)
            {
                // Closed the hard way, because something was still unread.
                return true;
            }

        }

        private static async Task CopyAsync(TcpClient          from,
                                            TcpClient          to,
                                            CancellationToken  cancellationToken = default)
        {
            try
            {
                await from.GetStream().CopyToAsync(to.GetStream(), cancellationToken);
            }
            catch (Exception)
            {
                // One of the two is gone. That is what the test waits for.
            }
        }

        private const String Message
            = "<message from='a@alone.example' to='b@peer.example'><body>Hello</body></message>";

        #endregion


        #region AConnectionComingInDuringTheShutdown_IsClosed()

        /// <summary>
        /// Accepted, but not taken in yet, when the shutdown goes through the
        /// open connections.
        /// </summary>
        [Test]
        public async Task AConnectionComingInDuringTheShutdown_IsClosed()
        {

            var held      = new HeldContext();
            var previous  = SynchronizationContext.Current;

            TcpServerLinks links;

            SynchronizationContext.SetSynchronizationContext(held);

            try
            {
                links = new TcpServerLinks(_server, mode: _mode);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            using var peer = new TcpClient();
            await peer.ConnectAsync(System.Net.IPAddress.Loopback, links.Port);

            Assert.That(await XMPPServer.WaitUntilAsync(() => held.Count > 0),
                        Is.True, "The connection was not accepted.");

            await links.DisposeAsync();

            held.Release();

            Assert.That(await HangsUpAsync(peer), Is.True,
                        "The far end still considers the connection open.");

        }

        #endregion

        #region AConnectionWeDialled_IsClosed()

        /// <summary>
        /// An outgoing connection that stands is closed, and not only forgotten.
        /// </summary>
        [Test]
        public async Task AConnectionWeDialled_IsClosed()
        {

            await using var other       = _guard.Watched(new XMPPServer("peer.example"));
            other.Start();

            await using var otherLinks  = new TcpServerLinks(other, mode: _mode);

            // In between, so that the test sees the connection itself: the
            // other server does not say when one ends.
            var links   = LinksWithPeer(PeerPort, other.IsOwnCertificate);
            otherLinks.AddPeer("alone.example", "127.0.0.1", links.Port, _mode, _server.IsOwnCertificate);

            var delivery        = links.DeliverAsync("peer.example", Message);

            using var near      = await _peer.AcceptTcpClientAsync();
            using var far       = new TcpClient();
            await far.ConnectAsync(System.Net.IPAddress.Loopback, otherLinks.Port);

            var hungUp          = CopyAsync(near, far);
            using var silenced  = new CancellationTokenSource();
            var answers         = CopyAsync(far,  near, silenced.Token);

            Assert.That(await delivery,      Is.True,  "The message was not delivered.");

            // From here on the other server is not heard any more. What it says
            // could end the connection as well, and then this test would be
            // content with a shutdown that does not.
            await silenced.CancelAsync();
            await answers;

            Assert.That(hungUp.IsCompleted,  Is.False, "The connection ended too early.");

            await links.DisposeAsync();

            Assert.That(await Task.WhenAny(hungUp, Task.Delay(TimeSpan.FromSeconds(5))),
                        Is.SameAs(hungUp),
                        "The far end still considers the connection open.");

        }

        #endregion

        #region AConnectionStillBeingSetUp_IsClosed_AndHoldsNothingUp()

        /// <summary>
        /// A peer that accepts and then says nothing does not hold up the
        /// shutdown until the time limit of the setup.
        /// </summary>
        [Test]
        public async Task AConnectionStillBeingSetUp_IsClosed_AndHoldsNothingUp()
        {

            var links       = LinksWithPeer(PeerPort);
            var delivery    = links.DeliverAsync("peer.example", Message);

            using var near  = await _peer.AcceptTcpClientAsync();

            // Something of the setup is there, so it has really begun.
            Assert.That(await near.GetStream().ReadAsync(new Byte[1]), Is.EqualTo(1));

            var shutdown    = links.DisposeAsync().AsTask();

            Assert.That(await Task.WhenAny(shutdown, Task.Delay(TimeSpan.FromSeconds(5))),
                        Is.SameAs(shutdown),
                        "The shutdown waits for a peer that says nothing.");

            Assert.That(await HangsUpAsync(near),  Is.True,  "The far end still considers the connection open.");
            Assert.That(await delivery,            Is.False, "Nothing was delivered.");

        }

        #endregion

        #region ASetupGivenUp_ClosesItsConnection()

        /// <summary>
        /// Whoever gives up a setup closes what was dialled for it, without a
        /// shutdown as well.
        /// </summary>
        [Test]
        public async Task ASetupGivenUp_ClosesItsConnection()
        {

            await using var links  = LinksWithPeer(PeerPort);
            using var givingUp     = new CancellationTokenSource();

            var delivery           = links.DeliverAsync("peer.example", Message, givingUp.Token);

            using var near         = await _peer.AcceptTcpClientAsync();
            Assert.That(await near.GetStream().ReadAsync(new Byte[1]), Is.EqualTo(1));

            await givingUp.CancelAsync();

            Assert.That(await delivery,            Is.False, "Nothing was delivered.");
            Assert.That(await HangsUpAsync(near),  Is.True,  "The far end still considers the connection open.");

        }

        #endregion

        #region AfterTheShutdown_NobodyIsDialled()

        /// <summary>
        /// A delivery that comes too late fails, and opens nothing that nobody
        /// would close any more.
        /// </summary>
        [Test]
        public async Task AfterTheShutdown_NobodyIsDialled()
        {

            var links     = LinksWithPeer(PeerPort);

            await links.DisposeAsync();

            var delivery  = links.DeliverAsync("peer.example", Message);

            Assert.That(await Task.WhenAny(delivery, Task.Delay(TimeSpan.FromSeconds(5))),
                        Is.SameAs(delivery),
                        "The delivery waits for an answer.");

            Assert.That(await delivery,   Is.False, "Nothing was delivered.");
            Assert.That(_peer.Pending(),  Is.False, "The peer was dialled.");

        }

        #endregion

        #region ShuttingDownTwice_IsNoMistake()

        [Test]
        public async Task ShuttingDownTwice_IsNoMistake()
        {

            var links = LinksWithPeer(PeerPort);

            await links.DisposeAsync();
            await links.DisposeAsync();

        }

        #endregion

    }

}
