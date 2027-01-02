/*
 * Copyright (c) 2010-2027 GraphDefined GmbH <achim.friedland@graphdefined.com>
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

using System.Net;
using System.Net.Sockets;

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Hermod.HTTP;
using org.GraphDefined.Vanaheimr.Ratatoskr;
using org.GraphDefined.Vanaheimr.Ratatoskr.Server;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Tests
{

    /// <summary>
    /// An attempt to connect ends, even when the far end takes the connection and
    /// then never answers the WebSocket handshake.
    /// </summary>
    /// <remarks>
    /// <see cref="NegotiationTimeoutTests"/> has the same silence one step later,
    /// after the handshake. Before it there was no limit at all: the attempt hung,
    /// and as the next one only comes after the one before it has failed, none
    /// came.
    /// </remarks>
    [TestFixture]
    public class ConnectTimeoutTests
    {

        #region (class) SilentEnd

        /// <summary>
        /// Takes every connection, reads what comes, and never says anything.
        /// </summary>
        private sealed class SilentEnd : IDisposable
        {

            private readonly TcpListener  listener   = new (IPAddress.Loopback, 0);
            private          Int32        accepted;
            private          Int32        hungUp;

            public SilentEnd()
            {
                listener.Start();
                _ = AcceptAsync();
            }

            public Int32  Port
                => ((IPEndPoint) listener.LocalEndpoint).Port;

            /// <summary>
            /// How many connections have come in.
            /// </summary>
            public Int32  Accepted
                => Volatile.Read(ref accepted);

            /// <summary>
            /// How many of them the client has let go of again.
            /// </summary>
            public Int32  HungUp
                => Volatile.Read(ref hungUp);

            private async Task AcceptAsync()
            {
                try
                {
                    while (true)
                    {
                        var tcp = await listener.AcceptTcpClientAsync();
                        Interlocked.Increment(ref accepted);
                        _ = ReadAsync(tcp);
                    }
                }
                catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidOperationException)
                {
                    // The test is over.
                }
            }

            private async Task ReadAsync(TcpClient tcp)
            {

                using (tcp)
                {
                    try
                    {
                        var buffer = new Byte[4096];
                        while (await tcp.GetStream().ReadAsync(buffer) > 0) { }
                    }
                    catch (IOException)
                    {
                        // Reset instead of closed: gone is gone.
                    }
                }

                Interlocked.Increment(ref hungUp);

            }

            public void Dispose()
                => listener.Dispose();

        }

        #endregion

        #region (private static) ClientFor(farEnd, ConnectTimeout, Dialled = false, MaxReconnectAttempts = 0)

        private static XMPPClient ClientFor(SilentEnd  farEnd,
                                            TimeSpan   ConnectTimeout,
                                            Boolean    Dialled               = false,
                                            Int32      MaxReconnectAttempts  = 0)

            => new (new XMPPConnection(JID.Parse("alice@chat.invalid"),
                                       "pw",
                                       URL.Parse($"ws://{(Dialled ? "chat.invalid" : "127.0.0.1")}:{farEnd.Port}/xmpp")) {
                        KeepaliveEnabled       = false,
                        MaxReconnectAttempts   = MaxReconnectAttempts,
                        InitialReconnectDelay  = TimeSpan.FromMilliseconds(10),
                        ConnectTimeout         = ConnectTimeout,
                        DialAddress            = Dialled ? IPAddress.Loopback : null
                    });

        #endregion


        #region AServerThatNeverAnswersTheHandshake_IsGivenUp(Dialled)

        /// <summary>
        /// The attempt fails, says at what, and leaves no connection behind.
        /// </summary>
        /// <remarks>
        /// On both ways a connection is made, because the one through a dial
        /// address is made by a handler of our own.
        /// </remarks>
        [Test]
        public async Task AServerThatNeverAnswersTheHandshake_IsGivenUp([Values] Boolean Dialled)
        {

            using var       farEnd  = new SilentEnd();
            await using var client  = ClientFor(farEnd, TimeSpan.FromSeconds(1), Dialled);

            var exception = await Assert.ThrowsAsync<XMPPProtocolException>(
                                async () => await client.ConnectAsync().WaitAsync(TimeSpan.FromSeconds(30)));

            // Before the client is disposed: that would end the connection too.
            var hungUp = await XMPPServer.WaitUntilAsync(() => farEnd.HungUp == farEnd.Accepted,
                                                         TimeSpan.FromSeconds(10));

            Assert.Multiple(() => {

                Assert.That(exception!.Message,  Does.StartWith("Timeout while connecting"));

                Assert.That(exception!.Message,  Does.Contain($":{farEnd.Port}/xmpp"),
                            "The caller is not told who did not answer.");

                Assert.That(hungUp,              Is.True,
                            "The attempt was given up, and its connection was left open.");

                Assert.That(client.State,        Is.EqualTo(ConnectionState.Disconnected));

            });

        }

        #endregion

        #region AfterATimeout_ItIsTriedAgain()

        /// <summary>
        /// What the limit is for: the attempt that hangs does not keep the next
        /// one from being made.
        /// </summary>
        [Test]
        public async Task AfterATimeout_ItIsTriedAgain()
        {

            using var       farEnd  = new SilentEnd();
            await using var client  = ClientFor(farEnd, TimeSpan.FromSeconds(1), MaxReconnectAttempts: 2);

            await Assert.ThrowsAsync<XMPPProtocolException>(
                async () => await client.ConnectAsync().WaitAsync(TimeSpan.FromSeconds(30)));

            Assert.That(farEnd.Accepted, Is.EqualTo(3),
                        "The first attempt and the two it may make after that.");

        }

        #endregion

        #region WhoeverCallsItOff_IsNotToldOfATimeout()

        /// <summary>
        /// The counter-check: the caller's own cancellation stays one, long before
        /// the limit.
        /// </summary>
        [Test]
        public async Task WhoeverCallsItOff_IsNotToldOfATimeout()
        {

            using var       farEnd      = new SilentEnd();
            await using var client      = ClientFor(farEnd, TimeSpan.FromMinutes(5));

            using var       cts         = new CancellationTokenSource();
            var             connecting  = client.ConnectAsync(cts.Token);

            Assert.That(await XMPPServer.WaitUntilAsync(() => farEnd.Accepted == 1, TimeSpan.FromSeconds(20)),
                        Is.True,
                        "The client never came.");

            await cts.CancelAsync();

            await Assert.CatchAsync<OperationCanceledException>(
                async () => await connecting.WaitAsync(TimeSpan.FromSeconds(30)));

        }

        #endregion

    }

}
