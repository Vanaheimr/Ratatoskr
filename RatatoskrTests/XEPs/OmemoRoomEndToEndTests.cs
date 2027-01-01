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

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Ratatoskr.Server;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Tests
{

    /// <summary>
    /// OMEMO in a room, from one end to the other - with the room played by
    /// this test.
    /// </summary>
    /// <remarks>
    /// <b>The test server has no room service</b>, so the occupant presences
    /// and the reflected message are written straight into the two clients'
    /// sessions, as <see cref="MultiUserChatWiringTests"/> has done since D116.
    /// That is not a weaker test than one against a real service, for what is
    /// being asked here: a room <i>is</i> a reflector, and everything this lane
    /// gets wrong is on the client side of it. What a real service settles -
    /// whether it writes the real addresses in at all when asked to - is a
    /// question for Prosody and ejabberd, and is asked there.
    ///
    /// Playing the room by hand also buys the one round that could not be had
    /// otherwise: a service that <b>lies</b> about who is behind a nickname.
    /// </remarks>
    [TestFixture]
    public class OmemoRoomEndToEndTests : AXMPPTests
    {

        #region Data

        private JID    RoomJid  => JID.Parse($"chat@conference.{Server.Domain}");
        private JID    AliceJid => JID.Parse($"alice@{Server.Domain}");
        private JID    BobJid   => JID.Parse($"bob@{Server.Domain}");

        #endregion

        #region Helper functions

        /// <summary>
        /// With somewhere to put a file.
        /// </summary>
        protected override XMPPServer CreateServer()
            => new() { OfferFileUploads = true };

        private async Task<XMPPSession> SessionOfAsync(XMPPClient client)
        {

            await WaitFor(() => Server.SessionOf(client.FullJid.ToString()) is not null,
                          "the server session for the client");

            return Server.SessionOf(client.FullJid.ToString())!;

        }

        /// <summary>
        /// The presence a non-anonymous room sends for an occupant - with the
        /// real address in it, which is the whole reason this lane needs
        /// <c>muc#roomconfig_whois = anyone</c>.
        /// </summary>
        private string OccupantPresence(string   nick,
                                        JID      to,
                                        JID?     realJid  = null,
                                        bool     self     = false)

            => $"<presence from='{RoomJid}/{nick}' to='{to}'>" +
                   "<x xmlns='http://jabber.org/protocol/muc#user'>" +
                       $"<item affiliation='none' role='participant'" +
                       (realJid is not null ? $" jid='{realJid}/device'" : "") + "/>" +
                       // 100 is what says the room is non-anonymous, and 110
                       // what says this presence is about the recipient.
                       "<status code='100'/>" +
                       (self ? $"<status code='{MucStatus.Self}'/>" : "") +
                   "</x>" +
               "</presence>";

        /// <summary>
        /// Walks a client into the room with the two others present.
        /// </summary>
        private async Task JoinAsync(XMPPClient   client,
                                     XMPPSession  session,
                                     string       ownNick,
                                     params (string Nick, JID? Real)[] others)
        {

            var joining = client.JoinRoomAsync(RoomJid, ownNick);

            foreach (var (nick, real) in others)
                await session.SendAsync(OccupantPresence(nick, client.FullJid, real));

            await session.SendAsync(OccupantPresence(ownNick, client.FullJid,
                                                     client.BareJid, self: true));

            var outcome = await joining;

            Assert.That(outcome.Joined, Is.True,
                        $"{ownNick} did not get into the room, so nothing below says anything.");

        }

        /// <summary>
        /// The encrypted stanza Alice sent to the room, as the server saw it.
        /// </summary>
        /// <remarks>
        /// Waited for rather than read straight off. Sending returns once the
        /// stanza is on the socket, and the server records it a moment later -
        /// so reading the list at once finds nothing, sometimes.
        /// </remarks>
        private static async Task<string> EncryptedStanzaInAsync(XMPPSession session, string messageId)
        {

            bool There() => session.Received.Any(stanza => stanza.Contains($"id='{messageId}'", StringComparison.Ordinal));

            await WaitFor(There, $"the stanza {messageId} to reach the server");

            return session.Received.First(stanza => stanza.Contains($"id='{messageId}'", StringComparison.Ordinal));

        }

        /// <summary>
        /// The room handing a message on: the same stanza, re-addressed.
        /// </summary>
        /// <remarks>
        /// Which is all a room does with a message - it changes the
        /// <c>from</c> to the occupant address and sends it to everybody. The
        /// <c>to</c> is rewritten as well, because the stanza as sent was
        /// addressed to the room.
        /// </remarks>
        private string Reflected(string stanza, string fromNick, JID to)
        {

            var body = stanza[(stanza.IndexOf('>') + 1)..];

            return $"<message from='{RoomJid}/{fromNick}' to='{to}' type='groupchat' " +
                   $"id='{ExtractId(stanza)}'>{body}";

        }

        private static string ExtractId(string stanza)
        {

            var at = stanza.IndexOf("id='", StringComparison.Ordinal) + 4;

            return stanza[at..stanza.IndexOf('\'', at)];

        }

        private async Task<(XMPPClient Alice, XMPPSession AliceSession,
                            XMPPClient Bob,   XMPPSession BobSession)> TwoInARoomAsync()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            Assert.Multiple(() =>
            {
                Assert.That(alice.EnableOmemoAsync().GetAwaiter().GetResult(), Is.True,
                            "Alice could not switch OMEMO on.");
                Assert.That(bob.EnableOmemoAsync().GetAwaiter().GetResult(), Is.True,
                            "Bob could not switch OMEMO on.");
            });

            var aliceSession = await SessionOfAsync(alice);
            var bobSession   = await SessionOfAsync(bob);

            await JoinAsync(alice, aliceSession, "alice", ("bob",   BobJid));
            await JoinAsync(bob,   bobSession,   "bob",   ("alice", AliceJid));

            return (alice, aliceSession, bob, bobSession);

        }

        #endregion


        #region WhatIsSaidInARoomIsReadOnlyByThePeopleInIt()

        /// <summary>
        /// Alice writes into the room, Bob reads it - and the plaintext stands
        /// on no stanza the server saw.
        /// </summary>
        /// <remarks>
        /// The last assertion is the one without which this round would be
        /// worth nothing: a groupchat message that was never encrypted at all
        /// reaches Bob just as well, and every other assertion here would pass.
        /// </remarks>
        [Test]
        public async Task WhatIsSaidInARoomIsReadOnlyByThePeopleInIt()
        {

            var (alice, aliceSession, bob, bobSession) = await TwoInARoomAsync();

            XMPPMessage?     received  = null;
            OmemoDecrypted?  info      = null;

            bob.OnEncryptedMessage += (timestamp, sender, message, omemo, ct) =>
            {
                received = message;
                info     = omemo;
                return Task.CompletedTask;
            };

            const String secret = "The meeting is at eight, and not where it says.";

            var sent = await alice.SendEncryptedRoomMessageAsync(RoomJid, secret);

            Assert.Multiple(() =>
            {

                Assert.That(sent.Refusal,    Is.Null, "The room refused: " + sent.Refusal);
                Assert.That(sent.Sent,       Is.True);
                Assert.That(sent.Recipients, Is.EqualTo(new[] { BobJid }),
                            "Encrypted to the wrong set of people.");

                Assert.That(sent.Skipped, Is.Empty,
                            "A device was left out: " +
                            String.Join(", ", sent.Skipped.Select(s => $"{s.Jid}/{s.DeviceId}: {s.Reason}")));

            });

            // The room hands it on.
            var stanza = await EncryptedStanzaInAsync(aliceSession, sent.MessageId!);

            await bobSession.SendAsync(Reflected(stanza, "alice", bob.FullJid));

            await WaitFor(() => received is not null, "the decrypted message at Bob");

            Assert.Multiple(() =>
            {

                Assert.That(received!.Body, Is.EqualTo(secret));

                Assert.That(received.Type, Is.EqualTo(MessageType.GroupChat),
                            "A line out of a room arrived as an ordinary chat message.");

                Assert.That(received.From, Is.EqualTo(JID.Parse($"{RoomJid}/alice")),
                            "The message is attributed to a real address. In a room somebody speaks " +
                            "from their place in it, and the room shows that name nowhere else.");

                Assert.That(info!.EnvelopeFrom, Is.EqualTo(AliceJid),
                            "The envelope does not name the sender, so nothing checked who wrote this.");

                Assert.That(info.SenderDeviceId, Is.EqualTo(alice.Omemo!.Identity.DeviceId));

                var everything = Server.Sessions.SelectMany(s => s.Received.Concat(s.Sent)).ToList();

                Assert.That(everything.Any(f => f.Contains(secret, StringComparison.Ordinal)), Is.False,
                            "The plaintext stands in a stanza the server has seen.");

                Assert.That(everything.Any(f => f.Contains("urn:xmpp:omemo:2", StringComparison.Ordinal)), Is.True,
                            "No OMEMO stanza went over the wire at all - then this is checking " +
                            "something else.");

            });

        }

        #endregion

        #region ARoomThatLiesAboutWhoSomebodyIsGetsNothing()

        /// <summary>
        /// <b>The round this lane exists for.</b>
        /// </summary>
        /// <remarks>
        /// In a room the mapping from a nickname to a real address comes from
        /// the service and from nowhere else. So a service that wanted to read
        /// along could put its own account behind a nickname and be encrypted
        /// to - there is no second source to check it against.
        ///
        /// Except inside the encryption. XEP-0420 has the sender write their own
        /// address into the envelope, and it is compared with the sender the
        /// stanza claims. Here the room tells Bob that "alice" is really
        /// <c>mallory</c>: Bob looks up a session for mallory, the message was
        /// written by Alice, and the two do not meet.
        ///
        /// <b>What this does not do is make the room trustworthy</b>, and the
        /// distinction matters. The service still decides who is in the
        /// conversation - it can add an occupant, and then that occupant is
        /// encrypted to quite correctly. What it cannot do is make one person's
        /// words appear to be another's.
        /// </remarks>
        [Test]
        public async Task ARoomThatLiesAboutWhoSomebodyIsGetsNothing()
        {

            var (alice, aliceSession, bob, bobSession) = await TwoInARoomAsync();

            Server.AddAccount("mallory");

            // The room changes its story: "alice" is now said to be somebody
            // else entirely. Bob has no reason to doubt it - the service is the
            // only source there is.
            await bobSession.SendAsync(
                      OccupantPresence("alice", bob.FullJid,
                                       JID.Parse($"mallory@{Server.Domain}")));

            await WaitFor(() => bob.Room(RoomJid)!.Occupants["alice"].RealJid?.Bare
                                    == JID.Parse($"mallory@{Server.Domain}"),
                          "the room's new story about who Alice is");

            var arrived = 0;

            bob.OnEncryptedMessage += (t, s, m, o, ct) => { Interlocked.Increment(ref arrived); return Task.CompletedTask; };

            var sent = await alice.SendEncryptedRoomMessageAsync(RoomJid, "Only for the people here.");

            Assert.That(sent.Sent, Is.True, "Alice could not send at all: " + sent.Refusal);

            await bobSession.SendAsync(
                      Reflected(await EncryptedStanzaInAsync(aliceSession, sent.MessageId!), "alice", bob.FullJid));

            // Nothing is expected to happen, so the wait is for it to have had
            // every chance to.
            await Task.Delay(TimeSpan.FromSeconds(2));

            Assert.That(arrived, Is.Zero,
                        "A message was accepted under an identity the room invented. The envelope " +
                        "from XEP-0420 is the only thing standing between a room service and " +
                        "putting words in somebody's mouth.");

        }

        #endregion

        #region OurOwnLineComesBackAndIsNotAnError()

        /// <summary>
        /// Every line one writes in a room returns unreadable.
        /// </summary>
        /// <remarks>
        /// A room sends every message to everybody, the sender included, and an
        /// OMEMO element holds no key for the device that made it. So the
        /// reflection of one's own message is by construction one there is
        /// nothing in for us - not an edge case but every single line.
        ///
        /// Checked by counting what Alice is told about her own message, which
        /// has to be nothing at all.
        /// </remarks>
        [Test]
        public async Task OurOwnLineComesBackAndIsNotAnError()
        {

            var (alice, aliceSession, _, _) = await TwoInARoomAsync();

            var toldAboutSomething = 0;

            alice.OnEncryptedMessage += (t, s, m, o, ct) => { Interlocked.Increment(ref toldAboutSomething); return Task.CompletedTask; };
            alice.OnMessage          += (t, s, m,    ct) => { Interlocked.Increment(ref toldAboutSomething); return Task.CompletedTask; };

            var sent = await alice.SendEncryptedRoomMessageAsync(RoomJid, "Said once.");

            Assert.That(sent.Sent, Is.True, sent.Refusal);

            // The room hands the message back to the one who wrote it.
            await aliceSession.SendAsync(
                      Reflected(await EncryptedStanzaInAsync(aliceSession, sent.MessageId!), "alice", alice.FullJid));

            await Task.Delay(TimeSpan.FromSeconds(2));

            Assert.That(toldAboutSomething, Is.Zero,
                        "Alice was told something about her own line coming back. It cannot be " +
                        "decrypted - no OMEMO element carries a key for the device that made it - " +
                        "so a client without this branch reports every line it writes as unreadable.");

        }

        #endregion

        #region OurOwnLineComesBackWithTheNameTheRoomGaveIt()

        /// <summary>
        /// XEP-0359: the one thing worth having from a reflection that cannot
        /// be read.
        /// </summary>
        /// <remarks>
        /// The line is dropped unread, rightly - and the name the room gave it
        /// was dropped with it, although it stands outside the encryption. In
        /// a room that name is what an answer and a retraction have to use, so
        /// every encrypted line one wrote there could be neither answered nor
        /// taken back.
        ///
        /// And only the room's own name: a stanza-id claiming to be by somebody
        /// else is nobody's statement about this room.
        /// </remarks>
        [Test]
        public async Task OurOwnLineComesBackWithTheNameTheRoomGaveIt()
        {

            var (alice, aliceSession, _, _) = await TwoInARoomAsync();

            var named = new List<(JID From, String MessageId, String StanzaId)>();

            alice.OnOwnRoomLineNamed += (t, s, from, messageId, stanzaId, ct) =>
            {
                lock (named) named.Add((from, messageId, stanzaId));
                return Task.CompletedTask;
            };

            var first   = await alice.SendEncryptedRoomMessageAsync(RoomJid, "Said once.");
            var second  = await alice.SendEncryptedRoomMessageAsync(RoomJid, "Said twice.");

            Assert.That(first.Sent && second.Sent, Is.True);

            // The room hands both back - the second with a name somebody else
            // claims to have given it.
            await aliceSession.SendAsync(
                      Reflected(await EncryptedStanzaInAsync(aliceSession, second.MessageId!), "alice", alice.FullJid).
                          Replace("</message>", $"<stanza-id xmlns='urn:xmpp:sid:0' id='forged-1' by='mallory@{Server.Domain}'/></message>"));

            await aliceSession.SendAsync(
                      Reflected(await EncryptedStanzaInAsync(aliceSession, first.MessageId!), "alice", alice.FullJid).
                          Replace("</message>", $"<stanza-id xmlns='urn:xmpp:sid:0' id='room-1' by='{RoomJid}'/></message>"));

            await WaitFor(() => { lock (named) return named.Count > 0; }, "the room's name for our line");

            await Task.Delay(TimeSpan.FromMilliseconds(500));

            Assert.Multiple(() =>
            {

                Assert.That(named, Has.Count.EqualTo(1),
                            "A name somebody other than the room claims to have given was believed.");

                Assert.That(named[0].From,       Is.EqualTo(JID.Parse($"{RoomJid}/alice")));
                Assert.That(named[0].MessageId,  Is.EqualTo(first.MessageId));
                Assert.That(named[0].StanzaId,   Is.EqualTo("room-1"));

            });

        }

        #endregion

        #region ACorrectedLineStaysEncrypted()

        /// <summary>
        /// XEP-0308 in a room: the encrypted line is the one corrected, and
        /// the correction is encrypted as well.
        /// </summary>
        /// <remarks>
        /// <b>Two faults, and the plain line first is what shows the second.</b>
        /// An encrypted line in a room was never noted as the last thing said
        /// there, so the entry still named the plain line before it: the
        /// correction rewrote that one - in the clear, with the text meant for
        /// the encrypted one.
        /// </remarks>
        [Test]
        public async Task ACorrectedLineStaysEncrypted()
        {

            var (alice, aliceSession, bob, bobSession) = await TwoInARoomAsync();

            var received = new List<XMPPMessage>();
            bob.OnEncryptedMessage += (timestamp, sender, message, _, ct) => { lock (received) received.Add(message); return Task.CompletedTask; };

            await alice.SendRoomMessageAsync(RoomJid, "Good evening.");

            var line = await alice.SendEncryptedRoomMessageAsync(RoomJid, "The key is under the mat.");

            Assert.That(line.Sent, Is.True, "The room refused: " + line.Refusal);

            var fix  = await alice.CorrectLastAsync("The key is under the stone.", RoomJid);

            Assert.That(fix, Is.Not.Null, "Nothing said in the room was found to correct.");
            Assert.That(fix!.Refusal, Is.Null, fix.Refusal);

            // The room hands both on.
            foreach (var id in new[] { line.MessageId!, fix.MessageId! })
                await bobSession.SendAsync(Reflected(await EncryptedStanzaInAsync(aliceSession, id), "alice", bob.FullJid));

            await WaitFor(() => { lock (received) return received.Count == 2; },
                          "the line and its correction at Bob, decrypted");

            Assert.Multiple(() =>
            {

                Assert.That(fix.Encrypted, Is.True, "The correction went out in the clear.");

                Assert.That(received[1].ReplacesId, Is.EqualTo(line.MessageId),
                            "The correction names something other than the encrypted line.");

                Assert.That(received[1].Body, Is.EqualTo("The key is under the stone."));
                Assert.That(received[1].Type, Is.EqualTo(MessageType.GroupChat));

                var everything = Server.Sessions.SelectMany(s => s.Received.Concat(s.Sent)).ToList();

                Assert.That(everything.Any(f => f.Contains("under the", StringComparison.Ordinal)), Is.False,
                            "A text stands in a stanza the server has seen.");

                // Messages only: the namespace is announced in every disco#info
                // answer, which is where it belongs.
                Assert.That(everything.Where(f => f.StartsWith("<message", StringComparison.Ordinal))
                                      .Any  (f => f.Contains(MessageCorrection.Namespace, StringComparison.Ordinal)), Is.False,
                            "The <replace/> stood beside the encryption, in the clear.");

            });

        }

        #endregion

        #region ALineTakenBackStaysEncrypted()

        /// <summary>
        /// XEP-0424 in a room: an encrypted line is taken back encrypted, by
        /// the name the room gave it.
        /// </summary>
        /// <remarks>
        /// Until now the only retraction in a room was the plain one, which
        /// names the line beside the encryption and tells everybody watching
        /// that its author wanted it gone.
        /// </remarks>
        [Test]
        public async Task ALineTakenBackStaysEncrypted()
        {

            var (alice, aliceSession, bob, bobSession) = await TwoInARoomAsync();

            var received = new List<XMPPMessage>();
            bob.OnEncryptedMessage += (timestamp, sender, message, _, ct) => { lock (received) received.Add(message); return Task.CompletedTask; };

            // The name the room gave the line. A room assigns it on the way
            // through; here it is simply the one being taken back.
            const String named = "room-named-7";

            var taken = await alice.SendEncryptedRoomRetractionAsync(RoomJid, named);

            Assert.That(taken.Sent, Is.True, "The room refused: " + taken.Refusal);

            await bobSession.SendAsync(Reflected(await EncryptedStanzaInAsync(aliceSession, taken.MessageId!), "alice", bob.FullJid));

            await WaitFor(() => { lock (received) return received.Count == 1; },
                          "the retraction at Bob, decrypted");

            Assert.Multiple(() =>
            {

                Assert.That(received[0].RetractsId, Is.EqualTo(named),
                            "The decrypted retraction takes nothing back.");

                Assert.That(received[0].Type, Is.EqualTo(MessageType.GroupChat));

                var messages = Server.Sessions.SelectMany(s => s.Received.Concat(s.Sent))
                                              .Where     (f => f.StartsWith("<message", StringComparison.Ordinal))
                                              .ToList();

                Assert.That(messages.Any(f => f.Contains(MessageRetraction.Namespace, StringComparison.Ordinal)), Is.False,
                            "Which line was taken back stood beside the encryption, in the clear.");

                Assert.That(messages.Any(f => f.Contains(named, StringComparison.Ordinal)), Is.False,
                            "The name of the line stands in a stanza the server has seen.");

                Assert.That(messages.Any(f => f.Contains("urn:xmpp:hints", StringComparison.Ordinal)), Is.True,
                            "No storage hint outside: the archive would drop a retraction it cannot read.");

            });

        }

        #endregion

        #region AFileInARoom_IsReadOnlyByThePeopleInIt()

        /// <summary>
        /// XEP-0454 in a room: the address of the file, and the key on it, stand
        /// in an encrypted line.
        /// </summary>
        [Test]
        public async Task AFileInARoom_IsReadOnlyByThePeopleInIt()
        {

            var (alice, aliceSession, bob, bobSession) = await TwoInARoomAsync();

            var received = new TaskCompletionSource<XMPPMessage>();
            bob.OnEncryptedMessage += (timestamp, sender, message, _, ct) => { received.TrySetResult(message); return Task.CompletedTask; };

            Byte[] secret = [1, 2, 3, 4];

            using var stream = new MemoryStream(secret);

            var sent = await alice.SendOmemoRoomFileAsync(RoomJid, stream, "plan.pdf");

            Assert.That(sent.Sent, Is.True, $"Nothing was sent: {sent.Message?.Refusal ?? sent.Upload.Refusal?.ToString()}");

            await bobSession.SendAsync(Reflected(await EncryptedStanzaInAsync(aliceSession, sent.MessageId!), "alice", bob.FullJid));

            var message = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.That(message.FileUrl, Is.Not.Null, "The file arrived as a line of text, key and all.");
            Assert.That(message.Type,    Is.EqualTo(MessageType.GroupChat));

            Assert.That(await bob.DownloadEncryptedFileAsync(message.FileUrl!), Is.EqualTo(secret));

            var messages = Server.Sessions.SelectMany(s => s.Received.Concat(s.Sent))
                                          .Where     (f => f.StartsWith("<message", StringComparison.Ordinal))
                                          .ToList();

            Assert.Multiple(() =>
            {
                Assert.That(messages, Has.None.Contains(message.FileUrl!.Fragment.TrimStart('#')),
                            "The key stands in a stanza the room has seen.");
                Assert.That(messages, Has.None.Contains("aesgcm"));
            });

            Assert.That((await alice.CorrectLastAsync("never mind", RoomJid))?.Encrypted, Is.True,
                        "A correction after it would go out in the clear.");

        }

        #endregion

        #region ARoomWhereNobodyCanRead_GetsNothing()

        /// <summary>
        /// Everybody in the room does without OMEMO. Then nothing encrypted
        /// goes into the room.
        /// </summary>
        /// <remarks>
        /// The same rule as one to one, and one reason more: what a room keeps
        /// is what somebody joining later is shown, so an unreadable line
        /// stays there for all of them.
        ///
        /// <b>Some</b> occupants without a key is another matter and goes out -
        /// those who have one read it, and Skipped names the rest. What is
        /// refused here is the room where the set of keys is empty.
        /// </remarks>
        [Test]
        public async Task ARoomWhereNobodyCanRead_GetsNothing()
        {

            MakeContacts("alice", "bob");

            var alice  = await ConnectClientAsync("alice", createAccount: false);
            var bob    = await ConnectClientAsync("bob",   createAccount: false);

            // Only Alice. Bob is in the room and publishes no device.
            Assert.That(await alice.EnableOmemoAsync(), Is.True,
                        "Alice could not switch OMEMO on.");

            var aliceSession = await SessionOfAsync(alice);
            var bobSession   = await SessionOfAsync(bob);

            await JoinAsync(alice, aliceSession, "alice", ("bob",   BobJid));
            await JoinAsync(bob,   bobSession,   "bob",   ("alice", AliceJid));

            var sent = await alice.SendEncryptedRoomMessageAsync(RoomJid, "The meeting is at eight.");

            Assert.Multiple(() =>
            {

                Assert.That(sent.Sent,       Is.False,
                            "a line nobody in the room could read went into it");

                Assert.That(sent.MessageId,  Is.Null);

                Assert.That(sent.Refusal,    Is.Not.Null,
                            "and nothing said why");

                var frames = Server.Sessions.SelectMany(session => session.Received.Concat(session.Sent)).ToList();

                Assert.That(frames.Any(frame => frame.Contains("<encrypted", StringComparison.Ordinal)),
                            Is.False,
                            "an encrypted element went over the wire that nobody could have read");

            });

        }

        #endregion

        #region ASemiAnonymousRoomRefusesBeforeAnythingIsEncrypted()

        /// <summary>
        /// The ordinary room, and the refusal that says why.
        /// </summary>
        /// <remarks>
        /// Nothing goes on the wire, which is the half worth checking: a
        /// refusal after the encrypting would still have asked a server for
        /// bundles and told it who was about to be written to.
        /// </remarks>
        [Test]
        public async Task ASemiAnonymousRoomRefusesBeforeAnythingIsEncrypted()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);

            Assert.That(await alice.EnableOmemoAsync(), Is.True);

            var session = await SessionOfAsync(alice);

            // The default room: nicknames and nothing else. No 'jid' attribute
            // on the other occupant, which is what a semi-anonymous service
            // sends everybody who is not a moderator.
            var joining = alice.JoinRoomAsync(RoomJid, "alice");

            await session.SendAsync($"<presence from='{RoomJid}/bob' to='{alice.FullJid}'>" +
                                        "<x xmlns='http://jabber.org/protocol/muc#user'>" +
                                            "<item affiliation='none' role='participant'/>" +
                                        "</x></presence>");

            await session.SendAsync($"<presence from='{RoomJid}/alice' to='{alice.FullJid}'>" +
                                        "<x xmlns='http://jabber.org/protocol/muc#user'>" +
                                            "<item affiliation='none' role='participant'/>" +
                                            $"<status code='{MucStatus.Self}'/>" +
                                        "</x></presence>");

            Assert.That((await joining).Joined, Is.True);

            var before = session.Received.Count;

            var sent   = await alice.SendEncryptedRoomMessageAsync(RoomJid, "Not going anywhere.");

            Assert.Multiple(() =>
            {

                Assert.That(sent.Sent,    Is.False, "A message went into a room of nicknames.");

                Assert.That(sent.Refusal, Does.Contain("semi-anonymous"),
                            "The refusal does not name the setting, so nobody reading it can act " +
                            "on it: it is one configuration away.");

                Assert.That(session.Received.Count, Is.EqualTo(before),
                            "Something went to the server anyway - a refusal that first asks for " +
                            "bundles has told the server who was about to be written to.");

            });

            Assert.That(alice.CannotEncryptInRoom(RoomJid), Is.EqualTo(sent.Refusal),
                        "The question asked beforehand and the refusal afterwards disagree, so a " +
                        "client cannot draw its lock from the one and trust the other.");

            // And a file does not even go up.
            using var stream = new MemoryStream(new Byte[4]);

            var file = await alice.SendOmemoRoomFileAsync(RoomJid, stream, "plan.pdf");

            Assert.Multiple(() =>
            {
                Assert.That(file.Sent,                 Is.False);
                Assert.That(file.Message?.Refusal,     Is.EqualTo(sent.Refusal));
                Assert.That(Server.Upload!.SlotCount,  Is.Zero, "The file went up before the room was asked.");
            });

        }

        #endregion

    }

}
