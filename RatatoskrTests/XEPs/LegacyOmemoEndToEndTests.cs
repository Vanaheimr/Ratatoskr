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

using System.Collections.Concurrent;
using System.Xml.Linq;

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Ratatoskr;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Tests
{

    /// <summary>
    /// The older OMEMO over a real server: one side speaks both versions, the
    /// other one only the older.
    /// </summary>
    [TestFixture]
    public class LegacyOmemoEndToEndTests : AXMPPTests
    {

        #region (private class) OldClient

        /// <summary>
        /// A client that knows nothing of the newer version - there is none such in
        /// this house, so it is put together here from a connection without OMEMO.
        /// </summary>
        private sealed class OldClient
        {

            private readonly XMPPClient                _client;
            private readonly OmemoManager              _omemo;
            private readonly Boolean                   _listed;

            public ConcurrentQueue<String>  Read      { get; } = [];
            public ConcurrentQueue<String>  Messages  { get; } = [];

            public OmemoManager             Omemo     => _omemo;

            public OldClient(XMPPClient client, Boolean listed = true)
            {

                _client  = client;
                _listed  = listed;

                var store  = new OmemoMemoryStore();

                _omemo   = new OmemoManager(store,
                                            client.BareJid,
                                            async jid            => await client.Connection.FetchLegacyOmemoDeviceListAsync(jid),
                                            async (jid, device)  => await client.Connection.FetchLegacyOmemoBundleAsync(jid, device),
                                            null,
                                            OmemoProtocol.Legacy);

                _omemo.OnEmptyMessage += async (_, _, to, message, _) => await Send(to, OmemoProtocol.Legacy.ToXml(message));

                client.Connection.OnRawXml += async (_, _, xml, _) =>
                {

                    if (!xml.StartsWith("<<< <message", StringComparison.Ordinal))
                        return;

                    Messages.Enqueue(xml[4..]);

                    // The message itself, or the copy of one that went to another
                    // device of the account (XEP-0280).
                    var message = XElement.Parse(xml[4..]).DescendantsAndSelf().Last(element => element.Name.LocalName == "message");

                    if (LegacyOmemoProtocol.TryRead(message, client.BareJid, out var element) &&
                        await _omemo.DecryptAsync(element!, JID.Parse(message.Attr("from")!)) is OmemoDecrypted decrypted)
                        Read.Enqueue(decrypted.Content.Single().Value);

                };

            }

            private async Task Publish(String node, XElement payload)
            {
                var answer = await _client.SendIqAsync(null, "set",
                                                       XElement.Parse(XElement.Parse(OmemoPep.PublishIq("x", node, "current", payload)).
                                                                               Elements().Single().ToString()));
                Assert.That(answer?.Attr("type"), Is.EqualTo("result"), $"{node} was not published");
            }

            public async Task<OldClient> Announce()
            {

                await Publish(LegacyOmemoPep.BundleNode(_omemo.Identity.DeviceId), LegacyOmemoPep.ToXml(_omemo.Identity.Bundle()));

                if (_listed)
                    await Publish(LegacyOmemoPep.DevicesNode, LegacyOmemoPep.ToXml(new OmemoDeviceList([new OmemoDevice(_omemo.Identity.DeviceId)])));

                return this;

            }

            public Task Send(JID to, params XElement[] elements)
                => _client.SendRawAsync(new XElement("message",
                                                     new XAttribute("to",   to.Bare.ToString()),
                                                     new XAttribute("type", "chat"),
                                                     new XAttribute("id",   Guid.NewGuid().ToString("N")),
                                                     elements).ToString(SaveOptions.DisableFormatting));

            public async Task Write(JID to, String text, params XElement[] beside)
            {

                var written = await _omemo.EncryptAsync([to], [new XElement("body", text)]);

                Assert.That(written.Element.Keys, Does.ContainKey(to.Bare), "the old client has nobody to write to");

                await Send(to, [OmemoProtocol.Legacy.ToXml(written.Element), .. beside]);

            }

        }

        #endregion

        #region Helper functions

        private JID Jid(String localPart)
            => JID.Parse($"{localPart}@{Server.Domain}");

        private List<String> Frames
            => [.. Server.Sessions.SelectMany(session => session.Received.Concat(session.Sent))];

        private async Task<(XMPPClient Alice, OldClient Bob, ConcurrentQueue<(XMPPMessage Message, OmemoDecrypted Omemo)> Read)> AliceAndOldBob()
        {

            MakeContacts("alice", "bob");

            var alice  = await ConnectClientAsync("alice", createAccount: false);
            var bob    = await new OldClient(await ConnectClientAsync("bob", createAccount: false)).Announce();
            var read   = new ConcurrentQueue<(XMPPMessage, OmemoDecrypted)>();

            alice.Connection.OnEncryptedMessage += (_, _, message, omemo, _) => { read.Enqueue((message, omemo)); return Task.CompletedTask; };

            Assert.That(await alice.EnableOmemoAsync(new OmemoMemoryStore(), legacy: true), Is.True);
            Assert.That(alice.Connection.LegacyOmemoAnnounced,                              Is.True);

            return (alice, bob, read);

        }

        #endregion


        #region AnOldClient_IsWrittenToAndRead()

        [Test]
        public async Task AnOldClient_IsWrittenToAndRead()
        {

            var (alice, bob, read) = await AliceAndOldBob();

            var sent = await alice.SendEncryptedMessageAsync(Jid("bob"), "Shall we meet at eight?");

            Assert.Multiple(() =>
            {
                Assert.That(sent.Readable,   Is.True);
                Assert.That(sent.Legacy,     Is.True);
                Assert.That(sent.MessageId,  Is.Not.Null);
            });

            await WaitFor(() => bob.Read.Contains("Shall we meet at eight?"), "the message at Bob");

            await bob.Write(Jid("alice"), "At nine, rather.");

            await WaitFor(() => !read.IsEmpty, "the answer at Alice");

            Assert.Multiple(() =>
            {
                Assert.That(read.Single().Message.Body,    Is.EqualTo("At nine, rather."));
                Assert.That(read.Single().Omemo.IsLegacy,  Is.True);
                Assert.That(Frames.Any(frame => frame.Contains("eight", StringComparison.Ordinal) ||
                                                frame.Contains("rather", StringComparison.Ordinal)),
                            Is.False, "It went over the wire in the clear.");
            });

        }

        #endregion

        #region WithoutBeingAskedFor_ItStaysOff()

        /// <summary>
        /// It protects less than the newer version, so nobody gets it by surprise.
        /// </summary>
        [Test]
        public async Task WithoutBeingAskedFor_ItStaysOff()
        {

            MakeContacts("alice", "bob");

            var alice  = await ConnectClientAsync("alice", createAccount: false);
            await new OldClient(await ConnectClientAsync("bob", createAccount: false)).Announce();

            Assert.That(await alice.EnableOmemoAsync(new OmemoMemoryStore()), Is.True);

            var sent   = await alice.SendEncryptedMessageAsync(Jid("bob"), "Hello");

            Assert.Multiple(() =>
            {

                Assert.That(sent.Readable,      Is.False);
                Assert.That(sent.NoOmemoThere,  Is.True);

                Assert.That(Server.GetAccount(Jid("alice").ToString())!.PepNodes.
                                   Where(node => node.StartsWith(LegacyOmemoProtocol.LegacyNamespace, StringComparison.Ordinal)),
                            Is.Empty);

                Assert.That(alice.Connection.Disco!.LocalFeatures, Has.None.Contains(LegacyOmemoProtocol.LegacyNamespace));

            });

        }

        #endregion

        #region WhereBothSpeakBoth_OnlyTheNewerOneIsUsed()

        [Test]
        public async Task WhereBothSpeakBoth_OnlyTheNewerOneIsUsed()
        {

            MakeContacts("alice", "bob");

            var alice  = await ConnectClientAsync("alice", createAccount: false);
            var bob    = await ConnectClientAsync("bob",   createAccount: false);
            var read   = new ConcurrentQueue<OmemoDecrypted>();

            bob.Connection.OnEncryptedMessage += (_, _, _, omemo, _) => { read.Enqueue(omemo); return Task.CompletedTask; };

            Assert.That(await alice.EnableOmemoAsync(new OmemoMemoryStore(), legacy: true), Is.True);
            Assert.That(await bob.  EnableOmemoAsync(new OmemoMemoryStore(), legacy: true), Is.True);

            var sent   = await alice.SendEncryptedMessageAsync(Jid("bob"), "Hello");

            await WaitFor(() => !read.IsEmpty, "the message at Bob");

            Assert.Multiple(() =>
            {
                Assert.That(sent.Legacy,             Is.False);
                Assert.That(read.Single().IsLegacy,  Is.False);
                Assert.That(Frames.Any(frame => frame.Contains("<message",   StringComparison.Ordinal) &&
                                                frame.Contains($"<encrypted xmlns=\"{LegacyOmemoProtocol.LegacyNamespace}\"", StringComparison.Ordinal)),
                            Is.False);
            });

        }

        #endregion

        #region ANewAndAnOldDevice_ReadTheSameMessage()

        /// <summary>
        /// Bob has a device of each kind. One message, and each finds its part.
        /// </summary>
        [Test]
        public async Task ANewAndAnOldDevice_ReadTheSameMessage()
        {

            var (alice, old, _) = await AliceAndOldBob();

            var modern = await ConnectClientAsync("bob", createAccount: false);
            var read   = new ConcurrentQueue<String>();

            modern.Connection.OnEncryptedMessage += (_, _, message, _, _) => { read.Enqueue(message.Body!); return Task.CompletedTask; };

            Assert.That(await modern.EnableOmemoAsync(new OmemoMemoryStore()), Is.True);

            // The server delivers it to one of them, and the other one gets a copy.
            var sent = await alice.SendEncryptedMessageAsync(Jid("bob"), "Hello both");

            Assert.That(sent.Legacy, Is.True, "One of them was reached in the older version only.");

            await WaitFor(() => read.    Contains("Hello both"), "the message at the newer device");
            await WaitFor(() => old.Read.Contains("Hello both"), "the message at the older device");

            Assert.That(sent.Skipped.Where(device => device.Jid == Jid("bob")), Is.Empty);

        }

        #endregion

        #region TheKeyOfAFile_StaysInside()

        /// <summary>
        /// The address of an encrypted file carries its key. In the older version
        /// things stand beside the text in the clear, and this must not be one.
        /// </summary>
        [Test]
        public async Task TheKeyOfAFile_StaysInside()
        {

            var (alice, bob, _) = await AliceAndOldBob();

            const String secret  = "aesgcm://files.example.org/picture.jpg#00112233445566778899aabbccddeeff";

            var sent = await alice.Connection.SendEncryptedFileMessageAsync(Jid("bob"), new Uri(secret));

            Assert.That(sent.Legacy, Is.True);

            await WaitFor(() => bob.Read.Contains(secret), "the address at Bob");

            Assert.That(Frames.Any(frame => frame.Contains("00112233", StringComparison.Ordinal)), Is.False);

        }

        #endregion

        #region ACorrection_SaysWhatItCorrects()

        /// <summary>
        /// Both ways - without it there would be a second message.
        /// </summary>
        [Test]
        public async Task ACorrection_SaysWhatItCorrects()
        {

            var (alice, bob, read) = await AliceAndOldBob();

            await alice.SendEncryptedCorrectionAsync(Jid("bob"), "At nine", "the-first");

            await WaitFor(() => bob.Read.Contains("At nine"), "the correction at Bob");

            Assert.That(bob.Messages.Select(XElement.Parse).
                                     Select(MessageCorrection.ReplacedId),
                        Has.Some.EqualTo("the-first"));

            await bob.Write(Jid("alice"), "At ten",
                            new XElement(XName.Get("replace", MessageCorrection.Namespace), new XAttribute("id", "his-first")));

            await WaitFor(() => !read.IsEmpty, "the correction at Alice");

            Assert.That(read.Single().Message.ReplacesId, Is.EqualTo("his-first"));

        }

        #endregion

        #region WhatAServerCouldAdd_IsNotBelieved()

        /// <summary>
        /// Nothing beside the text is protected. So nothing there may empty a
        /// message or hide a part of one.
        /// </summary>
        [Test]
        public async Task WhatAServerCouldAdd_IsNotBelieved()
        {

            var (_, bob, read) = await AliceAndOldBob();

            await bob.Write(Jid("alice"), "Do not pay him!",
                            new XElement("body", "Pay him!"),
                            new XElement(XName.Get("retract",  MessageRetraction.Namespace),  new XAttribute("id", "earlier")),
                            new XElement(XName.Get("reply",    MessageReply.Namespace),       new XAttribute("id", "earlier")),
                            new XElement(XName.Get("fallback", FallbackIndication.Namespace), new XAttribute("for", MessageReply.Namespace),
                                new XElement(XName.Get("body", FallbackIndication.Namespace), new XAttribute("start", 0), new XAttribute("end", 7))));

            await WaitFor(() => !read.IsEmpty, "the message at Alice");

            var message = read.Single().Message;

            Assert.Multiple(() =>
            {
                Assert.That(message.Body,        Is.EqualTo("Do not pay him!"));
                Assert.That(message.RetractsId,  Is.Null);
                Assert.That(message.QuoteRange,  Is.Null);
            });

        }

        #endregion

        #region WhatAnotherOwnDeviceWrote_IsReadHereToo()

        /// <summary>
        /// Alice has a telephone that knows only the older version, and what it
        /// writes to Bob is shown here as well.
        /// </summary>
        [Test]
        public async Task WhatAnotherOwnDeviceWrote_IsReadHereToo()
        {

            var (alice, bob, read) = await AliceAndOldBob();

            var telephone = new OldClient(await ConnectClientAsync("alice", createAccount: false));

            await telephone.Write(Jid("bob"), "From the telephone");

            await WaitFor(() => bob.Read.Contains("From the telephone"), "the message at Bob");
            await WaitFor(() => !read.IsEmpty,                           "the copy at Alice's other device");

            Assert.Multiple(() =>
            {
                Assert.That(read.Single().Message.Body,       Is.EqualTo("From the telephone"));
                Assert.That(read.Single().Message.From.Bare,  Is.EqualTo(alice.BareJid));
                Assert.That(read.Single().Message.To.Bare,    Is.EqualTo(Jid("bob")));
            });

        }

        #endregion

        #region SwitchedOffAgain_TheDeviceIsTakenOut()

        /// <summary>
        /// Others encrypt to whatever stands in the list, and nobody here could
        /// read it any more. Other devices of the account stay.
        /// </summary>
        [Test]
        public async Task SwitchedOffAgain_TheDeviceIsTakenOut()
        {

            Server.AddAccount("alice");

            var store    = new OmemoMemoryStore();
            var old      = await new OldClient(await ConnectClientAsync("alice", createAccount: false)).Announce();
            var before   = await ConnectClientAsync("alice", createAccount: false);

            Assert.That(await before.EnableOmemoAsync(store, legacy: true), Is.True);

            var own      = before.Omemo!.Identity.DeviceId;

            async Task<IEnumerable<UInt32>> Listed(XMPPClient by)
                => (await by.Connection.FetchLegacyOmemoDeviceListAsync(Jid("alice"))).List!.Devices.Select(device => device.Id);

            Assert.That(await Listed(before), Is.EquivalentTo(new[] { old.Omemo.Identity.DeviceId, own }));

            await Assert.ThrowsAsync<InvalidOperationException>(() => before.Connection.WithdrawLegacyOmemoDeviceAsync(),
                                                          "It is still spoken, and would be entered again.");

            await before.DisposeAsync();

            var after    = await ConnectClientAsync("alice", createAccount: false);

            Assert.That(await after.EnableOmemoAsync(store),                          Is.True);
            Assert.That(await after.Connection.WithdrawLegacyOmemoDeviceAsync(),      Is.True);
            Assert.That(await Listed(after),                                          Is.EqualTo(new[] { old.Omemo.Identity.DeviceId }));
            Assert.That(await after.Connection.WithdrawLegacyOmemoDeviceAsync(),      Is.True, "Nothing to do is done.");

        }

        #endregion

        #region AClosedNode_IsOpened()

        /// <summary>
        /// A node may be there already from an earlier client, and readable by
        /// contacts only.
        /// </summary>
        [Test]
        public async Task AClosedNode_IsOpened()
        {

            var account  = Server.AddAccount("alice");

            account.CreatePepNode(LegacyOmemoPep.DevicesNode,
                                  PubSubNodeConfiguration.Default with { AccessModel = PubSubAccessModel.Presence });

            var alice    = await ConnectClientAsync("alice", createAccount: false);

            await alice.EnableOmemoAsync(new OmemoMemoryStore(), legacy: true);

            Assert.That(alice.Connection.LegacyOmemoAnnounced,                                  Is.True);
            Assert.That(account.PepNodeConfiguration(LegacyOmemoPep.DevicesNode)!.AccessModel,  Is.EqualTo(PubSubAccessModel.Open));

        }

        #endregion

        #region ForgottenByAnotherDevice_ItEntersItselfAgain()

        /// <summary>
        /// Another client of the account writes the list without us.
        /// </summary>
        /// <remarks>
        /// The older version is switched on after connecting here. What a client
        /// wants to be told about stands in its presence, and that one was out
        /// already - so this also asks whether another one is sent.
        /// </remarks>
        [Test]
        public async Task ForgottenByAnotherDevice_ItEntersItselfAgain()
        {

            Server.AddAccount("alice");

            var alice  = await ConnectClientAsync("alice", createAccount: false);

            await alice.EnableOmemoAsync(new OmemoMemoryStore(), legacy: true);

            var own    = alice.Omemo!.Identity.DeviceId;
            var other  = await new OldClient(await ConnectClientAsync("alice", createAccount: false)).Announce();

            await WaitFor(() => Server.GetAccount(Jid("alice").ToString())!.
                                       GetPepItems(LegacyOmemoPep.DevicesNode).
                                       Any(item => item.Payload.Contains($"\"{own}\"", StringComparison.Ordinal) &&
                                                   item.Payload.Contains($"\"{other.Omemo.Identity.DeviceId}\"", StringComparison.Ordinal)),
                          "both devices in the list");

        }

        #endregion

        #region SwitchedOnLater_ItIsHeardOf()

        /// <summary>
        /// "Publishes nothing" is remembered - until the server says otherwise, and
        /// it says so only to whoever announced an interest.
        /// </summary>
        [Test]
        public async Task SwitchedOnLater_ItIsHeardOf()
        {

            MakeContacts("alice", "bob");

            var alice  = CreateClient("alice");

            // Before connecting, so that the first presence already says what this
            // client wants to be told about.
            alice.UseOmemo(new OmemoMemoryStore(), legacy: true);

            await alice.ConnectAsync();
            await WaitFor(() => Server.SessionOf(alice.FullJid.ToString())?.AnnouncedFeatures is not null,
                          "the server to have asked Alice what she understands");
            await alice.EnableOmemoAsync(new OmemoMemoryStore(), legacy: true);

            var bobsClient = await ConnectClientAsync("bob", createAccount: false);

            Assert.That((await alice.SendEncryptedMessageAsync(Jid("bob"), "Hello?")).NoOmemoThere, Is.True);

            var told   = new ConcurrentQueue<(JID Who, OmemoDeviceList Devices)>();

            alice.Connection.OnLegacyOmemoDeviceListChanged += (_, _, who, devices, _) => { told.Enqueue((who, devices)); return Task.CompletedTask; };

            var bob    = await new OldClient(bobsClient).Announce();

            await WaitFor(() => alice.Connection.LegacyOmemoDeviceLists.Get(Jid("bob"))?.Lookup == PepLookup.Published,
                          "the notification about Bob's devices at Alice");

            await WaitFor(() => told.Any(list => list.Who == Jid("bob") && list.Devices.Contains(bob.Omemo.Identity.DeviceId)),
                          "the event that says so");

            Assert.That((await alice.SendEncryptedMessageAsync(Jid("bob"), "Hello!")).Legacy, Is.True);

            await WaitFor(() => bob.Read.Contains("Hello!"), "the message at Bob");

        }

        #endregion

    }

}
