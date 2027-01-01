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

using System.Buffers.Binary;
using System.Net;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Server
{

    /// <summary>
    /// Counts wrong passwords per remote address, so that whoever guesses does
    /// not begin at zero with every new connection.
    /// </summary>
    /// <remarks>
    /// The limit per stream costs a guesser a new connection for every handful
    /// of tries, and a connection is cheap. This is the other half: how many
    /// tries an address has within a span of time, however many connections
    /// they are spread over.
    ///
    /// <b>Per address and not per account</b>, for the reason
    /// <see cref="XMPPServer.MaxAuthenticationFailuresPerStream"/> gives: a
    /// counter on the account is a lock that a stranger can turn.
    ///
    /// <b>The window is fixed and begins with the first failure.</b> Failures
    /// while the address is shut out do not prolong it - nothing is recorded
    /// then, because nothing is checked. Whoever shares an address with a
    /// guesser therefore waits for one window at most and not for as long as
    /// the guesser cares to go on.
    ///
    /// <b>The memory is bounded.</b> The addresses come from strangers, and a
    /// table that grows with every one of them would itself be the way to bring
    /// the server down. Beyond <see cref="MaxTrackedAddresses"/> the oldest
    /// entry goes. Whoever has that many addresses was not going to be stopped
    /// by a count per address.
    /// </remarks>
    /// <param name="Clock">The clock the window is measured with; null takes that of the system.</param>
    internal sealed class AuthenticationThrottle(TimeProvider? Clock = null)
    {

        #region (class) Failures

        private sealed class Failures(Int64 Since)
        {
            public Int64  Since    { get; }      = Since;
            public Int32  Count    { get; set; }
        }

        #endregion

        #region Data

        /// <summary>
        /// How many addresses are remembered at the same time.
        /// </summary>
        public const Int32 MaxTrackedAddresses = 50_000;

        private readonly TimeProvider                             _clock     = Clock ?? TimeProvider.System;
        private readonly Lock                                     _lock      = new();
        private readonly Dictionary<(Boolean, UInt64), Failures>  _failures  = [];

        /// <summary>
        /// The same addresses in the order in which their windows began - which
        /// is the order in which they end, so clearing away never has to search.
        /// </summary>
        private readonly Queue<(Boolean, UInt64)>                 _byAge     = new();

        #endregion

        #region Properties

        /// <summary>
        /// How many addresses are remembered at present.
        /// </summary>
        public Int32 TrackedAddresses
        {
            get { lock (_lock) return _failures.Count; }
        }

        #endregion


        #region IsExhausted (Address, Limit, Window)

        /// <summary>
        /// Has this address used up its failures?
        /// </summary>
        public Boolean IsExhausted(IPAddress  Address,
                                   Int32      Limit,
                                   TimeSpan   Window)
        {

            lock (_lock)
                return _failures.TryGetValue(KeyOf(Address), out var entry) &&
                       entry.Count >= Limit                                 &&
                      !HasEnded(entry, Window);

        }

        #endregion

        #region RecordFailure(Address, Window)

        /// <summary>
        /// Writes down a wrong password - and says how many there have been
        /// from this address within the window.
        /// </summary>
        public Int32 RecordFailure(IPAddress  Address,
                                   TimeSpan   Window)
        {

            var key = KeyOf(Address);

            lock (_lock)
            {

                // Everything whose window has ended goes first, so what is found
                // below is always one that still runs.
                while (_byAge.TryPeek(out var oldest) && HasEnded(_failures[oldest], Window))
                    _failures.Remove(_byAge.Dequeue());

                if (!_failures.TryGetValue(key, out var entry))
                {

                    if (_failures.Count >= MaxTrackedAddresses)
                        _failures.Remove(_byAge.Dequeue());

                    entry           = new Failures(_clock.GetTimestamp());
                    _failures[key]  = entry;
                    _byAge.Enqueue(key);

                }

                return ++entry.Count;

            }

        }

        #endregion


        #region (private) HasEnded(Entry, Window)

        private Boolean HasEnded(Failures Entry, TimeSpan Window)
            => _clock.GetElapsedTime(Entry.Since) >= Window;

        #endregion

        #region (private, static) KeyOf(Address)

        /// <summary>
        /// What counts as one address.
        /// </summary>
        /// <remarks>
        /// For IPv6 the first 64 bits: that is what a single connection is
        /// given, and whoever holds it can take a new address out of it for
        /// every single try. An IPv4 address that arrives in IPv6 clothing -
        /// which is how a listener for both reports it - is the IPv4 address,
        /// otherwise the whole IPv4 internet would share one /64.
        /// </remarks>
        private static (Boolean IsIPv6, UInt64 Bits) KeyOf(IPAddress Address)
        {

            if (Address.IsIPv4MappedToIPv6)
                Address = Address.MapToIPv4();

            var bytes = Address.GetAddressBytes();

            return bytes.Length == 4
                       ? (false, BinaryPrimitives.ReadUInt32BigEndian(bytes))
                       : (true,  BinaryPrimitives.ReadUInt64BigEndian(bytes));

        }

        #endregion

    }

}
