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
using org.GraphDefined.Vanaheimr.Ratatoskr.Server;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Tests
{

    /// <summary>
    /// XEP-0313 where it meets everything else: a result arriving over a real
    /// connection.
    /// </summary>
    /// <remarks>
    /// <see cref="MessageArchiveTests"/> drives the manager and checks what it
    /// makes of what it is given. What it cannot check is the question the whole
    /// extension turns on: <b>a result and a message are the same stanza shape
    /// arriving over the same connection</b>, and every branch the connection
    /// has further along would handle a result correctly - as the message it
    /// once was.
    ///
    /// That is the same trap as the room presences of XEP-0045, and it fails
    /// more convincingly: an occupant that wrongly becomes a contact looks odd,
    /// while a replayed conversation looks exactly like a conversation.
    /// </remarks>
    [TestFixture]
    public class MessageArchiveWiringTests : AXMPPTests
    {

        #region Helper functions

        private async Task<XMPPSession> SessionOfAsync(XMPPClient client)
        {

            await WaitFor(() => Server.SessionOf(client.FullJid.ToString()) is not null,
                          "the server session for the client");

            return Server.SessionOf(client.FullJid.ToString())!;

        }

        #endregion


        #region AnArchivedMessageDoesNotArriveAsANewOne()

        /// <summary>
        /// The one test this whole extension needed.
        /// </summary>
        /// <remarks>
        /// Without the branch that asks whether a message is a result, opening a
        /// conversation replays its history as new arrivals - every time, and
        /// convincingly: each of those really is a message that really was sent.
        /// </remarks>
        [Test]
        public async Task AnArchivedMessageDoesNotArriveAsANewOne()
        {

            var client   = await ConnectClientAsync();
            var session  = await SessionOfAsync(client);

            var arrived  = new ConcurrentQueue<XMPPMessage>();
            client.OnMessage += (t, s, m, ct) => { arrived.Enqueue(m); return Task.CompletedTask; };

            await session.SendAsync(
                $"<message from='{Server.Domain}' to='{client.FullJid}'>" +
                    "<result xmlns='urn:xmpp:mam:2' queryid='whoever' id='a1'>" +
                        "<forwarded xmlns='urn:xmpp:forward:0'>" +
                            "<delay xmlns='urn:xmpp:delay' stamp='2019-05-04T13:37:00Z'/>" +
                            $"<message xmlns='jabber:client' type='chat' from='alice@{Server.Domain}' " +
                                    $"to='{client.BareJid}'><body>said long ago</body></message>" +
                        "</forwarded>" +
                    "</result>" +
                "</message>");

            await WaitAgainst(() => arrived.Any(m => m.Body == "said long ago"),
                              "a message out of the archive arriving as a new one");

            // And an ordinary message still gets through, so the branch above is
            // not simply swallowing everything.
            await session.SendAsync(
                $"<message from='alice@{Server.Domain}/home' to='{client.FullJid}' type='chat'>" +
                    "<body>said just now</body>" +
                "</message>");

            await WaitFor(() => arrived.Any(m => m.Body == "said just now"),
                          "an ordinary message");

            Assert.That(arrived.Select(m => m.Body), Is.EqualTo(new[] { "said just now" }));

        }

        #endregion

        #region AResultWithoutASender_ReachesItsQuery()

        /// <summary>
        /// A result out of one's own archive carries no <c>from</c> on some
        /// servers, and is a result all the same.
        /// </summary>
        /// <remarks>
        /// RFC 6120, section 8.1.2.1: a stanza the server sends on behalf of
        /// the account may leave it out, and counts as coming from the
        /// account's bare JID. Prosody's mod_mam builds its results that way.
        /// Discarded for want of a sender they left an empty page behind, which
        /// is what an archive that kept nothing looks like - so nobody noticed.
        ///
        /// The results go out while the server is still being told about the
        /// query, and therefore before its answer. That order is the protocol,
        /// and it is also what makes this free of a race: this server keeps no
        /// archive and would refuse the query, but its refusal comes after the
        /// answer given here and finds nobody waiting.
        /// </remarks>
        [Test]
        public async Task AResultWithoutASender_ReachesItsQuery([Values] Boolean withSender)
        {

            var client = await ConnectClientAsync();
            var alice  = $"alice@{Server.Domain}";

            Server.OnStanzaReceived += async (timestamp, server, session, frame, ct) => {

                if (!frame.Contains("queryid"))
                    return;

                var iq       = XElement.Parse(frame);
                var queryId  = iq.Elements().First().Attribute("queryid")!.Value;

                String Result(String Id, String Inner)

                    => "<message " + (withSender ? $"from='{client.BareJid}' " : "") + $"to='{client.FullJid}'>" +
                           $"<result xmlns='urn:xmpp:mam:2' queryid='{queryId}' id='{Id}'>" +
                               "<forwarded xmlns='urn:xmpp:forward:0'>" +
                                   "<delay xmlns='urn:xmpp:delay' stamp='2026-12-27T10:00:00Z'/>" +
                                   $"<message xmlns='jabber:client' type='chat' from='{alice}/home' to='{client.BareJid}' id='m{Id}'>" +
                                       Inner +
                                   "</message>" +
                               "</forwarded>" +
                           "</result>" +
                       "</message>";

                await session.SendAsync(Result("1", "<body>kept</body>"));

                await session.SendAsync(Result("2", "<encrypted xmlns='urn:xmpp:omemo:2'>" +
                                                        "<header sid='7'/><payload>AAAA</payload>" +
                                                    "</encrypted><body>This one is encrypted</body>"));

                // The older version, which this client does not speak: that it
                // was encrypted can be seen all the same.
                await session.SendAsync(Result("3", "<encrypted xmlns='eu.siacs.conversations.axolotl'>" +
                                                        "<header sid='7'><key rid='8'>AAAA</key><iv>AAAA</iv></header><payload>AAAA</payload>" +
                                                    "</encrypted><body>This one is encrypted as well</body>"));

                // And only keys in it, which is nothing said.
                await session.SendAsync(Result("4", "<encrypted xmlns='eu.siacs.conversations.axolotl'>" +
                                                        "<header sid='7'><key rid='8'>AAAA</key><iv>AAAA</iv></header>" +
                                                    "</encrypted>"));

                await session.SendAsync($"<iq type='result' id='{iq.Attribute("id")!.Value}'>" +
                                            "<fin xmlns='urn:xmpp:mam:2' complete='true'/>" +
                                        "</iq>");

            };

            var page = await client.QueryArchiveAsync(max: 10, before: "");

            Assert.That(page?.Messages.Select(entry => entry.Message.MessageId),
                        Is.EqualTo(new[] { "m1", "m2", "m3", "m4" }),
                        "The results did not reach the query they belong to.");

            Assert.Multiple(() =>
            {

                Assert.That(page!.Messages[0].Message.Text,  Is.EqualTo("kept"));
                Assert.That(page.Messages[0].Encrypted,      Is.False);

                Assert.That(page.Messages[1].Encrypted,      Is.True,
                            "The sentence for clients that cannot read it would pass for what was said.");

                Assert.That(page.Messages[2].Encrypted,      Is.True,
                            "And so would the one beside the older version.");

                Assert.That(page.Messages[3].Encrypted,      Is.False);

            });

        }

        #endregion

    }

}
