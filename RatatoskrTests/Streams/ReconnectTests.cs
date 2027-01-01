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

using System.Diagnostics;

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Ratatoskr.Server;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Tests
{

    /// <summary>
    /// On a reconnect the previous connection has to be taken down completely.
    /// If the old CancellationTokenSource is merely overwritten instead of
    /// cancelled, the receive and keepalive loops carry on running and add up
    /// with every reconnect.
    /// </summary>
    [TestFixture]
    public class ReconnectTests : AXMPPTests
    {

        #region Data

        private static readonly TimeSpan Keepalive = TimeSpan.FromMilliseconds(500);

        #endregion

        #region Helper functions

        /// <summary>
        /// Counts what the keepalive loop actually sends.
        /// </summary>
        /// <remarks>
        /// The loop picks its means according to the situation: if XEP-0198 has
        /// been negotiated it sends an <c>&lt;r/&gt;</c>, otherwise a XEP-0199
        /// ping. These two tests counted nothing but pings until recently - and
        /// when stream management became the default, they counted nothing at
        /// all.
        ///
        /// One test turned red from that, the other <b>green</b>: "no pings are
        /// at most seven pings" holds, and a test that no longer measures
        /// anything does not say so of its own accord. Hence both procedures
        /// here and both tests over both.
        /// </remarks>
        private static Int32 KeepaliveCount(XMPPSession session, Boolean streamManagement)

            => streamManagement
                   ? session.CountReceived("<r xmlns='urn:xmpp:sm:3'/>")
                   : session.CountReceived("urn:xmpp:ping");

        #endregion

        #region Reconnect_EstablishesExactlyOneNewConnection()

        /// <summary>
        /// Every torn connection leads to exactly one new server connection.
        /// </summary>
        [Test]
        public async Task Reconnect_EstablishesExactlyOneNewConnection()
        {

            var client = await ConnectClientAsync(keepalive: Keepalive,
                                                  reconnectDelay: TimeSpan.FromMilliseconds(200));

            Assert.That(client.IsConnected, Is.True);

            const Int32 kills = 3;

            for (var i = 0; i < kills; i++)
            {

                var before = Server.ConnectionCount;
                Server.KillAllSessions();

                await WaitFor(() => Server.ConnectionCount > before && client.IsConnected,
                              $"reconnect {i + 1} of {kills}",
                              TimeSpan.FromSeconds(20));

            }

            Assert.That(Server.ConnectionCount, Is.EqualTo(kills + 1),
                        "The server saw more or fewer connections than expected.");

        }

        #endregion

        #region Reconnect_DoesNotAccumulateKeepaliveLoops()

        /// <summary>
        /// After several reconnects only one keepalive loop may still be
        /// running. With the earlier leak, four loops fired in parallel after
        /// three tears - measured 17 instead of 6 pings in three seconds.
        /// </summary>
        [Test]
        [TestCase(true,  TestName = "Reconnect_DoesNotAccumulateKeepaliveLoops(Stream Management)")]
        [TestCase(false, TestName = "Reconnect_DoesNotAccumulateKeepaliveLoops(Ping)")]
        public async Task Reconnect_DoesNotAccumulateKeepaliveLoops(Boolean streamManagement)
        {

            var client = await ConnectClientAsync(keepalive: Keepalive,
                                                  reconnectDelay: TimeSpan.FromMilliseconds(200),
                                                  streamManagement: streamManagement);

            const Int32 kills = 3;

            for (var i = 0; i < kills; i++)
            {

                var before = Server.ConnectionCount;
                Server.KillAllSessions();

                await WaitFor(() => Server.ConnectionCount > before && client.IsConnected,
                              $"reconnect {i + 1} of {kills}",
                              TimeSpan.FromSeconds(20));

            }

            // Measuring window: count only the current session
            var session = Server.SessionOf(client.FullJid.ToString())!;
            await Task.Delay(300);

            var before2  = KeepaliveCount(session, streamManagement);
            var window   = TimeSpan.FromSeconds(3);

            await Task.Delay(window);

            var counted   = KeepaliveCount(session, streamManagement) - before2;
            var expected  = (Int32) (window.TotalMilliseconds / Keepalive.TotalMilliseconds);
            var limit     = expected + 2;

            Assert.Multiple(() =>
            {

                Assert.That(counted, Is.LessThanOrEqualTo(limit),
                            $"{counted} keepalives in {window.TotalSeconds}s, expected at most {limit}. " +
                            $"That points to {Math.Round((Double) counted / expected, 1)} parallel keepalive loops.");

                // The lower bound is what really gained something: without it
                // this test passes even when no keepalive fires at all - and
                // that is what it was for a while.
                Assert.That(counted, Is.GreaterThan(0),
                            "Not a single keepalive in the measuring window - then this test checks nothing.");

            });

        }

        #endregion

        #region Disconnect_StopsKeepalive()

        /// <summary>
        /// After disconnecting no keepalive may fire any more.
        /// </summary>
        [Test]
        [TestCase(true,  TestName = "Disconnect_StopsKeepalive(Stream Management)")]
        [TestCase(false, TestName = "Disconnect_StopsKeepalive(Ping)")]
        public async Task Disconnect_StopsKeepalive(Boolean streamManagement)
        {

            var client   = await ConnectClientAsync(keepalive: Keepalive,
                                                    streamManagement: streamManagement);
            var session  = Server.SessionOf(client.FullJid.ToString())!;

            await WaitFor(() => KeepaliveCount(session, streamManagement) > 0,
                          "the first keepalive");

            await client.DisconnectAsync();
            await Task.Delay(300);

            var afterDisconnect = KeepaliveCount(session, streamManagement);

            await Task.Delay(TimeSpan.FromSeconds(2));

            Assert.That(KeepaliveCount(session, streamManagement), Is.EqualTo(afterDisconnect),
                        "Further keepalives arrived after disconnecting.");

        }

        #endregion

        #region Disconnect_WithSilentServer_ReturnsWithinCloseTimeout()

        /// <summary>
        /// If the server does not answer the close frame, DisconnectAsync must
        /// still come back promptly - the close handshake is limited to three
        /// seconds, after which the socket is torn down.
        /// </summary>
        [Test]
        public async Task Disconnect_WithSilentServer_ReturnsWithinCloseTimeout()
        {

            Server.CompleteCloseHandshake = false;

            var client = await ConnectClientAsync();
            Assert.That(client.IsConnected, Is.True);

            var sw = Stopwatch.StartNew();
            await client.DisconnectAsync();
            sw.Stop();

            Assert.Multiple(() =>
            {
                Assert.That(sw.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)),
                            $"DisconnectAsync hung for {sw.Elapsed.TotalSeconds:F1}s.");

                // Without a lower bound the test would pass even when the server
                // does not stay silent but tears the connection down - the
                // client then comes back at once and the time limit never took
                // hold. That is exactly how it ran through once while the
                // transport was being rebuilt.
                Assert.That(sw.Elapsed, Is.GreaterThan(TimeSpan.FromSeconds(2)),
                            $"DisconnectAsync came back after {sw.Elapsed.TotalSeconds:F1}s - " +
                            "the time limit of the close handshake cannot have taken hold.");

                Assert.That(client.IsConnected, Is.False);
            });

        }

        #endregion

        #region (helper) ClientWithDelays(...)

        /// <summary>
        /// Connected without stream management: what is asked below is what
        /// becomes of the attempts, and a resumption would answer something
        /// else.
        /// </summary>
        private async Task<XMPPClient> ClientWithDelays(TimeSpan  delay,
                                                        Int32     maxReconnectAttempts,
                                                        Boolean   keepReconnecting)
        {

            var client = await ConnectClientAsync(reconnectDelay:       delay,
                                                  streamManagement:     false,
                                                  maxReconnectAttempts: maxReconnectAttempts);

            client.Connection.MaxReconnectDelay  = delay;
            client.Connection.KeepReconnecting   = keepReconnecting;

            return client;

        }

        #endregion

        #region AnOutageLongerThanTheAttempts_IsSurvivedWhenAskedFor()

        /// <summary>
        /// A server that is away for longer than the attempts last is found
        /// again - when that was asked for, and only then.
        /// </summary>
        [Test]
        public async Task AnOutageLongerThanTheAttempts_IsSurvivedWhenAskedFor([Values] Boolean keepReconnecting)
        {

            const Int32 limit = 2;

            var client  = await ClientWithDelays(TimeSpan.FromMilliseconds(50), limit, keepReconnecting);
            var before  = Server.ConnectionCount;

            // A server that is there and lets nobody in is an outage as well,
            // and one whose attempts can be counted.
            Server.FailBind   = true;
            Server.OfferBind2 = false;
            Server.KillAllSessions();

            if (keepReconnecting)
                await WaitFor(() => Server.ConnectionCount >= before + 3 * limit,
                              "more attempts than the limit allows");

            else
            {

                await WaitFor(() => Server.ConnectionCount == before + limit &&
                                    client.State == ConnectionState.Disconnected,
                              "the attempts to be used up");

                await WaitAgainst(() => Server.ConnectionCount > before + limit,
                                  "an attempt beyond the limit",
                                  TimeSpan.FromSeconds(1));

            }

            Server.FailBind = false;

            if (keepReconnecting)
                await WaitFor(() => client.IsConnected, "the connection after the outage");

            else
                await WaitAgainst(() => client.IsConnected,
                                  "a connection nobody tries for any more",
                                  TimeSpan.FromSeconds(1));

        }

        #endregion

        #region TheFirstConnection_KeepsItsLimit()

        /// <summary>
        /// Trying for ever is for a connection that stood. The first one has a
        /// caller, and the caller gets an answer.
        /// </summary>
        [Test]
        [CancelAfter(20000)]
        public async Task TheFirstConnection_KeepsItsLimit()
        {

            Server.AddAccount("alice");
            Server.FailBind   = true;
            Server.OfferBind2 = false;

            var client = CreateClient(reconnectDelay:       TimeSpan.FromMilliseconds(20),
                                      maxReconnectAttempts: 2);

            client.Connection.KeepReconnecting = true;

            await FailingConnectAsync(client);

            Assert.That(client.State, Is.EqualTo(ConnectionState.Disconnected));

        }

        #endregion

        #region ALoginRefusedForNow_IsTriedAgain()

        /// <summary>
        /// A server that cannot check the password at the moment is asked
        /// again; one that says no is not.
        /// </summary>
        /// <remarks>
        /// RFC 6120, section 6.5.11: "it is advisable for the initiating entity
        /// to try again later". A server that restarts comes back before its
        /// user database does, so this is what the first attempt after an outage
        /// meets - and every refusal used to be the last word.
        /// </remarks>
        [TestCase("temporary-auth-failure", true)]
        [TestCase("account-disabled",       false)]
        public async Task ALoginRefusedForNow_IsTriedAgain(String condition, Boolean triedAgain)
        {

            var client  = await ClientWithDelays(TimeSpan.FromMilliseconds(50), 2, true);
            var before  = Server.ConnectionCount;

            Server.RefuseLoginsWith = condition;
            Server.KillAllSessions();

            if (triedAgain)
                await WaitFor(() => Server.ConnectionCount >= before + 4,
                              "another attempt after a refusal that is only for now");

            else
            {

                await WaitFor(() => Server.ConnectionCount == before + 1 &&
                                    client.State == ConnectionState.Disconnected,
                              "the one attempt that is refused");

                await WaitAgainst(() => Server.ConnectionCount > before + 1,
                                  "an attempt after a refusal that stands",
                                  TimeSpan.FromSeconds(1));

            }

            Server.RefuseLoginsWith = null;

            if (triedAgain)
                await WaitFor(() => client.IsConnected, "the login once the server can check it again");

        }

        #endregion

        #region AFirstLoginRefusedForNow_SaysSoInTheEnd()

        /// <summary>
        /// The first connection tries it as often as any other, and then the
        /// caller learns what the server said, and that it was only for now.
        /// </summary>
        [Test]
        [CancelAfter(20000)]
        public async Task AFirstLoginRefusedForNow_SaysSoInTheEnd()
        {

            Server.AddAccount("alice");
            Server.RefuseLoginsWith = "temporary-auth-failure";

            var client = CreateClient(reconnectDelay:       TimeSpan.FromMilliseconds(20),
                                      maxReconnectAttempts: 2);

            var error  = await Assert.ThrowsAsync<AuthenticationException>(() => client.ConnectAsync());

            Assert.Multiple(() =>
            {
                Assert.That(error!.Message,          Does.Contain("temporary-auth-failure"));
                Assert.That(Server.ConnectionCount,  Is.EqualTo(3));
                Assert.That(client.State,            Is.EqualTo(ConnectionState.Disconnected));
            });

        }

        #endregion

        #region DisconnectingWhileItWaits_CallsTheAttemptOff()

        /// <summary>
        /// Whoever signs out while the next attempt is waiting for its turn is
        /// signed out.
        /// </summary>
        /// <remarks>
        /// The wish was only asked about before the wait. So the attempt took
        /// its turn afterwards, and the account was online again behind the
        /// back of whoever had just taken it off.
        /// </remarks>
        [Test]
        public async Task DisconnectingWhileItWaits_CallsTheAttemptOff()
        {

            var delay   = TimeSpan.FromMilliseconds(700);
            var client  = await ClientWithDelays(delay, 20, true);
            var before  = Server.ConnectionCount;

            Server.KillAllSessions();

            await WaitFor(() => client.State == ConnectionState.Reconnecting,
                          "the client to wait for its next attempt");

            await client.DisconnectAsync();

            Assert.That(client.State, Is.EqualTo(ConnectionState.Disconnected));

            await WaitAgainst(() => Server.ConnectionCount > before || client.State != ConnectionState.Disconnected,
                              "an attempt after signing out",
                              delay * 3);

        }

        #endregion

        #region ConnectingWhileItWaits_DoesNotWait()

        /// <summary>
        /// Connecting by hand while the next attempt is waiting takes its place
        /// rather than running beside it.
        /// </summary>
        [Test]
        public async Task ConnectingWhileItWaits_DoesNotWait()
        {

            var delay   = TimeSpan.FromSeconds(3);
            var client  = await ClientWithDelays(delay, 20, true);
            var before  = Server.ConnectionCount;

            Server.KillAllSessions();

            await WaitFor(() => client.State == ConnectionState.Reconnecting,
                          "the client to wait for its next attempt");

            var sw = Stopwatch.StartNew();
            await client.ConnectAsync();
            sw.Stop();

            Assert.Multiple(() =>
            {
                Assert.That(client.IsConnected, Is.True);
                Assert.That(sw.Elapsed,         Is.LessThan(delay), "It waited for the attempt it was meant to replace.");
            });

            await WaitAgainst(() => Server.ConnectionCount > before + 1 || !client.IsConnected,
                              "the replaced attempt taking its turn after all",
                              delay + TimeSpan.FromSeconds(1));

        }

        #endregion

    }

}
