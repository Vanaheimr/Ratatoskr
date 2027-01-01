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

    /// <summary>
    /// AuthenticationException for SASL failures
    /// </summary>
    /// <remarks>
    /// Name clash: This type hides <c>System.Security.Authentication.AuthenticationException</c>
    /// from the BCL as soon as someone imports both namespaces.
    /// </remarks>
    public class AuthenticationException : Exception
    {

        /// <summary>
        /// Whether the server refused the login only for now: it said
        /// <c>temporary-auth-failure</c>, which is no verdict on the password.
        /// </summary>
        /// <remarks>
        /// RFC 6120, section 6.5.11: "it is advisable for the initiating entity to
        /// try again later". This is what a server says whose user database is not
        /// back yet, and it is therefore tried again like a connection that failed.
        /// </remarks>
        public bool IsTemporary { get; init; }

        public AuthenticationException(string message) : base(message) { }
        public AuthenticationException(string message, Exception inner) : base(message, inner) { }
    }

}
