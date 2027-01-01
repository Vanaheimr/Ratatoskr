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

using System.Security.Cryptography;
using System.Xml.Linq;

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Ratatoskr;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Tests
{

    /// <summary>
    /// The older OMEMO, <c>eu.siacs.conversations.axolotl</c>, without a server.
    /// </summary>
    /// <remarks>
    /// That two managers of this house understand each other says nothing about the
    /// labels, the encodings and the order of the keys - for those there is
    /// <see cref="LegacyOmemoRecording"/>, which somebody else's client wrote.
    /// </remarks>
    [TestFixture]
    public class LegacyOmemoTests
    {

        #region Helper functions

        private const String Ns = LegacyOmemoProtocol.LegacyNamespace;

        private static readonly JID AliceJid   = JID.Parse("alice@example.org");
        private static readonly JID BobJid     = JID.Parse("bob@example.org");

        /// <summary>
        /// The two sides of the recordings.
        /// </summary>
        private static readonly JID OurJid     = JID.Parse("us@example.org");
        private static readonly JID OracleJid  = JID.Parse("oracle@example.org");

        private static OmemoManager Newer(IOmemoStore store, JID own)

            => new (store,
                    own,
                    _       => Task.FromResult<(OmemoDeviceList?, PepLookup)>((null, PepLookup.Absent)),
                    (_, _)  => Task.FromResult<(OmemoBundle?,     PepLookup)>((null, PepLookup.Absent)));

        /// <summary>
        /// A manager for the older version, talking to whoever is named at the time.
        /// </summary>
        private static OmemoManager Party(IOmemoStore         store,
                                          JID                 own,
                                          Func<OmemoManager>  other,
                                          OmemoManager?       newer = null)

            => new (store.Legacy!,
                    own,
                    _       => Task.FromResult<(OmemoDeviceList?, PepLookup)>(
                                   (new OmemoDeviceList([new OmemoDevice(other().Identity.DeviceId)]),
                                    PepLookup.Published)),
                    (_, _)  => Task.FromResult<(OmemoBundle?, PepLookup)>(
                                   (other().Identity.Bundle(), PepLookup.Published)),
                    null,
                    OmemoProtocol.Legacy,
                    newer ?? Newer(store, own));

        /// <summary>
        /// Writes, and lets it go over the wire as XML.
        /// </summary>
        private static async Task<XElement> Write(OmemoManager from, JID to, String text)
            => from.Protocol.ToXml((await from.EncryptAsync([to], [new XElement("body", text)])).Element);

        private static async Task<String?> Read(OmemoManager by, JID own, XElement encrypted, JID from)
        {

            Assert.That(LegacyOmemoProtocol.TryRead(new XElement("message", encrypted), own, out var element), Is.True,
                        "the element could not even be read");

            return (await by.DecryptAsync(element!, from))?.Content.Single().Value;

        }

        /// <summary>
        /// This side of a recording, out of the storage it had at that moment.
        /// </summary>
        private static async Task WithRecording(LegacyOmemoRecording.Conversation  recording,
                                                Func<OmemoManager, Task>           check)
        {

            var path = Path.GetTempFileName();

            try
            {

                await File.WriteAllTextAsync(path, recording.Store);

                await check(Party(new OmemoFileStore(path), OurJid, () => throw new InvalidOperationException("Nobody writes here.")));

            }
            finally
            {
                File.Delete(path);
            }

        }

        private static OmemoBundle BundleOf(LegacyOmemoRecording.Conversation recording)
        {
            Assert.That(LegacyOmemoPep.TryReadBundle(XElement.Parse(recording.Bundle), out var bundle), Is.True);
            return bundle!;
        }

        #endregion


        #region WhatOldmemoWrote_IsRead()

        /// <summary>
        /// They began. The second message first: both bring the key exchange along.
        /// </summary>
        [Test]
        public Task WhatOldmemoWrote_IsRead()

            => WithRecording(LegacyOmemoRecording.TheyBegin, async we =>
               {

                   var messages = LegacyOmemoRecording.TheyBegin.Messages.Select(XElement.Parse).ToArray();

                   Assert.That(await Read(we, OurJid, messages[1], OracleJid), Is.EqualTo("At nine, rather."));
                   Assert.That(await Read(we, OurJid, messages[0], OracleJid), Is.EqualTo("Grüße aus Jena 🦄"));

               });

        #endregion

        #region WhatOldmemoAnswered_IsRead()

        /// <summary>
        /// We began, and they answer. Now the sender is not the one who began the
        /// session - that is where the order of the two identity keys shows.
        /// </summary>
        [Test]
        public Task WhatOldmemoAnswered_IsRead()

            => WithRecording(LegacyOmemoRecording.WeBegin, async we =>
               {

                   var messages = LegacyOmemoRecording.WeBegin.Messages.Select(XElement.Parse).ToArray();

                   Assert.That(await Read(we, OurJid, messages[0], OracleJid), Is.Null, "An empty message has nothing to show.");
                   Assert.That(await Read(we, OurJid, messages[1], OracleJid), Is.EqualTo("Grüße aus Jena 🦄"));
                   Assert.That(await Read(we, OurJid, messages[2], OracleJid), Is.EqualTo("At nine, rather."));

               });

        #endregion

        #region TheSignatureOfOldmemo_IsChecked()

        /// <summary>
        /// The sign of the identity key travels in the last bit of the signature.
        /// </summary>
        [Test]
        public void TheSignatureOfOldmemo_IsChecked()
        {

            var bundles = new[] { BundleOf(LegacyOmemoRecording.TheyBegin),
                                  BundleOf(LegacyOmemoRecording.WeBegin) };

            Assert.Multiple(() =>
            {

                Assert.That(bundles.Select(bundle => bundle.SignedPreKeySignature[^1] >> 7), Is.EqualTo(new[] { 1, 0 }),
                            "One of each, or half of this is not checked.");

                foreach (var bundle in bundles)
                {

                    Assert.That(OmemoProtocol.Legacy.SignatureIsValid(bundle), Is.True);

                    bundle.SignedPreKey[3] ^= 1;
                    Assert.That(OmemoProtocol.Legacy.SignatureIsValid(bundle), Is.False, "another signed prekey");
                    bundle.SignedPreKey[3] ^= 1;

                    bundle.SignedPreKeySignature[^1] ^= 0x80;
                    Assert.That(OmemoProtocol.Legacy.SignatureIsValid(bundle), Is.False, "the other sign");

                }

            });

        }

        #endregion

        #region WhatWasAltered_IsRefused(Where)

        [TestCase("key")]
        [TestCase("payload")]
        [TestCase("iv")]
        public Task WhatWasAltered_IsRefused(String Where)

            => WithRecording(LegacyOmemoRecording.TheyBegin, async we =>
               {

                   var message  = XElement.Parse(LegacyOmemoRecording.TheyBegin.Messages[0]);
                   var part     = message.Descendants(XName.Get(Where, Ns)).Single();
                   var genuine  = part.Value;
                   var data     = Convert.FromBase64String(genuine);

                   // In a key exchange the last bytes name the signed prekey, and
                   // the HMAC of the message ends before them.
                   data[Where == "key" ? ^8 : ^1] ^= 1;
                   part.Value   = Convert.ToBase64String(data);

                   Assert.That(await Read(we, OurJid, message, OracleJid), Is.Null);

               });

        #endregion

        #region AConversation_InAnyOrderAndWithRestarts()

        /// <summary>
        /// Back and forth, out of one file each, started anew all the time.
        /// </summary>
        [Test]
        public async Task AConversation_InAnyOrderAndWithRestarts()
        {

            var directory = Directory.CreateTempSubdirectory("omemo-legacy-");

            try
            {

                OmemoManager alice = null!, bob = null!;

                void Restart()
                {
                    alice = Party(new OmemoFileStore(Path.Combine(directory.FullName, "alice.json")), AliceJid, () => bob);
                    bob   = Party(new OmemoFileStore(Path.Combine(directory.FullName, "bob.json")),   BobJid,   () => alice);
                }

                Restart();

                var fingerprint  = alice.Fingerprint;
                var late         = await Write(alice, BobJid, "late");

                for (var round = 0; round < 4; round++)
                {

                    var first   = await Write(alice, BobJid, $"first {round}");
                    var second  = await Write(alice, BobJid, $"second {round}");
                    Restart();

                    Assert.That(await Read(bob, BobJid, second, AliceJid), Is.EqualTo($"second {round}"));
                    Assert.That(await Read(bob, BobJid, first,  AliceJid), Is.EqualTo($"first {round}"));
                    Restart();

                    var answer  = await Write(bob, AliceJid, $"answer {round}");
                    Restart();

                    Assert.That(await Read(alice, AliceJid, answer, BobJid), Is.EqualTo($"answer {round}"));

                }

                Assert.That(await Read(bob, BobJid, late, AliceJid), Is.EqualTo("late"));
                Assert.That(alice.Fingerprint, Is.EqualTo(fingerprint));

            }
            finally
            {
                directory.Delete(recursive: true);
            }

        }

        #endregion

        #region TheLastOfAChain_MayComeLate()

        /// <summary>
        /// The Signal library says for the length of a chain the number of its last
        /// message. Taken at its word, the key of that one would be lost.
        /// </summary>
        [Test]
        public void TheLastOfAChain_MayComeLate()
        {

            var secret   = RandomNumberGenerator.GetBytes(32);
            var data     = new Byte[66];
            var first    = Curve25519.GenerateKeyPair();
            var bob      = DoubleRatchet.InitiateAsReceiver(secret, first, OmemoProtocol.Legacy);
            var alice    = DoubleRatchet.InitiateAsSender  (secret, first.PublicKey, OmemoProtocol.Legacy);

            bob.Decrypt(alice.Encrypt([1], data), data);

            var late     = alice.Encrypt([2], data);

            alice.Decrypt(bob.Encrypt([3], data), data);

            // Two were written, and the library says 1.
            var state    = alice.Export();
            Assert.That(state.PreviousSendCount, Is.EqualTo(2));

            alice = DoubleRatchet.Import(state with { PreviousSendCount = 1 }, OmemoProtocol.Legacy);

            Assert.That(bob.Decrypt(alice.Encrypt([4], data), data), Is.EqualTo(new Byte[] { 4 }));
            Assert.That(bob.Decrypt(late,                     data), Is.EqualTo(new Byte[] { 2 }));

        }

        #endregion

        #region KeysSetAside_DoNotGrowWithoutEnd()

        /// <summary>
        /// Every new ratchet key starts the count of <see cref="DoubleRatchet.MaxSkip"/>
        /// again - in both versions.
        /// </summary>
        [Test]
        public void KeysSetAside_DoNotGrowWithoutEnd([Values] Boolean Legacy)
        {

            var protocol  = Legacy ? OmemoProtocol.Legacy : OmemoProtocol.Omemo2;
            var secret    = RandomNumberGenerator.GetBytes(32);
            var data      = new Byte[66];
            var first     = Curve25519.GenerateKeyPair();
            var bob       = DoubleRatchet.InitiateAsReceiver(secret, first, protocol);
            var alice     = DoubleRatchet.InitiateAsSender  (secret, first.PublicKey, protocol);

            RatchetMessage late = null!;

            for (var chain = 0; chain < 4; chain++)
            {

                for (var i = 0; i < 900; i++)
                    late = alice.Encrypt([1], data);

                bob.  Decrypt(alice.Encrypt([2], data), data);
                alice.Decrypt(bob.  Encrypt([3], data), data);

            }

            Assert.That(bob.Export().SkippedKeys, Has.Count.EqualTo(DoubleRatchet.MaxKept));
            Assert.That(bob.Decrypt(late, data),  Is.EqualTo(new Byte[] { 1 }), "It is the oldest that make room.");

            // A session from before there was this limit.
            var state     = bob.Export();
            var old       = state.SkippedKeys[0];

            bob = DoubleRatchet.Import(state with {
                                           SkippedKeys = [.. Enumerable.Range(0, 500).Select(i => old with { Number = (UInt32) (100000 + i) }),
                                                          .. state.SkippedKeys]
                                       },
                                       protocol);

            _ = alice.Encrypt([1], data);
            bob.Decrypt(alice.Encrypt([2], data), data);

            Assert.That(bob.Export().SkippedKeys, Has.Count.EqualTo(DoubleRatchet.MaxKept));

        }

        #endregion

        #region BothVersions_AreTheSameDevice()

        [Test]
        public void BothVersions_AreTheSameDevice()
        {

            var store   = new OmemoMemoryStore();
            var newer   = Newer(store, AliceJid);
            var older   = Party(store, AliceJid, () => null!, newer);

            Assert.Multiple(() =>
            {
                Assert.That(older.Identity.DeviceId,                Is.EqualTo(newer.Identity.DeviceId));
                Assert.That(older.Identity.IdentityKey.PublicKey,   Is.EqualTo(newer.Identity.IdentityKey.PublicKey));
                Assert.That(older.Identity.SignedPreKey.PublicKey,  Is.Not.EqualTo(newer.Identity.SignedPreKey.PublicKey));
                Assert.That(older.Identity.PublicIdentityKey,       Is.EqualTo(older.Identity.IdentityKey.PublicKey),
                            "The older version shows the key as it is, and the newer one in Ed25519 form.");
            });

            // A new device in the newer version is a new one in the older as well.
            store.SaveIdentity(OmemoIdentity.Create().Export());

            var replaced = Newer(store, AliceJid);

            Assert.That(Party(store, AliceJid, () => null!, replaced).Identity.DeviceId, Is.EqualTo(replaced.Identity.DeviceId));

        }

        #endregion

        #region AKeyRefusedInOneVersion_IsNotNewInTheOther()

        /// <summary>
        /// A device that is known with one identity key shows up in the older
        /// version with another one. Whoever pushes in between would otherwise only
        /// have to offer the older version.
        /// </summary>
        [Test]
        public async Task AKeyRefusedInOneVersion_IsNotNewInTheOther()
        {

            var store    = new OmemoMemoryStore();
            OmemoManager bob = null!;
            var newer    = Newer(store, AliceJid);
            var alice    = Party(store, AliceJid, () => bob, newer);
            bob          = Party(new OmemoMemoryStore(), BobJid, () => alice);

            var changes  = new List<OmemoIdentityChanged>();
            alice.OnIdentityChanged += (_, _, change, _) => { changes.Add(change); return Task.CompletedTask; };

            store.RecordIdentity(BobJid.ToString(), bob.Identity.DeviceId, OmemoIdentity.Create().PublicIdentityKey);

            var written  = await alice.EncryptAsync([BobJid], [new XElement("body", "Hello")]);

            Assert.Multiple(() =>
            {
                Assert.That(written.Element.Keys,        Does.Not.ContainKey(BobJid));
                Assert.That(written.NoOmemoFor(BobJid),  Is.False, "He does OMEMO - it is his key that is in doubt.");
            });

            Assert.That(await Read(alice, AliceJid, await Write(bob, AliceJid, "It is me"), BobJid), Is.Null);
            Assert.That(changes, Is.Not.Empty, "Somebody has to be told.");

            // The same key in its other form is the same key.
            store.SaveDevice(new OmemoDeviceRecord(BobJid.ToString(),
                                                   bob.Identity.DeviceId,
                                                   Curve25519.MontgomeryToEdwards(bob.Identity.IdentityKey.PublicKey),
                                                   OmemoTrust.Undecided,
                                                   DateTimeOffset.UtcNow));

            Assert.That((await alice.EncryptAsync([BobJid], [new XElement("body", "Hello")])).Element.Keys, Does.ContainKey(BobJid));

        }

        #endregion

        #region ADeviceDistrustedInOneVersion_IsNotWrittenToInTheOther()

        [Test]
        public async Task ADeviceDistrustedInOneVersion_IsNotWrittenToInTheOther()
        {

            var store  = new OmemoMemoryStore();
            OmemoManager bob = null!;
            var newer  = Newer(store, AliceJid);
            var alice  = Party(store, AliceJid, () => bob, newer);
            bob        = Party(new OmemoMemoryStore(), BobJid, () => alice);

            store.RecordIdentity(BobJid.ToString(),
                                 bob.Identity.DeviceId,
                                 Curve25519.MontgomeryToEdwards(bob.Identity.IdentityKey.PublicKey));

            Assert.That(newer.SetTrust(BobJid, bob.Identity.DeviceId, OmemoTrust.Distrusted), Is.True);

            Assert.That((await alice.EncryptAsync([BobJid], [new XElement("body", "Hello")])).Element.Keys, Does.Not.ContainKey(BobJid));

        }

        #endregion

        #region AnIVOfSixteenBytes_IsRead()

        /// <summary>
        /// Older clients draw 16 bytes, and not the 12 that are usual today.
        /// </summary>
        [Test]
        public void AnIVOfSixteenBytes_IsRead()
        {

            // AES-128-GCM over "Hello" with the key 00…0f and the IV 00…0f, from
            // the cryptography package of Python.
            var key      = Enumerable.Range(0, 16).Select(i => (Byte) i).ToArray();
            var element  = new OmemoEncryptedElement(1,
                                                     new Dictionary<JID, IReadOnlyList<OmemoKey>>(),
                                                     Convert.FromHexString("E2CDFFF2F6"),
                                                     key);

            var read     = OmemoProtocol.Legacy.Decrypt(element, [.. key, .. Convert.FromHexString("E3312D43DB6F7C4E549BA671B2F6E080")], BobJid);

            Assert.That(read!.Value.Content.Single().Value, Is.EqualTo("Hello"));

        }

        #endregion

        #region ABundle_ThereAndBack()

        [Test]
        public void ABundle_ThereAndBack()
        {

            var own  = OmemoIdentity.Create(protocol: OmemoProtocol.Legacy).Bundle();
            var xml  = LegacyOmemoPep.ToXml(own);

            // Number 0 would say "without a prekey" in the key exchange.
            xml.Element(XName.Get("prekeys", Ns))!.Elements().First().SetAttributeValue("preKeyId", 0);

            Assert.That(LegacyOmemoPep.TryReadBundle(xml, out var read), Is.True);

            Assert.Multiple(() =>
            {
                Assert.That(OmemoProtocol.Legacy.SignatureIsValid(read!),  Is.True);
                Assert.That(read!.IdentityKey,                             Is.EqualTo(own.IdentityKey));
                Assert.That(read.PreKeys,                                  Has.Count.EqualTo(own.PreKeys.Count - 1));
                Assert.That(read.PreKeys.Select(preKey => preKey.Id),      Has.None.EqualTo(0));
            });

        }

        #endregion

        #region NoOmemo_HoldsOnlyWhereBothAnswersSaySo(Newer, Older, NoOmemo)

        /// <summary>
        /// On this hangs whether a message goes out in the clear.
        /// </summary>
        [TestCase(PepLookup.Absent,  PepLookup.Absent,  true)]
        [TestCase(PepLookup.Absent,  PepLookup.Unknown, false)]
        [TestCase(PepLookup.Unknown, PepLookup.Absent,  false)]
        [TestCase(PepLookup.Unknown, PepLookup.Unknown, false)]
        public async Task NoOmemo_HoldsOnlyWhereBothAnswersSaySo(PepLookup Newer, PepLookup Older, Boolean NoOmemo)
        {

            async Task<OmemoEncryptionResult> Ask(PepLookup answer)
                => await new OmemoManager(new OmemoMemoryStore(),
                                          AliceJid,
                                          jid     => Task.FromResult<(OmemoDeviceList?, PepLookup)>((null, answer)),
                                          (_, _)  => Task.FromResult<(OmemoBundle?,     PepLookup)>((null, answer))).
                                 EncryptAsync([BobJid], [new XElement("body", "Hello")]);

            var newer    = await Ask(Newer);
            var older    = await Ask(Older);
            var skipped  = OmemoEncryptionResult.SkippedInBoth(newer, older);

            Assert.That((newer with { Skipped = skipped }).NoOmemoFor(BobJid), Is.EqualTo(NoOmemo));
            Assert.That(skipped.Count(device => device.Jid == BobJid),         Is.EqualTo(1), "He is one person.");

        }

        #endregion

    }

}
