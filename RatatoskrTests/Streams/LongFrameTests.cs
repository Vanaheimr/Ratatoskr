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

using NUnit.Framework;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Tests
{

    /// <summary>
    /// A frame longer than what one read of the socket brings.
    /// </summary>
    [TestFixture]
    public class LongFrameTests : AXMPPTests
    {

        #region ACharacterAcrossTwoReads_StaysOne()

        /// <summary>
        /// A read ends where the buffer is full, and that may be in the middle
        /// of a character.
        /// </summary>
        /// <remarks>
        /// Three bytes to a character and a buffer of 8192: whatever stands
        /// before the text, at least two of any three buffer ends in it fall
        /// inside a character. Each of those used to become replacement
        /// characters, in the text of the message and without a word.
        /// </remarks>
        [Test]
        public async Task ACharacterAcrossTwoReads_StaysOne()
        {

            var client   = await ConnectClientAsync();
            var arrived  = new ConcurrentQueue<String>();

            client.OnMessage += (timestamp, sender, message, ct) => {
                arrived.Enqueue(message.Body);
                return Task.CompletedTask;
            };

            await WaitFor(() => Server.SessionOf(client.FullJid.ToString()) is not null,
                          "the server session for the client");

            var text = new String('\u20AC', 20000);

            await Server.SessionOf(client.FullJid.ToString())!.SendAsync(
                      $"<message from='alice@{Server.Domain}/home' to='{client.FullJid}' type='chat'>" +
                          $"<body>{text}</body>" +
                      "</message>");

            await WaitFor(() => !arrived.IsEmpty, "the long message");

            Assert.That(arrived.First() == text, Is.True,
                        $"{arrived.First().Count(c => c == '\uFFFD')} replacement characters in the text.");

        }

        #endregion

    }

}
