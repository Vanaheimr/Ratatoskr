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

namespace org.GraphDefined.Vanaheimr.Ratatoskr
{

    /// <summary>
    /// RFC 6120, section 8.3.2: the error type tells the sender how to react.
    /// </summary>
    public enum StanzaErrorType
    {

        /// <summary>
        /// Retry after authentication has taken place.
        /// </summary>
        Auth,

        /// <summary>
        /// Final - do not repeat the same request.
        /// </summary>
        Cancel,

        /// <summary>
        /// A warning only; processing may continue.
        /// </summary>
        Continue,

        /// <summary>
        /// Retry after the data has been corrected.
        /// </summary>
        Modify,

        /// <summary>
        /// Retry unchanged, but later.
        /// </summary>
        Wait

    }

}
