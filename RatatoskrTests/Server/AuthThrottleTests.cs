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

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Ratatoskr;
using org.GraphDefined.Vanaheimr.Ratatoskr.Server;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Tests
{

    /// <summary>
    /// How often a stream may fail at the authentication before it is ended -
    /// and an address, before nothing from it is checked any more.
    /// </summary>
    /// <remarks>
    /// There was no limit at all: a stream could carry
    /// <c>&lt;auth/&gt;</c> after <c>&lt;auth/&gt;</c> for as long as it liked,
    /// so a password could be guessed at the speed of the network over a single
    /// connection. RFC 6120, section 6.4.5 asks for a limited number of retries.
    ///
    /// Counted per stream and per address and not per account on purpose - a
    /// counter on the account is a lock a stranger can turn.
    /// </remarks>
    [TestFixture]
    public class AuthThrottleTests : AXMPPTests
    {

        #region TooManyFailedAttempts_EndTheStream()

        [Test]
        public async Task TooManyFailedAttempts_EndTheStream()
        {

            Server.MaxAuthenticationFailuresPerStream = 3;

            var client = await ConnectClientAsync("alice", maxReconnectAttempts: 0);

            var ended = false;
            client.Connection.OnStateChanged += (timestamp, sender, _, now, ct) => {
                if (now != ConnectionState.Connected)
                    ended = true;

                return Task.CompletedTask;

            };

            // Base64 of "\0alice\0wrong" - a PLAIN attempt that cannot succeed.
            var wrong = Convert.ToBase64String(
                            System.Text.Encoding.UTF8.GetBytes("\0alice\0wrong"));

            for (var i = 0; i < 5 && !ended; i++)
            {

                // The stream is ended while this goes on, so one of these may
                // well meet a socket that is just being closed. That is the
                // very thing waited for below, and no reason to fail here.
                try
                {
                    await client.SendRawAsync(
                        $"<auth xmlns='urn:ietf:params:xml:ns:xmpp-sasl' mechanism='PLAIN'>{wrong}</auth>");
                }
                catch (Exception)
                {
                    break;
                }

                await Task.Delay(100);

            }

            await WaitFor(() => ended, "the stream to be ended after too many failures");

            Assert.That(ended, Is.True);

        }

        #endregion


        #region (helper) The address of the clients, and one attempt from there

        private static readonly IPAddress Guesser   = IPAddress.Parse("192.0.2.1");
        private static readonly IPAddress Neighbour = IPAddress.Parse("192.0.2.2");

        /// <summary>
        /// One login on a connection of its own. Null when it came through,
        /// otherwise the refusal.
        /// </summary>
        /// <remarks>
        /// All connections of a test come from this machine, so the address they
        /// are counted against is laid down here - through the same property an
        /// operator behind a proxy uses.
        /// </remarks>
        private async Task<AuthenticationException?> LogInFromAsync(IPAddress address, String localPart, String password)
        {

            Server.AddressOfClient = _ => address;

            var client = CreateClient(localPart, password: password, maxReconnectAttempts: 0);

            try
            {
                await client.ConnectAsync();
                return null;
            }
            catch (AuthenticationException e)
            {
                return e;
            }

        }

        #endregion

        #region AfterTooManyWrongPasswords_NothingFromThatAddressIsChecked(mechanism, localPart)

        /// <summary>
        /// New connections do not begin at zero: after the limit even the right
        /// password is refused from that address, as a passing condition - and
        /// from every other address it is accepted.
        /// </summary>
        /// <remarks>
        /// With a name that exists and with one that does not, because a limit
        /// that counts only one of them answers the question which of the two it
        /// was.
        /// </remarks>
        [TestCase("SCRAM-SHA-256", "alice")]
        [TestCase("SCRAM-SHA-256", "nobody")]
        [TestCase("PLAIN",         "alice")]
        [TestCase("PLAIN",         "nobody")]
        public async Task AfterTooManyWrongPasswords_NothingFromThatAddressIsChecked(String mechanism, String localPart)
        {

            Server.OfferedSaslMechanisms.Clear();
            Server.OfferedSaslMechanisms.Add(mechanism);
            Server.MaxAuthenticationFailuresPerAddress = 3;
            Server.AddAccount("alice");

            for (var i = 0; i < 3; i++)
            {

                var refused = await LogInFromAsync(Guesser, localPart, "wrong");

                Assert.That(refused?.IsTemporary, Is.False, $"Attempt {i + 1} is within the limit and gets the ordinary refusal.");

            }

            var rightPassword  = await LogInFromAsync(Guesser,   "alice", "pw");
            var wrongPassword  = await LogInFromAsync(Guesser,   "alice", "wrong");
            var fromElsewhere  = await LogInFromAsync(Neighbour, "alice", "pw");

            Assert.Multiple(() =>
            {

                Assert.That(rightPassword?.IsTemporary, Is.True,
                            "The right password has to be refused as well, and only for now - otherwise the guessing goes on.");

                Assert.That(wrongPassword?.Message, Is.EqualTo(rightPassword?.Message),
                            "Beyond the limit the answer must not say whether the password was right.");

                Assert.That(fromElsewhere, Is.Null,
                            "Alice was shut out by a stranger.");

            });

        }

        #endregion

        #region ASuccessfulLogin_NeitherCountsNorSetsBack()

        /// <summary>
        /// Right passwords cost nothing, and they buy nothing either.
        /// </summary>
        /// <remarks>
        /// If a login that comes through set the count back, one account of
        /// one's own would be enough to go on guessing at all the others.
        /// </remarks>
        [Test]
        public async Task ASuccessfulLogin_NeitherCountsNorSetsBack()
        {

            Server.MaxAuthenticationFailuresPerAddress = 2;
            Server.AddAccount("alice");
            Server.AddAccount("mallory");

            for (var i = 0; i < 3; i++)
                Assert.That(await LogInFromAsync(Guesser, "mallory", "pw"), Is.Null, "A right password was counted.");

            Assert.That((await LogInFromAsync(Guesser, "alice", "wrong"))?.IsTemporary, Is.False);
            Assert.That( await LogInFromAsync(Guesser, "mallory", "pw"),                 Is.Null);
            Assert.That((await LogInFromAsync(Guesser, "alice", "wrong"))?.IsTemporary, Is.False);
            Assert.That((await LogInFromAsync(Guesser, "alice", "wrong"))?.IsTemporary, Is.True,
                        "The login in between set the count back.");

        }

        #endregion

        #region ThisMachineItself_IsNotCounted()

        /// <summary>
        /// Without an address laid down, connections from this machine are
        /// counted against nobody.
        /// </summary>
        /// <remarks>
        /// Behind a reverse proxy on the same host every client looks like that,
        /// and a single guesser would shut all of them out.
        /// </remarks>
        [Test]
        public async Task ThisMachineItself_IsNotCounted()
        {

            Server.MaxAuthenticationFailuresPerAddress = 1;
            Server.AddAccount("alice");

            await FailingConnectAsync(CreateClient("alice", password: "wrong", maxReconnectAttempts: 0));
            await FailingConnectAsync(CreateClient("alice", password: "wrong", maxReconnectAttempts: 0));

            await Assert.DoesNotThrowAsync(() => CreateClient("alice", maxReconnectAttempts: 0).ConnectAsync());

        }

        #endregion


        #region The count itself

        private sealed class Clock : TimeProvider
        {
            public TimeSpan Now { get; set; }
            public override Int64 TimestampFrequency => TimeSpan.TicksPerSecond;
            public override Int64 GetTimestamp()     => Now.Ticks;
        }

        private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

        [Test]
        public void TheWindow_BeginsWithTheFirstFailureAndEnds()
        {

            var clock     = new Clock();
            var throttle  = new AuthenticationThrottle(clock);

            throttle.RecordFailure(Guesser, Window);
            clock.Now = TimeSpan.FromMinutes(4);
            throttle.RecordFailure(Guesser, Window);

            Assert.That(throttle.IsExhausted(Guesser, 2, Window), Is.True);
            Assert.That(throttle.IsExhausted(Guesser, 3, Window), Is.False);

            // Five minutes after the first failure, not after the last.
            clock.Now = Window;
            Assert.That(throttle.IsExhausted(Guesser, 2, Window),   Is.False);
            Assert.That(throttle.RecordFailure(Guesser, Window),    Is.EqualTo(1), "A new window begins at one.");
            Assert.That(throttle.TrackedAddresses,                  Is.EqualTo(1));

            // The new window lasts just as long: what is cleared away on the
            // way is the entry of the old one.
            clock.Now = Window + TimeSpan.FromMinutes(4);
            throttle.RecordFailure(Neighbour, Window);
            Assert.That(throttle.IsExhausted(Guesser, 1, Window),   Is.True);

            clock.Now = Window * 3;
            throttle.RecordFailure(Neighbour, Window);
            Assert.That(throttle.TrackedAddresses,                  Is.EqualTo(1), "What has ended is forgotten.");

        }

        [TestCase("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", true,  TestName = "The same /64 is one address")]
        [TestCase("2001:db8:1:2::1", "2001:db8:1:3::1",      false, TestName = "Two /64 are two addresses")]
        [TestCase("192.0.2.1",       "::ffff:192.0.2.1",     true,  TestName = "A mapped IPv4 address is the IPv4 address")]
        [TestCase("::ffff:192.0.2.1", "::ffff:192.0.2.2",    false, TestName = "Two mapped IPv4 addresses are two")]
        [TestCase("0.0.0.7",         "0:0:0:7::",            false, TestName = "An IPv4 address is no IPv6 prefix")]
        public void WhatCountsAsOneAddress(String one, String other, Boolean same)
        {

            var throttle = new AuthenticationThrottle();

            throttle.RecordFailure(IPAddress.Parse(one), Window);

            Assert.That(throttle.IsExhausted(IPAddress.Parse(other), 1, Window), Is.EqualTo(same));

        }

        [Test]
        public void TheMemory_IsBoundedAndTheOldestGoes()
        {

            var throttle = new AuthenticationThrottle(new Clock());

            static IPAddress Nth(Int32 i) => new ([10, (Byte) (i >> 16), (Byte) (i >> 8), (Byte) i]);

            for (var i = 0; i <= AuthenticationThrottle.MaxTrackedAddresses; i++)
                throttle.RecordFailure(Nth(i), Window);

            Assert.That(throttle.TrackedAddresses,               Is.EqualTo(AuthenticationThrottle.MaxTrackedAddresses));
            Assert.That(throttle.IsExhausted(Nth(0), 1, Window), Is.False, "The oldest had to go.");
            Assert.That(throttle.IsExhausted(Nth(1), 1, Window), Is.True,  "And only that one.");
            Assert.That(throttle.IsExhausted(Nth(AuthenticationThrottle.MaxTrackedAddresses), 1, Window), Is.True);

        }

        #endregion

    }

}
