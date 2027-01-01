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

using System.Text;

namespace org.GraphDefined.Vanaheimr.Ratatoskr
{

    /// <summary>
    /// Text that arrives in pieces.
    /// </summary>
    internal static class DecoderExtensions
    {

        /// <summary>
        /// Decodes one piece of what is read from a connection.
        /// </summary>
        /// <remarks>
        /// Through a decoder that lives as long as the text does, and not piece by
        /// piece: a read ends wherever the buffer is full, and that may be in the
        /// middle of a character. Decoded on their own, both halves of it are
        /// invalid and become two replacement characters - in the text of a
        /// message, silently, and only where it is longer than the buffer.
        ///
        /// Here and not at the readers, because there are six of them and the
        /// mistake was in every one.
        /// </remarks>
        /// <param name="decoder">The decoder of this text: of one frame where the
        /// transport has frames, of the whole stream where it has none.</param>
        /// <param name="buffer">What was read into.</param>
        /// <param name="count">How much of it was read.</param>
        /// <param name="last">Whether the text ends here.</param>
        public static string Decode(this Decoder decoder, byte[] buffer, int count, bool last = false)
        {

            var chars = new char[decoder.GetCharCount(buffer, 0, count, last)];

            return new string(chars, 0, decoder.GetChars(buffer, 0, count, chars, 0, last));

        }

    }

}
