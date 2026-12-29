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

using System.Collections.Concurrent;
using System.Xml.Linq;

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Ratatoskr;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Tests
{

    /// <summary>
    /// XEP-0045: a room, and everybody in it.
    /// </summary>
    /// <remarks>
    /// The manager is driven directly here rather than over a connection,
    /// because this project's own test server has no room service and a room is
    /// not something a client can simulate for itself. What that buys is
    /// determinism: every stanza a real service would send can be put in
    /// exactly, including the ones that are hard to provoke - a nickname the
    /// service assigns instead of the one asked for, a kick, a ban, a room
    /// shutting down.
    ///
    /// <b>What it does not buy is any evidence that a real room agrees.</b> Both
    /// halves here are the same code, which is the finding of D62 to D65 all
    /// over again. The answer to that lies next door in
    /// <c>XMPPConformanceTests</c>, against the room service of Prosody and of
    /// ejabberd.
    /// </remarks>
    [TestFixture]
    public class MultiUserChatTests
    {

        #region Data

        private static readonly JID Room = JID.Parse("chat@conference.example");

        private MucManager                 _muc     = null!;
        private ConcurrentQueue<String>    _sent    = null!;
        private ConcurrentQueue<XElement>  _asked   = null!;
        private String                     _answer  = "result";

        #endregion

        #region SetUp

        [SetUp]
        public void SetUp()
        {
            _sent   = new ConcurrentQueue<String>();
            _asked  = new ConcurrentQueue<XElement>();
            _answer = "result";

            _muc    = new MucManager(

                          xml => { _sent.Enqueue(xml); return Task.CompletedTask; },

                          // A room that answers whatever the test tells it to.
                          // The refusal matters as much as the result here: not
                          // being a moderator is the ordinary case, and a client
                          // that reports it as success has thrown nobody out.
                          (to, type, payload, ct) =>
                          {
                              _asked.Enqueue(payload);
                              return Task.FromResult<XElement?>(
                                         XElement.Parse($"<iq xmlns='jabber:client' type='{_answer}' from='{to}'/>"));
                          }

                      );
        }

        #endregion

        #region Helper functions

        /// <summary>
        /// A presence as a room writes one.
        /// </summary>
        private static XElement Presence(String   nick,
                                         String?  type         = null,
                                         String   affiliation  = "none",
                                         String   role         = "participant",
                                         String?  realJid      = null,
                                         String?  newNick      = null,
                                         String?  reason       = null,
                                         params Int32[] status)
        {

            var codes = String.Concat(status.Select(code =>
                            $"<status code='{code}'/>"));

            var item = $"<item affiliation='{affiliation}' role='{role}'" +
                       (realJid is not null ? $" jid='{realJid}'" : "") +
                       (newNick is not null ? $" nick='{newNick}'" : "") +
                       (reason  is not null
                            ? $"><reason>{reason}</reason></item>"
                            : "/>");

            return XElement.Parse(
                       $"<presence xmlns='jabber:client' from='{Room}/{nick}' to='me@example/home'" +
                       (type is not null ? $" type='{type}'" : "") + ">" +
                           $"<x xmlns='http://jabber.org/protocol/muc#user'>{item}{codes}</x>" +
                       "</presence>");

        }

        /// <summary>
        /// Puts a presence in the way the connection would.
        /// </summary>
        private Task<Boolean> Deliver(XElement presence)
            => _muc.ProcessPresenceAsync(presence,
                                         JID.Parse(presence.Attr("from")!),
                                         presence.Attr("type") ?? "available");

        /// <summary>
        /// Enters the room and answers the join the way a service would: two
        /// occupants, then our own presence.
        /// </summary>
        private async Task<MucJoinOutcome> JoinAsync(String nick = "me", params Int32[] selfStatus)
        {

            var joining = _muc.JoinAsync(Room, nick);

            await Deliver(Presence("alice", affiliation: "owner",  role: "moderator"));
            await Deliver(Presence("bob",   affiliation: "member", role: "participant"));
            await Deliver(Presence(nick, status: selfStatus.Length > 0
                                                     ? selfStatus
                                                     : [MucStatus.Self]));

            return await joining;

        }

        #endregion


        #region TheJoinPresenceSaysItIsOne()

        /// <summary>
        /// The <c>&lt;x/&gt;</c> is what makes this a join.
        /// </summary>
        /// <remarks>
        /// Without it, section 7.2.2 lets the service refuse - and several do.
        /// A client that leaves it out works against the one server that is
        /// lenient and against nothing else.
        /// </remarks>
        [Test]
        public async Task TheJoinPresenceSaysItIsOne()
        {

            _ = _muc.JoinAsync(Room, "me", password: "sesame", historyMaxStanzas: 0);

            await Task.Delay(50);

            Assert.That(_sent.TryDequeue(out var presence), Is.True, "Nothing was sent at all.");

            Assert.Multiple(() =>
            {

                Assert.That(presence, Does.Contain("to='chat@conference.example/me'"),
                            "A join goes to the address one wants to be known by, not to the room.");

                Assert.That(presence, Does.Contain("<x xmlns='http://jabber.org/protocol/muc'"),
                            "Without the <x/> this is an ordinary presence to an address that " +
                            "happens to be a room, and a service may refuse it.");

                Assert.That(presence, Does.Contain("<password>sesame</password>"));

                Assert.That(presence, Does.Contain("maxstanzas='0'"));

            });

        }

        #endregion

        #region TheJoinEndsWithOnesOwnPresence()

        /// <summary>
        /// A room sends the occupants first and one's own presence last.
        /// </summary>
        /// <remarks>
        /// Which is why the join waits for status 110 rather than for the
        /// nickname it asked for: at 110 the list of who is present is complete,
        /// and that is what a caller needs to go on.
        /// </remarks>
        [Test]
        public async Task TheJoinEndsWithOnesOwnPresence()
        {

            var outcome = await JoinAsync();

            Assert.Multiple(() =>
            {

                Assert.That(outcome.Joined, Is.True, "The join did not finish.");

                Assert.That(outcome.Room!.State, Is.EqualTo(MucRoomState.Joined));

                Assert.That(outcome.Room.Occupants.Count, Is.EqualTo(3),
                            "The occupants that arrived before our own presence were not kept.");

                Assert.That(outcome.Room.Occupants["alice"].Role, Is.EqualTo(MucRole.Moderator));

                Assert.That(outcome.Room.Occupants["alice"].Affiliation, Is.EqualTo(MucAffiliation.Owner));

                Assert.That(outcome.Room.Me, Is.Not.Null,
                            "The room does not know what we are in it.");

            });

        }

        #endregion

        #region APresenceThatSaysNothingAboutItsOccupant_IsStillSomebodyThere(extension)

        /// <summary>
        /// An occupant whose presence comes without an <c>&lt;item/&gt;</c>, or
        /// without the whole <c>&lt;x/&gt;</c>, is present all the same.
        /// </summary>
        /// <remarks>
        /// Section 7.2.2 has the service say role and affiliation, so this is a
        /// room that does not keep to it - and what it writes is not ours to
        /// decide. The fallback for it had been there from the start and never
        /// ran: <c>info?.Item with { ... } ?? ...</c> copies first and falls
        /// back second, so the missing item ended in a NullReferenceException.
        /// The compiler had said so all along, as a warning.
        /// </remarks>
        [TestCase("")]
        [TestCase("<x xmlns='http://jabber.org/protocol/muc#user'/>")]
        public async Task APresenceThatSaysNothingAboutItsOccupant_IsStillSomebodyThere(String extension)
        {

            var outcome = await JoinAsync();

            Assert.That(await Deliver(XElement.Parse(
                                  $"<presence xmlns='jabber:client' from='{Room}/carol' to='me@example/home'>" +
                                      $"<show>away</show>{extension}" +
                                  "</presence>")),
                        Is.True,
                        "it came from the room and is therefore the room's");

            var carol = outcome.Room!.Get("carol");

            Assert.That(carol, Is.Not.Null, "she is in the room, whatever else was left out");

            Assert.Multiple(() =>
            {
                Assert.That(carol!.Role,        Is.EqualTo(MucRole.None),        "nothing was said, so nothing is claimed");
                Assert.That(carol.Affiliation,  Is.EqualTo(MucAffiliation.None));
                Assert.That(carol.Show,         Is.EqualTo("away"));
            });

        }

        #endregion

        #region AnAssignedNicknameIsTheOneThatHolds()

        /// <summary>
        /// Status 210: the service gave us a different name than we asked for.
        /// </summary>
        /// <remarks>
        /// <b>What comes back holds</b>, and a client that keeps the name it
        /// asked for addresses every later message under a nickname that is
        /// somebody else's or nobody's. It is also why the join waits for the
        /// status code instead of comparing nicknames: the one that arrives is
        /// not the one that was sent.
        /// </remarks>
        [Test]
        public async Task AnAssignedNicknameIsTheOneThatHolds()
        {

            var joining = _muc.JoinAsync(Room, "me");

            await Deliver(Presence("me-2", status: [MucStatus.Self, MucStatus.NickAssigned]));

            var outcome = await joining;

            Assert.Multiple(() =>
            {

                Assert.That(outcome.Joined, Is.True);

                Assert.That(outcome.Room!.Nick, Is.EqualTo("me-2"),
                            "The room calls us something else, and this client still thinks it is " +
                            "called what it asked to be called.");

                Assert.That(outcome.Room.SelfAddress.ToString(),
                            Is.EqualTo("chat@conference.example/me-2"));

            });

        }

        #endregion

        #region ARefusalEndsTheJoinWithTheReason()

        /// <summary>
        /// A room that will not let us in answers with an error presence.
        /// </summary>
        /// <remarks>
        /// <b>And the room must not stay in the table afterwards.</b> That is
        /// the expensive half: the table is what decides whether a presence from
        /// that address goes to the room or into the roster, so a room left
        /// behind after a refusal swallows every presence from that address for
        /// the rest of the session.
        /// </remarks>
        [Test]
        public async Task ARefusalEndsTheJoinWithTheReason()
        {

            var joining = _muc.JoinAsync(Room, "me");

            await _muc.ProcessPresenceAsync(
                      XElement.Parse(
                          $"<presence xmlns='jabber:client' from='{Room}/me' to='me@example/home' type='error'>" +
                              "<error type='cancel'>" +
                                  "<conflict xmlns='urn:ietf:params:xml:ns:xmpp-stanzas'/>" +
                              "</error>" +
                          "</presence>"),
                      JID.Parse($"{Room}/me"),
                      "error");

            var outcome = await joining;

            Assert.Multiple(() =>
            {

                Assert.That(outcome.Joined,  Is.False);
                Assert.That(outcome.TimedOut, Is.False, "A refusal is not the same as no answer.");

                Assert.That(outcome.Refusal!.Condition, Is.EqualTo("conflict"),
                            "The reason is the whole of what a caller can act on: a taken nickname " +
                            "is worth trying again with another, a ban is not.");

                Assert.That(_muc.IsRoom(Room), Is.False,
                            "The refused room stayed in the table, so every presence from that " +
                            "address is now kept out of the roster for good.");

            });

        }

        #endregion

        #region ARenameKeepsTheRole()

        /// <summary>
        /// Status 303: somebody is called something else from now on.
        /// </summary>
        /// <remarks>
        /// It arrives as an <c>unavailable</c> presence, and read as a departure
        /// it empties the room of everybody who ever renamed themselves.
        ///
        /// The occupant is carried over rather than re-created: affiliation and
        /// role belong to the person and do not change because the label did.
        /// </remarks>
        [Test]
        public async Task ARenameKeepsTheRole()
        {

            await JoinAsync();

            var renamed = new ConcurrentQueue<(String Old, String New, Boolean Self)>();
            _muc.OnOccupantRenamed += (t, s, room, oldNick, newNick, isSelf, ct) =>
            {
                renamed.Enqueue((oldNick, newNick, isSelf));
                return Task.CompletedTask;
            };

            await Deliver(Presence("alice", type: "unavailable", affiliation: "owner", role: "none",
                                   newNick: "alice2", status: [MucStatus.NickChanged]));

            var room = _muc.Room(Room)!;

            Assert.Multiple(() =>
            {

                Assert.That(room.Occupants.ContainsKey("alice"), Is.False);

                Assert.That(room.Occupants.ContainsKey("alice2"), Is.True,
                            "A rename was read as a departure, so the room is now missing somebody " +
                            "who never left.");

                Assert.That(room.Occupants["alice2"].Role, Is.EqualTo(MucRole.Moderator),
                            "The moderator lost the role by changing their name.");

                Assert.That(renamed.Count, Is.EqualTo(1));

            });

        }

        #endregion

        #region OurOwnRenameChangesWhatWeAreCalled()

        /// <summary>
        /// The same stanza about ourselves changes our own name in the room.
        /// </summary>
        [Test]
        public async Task OurOwnRenameChangesWhatWeAreCalled()
        {

            await JoinAsync();

            await Deliver(Presence("me", type: "unavailable", role: "none",
                                   newNick: "me-too",
                                   status: [MucStatus.NickChanged, MucStatus.Self]));

            Assert.That(_muc.Room(Room)!.Nick, Is.EqualTo("me-too"));

        }

        #endregion

        #region BeingKickedIsNotTheSameAsLeaving()

        /// <summary>
        /// Four different things, one stanza, and the number tells them apart.
        /// </summary>
        /// <remarks>
        /// An <c>unavailable</c> presence about oneself is leaving (nothing),
        /// being kicked (307), being banned (301) or the service shutting down
        /// (332). A client that does not read the codes reports all four as
        /// "you have left the room", and the one thing a person needs to know -
        /// whether coming back is worth trying - is the one thing it drops.
        /// </remarks>
        [Test]
        public async Task BeingKickedIsNotTheSameAsLeaving()
        {

            await JoinAsync();

            MucUserInfo? why = null;
            _muc.OnRoomLeft += (t, s, room, info, ct) => { why = info; return Task.CompletedTask; };

            await Deliver(Presence("me", type: "unavailable", role: "none",
                                   reason: "Enough of that.",
                                   status: [MucStatus.Self, MucStatus.Kicked]));

            Assert.Multiple(() =>
            {

                Assert.That(why, Is.Not.Null, "Nobody was told we are out of the room.");

                Assert.That(why!.Has(MucStatus.Kicked), Is.True,
                            "A kick arrived as an ordinary departure.");

                Assert.That(why.Reason, Is.EqualTo("Enough of that."));

                Assert.That(_muc.IsRoom(Room), Is.False,
                            "The room stayed in the table after we were thrown out of it.");

            });

        }

        #endregion

        #region NoLongerAMemberIsNotTheRoomBecomingMembersOnly(Code)

        /// <summary>
        /// 321 is about the person and 322 about the room.
        /// </summary>
        /// <remarks>
        /// Written as the numbers of the specification and not as the names of
        /// this library: the names were on the wrong numbers, and a test that
        /// uses them agrees with whatever they stand for.
        /// </remarks>
        [TestCase(321)]
        [TestCase(322)]
        public async Task NoLongerAMemberIsNotTheRoomBecomingMembersOnly(Int32 Code)
        {

            await JoinAsync();

            MucUserInfo? why = null;
            _muc.OnRoomLeft += (t, s, room, info, ct) => { why = info; return Task.CompletedTask; };

            await Deliver(Presence("me", type: "unavailable", role: "none", status: [110, Code]));

            Assert.That(why, Is.Not.Null, "Nobody was told we are out of the room.");

            Assert.Multiple(() =>
            {
                Assert.That(why!.Has(MucStatus.RemovedByAffiliationChange), Is.EqualTo(Code == 321));
                Assert.That(why!.Has(MucStatus.MembersOnly),                Is.EqualTo(Code == 322));
            });

        }

        #endregion

        #region ARoomSaysWhenItStopsShowingAddresses()

        /// <summary>
        /// Whether a room names its occupants can change while one is in it, in
        /// both directions - and it decides whether anything there can be
        /// encrypted.
        /// </summary>
        /// <remarks>
        /// 173 was not known, so the lock stayed on in a room that had stopped
        /// naming its occupants. A moderator still sees every address there and
        /// goes on encrypting, and whoever comes in afterwards cannot tell who
        /// wrote it and reads nothing.
        /// </remarks>
        [Test]
        public async Task ARoomSaysWhenItStopsShowingAddresses()
        {

            var joining = _muc.JoinAsync(Room, "me");

            await Deliver(Presence("bob", realJid: "bob@example.org/phone"));
            await Deliver(Presence("me", role: "moderator", status: [110, 100]));

            var room = (await joining).Room!;

            Task<Boolean> Reconfigured(Int32 Code)
                => _muc.ProcessMessageAsync(
                       XElement.Parse($"<message xmlns='jabber:client' from='{Room}' to='me@example/home' type='groupchat'>" +
                                      $"<x xmlns='http://jabber.org/protocol/muc#user'><status code='{Code}'/></x></message>"),
                       JID.Parse($"{Room}")
                   );

            Assert.That(OmemoRooms.WhyNot(room),   Is.Null);

            Assert.That(await Reconfigured(173),   Is.True, "The notice was not recognised as one.");
            Assert.That(room.IsNonAnonymous,       Is.False);
            Assert.That(OmemoRooms.WhyNot(room),   Does.Contain("semi-anonymous"));

            Assert.That(await Reconfigured(172),   Is.True);
            Assert.That(room.IsNonAnonymous,       Is.True);
            Assert.That(OmemoRooms.WhyNot(room),   Is.Null);

        }

        #endregion

        #region SomebodyElseLeavingIsNotUsLeaving()

        /// <summary>
        /// The same stanza without status 110 is about somebody else.
        /// </summary>
        [Test]
        public async Task SomebodyElseLeavingIsNotUsLeaving()
        {

            await JoinAsync();

            var left = 0;
            var weLeft = false;

            _muc.OnOccupantLeft += (t, s, room, occupant, info, ct) => { left++; return Task.CompletedTask; };
            _muc.OnRoomLeft     += (t, s, room, info, ct) => { weLeft = true; return Task.CompletedTask; };

            await Deliver(Presence("bob", type: "unavailable", role: "none"));

            Assert.Multiple(() =>
            {
                Assert.That(left,    Is.EqualTo(1));
                Assert.That(weLeft,  Is.False, "Somebody else leaving threw us out of the room.");
                Assert.That(_muc.IsRoom(Room), Is.True);
                Assert.That(_muc.Room(Room)!.Occupants.Count, Is.EqualTo(2));
            });

        }

        #endregion

        #region TheSubjectIsAChangeAndAMessageIsNot()

        /// <summary>
        /// A <c>&lt;subject/&gt;</c> and no <c>&lt;body/&gt;</c>, section
        /// 7.2.16.
        /// </summary>
        /// <remarks>
        /// Both halves matter. A client that goes by the element alone announces
        /// a change whenever somebody quotes a subject line in a sentence; one
        /// that ignores the missing body does the same.
        ///
        /// An empty subject is a change as well - it is how a subject is
        /// removed - which is why the distinction is between "no element" and
        /// "an element with nothing in it".
        /// </remarks>
        [Test]
        public async Task TheSubjectIsAChangeAndAMessageIsNot()
        {

            await JoinAsync();

            var subjects = new ConcurrentQueue<String>();
            _muc.OnRoomSubject += (t, s, room, subject, by, ct) =>
            {
                subjects.Enqueue(subject);
                return Task.CompletedTask;
            };

            var from = JID.Parse($"{Room}/alice");

            var handledSubject = await _muc.ProcessMessageAsync(
                XElement.Parse($"<message xmlns='jabber:client' from='{from}' type='groupchat'>" +
                               "<subject>Deployment on Friday</subject></message>"), from);

            var handledMessage = await _muc.ProcessMessageAsync(
                XElement.Parse($"<message xmlns='jabber:client' from='{from}' type='groupchat'>" +
                               "<subject>Deployment on Friday</subject><body>Is it?</body></message>"), from);

            var handledEmpty = await _muc.ProcessMessageAsync(
                XElement.Parse($"<message xmlns='jabber:client' from='{from}' type='groupchat'>" +
                               "<subject></subject></message>"), from);

            Assert.Multiple(() =>
            {

                Assert.That(handledSubject, Is.True);

                Assert.That(handledMessage, Is.False,
                            "A message with a body was swallowed as a subject change, so nobody " +
                            "ever saw what was said.");

                Assert.That(handledEmpty, Is.True,
                            "Removing the subject is a change too.");

                Assert.That(subjects.ToArray(), Is.EqualTo(new[] { "Deployment on Friday", "" }));

                Assert.That(_muc.Room(Room)!.Subject, Is.Empty);

            });

        }

        #endregion

        #region TheRealAddressIsUsuallyNotGiven()

        /// <summary>
        /// A room is semi-anonymous by default, and that is not a gap in the
        /// parsing.
        /// </summary>
        /// <remarks>
        /// Whoever treats the missing <c>jid</c> as an error cannot enter an
        /// ordinary room at all. Status 100 is the room saying that it does show
        /// them - worth knowing before writing anything, because there the
        /// connection between the nickname and the account is public to
        /// everybody present.
        /// </remarks>
        [Test]
        public async Task TheRealAddressIsUsuallyNotGiven()
        {

            var joining = _muc.JoinAsync(Room, "me");

            await Deliver(Presence("alice"));
            await Deliver(Presence("bob", realJid: "bob@example.org/phone"));
            await Deliver(Presence("me", status: [MucStatus.Self, MucStatus.NonAnonymous]));

            var room = (await joining).Room!;

            Assert.Multiple(() =>
            {

                Assert.That(room.Occupants["alice"].RealJid, Is.Null);

                Assert.That(room.Occupants["bob"].RealJid?.ToString(),
                            Is.EqualTo("bob@example.org/phone"));

                Assert.That(room.IsNonAnonymous, Is.True,
                            "The room says it shows everybody's address and this client does not " +
                            "pass that on.");

            });

        }

        #endregion

        #region AnUnknownRoleIsNoneAndNotTheHighest()

        /// <summary>
        /// A word this client has never heard of makes nobody a moderator.
        /// </summary>
        /// <remarks>
        /// The direction of the fallback is the whole point. Unknown means the
        /// least, not the most - otherwise a service inventing a value decides
        /// what this client lets somebody do.
        /// </remarks>
        [Test]
        public void AnUnknownRoleIsNoneAndNotTheHighest()
        {

            Assert.Multiple(() =>
            {

                Assert.That(MucRoles.ToRole("archduke"),        Is.EqualTo(MucRole.None));
                Assert.That(MucRoles.ToAffiliation("landlord"), Is.EqualTo(MucAffiliation.None));
                Assert.That(MucRoles.ToRole(null),              Is.EqualTo(MucRole.None));

                Assert.That(new MucOccupant("x", MucAffiliation.None, MucRole.Visitor).MaySpeak,
                            Is.False);

            });

        }

        #endregion

        #region RoomNewsInAForwardedMessageIsNotTheOuterOnes()

        /// <summary>
        /// A carbon brings a whole message of its own along.
        /// </summary>
        /// <remarks>
        /// The same trap as the delay stamp in D59, the correction in XEP-0308
        /// and the reply in D114. Here it would be worse than a wrong label: a
        /// status 307 read off a forwarded stanza reports a kick that never
        /// happened.
        /// </remarks>
        [Test]
        public void RoomNewsInAForwardedMessageIsNotTheOuterOnes()
        {

            var carbon = XElement.Parse(
                $"<message xmlns='jabber:client' from='{Room}/alice' to='me@example/home'>" +
                    "<received xmlns='urn:xmpp:carbons:2'>" +
                        "<forwarded xmlns='urn:xmpp:forward:0'>" +
                            "<presence xmlns='jabber:client'>" +
                                "<x xmlns='http://jabber.org/protocol/muc#user'>" +
                                    "<item affiliation='owner' role='moderator'/>" +
                                    "<status code='307'/>" +
                                "</x>" +
                            "</presence>" +
                        "</forwarded>" +
                    "</received>" +
                "</message>");

            Assert.That(MultiUserChat.UserInfo(carbon), Is.Null);

        }

        #endregion

        #region LeavingARoomOneIsNotInIsRefused()

        /// <summary>
        /// Nothing goes out for a room this client was never in.
        /// </summary>
        [Test]
        public async Task LeavingARoomOneIsNotInIsRefused()
        {

            Assert.Multiple(async () =>
            {
                Assert.That(await _muc.LeaveAsync(Room),                  Is.False);
                Assert.That(await _muc.ChangeNickAsync(Room, "other"),    Is.False);
                Assert.That(await _muc.SetSubjectAsync(Room, "anything"), Is.False);
                Assert.That(_sent.IsEmpty, Is.True, "Something was sent to a room nobody is in.");
            });

        }

        #endregion

        #region AKickIsARoleTakenAwayAndABanIsNot()

        /// <summary>
        /// XEP-0045 sections 8 and 9: the two halves, and why one needs a
        /// nickname and the other an address.
        /// </summary>
        /// <remarks>
        /// <b>A role lasts for the visit; an affiliation outlives it.</b> That
        /// is not bookkeeping, it decides what each can be asked with: inside
        /// the visit a nickname identifies somebody, and outside it identifies
        /// nobody at all. So a kick names a nickname and a ban names a real
        /// address - and in a semi-anonymous room only a moderator is given
        /// one.
        ///
        /// Which means a ban can fail for a reason that has nothing to do with
        /// permissions: there was nothing to name.
        /// </remarks>
        [Test]
        public async Task AKickIsARoleTakenAwayAndABanIsNot()
        {

            await JoinAsync();

            Assert.That(await _muc.KickAsync(Room, "bob", "Enough of that."), Is.True);
            Assert.That(await _muc.BanAsync(Room, JID.Parse("bob@example.org"), "For good."), Is.True);

            Assert.That(_asked.TryDequeue(out var kick), Is.True, "The kick was not asked for.");
            Assert.That(_asked.TryDequeue(out var ban),  Is.True, "The ban was not asked for.");

            Assert.Multiple(() =>
            {

                Assert.That(kick!.ToString(), Does.Contain("nick=\"bob\""),
                            "A kick names the nickname - that is what identifies somebody inside " +
                            "the visit.");

                Assert.That(kick.ToString(), Does.Contain("role=\"none\""));

                Assert.That(kick.ToString(), Does.Contain("Enough of that."));

                Assert.That(ban!.ToString(), Does.Contain("jid=\"bob@example.org\""),
                            "A ban names the real address - an affiliation outlives the visit, so " +
                            "a nickname would identify nobody.");

                Assert.That(ban.ToString(), Does.Contain("affiliation=\"outcast\""));

            });

        }

        #endregion

        #region ARefusedKickIsNotAKick()

        /// <summary>
        /// Not being a moderator is the ordinary case, not an exception.
        /// </summary>
        /// <remarks>
        /// The answer to a kick is an IQ result or an IQ error, and a client
        /// that does not look reports success for something that did not
        /// happen - the person is still in the room and the interface says
        /// otherwise.
        /// </remarks>
        [Test]
        public async Task ARefusedKickIsNotAKick()
        {

            await JoinAsync();

            _answer = "error";

            Assert.Multiple(async () =>
            {
                Assert.That(await _muc.KickAsync(Room, "bob"), Is.False);
                Assert.That(await _muc.SetRoleAsync(Room, "bob", MucRole.Visitor), Is.False);
            });

        }

        #endregion

        #region ModeratingARoomOneIsNotInDoesNothing()

        /// <summary>
        /// Nothing goes out for a room this client was never in.
        /// </summary>
        [Test]
        public async Task ModeratingARoomOneIsNotInDoesNothing()
        {

            Assert.Multiple(async () =>
            {
                Assert.That(await _muc.KickAsync(Room, "bob"),                            Is.False);
                Assert.That(await _muc.BanAsync(Room, JID.Parse("bob@example.org")),      Is.False);
                Assert.That(await _muc.InviteAsync(Room, JID.Parse("bob@example.org")),   Is.False);
                Assert.That(_asked.IsEmpty, Is.True, "A room nobody is in was asked something.");
                Assert.That(_sent.IsEmpty,  Is.True, "Something was sent to a room nobody is in.");
            });

        }

        #endregion

        #region AnInvitationArrivesFromARoomNobodyIsIn()

        /// <summary>
        /// The one thing a room says about a room this client has not entered.
        /// </summary>
        /// <remarks>
        /// <b>And therefore the one that the usual question cannot recognise.</b>
        /// Everything else from a room is identified by asking whether we
        /// entered it; for an invitation the answer is always no. Whoever asks
        /// first and reads afterwards can never be invited anywhere.
        ///
        /// The <c>from</c> of the stanza is the room; who is asking stands in
        /// the <c>&lt;invite/&gt;</c>. Taking the outer one for the inviter
        /// addresses every refusal to the room, which forwards it to nobody.
        /// </remarks>
        [Test]
        public async Task AnInvitationArrivesFromARoomNobodyIsIn()
        {

            MucInvitation? invitation = null;
            _muc.OnRoomInvitation += (t, s, i, ct) => { invitation = i; return Task.CompletedTask; };

            var from = JID.Parse(Room.ToString());

            var handled = await _muc.ProcessMessageAsync(
                XElement.Parse($"<message xmlns='jabber:client' from='{Room}' to='me@example/home'>" +
                                   "<x xmlns='http://jabber.org/protocol/muc#user'>" +
                                       "<invite from='alice@example.org/home'>" +
                                           "<reason>Come along</reason>" +
                                       "</invite>" +
                                       "<password>sesame</password>" +
                                   "</x>" +
                               "</message>"), from);

            Assert.Multiple(() =>
            {

                Assert.That(handled, Is.True);

                Assert.That(_muc.IsRoom(Room), Is.False,
                            "Being invited is not being in the room.");

                Assert.That(invitation, Is.Not.Null, "Nobody was told about the invitation.");

                Assert.That(invitation!.Room, Is.EqualTo(Room));

                Assert.That(invitation.From.ToString(), Is.EqualTo("alice@example.org/home"),
                            "The room was taken for the inviter, so a refusal would go to nobody.");

                Assert.That(invitation.Reason,   Is.EqualTo("Come along"));

                Assert.That(invitation.Password, Is.EqualTo("sesame"),
                            "Without the password an invitation into a protected room is one " +
                            "nobody can act on.");

            });

        }

        #endregion

        #region AnInviterMayBeNamedEitherWay()

        /// <summary>
        /// The two real services name the inviter differently, and both have to
        /// work.
        /// </summary>
        /// <remarks>
        /// <b>Found against the far sides, not read out of the specification.</b>
        /// XEP-0045 section 7.8.2 shows the inviter's real address, and ejabberd
        /// sends that; Prosody sends the occupant address
        /// <c>room@service/nick</c>, which says who asked without saying who
        /// that is. For a semi-anonymous room the second is the more careful
        /// answer and the first is what the example prints.
        ///
        /// Neither breaks a refusal - the room routes it either way. What
        /// breaks is a client that assumes one of them, so the shape is
        /// reported rather than normalised.
        /// </remarks>
        [Test]
        public async Task AnInviterMayBeNamedEitherWay()
        {

            var seen = new ConcurrentQueue<MucInvitation>();
            _muc.OnRoomInvitation += (t, s, i, ct) => { seen.Enqueue(i); return Task.CompletedTask; };

            foreach (var inviter in new[] { "alice@example.org/home", $"{Room}/alice" })
                await _muc.ProcessMessageAsync(
                    XElement.Parse($"<message xmlns='jabber:client' from='{Room}' to='me@example/home'>" +
                                       "<x xmlns='http://jabber.org/protocol/muc#user'>" +
                                           $"<invite from='{inviter}'/>" +
                                       "</x>" +
                                   "</message>"), Room);

            var both = seen.ToArray();

            Assert.Multiple(() =>
            {

                Assert.That(both, Has.Length.EqualTo(2), "One of the two forms was not recognised.");

                Assert.That(both[0].FromAnOccupantAddress, Is.False);
                Assert.That(both[0].From.Bare.ToString(),  Is.EqualTo("alice@example.org"));

                Assert.That(both[1].FromAnOccupantAddress, Is.True,
                            "An inviter named by their address in the room was taken for a real " +
                            "address, so an interface would show a room where a person belongs.");

                Assert.That(both[1].From.Resourcepart, Is.EqualTo("alice"),
                            "In that shape the nickname is the only name there is.");

            });

        }

        #endregion

        #region DecliningGoesToThePersonThroughTheRoom()

        /// <summary>
        /// A refusal is addressed to whoever asked, and travels through the
        /// room.
        /// </summary>
        /// <remarks>
        /// Declining is the one thing done for a room one is <b>not</b> in, so
        /// it asks the room table nothing - it is what happens instead of
        /// entering.
        /// </remarks>
        [Test]
        public async Task DecliningGoesToThePersonThroughTheRoom()
        {

            Assert.That(await _muc.DeclineAsync(Room, JID.Parse("alice@example.org"), "Another time"),
                        Is.True,
                        "A room one is not in is exactly the case where declining happens.");

            Assert.That(_sent.TryDequeue(out var message), Is.True);

            Assert.Multiple(() =>
            {
                Assert.That(message, Does.Contain("to='chat@conference.example'"));
                Assert.That(message, Does.Contain("<decline to='alice@example.org'>"));
                Assert.That(message, Does.Contain("Another time"));
            });

        }

        #endregion

        #region LeavingSendsTheDepartureUnderTheNameTheRoomGaveUs()

        /// <summary>
        /// The departure goes out under the nickname that holds, not the one
        /// that was asked for.
        /// </summary>
        [Test]
        public async Task LeavingSendsTheDepartureUnderTheNameTheRoomGaveUs()
        {

            var joining = _muc.JoinAsync(Room, "me");
            await Deliver(Presence("me-2", status: [MucStatus.Self, MucStatus.NickAssigned]));
            await joining;

            _sent.Clear();

            await _muc.LeaveAsync(Room, "Bye");

            Assert.That(_sent.TryDequeue(out var presence), Is.True);

            Assert.Multiple(() =>
            {
                Assert.That(presence, Does.Contain("to='chat@conference.example/me-2'"));
                Assert.That(presence, Does.Contain("type='unavailable'"));
                Assert.That(presence, Does.Contain("<status>Bye</status>"));
            });

        }

        #endregion

        #region ARefusedInvitationNamesThePersonWhoWasNeverAsked()

        /// <summary>
        /// XEP-0045, section 7.8.1: the room would not pass it on.
        /// </summary>
        /// <remarks>
        /// <b>An invitation is a message and a message has no answer</b>, so the
        /// only sign that one failed is the stanza coming back. Until D129
        /// nothing looked: the refusal arrived as an ordinary message error, was
        /// reported as one, and the caller of <c>InviteToRoomAsync</c> had
        /// already been told true. Found against ejabberd, whose default room
        /// has <c>muc#roomconfig_allowinvites</c> at 0 and lets nobody but the
        /// owner ask anybody in.
        ///
        /// What is carried out of it is the <c>to</c> of the invite. The room
        /// and the reason are on the stanza anyway; the person who was never
        /// asked exists nowhere else.
        /// </remarks>
        [Test]
        public async Task ARefusedInvitationNamesThePersonWhoWasNeverAsked()
        {

            MucInviteRefused? refusal = null;
            _muc.OnInvitationRefused += (t, s, r, ct) => { refusal = r; return Task.CompletedTask; };

            var handled = await _muc.ProcessRefusalAsync(
                XElement.Parse($"<message xmlns='jabber:client' type='error' from='{Room}' to='me@example/home'>" +
                                   "<x xmlns='http://jabber.org/protocol/muc#user'>" +
                                       "<invite to='alice@example.org'>" +
                                           "<reason>Come along</reason>" +
                                       "</invite>" +
                                   "</x>" +
                                   "<error type='auth'><forbidden xmlns='urn:ietf:params:xml:ns:xmpp-stanzas'/></error>" +
                               "</message>"),
                new StanzaError(StanzaErrorType.Auth, "forbidden"));

            Assert.Multiple(() =>
            {

                Assert.That(handled, Is.True);

                Assert.That(refusal, Is.Not.Null,
                            "Nobody was told, so the sender goes on believing the invitation went.");

                Assert.That(refusal!.Room, Is.EqualTo(Room));

                Assert.That(refusal.Who.ToString(), Is.EqualTo("alice@example.org"),
                            "The refusal named no person, so nothing can be said about who was " +
                            "not invited.");

                Assert.That(refusal.Error.Condition, Is.EqualTo("forbidden"));

            });

        }

        #endregion

        #region AnInvitationIsNotItsOwnRefusal()

        /// <summary>
        /// The same element, both ways round.
        /// </summary>
        /// <remarks>
        /// <b>A room forwarding an invitation and a room throwing one back send
        /// the same <c>&lt;invite/&gt;</c>.</b> The difference is the
        /// <c>type</c> on the message and nothing else, so both halves have to
        /// be checked or each would answer the other's stanza.
        ///
        /// The expensive direction is the second: an error taken for an
        /// invitation would tell somebody they had been asked into a room at
        /// the very moment their own invitation was refused.
        /// </remarks>
        [Test]
        public async Task AnInvitationIsNotItsOwnRefusal()
        {

            var forwarded = XElement.Parse($"<message xmlns='jabber:client' from='{Room}' to='me@example/home'>" +
                                               "<x xmlns='http://jabber.org/protocol/muc#user'>" +
                                                   "<invite from='alice@example.org/home' to='bob@example.org'/>" +
                                               "</x>" +
                                           "</message>");

            var bounced   = XElement.Parse($"<message xmlns='jabber:client' type='error' from='{Room}' to='me@example/home'>" +
                                               "<x xmlns='http://jabber.org/protocol/muc#user'>" +
                                                   "<invite to='bob@example.org'/>" +
                                               "</x>" +
                                           "</message>");

            Assert.Multiple(() =>
            {

                Assert.That(MultiUserChat.RefusedInvitation(forwarded), Is.Null,
                            "An invitation that arrived was read as one of ours coming back.");

                Assert.That(MultiUserChat.Invitation(bounced), Is.Null,
                            "A refused invitation was read as an invitation, so somebody would be " +
                            "told they had been asked in at the moment they were not.");

                Assert.That(MultiUserChat.RefusedInvitation(bounced)?.Who.ToString(),
                            Is.EqualTo("bob@example.org"));

            });

        }

        #endregion

        #region SomethingElseRefusedIsNotARefusedInvitation()

        /// <summary>
        /// Not every message a room sends back is an invitation.
        /// </summary>
        /// <remarks>
        /// A room refuses plenty: a message from somebody with no voice, a
        /// subject from somebody who may not set one. Claiming those as refused
        /// invitations would put a name in front of the user that was never
        /// invited by anybody.
        /// </remarks>
        [Test]
        public void SomethingElseRefusedIsNotARefusedInvitation()
        {

            Assert.That(MultiUserChat.RefusedInvitation(
                XElement.Parse($"<message xmlns='jabber:client' type='error' from='{Room}' to='me@example/home'>" +
                                   "<body>Hello</body>" +
                                   "<error type='auth'><forbidden xmlns='urn:ietf:params:xml:ns:xmpp-stanzas'/></error>" +
                               "</message>")),
                Is.Null);

        }

        #endregion

        #region ADestroyedRoomIsNotALeftRoom()

        /// <summary>
        /// XEP-0045, section 10.9: the room is gone, and it does not look it.
        /// </summary>
        /// <remarks>
        /// <b>The same stanza shape as a departure.</b> An unavailable presence
        /// for one's own nickname, and the only thing that distinguishes the two
        /// is a <c>&lt;destroy/&gt;</c> inside the wrapper - no status code of
        /// its own, so whoever reads the numbers and not the elements tells
        /// somebody they have left a room they never left, and throws away the
        /// address of the room they were meant to move to.
        /// </remarks>
        [Test]
        public async Task ADestroyedRoomIsNotALeftRoom()
        {

            await JoinAsync();

            MucRoomDestroyed? destroyed = null;
            MucRoom?          left      = null;

            _muc.OnRoomDestroyed += (t, s, d, ct) => { destroyed = d; return Task.CompletedTask; };
            _muc.OnRoomLeft      += (t, s, r, i, ct) => { left = r; return Task.CompletedTask; };

            var handled = await Deliver(
                XElement.Parse($"<presence xmlns='jabber:client' type='unavailable' from='{Room}/me' to='me@example/home'>" +
                                   "<x xmlns='http://jabber.org/protocol/muc#user'>" +
                                       "<item affiliation='none' role='none'/>" +
                                       "<destroy jid='elsewhere@conference.example'>" +
                                           "<reason>moving on</reason>" +
                                       "</destroy>" +
                                   "</x>" +
                               "</presence>"));

            Assert.Multiple(() =>
            {

                Assert.That(handled, Is.True);

                Assert.That(destroyed, Is.Not.Null,
                            "Nobody was told the room was destroyed.");

                Assert.That(destroyed!.Room, Is.EqualTo(Room));

                Assert.That(destroyed.Alternate?.ToString(), Is.EqualTo("elsewhere@conference.example"),
                            "The address to move to was dropped, which turns a room that moved " +
                            "into a room that vanished.");

                Assert.That(destroyed.Reason, Is.EqualTo("moving on"));

                Assert.That(left, Is.Null,
                            "The destruction was also reported as a departure, so whoever listens " +
                            "for both is told twice and the second telling is wrong.");

                Assert.That(_muc.IsRoom(Room), Is.False,
                            "The room is gone and the table still holds it.");

            });

        }

        #endregion

        #region AnOrdinaryDepartureIsNotADestruction()

        /// <summary>
        /// The other direction, and the expensive one.
        /// </summary>
        /// <remarks>
        /// A client that took every unavailable presence for a destruction
        /// would tear the room out of its own table every time somebody walked
        /// out of it.
        /// </remarks>
        [Test]
        public async Task AnOrdinaryDepartureIsNotADestruction()
        {

            await JoinAsync();

            MucRoomDestroyed? destroyed = null;
            _muc.OnRoomDestroyed += (t, s, d, ct) => { destroyed = d; return Task.CompletedTask; };

            await Deliver(
                XElement.Parse($"<presence xmlns='jabber:client' type='unavailable' from='{Room}/somebody' to='me@example/home'>" +
                                   "<x xmlns='http://jabber.org/protocol/muc#user'>" +
                                       "<item affiliation='none' role='none'/>" +
                                   "</x>" +
                               "</presence>"));

            Assert.Multiple(() =>
            {

                Assert.That(destroyed, Is.Null,
                            "Somebody leaving was read as the room being destroyed.");

                Assert.That(_muc.IsRoom(Room), Is.True,
                            "The room was thrown away because one occupant left it.");

            });

        }

        #endregion

        #region AnAffiliationListWithoutARealAddressNamesNobody()

        /// <summary>
        /// XEP-0045, section 9.5: what a list entry has to carry to be one.
        /// </summary>
        /// <remarks>
        /// <b>An affiliation is held against an address and nothing else.</b> An
        /// item carrying only a nickname says who is standing in the room at
        /// this moment and nothing about who is on the list - and a caller
        /// handed it would show a name that cannot be promoted, banned or taken
        /// off again. So it is dropped rather than carried with an empty
        /// address, which would be the same mistake spelt differently.
        /// </remarks>
        [Test]
        public void AnAffiliationListWithoutARealAddressNamesNobody()
        {

            var list = MultiUserChat.Affiliated(
                XElement.Parse("<query xmlns='http://jabber.org/protocol/muc#admin'>" +
                                   "<item affiliation='member' jid='alice@example.org' nick='Alice'>" +
                                       "<reason>asked along</reason>" +
                                   "</item>" +
                                   "<item affiliation='member' nick='Anonymous'/>" +
                               "</query>"));

            Assert.Multiple(() =>
            {

                Assert.That(list.Count, Is.EqualTo(1),
                            "An item with no real address was carried into the list, where it " +
                            "names somebody nobody can do anything about.");

                Assert.That(list[0].Jid.ToString(), Is.EqualTo("alice@example.org"));
                Assert.That(list[0].Affiliation,    Is.EqualTo(MucAffiliation.Member));
                Assert.That(list[0].Nick,           Is.EqualTo("Alice"));
                Assert.That(list[0].Reason,         Is.EqualTo("asked along"));

            });

        }

        #endregion

        #region ADestructionIsAskedForAsAnOwnerAndNotAsAnAdmin()

        /// <summary>
        /// The two namespaces that look alike.
        /// </summary>
        /// <remarks>
        /// An admin may ban and make members; an owner may configure and
        /// destroy. Sending a destruction in the admin namespace is refused by
        /// every service, and rightly - and the mistake is invisible in the
        /// element names, which are identical.
        /// </remarks>
        [Test]
        public void ADestructionIsAskedForAsAnOwnerAndNotAsAnAdmin()
        {

            var query = MultiUserChat.DestroyQuery(JID.Parse("elsewhere@conference.example"),
                                                   "moving on");

            Assert.Multiple(() =>
            {

                Assert.That(query.Name.NamespaceName,
                            Is.EqualTo("http://jabber.org/protocol/muc#owner"),
                            "A destruction asked for in the admin namespace is refused, and the " +
                            "element names give nothing away.");

                Assert.That(query.ToString(), Does.Contain("jid=\"elsewhere@conference.example\""));
                Assert.That(query.ToString(), Does.Contain("moving on"));

            });

        }

        #endregion

        #region AVoiceRequestReachesAModeratorAndIsNotAMessage()

        /// <summary>
        /// XEP-0045, section 8.6: what arrives, and what it does not look like.
        /// </summary>
        /// <remarks>
        /// <b>Nothing marks it.</b> No body, no status code, only the form
        /// inside - so a client reading bodies shows nothing and a client
        /// reading status codes sees nothing, and the person in the room goes on
        /// waiting to be let speak while every moderator is told and none of
        /// them knows it.
        ///
        /// The real address is carried out of it because a semi-anonymous room
        /// gives it to moderators for exactly this: somebody who cannot tell who
        /// is asking cannot decide.
        /// </remarks>
        [Test]
        public async Task AVoiceRequestReachesAModeratorAndIsNotAMessage()
        {

            await JoinAsync();

            MucVoiceRequest? asking = null;
            _muc.OnVoiceRequested += (t, s, r, ct) => { asking = r; return Task.CompletedTask; };

            var handled = await _muc.ProcessMessageAsync(
                XElement.Parse($"<message xmlns='jabber:client' from='{Room}' to='me@example/home'>" +
                                   "<x xmlns='jabber:x:data' type='form'>" +
                                       "<field var='FORM_TYPE'><value>http://jabber.org/protocol/muc#request</value></field>" +
                                       "<field var='muc#role'><value>participant</value></field>" +
                                       "<field var='muc#jid'><value>visitor@example.org/home</value></field>" +
                                       "<field var='muc#roomnick'><value>Quiet</value></field>" +
                                       "<field var='muc#request_allow' type='boolean'><value>0</value></field>" +
                                   "</x>" +
                               "</message>"),
                JID.Parse(Room.ToString()));

            Assert.Multiple(() =>
            {

                Assert.That(handled, Is.True,
                            "The request travelled on as an ordinary message, which shows as an " +
                            "empty line in a conversation.");

                Assert.That(asking, Is.Not.Null, "No moderator was told.");

                Assert.That(asking!.Room,               Is.EqualTo(Room));
                Assert.That(asking.Nick,                Is.EqualTo("Quiet"));
                Assert.That(asking.Jid?.ToString(),     Is.EqualTo("visitor@example.org/home"),
                            "The real address was dropped, so a moderator is asked to decide " +
                            "about a nickname and nothing else.");
                Assert.That(asking.Role,                Is.EqualTo(MucRole.Participant));

            });

        }

        #endregion

        #region AModeratorsAnswerIsNotAnotherRequest()

        /// <summary>
        /// The same form, both ways round.
        /// </summary>
        /// <remarks>
        /// <b>A request and an answer travel through the same room in the same
        /// kind of stanza carrying the same fields.</b> The one thing that
        /// separates them is the form's <c>type</c>: a question is
        /// <c>form</c>, a decision is <c>submit</c>. Read the wrong way round, a
        /// moderator's yes would be shown to every other moderator as a fresh
        /// request from somebody who is already speaking.
        /// </remarks>
        [Test]
        public async Task AModeratorsAnswerIsNotAnotherRequest()
        {

            await JoinAsync();

            MucVoiceRequest? asking = null;
            _muc.OnVoiceRequested += (t, s, r, ct) => { asking = r; return Task.CompletedTask; };

            await _muc.ProcessMessageAsync(
                XElement.Parse($"<message xmlns='jabber:client' from='{Room}' to='me@example/home'>" +
                                   "<x xmlns='jabber:x:data' type='submit'>" +
                                       "<field var='FORM_TYPE'><value>http://jabber.org/protocol/muc#request</value></field>" +
                                       "<field var='muc#roomnick'><value>Quiet</value></field>" +
                                       "<field var='muc#request_allow'><value>1</value></field>" +
                                   "</x>" +
                               "</message>"),
                JID.Parse(Room.ToString()));

            Assert.That(asking, Is.Null,
                        "A moderator's answer was read as a request, so everybody who may decide " +
                        "is asked again about somebody who has already been allowed to speak.");

        }

        #endregion

        #region AnAnswerCarriesTheWholeFormBack()

        /// <summary>
        /// XEP-0045, section 8.6: what the moderator sends.
        /// </summary>
        /// <remarks>
        /// <b>The form goes back whole</b> - the rule D125 learnt about a
        /// different form. Here nothing is stored, so an incomplete answer does
        /// not reset anything; what it does instead is name nobody. The room
        /// matches an answer to a request by what is in it, and a submit
        /// carrying only the decision is a decision about no one.
        ///
        /// The second half is the field a room is free to leave out of the
        /// question it asks. Then it has to be added, because an answer without
        /// it is not an answer.
        /// </remarks>
        [Test]
        public void AnAnswerCarriesTheWholeFormBack()
        {

            var asked = XElement.Parse(
                "<x xmlns='jabber:x:data' type='form'>" +
                    "<field var='FORM_TYPE'><value>http://jabber.org/protocol/muc#request</value></field>" +
                    "<field var='muc#role'><value>participant</value></field>" +
                    "<field var='muc#jid'><value>visitor@example.org/home</value></field>" +
                    "<field var='muc#roomnick'><value>Quiet</value></field>" +
                "</x>");

            var answer = MultiUserChat.VoiceAnswerXml(
                             new MucVoiceRequest(Room, JID.Parse("visitor@example.org/home"),
                                                 "Quiet", MucRole.Participant, asked),
                             allow: true);

            var text = answer.ToString();

            Assert.Multiple(() =>
            {

                Assert.That(text, Does.Contain("visitor@example.org/home"),
                            "The answer named nobody, so the room has nothing to match it to.");

                Assert.That(text, Does.Contain("Quiet"));

                Assert.That(text, Does.Contain("muc#request_allow"),
                            "The room left the decision out of its question and the answer left " +
                            "it out too, so nothing was decided.");

                Assert.That(answer.Attribute("type")?.Value, Is.EqualTo("submit"),
                            "An answer sent as a form is another question.");

            });

        }

        #endregion

        #region ARegistrationWithoutANameIsStillARegistration()

        /// <summary>
        /// XEP-0045, section 7.10: two things read out of one answer.
        /// </summary>
        /// <remarks>
        /// <b>Measured against both services, which disagree.</b> ejabberd names
        /// the nickname it holds; Prosody answers <c>&lt;registered/&gt;</c> and
        /// leaves the field empty. Neither is wrong - the section has the
        /// service return the registration form and does not oblige it to fill
        /// anything in - so a client that read only the name would report no
        /// reservation against Prosody where there is one.
        /// </remarks>
        [Test]
        public void ARegistrationWithoutANameIsStillARegistration()
        {

            var bare = MultiUserChat.Registered(
                XElement.Parse("<query xmlns='jabber:iq:register'><registered/></query>"));

            var named = MultiUserChat.Registered(
                XElement.Parse("<query xmlns='jabber:iq:register'>" +
                                   "<registered/>" +
                                   "<x xmlns='jabber:x:data' type='result'>" +
                                       "<field var='muc#register_roomnick'><value>Held</value></field>" +
                                   "</x>" +
                               "</query>"));

            var none = MultiUserChat.Registered(
                XElement.Parse("<query xmlns='jabber:iq:register'/>"));

            Assert.Multiple(() =>
            {

                Assert.That(bare.Registered, Is.True,
                            "A reservation the service would not name was read as no reservation.");
                Assert.That(bare.Nick, Is.Null);

                Assert.That(named.Registered, Is.True);
                Assert.That(named.Nick,       Is.EqualTo("Held"));

                Assert.That(none.Registered, Is.False,
                            "A room holding nothing was reported as holding something.");

            });

        }

        #endregion

    }

}
