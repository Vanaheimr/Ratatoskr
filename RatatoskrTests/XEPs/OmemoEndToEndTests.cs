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

using System.Xml.Linq;

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Ratatoskr;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Tests
{

    /// <summary>
    /// OMEMO from one end to the other: two real clients, a real server, one
    /// encrypted message.
    /// </summary>
    /// <remarks>
    /// <b>The test the seven stages run up to.</b> It uses nothing from the
    /// inside: Alice switches OMEMO on, writes, Bob reads. In between lie key
    /// creation, PEP publication, bundle fetching, X3DH, ratchet, protobuf,
    /// SCE and the store - and not one of them is touched here on its own.
    ///
    /// What is checked on top of that is what does <b>not</b> stand on the
    /// wire: the plaintext must not appear in any stanza the server has seen.
    /// Without that check the test would pass even if the message went along
    /// unencrypted beside it.
    /// </remarks>
    [TestFixture]
    public class OmemoEndToEndTests : AXMPPTests
    {

        #region AMessage_TravelsEncrypted()

        /// <summary>
        /// Alice writes encrypted, Bob reads - and the server never sees the
        /// plaintext.
        /// </summary>
        [Test]
        public async Task AMessage_TravelsEncrypted()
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

            XMPPMessage?    received  = null;
            OmemoDecrypted? info      = null;

            bob.OnEncryptedMessage += (timestamp, sender, message, omemo, ct) =>
            {
                received = message;
                info     = omemo;

                return Task.CompletedTask;

            };

            const String secret = "Shall we meet at eight?";

            var sent = await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), secret);

            Assert.That(sent.Skipped, Is.Empty,
                        "Not all devices could read along: " +
                        String.Join(", ", sent.Skipped.Select(u => $"{u.Jid}/{u.DeviceId}: {u.Reason}")));

            await WaitFor(() => received is not null, "the decrypted message at Bob");

            Assert.Multiple(() =>
            {

                Assert.That(received!.Body, Is.EqualTo(secret));

                Assert.That(info!.SenderDeviceId, Is.EqualTo(alice.Omemo!.Identity.DeviceId),
                            "The message is attributed to the wrong device.");

                Assert.That(info.IdentityCheck, Is.EqualTo(OmemoIdentityCheck.New),
                            "Alice's device was supposedly known to Bob already.");

                // And now the point without which the test would be worth
                // nothing: the plaintext must stand nowhere on the wire.
                var allStanzas = Server.Sessions.SelectMany(s => s.Received.Concat(s.Sent)).ToList();

                Assert.That(allStanzas.Any(f => f.Contains(secret, StringComparison.Ordinal)),
                            Is.False,
                            "The plaintext stands in a stanza the server has seen.");

                // As a cross-check: the ciphertext very much is there.
                Assert.That(allStanzas.Any(f => f.Contains("urn:xmpp:omemo:2", StringComparison.Ordinal)),
                            Is.True,
                            "No OMEMO stanza went over the wire at all - " +
                            "then the test is checking something else.");

            });

        }

        #endregion

        #region AnAnswer_CarriesItsReferenceInsideTheEnvelope()

        /// <summary>
        /// XEP-0461 under XEP-0384: an encrypted answer arrives as an answer,
        /// and nothing about it stands on the wire.
        /// </summary>
        /// <remarks>
        /// <b>Inside the envelope, both ways.</b> The &lt;reply/&gt; beside the
        /// &lt;encrypted/&gt; would tell anybody watching the connection who
        /// answered whom - and a &lt;fallback/&gt; out there is the server's to
        /// rewrite, marking half of an authenticated sentence as "only a
        /// quotation". So it is written into the envelope and read from there.
        ///
        /// Until now neither happened: the encrypted answer went out as quoted
        /// lines in the body and nothing else, and a decrypted message came
        /// out with no reference and no quotation, whatever its envelope held.
        /// </remarks>
        [Test]
        public async Task AnAnswer_CarriesItsReferenceInsideTheEnvelope()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            await alice.EnableOmemoAsync();
            await bob.EnableOmemoAsync();

            XMPPMessage? received = null;
            bob.OnEncryptedMessage += (timestamp, sender, message, _, ct) => { received = message; return Task.CompletedTask; };

            var sent = await alice.SendEncryptedReplyAsync(JID.Parse($"bob@{Server.Domain}"),
                                                           "Eight is fine",
                                                           "m1",
                                                           JID.Parse($"bob@{Server.Domain}/phone"),
                                                           quotedText: "Shall we meet at eight?");

            Assert.That(sent.Skipped, Is.Empty);

            await WaitFor(() => received is not null, "the decrypted answer at Bob");

            var messages = Server.Sessions
                                 .SelectMany(session => session.Received.Concat(session.Sent))
                                 .Where     (frame   => frame.StartsWith("<message", StringComparison.Ordinal))
                                 .ToList();

            Assert.Multiple(() =>
            {

                Assert.That(received!.RepliesTo?.Id,  Is.EqualTo("m1"),
                            "The decrypted answer refers to nothing.");

                Assert.That(received.RepliesTo?.To,   Is.EqualTo(JID.Parse($"bob@{Server.Domain}/phone")));

                Assert.That(received.Text,            Is.EqualTo("Eight is fine"),
                            "The quotation was left in the text of the decrypted answer.");

                Assert.That(received.Quote,           Is.EqualTo("> Shall we meet at eight?\n"));

                Assert.That(messages.Any(frame => frame.Contains(MessageReply.Namespace, StringComparison.Ordinal)),
                            Is.False,
                            "The reference stood beside the encryption, in the clear.");

                Assert.That(messages.Any(frame => frame.Contains("Eight is fine", StringComparison.Ordinal)),
                            Is.False,
                            "The plaintext stands in a stanza the server has seen.");

            });

        }

        #endregion

        #region ACorrectionAndARetraction_TravelInsideTheEnvelope()

        /// <summary>
        /// XEP-0308 and XEP-0424 under XEP-0384: an encrypted message can be
        /// corrected and taken back, and neither says in the clear which one.
        /// </summary>
        /// <remarks>
        /// Until now neither was possible: a correction of an encrypted
        /// message could only go out in the clear - carrying the corrected
        /// words - and a decrypted message came out without a correction id or
        /// a retraction id, whatever its envelope held. A correction became a
        /// second line, a retraction a line with the fallback sentence on it.
        ///
        /// Both are read from inside the envelope only, because a
        /// &lt;replace/&gt; or a &lt;retract/&gt; beside it is anybody's to add
        /// - and could put somebody else's words in the place of an
        /// authenticated line, or empty one.
        /// </remarks>
        [Test]
        public async Task ACorrectionAndARetraction_TravelInsideTheEnvelope()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            await alice.EnableOmemoAsync();
            await bob.EnableOmemoAsync();

            var atBob = new List<XMPPMessage>();
            bob.OnEncryptedMessage += (timestamp, sender, message, _, ct) => { lock (atBob) atBob.Add(message); return Task.CompletedTask; };

            var bobJid    = JID.Parse($"bob@{Server.Domain}");

            var original  = await alice.SendEncryptedMessageAsync(bobJid, "Untill eight");
            await WaitFor(() => { lock (atBob) return atBob.Count == 1; }, "the original");

            await alice.SendEncryptedCorrectionAsync(bobJid, "Until eight", original.MessageId!);
            await WaitFor(() => { lock (atBob) return atBob.Count == 2; }, "the correction");

            await alice.SendEncryptedCorrectionAsync(bobJid, "Until nine", original.MessageId!);
            await WaitFor(() => { lock (atBob) return atBob.Count == 3; }, "the correction of the correction");

            await alice.SendEncryptedRetractionAsync(bobJid, original.MessageId!);
            await WaitFor(() => { lock (atBob) return atBob.Count == 4; }, "the retraction");

            var messages = Server.Sessions
                                 .SelectMany(session => session.Received.Concat(session.Sent))
                                 .Where     (frame   => frame.StartsWith("<message", StringComparison.Ordinal))
                                 .ToList();

            Assert.Multiple(() =>
            {

                Assert.That(atBob[0].IsCorrection,  Is.False);

                Assert.That(atBob[1].ReplacesId,    Is.EqualTo(original.MessageId),
                            "The encrypted correction arrived as a message that replaces nothing.");
                Assert.That(atBob[1].Body,          Is.EqualTo("Until eight"));

                Assert.That(atBob[2].ReplacesId,    Is.EqualTo(original.MessageId),
                            "A correction of a correction names the original (XEP-0308, section 5).");

                Assert.That(atBob[3].RetractsId,    Is.EqualTo(original.MessageId),
                            "The encrypted retraction arrived as a message that takes nothing back.");

                Assert.That(messages.Any(frame => frame.Contains(MessageCorrection.Namespace, StringComparison.Ordinal)),
                            Is.False,
                            "Which message was corrected stood beside the encryption, in the clear.");

                Assert.That(messages.Any(frame => frame.Contains(MessageRetraction.Namespace, StringComparison.Ordinal)),
                            Is.False,
                            "Which message was taken back stood beside the encryption, in the clear.");

                Assert.That(messages.Any(frame => frame.Contains("Until eight", StringComparison.Ordinal)),
                            Is.False,
                            "The corrected words stand in a stanza the server has seen.");

            });

        }

        #endregion

        #region ACorrection_OfAnEncryptedMessage_IsEncryptedToo()

        /// <summary>
        /// XEP-0308 under XEP-0384: an encrypted message is corrected
        /// encrypted, twice, and both corrections name the original.
        /// </summary>
        /// <remarks>
        /// <b>The new text is the whole point of a correction</b>, so a
        /// correction in the clear publishes exactly what the message it
        /// corrects was encrypted to keep. That is what happened until now:
        /// the encrypted send noted its id for a later correction, and the
        /// correction went out as a plain message.
        ///
        /// The &lt;replace/&gt; is inside the envelope and read from there,
        /// like the &lt;reply/&gt; of an answer.
        /// </remarks>
        [Test]
        public async Task ACorrection_OfAnEncryptedMessage_IsEncryptedToo()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            await alice.EnableOmemoAsync();
            await bob.EnableOmemoAsync();

            var received = new List<XMPPMessage>();
            bob.OnEncryptedMessage += (timestamp, sender, message, _, ct) => { lock (received) received.Add(message); return Task.CompletedTask; };

            var bobJid   = JID.Parse($"bob@{Server.Domain}");

            var original = await alice.SendEncryptedMessageAsync(bobJid, "Shall we meet at eihgt?");
            var first    = await alice.CorrectLastAsync("Shall we meet at eight?", bobJid);
            var second   = await alice.CorrectLastAsync("Shall we meet at nine?",  bobJid);

            await WaitFor(() => { lock (received) return received.Count == 3; },
                          "the message and both corrections at Bob, decrypted");

            var messages = Server.Sessions
                                 .SelectMany(session => session.Received.Concat(session.Sent))
                                 .Where     (frame   => frame.StartsWith("<message", StringComparison.Ordinal))
                                 .ToList();

            Assert.Multiple(() =>
            {

                Assert.That(first,             Is.Not.Null);
                Assert.That(first!.Encrypted,  Is.True,  "The first correction went out in the clear.");
                Assert.That(first.Refusal,     Is.Null,  first.Refusal);
                Assert.That(second!.Encrypted, Is.True,  "The second correction went out in the clear.");

                // By position, which holds since the decryptions take turns:
                // before, the two corrections could overtake the key exchange
                // and each other.
                Assert.That(received.Select(message => message.Body),
                            Is.EqualTo(new[] { "Shall we meet at eihgt?", "Shall we meet at eight?", "Shall we meet at nine?" }),
                            "The messages arrived out of order.");

                Assert.That(received[1].ReplacesId, Is.EqualTo(original.MessageId),
                            "The decrypted correction does not say what it corrects.");

                Assert.That(received[2].ReplacesId, Is.EqualTo(original.MessageId),
                            "The second correction named the first and not the original.");

                Assert.That(messages.Any(frame => frame.Contains("meet at", StringComparison.Ordinal)),
                            Is.False,
                            "A text stands in a stanza the server has seen.");

                Assert.That(messages.Any(frame => frame.Contains(MessageCorrection.Namespace, StringComparison.Ordinal)),
                            Is.False,
                            "The <replace/> stood beside the encryption, in the clear.");

            });

        }

        #endregion

        #region TwoMessagesInARow_BothArrive()

        /// <summary>
        /// Two messages one after the other, without a reply in between.
        /// </summary>
        /// <remarks>
        /// <b>The test that finds a missing store of the session.</b> In an
        /// alternating conversation it does not show: decrypting the reply
        /// stores the session anyway, and the next message finds a current
        /// point. Only two messages in a row show whether the <i>sending</i>
        /// itself keeps the progress - otherwise the second would stand at the
        /// same place of the chain as the first, and the receiver would take
        /// it for a repetition.
        ///
        /// This is exactly what a mutation got past, until this test existed.
        /// </remarks>
        [Test]
        public async Task TwoMessagesInARow_BothArrive()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            await alice.EnableOmemoAsync();
            await bob.EnableOmemoAsync();

            var atBob = new List<String>();
            bob.OnEncryptedMessage += (timestamp, sender, n, _, ct) => { lock (atBob) atBob.Add(n.Body);  return Task.CompletedTask; };

            await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), "the first");
            await WaitFor(() => { lock (atBob) return atBob.Count == 1; }, "the first message");

            // Without a reply in between.
            await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), "the second");
            await WaitFor(() => { lock (atBob) return atBob.Count == 2; },
                          "the second message without a reply in between");

            // And a third one, so that the step after it sits as well.
            await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), "the third");
            await WaitFor(() => { lock (atBob) return atBob.Count == 3; }, "the third message");

            Assert.That(atBob, Is.EqualTo(new[] { "the first", "the second", "the third" }));

        }

        #endregion

        #region SomebodyWhoOnlyReads_EndsTheRepetitionAllTheSame()

        /// <summary>
        /// Bob reads and writes nothing. Alice's second message goes without the
        /// key exchange all the same, because his client has answered it.
        /// </summary>
        /// <remarks>
        /// <b>And neither of the two people notices.</b> The answer asks for no
        /// receipt, says nothing about anybody being there, and shows up nowhere.
        /// </remarks>
        [Test]
        public async Task SomebodyWhoOnlyReads_EndsTheRepetitionAllTheSame()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            var alicesStore = new OmemoMemoryStore();

            await alice.EnableOmemoAsync(alicesStore);
            await bob.EnableOmemoAsync();

            var atAlice = 0;
            alice.OnEncryptedMessage += (_, _, _, _, _) => { Interlocked.Increment(ref atAlice); return Task.CompletedTask; };
            alice.OnMessage          += (_, _, _, _)    => { Interlocked.Increment(ref atAlice); return Task.CompletedTask; };

            var bobJid   = JID.Parse($"bob@{Server.Domain}");
            var aliceJid = JID.Parse($"alice@{Server.Domain}");

            OmemoSessionOrigin? Origin()
                => alicesStore.LoadSession(bobJid.ToString(), bob.Omemo!.Identity.DeviceId)?.Origin;

            await alice.SendEncryptedMessageAsync(bobJid, "one");

            Assert.That(Origin()?.BegunHere, Is.True);

            await WaitFor(() => Origin()?.Answered == true, "the answer to the key exchange");

            var second   = await alice.SendEncryptedMessageAsync(bobJid, "two");

            String[] Messages()
                => [.. Server.Sessions.SelectMany(s => s.Received).
                                       Where(f => f.StartsWith("<message", StringComparison.Ordinal) &&
                                                  f.Contains("<encrypted", StringComparison.Ordinal))];

            await WaitFor(() => Messages().Any(f => f.Contains(second.MessageId!, StringComparison.Ordinal)),
                          "Alice's second message at the server");

            Assert.That(Messages().Single(f => f.Contains(second.MessageId!, StringComparison.Ordinal)),
                        Does.Not.Contain("kex="));

            var empty    = System.Xml.Linq.XElement.Parse(Messages().Single(f => !f.Contains("<payload", StringComparison.Ordinal)));

            Assert.Multiple(() =>
            {

                Assert.That(empty.Attribute("to")?.Value, Is.EqualTo(aliceJid.ToString()));

                Assert.That(empty.Elements().Select(e => e.Name.LocalName), Is.EquivalentTo(new[] { "encrypted", "store" }),
                            "No receipt, no marker, and nobody is typing or present.");

                Assert.That(atAlice, Is.Zero, "Alice was shown a message nobody has written.");

            });

        }

        #endregion

        #region TheOwnOtherDevice_ReadsAlong()

        /// <summary>
        /// The own second device reads along - the own <b>first</b> one does
        /// not.
        /// </summary>
        /// <remarks>
        /// Without the copy to the own devices, the own computer would not see
        /// what the own phone has written; the conversation would stand
        /// differently on every device.
        ///
        /// The <i>sending</i> device on the other hand gets no entry - it
        /// would have to keep a session with itself. Both stand here together
        /// because both hang on the same line and the mutations survived in
        /// both directions.
        /// </remarks>
        [Test]
        public async Task TheOwnOtherDevice_ReadsAlong()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            var alicesSecond = CreateClient("alice");
            alicesSecond.Connection.Resource = "second-device";
            await alicesSecond.ConnectAsync();

            await alice.EnableOmemoAsync();
            await alicesSecond.EnableOmemoAsync();
            await bob.EnableOmemoAsync();

            String? atTheSecond = null;
            alicesSecond.OnEncryptedMessage += (timestamp, sender, n, _, ct) => { atTheSecond = n.Body; return Task.CompletedTask; };

            var arrived = false;
            bob.OnEncryptedMessage += (timestamp, sender, _, _, ct) => { arrived = true; return Task.CompletedTask; };

            await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), "written to Bob");

            await WaitFor(() => arrived,          "the message at Bob");
            await WaitFor(() => atTheSecond is not null,
                          "the message at the own second device");

            Assert.That(atTheSecond, Is.EqualTo("written to Bob"));

            // And the sending device gets no entry for itself.
            //
            // What is searched for is the message as Alice sent it, and not just
            // any stanza with the OMEMO namespace: the first of those is a PEP
            // publication, and nothing can be read off it about key entries. Bob's
            // answer to the key exchange has no payload.
            var stanza = Server.Sessions
                               .SelectMany(s => s.Received)
                               .First(f => f.StartsWith("<message", StringComparison.Ordinal) &&
                                           f.Contains("<payload",    StringComparison.Ordinal));

            var element = System.Xml.Linq.XElement.Parse(stanza);

            Assert.That(OmemoEncryptedElement.TryRead(element, out var loaded), Is.True);

            Assert.That(loaded!.KeyFor(JID.Parse($"alice@{Server.Domain}"), alice.Omemo!.Identity.DeviceId),
                        Is.Null,
                        "The sending device got a key entry for itself.");

        }

        #endregion

        #region TheEnvelope_CarriesTheSenderInside()

        /// <summary>
        /// The sender stands <b>inside</b> the encrypted envelope - and is
        /// matched against the one of the stanza.
        /// </summary>
        /// <remarks>
        /// The outer sender can be changed by anybody who gets the stanza into
        /// their fingers; the inner one cannot. Without it a ciphertext could
        /// be caught and passed on under a foreign name - the encryption would
        /// stay valid, and the receiver would see a message that was never
        /// addressed to them.
        ///
        /// Two mutations got through here as long as the information did not
        /// reach the caller: building the envelope without a sender, and not
        /// matching it on reading. Both only show if somebody can <i>see</i>
        /// the inner sender.
        /// </remarks>
        [Test]
        public async Task TheEnvelope_CarriesTheSenderInside()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            await alice.EnableOmemoAsync();
            await bob.EnableOmemoAsync();

            OmemoDecrypted? info = null;
            bob.OnEncryptedMessage += (timestamp, sender, _, o, ct) => { info = o; return Task.CompletedTask; };

            await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), "signed from the inside");

            await WaitFor(() => info is not null, "the message at Bob");

            Assert.That(info!.EnvelopeFrom.ToString(), Is.EqualTo($"alice@{Server.Domain}"),
                        "The envelope names no sender, or a different one.");

        }

        #endregion

        #region AForwardedMessage_IsRefused()

        /// <summary>
        /// A valid message, passed on under a foreign name, is refused.
        /// </summary>
        /// <remarks>
        /// <b>The attack the associated data of XEP-0420 stands against</b> -
        /// and the only way to really show its check at work.
        ///
        /// Alice writes to Bob and Mallory at once; both get their own key
        /// entry. Mallory sends the same <c>&lt;encrypted/&gt;</c> stanza
        /// unchanged on to Bob, under her own name. Bob's entry in it is
        /// untouched, his ratchet step works out, the checksum adds up -
        /// <b>everything cryptographically impeccable</b>. Only inside it says
        /// "from Alice" and outside "from Mallory".
        ///
        /// Without the match Bob would see a message that Alice never
        /// addressed to him, delivered by somebody else. As long as the
        /// information was only carried along and not compared, this exact
        /// mutation got through all the other tests.
        /// </remarks>
        [Test]
        public async Task AForwardedMessage_IsRefused()
        {

            MakeContacts("alice", "bob");
            MakeContacts("alice", "mallory");

            var alice    = await ConnectClientAsync("alice",   createAccount: false);
            var bob      = await ConnectClientAsync("bob",     createAccount: false);
            var mallory  = await ConnectClientAsync("mallory", createAccount: true);

            await alice.EnableOmemoAsync();
            await bob.EnableOmemoAsync();
            await mallory.EnableOmemoAsync();

            var atBob = 0;
            bob.OnEncryptedMessage += (timestamp, sender, _, _, ct) => { Interlocked.Increment(ref atBob); return Task.CompletedTask; };

            // One message to both - both get their entry.
            System.Xml.Linq.XNamespace client = "jabber:client";

            var result = await alice.Omemo!.EncryptAsync(
                                   [JID.Parse($"bob@{Server.Domain}"), JID.Parse($"mallory@{Server.Domain}")],
                                   [new System.Xml.Linq.XElement(client + "body", "for the two of you only")]);

            Assert.That(result.Skipped, Is.Empty);

            // Mallory passes it on to Bob unchanged - under her own name.
            await mallory.SendRawAsync(
                      $"<message xmlns='jabber:client' to='bob@{Server.Domain}' type='chat'>" +
                      $"{result.Element.ToXml()}</message>");

            await WaitAgainst(() => atBob > 0,
                              "a message passed on under a foreign name");

        }

        #endregion

        #region AConversation_RunsInBothDirections()

        /// <summary>
        /// There and back, several times - and with that the Diffie-Hellman
        /// ratchet turns as well.
        /// </summary>
        /// <remarks>
        /// The first message builds the session up, the reply turns the
        /// ratchet, everything further runs over that. <b>Only this course
        /// checks the way a conversation actually takes</b> - a single message
        /// says nothing about it.
        /// </remarks>
        [Test]
        public async Task AConversation_RunsInBothDirections()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            await alice.EnableOmemoAsync();
            await bob.EnableOmemoAsync();

            var atBob    = new List<String>();
            var atAlice  = new List<String>();

            bob.OnEncryptedMessage    += (timestamp, sender, n, _, ct) => { lock (atBob)   atBob.Add(n.Body);  return Task.CompletedTask; };
            alice.OnEncryptedMessage  += (timestamp, sender, n, _, ct) => { lock (atAlice) atAlice.Add(n.Body);  return Task.CompletedTask; };

            for (var i = 0; i < 3; i++)
            {

                await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), $"from Alice {i}");
                await WaitFor(() => { lock (atBob) return atBob.Count == i + 1; },
                              $"message {i} at Bob");

                await bob.SendEncryptedMessageAsync(JID.Parse($"alice@{Server.Domain}"), $"from Bob {i}");
                await WaitFor(() => { lock (atAlice) return atAlice.Count == i + 1; },
                              $"reply {i} at Alice");

            }

            Assert.Multiple(() =>
            {

                Assert.That(atBob,   Is.EqualTo(new[] { "from Alice 0", "from Alice 1", "from Alice 2" }));
                Assert.That(atAlice, Is.EqualTo(new[] { "from Bob 0",   "from Bob 1",   "from Bob 2" }));

            });

        }

        #endregion

        #region TheFingerprints_MatchOnBothSides()

        /// <summary>
        /// What Bob sees as Alice's fingerprint is the one Alice has.
        /// </summary>
        /// <remarks>
        /// <b>The whole question of trust hangs on this.</b> Two human beings
        /// compare this string over another way - on the telephone, in the
        /// same room. If the two renderings did not agree, the comparison
        /// would be impossible, and nobody could ever confirm anything.
        /// </remarks>
        [Test]
        public async Task TheFingerprints_MatchOnBothSides()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            await alice.EnableOmemoAsync();
            await bob.EnableOmemoAsync();

            var arrived = false;
            bob.OnEncryptedMessage += (timestamp, sender, _, _, ct) => { arrived = true; return Task.CompletedTask; };

            await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), "Hello");
            await WaitFor(() => arrived, "the message at Bob");

            var notedAtBob = bob.Omemo!.KnownDevices()
                                .Single(d => d.DeviceId == alice.Omemo!.Identity.DeviceId);

            Assert.Multiple(() =>
            {

                Assert.That(notedAtBob.Fingerprint, Is.EqualTo(alice.Omemo!.Fingerprint),
                            "Bob sees a different fingerprint from the one Alice has.");

                Assert.That(notedAtBob.Trust, Is.EqualTo(OmemoTrust.Undecided),
                            "A freshly seen device counts as confirmed.");

                Assert.That(notedAtBob.BareJid.ToString(), Is.EqualTo($"alice@{Server.Domain}"));

                // And the decision can be made.
                Assert.That(bob.Omemo.SetTrust(JID.Parse($"alice@{Server.Domain}"),
                                               alice.Omemo.Identity.DeviceId,
                                               OmemoTrust.Trusted),
                            Is.True);

            });

        }

        #endregion

        #region ADistrustedDevice_IsLeftOut()

        /// <summary>
        /// A refused device gets nothing - and the sender learns of it.
        /// </summary>
        /// <remarks>
        /// <b>The learning of it is the point.</b> A sender who does not
        /// notice that their counterpart was left out takes the conversation
        /// for held and wonders about the reply that fails to come. This is
        /// why the result names every skipped device together with the reason,
        /// instead of quietly building a shorter list of receivers.
        /// </remarks>
        [Test]
        public async Task ADistrustedDevice_IsLeftOut()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            await alice.EnableOmemoAsync();
            await bob.EnableOmemoAsync();

            var arrived = false;
            bob.OnEncryptedMessage += (timestamp, sender, _, _, ct) => { arrived = true; return Task.CompletedTask; };

            // The first message makes Bob's device known at Alice.
            await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), "the first");
            await WaitFor(() => arrived, "the first message");

            Assert.That(alice.Omemo!.SetTrust(JID.Parse($"bob@{Server.Domain}"),
                                              bob.Omemo!.Identity.DeviceId,
                                              OmemoTrust.Distrusted),
                        Is.True);

            arrived = false;

            var sent = await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), "the second");

            Assert.Multiple(() =>
            {

                Assert.That(sent.Skipped, Has.Count.EqualTo(1),
                            "The refused device was not reported.");

                Assert.That(sent.Skipped[0].DeviceId, Is.EqualTo(bob.Omemo.Identity.DeviceId));
                Assert.That(sent.Skipped[0].Reason,   Does.Contain("refused"));

                // And the message reached nobody at all, which is a different
                // thing from a device being missing and has to be tellable.
                Assert.That(sent.Readable, Is.False);

            });

            await WaitAgainst(() => arrived, "a message to the refused device");

        }

        #endregion

        #region WithoutOmemo_NothingIsSentInTheClear()

        /// <summary>
        /// Without OMEMO switched on it throws - and sends nothing.
        /// </summary>
        /// <remarks>
        /// <b>The worst of all mistakes would be to send unencrypted here.</b>
        /// The caller wanted to encrypt; if they silently got an ordinary
        /// message instead, they would take it for protected. An exception is
        /// loud, an unencrypted message is not.
        /// </remarks>
        [Test]
        public async Task WithoutOmemo_NothingIsSentInTheClear()
        {

            var alice   = await ConnectClientAsync("alice");
            var session = Server.SessionOf(alice.FullJid.ToString())!;

            Server.AddAccount("bob");

            var before = session.Received.Count;

            Assert.That(async () => await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), "secret"),
                        Throws.TypeOf<InvalidOperationException>());

            await WaitAgainst(() => session.Received.Skip(before)
                                           .Any(f => f.Contains("secret", StringComparison.Ordinal)),
                              "a message sent unencrypted");

        }

        #endregion

        #region AConsumedPreKey_IsPersistedImmediately()

        /// <summary>
        /// The PreKey used up in the key exchange is gone from the store at
        /// once - not only at the next store.
        /// </summary>
        /// <remarks>
        /// <b>Otherwise it would be back after a restart</b>, and the same
        /// first message could be played in a second time. The restart is no
        /// special case in this; it is the opportunity, because it happens by
        /// itself.
        ///
        /// <b>Which identifier is gone is asked, not how many are left.</b>
        /// Counting was the measure until the stock began being filled back up
        /// in the same step - since then the number is the same before and
        /// after, and only the identity of the missing key still says anything.
        /// Both halves are asserted, because they fail in opposite directions:
        /// a spent key left in the store is replayable, and a stock that is not
        /// refilled leaves the published bundle advertising keys that are gone.
        /// </remarks>
        [Test]
        public async Task AConsumedPreKey_IsPersistedImmediately()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            var bobsStore = new OmemoMemoryStore();

            await alice.EnableOmemoAsync();
            await bob.EnableOmemoAsync(bobsStore);

            var before = bobsStore.LoadIdentity()!.PreKeys.Select(pk => pk.Id).ToHashSet();

            var arrived = false;
            bob.OnEncryptedMessage += (timestamp, sender, _, _, ct) => { arrived = true; return Task.CompletedTask; };

            await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), "the first");
            await WaitFor(() => arrived, "the message at Bob");

            var after = bobsStore.LoadIdentity()!.PreKeys.Select(pk => pk.Id).ToHashSet();

            Assert.Multiple(() =>
            {

                Assert.That(before.Except(after).Count(), Is.EqualTo(1),
                            "Exactly the PreKey used up has to be gone from the store - " +
                            "after a restart the message would otherwise be acceptable a " +
                            "second time.");

                Assert.That(after, Has.Count.EqualTo(before.Count),
                            "And one has to have taken its place, or the published bundle " +
                            "goes on advertising a key that is no longer there.");

            });

        }

        #endregion

        #region AChangedIdentityKey_StopsTheMessage()

        /// <summary>
        /// If the IdentityKey of a device has changed, nothing goes to it any
        /// more - and the sender learns the reason.
        /// </summary>
        /// <remarks>
        /// The case is brought about by noting a <i>wrong</i> key for Bob's
        /// device in Alice's store. From Alice's view that looks exactly like
        /// an attacker who has exchanged Bob's bundle - and precisely then
        /// nothing may go out.
        /// </remarks>
        [Test]
        public async Task AChangedIdentityKey_StopsTheMessage()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            var alicesStore = new OmemoMemoryStore();

            await alice.EnableOmemoAsync(alicesStore);
            await bob.EnableOmemoAsync();

            // Alice has noted Bob's device with a different key.
            alicesStore.RecordIdentity($"bob@{Server.Domain}",
                                       bob.Omemo!.Identity.DeviceId,
                                       OmemoIdentity.Create().PublicIdentityKey);

            var arrived = false;
            bob.OnEncryptedMessage += (timestamp, sender, _, _, ct) => { arrived = true; return Task.CompletedTask; };

            var sent = await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), "secret");

            Assert.Multiple(() =>
            {

                Assert.That(sent.Skipped, Has.Count.EqualTo(1),
                            "The device with the changed key was not skipped.");

                Assert.That(sent.Skipped[0].Reason, Does.Contain("identity key"));
                Assert.That(sent.Readable,          Is.False,
                            "nobody on the far side can read it, which is not the same as a device missing");

            });

            await WaitAgainst(() => arrived, "a message despite a changed IdentityKey");

        }

        #endregion

        #region AChangedIdentityKey_IsReportedToTheReceiver()

        /// <summary>
        /// The other side of the case above: the receiver is told, instead of
        /// the device merely going quiet.
        /// </summary>
        /// <remarks>
        /// <b>The refusal was right all along and said nothing outwards.</b>
        /// A message whose key exchange brings a second key for a known device
        /// is dropped - correctly, because a program cannot tell a new
        /// installation from somebody pushing in between. But nothing was
        /// raised, so a user interface saw exactly what it sees when nobody is
        /// writing: silence. That is the failure blind trust is supposed to be
        /// paid for with - trusting the first message is a trade against
        /// noticing a change afterwards, and the noticing was not reaching
        /// anybody.
        ///
        /// Both fingerprints are checked and not merely their difference: the
        /// one on file is the one a human being may once have compared, and a
        /// report that named the new key twice would look right and be useless.
        /// </remarks>
        [Test]
        public async Task AChangedIdentityKey_IsReportedToTheReceiver()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            await alice.EnableOmemoAsync();

            // Bob has a different key on file for exactly the device Alice is
            // about to write from. Alice herself knows nothing of it - her
            // store is fresh - so she sends in good faith, which is what the
            // case looks like from both ends.
            var bobsStore  = new OmemoMemoryStore();
            var onFile     = OmemoIdentity.Create().PublicIdentityKey;

            bobsStore.RecordIdentity($"alice@{Server.Domain}",
                                     alice.Omemo!.Identity.DeviceId,
                                     onFile);

            await bob.EnableOmemoAsync(bobsStore);

            OmemoIdentityChanged? reported = null;
            var arrived = false;

            bob.OnOmemoIdentityChanged += (timestamp, sender, change, ct) => { reported = change; return Task.CompletedTask; };
            bob.OnEncryptedMessage     += (timestamp, sender, _, _, ct)   => { arrived  = true;   return Task.CompletedTask; };

            await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), "Shall we meet at eight?");

            await WaitFor(() => reported is not null, "the report of the changed identity key");

            Assert.Multiple(() =>
            {

                Assert.That(reported!.Jid,       Is.EqualTo(JID.Parse($"alice@{Server.Domain}")));
                Assert.That(reported.DeviceId,   Is.EqualTo(alice.Omemo.Identity.DeviceId));

                Assert.That(reported.KnownFingerprint,
                            Is.EqualTo(Convert.ToHexString(onFile).ToLowerInvariant()),
                            "the fingerprint on file - the one somebody may have compared");

                Assert.That(reported.OfferedFingerprint,
                            Is.EqualTo(alice.Omemo.Fingerprint),
                            "and the one the device reports with now");

            });

            // Reporting is not accepting: the message stays refused.
            await WaitAgainst(() => arrived, "a message despite a changed IdentityKey");

        }

        #endregion

        #region AKnownDeviceWithItsOwnKey_IsNotReported()

        /// <summary>
        /// And nothing is reported when nothing changed.
        /// </summary>
        /// <remarks>
        /// Written because the test above would pass just as well if the report
        /// were raised for every key exchange there is - and an alarm that goes
        /// off on every first message is an alarm nobody reads.
        /// </remarks>
        [Test]
        public async Task AKnownDeviceWithItsOwnKey_IsNotReported()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            await alice.EnableOmemoAsync();

            // The same setup as above, except that what Bob has on file is the
            // key Alice really has.
            var bobsStore = new OmemoMemoryStore();

            bobsStore.RecordIdentity($"alice@{Server.Domain}",
                                     alice.Omemo!.Identity.DeviceId,
                                     alice.Omemo.Identity.PublicIdentityKey);

            await bob.EnableOmemoAsync(bobsStore);

            var reported = false;
            var arrived  = false;

            bob.OnOmemoIdentityChanged += (timestamp, sender, _, ct)    => { reported = true; return Task.CompletedTask; };
            bob.OnEncryptedMessage     += (timestamp, sender, _, _, ct) => { arrived  = true; return Task.CompletedTask; };

            await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), "Shall we meet at eight?");

            await WaitFor(() => arrived, "the message at Bob");

            Assert.That(reported, Is.False,
                        "a device writing with the key it is on file with is not a change");

        }

        #endregion

        #region AnEncryptedMessage_IsAcknowledgedLikeAnyOther()

        /// <summary>
        /// An encrypted message gets its id back, its delivery receipt
        /// (XEP-0184) and its received marker (XEP-0333) - and none of them is
        /// taken for a forgery.
        /// </summary>
        /// <remarks>
        /// <b>Three things were missing and they were one thing.</b> The
        /// encrypted send built its own stanza: no id given back to the caller,
        /// no receipt request on the wire, and - because the receiving branch
        /// returns before the place that answers - nothing answering. So an
        /// encrypted message looked to whoever wrote it exactly like one that
        /// never arrived.
        ///
        /// The spoofing check is the assertion that makes this more than a
        /// convenience. A receipt or a marker is only accepted for a message
        /// the tracker knows went to that address; a message sent without
        /// tracking turns its own honest acknowledgement into a reported
        /// attack. That is the failure mode this asserts against, and it is why
        /// <see cref="OnSpoofingAttempt"/> is watched rather than assumed.
        /// </remarks>
        [Test]
        public async Task AnEncryptedMessage_IsAcknowledgedLikeAnyOther()
        {

            MakeContacts("alice", "bob");

            var alice = await ConnectClientAsync("alice", createAccount: false);
            var bob   = await ConnectClientAsync("bob",   createAccount: false);

            await alice.EnableOmemoAsync();
            await bob.EnableOmemoAsync();

            String? receiptFor  = null;
            String? markerFor   = null;
            String? spoofing    = null;

            alice.OnReceiptReceived  += (timestamp, sender, from, id, ct) => { receiptFor = id;        return Task.CompletedTask; };
            alice.OnChatMarker       += (timestamp, sender, marker,  ct)  => { markerFor  = marker.MessageId; return Task.CompletedTask; };
            alice.OnSpoofingAttempt  += (timestamp, sender, details, ct)  => { spoofing   = details;   return Task.CompletedTask; };

            var sent = await alice.SendEncryptedMessageAsync(JID.Parse($"bob@{Server.Domain}"), "Shall we meet at eight?");

            Assert.Multiple(() =>
            {
                Assert.That(sent.MessageId, Is.Not.Null.And.Not.Empty,
                            "without the id the sender cannot match any answer to this message");
                Assert.That(sent.Readable,  Is.True);
                Assert.That(sent.Skipped,   Is.Empty);

                // The half that is easy to leave out and expensive to leave
                // out: an answer is only accepted for a message the tracker
                // knows went to that address.
                Assert.That(alice.Connection.Receipts.WasSentTo(sent.MessageId!, JID.Parse($"bob@{Server.Domain}")),
                            Is.True,
                            "the encrypted message was not tracked, so its own acknowledgement will be refused");

            });

            await WaitFor(() => receiptFor is not null, "the delivery receipt for the encrypted message");
            await WaitFor(() => markerFor  is not null, "the received marker for the encrypted message");

            Assert.Multiple(() =>
            {
                Assert.That(receiptFor, Is.EqualTo(sent.MessageId));
                Assert.That(markerFor,  Is.EqualTo(sent.MessageId));
                Assert.That(spoofing,   Is.Null,
                            "the acknowledgement of our own message was reported as a forgery");
            });

        }

        #endregion

        #region EnablingOmemo_KeepsAForeignEntryInTheOwnList()

        /// <summary>
        /// Switching on adds to the own device list and does not write it
        /// anew.
        /// </summary>
        /// <remarks>
        /// <b>This test had to take a detour, and the reason is
        /// instructive.</b> A test with two real clients does not find the
        /// mistake: if the second device displaces the first, the first
        /// notices the PEP notification and enters itself again at once
        /// (D66) - the end state is right again, and the test sees nothing.
        ///
        /// This is why there is an entry here for a device that does not exist
        /// at all. It cannot defend itself, and so what the switching on does
        /// to the list stays visible.
        /// </remarks>
        [Test]
        public async Task EnablingOmemo_KeepsAForeignEntryInTheOwnList()
        {

            var alice = await ConnectClientAsync("alice");

            // A device to which there is no client.
            await alice.Connection.PublishOmemoDeviceListAsync(
                      new OmemoDeviceList([new OmemoDevice(4711, "old phone")]));

            await alice.EnableOmemoAsync();

            var (list, _) = await alice.Connection.FetchOmemoDeviceListAsync(JID.Parse($"alice@{Server.Domain}"));

            Assert.Multiple(() =>
            {

                Assert.That(list!.Contains(4711u), Is.True,
                            "The switching on has written the list anew and displaced the other " +
                            "device.");

                Assert.That(list.Contains(alice.Omemo!.Identity.DeviceId), Is.True);

            });

        }

        #endregion

        #region ASilentServer_CostsTheOwnListNothing_AndIsTriedAgain()

        /// <summary>
        /// Nobody answered about this account's own device list - so nothing is
        /// published, and the other devices are still in it.
        /// </summary>
        /// <remarks>
        /// <b>The same fault as in the test above, caused by a slow server
        /// rather than by a wrong line.</b> That one adds to the list instead of
        /// replacing it, which is right - but it adds to <i>what came back</i>,
        /// and what came back was null, which was then taken for an empty list.
        /// A list built on an empty one and published holds this device and
        /// nothing else: every other device of this account gone from it, and
        /// the entry here that cannot defend itself shows it, exactly as it was
        /// put there to.
        ///
        /// <b>The damage has no symptom on this side.</b> The other devices go
        /// on running, nobody encrypts to them any more, and the person reading
        /// on their telephone sees a conversation that has simply stopped. Which
        /// is why the right answer is to publish nothing at all and try later.
        ///
        /// <b>And OMEMO stays on while that is pending</b>, which is the half
        /// that is easy to get wrong in the other direction: the keys are good
        /// and what is written from here still goes out encrypted, so switching
        /// the whole thing off over an unpublished list would answer a silence
        /// by writing in the clear. What is missing is only the announcement -
        /// so that is what is asked for again, and what the caller gates on.
        /// </remarks>
        [Test]
        public async Task ASilentServer_CostsTheOwnListNothing_AndIsTriedAgain()
        {

            var alice = await ConnectClientAsync("alice");

            // Another device of this account, already announced - and one no
            // client answers for, for the reason the test above gives.
            await alice.Connection.PublishOmemoDeviceListAsync(
                      new OmemoDeviceList([new OmemoDevice(4711, "old phone")]));

            var silent = true;

            // A server that does not answer about the list, without the test
            // sitting out the ordinary ten seconds for one.
            alice.Connection.IqTimeout = TimeSpan.FromMilliseconds(300);

            Server.OnStanzaReceived += async (timestamp, server, session, frame, ct) => {
                if (silent &&
                    frame.Contains("type='get'") &&
                    frame.Contains(OmemoDeviceList.Node))
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), ct);
                }
            };

            Assert.That(await alice.EnableOmemoAsync(), Is.False,
                        "switching on reported success although nothing could be found out");

            var device = alice.Omemo?.Identity.DeviceId;

            Assert.Multiple(() =>
            {

                Assert.That(StoredDeviceList(), Is.EqualTo(new UInt32[] { 4711 }),
                            "the other device was struck from the list by a server that said nothing");

                Assert.That(alice.OmemoAnnounced, Is.False,
                            "this device counts as announced although the list it would stand in was " +
                            "never published - so nothing will try again");

                Assert.That(alice.OmemoEnabled, Is.True,
                            "OMEMO was switched off over an unpublished list, which answers a silent " +
                            "server by writing in the clear - the keys are in hand and work");

            });

            // And now the server answers, as it would a moment later.
            silent = false;
            alice.Connection.IqTimeout = TimeSpan.FromSeconds(10);

            Assert.That(await alice.EnableOmemoAsync(), Is.True,
                        "the second attempt found nothing left to announce");

            Assert.Multiple(() =>
            {

                Assert.That(alice.OmemoAnnounced, Is.True);

                Assert.That(alice.Omemo!.Identity.DeviceId, Is.EqualTo(device),
                            "the retry built fresh key material over the store, so this account has a " +
                            "new fingerprint and every comparison anybody made of it is worthless");

                Assert.That(StoredDeviceList(),
                            Is.EquivalentTo(new[] { 4711u, alice.Omemo.Identity.DeviceId }),
                            "and the list is the old entry plus this device");

            });

        }

        /// <summary>
        /// Alice's device list as the server keeps it - read out of the account
        /// rather than fetched, so that a server which is being kept quiet does
        /// not also silence the reading.
        /// </summary>
        private UInt32[] StoredDeviceList()
        {

            var stored = Server.GetAccount($"alice@{Server.Domain}")!
                               .GetPepItems(OmemoDeviceList.Node, OmemoDeviceList.ItemId);

            if (stored.Count != 1 ||
                !OmemoDeviceList.TryRead(XElement.Parse(stored[0].Payload), out var list))
                return [];

            return [.. list!.Devices.Select(device => device.Id)];

        }

        #endregion

        #region TheDeviceList_KeepsTheOtherDevices()

        /// <summary>
        /// When a second device switches OMEMO on, the first one stays in the
        /// list.
        /// </summary>
        /// <remarks>
        /// Whoever wrote the list anew on switching on would displace every
        /// other device of the same human being - and from then on those would
        /// get nothing any more, without anybody noticing. The re-entry from
        /// D66 healed that only at the next time, and only if the other device
        /// happens to be online.
        /// </remarks>
        [Test]
        public async Task TheDeviceList_KeepsTheOtherDevices()
        {

            var first = await ConnectClientAsync("alice");

            var second = CreateClient("alice");
            second.Connection.Resource = "second-device";
            await second.ConnectAsync();

            await first.EnableOmemoAsync();
            await second.EnableOmemoAsync();

            var (list, _) = await second.Connection.FetchOmemoDeviceListAsync(JID.Parse($"alice@{Server.Domain}"));

            Assert.Multiple(() =>
            {

                Assert.That(list!.Contains(first.Omemo!.Identity.DeviceId), Is.True,
                            "The first device was displaced from the list.");

                Assert.That(list.Contains(second.Omemo!.Identity.DeviceId), Is.True);

                Assert.That(list.Devices, Has.Count.EqualTo(2));

            });

        }

        #endregion

    }

}
