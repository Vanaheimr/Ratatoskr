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
    /// XEP-0384, section 4.3: the key exchange goes along with every message
    /// until the other side has answered - and whoever is called reads it in
    /// the session that is already there.
    /// </summary>
    /// <remarks>
    /// Until D152 neither half happened. The exchange went out once, so a lost
    /// first message made every later one unreadable. And a repeated one was
    /// taken for a new session, which asked for a prekey the first had spent -
    /// so of two messages in a row from a client that keeps to the rule, the
    /// second was lost. Two clients of this house never noticed: neither
    /// repeated anything.
    /// </remarks>
    [TestFixture]
    public class OmemoKeyExchangeTests
    {

        #region Helper functions

        private static readonly JID AliceJid  = JID.Parse("alice@example.org");
        private static readonly JID BobJid    = JID.Parse("bob@example.org");

        /// <summary>
        /// A manager on a storage, talking to whoever is named at the time -
        /// a restart is then a second manager on the same storage.
        /// </summary>
        private static OmemoManager Party(IOmemoStore         store,
                                          JID                 own,
                                          Func<OmemoManager>  other)

            => new (store,
                    own,
                    _       => Task.FromResult<(OmemoDeviceList?, PepLookup)>(
                                   (new OmemoDeviceList([new OmemoDevice(other().Identity.DeviceId)]),
                                    PepLookup.Published)),
                    (_, _)  => Task.FromResult<(OmemoBundle?, PepLookup)>(
                                   (other().Identity.Bundle(), PepLookup.Published)));

        private static async Task<OmemoEncryptedElement> Write(OmemoManager from, JID to, String text)
            => (await from.EncryptAsync([to], [new XElement("body", text)])).Element;

        private static async Task<String?> Read(OmemoManager by, OmemoEncryptedElement message, JID from)
            => (await by.DecryptAsync(message, from))?.Content.
                                                       FirstOrDefault(e => e.Name.LocalName == "body")?.
                                                       Value;

        private static OmemoKey KeyFor(OmemoEncryptedElement message, JID jid, OmemoManager whom)
            => message.KeyFor(jid, whom.Identity.DeviceId)!;

        /// <summary>
        /// A storage of a client that keeps one session per device and forgets
        /// the one before - python-omemo is such a client.
        /// </summary>
        private sealed class OneSessionStore : IOmemoStore
        {

            private readonly OmemoMemoryStore _store = new();

            public OmemoIdentityState? LoadIdentity()
                => _store.LoadIdentity();

            public void SaveIdentity(OmemoIdentityState state)
                => _store.SaveIdentity(state);

            public OmemoSessionState? LoadSession(String bareJid, UInt32 deviceId)
                => _store.LoadSession(bareJid, deviceId);

            public void SaveSession(String bareJid, UInt32 deviceId, OmemoSessionState state)
                => _store.SaveSession(bareJid, deviceId, state with { Earlier = null });

            public IReadOnlyList<OmemoDeviceRecord> KnownDevices()
                => _store.KnownDevices();

            public void SaveDevice(OmemoDeviceRecord record)
                => _store.SaveDevice(record);

        }

        #endregion


        #region TheExchange_GoesAlongUntilAnAnswerComes()

        [Test]
        public async Task TheExchange_GoesAlongUntilAnAnswerComes()
        {

            OmemoManager alice = null!, bob = null!;
            alice = Party(new OmemoMemoryStore(), AliceJid, () => bob);
            bob   = Party(new OmemoMemoryStore(), BobJid,   () => alice);

            var announced = 0;
            bob.OnBundleChanged += (_, _, _) => { Interlocked.Increment(ref announced); return Task.CompletedTask; };

            var first   = await Write(alice, BobJid, "one");
            var second  = await Write(alice, BobJid, "two");
            var third   = await Write(alice, BobJid, "three");

            var exchanges = new[] { first, second, third }.
                                Select (message => KeyFor(message, BobJid, bob)).
                                ToArray();

            Assert.That(exchanges.Select(key => key.IsKeyExchange), Is.All.True,
                        "Nothing has come back, so whether the first one arrived is not known.");

            Assert.That(exchanges.Select(key => Convert.ToHexString(OmemoKeyExchange.Decode(key.Data).EphemeralKey)).
                                  Distinct().Count(),
                        Is.EqualTo(1),
                        "It is the same exchange again, not a new session every time.");

            Assert.That(new[] { await Read(bob, first,  AliceJid),
                                await Read(bob, second, AliceJid),
                                await Read(bob, third,  AliceJid) },
                        Is.EqualTo(new[] { "one", "two", "three" }));

            Assert.That(announced, Is.EqualTo(1),
                        "One session, one prekey: only the first of the three may spend one.");

            var answer = await Write(bob, AliceJid, "yes");

            Assert.That(KeyFor(answer, AliceJid, alice).IsKeyExchange, Is.False,
                        "Bob did not begin this session and has nothing to announce.");

            Assert.That(await Read(alice, answer, BobJid), Is.EqualTo("yes"));

            var fourth = await Write(alice, BobJid, "four");

            Assert.That(KeyFor(fourth, BobJid, bob).IsKeyExchange, Is.False,
                        "Bob has answered; from here on it would only be ballast.");

            Assert.That(await Read(bob, fourth, AliceJid), Is.EqualTo("four"));

        }

        #endregion

        #region ALostFirstMessage_DoesNotTakeTheLaterOnesAlong()

        /// <summary>
        /// What the repetition is for. The first one arrives late here and not
        /// never, so that it is checked too: a straggler is still readable.
        /// </summary>
        [Test]
        public async Task ALostFirstMessage_DoesNotTakeTheLaterOnesAlong()
        {

            OmemoManager alice = null!, bob = null!;
            alice = Party(new OmemoMemoryStore(), AliceJid, () => bob);
            bob   = Party(new OmemoMemoryStore(), BobJid,   () => alice);

            var late    = await Write(alice, BobJid, "one");
            var second  = await Write(alice, BobJid, "two");
            var third   = await Write(alice, BobJid, "three");

            Assert.That(await Read(bob, second, AliceJid), Is.EqualTo("two"));
            Assert.That(await Read(bob, late,   AliceJid), Is.EqualTo("one"));
            Assert.That(await Read(bob, third,  AliceJid), Is.EqualTo("three"));

        }

        #endregion

        #region BothHalves_SurviveARestart()

        /// <summary>
        /// Both sides are started anew after every message, out of a file.
        /// </summary>
        [Test]
        public async Task BothHalves_SurviveARestart()
        {

            var directory = Directory.CreateTempSubdirectory("omemo-exchange-");

            try
            {

                OmemoManager alice = null!, bob = null!;

                void Restart()
                {
                    alice = Party(new OmemoFileStore(Path.Combine(directory.FullName, "alice.json")), AliceJid, () => bob);
                    bob   = Party(new OmemoFileStore(Path.Combine(directory.FullName, "bob.json")),   BobJid,   () => alice);
                }

                Restart();

                foreach (var text in new[] { "one", "two", "three" })
                {

                    var message = await Write(alice, BobJid, text);

                    Assert.That(KeyFor(message, BobJid, bob).IsKeyExchange, Is.True, text);
                    Assert.That(await Read(bob, message, AliceJid),         Is.EqualTo(text));

                    Restart();

                }

                Assert.That(await Read(alice, await Write(bob, AliceJid, "yes"), BobJid), Is.EqualTo("yes"));

                Restart();

                Assert.That(KeyFor(await Write(alice, BobJid, "four"), BobJid, bob).IsKeyExchange, Is.False,
                            "That an answer has come has to be remembered as well.");

            }
            finally
            {
                directory.Delete(recursive: true);
            }

        }

        #endregion

        #region AnEmptyAnswer_EndsTheRepetition()

        /// <summary>
        /// Section 6: the side called answers a key exchange with an empty
        /// message - no payload, 32 zero bytes, no key exchange of its own.
        /// </summary>
        /// <remarks>
        /// That is what the answer looks like from most clients, and it used to
        /// throw: a message without a payload was taken for a key exchange
        /// without looking.
        /// </remarks>
        [Test]
        public async Task AnEmptyAnswer_EndsTheRepetition()
        {

            var bobsStore = new OmemoMemoryStore();

            OmemoManager alice = null!, bob = null!;
            alice = Party(new OmemoMemoryStore(), AliceJid, () => bob);
            bob   = Party(bobsStore,              BobJid,   () => alice);

            Assert.That(await Read(bob, await Write(alice, BobJid, "one"), AliceJid), Is.EqualTo("one"));

            // This client sends no empty messages, so one is put together here.
            var session  = bobsStore.LoadSession(AliceJid.ToString(), alice.Identity.DeviceId)!;
            var ratchet  = DoubleRatchet.Import(session.Ratchet);
            var empty    = OmemoWireFormat.Encode(ratchet.Encrypt(new Byte[32], session.AssociatedData));

            bobsStore.SaveSession(AliceJid.ToString(), alice.Identity.DeviceId,
                                  session with { Ratchet = ratchet.Export() });

            var answer = new OmemoEncryptedElement(
                             bob.Identity.DeviceId,
                             new Dictionary<JID, IReadOnlyList<OmemoKey>> {
                                 [AliceJid] = [new OmemoKey(alice.Identity.DeviceId, empty, false)]
                             },
                             null);

            Assert.That(await alice.DecryptAsync(answer, BobJid), Is.Null,
                        "There is nothing in it to show.");

            var second = await Write(alice, BobJid, "two");

            Assert.That(KeyFor(second, BobJid, bob).IsKeyExchange, Is.False,
                        "It was an answer all the same.");

            Assert.That(await Read(bob, second, AliceJid), Is.EqualTo("two"));

        }

        #endregion

        #region ASessionStoredWithoutItsOrigin_IsRecognisedByItsMessages()

        /// <summary>
        /// A storage from before the origin was written down: the sender goes on
        /// repeating, and that has to be readable after the update too.
        /// </summary>
        [Test]
        public async Task ASessionStoredWithoutItsOrigin_IsRecognisedByItsMessages()
        {

            var bobsStore = new OmemoMemoryStore();

            OmemoManager alice = null!, bob = null!;
            alice = Party(new OmemoMemoryStore(), AliceJid, () => bob);
            bob   = Party(bobsStore,              BobJid,   () => alice);

            Assert.That(await Read(bob, await Write(alice, BobJid, "one"), AliceJid), Is.EqualTo("one"));

            OmemoSessionState Session()
                => bobsStore.LoadSession(AliceJid.ToString(), alice.Identity.DeviceId)!;

            bobsStore.SaveSession(AliceJid.ToString(), alice.Identity.DeviceId,
                                  Session() with { Origin = null });

            Assert.That(await Read(bob, await Write(alice, BobJid, "two"), AliceJid), Is.EqualTo("two"));

            Assert.That(Session().Origin, Is.Not.Null,
                        "And from then on it is known.");

        }

        #endregion

        #region AReplayedExchange_IsRefusedAndHarmsNothing()

        /// <summary>
        /// Recognising the exchange must not make a message readable twice.
        /// </summary>
        [Test]
        public async Task AReplayedExchange_IsRefusedAndHarmsNothing()
        {

            OmemoManager alice = null!, bob = null!;
            alice = Party(new OmemoMemoryStore(), AliceJid, () => bob);
            bob   = Party(new OmemoMemoryStore(), BobJid,   () => alice);

            var first   = await Write(alice, BobJid, "one");
            var second  = await Write(alice, BobJid, "two");

            Assert.That(await Read(bob, first,  AliceJid), Is.EqualTo("one"));
            Assert.That(await Read(bob, first,  AliceJid), Is.Null, "The same message a second time.");
            Assert.That(await Read(bob, second, AliceJid), Is.EqualTo("two"),
                        "And the session has to have come through that unharmed.");

        }

        #endregion

        #region AnotherExchange_BeginsAnotherSession()

        /// <summary>
        /// The other half of the comparison: a sender who has lost the session
        /// begins a new one, and that one replaces the old.
        /// </summary>
        [Test]
        public async Task AnotherExchange_BeginsAnotherSession()
        {

            var alicesStore = new OmemoMemoryStore();

            OmemoManager alice = null!, bob = null!;
            alice = Party(alicesStore,            AliceJid, () => bob);
            bob   = Party(new OmemoMemoryStore(), BobJid,   () => alice);

            Assert.That(await Read(bob, await Write(alice, BobJid, "one"), AliceJid), Is.EqualTo("one"));

            // The same device with the same keys, and no session any more.
            var withoutSessions = new OmemoMemoryStore();
            withoutSessions.SaveIdentity(alicesStore.LoadIdentity()!);
            alice = Party(withoutSessions, AliceJid, () => bob);

            Assert.That(await Read(bob, await Write(alice, BobJid, "two"),   AliceJid), Is.EqualTo("two"));
            Assert.That(await Read(bob, await Write(alice, BobJid, "three"), AliceJid), Is.EqualTo("three"));

            Assert.That(await Read(alice, await Write(bob, AliceJid, "yes"), BobJid), Is.EqualTo("yes"),
                        "Bob answers in the new session and not in the one that is gone.");

        }

        #endregion


        #region TwoWhoBeginAtOnce_GoOnReadingEachOther()

        /// <summary>
        /// Both write before either has read anything, and go on like that: the
        /// messages cross again in every round.
        /// </summary>
        /// <remarks>
        /// Until D153 the first two arrived and nothing after them did. Each
        /// side took over the session the other had begun and threw its own
        /// away - the very one the other side had just taken over.
        /// </remarks>
        [Test]
        public async Task TwoWhoBeginAtOnce_GoOnReadingEachOther()
        {

            OmemoManager alice = null!, bob = null!;
            alice = Party(new OmemoMemoryStore(), AliceJid, () => bob);
            bob   = Party(new OmemoMemoryStore(), BobJid,   () => alice);

            for (var round = 1; round <= 5; round++)
            {

                var fromAlice  = await Write(alice, BobJid,   $"a{round}");
                var fromBob    = await Write(bob,   AliceJid, $"b{round}");

                Assert.That(await Read(bob,   fromAlice, AliceJid), Is.EqualTo($"a{round}"));
                Assert.That(await Read(alice, fromBob,   BobJid),   Is.EqualTo($"b{round}"));

            }

        }

        #endregion

        #region TwoWhoBeganAtOnce_EndUpInOneSession()

        /// <summary>
        /// As soon as one of them answers the other, both write in the same
        /// session, and the key exchange stops going along.
        /// </summary>
        [Test]
        public async Task TwoWhoBeganAtOnce_EndUpInOneSession()
        {

            var alicesStore  = new OmemoMemoryStore();
            var bobsStore    = new OmemoMemoryStore();

            OmemoManager alice = null!, bob = null!;
            alice = Party(alicesStore, AliceJid, () => bob);
            bob   = Party(bobsStore,   BobJid,   () => alice);

            // Two each, so that the exchange comes a second time after the
            // session it belongs to has already been replaced.
            var a1 = await Write(alice, BobJid,   "a1");
            var a2 = await Write(alice, BobJid,   "a2");
            var b1 = await Write(bob,   AliceJid, "b1");
            var b2 = await Write(bob,   AliceJid, "b2");

            Assert.That(await Read(alice, b1, BobJid),   Is.EqualTo("b1"));
            Assert.That(await Read(bob,   a1, AliceJid), Is.EqualTo("a1"));
            Assert.That(await Read(alice, b2, BobJid),   Is.EqualTo("b2"));
            Assert.That(await Read(bob,   a2, AliceJid), Is.EqualTo("a2"));

            var question  = await Write(alice, BobJid, "a3");
            Assert.That(await Read(bob, question, AliceJid), Is.EqualTo("a3"));

            var answer    = await Write(bob, AliceJid, "b3");
            Assert.That(await Read(alice, answer, BobJid),   Is.EqualTo("b3"));

            String InFront(OmemoMemoryStore store, JID jid, OmemoManager whom)
                => Convert.ToHexString(store.LoadSession(jid.ToString(), whom.Identity.DeviceId)!.Origin!.EphemeralKey);

            Assert.That(InFront(bobsStore, AliceJid, alice), Is.EqualTo(InFront(alicesStore, BobJid, bob)),
                        "They read each other, but each still writes in a session of its own.");

            Assert.That(new[] { KeyFor(await Write(alice, BobJid,   "a4"), BobJid,   bob).  IsKeyExchange,
                                KeyFor(await Write(bob,   AliceJid, "b4"), AliceJid, alice).IsKeyExchange },
                        Is.All.False);

        }

        #endregion

        #region TwoWhoBeginAtOnce_SurviveARestart()

        [Test]
        public async Task TwoWhoBeginAtOnce_SurviveARestart()
        {

            var directory = Directory.CreateTempSubdirectory("omemo-crossing-");

            try
            {

                OmemoManager alice = null!, bob = null!;

                void Restart()
                {
                    alice = Party(new OmemoFileStore(Path.Combine(directory.FullName, "alice.json")), AliceJid, () => bob);
                    bob   = Party(new OmemoFileStore(Path.Combine(directory.FullName, "bob.json")),   BobJid,   () => alice);
                }

                Restart();

                for (var round = 1; round <= 3; round++)
                {

                    var fromAlice  = await Write(alice, BobJid,   $"a{round}");
                    var fromBob    = await Write(bob,   AliceJid, $"b{round}");

                    Restart();

                    Assert.That(await Read(bob,   fromAlice, AliceJid), Is.EqualTo($"a{round}"));
                    Assert.That(await Read(alice, fromBob,   BobJid),   Is.EqualTo($"b{round}"));

                    Restart();

                }

            }
            finally
            {
                directory.Delete(recursive: true);
            }

        }

        #endregion

        #region SomebodyWhoKeepsOneSession_IsFollowedIntoIt()

        /// <summary>
        /// The other side has replaced its session and kept nothing. What it
        /// writes next shows which one it is in, and from then on so are we.
        /// </summary>
        [Test]
        public async Task SomebodyWhoKeepsOneSession_IsFollowedIntoIt()
        {

            OmemoManager alice = null!, bob = null!;
            alice = Party(new OmemoMemoryStore(), AliceJid, () => bob);
            bob   = Party(new OneSessionStore(),  BobJid,   () => alice);

            var fromAlice  = await Write(alice, BobJid,   "a1");
            var fromBob    = await Write(bob,   AliceJid, "b1");

            Assert.That(await Read(bob,   fromAlice, AliceJid), Is.EqualTo("a1"));
            Assert.That(await Read(alice, fromBob,   BobJid),   Is.EqualTo("b1"));

            Assert.That(await Read(alice, await Write(bob,   AliceJid, "b2"), BobJid),   Is.EqualTo("b2"));
            Assert.That(await Read(bob,   await Write(alice, BobJid,   "a2"), AliceJid), Is.EqualTo("a2"),
                        "Alice has read Bob in the session he kept, and answers in one he has not.");

        }

        #endregion

        #region AStragglerOfAReplacedSession_IsStillReadable()

        /// <summary>
        /// The other side begins anew while something is still under way. What
        /// it wrote before is read all the same - once.
        /// </summary>
        [Test]
        public async Task AStragglerOfAReplacedSession_IsStillReadable()
        {

            var alicesStore = new OmemoMemoryStore();

            OmemoManager alice = null!, bob = null!;
            alice = Party(alicesStore,            AliceJid, () => bob);
            bob   = Party(new OmemoMemoryStore(), BobJid,   () => alice);

            Assert.That(await Read(bob,   await Write(alice, BobJid,   "one"), AliceJid), Is.EqualTo("one"));
            Assert.That(await Read(alice, await Write(bob,   AliceJid, "yes"), BobJid),   Is.EqualTo("yes"));

            var late = await Write(alice, BobJid, "two");

            Assert.That(KeyFor(late, BobJid, bob).IsKeyExchange, Is.False,
                        "It has nothing with it that says where it belongs.");

            var withoutSessions = new OmemoMemoryStore();
            withoutSessions.SaveIdentity(alicesStore.LoadIdentity()!);
            alice = Party(withoutSessions, AliceJid, () => bob);

            Assert.That(await Read(bob, await Write(alice, BobJid, "three"), AliceJid), Is.EqualTo("three"));
            Assert.That(await Read(bob, late,                                AliceJid), Is.EqualTo("two"));
            Assert.That(await Read(bob, late,                                AliceJid), Is.Null, "A second time.");
            Assert.That(await Read(bob, await Write(alice, BobJid, "four"),  AliceJid), Is.EqualTo("four"),
                        "And what comes in the new one is read as before.");

        }

        #endregion

        #region NotEverySessionIsKept()

        /// <summary>
        /// The number of earlier sessions has a limit, and the oldest go first.
        /// </summary>
        [Test]
        public async Task NotEverySessionIsKept()
        {

            var bobsStore = new OmemoMemoryStore();
            var identity  = new OmemoMemoryStore();

            OmemoManager alice = null!, bob = null!;
            alice = Party(identity,  AliceJid, () => bob);
            bob   = Party(bobsStore, BobJid,   () => alice);

            var late = new List<OmemoEncryptedElement>();

            // One more than fit: the one in front, those behind it, and the
            // one that has to go.
            for (var i = 0; i < OmemoSessionState.MaxEarlier + 2; i++)
            {

                var fresh = new OmemoMemoryStore();
                fresh.SaveIdentity(identity.LoadIdentity()!);
                alice = Party(fresh, AliceJid, () => bob);

                Assert.That(await Read(bob, await Write(alice, BobJid, "hello"), AliceJid), Is.EqualTo("hello"));

                late.Add(await Write(alice, BobJid, $"late {i}"));

            }

            var kept = bobsStore.LoadSession(AliceJid.ToString(), alice.Identity.DeviceId)!;

            Assert.That(kept.Earlier,                                Has.Count.EqualTo(OmemoSessionState.MaxEarlier));
            Assert.That(kept.Earlier!.Select(each => each.Earlier),  Is.All.Null,
                        "An earlier session that brings its own earlier ones along never ends.");

            Assert.That(await Read(bob, late[0], AliceJid), Is.Null);

            for (var i = 1; i < late.Count; i++)
                Assert.That(await Read(bob, late[i], AliceJid), Is.EqualTo($"late {i}"));

        }

        #endregion

    }

}
