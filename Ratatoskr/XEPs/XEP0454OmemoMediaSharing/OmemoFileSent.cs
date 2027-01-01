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

namespace org.GraphDefined.Vanaheimr.Ratatoskr
{


#region (record) OmemoFileSent

    /// <summary>
    /// XEP-0454 under XEP-0384: how sending a file to somebody ended, encrypted
    /// with its address in an encrypted message.
    /// </summary>
    /// <param name="Upload">What the upload did.</param>
    /// <param name="Message">
    /// What became of the message that names the address - null when there was no
    /// address to name.
    /// </param>
    /// <remarks>
    /// Both halves, because they fail for different reasons: the first at the
    /// storage service, the second at the recipient's devices. A file that is up
    /// while its message went to nobody lies there as bytes nobody has the key to.
    /// </remarks>
    public sealed record OmemoFileSent(UploadOutcome Upload, OmemoSent? Message)
    {

        /// <summary>The message that named the address, or null when none went out.</summary>
        public String?  MessageId  => Message?.MessageId;

        /// <summary>Is the file up and has somebody been told?</summary>
        public Boolean  Sent       => MessageId is not null;

    }

#endregion

#region (record) OmemoRoomFileSent

    /// <summary>
    /// XEP-0454 under XEP-0384 in a room: how sending a file there ended,
    /// encrypted with its address in an encrypted line.
    /// </summary>
    /// <param name="Upload">What the upload did - nothing, when the room refused first.</param>
    /// <param name="Message">
    /// What became of the line that names the address, or why the room cannot
    /// carry it - null when there was no address to name.
    /// </param>
    public sealed record OmemoRoomFileSent(UploadOutcome Upload, OmemoRoomSent? Message)
    {

        /// <summary>The line that named the address, or null when none went out.</summary>
        public String?  MessageId  => Message?.MessageId;

        /// <summary>Is the file up and has the room been told?</summary>
        public Boolean  Sent       => MessageId is not null;

    }

#endregion


}
