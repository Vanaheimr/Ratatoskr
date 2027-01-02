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

using System.Net.Security;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography.X509Certificates;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Xml;
using System.Xml.Linq;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using org.GraphDefined.Vanaheimr.Illias;
using org.GraphDefined.Vanaheimr.Hermod;
using org.GraphDefined.Vanaheimr.Hermod.HTTP;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr
{

#region (delegate) OnXMPPConnection...Delegate

    /// <summary>
    /// A chat message arrived, fully assembled.
    /// </summary>
    public delegate Task OnXMPPConnectionMessageDelegate                    (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             XMPPMessage        Message,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// A contact's presence changed.
    /// </summary>
    public delegate Task OnXMPPConnectionPresenceDelegate                   (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             JID                From,
                                                                             String             Type,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// XEP-0085: a contact is typing, or has stopped.
    /// </summary>
    public delegate Task OnXMPPConnectionChatStateDelegate                  (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             JID                From,
                                                                             ChatState          State,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// XEP-0184: a message we sent was delivered.
    /// </summary>
    public delegate Task OnXMPPConnectionReceiptReceivedDelegate            (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             JID                From,
                                                                             String             MessageId,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// XEP-0280: a message was mirrored from or to another device of our own.
    /// </summary>
    public delegate Task OnXMPPConnectionCarbonMessageDelegate              (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             CarbonMessage      Carbon,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// XEP-0060: something happened at a node we subscribe to.
    /// </summary>
    public delegate Task OnXMPPConnectionPubSubEventDelegate                (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             PubSubEvent        Event,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// XEP-0060, section 8.6.1: someone applies for a subscription to a node of our own.
    /// </summary>
    public delegate Task OnXMPPConnectionPubSubSubscriptionRequestDelegate  (DateTimeOffset                  Timestamp,
                                                                             XMPPConnection                  Sender,
                                                                             PubSubSubscribeAuthorization    Request,
                                                                             CancellationToken               CancellationToken);

    /// <summary>
    /// Raw XML, inbound and outbound - for debug displays.
    /// </summary>
    public delegate Task OnXMPPConnectionRawXmlDelegate                     (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             String             XML,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// Something went wrong; it has already been logged.
    /// </summary>
    public delegate Task OnXMPPConnectionErrorDelegate                      (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             String             Message,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// A stanza claiming to be somebody it is not was thrown away.
    /// </summary>
    public delegate Task OnXMPPConnectionSpoofingAttemptDelegate            (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             String             Details,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// The connection state has changed.
    /// </summary>
    public delegate Task OnXMPPConnectionStateChangedDelegate               (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             ConnectionState    OldState,
                                                                             ConnectionState    NewState,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// XEP-0333: a chat marker was received.
    /// </summary>
    public delegate Task OnXMPPConnectionChatMarkerDelegate                 (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             ChatMarker         Marker,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// XEP-0115: the capabilities of a peer were determined.
    /// </summary>
    public delegate Task OnXMPPConnectionCapsDiscoveredDelegate             (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             JID                From,
                                                                             DiscoInfo          Info,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// RFC 6120, section 8.3: a stanza was refused. <paramref name="From"/> is the
    /// sender of the error and null when it came from one's own server.
    /// </summary>
    public delegate Task OnXMPPConnectionStanzaErrorDelegate                (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             JID?               From,
                                                                             StanzaError        Error,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// RFC 6120, section 4.9: the server ended the stream with an error.
    /// </summary>
    public delegate Task OnXMPPConnectionStreamErrorDelegate                (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             StreamError        Error,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// XEP-0384: a peer published a different set of devices.
    /// </summary>
    public delegate Task OnXMPPConnectionOmemoDeviceListChangedDelegate     (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             JID                BareJid,
                                                                             OmemoDeviceList    Devices,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// XEP-0084: somebody's picture changed, or was taken down.
    /// </summary>
    /// <param name="Avatars">
    /// What was announced. <b>An empty list means the picture was removed</b> -
    /// which is not the same as never having heard of one, and a client that
    /// confuses them keeps showing a face somebody took down.
    /// </param>
    public delegate Task OnXMPPConnectionAvatarChangedDelegate              (DateTimeOffset             Timestamp,
                                                                             XMPPConnection             Sender,
                                                                             JID                        BareJid,
                                                                             IReadOnlyList<AvatarInfo>  Avatars,
                                                                             CancellationToken          CancellationToken);

    /// <summary>
    /// XEP-0384: a message that arrived encrypted, already decrypted.
    /// </summary>
    public delegate Task OnXMPPConnectionEncryptedMessageDelegate           (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             XMPPMessage        Message,
                                                                             OmemoDecrypted     Omemo,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// XEP-0384 with XEP-0359 in a room: one of our own encrypted lines came back,
    /// and the room gave it a name.
    /// </summary>
    /// <param name="From">The occupant address it came back from - the room and our nickname in it.</param>
    /// <param name="MessageId">The id the line was sent with.</param>
    /// <param name="StanzaId">The name the room gave it.</param>
    public delegate Task OnXMPPConnectionOwnRoomLineNamedDelegate           (DateTimeOffset     Timestamp,
                                                                             XMPPConnection     Sender,
                                                                             JID                From,
                                                                             String             MessageId,
                                                                             String             StanzaId,
                                                                             CancellationToken  CancellationToken);

    /// <summary>
    /// XEP-0384: a known device reports with a different identity key, and its
    /// message was refused.
    /// </summary>
    public delegate Task OnXMPPConnectionOmemoIdentityChangedDelegate       (DateTimeOffset        Timestamp,
                                                                             XMPPConnection        Sender,
                                                                             OmemoIdentityChanged  Change,
                                                                             CancellationToken     CancellationToken);

    /// <summary>
    /// Answers an IQ request this library does not implement itself.
    /// </summary>
    /// <param name="Request">
    /// The payload of the request - the single child of the <c>&lt;iq/&gt;</c>,
    /// which is what the handler was registered for.
    /// </param>
    /// <param name="From">
    /// Who is asking, or <c>null</c> when the request carries no <c>from</c> and
    /// therefore comes from one's own server (RFC 6120, section 8.1.1.1).
    /// </param>
    /// <returns>
    /// What belongs inside the <c>&lt;iq type='result'/&gt;</c>, or <c>null</c> for
    /// an empty result - which is the ordinary answer to a <c>set</c> that worked.
    /// </returns>
    /// <remarks>
    /// This is not an event, and the difference is the point: an event is told and
    /// several may listen, a request is answered and exactly one may. Throwing
    /// refuses with <c>&lt;internal-server-error/&gt;</c>; a refusal that means
    /// something else is the caller's to build, by returning the error payload
    /// their own protocol defines.
    /// </remarks>
    public delegate Task<XElement?> IqRequestHandlerDelegate                (XElement           Request,
                                                                            JID?               From,
                                                                            CancellationToken  CancellationToken);

#endregion


    /// <summary>
    /// XMPP over WebSocket (RFC 7395) with auto-reconnect.
    ///
    /// This class is the transport and protocol layer: WebSocket I/O, SASL,
    /// resource binding and stanza routing. The application-facing session logic
    /// (current chat partner, open contact requests, composite operations) lives in
    /// <see cref="XMPPClient"/>.
    ///
    /// Features:
    /// - SCRAM-SHA-1/256 and SASL PLAIN authentication
    /// - XEP-0030 Service Discovery
    /// - XEP-0060 Publish-Subscribe
    /// - XEP-0085 Chat State Notifications
    /// - XEP-0115 Entity Capabilities
    /// - XEP-0184 Message Delivery Receipts
    /// - XEP-0198 Stream Management (disabled by default)
    /// - XEP-0199 Ping
    /// - XEP-0280 Message Carbons
    /// - XEP-0333 Chat Markers
    /// </summary>
    public sealed class XMPPConnection : IAsyncDisposable
    {

        #region Data

        private URL?             _wsUri;
        private readonly URL     _defaultWsUri;
        private Boolean          _endpointDiscovered;
        private readonly JID     _jid;
        private readonly string  _password;
        private readonly string  _username;
        private readonly string  _domain;

        /// <summary>
        /// What the last SCRAM authentication derived, kept for the next one.
        /// </summary>
        /// <remarks>
        /// A reconnect otherwise pays the PBKDF2 again over the same password, the
        /// same salt and the same iteration count - and servers name counts in the
        /// tens of thousands precisely so that it is not cheap. It stays the
        /// default until an authentication has succeeded, and is only reused when
        /// all three parameters still agree.
        /// </remarks>
        private SaltedPassword _saltedPassword;

        private readonly ILoggerFactory? _loggerFactory;
        private readonly ILogger _logger;

        /// <summary>
        /// Serialises outgoing stanzas. Sending happens from several directions at
        /// once: the keepalive loop, auto-receipts and chat markers from the
        /// receive loop, as well as user actions.
        /// </summary>
        /// <remarks>
        /// The WebSocket contract allows only one outstanding send; whether a
        /// violation is noticed depends on the implementation. On .NET 10
        /// ClientWebSocket serialises internally, and there 200 parallel sends of
        /// 40 kB each stayed error-free and undamaged. Other implementations (older
        /// runtimes, browser WebSockets under WASM) throw
        /// InvalidOperationException instead. The lock makes the assurance
        /// explicit rather than relying on an undocumented implementation detail -
        /// cost: around 150 ms for the 200 sends mentioned.
        /// </remarks>
        private readonly SemaphoreSlim _sendLock = new(1, 1);

        /// <summary>
        /// XEP-0384: the decryptions, one after the other in the order the
        /// messages arrived.
        /// </summary>
        /// <remarks>
        /// <b>Order is not a nicety here.</b> Only the first message to a device
        /// carries the key exchange; the ones after it can be read only once that
        /// one has built the session. Each decryption used to run as a task of its
        /// own, so a second message could overtake the first, find no session, and
        /// be dropped without a word - in a room every time a test ran on its own,
        /// and anywhere a correction followed the line it corrects.
        ///
        /// <b>Off the receive loop all the same</b>, as before: what a decrypted
        /// message is handed to may wait for an answer from the server, and that
        /// answer has to be read by the loop this would otherwise be blocking.
        /// </remarks>
        private          Task  _decryptions      = Task.CompletedTask;
        private readonly Lock  _decryptionsLock  = new();

        private void DecryptInTurn(Func<Task> work)
        {
            lock (_decryptionsLock)
                _decryptions = _decryptions.ContinueWith(async _ =>
                                                         {
                                                             try
                                                             {
                                                                 await work();
                                                             }
                                                             catch (Exception e)
                                                             {
                                                                 _logger.LogWarning(e, "OMEMO: handling a decrypted message failed");
                                                             }
                                                         },
                                                         CancellationToken.None,
                                                         TaskContinuationOptions.None,
                                                         TaskScheduler.Default).Unwrap();
        }

        /// <summary>
        /// How long the teardown waits for the background loops to end before
        /// giving up on them.
        /// </summary>
        private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(5);

        /// <summary>
        /// How long the WebSocket close handshake of the other side is waited for.
        /// Without a bound, CloseAsync blocks indefinitely when the server does not
        /// answer the close frame.
        /// </summary>
        private static readonly TimeSpan CloseHandshakeTimeout = TimeSpan.FromSeconds(3);

        /// <summary>
        /// The WebSocket subprotocol of XMPP (RFC 7395, section 3.1).
        /// </summary>
        private const string WebSocketSubprotocol = "xmpp";

        /// <summary>
        /// Namespace of the stream layer (RFC 6120, section 4.8.2).
        /// </summary>
        private const string StreamNamespace = StreamNegotiation.StreamNamespace;

        /// <summary>
        /// Namespace of XEP-0198 stream management.
        /// </summary>
        private const string StreamManagementNamespace = StreamManagementManager.Namespace;

        /// <summary>
        /// How long the setup phase waits for the answer to one of its IQs.
        /// </summary>
        private static readonly TimeSpan SetupTimeout = TimeSpan.FromSeconds(10);

        /// <summary>
        /// How long a request sent through <see cref="SendIqAsync"/> waits for its
        /// answer.
        /// </summary>
        /// <remarks>
        /// Settable so that a test can reach the case of an answer arriving after
        /// the waiting was given up on, without waiting out ten seconds for it.
        /// Deliberately not part of the public surface: whether an application
        /// should set this is a question of its own, and a wrong answer to it is
        /// either a client that gives up on slow servers or one that hangs on
        /// broken ones.
        /// </remarks>
        internal TimeSpan IqTimeout { get; set; } = SetupTimeout;

        /// <summary>
        /// How long one attempt may take until the WebSocket stands: looking up
        /// the address, TCP, TLS and the answer to the upgrade request together.
        /// </summary>
        /// <remarks>
        /// Longer than <see cref="SetupTimeout"/>, because the addresses of a name
        /// are tried one after the other, and Windows gives one that answers
        /// nothing about 21 seconds. With a limit below that, a server whose IPv6
        /// is broken would never be reached at the IPv4 address it has as well.
        ///
        /// Settable for the tests only, as <see cref="IqTimeout"/> is.
        /// </remarks>
        internal TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(30);

        /// <summary>
        /// The largest stanza that is read off the socket, in bytes.
        /// </summary>
        /// <remarks>
        /// RFC 6120, section 13.12 asks for a limit, and until now there was none:
        /// both receive loops appended into a StringBuilder for as long as frames
        /// kept coming. A single WebSocket message can be announced in as many
        /// continuation frames as the sender likes, so the far side could grow this
        /// process until the machine gave out - and it costs the sender nothing but
        /// the sending.
        ///
        /// Four mebibytes because a stanza is not a file. What legitimately gets
        /// large here is a roster with tens of thousands of entries or a bundle
        /// with many devices, and both stay far below it; anything that shares a
        /// file goes over HTTP (XEP-0363) and not through this stream.
        ///
        /// <b>The connection is given up, not the stanza.</b> Reading a frame to
        /// its end in order to discard it is doing the work the attacker asked
        /// for, and a peer that sends one of these is either broken or hostile.
        /// </remarks>
        public const Int64 MaxStanzaBytes = 4 * 1024 * 1024;

        /// <summary>
        /// IQs whose answer someone is waiting for right now, by their id.
        ///
        /// Replaces the earlier approach of the setup phase, which read up to ten
        /// frames from the socket itself and discarded everything that did not look
        /// like the expected answer. Discarded that way were messages, presence and
        /// roster pushes too; and because "looks like" was a
        /// <c>Contains("id='roster1'")</c> on the raw text, a message with that
        /// character sequence in it could also replace the answer.
        /// </summary>
        private readonly Dictionary<string, PendingIq> _pendingIqs = new();

        /// <summary>
        /// An IQ that has gone out, and whom its answer has to come from.
        /// </summary>
        /// <param name="Completion">Whoever is waiting for it.</param>
        /// <param name="ExpectedFrom">
        /// The entity that was addressed - or null when the request carried no
        /// <c>to</c> and thereby went to one's own server (RFC 6120, section
        /// 10.3.3).
        /// </param>
        private sealed record PendingIq(TaskCompletionSource<XElement>  Completion,
                                        String?                         ExpectedFrom);

        /// <summary>
        /// Identifiers of IQs this side sent and then gave up on, with the moment
        /// it gave up.
        /// </summary>
        /// <remarks>
        /// <b>A late answer is an answer, not an unsolicited stanza.</b> When an IQ
        /// times out the waiting party is released and the identifier taken out of
        /// <see cref="_pendingIqs"/> - and the answer that arrives a second later
        /// then belongs to nobody. Up to here it took the only route left to it and
        /// was announced through <see cref="OnStanzaError"/>, which is the route an
        /// application puts in front of its user.
        ///
        /// What that looked like: the device list of a contact is fetched before
        /// every encrypted send. Their server took longer than the ten seconds, the
        /// fetch gave up and sent in the clear, and the <c>item-not-found</c> that
        /// came afterwards stood on the screen as a refused stanza - for a request
        /// the program had made itself and had already decided about.
        ///
        /// <b>Not a cache of answers.</b> Nothing out of a late answer is believed
        /// or passed on; the identifier is recognised as this side's own so the
        /// stanza can be dropped with a line in the log instead of an alarm.
        /// Consumed on use, because exactly one answer belongs to one request - a
        /// second one carrying the same identifier is unsolicited after all.
        /// </remarks>
        private readonly Dictionary<String, DateTimeOffset> _abandonedIqs = new (StringComparer.Ordinal);

        /// <summary>
        /// How long an abandoned identifier stays recognisable. Long enough for a
        /// server that is slow, short enough that an identifier reused afterwards
        /// is nobody's.
        /// </summary>
        private static readonly TimeSpan AbandonedIqMemory = TimeSpan.FromMinutes(5);

        /// <summary>
        /// How many abandoned identifiers are kept at most. A client whose server
        /// has stopped answering altogether must not grow a list for it.
        /// </summary>
        private const Int32 MaxAbandonedIqs = 256;

        /// <summary>
        /// The last error from <see cref="ConnectInternalAsync"/> - so that
        /// <see cref="ConnectAsync"/> can pass it on to the caller instead of
        /// merely reporting it.
        /// </summary>
        private Exception? _lastConnectError;
        private readonly object _iqLock = new();

        /// <summary>
        /// Handlers for IQ requests this library does not implement itself, keyed by
        /// the namespace and the element name of the payload.
        /// </summary>
        /// <remarks>
        /// Everything above this point answers one named XEP, and what none of them
        /// claims is refused with <c>&lt;service-unavailable/&gt;</c> - correct by
        /// RFC 6120, section 8.4, and the reason this library could not carry a
        /// protocol of somebody else's. An IQ is the natural shape for one: a
        /// request with a payload and an answer that belongs to it, correlated by
        /// id, with errors already defined.
        ///
        /// Separate from the pending answers above, and deliberately so. Those are
        /// requests <i>this</i> side is waiting on, addressed by id and alive for
        /// one exchange; these are standing offers to answer, addressed by what the
        /// payload is called.
        /// </remarks>
        private readonly Dictionary<(String Namespace, String Element), IqRequestHandlerDelegate> _iqHandlers = new();

        private readonly object _iqHandlerLock = new();

        /// <summary>
        /// The lower bound for the SASL negotiation. Belongs to the connection and
        /// not to the individual connection attempt: its value arises precisely
        /// from the fact that it survives the reconnect.
        /// </summary>
        private readonly SaslMechanismPolicy _saslPolicy = new();

        /// <summary>
        /// What the last <c>&lt;features/&gt;</c> announced, kept for XEP-0474.
        /// Per connection attempt rather than per connection: a reconnect gets a
        /// new announcement, and checking a new server-first-message against an old
        /// list would refuse a login for no reason.
        /// </summary>
        private List<string>? _offeredMechanisms;
        private List<string>? _offeredChannelBindings;

        /// <summary>
        /// The certificate the server presented, caught in the TLS validation
        /// callback. Null over plaintext.
        /// </summary>
        private X509Certificate2? _serverCertificate;

        /// <summary>
        /// The <c>tls-server-end-point</c> data for this connection, or null when
        /// there is nothing to bind to - no TLS, or a certificate RFC 5929 defines
        /// no hash for.
        /// </summary>
        private Byte[]? ChannelBindingData => TlsServerEndPoint.For(_serverCertificate);

        /// <summary>
        /// Whether the last SCRAM login had its announcement verified per XEP-0474.
        /// </summary>
        /// <remarks>
        /// Readable rather than merely logged, because "verified" and "the server
        /// does not do it" are the same colour to anyone who only asks whether the
        /// login worked. A mismatch never arrives here - it throws.
        /// </remarks>
        public SaslDowngradeProtectionResult DowngradeProtection { get; private set; }
            = SaslDowngradeProtectionResult.NotOffered;

        /// <summary>
        /// Whether an announcement the server signed differently than it arrived
        /// breaks the login off (XEP-0474). Default true.
        /// </summary>
        /// <remarks>
        /// The escape hatch for a version skew rather than for an attack. XEP-0474
        /// is Experimental at 0.5.0; if a later revision changes how the hashed
        /// string is built, a server on that revision and a man in the middle are
        /// indistinguishable from here - both produce an <c>h</c> this client does
        /// not expect. Fail-closed stays the default, because the alternative is
        /// ignoring the downgrade this exists to catch; whoever has established
        /// which of the two they are looking at can set this to false and still
        /// sees <see cref="DowngradeProtection"/> report
        /// <see cref="SaslDowngradeProtectionResult.Mismatch"/> afterwards.
        /// </remarks>
        public Boolean RefuseOnAnnouncementMismatch { get; set; } = true;

        /// <summary>
        /// The SASL mechanism the last successful login used, exactly as it was
        /// named on the wire - <c>SCRAM-SHA-256-PLUS</c> and <c>SCRAM-SHA-256</c>
        /// are different answers.
        /// </summary>
        /// <remarks>
        /// Readable because everything about channel binding is invisible when it
        /// works: the login succeeds either way, and the only difference between a
        /// bound exchange and an unbound one is which name went across. Without
        /// this, "did we bind" is not a question anybody can ask afterwards.
        /// </remarks>
        public String? NegotiatedSaslMechanism { get; private set; }

        /// <summary>
        /// Whether to use the SASL2 profile (XEP-0388) when the server offers it.
        /// Default true.
        /// </summary>
        /// <remarks>
        /// A switch and not a constant so the older profile stays measurable. With
        /// this always on, a client would never take the RFC 6120 route against a
        /// server that offers both, and that half of the negotiation would quietly
        /// stop being tested - which is how a path rots without anybody being told.
        /// </remarks>
        public Boolean UseSasl2 { get; set; } = true;

        /// <summary>
        /// Whether the login that is running, or the last one, went through SASL2.
        /// </summary>
        public Boolean UsedSasl2 => _usingSasl2;

        private Boolean _usingSasl2;

        /// <summary>
        /// Whether to accept a server's invitation to upgrade this account's stored
        /// key material (XEP-0480). Default true.
        /// </summary>
        /// <remarks>
        /// What the upgrade sends is a SaltedPassword, and for the mechanism it
        /// belongs to that is password-equivalent: whoever reads it can answer any
        /// challenge for this account from then on. It travels only inside a
        /// completed, authenticated exchange over TLS - never on the first frame,
        /// never before the server has proved with its own signature that it knows
        /// the existing material.
        ///
        /// Off means the account simply keeps the mechanisms it has. That costs
        /// nothing today and is the right setting for anyone who would rather their
        /// client never derived new key material at a server's asking.
        /// </remarks>
        public Boolean PerformScramUpgrades { get; set; } = true;

        /// <summary>
        /// The upgrade tasks the last <c>&lt;features/&gt;</c> offered and this
        /// client is prepared to run.
        /// </summary>
        private String[] _offeredUpgrades = [];

        /// <summary>
        /// The mechanism the last login upgraded this account to, or null when
        /// none did. For the tests, and for anybody wanting to know whether it
        /// happened.
        /// </summary>
        public SCRAMMechanism? UpgradedTo { get; private set; }

        /// <summary>
        /// Whether to bind the resource inline during SASL2 (XEP-0386) when the
        /// server offers it. Default true.
        /// </summary>
        public Boolean UseInlineBind { get; set; } = true;

        /// <summary>
        /// The <c>&lt;tag/&gt;</c> offered for the generated resource, or null to
        /// send none.
        /// </summary>
        /// <remarks>
        /// A hint about the software, and the only influence a client has: the
        /// server generates the resource and XEP-0386 gives no way to propose one.
        /// So <see cref="Resource"/> is *not* honoured on this path, and a caller
        /// who set it and got something else has not been ignored - they have been
        /// bound by a server that decides. The tag defaults to that wish anyway,
        /// which is as close as the extension allows.
        ///
        /// It travels to everybody the account talks to, as part of the full JID.
        /// XEP-0386 therefore says a client MUST NOT put anything private in it -
        /// a host name, a user name - and the default here is the software name for
        /// exactly that reason.
        /// </remarks>
        public String? BindTag { get; set; }

        /// <summary>
        /// Whether the last login bound its resource inline rather than with an
        /// <c>&lt;iq/&gt;</c>.
        /// </summary>
        public Boolean BoundInline { get; private set; }

        private Boolean _bind2Offered;

        private ClientWebSocket? _webSocket;

        /// <summary>
        /// The invoker a connection with a <see cref="DialAddress"/> is made
        /// through. ClientWebSocket does not own an invoker it is handed, so this
        /// class does, and disposes it with the socket.
        /// </summary>
        private HttpMessageInvoker? _dialInvoker;

        private CancellationTokenSource? _cts;
        private Task? _receiveTask;
        private Task? _keepaliveTask;

        private int _messageIdCounter;
        private int _pepCounter;
        private int _reconnectAttempts;

        /// <summary>
        /// The attempt to connect that is running or ran last - by a caller or in
        /// the background - and what ends it early.
        /// </summary>
        private Task? _connecting;
        private CancellationTokenSource? _connectingCts;
        private readonly Lock _connectingLock = new();
        private bool _intentionalDisconnect;

        /// <summary>
        /// Set when the server ended the stream with a non-recoverable condition
        /// (RFC 6120, section 4.9). Suppresses the automatic reconnect, which would
        /// otherwise trigger the same error again. Reset on every deliberate
        /// connection attempt.
        /// </summary>
        private bool _fatalStreamError;

        #endregion

        #region Properties

        // Reconnect settings
        public int MaxReconnectAttempts { get; set; } = 5;
        public TimeSpan InitialReconnectDelay { get; set; } = TimeSpan.FromSeconds(1);
        public TimeSpan MaxReconnectDelay { get; set; } = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Whether a connection that <b>stood</b> and was lost is tried for until
        /// it is back, rather than <see cref="MaxReconnectAttempts"/> times.
        /// </summary>
        /// <remarks>
        /// Off by default, and for a program somebody sits in front of that is
        /// right: five attempts, then say so. A program that runs unattended has
        /// nobody to say it to - with the delays above, a server that is away for
        /// more than half a minute would leave it signed out for good.
        ///
        /// Only for a connection that stood. The very first one keeps its limit:
        /// <see cref="ConnectAsync"/> has a caller who is waiting for an answer,
        /// and a wrong host name does not get right by being asked again.
        ///
        /// <see cref="DisconnectAsync"/> ends it at any time, and so does a new
        /// <see cref="ConnectAsync"/>. A refused login and a stream error that is
        /// not recoverable still end it as well - but not a login the server could
        /// not check for the moment (<see cref="AuthenticationException.IsTemporary"/>).
        /// </remarks>
        public bool KeepReconnecting { get; set; }

        // Keepalive - prevents the inactivity timeout from the server
        public TimeSpan KeepaliveInterval { get; set; } = TimeSpan.FromSeconds(25);
        public bool KeepaliveEnabled { get; set; } = true;

        /// <summary>
        /// The priority that every presence of this client carries (RFC 6121,
        /// section 4.7.2.3); <c>null</c> leaves the element out.
        /// </summary>
        /// <remarks>
        /// It is the only way for a client to say how much it is meant when a
        /// message goes to the account and not to it. Negative means: not at all -
        /// the device stays addressable directly and keeps out of the rest. The
        /// server goes by it (RFC 6121, section 8.5.2.1.1), and offline storage,
        /// too, is only delivered late to a resource with a non-negative priority
        /// (XEP-0160).
        ///
        /// The range is bounded to -128 up to +127; a value beside it gets clamped
        /// by the server rather than refused.
        /// </remarks>
        public int? PresencePriority { get; set; }

        // XEP-0198: Stream management. The earlier switching-off because of
        // "ejabberd compatibility problems" went back to the faulty counting. That
        // is fixed, tested against XMPPServer and by now evidenced against
        // Prosody 13: after a complete session setup both sides report the same
        // state, down to the counter.
        //
        // With that the reason for the switched-off default has fallen away.
        // Whoever does not want it switches it off - at runtime with /sm off. It is
        // requested anyway only when the server announces it; a server without
        // XEP-0198 notices nothing of this line.
        public bool StreamManagementEnabled { get; set; } = true;

        /// <summary>
        /// The weakest SASL mechanism that may still be used - null demands nothing
        /// and leaves the choice to the server's announcement alone.
        /// </summary>
        /// <remarks>
        /// Permitted are PLAIN, SCRAM-SHA-1 and SCRAM-SHA-256; another name is
        /// refused instead of silently demanding nothing at all. Whoever knows that
        /// their server can do SCRAM sets it here: then the lower bound takes hold
        /// already on the very first connection attempt, which
        /// <see cref="PinnedSaslMechanism"/> naturally cannot protect yet.
        /// </remarks>
        public string? MinimumSaslMechanism
        {
            get => _saslPolicy.Minimum;
            set => _saslPolicy.Minimum = value;
        }

        /// <summary>
        /// The mechanism the last login succeeded with - and thereby the lower
        /// bound for the next one. Null before the first.
        /// </summary>
        /// <remarks>
        /// If the server offers less afterwards, no connection comes about any
        /// more. That is intended: a server that could do SCRAM and suddenly offers
        /// only PLAIN has either been reconfigured or is not the same one at all
        /// any more.
        /// </remarks>
        public string? PinnedSaslMechanism => _saslPolicy.Pinned;

        /// <summary>
        /// The resource wished for during resource binding; null leaves the choice
        /// to the server (RFC 6120, section 7.6).
        /// </summary>
        /// <remarks>
        /// The default value comes from the console application and is really too
        /// narrow for a library - two users in the same process thereby wish for
        /// the same resource. It stays out of consideration for existing callers,
        /// but can now be set.
        /// </remarks>
        public string? Resource { get; set; } = $"console-{Environment.ProcessId}";

        /// <summary>
        /// Validation of the server certificate with <c>wss://</c>. Null leaves it
        /// to the operating system - the server then needs a certificate the
        /// machine trusts anyway.
        /// </summary>
        /// <remarks>
        /// Intended for certificates that no known CA has signed: a test server, a
        /// company's own CA, a pinned fingerprint. Whoever puts a validation in
        /// here that always returns true has reduced TLS to encryption without
        /// authentication - that helps against a recording, not against a man in
        /// the middle.
        /// </remarks>
        public RemoteCertificateValidationCallback? ServerCertificateValidator { get; set; }

        /// <summary>
        /// Where the WebSocket connection is actually dialled, given by hand instead
        /// of resolving the host of <see cref="WebSocketUri"/>. Null, the default,
        /// leaves it to DNS.
        /// </summary>
        /// <remarks>
        /// The endpoint names the origin, and the origin is what the server is
        /// asked for: it is the TLS server name and the Host field of the upgrade.
        /// This changes only which address the TCP connection goes to - the one
        /// thing DNS would otherwise have answered. The port stays the endpoint's.
        ///
        /// Wanted wherever a server is reachable at an address that is not its
        /// name: a test server for jabber.test listening on the loopback, a host
        /// whose name does not resolve from where the client stands. Until D143 the
        /// only way to reach one was to put the address into the endpoint instead -
        /// wss://localhost for a server whose certificate says jabber.test - and a
        /// server that keeps to RFC 9110, Section 7.4 refuses that with 421
        /// (Misdirected Request), because the request then asks for an origin the
        /// certificate does not cover. Hermod does, since 6c94974d.
        ///
        /// Nothing about the certificate check changes: it runs against whatever
        /// the server presents, through <see cref="ServerCertificateValidator"/>
        /// when one is set, exactly as without a dial address.
        ///
        /// <c>System.Net.IPAddress</c> written out, because Hermod has a static
        /// class of the same name in a namespace this file imports.
        /// </remarks>
        public System.Net.IPAddress? DialAddress { get; set; }

        // State
        public ConnectionState State { get; private set; } = ConnectionState.Disconnected;
        public JID FullJid { get; private set; }

        /// <summary>
        /// The account this connection belongs to.
        /// </summary>
        /// <remarks>
        /// Read off the bound JID once there is one, and otherwise off the address
        /// this connection was built with. The second half is new and closes a
        /// small hole: the bare JID is settled at construction - authentication
        /// decides it, binding only appends a resource - yet before the first
        /// connect this returned the empty string, because it had nothing but
        /// <see cref="FullJid"/> to look at.
        /// </remarks>
        public JID     BareJid

            => FullJid.IsNotNullOrEmpty
                   ? FullJid.Bare
                   : _jid;

        public String  Domain
            => _domain;

        /// <summary>
        /// The endpoint that is connected to: the one given, the one found through
        /// XEP-0156 or the default value - in that order of precedence.
        /// </summary>
        public URL     WebSocketUri
            => _wsUri ?? _defaultWsUri;

        /// <summary>
        /// XEP-0156: What the endpoint is searched with when the caller has named
        /// none. Without one the <c>host-meta</c> of the domain is loaded over
        /// HTTPS.
        /// </summary>
        public AltConnectionsResolver? EndpointDiscovery { get; set; }
        public List<string> ServerFeatures { get; } = [];

        /// <summary>
        /// XEP-0352: Has the server announced client state indication?
        /// </summary>
        public bool SupportsClientStateIndication { get; private set; }

        /// <summary>
        /// XEP-0352: Is a human being looking right now? Default true - a stream
        /// always begins active (section 4.2).
        /// </summary>
        /// <remarks>
        /// The value outlasts a connection drop, the state on the server does not:
        /// per section 5.2 a resumed stream, too, begins active again. That is why
        /// the client declares itself inactive anew after every setup, as long as
        /// it is - the phone is, after all, still lying in the same pocket.
        /// </remarks>
        public bool ClientIsActive { get; private set; } = true;

        // Core Managers
        public Roster Roster { get; }
        public ReceiptTracker Receipts { get; }
        public CarbonManager? Carbons { get; private set; }
        public PubSubManager? PubSub { get; private set; }

        // Advanced Managers (XEP-0030, 0115, 0198, 0199)
        public PingManager? Ping { get; private set; }
        public DiscoManager? Disco { get; private set; }
        public EntityCapsManager? EntityCaps { get; private set; }
        public StreamManagementManager? StreamManagement { get; private set; }

        #endregion

        #region Events

        // Events - Core
        /// <summary>
        /// A received message - fully assembled.
        /// </summary>
        /// <remarks>
        /// Here stood a list of individual values that grew longer with every
        /// extension: first five, with the delay stamp eight, with the correction
        /// nine. A row of alike strings whose meaning hangs on their position alone
        /// is a mix-up waiting for its opportunity.
        ///
        /// It is assembled here and not at the caller: <b>only here is the stanza
        /// still available.</b> That is exactly what the delay stamp went past -
        /// the caller set the time of day itself and could not possibly know that a
        /// different one stood in the stanza (see D59).
        /// </remarks>
        public event OnXMPPConnectionMessageDelegate? OnMessage;
        public event OnXMPPConnectionPresenceDelegate? OnPresence;
        public event OnXMPPConnectionChatStateDelegate? OnChatState;
        public event OnXMPPConnectionReceiptReceivedDelegate? OnReceiptReceived;
        public event OnXMPPConnectionCarbonMessageDelegate? OnCarbonMessage;
        public event OnXMPPConnectionPubSubEventDelegate? OnPubSubEvent;

        /// <summary>
        /// Someone applies for a subscription to a node of our own (XEP-0060,
        /// section 8.6.1).
        /// </summary>
        /// <remarks>
        /// <b>An event and not a callback.</b> The application is answered with
        /// <see cref="PubSubAnswerSubscriptionRequestAsync"/>, and by whoever sees
        /// the report - a client that agreed of its own accord would decide about
        /// someone else's access by a rule nobody has seen.
        /// </remarks>
        public event OnXMPPConnectionPubSubSubscriptionRequestDelegate? OnPubSubSubscriptionRequest;
        public event OnXMPPConnectionRawXmlDelegate? OnRawXml;
        public event OnXMPPConnectionErrorDelegate? OnError;
        public event OnXMPPConnectionSpoofingAttemptDelegate? OnSpoofingAttempt;
        public event OnXMPPConnectionStateChangedDelegate? OnStateChanged;

        // Events - Advanced
        public event OnXMPPConnectionChatMarkerDelegate? OnChatMarker;
        public event OnXMPPConnectionCapsDiscoveredDelegate? OnCapsDiscovered;

        /// <summary>
        /// RFC 6120, section 8.3: A stanza was refused by the peer. The first
        /// parameter is the sender of the error; it is null when the error came
        /// from one's own server.
        /// </summary>
        public event OnXMPPConnectionStanzaErrorDelegate? OnStanzaError;

        /// <summary>
        /// RFC 6120, section 4.9: The server ended the stream with an error.
        /// Whether a reconnect follows is said by
        /// <see cref="StreamError.IsRecoverable"/>.
        /// </summary>
        public event OnXMPPConnectionStreamErrorDelegate? OnStreamError;

        /// <summary>
        /// XEP-0045: the rooms this client is in.
        /// </summary>
        /// <remarks>
        /// Null until the connection has been built up, and <b>replaced on every
        /// reconnect</b> along with the other managers. Which is why the events
        /// below are re-raised here rather than subscribed to on the manager: a
        /// handler hung on the manager is gone the first time the connection drops,
        /// and gone quietly.
        ///
        /// The rooms do not survive a reconnect either, and that is not a gap but
        /// the truth of it: the server dropped this client's presence, so it is in
        /// no room any more. Whoever wants to be back in one has to enter it again.
        /// </remarks>
        public MucManager? Muc { get; private set; }

        /// <summary>
        /// XEP-0313: the archive a server kept.
        /// </summary>
        /// <remarks>
        /// Replaced on every reconnect like the other managers. Nothing of a query
        /// survives that, which is right: a query is a question asked over one
        /// connection, and an answer arriving over another belongs to nobody.
        /// </remarks>
        public MamManager? Mam { get; private set; }

        /// <summary>
        /// XEP-0363: where a file can be put so that it can be sent.
        /// </summary>
        /// <remarks>
        /// Replaced on every reconnect like the other managers - and this one drops
        /// something on the way that the others do not: the service it found. That
        /// is deliberate. A slot is good for minutes, the address it came from is
        /// good for as long as the server says so, and a client that kept either
        /// across a reconnect would be holding a promise made to a session that no
        /// longer exists.
        /// </remarks>
        public UploadManager? Upload { get; private set; }

        /// <summary>XEP-0045: this client is now in a room.</summary>
        public event OnRoomJoinedDelegate?       OnRoomJoined;

        /// <summary>XEP-0045: this client is out of a room - by choice or not.</summary>
        public event OnRoomLeftDelegate?         OnRoomLeft;

        /// <summary>XEP-0045: somebody entered a room.</summary>
        public event OnOccupantDelegate?         OnOccupantJoined;

        /// <summary>XEP-0045: somebody in a room changed - their role, their presence.</summary>
        public event OnOccupantDelegate?         OnOccupantChanged;

        /// <summary>XEP-0045: somebody left a room, or was removed from it.</summary>
        public event OnOccupantDelegate?         OnOccupantLeft;

        /// <summary>XEP-0045: somebody in a room is called something else now.</summary>
        public event OnOccupantRenamedDelegate?  OnOccupantRenamed;

        /// <summary>XEP-0045: the subject of a room.</summary>
        public event OnRoomSubjectDelegate?      OnRoomSubject;

        /// <summary>XEP-0045: somebody wants us in a room we are not in.</summary>
        public event OnRoomInvitationDelegate?      OnRoomInvitation;

        /// <summary>XEP-0045: somebody we invited is not coming.</summary>
        public event OnInvitationDeclinedDelegate?  OnInvitationDeclined;

        /// <summary>XEP-0045: a room would not pass an invitation of ours on.</summary>
        public event OnInvitationRefusedDelegate?   OnInvitationRefused;

        /// <summary>XEP-0045, section 10.9: a room we were in has been taken down.</summary>
        public event OnRoomDestroyedDelegate?       OnRoomDestroyed;

        /// <summary>XEP-0045, section 8.6: somebody is asking to be allowed to speak.</summary>
        public event OnVoiceRequestedDelegate?      OnVoiceRequested;

        /// <summary>XEP-0313: one message out of an archive, as it arrives.</summary>
        public event OnArchivedMessageDelegate?     OnArchivedMessage;

        #endregion

        #region Constructor(s)

        /// <summary>
        /// Creates a new WebSocket-based XMPP connection
        /// </summary>
        /// <param name="jid">The account to log in as, in the form user@domain</param>
        /// <param name="password">Password for the SASL authentication</param>
        /// <param name="wsUri">
        /// WebSocket endpoint. Without one the <c>host-meta</c> of the domain is
        /// asked before the first connect (XEP-0156); if none is found there, it
        /// stays at wss://{domain}:5443/ws (the ejabberd default).
        /// </param>
        /// <param name="LoggerFactory">Optional logger factory; without one nothing is logged</param>
        /// <exception cref="ArgumentException">If the address names a domain and no account.</exception>
        /// <remarks>
        /// A <see cref="JID"/> and not a <c>String</c>, although this is the one
        /// boundary at which the address comes from a human being. It was a String
        /// until recently, and the first thing done with it was <c>JID.Parse</c> -
        /// which says the parameter had been a JID all along and was merely spelled
        /// as a String. What that cost was the error: a mistyped address came back
        /// as an <c>ArgumentException</c> out of a constructor, several frames away
        /// from the text somebody typed, and everything in between was already
        /// written as though the address were sound.
        ///
        /// Parsing at the call site puts the failure where the text is, and makes
        /// the preparation visible instead of hiding it in here: <c>JID.Parse</c>
        /// is PRECIS for the localpart and IDNA for the domain, so
        /// "ALICE@Example.COM" reaches the server as what it is rather than as
        /// typed. It also splits per RFC 7622 §3.2 - at the first '/' and only then
        /// at the '@' - which is why "a.example.com/b@example.net" is a resource
        /// and not a localpart, and why "alice@example.com/phone" does not end up
        /// as the endpoint wss://example.com/phone:5443/ws.
        /// </remarks>
        public XMPPConnection(JID                jid,
                              string             password,
                              URL?               wsUri           = null,
                              ILoggerFactory?    LoggerFactory   = null)
        {

            _password  = password;

            // A bare domain is a JID and not a login, and it is now the only thing
            // left here to object to: whatever else the address might have been
            // wrong about was settled by whoever parsed it.
            if (jid.Localpart is null)
                throw new ArgumentException(
                          $"'{jid}' names a domain and no account. A login JID has the form " +
                          "'user@domain'.",
                          nameof(jid));

            _jid            = jid.Bare;
            _username       = jid.Localpart;
            _domain         = jid.Domainpart;

            // A resource typed along is a wish and not a mistake: whoever writes
            // "alice@example.com/phone" is saying which device this is. It only
            // sets the default - <see cref="Resource"/> stays settable, and the
            // server has the last word at binding anyway.
            if (jid.Resourcepart is not null)
                Resource    = jid.Resourcepart;

            // Kept apart: without one, the host-meta of the domain is asked before
            // the first connect (XEP-0156). Whoever names an endpoint is not asked
            // - the XEP is explicitly the fallback route, not the first address.
            _wsUri          = wsUri;
            _defaultWsUri   = URL.Parse($"wss://{_domain}:5443/ws");

            _loggerFactory  = LoggerFactory;
            _logger         = CreateLogger<XMPPConnection>();

            Roster          = new Roster(LoggerFactory);

            Receipts        = new ReceiptTracker(
                                  CreateLogger<ReceiptTracker>()
                              );

            Receipts.OnReceiptReceived += async (timestamp, sender, messageId, from, ct)

                => await OnReceiptReceived.InvokeAllAsync(
                             handler => handler(
                                            timestamp,
                                            this,
                                            from,
                                            messageId,
                                            ct
                                        ),
                             _logger
                         );

        }

        #endregion


        /// <summary>
        /// The token that dies with this connection - for raising events on
        /// paths that carry none of their own.
        /// </summary>
        private CancellationToken ConnectionToken
            => _cts?.Token ?? CancellationToken.None;

        private ILogger CreateLogger<T>()
        {

            if (_loggerFactory is null)
                return NullLogger<T>.Instance;

            return _loggerFactory.CreateLogger<T>();

        }


        /// <summary>
        /// Establishes the connection and logs in.
        /// </summary>
        /// <exception cref="AuthenticationException">
        /// The login was refused.
        /// </exception>
        /// <exception cref="XMPPProtocolException">
        /// The negotiation failed - through a timeout, for instance.
        /// </exception>
        /// <remarks>
        /// A failed setup <b>throws</b> and does not return silently. Until D31 it
        /// did exactly that: the error went to <c>OnError</c> and to the state, and
        /// whoever had subscribed to nothing saw no difference between succeeded
        /// and failed - and carried on working on a connection that does not exist.
        ///
        /// Thrown is the original error and not a shell around it: a wrong password
        /// is something other than a timeout, and the caller shall be able to tell
        /// them apart without reading a message.
        ///
        /// Only this route throws. The reconnect attempt in the background runs
        /// through the same <see cref="ConnectInternalAsync"/>, but has no caller
        /// it could owe anything to - it keeps reporting through events. That is
        /// why the decision stands here and not there.
        /// </remarks>
        public async Task ConnectAsync(CancellationToken ct = default)
        {

            // An attempt still running in the background ends first. Two of them
            // at once would each clear away the socket of the other.
            await StopConnectingAsync();

            _intentionalDisconnect = false;
            _reconnectAttempts = 0;

            // A deliberate connection attempt lifts the lock from an earlier stream
            // error: the caller knows what they are doing.
            _fatalStreamError = false;

            _lastConnectError = null;

            await StartConnecting(ConnectInternalAsync, ct);

            if (State == ConnectionState.Connected)
                return;

            // Rethrow the original error with its own stack - do not repackage it.
            // For the caller the interesting place is the one where it went wrong,
            // and not this one here.
            if (_lastConnectError is not null)
                ExceptionDispatchInfo.Capture(_lastConnectError).Throw();

            // Without a recorded error only the finding itself remains: that
            // happens when the reconnect attempts are used up without the last
            // attempt having even begun.
            throw new XMPPProtocolException(
                      $"Establishing the connection to {WebSocketUri} failed, state: {State}.");

        }

        /// <summary>
        /// Searches for the endpoint through XEP-0156, in case the caller has named
        /// none.
        /// </summary>
        /// <remarks>
        /// <b>At most once per connection, across reconnects too.</b> The reconnect
        /// attempt runs in a loop; one query per pass would mean, with a server
        /// that is currently away, waiting twenty times for an HTTPS answer that
        /// does not exist.
        ///
        /// If the search stays without a result, it is not repeated and the default
        /// value stays. That is the order of precedence of the XEP: the discovery
        /// is the fallback route, and a fallback route that fails itself must not
        /// hold up the connection setup.
        /// </remarks>
        private async Task DiscoverEndpointAsync(CancellationToken ct)
        {

            if (_wsUri is not null || _endpointDiscovered)
                return;

            _endpointDiscovered = true;

            var foundURL = await (EndpointDiscovery ?? new AltConnectionsResolver()).
                                      DiscoverWebSocketAsync(_domain, ct);

            if (foundURL is not null)
            {
                _logger.LogInformation("XEP-0156: {WebSocketUri} from the host-meta of {Domain}",
                                       foundURL, _domain);
                _wsUri = foundURL;
            }

            else
                _logger.LogDebug("XEP-0156: no WebSocket endpoint for {Domain}, it stays at {WebSocketUri}",
                                 _domain, _defaultWsUri);

        }

        /// <summary>
        /// Ends the receive and keepalive loop of the current connection, waits for
        /// their end and releases the CancellationTokenSource and the socket.
        /// </summary>
        /// <remarks>
        /// Without this teardown a reconnect overwrites the old
        /// CancellationTokenSource without cancelling it: the loops of the previous
        /// connection then keep running, reach the new socket through the fields
        /// and accumulate with every reconnect.
        /// </remarks>
        private async Task ShutdownConnectionAsync()
        {

            var cts           = _cts;
            var receiveTask   = _receiveTask;
            var keepaliveTask = _keepaliveTask;
            var webSocket     = _webSocket;
            var dialInvoker   = _dialInvoker;

            _cts           = null;
            _receiveTask   = null;
            _keepaliveTask = null;
            _webSocket     = null;
            _dialInvoker   = null;

            CancelPendingIqs();

            if (cts is null && webSocket is null)
            {
                dialInvoker?.Dispose();
                return;
            }

            if (cts is not null)
            {
                try
                {
                    await cts.CancelAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Cancelling the background tasks failed (ignored)");
                }
            }

            var pending = new List<Task>(2);
            if (receiveTask   is not null) pending.Add(receiveTask);
            if (keepaliveTask is not null) pending.Add(keepaliveTask);

            if (pending.Count > 0)
            {
                try
                {
                    // Wait, so that the old loops no longer touch the new socket.
                    await Task.WhenAll(pending).WaitAsync(ShutdownTimeout);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Background tasks not ended within {Timeout}s",
                                     ShutdownTimeout.TotalSeconds);
                }
            }

            cts?.Dispose();
            webSocket?.Dispose();

            // After the socket and not before it: the handler under the invoker
            // holds the connection the socket is still closing over.
            dialInvoker?.Dispose();

        }

        /// <summary>
        /// The one place the server's certificate is judged, whichever way the
        /// connection was made.
        /// </summary>
        /// <remarks>
        /// It also keeps the certificate: this callback is the only place .NET
        /// hands a ClientWebSocket's server certificate to anybody, and
        /// tls-server-end-point (RFC 5929) is a hash of exactly that certificate.
        /// </remarks>
        private Boolean ValidateServerCertificate(Object            sender,
                                                  X509Certificate?  certificate,
                                                  X509Chain?        chain,
                                                  SslPolicyErrors   sslPolicyErrors)
        {

            _serverCertificate = certificate as X509Certificate2;

            return ServerCertificateValidator is not null
                       ? ServerCertificateValidator(sender, certificate, chain, sslPolicyErrors)
                       : sslPolicyErrors == SslPolicyErrors.None;

        }

        /// <summary>
        /// An invoker that dials the given address and leaves everything else to
        /// the endpoint: the TLS server name and the Host field still say what
        /// <see cref="WebSocketUri"/> says, as they would after a DNS answer.
        /// </summary>
        private HttpMessageInvoker DialingInvoker(System.Net.IPAddress address)
        {

            var handler = new SocketsHttpHandler {

                SslOptions       = new SslClientAuthenticationOptions {
                                       RemoteCertificateValidationCallback = ValidateServerCertificate
                                   },

                // The port is the endpoint's: the hand-given address replaces the
                // DNS answer and nothing else.
                ConnectCallback  = async (context, token) => {

                    var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };

                    try
                    {
                        await socket.ConnectAsync(new System.Net.IPEndPoint(address, context.DnsEndPoint.Port), token);
                        return new NetworkStream(socket, ownsSocket: true);
                    }
                    catch
                    {
                        socket.Dispose();
                        throw;
                    }

                }

            };

            return new HttpMessageInvoker(handler, disposeHandler: true);

        }

        /// <summary>
        /// Closes the WebSocket with the close handshake, and hard when the peer
        /// does not answer it in time. Never throws.
        /// </summary>
        private async Task CloseWebSocketAsync(ClientWebSocket       webSocket,
                                               WebSocketCloseStatus  status,
                                               string                reason,
                                               CancellationToken     ct = default)
        {
            try
            {
                using var closeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                closeCts.CancelAfter(CloseHandshakeTimeout);
                await webSocket.CloseAsync(status, reason, closeCts.Token);
            }
            catch (Exception ex)
            {
                // The peer does not answer the close frame - end the socket hard,
                // otherwise the teardown blocks indefinitely.
                _logger.LogDebug(ex, "Close handshake not completed, aborting the socket");
                webSocket.Abort();
            }
        }

        private async Task ConnectInternalAsync(CancellationToken ct)
        {
            if (await ConnectOnceAsync(ct))
                await TryReconnectAsync(true, ct);
        }

        /// <summary>
        /// Registers an attempt to connect as the running one, so that
        /// <see cref="StopConnectingAsync"/> can end it.
        /// </summary>
        private Task StartConnecting(Func<CancellationToken, Task>  attempt,
                                     CancellationToken              ct = default)
        {

            // Not disposed: the connection that comes out of this is linked to it
            // and outlives the attempt.
            var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

            lock (_connectingLock)
            {
                _connectingCts  = cts;
                return _connecting = Task.Run(() => attempt(cts.Token), CancellationToken.None);
            }

        }

        /// <summary>
        /// Ends an attempt to connect that is still running, and waits until it has
        /// ended.
        /// </summary>
        /// <remarks>
        /// Not when the connection stands. The attempt has then done its work, and
        /// cancelling its token would tear the connection down in front of the
        /// caller who is about to close it properly.
        ///
        /// The wait is bounded, because the caller may be a handler this very
        /// attempt is waiting for.
        /// </remarks>
        private async Task StopConnectingAsync()
        {

            Task?                     attempt;
            CancellationTokenSource?  cts;

            lock (_connectingLock)
            {
                attempt  = _connecting;
                cts      = _connectingCts;
            }

            if (attempt is null || cts is null || attempt.IsCompleted || State == ConnectionState.Connected)
                return;

            try
            {
                await cts.CancelAsync();
                await attempt.WaitAsync(ShutdownTimeout);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "The running attempt to connect ended (ignored)");
            }

        }

        /// <summary>
        /// One attempt to connect.
        /// </summary>
        /// <returns>
        /// Whether another attempt is worthwhile: false when the connection stands,
        /// when the login was refused for good, and when nobody wants it any more.
        /// </returns>
        private async Task<bool> ConnectOnceAsync(CancellationToken ct)
        {

            // Clear away the remains of a previous connection before a new one comes into being.
            await ShutdownConnectionAsync();

            await SetStateAsync(ConnectionState.Connecting);

            await DiscoverEndpointAsync(ct);

            try
            {
                // Connect the WebSocket
                var webSocket = new ClientWebSocket();
                webSocket.Options.AddSubProtocol(WebSocketSubprotocol);

                // Always installed now, and not only when the caller has an opinion
                // about the certificate. This callback is the only place .NET hands
                // a ClientWebSocket's server certificate to anybody - there is no
                // SslStream to ask afterwards and no TransportContext - and
                // tls-server-end-point (RFC 5929) is a hash of exactly that
                // certificate.
                //
                // The verdict is unchanged when no validator was set: the callback
                // receives the platform's own aggregate judgement in
                // sslPolicyErrors, so returning "None means yes" is the same policy
                // that applied when no callback was installed at all.
                //
                // One callback, installed in one of two places. Without a dial
                // address it goes on these options, as it always has. With one the
                // connection is made through an invoker of our own, and then the
                // handler carries it instead. Both point at
                // ValidateServerCertificate, because two copies of a security check
                // are two chances for one of them to be wrong.
                HttpMessageInvoker? dialInvoker = null;

                if (DialAddress is null)
                    webSocket.Options.RemoteCertificateValidationCallback = ValidateServerCertificate;

                else
                    dialInvoker = DialingInvoker(DialAddress);

                _webSocket    = webSocket;
                _dialInvoker  = dialInvoker;

                _logger.LogInformation("Connecting to {WebSocketUri} ...", WebSocketUri);

                // The endpoint belongs in the exception, and only here. What the
                // transport throws reads "Unable to connect to the remote server"
                // and does not say where to - since XEP-0156 (D41) the address does
                // not even have to come from the caller any more, and then it
                // stands in no source text they could read.
                //
                // This is not a retreat from D31: there it is about the *stack* of
                // the original error, and that one is without value here (it ends
                // in ClientWebSocket.ConnectAsync). The exception is preserved as
                // the InnerException; the negotiation and login errors after it are
                // not touched.
                //
                // ClientWebSocket has no time limit of its own. Somebody who takes
                // the TCP connection and then says nothing held the attempt for
                // ever, and with it every attempt that would have come after: the
                // state stayed at "Connecting", after a lost connection as well.
                using (var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {

                    connectCts.CancelAfter(ConnectTimeout);

                    try
                    {
                        if (dialInvoker is null)
                            await webSocket.ConnectAsync(new Uri(WebSocketUri.ToString()), connectCts.Token);

                        else
                            await webSocket.ConnectAsync(new Uri(WebSocketUri.ToString()), dialInvoker, connectCts.Token);
                    }
                    catch (Exception) when (connectCts.IsCancellationRequested && !ct.IsCancellationRequested)
                    {
                        throw new XMPPProtocolException(
                                  $"Timeout while connecting: {WebSocketUri} did not complete the WebSocket " +
                                  $"handshake within {ConnectTimeout.TotalSeconds:0.#} seconds.");
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        throw new XMPPProtocolException(
                                  $"Establishing the connection to {WebSocketUri} failed: {ex.Message}",
                                  ex);
                    }

                }

                // RFC 7395, section 3.1: when the server has not chosen "xmpp",
                // this is no XMPP connection and the client MUST close it. An
                // answer that names something nobody offered is refused by
                // ClientWebSocket itself; one that names nothing is not, because
                // RFC 6455 allows it. That leaves null as the only other value.
                if (webSocket.SubProtocol is null)
                {

                    await CloseWebSocketAsync(webSocket,
                                              WebSocketCloseStatus.ProtocolError,
                                              $"The subprotocol '{WebSocketSubprotocol}' was not chosen",
                                              ct);

                    throw new XMPPProtocolException(
                              $"{WebSocketUri} is a WebSocket, but not one for XMPP: the server did not " +
                              $"choose the subprotocol '{WebSocketSubprotocol}' (RFC 7395, section 3.1).");

                }

                _logger.LogInformation("WebSocket connected");

                _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

                // ===== Negotiation =====
                //
                // Up to the resource binding this section reads from the socket
                // itself. That is right here: the server has no resource yet that
                // it could route anything to, so nothing else can arrive than the
                // negotiation itself.

                await SendAsync(OpenStream());

                var features   = await ReceiveFeaturesAsync(ct);

                // XEP-0388 is a replacement profile for the SASL of RFC 6120, and a
                // server in transition announces both. Taking the newer one when it
                // is there is not only tidiness: it saves the stream restart after
                // the login, and it is what XEP-0480 will need underneath it.
                //
                // Its own mechanism list, not the one from <mechanisms/>. A server
                // may deliberately offer different sets - PLAIN in the old profile
                // for clients that know nothing else, and not in the new one - and
                // taking a name from one offer into the other would be a downgrade
                // performed by this client on itself.
                var sasl2Mechanisms = StreamNegotiation.Sasl2Mechanisms(features);

                _usingSasl2 = UseSasl2 && sasl2Mechanisms.Count > 0;
                UpgradedTo  = null;

                // XEP-0480, and only over TLS. What the upgrade computes is
                // password-equivalent for the mechanism it creates, so on a
                // plaintext stream this client does not offer to compute it at all
                // - refusing later would be refusing after the server has already
                // been told it could ask.
                _offeredUpgrades = _usingSasl2 && PerformScramUpgrades && _serverCertificate is not null
                                       ? StreamNegotiation.Sasl2UpgradeTasks(features)
                                       : [];

                // XEP-0386, offered inside the SASL2 <inline/>. The tag falls back
                // to the resource the caller wished for, which is as much of that
                // wish as the extension can carry - the server generates the rest -
                // and to the software name when there is none.
                //
                // Not when a resumption is about to be attempted, and that
                // condition is load-bearing rather than cautious. The inline
                // binding happens inside the <success/>, several frames before
                // TryResumeAsync gets a chance to run: ask for one here and the
                // server hands out a *new* resource, and the resumption that
                // follows then tries to restore the old stream onto a session that
                // has already been given a different address. XEP-0198's whole
                // promise is that the full JID survives the drop.
                //
                // The XEP's own answer to this is to negotiate the resumption
                // inline as well, in the same <authenticate/>. That is a piece of
                // work of its own - the counters and the <resumed/> handling move
                // into the SASL exchange - and until it exists, declining the
                // inline binding is what keeps the two extensions from
                // contradicting each other.
                var mayResume = StreamManagementEnabled && StreamManagement?.CanResume == true;

                _bind2Offered = _usingSasl2 &&
                                UseInlineBind &&
                                !mayResume &&
                                StreamNegotiation.OffersInlineBind(features);

                BoundInline   = false;
                BindTag     ??= Resource ?? UserAgentSoftware;

                var mechanisms = _usingSasl2
                                     ? sasl2Mechanisms
                                     : StreamNegotiation.SaslMechanisms(features);

                // Both lists are kept, not just the chosen mechanism: XEP-0474
                // hashes the whole announcement, and the channel-binding types are
                // the second half of that string.
                _offeredMechanisms      = mechanisms;
                _offeredChannelBindings = StreamNegotiation.SaslChannelBindingTypes(features);

                if (mechanisms.Count > 0)
                {
                    _logger.LogDebug("Available SASL mechanisms: {Mechanisms}", string.Join(", ", mechanisms));
                }

                // SASL auth - preference: the -PLUS variants, then
                // SCRAM-SHA-256 > SCRAM-SHA-1 > PLAIN.
                //
                // A -PLUS mechanism is only a candidate when there is something to
                // bind to AND the server has said it accepts the *type* we can
                // produce. Having the data is not enough, and that was this
                // client's mistake: tls-server-end-point is derivable from any
                // server certificate, so "do we have binding data" is true over
                // every TLS connection, -PLUS came first in the ranking, and the
                // GS2 header then promised a binding the far side had never heard
                // of. Prosody 13 and ejabberd 24.12 answered <failure/> at the
                // first frame; 14 of 33 conformance tests died at the login, while
                // 1226 tests against our own server passed, because there both
                // sides compute the same binding and agree (D108).
                //
                // The announcement is XEP-0440's <sasl-channel-binding/>. A server
                // that sends none - which is every server speaking classic SASL -
                // leaves the list empty, and then no -PLUS is a candidate. That is
                // the safe direction: an unbound login works, a wrongly bound one
                // does not happen at all.
                var canBind = ChannelBindingData is not null &&
                              _offeredChannelBindings.Contains(TlsServerEndPoint.Name);

                var candidates = canBind
                                     ? mechanisms
                                     : mechanisms.Where(m => !m.EndsWith("-PLUS", StringComparison.Ordinal));

                var chosen = SaslMechanismPolicy.Strongest(candidates);

                if (chosen is null)
                    throw new AuthenticationException(
                              mechanisms.Count > 0
                                  ? $"No supported SASL mechanisms. Available: {string.Join(", ", mechanisms)}"
                                  : "The server offers no SASL mechanisms. Features: " +
                                    Shorten(features.ToString(), 200));

                // The lower bound is checked before the first frame goes out, not
                // afterwards: with PLAIN the password stands in exactly this
                // <auth/>. Whoever notices the downgrade only from the answer has
                // already given it to the man in the middle.
                _saslPolicy.EnsureAcceptable(chosen);

                NegotiatedSaslMechanism = chosen;

                _logger.LogInformation("{Mechanism} authentication ...", chosen);

                switch (chosen)
                {

                    case SaslMechanismPolicy.ScramSha256Plus:
                        await PerformScramAsync(SCRAMMechanism.ScramSha256, ct, bind: true);
                        break;

                    case SaslMechanismPolicy.ScramSha1Plus:
                        await PerformScramAsync(SCRAMMechanism.ScramSha1, ct, bind: true);
                        break;

                    case SaslMechanismPolicy.ScramSha256:
                        await PerformScramAsync(SCRAMMechanism.ScramSha256, ct);
                        break;

                    case SaslMechanismPolicy.ScramSha1:
                        await PerformScramAsync(SCRAMMechanism.ScramSha1, ct);
                        break;

                    case SaslMechanismPolicy.Plain:
                        // PLAIN transmits the password in the clear (protected only by TLS)
                        // and is the weakest mechanism supported here.
                        _logger.LogWarning("SASL PLAIN authentication - the server offers no SCRAM");
                        await PerformSaslPlainAsync(ct);
                        break;

                    // A mechanism that stands in the ranking but has no procedure
                    // here is a mistake in this file - and not one that may fall
                    // back to PLAIN.
                    default:
                        throw new AuthenticationException(
                                  $"For the chosen mechanism {chosen} no procedure is on file.");

                }

                // Only now, after the successful login.
                _saslPolicy.Remember(chosen);

                // RFC 6120, section 6.4.6 has the client begin the stream anew after
                // a successful SASL, and the server answers that with fresh
                // features. XEP-0388, section 3.6 drops the restart: the server
                // sends the features straight after <success/>, and a client that
                // opened a stream anyway would be starting a second negotiation
                // over one that has already moved on.
                //
                // The features are read either way, which is what keeps every line
                // below this one the same in both profiles.
                if (!_usingSasl2)
                    await SendAsync(OpenStream());

                features = await ReceiveFeaturesAsync(ct);

                ServerFeatures.Clear();
                ServerFeatures.AddRange(StreamNegotiation.FeatureNamespaces(features));

                SupportsClientStateIndication = StreamNegotiation.OffersClientStateIndication(features);

                // XEP-0198, section 5: the attempt to tie in with the earlier
                // stream belongs exactly here - after the login, before the
                // binding. If it succeeds, there is no new resource: the old full
                // JID still holds, and everything addressed to it since the drop
                // comes after.
                var resumed = await TryResumeAsync(features, ct);

                // BoundInline is the third way to already have a resource, beside a
                // resumption. XEP-0386 bound it inside the <success/> several lines
                // ago, so the server offering <bind/> in these features is not an
                // instruction - it is an offer to a client that did not take the
                // inline route, and taking it now would bind a second resource to
                // the same stream.
                if (!resumed && !BoundInline && StreamNegotiation.OffersBind(features))
                {
                    _logger.LogDebug("Resource binding ...");
                    FullJid = JID.Parse(await PerformBindAsync(ct));
                    _logger.LogInformation("Connected as {FullJid}", FullJid);
                }

                // ===== From here on the session is usable =====
                //
                // The managers come into being before the receive loop: as soon as
                // the resource is bound, the server may deliver, and the first
                // stanza can arrive before the next line runs.

                InitialiseManagers(resumed);

                // The receive loop gets its socket handed to it explicitly, so that
                // after a reconnect it does not hang on the new socket.
                _receiveTask = ReceiveLoopAsync(webSocket, _cts.Token);

                // A resumed stream is not a new session: session, stream
                // management, carbons, roster and presence are all in place
                // already. Going through them once more would not merely be
                // superfluous - a second presence would announce the resource anew,
                // and to the contacts it would look like the return that the
                // resumption is meant to avoid in the first place.
                if (!resumed)
                {

                    // Session (if necessary - dropped in RFC 6121)
                    if (StreamNegotiation.RequiresSession(features))
                        await PerformSessionAsync(ct);

                    // XEP-0198: stream management, on by default. The counting is
                    // evidenced against Prosody 13 (ProsodyStreamManagementTests);
                    // the reason for the earlier switching-off - a faulty counting
                    // - no longer exists.
                    //
                    // With resumption: it costs nothing as long as it is not
                    // needed, and without it every drop throws the unacknowledged
                    // stanzas away.
                    if (StreamManagementEnabled && StreamNegotiation.OffersStreamManagement(features))
                    {
                        _logger.LogInformation("Enabling stream management ...");

                        if (!await StreamManagement!.NegotiateAsync(requestResume: true, SetupTimeout, ct))
                            _logger.LogWarning("Stream management refused by the server");
                    }

                    // Enable carbons
                    _logger.LogDebug("Enabling message carbons ...");
                    await EnableCarbonsAsync(ct);

                    // Load the roster
                    _logger.LogDebug("Loading the roster ...");
                    await RequestRosterAsync(StreamNegotiation.OffersRosterVersioning(features), ct);

                    // Go online
                    await SendPresenceAsync();

                }

                else
                    await ResendUnackedAsync();

                // XEP-0352, section 5.2: "stream resumption does not affect the
                // current CSI state, which always defaults to 'active' for new and
                // resumed streams". The server has thus forgotten the state, but
                // the device is still lying in the pocket - hence here and outside
                // the branch above: it holds for the newly bound as well as for the
                // resumed stream.
                if (!ClientIsActive && SupportsClientStateIndication)
                    await SendAsync(ClientStateIndication.InactiveXml);

                await SetStateAsync(ConnectionState.Connected);
                _reconnectAttempts = 0;
                _logger.LogInformation("Online");

                // Start the keepalive loop (prevents the server timeout)
                if (KeepaliveEnabled)
                {
                    _logger.LogDebug("Starting keepalive (interval: {Seconds}s) ...", KeepaliveInterval.TotalSeconds);
                    _keepaliveTask = KeepaliveLoopAsync(_cts.Token);
                }

                return false;

            }
            catch (Exception ex) when (ct.IsCancellationRequested)
            {
                // Called off, and not failed: whoever did it knows, and an error
                // about it would only be noise.
                _lastConnectError = ex;
                _logger.LogDebug(ex, "The attempt to connect was called off");
                await SetStateAsync(ConnectionState.Disconnected);
                return false;
            }
            catch (AuthenticationException ex)
            {
                // Asked again, a server that said no says no again. The one
                // exception is a server that could not check the login at all.
                _lastConnectError = ex;
                await SetStateAsync(ConnectionState.Disconnected);
                _logger.LogError(ex, "Authentication error");
                await OnError.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"Authentication error: {ex.Message}", ct), _logger);

                return ex.IsTemporary && !_intentionalDisconnect;

            }
            catch (Exception ex)
            {
                _lastConnectError = ex;
                await SetStateAsync(ConnectionState.Disconnected);
                _logger.LogError(ex, "Connection error");
                await OnError.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"Connection error: {ex.Message}", ct), _logger);

                return !_intentionalDisconnect;

            }
        }

        /// <summary>
        /// The stream header per RFC 7395.
        /// </summary>
        private string OpenStream()
            => $"<open xmlns='{StreamNegotiation.FramingNamespace}' " +
               $"to='{XmlEscaping.Escape(_domain)}' version='1.0'/>";

        /// <summary>
        /// Reads the next frame of the negotiation and returns it parsed.
        /// </summary>
        /// <param name="expected">
        /// What is being waited for - appears in the message when the deadline
        /// expires. An expired deadline without it only shifts the search: the
        /// caller then knows that something did not come, but not what.
        /// </param>
        private async Task<XElement> ReceiveElementAsync(CancellationToken ct,
                                                         string            expected = "the negotiation")
        {

            var xml = await ReceiveStanzaAsync(ct, expected);

            try
            {
                return XElement.Parse(xml, LoadOptions.PreserveWhitespace);
            }
            catch (XmlException ex)
            {
                throw new XMPPProtocolException(
                          $"A frame of the negotiation is not well-formed XML: {ex.Message}", ex);
            }

        }

        /// <summary>
        /// Waits for the stream features. Whether the server sends
        /// <c>&lt;open/&gt;</c> and <c>&lt;features/&gt;</c> in one frame or in two
        /// is left to it.
        /// </summary>
        private async Task<XElement> ReceiveFeaturesAsync(CancellationToken ct)
        {

            var element = await ReceiveElementAsync(ct, "the stream header");

            if (StreamNegotiation.IsStreamOpen(element))
                element = await ReceiveElementAsync(ct, "the stream features");

            if (!StreamNegotiation.IsFeatures(element))
                throw new XMPPProtocolException(
                          $"Expected were the stream features, received was <{element.Name.LocalName}/>.");

            return element;

        }

        /// <summary>
        /// XEP-0198, section 5: Tries to tie in with the earlier stream.
        /// </summary>
        /// <remarks>
        /// Read is still directly from the socket here, as in the whole section of
        /// the negotiation: the receive loop only runs once the session is in
        /// place. A detour through it would also be wrong in substance - as long as
        /// it is not settled whether this stream is the old one, there is nobody a
        /// stanza could be delivered to.
        ///
        /// A <c>&lt;failed/&gt;</c> is not an error but the normal case after a
        /// longer disturbance. The caller then binds a new resource.
        /// </remarks>
        /// <returns>true when the old stream carries on.</returns>
        private async Task<bool> TryResumeAsync(XElement features, CancellationToken ct)
        {

            if (!StreamManagementEnabled ||
                StreamManagement?.CanResume != true ||
                !StreamNegotiation.OffersStreamManagement(features))
                return false;

            _logger.LogInformation("Trying to resume the stream ...");

            await StreamManagement.ResumeAsync();

            var answer = await ReceiveElementAsync(ct);
            var name   = answer.Name.LocalName;

            if (name == "resumed")
            {
                await StreamManagement.ProcessResumedAsync(answer.ToString(), ct);
                _logger.LogInformation("Stream resumed as {FullJid}", FullJid);
                return true;
            }

            // Anything other than a <resumed/> means: the old stream is gone.
            // ProcessFailed clears away the identifier and reports what was lost in
            // the process - without that the next reconnect would try it again with
            // an identifier the server has long forgotten.
            if (name != "failed")
                _logger.LogWarning("Unexpected answer to <resume/>: <{Name}/>", name);

            // Together with the frame: a <failed h='…'/> names the state of the old
            // stream, and what the server has processed is not lost.
            await StreamManagement.ProcessFailedAsync(answer.ToString(), ct);

            return false;

        }

        /// <summary>
        /// Creates the XEP managers for this connection.
        /// </summary>
        /// <remarks>
        /// Has to run before the receive loop starts: <c>ProcessStanza</c> reaches
        /// all of them, and after the resource binding the server may deliver at
        /// any time.
        /// </remarks>
        /// <param name="resumed">
        /// Whether the stream before is going on (XEP-0198).
        /// </param>
        private void InitialiseManagers(Boolean resumed)
        {

            // XEP-0198, section 5: this one manager survives the reconnect. On it
            // hang the identifier of the preserved stream and the stanzas not yet
            // acknowledged - were it created anew here like the rest, both would be
            // gone after a drop, and the resumption would have nothing to tie in
            // with. It resets its session state itself as soon as an <enabled/>
            // arrives.
            if (StreamManagement is null)
            {
                StreamManagement = new StreamManagementManager(xml => SendAsync(xml), CreateLogger<StreamManagementManager>());
                StreamManagement.OnAckReceived += (timestamp, sender, acknowledged, ct) => {
                    _logger.LogTrace("Stream management: {Count} stanzas acknowledged", acknowledged);
                    return Task.CompletedTask;
                };
            }

            Carbons = new CarbonManager(BareJid, CreateLogger<CarbonManager>());
            Carbons.OnCarbonReceived += async (timestamp, sender, carbon, ct) =>
                await OnCarbonMessage.InvokeAllAsync(handler => handler(timestamp, this, carbon, ct), _logger);
            Carbons.OnParseError     += async (timestamp, sender, reason, ct) =>
                await OnError.InvokeAllAsync(handler => handler(timestamp, this, $"[Carbon] {reason}", ct), _logger);

            PubSub = new PubSubManager(JID.Parse($"pubsub.{_domain}"), CreateLogger<PubSubManager>());
            PubSub.OnEvent += async (timestamp, sender, pubSubEvent, ct) =>
                await OnPubSubEvent.InvokeAllAsync(handler => handler(timestamp, this, pubSubEvent, ct), _logger);

            // XEP-0199: Ping Manager
            Ping = new PingManager(xml => SendAsync(xml), BareJid.ToString(), CreateLogger<PingManager>());
            Ping.OnPingTimeout += async (timestamp, sender, target, ct) =>
                await OnError.InvokeAllAsync(handler => handler(timestamp, this, $"Ping timeout: {target}", ct), _logger);

            // XEP-0030: Service Discovery
            Disco = new DiscoManager(xml => SendAsync(xml), BareJid.ToString(), CreateLogger<DiscoManager>());

            AnnounceInterestInLegacyOmemo();

            // XEP-0163, section 4.2: which PEP nodes a contact's server pushes to
            // this account is decided by this account's own caps, so that is where
            // the PubSub side has to ask whether a report was wanted. Read through
            // the list rather than copied out of it: a handler registered while
            // running adds its "+notify" there (see RegisterPayloadHandler), and a
            // copy taken here would have been taken too early.
            PubSub.AsksToBeNotifiedOf = node => Disco?.LocalFeatures.Contains($"{node}+notify") == true;

            // And this account itself, which publishes to nodes it has announced no
            // interest in being told about - OMEMO's are the ones it cannot do
            // without. Its own publications come back as notifications, and without
            // this the rule above reads them as forgeries.
            PubSub.OwnAccount = BareJid;

            // Kept over a resumption, and that is what a resumption is for: as far
            // as the room is concerned nothing happened. The full JID that stands in
            // it is still ours, and no presence goes out that would make it list
            // its occupants again - so a new manager would know of no room, and
            // file what arrives from one as chats and contacts.
            if (!resumed || Muc is null)
                InitialiseRooms();

            // XEP-0313: the archive. Its results arrive as messages before the
            // answer to the query does, so it has to exist before anything is asked.
            Mam = new MamManager(BareJid,
                                 (to, type, payload, ct) => SendIqAsync(to, type, payload, ct),
                                 CreateLogger<MamManager>(),

                                 // So that what comes out of an archive is read the
                                 // way the live branch reads it. Only the room table
                                 // can say whether an address is a room, and without
                                 // it a private word out of a personal archive looks
                                 // like an ordinary chat - which is the one thing
                                 // D134 was written to prevent.
                                 jid => Muc?.IsRoom(jid) == true);

            Mam.OnArchivedMessage     += async (timestamp, sender, queryId, archived, ct)
                => await OnArchivedMessage.   InvokeAllAsync(handler => handler(timestamp, sender, queryId, archived, ct), _logger);

            // XEP-0363: the file uploads. Given the same certificate judgement as
            // the stream, because they go to the same server over the same kind of
            // connection and nobody would expect two answers to one question about
            // whom to trust.
            //
            // The old one is let go of first: it holds an HttpClient, and one of
            // those left behind on every reconnect is a socket pool that never
            // empties.
            Upload?.Dispose();
            Upload = new UploadManager(BareJid.Domain,
                                       Disco,
                                       (to, type, payload, ct) => SendIqAsync(to, type, payload, ct),
                                       ServerCertificateValidator,
                                       CreateLogger<UploadManager>());

            // XEP-0115: Entity Capabilities
            EntityCaps = new EntityCapsManager(Disco, CreateLogger<EntityCapsManager>());
            EntityCaps.OnCapsDiscovered += async (timestamp, sender, from, info, ct) =>
                await OnCapsDiscovered.InvokeAllAsync(handler => handler(timestamp, this, from, info, ct), _logger);

        }

        /// <summary>
        /// XEP-0045: the rooms of a new session, which begins outside all of them.
        /// </summary>
        private void InitialiseRooms()
        {

            // XEP-0045: the rooms. Built here with the others, and asked before the
            // roster ever sees a presence.
            // The second delegate is the one moderating needs: a kick either happened
            // or was refused, and that answer only exists as an IQ result or an IQ
            // error. Everything else a client does with a room is announced rather
            // than asked.
            Muc = new MucManager(xml => SendAsync(xml),
                                 (to, type, payload, ct) => SendIqAsync(to, type, payload, ct),
                                 CreateLogger<MucManager>());

            Muc.OnRoomJoined       += async (timestamp, sender, room, ct)
                => await OnRoomJoined.     InvokeAllAsync(handler => handler(timestamp, sender, room, ct), _logger);

            Muc.OnRoomLeft         += async (timestamp, sender, room, why, ct)
                => await OnRoomLeft.       InvokeAllAsync(handler => handler(timestamp, sender, room, why, ct), _logger);

            Muc.OnOccupantJoined   += async (timestamp, sender, room, occupant, why, ct)
                => await OnOccupantJoined. InvokeAllAsync(handler => handler(timestamp, sender, room, occupant, why, ct), _logger);

            Muc.OnOccupantChanged  += async (timestamp, sender, room, occupant, why, ct)
                => await OnOccupantChanged.InvokeAllAsync(handler => handler(timestamp, sender, room, occupant, why, ct), _logger);

            Muc.OnOccupantLeft     += async (timestamp, sender, room, occupant, why, ct)
                => await OnOccupantLeft.   InvokeAllAsync(handler => handler(timestamp, sender, room, occupant, why, ct), _logger);

            Muc.OnOccupantRenamed  += async (timestamp, sender, room, oldNick, newNick, isSelf, ct)
                => await OnOccupantRenamed.InvokeAllAsync(handler => handler(timestamp, sender, room, oldNick, newNick, isSelf, ct), _logger);

            Muc.OnRoomSubject      += async (timestamp, sender, room, subject, by, ct)
                => await OnRoomSubject.    InvokeAllAsync(handler => handler(timestamp, sender, room, subject, by, ct), _logger);

            Muc.OnRoomInvitation      += async (timestamp, sender, invitation, ct)
                => await OnRoomInvitation.    InvokeAllAsync(handler => handler(timestamp, sender, invitation, ct), _logger);

            Muc.OnInvitationDeclined  += async (timestamp, sender, declined, ct)
                => await OnInvitationDeclined.InvokeAllAsync(handler => handler(timestamp, sender, declined, ct), _logger);

            Muc.OnInvitationRefused   += async (timestamp, sender, refusal, ct)
                => await OnInvitationRefused. InvokeAllAsync(handler => handler(timestamp, sender, refusal, ct), _logger);

            Muc.OnRoomDestroyed       += async (timestamp, sender, destroyed, ct)
                => await OnRoomDestroyed.     InvokeAllAsync(handler => handler(timestamp, sender, destroyed, ct), _logger);

            Muc.OnVoiceRequested      += async (timestamp, sender, request, ct)
                => await OnVoiceRequested.    InvokeAllAsync(handler => handler(timestamp, sender, request, ct), _logger);

        }

        private static string Shorten(string text, int max)
            => text.Length <= max ? text : text[..max];

        /// <summary>
        /// Tries again until the connection stands, nobody wants it any more, or
        /// the attempts are used up.
        /// </summary>
        /// <param name="limited">
        /// Whether <see cref="MaxReconnectAttempts"/> applies - see
        /// <see cref="KeepReconnecting"/>.
        /// </param>
        /// <remarks>
        /// A loop, and not an attempt that calls the next one: without a limit that
        /// chain would grow for as long as the server is away.
        /// </remarks>
        private async Task TryReconnectAsync(Boolean limited, CancellationToken ct)
        {

            while (!_intentionalDisconnect && !ct.IsCancellationRequested)
            {

                if (limited && _reconnectAttempts >= MaxReconnectAttempts)
                {
                    _logger.LogWarning("Reconnect given up after {Attempts} attempts", _reconnectAttempts);
                    return;
                }

                _reconnectAttempts++;

                // Exponential backoff
                var delay = TimeSpan.FromMilliseconds(
                    Math.Min(
                        InitialReconnectDelay.TotalMilliseconds * Math.Pow(2, _reconnectAttempts - 1),
                        MaxReconnectDelay.TotalMilliseconds
                    )
                );

                await SetStateAsync(ConnectionState.Reconnecting);

                _logger.LogInformation("Reconnect attempt {Attempt}{Limit} in {Seconds:F1}s ...",
                                       _reconnectAttempts,
                                       limited ? $"/{MaxReconnectAttempts}" : "",
                                       delay.TotalSeconds);

                try
                {

                    await Task.Delay(delay, ct);

                    // Asked again: the wait is where most of the time goes, so it
                    // is where most changes of mind fall.
                    if (_intentionalDisconnect || !await ConnectOnceAsync(ct))
                        break;

                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Reconnect failed");
                    await OnError.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"Reconnect failed: {ex.Message}", ct), _logger);
                }

            }

            // Called off while waiting: nothing is going to happen any more, and
            // "reconnecting" would go on saying that something will.
            if (State == ConnectionState.Reconnecting)
                await SetStateAsync(ConnectionState.Disconnected);

        }

        private async Task SetStateAsync(ConnectionState newState)
        {
            var oldState = State;
            if (oldState != newState)
            {
                State = newState;
                _logger.LogDebug("Connection state: {OldState} -> {NewState}", oldState, newState);
                await OnStateChanged.InvokeAllAsync(handler => handler(Timestamp.Now, this, oldState, newState, ConnectionToken), _logger);
            }
        }

        // ===== WEBSOCKET I/O =====

        /// <summary>
        /// XEP-0198, section 5: After a resumption, sends afterwards what the old
        /// stream did not get acknowledged any more.
        /// </summary>
        /// <remarks>
        /// Without counting along: these stanzas already carry their sequence
        /// number and remain in the queue until the server acknowledges them.
        /// Whoever counted them again while sending them after would shift their
        /// outgoing counter against the incoming counter of the peer - and from
        /// then on every <c>&lt;a h='…'/&gt;</c> would acknowledge the wrong
        /// stanzas.
        /// </remarks>
        private async Task ResendUnackedAsync()
        {

            var open = StreamManagement?.GetUnackedStanzas() ?? [];

            if (open.Count == 0)
                return;

            _logger.LogInformation("Sending {Count} unacknowledged stanzas afterwards", open.Count);

            foreach (var stanza in open)
                await SendAsync(stanza, track: false);

            // And afterwards ask for an acknowledgement.
            //
            // Without that the queue stays put. The <resumed h='…'/> has only
            // emptied it up to the state of the server; what was open beyond that
            // has just gone out once more and is now waiting for an <a/> that never
            // comes by itself: the server acknowledges when it is asked, and the
            // keepalive only asks when it is switched on. A disturbance thereby
            // turned into a queue that does not become empty again until the end of
            // the session - and went out completely once more at every further
            // resumption.
            await StreamManagement!.RequestAckAsync();

        }

        private async Task SendAsync(string xml, bool track = true)
        {

            // RFC 7395, section 3.3.3: over WebSocket there is no enclosing
            // <stream:stream> from which a stanza could inherit its namespace - it
            // has to carry it itself. Here and not at the roughly 25 callers, for
            // the same reason that counting happens here too: this is the only
            // place every outgoing frame runs through.
            xml = StanzaNamespace.Apply(xml, StanzaNamespace.Client);

            // Hold on to the socket locally: the field can be swapped during a
            // reconnect while we are still waiting for the lock.
            var webSocket = _webSocket;

            if (webSocket?.State != WebSocketState.Open)
                throw new InvalidOperationException("WebSocket not connected");

            var bytes = Encoding.UTF8.GetBytes(xml);
            var token = _cts?.Token ?? CancellationToken.None;

            await _sendLock.WaitAsync(token);

            try
            {

                // Check again after the wait - the connection may have been closed
                // in the meantime.
                if (webSocket.State != WebSocketState.Open)
                    throw new InvalidOperationException("WebSocket not connected");

                await webSocket.SendAsync(bytes, WebSocketMessageType.Text, true, token);

                // XEP-0198: this is the only place every outgoing stanza runs
                // through - which is why counting happens here and not at the
                // roughly 25 callers. Only after the successful send, so that a
                // failed stanza does not shift the counter permanently, and still
                // under the send lock, so that the sequence numbers match the order
                // on the wire.
                if (track)
                    StreamManagement?.TrackOutgoing(xml);

            }
            finally
            {
                _sendLock.Release();
            }

            _logger.LogTrace(">>> {Xml}", xml);
            await OnRawXml.InvokeAllAsync(handler => handler(Timestamp.Now, this, $">>> {xml}", ConnectionToken), _logger);

        }

        #region IQs of one's own

        /// <summary>
        /// Registers a handler for IQ requests carrying <paramref name="Element"/>
        /// in <paramref name="Namespace"/>.
        /// </summary>
        /// <param name="AnnounceInDisco">
        /// Whether the namespace is added to the disco feature list. <b>Leave this
        /// on unless there is a reason not to.</b> A handler that is not announced
        /// works, and nobody ever reaches it: XEP-0030 is how the far side finds out
        /// what may be asked here, and a peer that does not see the feature does not
        /// send the request.
        /// </param>
        /// <returns>
        /// False when something is already registered for that pair - an existing
        /// handler is never replaced silently, because two parts of one program each
        /// believing they answer is worse than one of them failing to register.
        /// </returns>
        /// <remarks>
        /// <b>One thing this cannot do for the caller, and it matters.</b> The caps
        /// hash of XEP-0115 is computed from the feature list, so a handler
        /// registered here changes it - but the hash travels in presence, and peers
        /// cache it by that hash. Registering after the presence has gone out leaves
        /// every peer with the old list until the next one. XEP-0115, section 4.4
        /// says to send presence again when the features change; whether that is
        /// right for the caller depends on what else their presence says, so this
        /// does not do it. Registering before connecting avoids the question
        /// entirely, and is what a program with fixed extensions should do.
        /// </remarks>
        public Boolean RegisterIqHandler(String                    Namespace,
                                         String                    Element,
                                         IqRequestHandlerDelegate  Handler,
                                         Boolean                   AnnounceInDisco = true)
        {

            lock (_iqHandlerLock)
            {

                if (!_iqHandlers.TryAdd((Namespace, Element), Handler))
                    return false;

                if (AnnounceInDisco && Disco is not null && !Disco.LocalFeatures.Contains(Namespace))
                    Disco.LocalFeatures.Add(Namespace);

                return true;

            }

        }

        /// <summary>
        /// Takes a handler back, and its feature announcement with it.
        /// </summary>
        public Boolean UnregisterIqHandler(String Namespace, String Element)
        {

            lock (_iqHandlerLock)
            {

                if (!_iqHandlers.Remove((Namespace, Element)))
                    return false;

                // Only when no other element of the same namespace is still
                // answered here: the feature names the namespace, not the element.
                if (Disco is not null && !_iqHandlers.Keys.Any(key => key.Namespace == Namespace))
                    Disco.LocalFeatures.Remove(Namespace);

                return true;

            }

        }

        /// <summary>
        /// Sends an IQ request of one's own and waits for the answer.
        /// </summary>
        /// <param name="To">
        /// Whom to ask. Left out for a request to one's own server, which then
        /// carries no <c>to</c> at all (RFC 6120, section 8.1.1.1).
        /// </param>
        /// <param name="Type">
        /// <c>get</c> or <c>set</c>. Nothing else is a request.
        /// </param>
        /// <returns>
        /// The whole answer stanza, or null on a timeout. An <c>&lt;iq
        /// type='error'/&gt;</c> is an answer and comes back as one - the caller is
        /// the only one who knows whether a refusal is a failure here.
        /// </returns>
        /// <remarks>
        /// The same correlation every XEP in this library uses: the answer arrives
        /// through the receive loop and is assigned by id, and only an answer from
        /// the entity that was asked counts. That last part is not decoration - the
        /// id is chosen here, it is short, and it stands in the stanza for anyone to
        /// read.
        /// </remarks>
        public async Task<XElement?> SendIqAsync(JID?               To,
                                                 String             Type,
                                                 XElement           Payload,
                                                 CancellationToken  CancellationToken = default)
        {

            if (Type is not ("get" or "set"))
                throw new ArgumentException("An IQ request is a 'get' or a 'set'; " +
                                            $"'{Type}' is neither.", nameof(Type));

            var id      = $"iq-{Interlocked.Increment(ref _messageIdCounter)}-{Guid.NewGuid():N}";
            var toAttr  = To is not null ? $" to='{XmlEscaping.Escape(To.Value.ToString())}'" : "";

            return await SendIqAsync(
                       id,
                       $"<iq type='{Type}' id='{id}'{toAttr}>" +
                       Payload.ToString(SaveOptions.DisableFormatting) +
                       "</iq>",
                       CancellationToken,
                       To
                   );

        }

        #endregion

        /// <summary>
        /// Sends an IQ and waits for the answer with the same id.
        /// </summary>
        /// <remarks>
        /// The same procedure that <see cref="DiscoManager"/> and
        /// <see cref="PingManager"/> already use: the answer comes in through the
        /// receive loop and is assigned by its id, instead of the waiting party
        /// reading from the socket itself.
        /// </remarks>
        /// <param name="expectedFrom">
        /// Whom the request is addressed to, and thereby the only entity whose
        /// answer counts. Left out for everything that carries no <c>to</c> and
        /// therefore asks one's own server.
        /// </param>
        /// <returns>The answer, or null on a timeout.</returns>
        private async Task<XElement?> SendIqAsync(string             id,
                                                  string             xml,
                                                  CancellationToken  ct,
                                                  JID?               expectedFrom   = null)
        {

            // RunContinuationsAsynchronously: the answer is delivered on the thread
            // of the receive loop; without this the waiting setup would carry on
            // there and hold up the reading of the next stanzas.
            var tcs = new TaskCompletionSource<XElement>(TaskCreationOptions.RunContinuationsAsynchronously);

            lock (_iqLock)
                _pendingIqs[id] = new PendingIq(tcs, expectedFrom?.ToString());

            try
            {

                await SendAsync(xml);

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(IqTimeout);

                return await tcs.Task.WaitAsync(cts.Token);

            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {

                _logger.LogWarning("No answer to IQ '{Id}' within {Seconds}s",
                                   id, IqTimeout.TotalSeconds);

                // The giving up is noted, not only the waiting. An answer that is
                // merely late is this side's own business and must not arrive at
                // the application as a stanza nobody asked for.
                RememberAbandonedIq(id);

                return null;

            }
            finally
            {
                lock (_iqLock)
                    _pendingIqs.Remove(id);
            }

        }

        /// <summary>
        /// Delivers an IQ answer to the waiting party, if there is one and if it
        /// comes from the entity that was asked.
        /// </summary>
        /// <remarks>
        /// <b>The identifier alone is not an assignment.</b> It is chosen by this
        /// side, it is short, and it stands in the stanza for anyone to read; the
        /// full JID it is addressed to is broadcast in every presence. Anybody
        /// allowed to write to this client can therefore send an <c>&lt;iq
        /// type='result'/&gt;</c> with a plausible identifier and, if they are
        /// quicker than the entity actually asked, be believed instead of it.
        ///
        /// Where that hurts is the bundle fetch: OMEMO looks up the keys of a peer
        /// through <see cref="FetchPepAsync"/>, and a substituted answer carries
        /// substituted keys. An established peer is caught afterwards by the
        /// identity check, which refuses a changed key - the first contact is not,
        /// and the first contact is the whole point of the fetch. XEP-0384 exists
        /// to keep the server out of the conversation; without this comparison one
        /// stranger on the same server would do.
        ///
        /// Compared bare, as everywhere in this house: a request to a full JID may
        /// be answered by the same account, and that is a person, not a stranger.
        /// </remarks>
        private async Task<bool> TryCompleteIqAsync(string id, XElement element, String? from, CancellationToken CancellationToken = default)
        {

            PendingIq?  pending;
            Boolean     wrongSender  = false;
            Boolean     late         = false;

            lock (_iqLock)
            {

                if (!_pendingIqs.TryGetValue(id, out pending))

                    // Nobody is waiting - but this side was, until it gave up. Then
                    // this is the answer to its own request, however late, and the
                    // caller stops here instead of announcing it to an application
                    // that never asked.
                    late = WasAbandonedIq(id);

                else
                {

                    wrongSender = !AnswerBelongsHere(pending.ExpectedFrom, from);

                    // Taken out only once the sender fits. Removing it either way
                    // would hand the forgery a second prize: the real answer would
                    // arrive afterwards and find nothing to belong to, so whoever
                    // cannot be believed could at least make sure nobody else is. As
                    // it stands, a forged answer costs nothing but a line in the log,
                    // and the request keeps waiting for the one it asked.
                    if (!wrongSender)
                        _pendingIqs.Remove(id);

                }

            }

            if (pending is null)
            {

                if (late)
                    _logger.LogDebug("A late answer to IQ '{Id}' from {From}, which had already been given up on",
                                     id, from ?? "one's own server");

                return late;

            }

            // Outside the lock: the handler is somebody else's code, and holding
            // the IQ lock while it runs is how a receive loop stops.
            if (wrongSender)
            {

                var asked = pending.ExpectedFrom ?? "one's own server";

                _logger.LogWarning("IQ '{Id}' was answered by {From}, but {Asked} was asked",
                                   id, from ?? "an unnamed sender", asked);

                await OnSpoofingAttempt.InvokeAllAsync(handler => handler(Timestamp.Now, this,
                                                                       $"IQ '{id}' answered by {from ?? "an unnamed sender"} " +
                                                                       $"instead of {asked}", CancellationToken), _logger);

                return false;

            }

            return pending.Completion.TrySetResult(element);

        }

        /// <summary>
        /// Notes that nobody is waiting for the answer to this IQ any more.
        /// </summary>
        private void RememberAbandonedIq(String id)
        {

            lock (_iqLock)
            {

                var now = Timestamp.Now;

                _abandonedIqs[id] = now;

                // Pruned here and not on a timer: this is the only place that makes
                // the list grow, so it is the only one that has to make it shrink.
                if (_abandonedIqs.Count > MaxAbandonedIqs)
                {

                    foreach (var expired in _abandonedIqs.Where (entry => now - entry.Value > AbandonedIqMemory).
                                                          Select(entry => entry.Key).
                                                          ToList())
                    {
                        _abandonedIqs.Remove(expired);
                    }

                    // Still too many: then the oldest go, however young they are. A
                    // bound that only holds while entries age out is not a bound.
                    while (_abandonedIqs.Count > MaxAbandonedIqs)
                        _abandonedIqs.Remove(_abandonedIqs.MinBy(entry => entry.Value).Key);

                }

            }

        }

        /// <summary>
        /// Was this the answer to an IQ that had already been given up on? Says so
        /// once and forgets it.
        /// </summary>
        /// <remarks>
        /// Forgotten even when it had expired: whatever is too old to be recognised
        /// is also too old to keep.
        /// </remarks>
        private Boolean WasAbandonedIq(String id)
        {

            lock (_iqLock)
            {

                if (!_abandonedIqs.TryGetValue(id, out var abandoned))
                    return false;

                _abandonedIqs.Remove(id);

                return Timestamp.Now - abandoned <= AbandonedIqMemory;

            }

        }

        /// <summary>
        /// May an answer from this sender belong to a request addressed there?
        /// </summary>
        internal Boolean AnswerBelongsHere(String? ExpectedFrom, String? From)

            => IqAnswerOrigin.MayBelongTo(ExpectedFrom, From, _jid.ToString());

        /// <summary>
        /// Cancels all open IQ requests. Without that a reconnect would first wait
        /// out their timeout, although the answer cannot possibly come over the old
        /// socket any more.
        /// </summary>
        private void CancelPendingIqs()
        {

            List<PendingIq> pending;

            lock (_iqLock)
            {
                pending = [.. _pendingIqs.Values];
                _pendingIqs.Clear();
            }

            foreach (var open in pending)
                open.Completion.TrySetCanceled();

        }

        private async Task<string> ReceiveStanzaAsync(CancellationToken ct, string expected = "the negotiation")
        {
            var buffer    = new byte[8192];
            var sb        = new StringBuilder();
            var decoder = Encoding.UTF8.GetDecoder();
            var received  = 0L;

            // One deadline for the step, not for the individual read: a frame that
            // arrives in pieces must not take longer altogether than one in a
            // single piece.
            //
            // Without it the negotiation waited indefinitely. An error arrives, a
            // closed socket arrives - silence does not arrive, and then ConnectAsync
            // never returned. This showed up in five mutations across D25 to D29,
            // all of which made the run hang instead of letting it fail: a result
            // that is none.
            //
            // The resource binding was never affected - SendIqAsync has had its
            // deadline all along. Affected was everything before it that reads here.
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(SetupTimeout);

            WebSocketReceiveResult result;
            do
            {

                try
                {
                    result = await _webSocket!.ReceiveAsync(buffer, cts.Token);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    throw new XMPPProtocolException(
                              $"Timeout in the negotiation: to {expected} came no answer " +
                              $"within {SetupTimeout.TotalSeconds:0} seconds.");
                }

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    throw new IOException("WebSocket closed");
                }

                received += result.Count;

                if (received > MaxStanzaBytes)
                    throw new XMPPProtocolException(
                              $"The far side sends a frame beyond {MaxStanzaBytes} bytes " +
                              $"during {expected}.");

                sb.Append(decoder.Decode(buffer, result.Count, result.EndOfMessage));
            }
            while (!result.EndOfMessage);

            var xml = sb.ToString();
            _logger.LogTrace("<<< {Xml}", xml);
            await OnRawXml.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"<<< {xml}", ct), _logger);
            NoteInboundStanza(xml);
            return xml;
        }

        /// <summary>
        /// XEP-0198: counts a received stanza.
        ///
        /// Sits deliberately on both receive paths. On the direct path there is
        /// nothing left to count today - <see cref="ReceiveStanzaAsync"/> only
        /// reads the negotiation any more, and that ends before
        /// <c>&lt;enabled/&gt;</c> - but the assurance "every received stanza comes
        /// past here" shall not depend on where the boundary between the two paths
        /// currently runs.
        /// </summary>
        private void NoteInboundStanza(string xml)
        {
            StreamManagement?.TrackIncoming(xml);
        }

        private async Task ReceiveLoopAsync(ClientWebSocket webSocket, CancellationToken ct)
        {
            var buffer = new byte[8192];

            try
            {
                while (!ct.IsCancellationRequested && webSocket.State == WebSocketState.Open)
                {
                    var sb        = new StringBuilder();
                    var decoder   = Encoding.UTF8.GetDecoder();
                    var received  = 0L;
                    WebSocketReceiveResult result;

                    do
                    {
                        result = await webSocket.ReceiveAsync(buffer, ct);

                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            _logger.LogWarning("The server has closed the connection");
                            break;
                        }

                        received += result.Count;

                        // Counted, not measured on the StringBuilder: what has to
                        // stay bounded is what was read off the socket, and a
                        // character is not a byte.
                        if (received > MaxStanzaBytes)
                            throw new XMPPProtocolException(
                                      $"A stanza beyond {MaxStanzaBytes} bytes was announced; " +
                                      "the connection is given up rather than read to the end.");

                        sb.Append(decoder.Decode(buffer, result.Count, result.EndOfMessage));
                    }
                    while (!result.EndOfMessage);

                    if (result.MessageType == WebSocketMessageType.Close)
                        break;

                    var stanza = sb.ToString();
                    if (!string.IsNullOrEmpty(stanza))
                    {
                        _logger.LogTrace("<<< {Xml}", stanza);
                        await OnRawXml.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"<<< {stanza}", ct), _logger);
                        NoteInboundStanza(stanza);
                        await ProcessStanzaAsync(stanza, ct);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Normal
            }
            catch (WebSocketException ex)
            {
                _logger.LogError(ex, "WebSocket error");
                await OnError.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"WebSocket error: {ex.Message}", ConnectionToken), _logger);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Receive error");
                await OnError.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"Receive error: {ex.Message}", ConnectionToken), _logger);
            }

            // A loop of an already superseded connection must not trigger a
            // reconnect any more.
            if (!ReferenceEquals(webSocket, _webSocket))
            {
                _logger.LogDebug("Receive loop of a superseded connection ended");
                return;
            }

            // Connection lost - try a reconnect.
            // Deliberately decoupled through a task of its own: the reconnect clears away,
            // among other things, this very loop via ShutdownConnectionAsync and
            // would otherwise wait on itself.
            if (_fatalStreamError)
            {
                _logger.LogDebug("No reconnect after a non-recoverable stream error");
                await SetStateAsync(ConnectionState.Disconnected);
                return;
            }

            if (!_intentionalDisconnect && State == ConnectionState.Connected)
            {
                await SetStateAsync(ConnectionState.Disconnected);
                _ = StartConnecting(token => TryReconnectAsync(!KeepReconnecting, token));
            }
        }

        private async Task KeepaliveLoopAsync(CancellationToken ct)
        {
            _logger.LogDebug("Keepalive loop started (interval: {Seconds}s)", KeepaliveInterval.TotalSeconds);

            try
            {
                while (!ct.IsCancellationRequested && State == ConnectionState.Connected)
                {
                    await Task.Delay(KeepaliveInterval, ct);

                    if (State != ConnectionState.Connected)
                    {
                        _logger.LogDebug("Keepalive stopped - no longer connected");
                        break;
                    }

                    // Preferred: stream management <r/> (less overhead)
                    if (StreamManagement?.IsEnabled == true)
                    {
                        _logger.LogTrace("Keepalive: sending stream management <r/>");
                        await StreamManagement.RequestAckAsync();
                    }
                    // Fallback: XEP-0199 ping
                    else if (Ping != null)
                    {
                        _logger.LogTrace("Keepalive: sending ping");
                        var rtt = await Ping.PingAsync(ct: ct);
                        if (rtt.HasValue)
                            _logger.LogTrace("Keepalive: pong after {Milliseconds:F0}ms", rtt.Value.TotalMilliseconds);
                        else
                            _logger.LogWarning("Keepalive: ping timeout");
                    }
                    else
                    {
                        _logger.LogWarning("Keepalive: neither stream management nor ping available");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogDebug("Keepalive loop ended (cancelled)");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Keepalive error");
                await OnError.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"Keepalive error: {ex.Message}", ConnectionToken), _logger);
            }
        }

        // ===== STANZA PROCESSING =====

        /// <summary>
        /// Takes a received frame apart and passes it on.
        ///
        /// The frame is parsed exactly once; the further processing works on the
        /// <see cref="XElement"/>. The earlier detection through
        /// <c>StartsWith</c> failed on valid spellings: a prefix bound to
        /// <c>jabber:client</c> (<c>&lt;c:message/&gt;</c>) made the stanza fall
        /// through completely, and <c>StartsWith("&lt;a")</c> also hit
        /// <c>&lt;auth/&gt;</c>.
        ///
        /// The raw text is additionally passed through, because the XEP managers
        /// still expect it - their conversion is outstanding.
        ///
        /// Internal and not private, so that a test can play a frame in the way the
        /// receive loop would. What arrives here has already passed the socket and
        /// says nothing about who sent it - which is the point for anything testing
        /// a stanza that lies about its sender.
        /// </summary>
        internal async Task ProcessStanzaAsync(string stanza, CancellationToken CancellationToken = default)
        {
            try
            {
                // XEP-0198: the counting along deliberately does not happen here
                // but in NoteInboundStanza on both receive paths.

                XElement element;

                try
                {
                    element = XElement.Parse(stanza, LoadOptions.PreserveWhitespace);
                }
                catch (XmlException ex)
                {
                    // Not well-formed - in practice above all a <stream:error/>
                    // whose prefix the server declared only on the stream root. For
                    // that the text path remains.
                    _logger.LogWarning("The stanza is not well-formed XML: {Reason}", ex.Message);

                    if (StreamError.TryParse(stanza, out var rawStreamError) && rawStreamError is not null)
                        await ProcessStreamErrorAsync(rawStreamError, CancellationToken);
                    else
                        await OnError.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"The stanza is not well-formed XML: {ex.Message}", CancellationToken), _logger);

                    return;
                }

                var name = element.Name.LocalName;
                var ns   = element.Name.NamespaceName;

                switch (name)
                {

                    case "message":
                        await ProcessMessageAsync(element, CancellationToken);
                        return;

                    case "presence":
                        await ProcessPresenceAsync(element, CancellationToken);
                        return;

                    case "iq":
                        await ProcessIqAsync(element, CancellationToken);
                        return;

                    case "close":
                        _logger.LogWarning("Stream closed by the server");
                        await OnError.InvokeAllAsync(handler => handler(Timestamp.Now, this, "Stream closed by the server", CancellationToken), _logger);
                        return;

                    // RFC 6120, section 4.9: a stream error. After it the stream is
                    // dead - which is why this one is read out of the parsed element
                    // and not out of the raw text. The text path used to return
                    // without a word whenever its pattern did not match, and a
                    // prefix containing a dot is enough for that: legal XML, legal
                    // XMPP, and a connection that is gone without anybody being
                    // told.
                    case "error" when ns == StreamNamespace:
                        await ProcessStreamErrorAsync(StreamError.From(element), CancellationToken);
                        return;

                    // XEP-0198: stream management. Now checked through the
                    // namespace instead of through the initial letter.
                    case "enabled" when ns == StreamManagementNamespace:
                        StreamManagement?.ProcessEnabled(stanza);
                        return;

                    case "a" when ns == StreamManagementNamespace:
                        if (StreamManagement is not null)
                            await StreamManagement.ProcessAckAsync(stanza, CancellationToken);
                        return;

                    case "r" when ns == StreamManagementNamespace:
                        _ = StreamManagement?.ProcessRequestAsync();
                        return;

                    case "resumed" when ns == StreamManagementNamespace:
                        if (StreamManagement is not null)
                            await StreamManagement.ProcessResumedAsync(stanza, CancellationToken);
                        return;

                    case "failed" when ns == StreamManagementNamespace:
                        if (StreamManagement is not null)
                            await StreamManagement.ProcessFailedAsync(stanza, CancellationToken);
                        return;

                    default:
                        _logger.LogDebug("Unhandled frame <{Name}/> from {Namespace}", name, ns);
                        return;

                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Stanza processing failed");
                await OnError.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"Stanza processing failed: {ex.Message}", CancellationToken), _logger);
            }
        }

        /// <summary>
        /// RFC 6120, section 4.9: After a stream error the server closes the stream
        /// immediately. A reconnect is only worthwhile with temporary conditions -
        /// with everything else it would run into the same refusal and produce a
        /// loop.
        /// </summary>
        private async Task ProcessStreamErrorAsync(StreamError streamError, CancellationToken CancellationToken = default)
        {

            if (streamError.IsRecoverable)
                _logger.LogWarning("Stream error from the server: {Error} - a reconnect is attempted", streamError);

            else
            {
                _logger.LogError("Stream error from the server: {Error} - no reconnect", streamError);

                // Prevents the receive loop from starting a reconnect right away;
                // the error would only repeat itself.
                _fatalStreamError = true;
            }

            await OnStreamError.InvokeAllAsync(handler => handler(Timestamp.Now, this, streamError, CancellationToken), _logger);
            await OnError.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"Stream error: {streamError}", CancellationToken), _logger);

        }

        private async Task ProcessMessageAsync(XElement element, CancellationToken CancellationToken = default)
        {
            // The addresses, once, here - and the stanza goes no further when they
            // will not read.
            //
            // Stricter than what stood here, which was `?? "unknown"`: an
            // unreadable sender travelled on as the literal word "unknown" and
            // from then on matched everything else that had also failed to parse.
            // A sender this side cannot name is one it cannot answer, route,
            // compare against the roster or file under a conversation, so carrying
            // it further only postpones the same question to whoever displays it -
            // and answers it worse.
            //
            // None at all is something else than one that will not read: RFC 6120,
            // section 8.1.2.1 has the server leave it out on a stanza it sends on
            // behalf of the account itself, and has the client take it as coming
            // from the account's bare JID. Prosody's archive answers like that
            // (mod_mam), so discarding it here meant that every result of one's
            // own archive was thrown away before the archive branch below saw it -
            // and the query came back as an empty page rather than as an error.
            var sender  = element.Attr("from");
            var from    = BareJid;

            if (sender is not null && !JID.TryParse(sender, out from))
            {
                _logger.LogDebug("Message from '{From}' discarded - that is not an address", sender);
                return;
            }

            var to    = JID.TryParse(element.Attr("to")) ?? FullJid;
            var msgId = element.Attr("id");

            // RFC 6120, section 8.3: An error stanza carries no payload but the
            // reason. Previously it ran through as an ordinary message.
            if (element.Attr("type") == "error")
            {

                var parsed = StanzaError.TryParse(element.ToString(), out var stanzaError) && stanzaError is not null
                                 ? stanzaError
                                 : new StanzaError(StanzaErrorType.Cancel, "undefined-condition");

                _logger.LogDebug("Message to {From} refused: {Error}", from, parsed);

                await OnStanzaError.InvokeAllAsync(handler => handler(Timestamp.Now, this, from, parsed, CancellationToken), _logger);

                // XEP-0045, section 7.8.1: and if it was an invitation, say so
                // again in words that name the person. Beside the general event
                // rather than instead of it - whoever listens for refused stanzas
                // keeps hearing about this one too.
                //
                // D129: without this a room that will not pass an invitation on is
                // indistinguishable from a room that refused an ordinary message,
                // while the caller of InviteToRoomAsync has already been told the
                // invitation went. That is the sender seeing a lock and the room
                // seeing silence, one lane over from where D127 found it.
                if (Muc is not null)
                    await Muc.ProcessRefusalAsync(element, parsed, CancellationToken);

                return;

            }

            // XEP-0313: a result out of an archive. Before everything below, and
            // that order is the point: what arrives here is a message that really
            // was sent once, so every branch further down would handle it
            // correctly - and the conversation would fill up with its own history
            // as if it were happening now.
            if (Mam is not null &&
                await Mam.ProcessMessageAsync(element, CancellationToken))
            {
                return;
            }

            // XEP-0045, section 7.2.16: the subject of a room. A message with a
            // <subject/> and no <body/>, which is the one thing a room says that is
            // not a message. Everything a room says with a body travels the ordinary
            // way from here on, so that it reaches a client knowing nothing of rooms
            // as well.
            if (Muc is not null &&
                await Muc.ProcessMessageAsync(element, from, CancellationToken))
            {
                return;
            }

            // XEP-0384 in a room, and it has to come before the ordinary encrypted
            // branch below: that one takes the address on the stanza for the
            // sender, and a room's address is the occupant address. Looking up an
            // OMEMO session under room@service would find nothing, every time, and
            // report every line in the room as unreadable.
            if (Muc is not null && OmemoRooms.IsEncryptedGroupChat(element))
            {
                TryProcessEncryptedGroupChat(element, from);
                return;
            }

            // XEP-0384: arrived encrypted.
            //
            // Before everything else, because what stands here cannot be seen from
            // the outside: the stanza has no <body/>, and every evaluation after
            // this would take it for empty.
            if (TryProcessEncrypted(element, from))
                return;

            // XEP-0060/XEP-0163: a PubSub notification.
            //
            // In practice it almost always comes as a <message type='headline'/> -
            // and up to here was only handled in ProcessIq, where it as good as
            // never arrives. The comment there claimed all along "can come as a
            // message or an iq"; the message half did not exist. It only showed up
            // when, with OMEMO, someone depended on a notification for the first
            // time - the same half-wired corner as in D38.
            if (element.Child(PubSubManager.EventNamespace, "event") is not null &&
                element.Attr("from") is not null)
            {

                if (PubSub is not null)
                    await PubSub.ProcessEventAsync(element, from, PubSub.PubSubService, CancellationToken);

                _ = ProcessPepEventAsync(element, from.ToString());

                return;

            }

            // XEP-0060, section 8.6.1: An application for a subscription to a node
            // of our own.
            //
            // <b>Only passed on and not answered.</b> Whoever agrees is a human
            // being; this client shows them the question and waits. A client that
            // answered of its own accord would decide about someone else's access
            // by a rule nobody has seen.
            if (element.Child(DataForm.Namespace, "x") is { } form &&
                PubSubSubscribeAuthorization.TryReadRequest(form, out var application))
            {

                // <b>Only from a service.</b> Per XEP-0060, section 8.6 this
                // request is sent by whoever hosts the node - a PubSub component,
                // or one's own server for a PEP node on one's own account. It was
                // taken from anybody at all, so any contact could put a question in
                // front of the user that reads "somebody applies for access to your
                // node", with the applicant and the node of their choosing. Whoever
                // then types /pubsub request grant is granting what the stranger
                // wrote down.
                //
                // Recognised by the missing localpart rather than by comparing
                // against a configured service: a component is addressed as
                // "pubsub.example.com" and a user never is - the server stamps a
                // client's full JID onto everything it sends. That covers accounts
                // with nodes on several services, which naming one would not.
                var fromIsAService = from.IsDomainOnly;
                var fromIsOwnself  = from.Bare == BareJid;

                if (!fromIsAService && !fromIsOwnself)
                {

                    _logger.LogWarning("PubSub: {From} sends a subscription request for {Node} - " +
                                       "only the service hosting a node asks that",
                                       from, application!.NodeId);

                    await OnSpoofingAttempt.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"PubSub subscription request from {from}, which hosts no node", CancellationToken), _logger);

                    return;

                }

                _logger.LogInformation("PubSub: {Who} applies for {Node}", application!.SubscriberJid, application.NodeId);

                await OnPubSubSubscriptionRequest.InvokeAllAsync(handler => handler(Timestamp.Now, this, application, CancellationToken), _logger);

                return;

            }

            // XEP-0280 and XEP-0384 together: A carbon brings along the message of
            // another device of our own, and that one can be encrypted.
            //
            // Everything that would hold for the outer message holds for the
            // wrapped one - except the sender: if one's own address stands on the
            // outside, the message comes from one's own account, and the real
            // sender stands on the inside.
            //
            // Without this branch one's own second device does not see what the
            // first one wrote: the key entry is there, the message arrives - and
            // nobody looks at it, because it sits in the <forwarded/>.
            //
            // <b>Through UnwrapVerified, and that is the whole repair.</b> This
            // branch used to unwrap on its own: the carbons namespace looked for
            // anywhere in the stanza, the <forwarded/> looked for among all
            // descendants, and no question at all about where the stanza came from.
            // It stands before the carbon check below, so the one path that
            // decrypted a wrapped message was the one path with no sender check on
            // it - XEP-0280 has exactly one rule, and it was missing precisely
            // where it mattered.
            //
            // Whatever this refuses is not swallowed: it falls through to the
            // carbon check below, and a forged one is reported there as spoofing,
            // in the one place that does the reporting.
            if (Omemo is not null &&
                Carbons?.UnwrapVerified(element, from) is XElement wrapped &&
                JID.TryParse(wrapped.Attr("from"), out var innerSender) &&
                TryProcessEncrypted(wrapped, innerSender, Answer: false))
            {
                return;
            }

            // XEP-0280: Carbon check
            if (element.HasNamespace(CarbonManager.Namespace))
            {
                if (Carbons != null)
                {
                    var result = await Carbons.ProcessCarbonAsync(element, from, CancellationToken);

                    switch (result)
                    {
                        case CarbonResult.Success:
                            return; // the carbon was processed

                        case CarbonResult.SpoofingDetected:
                            _logger.LogWarning("Carbon spoofing from {From}", from);
                            await OnSpoofingAttempt.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"Carbon spoofing from {from}", CancellationToken), _logger);
                            return;

                        case CarbonResult.ParseError:
                            _logger.LogError("Carbon parse error from {From}", from);
                            await OnError.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"Carbon parse error from {from}", CancellationToken), _logger);
                            return;

                        case CarbonResult.NotACarbon:
                            // Not a carbon, carry on processing it as an ordinary message
                            break;
                    }
                }
            }

            // XEP-0333: Chat Markers
            var chatMarker = ChatMarkers.Parse(element, from.ToString());
            if (chatMarker != null)
            {

                // The same check XEP-0184 receipts have had all along, and it was
                // missing here. A marker says "your message X has been read", and
                // whoever displays that without asking who said so lets a stranger
                // put a read mark on a message that went to somebody else. The
                // sender is honestly named - the server stamps it - but the
                // statement is about the message, not about them, and that is
                // exactly where the false one lands.
                if (!Receipts.WasSentTo(chatMarker.MessageId, from))
                {

                    _logger.LogWarning("Chat marker spoofing: {From} marks {Id}, which was not sent there",
                                       from, chatMarker.MessageId);

                    await OnSpoofingAttempt.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"Chat marker from {from} for a message that was not sent there", CancellationToken), _logger);

                    return;

                }

                await OnChatMarker.InvokeAllAsync(handler => handler(Timestamp.Now, this, chatMarker, CancellationToken), _logger);
                return;

            }

            // XEP-0184: Receipt
            var receiptId = ReceiptBuilder.ExtractReceiptId(element);
            if (receiptId != null)
            {
                if (!await Receipts.ProcessReceiptAsync(receiptId, from, CancellationToken))
                    await OnSpoofingAttempt.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"Receipt spoofing: {receiptId} from {from}", CancellationToken), _logger);
                return;
            }

            // XEP-0085: Chat State
            var chatState = ChatStateExtensions.ParseChatState(element);
            if (chatState.HasValue)
            {
                await OnChatState.InvokeAllAsync(handler => handler(Timestamp.Now, this, from, chatState.Value, CancellationToken), _logger);
            }

            // An ordinary message. Only direct children: a forwarded message in
            // <forwarded/> brings along its own <body/>.
            var body = element.ChildValue("body");
            if (!string.IsNullOrEmpty(body))
            {

                var messageType = MessageTypeExtensions.Parse(element.Attr("type"));

                // XEP-0203: If it was held, its own time holds and not the one of
                // the reception. The stamp only stands on the outer stanza - hence
                // here and not in the carbon branch, which brings along its own
                // inner message.
                var received = DateTime.Now;
                var written  = DelayedDelivery.TryRead(element, out var stamp, out var heldBy)
                                   ? stamp.ToLocalTime().DateTime
                                   : received;

                // XEP-0461: which message this one answers - and XEP-0428: which
                // part of the body is only the quotation of it, there for a client
                // that cannot follow the reference.
                var repliesTo  = MessageReply.RepliesTo(element);
                var quoteRange = MessageReply.QuoteRangeIn(element, body);

                // XEP-0066: a message whose whole point is an address somewhere
                // else. Read here and not by whoever shows it, because the
                // question "is the body a URL" has exactly one right answer and it
                // is not one to be guessed at from the text.
                var fileUrl    = OutOfBandData.UrlIn(element, body);

                await OnMessage.InvokeAllAsync(handler => handler(Timestamp.Now,
                                                               this,
                                                               new XMPPMessage(from,
                                                                               to,
                                                                               body,
                                                                               msgId,
                                                                               written,
                                                                               messageType,
                                                                               received,
                                                                               JID.TryParse(heldBy),
                                                                               MessageCorrection.ReplacedId(element),
                                                                               repliesTo,
                                                                               quoteRange,
                                                                               StableIds.OriginId(element),

                                                                               // Whose name is wanted here is the sender's
                                                                               // domain - and for a room message the sender
                                                                               // is the room, which is the entity whose
                                                                               // number everybody present shares.
                                                                               StableIds.StanzaId(element, from),
                                                                               fileUrl,

                                                                               // XEP-0045, section 7.5. Only the room
                                                                               // table can tell a private message in a
                                                                               // room from a chat with a contact: both
                                                                               // are a <chat/> from a full address. The
                                                                               // marker the section asks senders to add
                                                                               // is not consulted, because the same
                                                                               // section says receiving entities MUST
                                                                               // NOT rely on it.
                                                                               Muc?.IsRoom(from.Bare) == true,

                                                                               // XEP-0424: what this one takes back,
                                                                               // if anything.
                                                                               MessageRetraction.RetractedId(element)),
                                                               CancellationToken), _logger);

                // Answered of its own accord is only where an answer belongs. A
                // shout is not to be acknowledged, and into a room least of all -
                // there everyone present would get to see the acknowledgement.
                if (!messageType.ExpectsAReply())
                    return;

                // Auto-receipt (XEP-0184)
                if (ReceiptBuilder.HasReceiptRequest(element) && msgId != null)
                {
                    _ = SendReceiptAsync(from, msgId);
                }

                // Auto-received marker (XEP-0333)
                if (ChatMarkers.IsMarkable(element) && msgId != null)
                {
                    _ = SendChatMarkerAsync(from, msgId, ChatMarkerType.Received);
                }
            }
        }

        private async Task ProcessPresenceAsync(XElement element, CancellationToken CancellationToken = default)
        {
            // As with a message: a presence whose sender will not read is one this
            // side cannot put next to anybody in the roster.
            if (!JID.TryParse(element.Attr("from"), out var from))
            {
                _logger.LogDebug("Presence from '{From}' discarded - that is not an address",
                                 element.Attr("from") ?? "(none)");
                return;
            }

            var type = element.Attr("type") ?? "available";

            // XEP-0045: a presence from a room is news about somebody in that room,
            // not about a contact - and it has to be asked before everything below,
            // because everything below ends in the roster.
            //
            // Including the refusal a line further on: a room that will not let this
            // client in answers the join with type='error', and read as a contact's
            // presence error that is a stanza error about a person who does not
            // exist.
            if (Muc is not null &&
                await Muc.ProcessPresenceAsync(element, from, type, CancellationToken))
            {
                return;
            }

            // RFC 6120, section 8.3: 'error' is not a presence state. Previously it
            // wandered through UpdatePresence into the roster, where the contact was
            // then carried as being in the state "error".
            if (type == "error")
            {

                var parsed = StanzaError.TryParse(element.ToString(), out var stanzaError) && stanzaError is not null
                                 ? stanzaError
                                 : new StanzaError(StanzaErrorType.Cancel, "undefined-condition");

                _logger.LogDebug("Presence from/to {From} refused: {Error}", from, parsed);

                await OnStanzaError.InvokeAllAsync(handler => handler(Timestamp.Now, this, from, parsed, CancellationToken), _logger);
                return;

            }

            if (type == "subscribe")
            {
                await Roster.RaiseSubscriptionRequestAsync(from, element.ChildValue("status") ?? "", CancellationToken);
            }

            // RFC 6121, section 3: state changes, not presence. They previously ran
            // through UpdatePresence, and because everything there without
            // 'unavailable' counts as present, it was of all things a
            // <presence type='unsubscribed'/> that made the contact online.
            else if (type is "subscribed" or "unsubscribed" or "unsubscribe")
            {
                await Roster.ProcessSubscriptionChangeAsync(from, type, CancellationToken);
            }

            else
            {
                var show = element.ChildValue("show");
                var status = element.ChildValue("status");
                await Roster.UpdatePresenceAsync(from, type, show, status, CancellationToken);

                // XEP-0115: Entity Capabilities
                // IMPORTANT: skip our own presences - we know our caps already!
                // Otherwise a query loop to ourselves → server error → disconnect
                var fromBareJid = from.Bare;
                var isOwnPresence = fromBareJid == BareJid;

                if (!isOwnPresence && (type == "available" || string.IsNullOrEmpty(type)))
                {
                    var caps = EntityCapsManager.ParseCaps(element);
                    if (caps.HasValue && EntityCaps != null)
                    {
                        // Query to the full JID (for the correct resource), not the bare JID
                        // The server routes the answer correctly
                        //
                        // The hash attribute goes along: without it the ver value
                        // cannot be recomputed, and what cannot be recomputed is not
                        // stored.
                        _ = EntityCaps.ProcessCapsAsync(from,
                                                        caps.Value.Node,
                                                        caps.Value.Ver,
                                                        caps.Value.Hash);
                    }
                }
            }

            await OnPresence.InvokeAllAsync(handler => handler(Timestamp.Now, this, from, type, CancellationToken), _logger);
        }

        private async Task ProcessIqAsync(XElement element, CancellationToken CancellationToken = default)
        {
            var type = element.Attr("type");
            var id = element.Attr("id");
            var from = element.Attr("from");

            // RFC 6120, section 8.2.3, rule 2: Without one of the four intended
            // values this stanza is neither a question nor an answer - here the rule
            // meets the client in the role of "the recipient".
            //
            // Right at the front, because every line below already presupposes the
            // type: the assignment to an open question only takes result and error,
            // and the fallback at the end asks for get or set. A fifth value thereby
            // fell out silently at the back.
            if (!IqTypes.IsKnown(type))
            {
                RefuseMalformedIq(id, from);
                return;
            }

            // Is somebody waiting for exactly this answer? The assignment through
            // the id goes before everything else - before the error path too,
            // because for the waiting party an 'error' is just as much an answer as
            // a 'result'.
            if (id is not null && type is "result" or "error" && await TryCompleteIqAsync(id, element, from, CancellationToken))
                return;

            // RFC 6120, section 8.3: An iq 'error' is not an answer with content but
            // a refusal. Previously it ran through the same handlers as a 'result' -
            // a refused ping was thereby taken for a measured round-trip time and a
            // refused disco query for an empty result.
            if (type == "error")
            {

                var parsed = StanzaError.TryParse(element.ToString(), out var stanzaError) && stanzaError is not null
                                 ? stanzaError
                                 : new StanzaError(StanzaErrorType.Cancel, "undefined-condition");

                _logger.LogDebug("Stanza error on IQ '{Id}' from {From}: {Error}",
                                 id ?? "(without id)", from ?? "(server)", parsed);

                // Whoever asked is told, and only what nobody was waiting for is
                // reported generally. Both ProcessError methods already say which of
                // the two it is - they return false precisely when no pending request
                // carried this id - and that answer was thrown away here: an error
                // that had just been handed to its caller was announced a second time
                // through OnStanzaError, at Information level, and was thereby not to
                // be told apart from one nobody had caught.
                //
                // The difference is not cosmetic. A refused disco query reaches its
                // caller as null and the caller decides what that means; the general
                // event is what remains for stanzas belonging to nobody - a refusal to
                // something never sent, or an answer so late that the request it
                // belongs to is already gone. Those are worth a line. A 404 to a query
                // this client itself sent and is already handling is not.
                //
                // The Debug line above stays unconditional: whoever reads the trace
                // wants every refusal, caught or not.
                var claimed = false;

                if (id != null)
                {
                    if (id.StartsWith("ping-"))
                        claimed = Ping is not null && await Ping.ProcessErrorAsync(id, parsed, from, CancellationToken);

                    else if (id.StartsWith("disco-info-") || id.StartsWith("disco-items-"))
                        claimed = Disco is not null && await Disco.ProcessErrorAsync(id, parsed, from, CancellationToken);
                }

                if (!claimed)
                    await OnStanzaError.InvokeAllAsync(handler => handler(Timestamp.Now, this, JID.TryParse(from), parsed, CancellationToken), _logger);

                return;

            }

            // IQ result for pending queries
            if (type == "result")
            {
                if (id != null)
                {
                    // XEP-0199: ping answer
                    if (id.StartsWith("ping-"))
                    {
                        if (Ping is not null)
                            await Ping.ProcessPongAsync(id, from, CancellationToken);
                        return;
                    }

                    // XEP-0030: disco info answer
                    if (id.StartsWith("disco-info-") && from != null)
                    {
                        Disco?.ProcessInfoResult(id, element, from);
                        return;
                    }

                    // XEP-0030: disco items answer
                    if (id.StartsWith("disco-items-") && from != null)
                    {
                        Disco?.ProcessItemsResult(id, element, from);
                        return;
                    }
                }
            }

            // IQ get - requests
            //
            // No 'from' does not mean "cannot be answered": per RFC 6120,
            // section 8.1.1.1 the request then comes from one's own server.
            // Previously such requests were discarded silently; now the managers
            // answer without a 'to'. If the manager in charge is not initialised
            // yet, the request deliberately falls through to the
            // <service-unavailable/> below - that is the more honest answer than
            // silence.
            if (type == "get" && id != null)
            {
                // XEP-0199: ping request
                if (PingManager.IsPing(element) && Ping is not null)
                {
                    _ = Ping.RespondAsync(id, from);
                    return;
                }

                // XEP-0030: disco info request
                if (element.Child(DiscoManager.InfoNamespace, "query") is XElement discoQuery && Disco is not null)
                {

                    var node = discoQuery.Attr("node");

                    // XEP-0030, section 3.2: The 'node' of the question belongs in
                    // the answer - and answered is only what this entity actually
                    // denotes. Without this distinction every made-up node would get
                    // the full feature list, and this side would thereby claim to
                    // carry every one of them.
                    if (node is not null && EntityCaps?.IsOwnNode(node) != true)
                        RefuseUnknownNode(id, from, node);

                    else
                        _ = Disco.RespondInfoAsync(id, from, node);

                    return;

                }

                // XEP-0030, section 4: disco items request
                //
                // A 'node' is here a branch in the tree of sub-entities, not the
                // caps node from XEP-0115. This client has not a single one, and an
                // empty list would be the wrong answer: it would mean "this branch
                // exists, it is empty" instead of "this branch does not exist".
                if (element.Child(DiscoManager.ItemsNamespace, "query") is XElement itemsQuery && Disco is not null)
                {

                    var node = itemsQuery.Attr("node");

                    if (node is not null)
                        RefuseUnknownNode(id, from, node, DiscoManager.ItemsNamespace);

                    else
                        _ = Disco.RespondItemsAsync(id, from);

                    return;

                }
            }

            // IQ set
            if (type == "set")
            {
                // Roster push
                if (element.Child(RosterStanzaBuilder.Namespace, "query") is not null)
                {
                    // RFC 6121, section 2.1.6: A roster push may only be accepted
                    // when it carries no 'from' (then it comes implicitly from one's
                    // own account) or the 'from' corresponds to one's own bare JID.
                    // Without this check any sender could manipulate the local
                    // roster.
                    if (!IsAuthorizedRosterPush(from))
                    {
                        _logger.LogWarning("Roster push from the unauthorised sender {From} discarded", from);
                        await OnSpoofingAttempt.InvokeAllAsync(handler => handler(Timestamp.Now, this, $"Roster push spoofing from {from}", CancellationToken), _logger);

                        // Deliberately without an answer. RFC 6121, section 2.1.6
                        // permits that explicitly: the client may "refuse to return
                        // a stanza error at all (the latter behavior overrides a
                        // MUST-level requirement from [XMPP-CORE] for the purpose of
                        // preventing a presence leak)". An answer would confirm to
                        // the sender that this account is online.
                        return;
                    }

                    await ProcessRosterPushAsync(element, CancellationToken);
                    _ = SendAsync($"<iq type='result' id='{id}'/>");
                    return;
                }
            }

            // PubSub event (can come as a message or an iq)
            if (element.Child(PubSubManager.EventNamespace, "event") is not null && from != null)
            {
                if (PubSub is not null && JID.TryParse(from, out var pubSubSender))
                    await PubSub.ProcessEventAsync(element, pubSubSender, PubSub.PubSubService, CancellationToken);

                // XEP-0384, section 5.2: The device list comes over the same route
                // but demands an answer - if one's own device is missing from it, it
                // has to enter itself again.
                _ = ProcessPepEventAsync(element, from.ToString());

                // If the event comes as an iq set instead of as a message, it is a
                // request and needs a result per section 8.2.3.
                if (type is "get" or "set" && id != null)
                    _ = SendAsync($"<iq type='result' id='{XmlEscaping.Escape(id)}' to='{XmlEscaping.Escape(from)}'/>");

                return;
            }

            // A handler of somebody else's, for a protocol this library does not
            // know. Last before the refusal and not earlier: everything above
            // implements a named XEP, and a registration must not be able to take
            // one of those over.
            if (type is "get" or "set" && id is not null &&
                await DispatchToOwnHandlerAsync(element, id, from, CancellationToken))
                return;

            // RFC 6120, section 8.2.3: An iq 'get' or 'set' MUST be followed by an
            // answer. Everything that nobody above has claimed is answered
            // conclusively here.
            if (type is "get" or "set")
                RespondUnhandledIq(id, from);
        }

        /// <summary>
        /// Refuses an IQ stanza whose <c>type</c> is missing or is none of the four
        /// intended values (RFC 6120, section 8.2.3, rule 2).
        /// </summary>
        /// <remarks>
        /// <c>modify</c> and not <c>cancel</c>: section 8.3.3.1 provides for it that
        /// way for <c>&lt;bad-request/&gt;</c>, and the kind is a piece of
        /// information - put right, the sender can try again.
        ///
        /// Unlike <see cref="RespondUnhandledIq"/>, this answer goes out without an
        /// <c>id</c> too. There it would be an answer to a question that cannot be
        /// assigned without an <c>id</c> and therefore is of no use to anyone; here
        /// it says something about the stanza itself - that its form is not right.
        /// All the more since the missing <c>id</c> belongs to that per rule 1. What
        /// it does not get is an empty <c>id=''</c>: that belongs to no question and
        /// would look as though it belonged to one.
        /// </remarks>
        private void RefuseMalformedIq(string? id, string? from)
        {

            _logger.LogDebug("IQ with an unusable 'type' from {From} answered with <bad-request/>",
                             from ?? "(server)");

            // Without a 'from' the stanza came from one's own server; the answer
            // then goes back there implicitly without a 'to' (section 8.1.1.1).
            var idAttr  = id   != null ? $" id='{XmlEscaping.Escape(id)}'"   : "";
            var toAttr  = from != null ? $" to='{XmlEscaping.Escape(from)}'" : "";

            _ = SendAsync($"<iq type='error'{idAttr}{toAttr}>" +
                           "<error type='modify'>" +
                           "<bad-request xmlns='urn:ietf:params:xml:ns:xmpp-stanzas'/>" +
                           "</error></iq>");

        }

        /// <summary>
        /// Answers a disco query for a node that does not exist here with
        /// <c>&lt;item-not-found/&gt;</c>.
        /// </summary>
        /// <param name="ns">
        /// The namespace of the request - disco#info or disco#items. The request
        /// carried back has to be the one that was posed; an error naming the wrong
        /// question is worse than one without.
        /// </param>
        /// <remarks>
        /// XEP-0030, section 7 demands "an appropriate error" and leaves the choice;
        /// <c>item-not-found</c> is the piece of information it is about: the
        /// address is right, the node is not.
        ///
        /// The error carries the original request including the <c>node</c> back
        /// (RFC 6120, section 8.3.1). That is more than form here: an asker who
        /// queries several nodes of the same entity otherwise only learns that
        /// <i>one of them</i> is missing.
        /// </remarks>
        private void RefuseUnknownNode(string   id,
                                       string?  from,
                                       string   node,
                                       string   ns    = DiscoManager.InfoNamespace)
        {

            _logger.LogDebug("disco query for the unknown node '{Node}' from {From} answered with <item-not-found/>",
                             node, from ?? "(server)");

            // Without a 'from' the request came from one's own server; the answer
            // then goes back there implicitly without a 'to' (section 8.1.1.1).
            var toAttr = from != null ? $" to='{XmlEscaping.Escape(from)}'" : "";

            _ = SendAsync($"<iq type='error' id='{XmlEscaping.Escape(id)}'{toAttr}>" +
                          $"<query xmlns='{ns}' node='{XmlEscaping.Escape(node)}'/>" +
                           "<error type='cancel'>" +
                           "<item-not-found xmlns='urn:ietf:params:xml:ns:xmpp-stanzas'/>" +
                           "</error></iq>");

        }

        /// <summary>
        /// Hands an IQ to a handler registered for its payload, and answers with
        /// what comes back.
        /// </summary>
        /// <returns>
        /// Whether a handler took it. False means nobody is registered, and the
        /// caller falls through to <see cref="RespondUnhandledIq"/>.
        /// </returns>
        /// <remarks>
        /// <b>A handler that throws does not go unanswered.</b> RFC 6120, section
        /// 8.2.3 wants a result or an error for every request, and a peer left
        /// waiting runs into its timeout - with a server that can cost the session.
        /// So an exception becomes <c>&lt;internal-server-error/&gt;</c>, which is
        /// what it is, and is logged here rather than swallowed.
        ///
        /// Only the first payload child is looked at. An IQ carries one (section
        /// 8.2.3 again), and a second would be a stanza this side has no reading
        /// for.
        /// </remarks>
        private async Task<Boolean> DispatchToOwnHandlerAsync(XElement           element,
                                                              String             id,
                                                              String?            from,
                                                              CancellationToken  CancellationToken)
        {

            var payload = element.Elements().FirstOrDefault();

            if (payload is null)
                return false;

            IqRequestHandlerDelegate? handler;

            lock (_iqHandlerLock)
                if (!_iqHandlers.TryGetValue((payload.Name.NamespaceName, payload.Name.LocalName), out handler))
                    return false;

            // Without a 'from' the request came from one's own server; the answer
            // then goes back there implicitly without a 'to' (section 8.1.1.1).
            var toAttr = from != null ? $" to='{XmlEscaping.Escape(from)}'" : "";

            try
            {

                JID.TryParse(from, out var sender);

                var answer = await handler(payload, sender, CancellationToken);

                await SendAsync($"<iq type='result' id='{XmlEscaping.Escape(id)}'{toAttr}>" +
                                (answer?.ToString(SaveOptions.DisableFormatting) ?? "") +
                                "</iq>");

            }
            catch (Exception e)
            {

                _logger.LogWarning("The handler for {{{Namespace}}}{Element} threw: {Reason}",
                                   payload.Name.NamespaceName, payload.Name.LocalName, e.Message);

                await SendAsync($"<iq type='error' id='{XmlEscaping.Escape(id)}'{toAttr}>" +
                                 "<error type='cancel'>" +
                                 "<internal-server-error xmlns='urn:ietf:params:xml:ns:xmpp-stanzas'/>" +
                                 "</error></iq>");

            }

            return true;

        }

        /// <summary>
        /// Answers an IQ for which there is no handler.
        ///
        /// RFC 6120, section 8.2.3 demands an answer to every <c>iq</c> of the type
        /// <c>get</c> or <c>set</c> - <c>result</c> or <c>error</c>. If it fails to
        /// come, the peer waits into its timeout; with a server that can cost the
        /// session. For unsupported requests the right answer per section 8.4 is
        /// <c>&lt;service-unavailable/&gt;</c>.
        /// </summary>
        private void RespondUnhandledIq(string? id, string? from)
        {

            // Without an 'id' the answer could not be assigned - there the attribute
            // is mandatory per section 8.2.3, so the request is itself faulty.
            if (id is null)
            {
                _logger.LogWarning("IQ without an 'id' from {From} - cannot be answered", from ?? "(server)");
                return;
            }

            // Without a 'from' the request came from one's own server; the answer
            // then goes back there implicitly without a 'to' (section 8.1.1.1).
            var toAttr = from != null ? $" to='{XmlEscaping.Escape(from)}'" : "";

            _logger.LogDebug("Unknown IQ '{Id}' from {From} answered with <service-unavailable/>",
                             id, from ?? "(server)");

            _ = SendAsync($"<iq type='error' id='{XmlEscaping.Escape(id)}'{toAttr}>" +
                           "<error type='cancel'>" +
                           "<service-unavailable xmlns='urn:ietf:params:xml:ns:xmpp-stanzas'/>" +
                           "</error></iq>");

        }

        /// <summary>
        /// RFC 6121, section 2.1.6: Checks whether a roster push stems from one's
        /// own account and may therefore be applied.
        /// </summary>
        /// <param name="from">The 'from' attribute of the IQ; null when not set.</param>
        internal bool IsAuthorizedRosterPush(string? from)
        {

            // No 'from' means: implicitly from the bare JID of one's own account.
            if (from is null)
                return true;

            // Before the resource binding there is no own JID yet that could be
            // checked against - then refuse when in doubt.
            if (FullJid.IsNullOrEmpty)
                return false;

            return JID.TryParse(from, out var sender) && sender.Bare == BareJid;

        }

        /// <summary>
        /// Applies a roster push.
        ///
        /// The earlier pattern demanded the attributes in the order <c>jid</c>,
        /// <c>name</c>, <c>subscription</c>. An
        /// <c>&lt;item subscription='both' jid='…'/&gt;</c> - valid and, depending
        /// on the server, customary - did not fit that and the push was discarded
        /// silently. Groups it did not read at all.
        /// </summary>
        private async Task ProcessRosterPushAsync(XElement           element,
                                                  CancellationToken  CancellationToken   = default)
        {

            var query = element.Child("query");

            if (query is null)
                return;

            foreach (var itemElement in query.Elements().Where(e => e.Name.LocalName == "item"))
            {

                var jidText = itemElement.Attr("jid");

                if (string.IsNullOrEmpty(jidText))
                    continue;

                // Wire data, so the same gate as everywhere else: this entry is
                // skipped and the rest of the push still applies. Parsing here and
                // letting it throw would let one unusable address in a push of
                // fifty discard the other forty-nine.
                if (!JID.TryParse(jidText, out var jid))
                {
                    _logger.LogDebug("A roster entry for '{Jid}' was discarded - that is not an address", jidText);
                    continue;
                }

                if (itemElement.Attr("subscription") == "remove")
                    await Roster.RemoveItemAsync(jid, CancellationToken);
                else
                    await Roster.ProcessRosterItemAsync(ToRosterItem(itemElement, jid), CancellationToken);

            }

            // RFC 6121, section 2.6.3: The push carries the version the roster
            // stands at after this change. Taking it over is the whole point of the
            // exercise - without that the client asks with an outdated version at
            // the next login and gets everything all over again.
            if (query.Attr("ver") is string version)
                Roster.Version = version;

        }

        /// <summary>
        /// Builds a <see cref="RosterItem"/> out of an <c>&lt;item/&gt;</c> of the
        /// roster - including the groups, which previously got lost.
        /// </summary>
        private static RosterItem ToRosterItem(XElement itemElement, JID jid)
        {

            var item = new RosterItem(jid)
            {
                Name          = itemElement.Attr("name"),
                Subscription  = ParseSubscription(itemElement.Attr("subscription") ?? "")
            };

            foreach (var group in itemElement.Elements().Where(e => e.Name.LocalName == "group"))
                item.Groups.Add(group.Value);

            return item;

        }

        // ===== AUTH & SETUP =====

        #region The two SASL profiles, side by side

        /// <summary>
        /// The software name sent as XEP-0388's <c>&lt;user-agent/&gt;</c>. Null
        /// sends none.
        /// </summary>
        public String? UserAgentSoftware { get; set; } = "Ratatoskr";

        /// <summary>
        /// A stable identifier for this installation, sent as the <c>id</c> of the
        /// user agent. Null omits the attribute.
        /// </summary>
        /// <remarks>
        /// Null by default, and deliberately not a fresh GUID per connection. The
        /// XEP wants a UUIDv4 that stays the same across logins so a server can
        /// show somebody a list of their own devices; one invented per connection
        /// would fill that list with strangers who are all this client. Whoever has
        /// somewhere to keep it can set it, and until then the attribute is absent,
        /// which is what "we cannot tell you" looks like in XML.
        /// </remarks>
        public String? UserAgentId { get; set; }

        /// <summary>
        /// The frame that opens the exchange, in whichever profile is in use.
        /// </summary>
        /// <remarks>
        /// The mechanism is an attribute in both. What moves is the initial
        /// response: RFC 6120 puts it in the element's own text, XEP-0388 in a
        /// child <c>&lt;initial-response/&gt;</c>.
        /// </remarks>
        private String SaslOpenFrame(String mechanism, String initialResponse)
        {

            if (!_usingSasl2)
                return $"<auth xmlns='urn:ietf:params:xml:ns:xmpp-sasl' mechanism='{mechanism}'>" +
                       $"{initialResponse}</auth>";

            var userAgent = UserAgentSoftware is null
                                ? ""
                                : $"<user-agent{(UserAgentId is not null ? $" id='{UserAgentId}'" : "")}>" +
                                  $"<software>{UserAgentSoftware}</software>" +
                                  "</user-agent>";

            // XEP-0480: which upgrades this client is willing to perform. Offering
            // is not doing - the server answers with a task only if the account
            // actually lacks the material, and only then does anything travel.
            var upgrades = String.Concat(
                               _offeredUpgrades.Select(
                                   t => $"<upgrade xmlns='{ScramUpgrade.Namespace}'>{t}</upgrade>"));

            // XEP-0386: bind the resource inside the login rather than with an
            // <iq/> afterwards. The tag is a hint and nothing more - the server
            // generates the resource and this client has no way to propose one,
            // which is the extension's design and not a limitation of this code.
            var bind = _bind2Offered
                           ? "<bind xmlns='urn:xmpp:bind:0'>" +
                             (BindTag is not null ? $"<tag>{BindTag}</tag>" : "") +
                             "</bind>"
                           : "";

            return $"<authenticate xmlns='urn:xmpp:sasl:2' mechanism='{mechanism}'>" +
                   $"<initial-response>{initialResponse}</initial-response>" +
                   userAgent +
                   upgrades +
                   bind +
                   "</authenticate>";

        }

        /// <summary>
        /// The continuation frame - same name, different namespace.
        /// </summary>
        private String SaslResponseFrame(String payload)

            => _usingSasl2
                   ? $"<response xmlns='urn:xmpp:sasl:2'>{payload}</response>"
                   : $"<response xmlns='urn:ietf:params:xml:ns:xmpp-sasl'>{payload}</response>";

        /// <summary>
        /// Is this the named SASL element of the profile currently in use?
        /// </summary>
        /// <remarks>
        /// Asked against the profile this client chose, not against both. A
        /// <c>&lt;success/&gt;</c> arriving in the other namespace is not a variant
        /// of the answer - it is a server contradicting the offer it just made, and
        /// it falls through to the "unexpected element" branch, which is where it
        /// belongs.
        /// </remarks>
        private Boolean IsSaslElement(XElement element, String localName)

            => _usingSasl2
                   ? StreamNegotiation.IsSasl2(element, localName)
                   : StreamNegotiation.IsSasl (element, localName);

        /// <summary>
        /// The mechanism data out of a <c>&lt;success/&gt;</c> - for SCRAM the
        /// server-final-message.
        /// </summary>
        /// <remarks>
        /// RFC 6120 carries it as the element's text; XEP-0388 moves it into
        /// <c>&lt;additional-data/&gt;</c>. Reading the text in the SASL2 case
        /// would return the concatenation of every child's text instead, and the
        /// server signature check would fail against a server that had done nothing
        /// wrong.
        /// </remarks>
        private String SaslSuccessPayload(XElement success)

            => _usingSasl2
                   ? success.Child("additional-data")?.Value.Trim() ?? ""
                   : StreamNegotiation.SaslPayload(success);

        /// <summary>
        /// XEP-0386: takes the bound full JID out of a SASL2
        /// <c>&lt;success/&gt;</c>.
        /// </summary>
        /// <remarks>
        /// <c>&lt;bound/&gt;</c> is the signal, not the identifier: the
        /// <c>&lt;authorization-identifier/&gt;</c> carries a bare JID when nothing
        /// was bound and a full one when something was, and reading the resource
        /// out of it without checking for <c>&lt;bound/&gt;</c> would mistake the
        /// one for the other on any server that decided not to bind.
        ///
        /// The resource may itself contain a slash - XEP-0386 recommends
        /// <c>tag/server-generated</c> - which is why the JID is split at the first
        /// one and not the last.
        /// </remarks>
        private void ReadInlineBinding(XElement success)
        {

            if (!_usingSasl2 ||
                success.Child("urn:xmpp:bind:0", "bound") is null)
                return;

            var identifier = success.Child("authorization-identifier")?.Value.Trim();

            if (identifier is null || !identifier.Contains('/'))
                throw new XMPPProtocolException(
                          "The server reported an inline binding but named no full JID for it: " +
                          $"'{identifier}'.");

            FullJid      = JID.Parse(identifier);
            Resource     = JID.Parse(identifier).Resourcepart;
            BoundInline  = true;

            _logger.LogInformation("Bound inline as {FullJid} (XEP-0386)", FullJid);

        }

        /// <summary>
        /// The server-final-message taken out of a <c>&lt;continue/&gt;</c>, held
        /// until the <c>&lt;success/&gt;</c> that ends the task.
        /// </summary>
        /// <remarks>
        /// The final <c>&lt;success/&gt;</c> of a task exchange carries no
        /// additional data - the mechanism finished several frames earlier. Without
        /// keeping it, the signature check below would find nothing and refuse a
        /// login that was correct in every respect.
        /// </remarks>
        private String? _completedTaskSignature;

        /// <summary>
        /// XEP-0388's task flow, and the one task this client knows: the SCRAM
        /// upgrade of XEP-0480.
        /// </summary>
        /// <returns>
        /// The frame that ends the exchange - a <c>&lt;success/&gt;</c> when all
        /// went well.
        /// </returns>
        /// <remarks>
        /// The order is the security of it. The server has already sent its
        /// signature, which this method verifies before anything is computed: only
        /// a server that knows the account's existing key material may ask for new
        /// material to be derived. A <c>&lt;continue/&gt;</c> from a peer that
        /// cannot produce the signature ends here with nothing sent.
        /// </remarks>
        private async Task<XElement> RunSaslTasksAsync(SCRAMAuthenticator  scram,
                                                       XElement            continueElement,
                                                       CancellationToken   ct)
        {

            var serverFinal = SaslSuccessPayload(continueElement);

            if (serverFinal.Length == 0)
                throw new AuthenticationException(
                          "The server asked for a further step without a server-final-message - " +
                          "its signature is thereby not checkable, and nothing may be computed for it.");

            if (!scram.VerifyServerFinalMessage(serverFinal))
                throw new AuthenticationException("Server signature invalid - possible MITM attack!");

            // Kept for the next authentication, now that the server has proved it
            // derived the same thing.
            _saltedPassword = scram.SaltedPassword;

            _completedTaskSignature = serverFinal;

            var offered = continueElement.Child("tasks")?.
                              Elements().
                              Where (e => e.Name.LocalName == "task").
                              Select(e => e.Value.Trim()).
                              ToArray() ?? [];

            // Only a task this client asked for in its <authenticate/>. A server
            // naming something else is not offering a choice, it is proposing work
            // nobody agreed to.
            var task = offered.FirstOrDefault(t => _offeredUpgrades.Contains(t, StringComparer.Ordinal));

            if (task is null || ScramUpgrade.MechanismOf(task) is not SCRAMMechanism target)
                throw new AuthenticationException(
                          "The server asks for a task this client did not offer: " +
                          $"{String.Join(", ", offered)}");

            await SendAsync($"<next xmlns='urn:xmpp:sasl:2' task='{task}'/>");

            var taskData = await ReceiveElementAsync(ct, "the salt for the SCRAM upgrade");

            if (!IsSaslElement(taskData, "task-data"))
                throw new AuthenticationException(
                          $"Unexpected answer to <next/>: <{taskData.Name.LocalName}/>");

            var salt = taskData.Child(ScramUpgrade.DataNamespace, "salt")
                           ?? throw new AuthenticationException("The upgrade task brought no salt.");

            var iterations = SCRAMAuthenticator.ReadIterationCount(salt.Attr("iterations") ?? "");

            var saltedPassword = ScramUpgrade.SaltedPassword(target,
                                                             _password,
                                                             Convert.FromBase64String(salt.Value.Trim()),
                                                             iterations);

            await SendAsync("<task-data xmlns='urn:xmpp:sasl:2'>" +
                            $"<hash xmlns='{ScramUpgrade.DataNamespace}'>" +
                            Convert.ToBase64String(saltedPassword.ToArray()) +
                            "</hash></task-data>");

            UpgradedTo = target;

            _logger.LogInformation(
                "Stored key material for {Mechanism} derived for this account (XEP-0480)", target);

            return await ReceiveElementAsync(ct, "the confirmation of the SCRAM upgrade");

        }

        #endregion

        /// <summary>
        /// The exception for a <c>&lt;failure/&gt;</c>, with what it says about
        /// trying again.
        /// </summary>
        private static AuthenticationException LoginRefused(string what, XElement failure)
        {

            var condition = StreamNegotiation.SaslFailureCondition(failure);

            return new AuthenticationException($"{what}: {condition ?? "without a reason given"}") {
                       IsTemporary = condition == "temporary-auth-failure"
                   };

        }

        private async Task PerformSaslPlainAsync(CancellationToken ct)
        {
            // RFC 4616, section 2: PLAIN, too, sends user name and password in the
            // SASLprep form. Otherwise it would hang on the mechanism whether the
            // same password fits - prepared over SCRAM, not over PLAIN.
            var authData = $"\0{SaslPrep.Prepare(_username)}\0{SaslPrep.Prepare(_password)}";
            var authBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(authData));

            await SendAsync(SaslOpenFrame("PLAIN", authBase64));

            var response = await ReceiveElementAsync(ct, "the answer to SASL PLAIN");

            if (IsSaslElement(response, "success"))
                _logger.LogInformation("Authentication successful (PLAIN)");

            else if (IsSaslElement(response, "failure"))
                throw LoginRefused("SASL PLAIN refused", response);

            else
                throw new AuthenticationException(
                          $"Unexpected answer to SASL PLAIN: <{response.Name.LocalName}/>");

        }

        private async Task PerformScramAsync(SCRAMMechanism     mechanism,
                                             CancellationToken  ct,
                                             Boolean            bind   = false)
        {

            var binding = ChannelBindingData;

            var scram = new SCRAMAuthenticator(_username,
                                               _password,
                                               mechanism,
                                               _offeredMechanisms,
                                               _offeredChannelBindings)
                        {
                            RefuseOnMismatch     = RefuseOnAnnouncementMismatch,

                            ChannelBinding       = bind ? binding : null,

                            // Set even when not binding, and that is the whole
                            // content of the GS2 "y" case: this client could have
                            // bound and was offered nothing to bind to. A server
                            // that does support channel binding reads that as its
                            // announcement having been stripped in flight, and
                            // refuses - a downgrade caught without either side
                            // implementing anything experimental.
                            //
                            // Which is exactly why it is off - and the search for
                            // a condition to switch it on again was not abandoned,
                            // it was the wrong question. "y" says: I support
                            // channel binding, and you appear not to. Every
                            // condition tried below tests the second half. The
                            // FIRST half is already false: a client that cannot
                            // perform a binding any server will accept does not
                            // support channel binding, whatever it can compute for
                            // itself. So "n" is not a fallback from "y" here, and
                            // "y" is not a weaker "p=" - it was never ours to send.
                            //
                            // RFC 5802 section 6 obliges a server that supports
                            // channel binding to fail on "y": from where it stands
                            // the claim is a lie or an announcement stripped in
                            // flight, and it is right to refuse.
                            //
                            // Two conditions were tried against the real servers,
                            // and the second is what settles it:
                            //
                            //   "no -PLUS mechanism offered"   fixed Prosody 13,
                            //       which does offer SCRAM-SHA-1-PLUS. ejabberd
                            //       24.12 offers none, so this still sent "y" and
                            //       ejabberd answered "Invalid channel binding".
                            //
                            //   "and no XEP-0440 announcement" changed nothing:
                            //       ejabberd's stream features over this connection
                            //       carry <mechanisms/> and NOTHING else - no
                            //       -PLUS, no <sasl-channel-binding/> - and it
                            //       refuses "y" all the same.
                            //
                            // So there is no signal in the announcement from which
                            // this client could conclude that "y" is safe. It is a
                            // claim about the server, made by the client, that the
                            // server alone can check - and getting it wrong costs
                            // the login outright, because a SASL <failure/> ends
                            // the exchange.
                            //
                            // What it would have bought is downgrade detection, and
                            // that is worth nothing here for a reason D108 spells
                            // out: this client can perform no binding any real
                            // server accepts, so an attacker stripping the -PLUS
                            // announcement takes away something we were never going
                            // to use. The day tls-exporter (RFC 9266) becomes
                            // reachable, "y" becomes worth sending again - and then
                            // it will be true.
                            CanDoChannelBinding  = false,

                            // What the last authentication derived. The PBKDF2
                            // behind it is the most expensive thing in this
                            // exchange by design, and at a reconnect its three
                            // inputs - password, salt, iteration count - are almost
                            // always the ones from last time. Handing in something
                            // that no longer matches is harmless: the authenticator
                            // checks all three and derives afresh if any has
                            // changed.
                            KeptSaltedPassword   = _saltedPassword
                        };

            // Step 1: client-first-message
            var clientFirst = scram.CreateClientFirstMessage();
            await SendAsync(SaslOpenFrame(scram.MechanismName, clientFirst));

            // Step 2: server-first-message (challenge)
            var challenge = await ReceiveElementAsync(ct, "the SCRAM challenge");

            if (!IsSaslElement(challenge, "challenge"))
            {

                if (IsSaslElement(challenge, "failure"))
                    throw LoginRefused("SCRAM refused", challenge);

                throw new AuthenticationException(
                          $"Unexpected answer to the client-first-message: <{challenge.Name.LocalName}/>");

            }

            var serverFirst = StreamNegotiation.SaslPayload(challenge);

            if (serverFirst.Length == 0)
                throw new AuthenticationException("The SASL challenge of the server is empty.");

            // Step 3: client-final-message. This is also where XEP-0474 is checked,
            // inside ProcessServerFirstMessage - a mismatch throws instead of
            // returning, so nothing goes back out to a server that signed a
            // different announcement than the one that arrived.
            var clientFinal = scram.ProcessServerFirstMessage(serverFirst);

            DowngradeProtection = scram.DowngradeProtection;

            await SendAsync(SaslResponseFrame(clientFinal));

            // Step 4: server-final-message (success, a task to run first, or
            // failure).
            var final = await ReceiveElementAsync(ct, "the SCRAM server signature");

            // XEP-0388, section 3.4: instead of confirming, the server may ask for
            // one more step. The server-final-message rides along in it, so the
            // signature is checked here exactly as it would have been - which
            // matters more than it looks: everything the task does afterwards
            // happens on the strength of this server having proved it knows the
            // existing key material.
            if (IsSaslElement(final, "continue"))
            {
                final = await RunSaslTasksAsync(scram, final, ct);
            }

            if (IsSaslElement(final, "success"))
            {

                var serverFinal = _completedTaskSignature ?? SaslSuccessPayload(final);

                // RFC 5802, section 5: Checking the server signature is the second
                // half of SCRAM - it proves that the peer knows the password as
                // well. Previously that was optional: if a <success/> came without a
                // payload, the check was silently omitted and the mutual
                // authentication was thereby worthless.
                if (serverFinal.Length == 0)
                    throw new AuthenticationException(
                              "The server confirmed SCRAM without a server-final-message - " +
                              "its signature is thereby not checkable.");

                if (!scram.VerifyServerFinalMessage(serverFinal))
                    throw new AuthenticationException("Server signature invalid - possible MITM attack!");

                // Kept for the next authentication, now that the server has proved
                // it derived the same thing.
                _saltedPassword = scram.SaltedPassword;

                // The mechanism alone does not say whether the announcement that
                // led to it was checked, and those are different facts: one server
                // proved its list, the other was simply believed.
                if (DowngradeProtection == SaslDowngradeProtectionResult.Verified)
                    _logger.LogInformation(
                        "Authentication successful ({Mechanism}, announcement verified per XEP-0474)",
                        scram.MechanismName);

                // Only reachable with RefuseOnAnnouncementMismatch turned off, and
                // it must not pass quietly: somebody decided this was a version
                // skew rather than an attack, and that decision deserves to be
                // visible on every login it lets through rather than only in the
                // configuration that made it.
                else if (DowngradeProtection == SaslDowngradeProtectionResult.Mismatch)
                    _logger.LogWarning(
                        "Authentication successful ({Mechanism}), but the server signed a " +
                        "different announcement than the one that arrived and the mismatch is " +
                        "configured to be tolerated. Nothing here distinguishes a later revision " +
                        "of XEP-0474 from a man in the middle.",
                        scram.MechanismName);

                else
                    _logger.LogInformation(
                        "Authentication successful ({Mechanism}; the server sent no XEP-0474 " +
                        "downgrade protection, so its announcement rests on the configured minimum alone)",
                        scram.MechanismName);

                ReadInlineBinding(final);

            }

            else if (IsSaslElement(final, "failure"))
                throw LoginRefused("SCRAM failed", final);

            else
                throw new AuthenticationException(
                          $"Unexpected answer to the client-final-message: <{final.Name.LocalName}/>");

        }

        private async Task<string> PerformBindAsync(CancellationToken ct)
        {

            var response = await RequestBindAsync("bind1", Resource, ct);
            var jid      = StreamNegotiation.ReadBoundJid(response);

            if (jid is not null)
                return jid;

            // RFC 6120, section 7.7.2.2: If the wished-for resource is already
            // bound, the server may refuse it with <conflict/> - other servers hand
            // out a differing one themselves instead. The refusal calls for the
            // second attempt without a wish; only that way does a second client of
            // the same account get in at all.
            //
            // Only on <conflict/>: every other condition would come back just the
            // same on the second attempt.
            if (Resource is not null && IsConflict(response))
            {

                _logger.LogInformation("The resource '{Resource}' is taken - the server shall hand one out", Resource);

                response = await RequestBindAsync("bind2", null, ct);
                jid      = StreamNegotiation.ReadBoundJid(response);

                if (jid is not null)
                    return jid;

            }

            throw new XMPPProtocolException($"Resource binding refused: {DescribeRejection(response)}");

        }

        /// <summary>
        /// Was the request refused with <c>&lt;conflict/&gt;</c>?
        /// </summary>
        private static bool IsConflict(XElement response)
            => StanzaError.TryParse(response.ToString(), out var error) &&
               error?.Condition == "conflict";

        /// <summary>
        /// Sends a bind request and reads the answer.
        /// </summary>
        /// <param name="resource">The wished-for resource, or null for "you hand one out".</param>
        private async Task<XElement> RequestBindAsync(string id, string? resource, CancellationToken ct)
        {

            var wish = resource is not null
                           ? $"<resource>{XmlEscaping.Escape(resource)}</resource>"
                           : "";

            await SendAsync($"<iq type='set' id='{id}'>" +
                            $"<bind xmlns='{StreamNegotiation.BindNamespace}'>{wish}</bind>" +
                            $"</iq>");

            return await ReceiveElementAsync(ct);

        }

        /// <summary>
        /// Describes a refused request for the error message.
        /// </summary>
        private static string DescribeRejection(XElement response)
            => StanzaError.TryParse(response.ToString(), out var error) && error is not null
                   ? error.ToString()
                   : Shorten(response.ToString(), 200);

        private async Task PerformSessionAsync(CancellationToken ct)
        {

            var response = await SendIqAsync(
                               "sess1",
                               "<iq type='set' id='sess1'>" +
                               $"<session xmlns='{StreamNegotiation.SessionNamespace}'/>" +
                               "</iq>",
                               ct);

            if (response is null)
                _logger.LogWarning("No answer to the session request");

            else if (response.Attr("type") != "result")
                _logger.LogWarning("Session request refused: {Reason}", DescribeRejection(response));

        }

        private async Task EnableCarbonsAsync(CancellationToken ct)
        {

            var response = await SendIqAsync("carbons-enable", CarbonManager.EnableIq(), ct);

            if (response is null)
            {
                _logger.LogWarning("Message carbons: no answer from the server");
                return;
            }

            if (response.Attr("type") == "result")
            {
                Carbons!.SetEnabled(true);
                _logger.LogInformation("Message carbons enabled");
            }
            else
                _logger.LogWarning("Message carbons not available: {Reason}", DescribeRejection(response));

        }
        #region OMEMO (XEP-0384), PEP distribution

        /// <summary>
        /// XEP-0384: Publishes one's own device list.
        /// </summary>
        /// <returns>false when the server has refused it.</returns>
        /// <remarks>
        /// <b>The return value is the point.</b> Up to here this house has sent
        /// PubSub requests off and not looked at what came back (see D38) - for a
        /// subscription that was venial. Here it is not: whoever publishes their
        /// device list and does not learn that it went wrong is unreachable for all
        /// their contacts and notices nothing of it. Everything looks as it always
        /// does, only nobody writes to them encrypted any more.
        /// </remarks>
        public async Task<bool> PublishOmemoDeviceListAsync(OmemoDeviceList   list,
                                                            CancellationToken ct = default)
        {

            var published = await PublishPepAsync(OmemoDeviceList.Node, OmemoDeviceList.ItemId, list.ToXml(), ct);

            // What was just published is what stands there - no notification of
            // one's own needs waiting for. Only on success: a list the server
            // refused is not the list anybody will be served.
            if (published)
                OmemoDeviceLists.Remember(BareJid, list, PepLookup.Published);

            return published;

        }

        /// <summary>
        /// XEP-0384: Publishes one's own bundle under the device identifier.
        /// </summary>
        /// <remarks>
        /// <b>Beside those of the other devices, and that has to be asked for.</b>
        /// A PEP node keeps one entry unless told otherwise. It was not told, so
        /// on Prosody the second device of a person pushed out the bundle of the
        /// first, and nobody could begin a conversation with that one any more. The
        /// server here keeps 256 by itself, which is why no test noticed.
        ///
        /// A node from before refuses the condition and is set up anew (section
        /// 5.3.2). Where the service does neither, the bundle is published as it
        /// used to be: one device that can be reached is better than none.
        /// </remarks>
        public async Task<bool> PublishOmemoBundleAsync(UInt32             deviceId,
                                                        OmemoBundle        bundle,
                                                        CancellationToken  ct = default)
        {

            var itemId   = deviceId.ToString();
            var payload  = bundle.ToXml();
            var answer   = await AskPepAsync(id => OmemoPep.PublishIq(id, OmemoPep.BundlesNode, itemId, payload, keepAll: true), ct);

            if (IsPreconditionNotMet(answer))
            {

                var configured = await AskPepAsync(id => OmemoPep.KeepAllIq(id, OmemoPep.BundlesNode), ct);

                if (configured?.Attr("type") == "result")
                    answer = await AskPepAsync(id => OmemoPep.PublishIq(id, OmemoPep.BundlesNode, itemId, payload, keepAll: true), ct);

            }

            if (answer is null)
            {
                _logger.LogWarning("PEP: no answer to the publishing in {Node}", OmemoPep.BundlesNode);
                return false;
            }

            if (answer.Attr("type") == "result")
                return true;

            _logger.LogWarning("PEP: {Node} does not keep the bundles of all devices, so another device of this " +
                               "account may no longer be reachable: {Reason}",
                               OmemoPep.BundlesNode, DescribeRejection(answer));

            return await PublishPepAsync(OmemoPep.BundlesNode, itemId, payload, ct);

        }

        private async Task<XElement?> AskPepAsync(Func<String, String> request, CancellationToken ct)
        {

            var id = $"pep-{Interlocked.Increment(ref _pepCounter)}";

            return await SendIqAsync(id, request(id), ct);

        }

        /// <summary>
        /// Refused because the node is set up otherwise (XEP-0060, section 7.1.5).
        /// </summary>
        private static Boolean IsPreconditionNotMet(XElement? answer)
            => answer?.Attr("type") == "error" &&
               answer.Descendants().Any(e => e.Name.LocalName     == "precondition-not-met" &&
                                             e.Name.NamespaceName == PubSubBuilder.ErrorNamespace);

        private async Task<bool> PublishPepAsync(string             node,
                                                 string             itemId,
                                                 XElement           payload,
                                                 CancellationToken  ct)
        {

            var id       = $"pep-{Interlocked.Increment(ref _pepCounter)}";
            var response = await SendIqAsync(id, OmemoPep.PublishIq(id, node, itemId, payload), ct);

            if (response is null)
            {
                _logger.LogWarning("PEP: no answer to the publishing in {Node}", node);
                return false;
            }

            if (response.Attr("type") != "result")
            {
                _logger.LogWarning("PEP: {Node} refused: {Reason}", node, DescribeRejection(response));
                return false;
            }

            return true;

        }

        /// <summary>
        /// XEP-0384: Fetches the device list of an account.
        /// </summary>
        /// <returns>
        /// The list, and what the asking produced. <b>A null list is two different
        /// things, and the second value is which of them:</b>
        /// <see cref="PepLookup.Absent"/> is somebody who does not use OMEMO,
        /// <see cref="PepLookup.Unknown"/> is this side not having found out.
        ///
        /// They were one value here, and the sentence that stood in this place said
        /// so - "both are the same thing for whoever wants to write". They are not.
        /// A sender who cannot tell them apart writes in the clear whenever
        /// somebody holds up one stanza, which is the one thing OMEMO is for. See
        /// <see cref="PepLookup"/>.
        /// </returns>
        public async Task<(OmemoDeviceList? List, PepLookup Lookup)> FetchOmemoDeviceListAsync(JID                bareJid,
                                                                                               CancellationToken  ct = default)
        {

            var (content, lookup) = await FetchPepAsync(bareJid, OmemoDeviceList.Node, OmemoDeviceList.ItemId, ct);

            if (content is null)
                return (null, lookup);

            // Something stands in that node and it is not a device list. The node
            // is there, so this is not somebody who does no OMEMO - what it is,
            // nobody here knows, and unknown is the answer that does not become a
            // licence to write in the clear.
            if (!OmemoDeviceList.TryRead(content, out var list))
            {
                _logger.LogWarning("OMEMO: what {Jid} publishes as a device list cannot be read", bareJid);
                return (null, PepLookup.Unknown);
            }

            return (list, PepLookup.Published);

        }

        /// <summary>
        /// XEP-0384: The device list of an account, out of
        /// <see cref="OmemoDeviceLists"/> where it is known and still believed,
        /// and asked for where it is not.
        /// </summary>
        /// <remarks>
        /// <b>This is what encrypting goes through, and
        /// <see cref="FetchOmemoDeviceListAsync"/> is not.</b> The difference is
        /// not caution about one of them: switching OMEMO on reads this account's
        /// own list in order to put this device back into it, and reading a
        /// remembered list there would mean publishing a list that was true a
        /// quarter of an hour ago. Whoever must be current asks; the sending path,
        /// which asked the same server the same question before every single
        /// message, remembers.
        /// </remarks>
        /// <param name="bareJid">The address, bare.</param>
        /// <param name="ct">A cancellation token.</param>
        private async Task<(OmemoDeviceList? List, PepLookup Lookup)> KnownOmemoDeviceListAsync(JID                bareJid,
                                                                                                CancellationToken  ct = default)
        {

            var remembered = OmemoDeviceLists.Get(bareJid);

            if (remembered is not null)
                return remembered.Value;

            var answer = await FetchOmemoDeviceListAsync(bareJid, ct);

            OmemoDeviceLists.Remember(bareJid, answer.List, answer.Lookup);

            return answer;

        }

        /// <summary>
        /// XEP-0384: Asks for a device list before anybody needs it, so that the
        /// first encrypted message to this address does not wait for the answer.
        /// </summary>
        /// <remarks>
        /// For the moment a conversation is opened. The asking costs one IQ and
        /// the waiting costs up to the IQ timeout, and the difference between the
        /// two is only where it happens: in the background, or in front of
        /// somebody who has pressed send.
        ///
        /// A failure is none: this is a head start, and what it does not manage is
        /// asked for again at the send.
        /// </remarks>
        /// <param name="bareJid">The address, bare.</param>
        /// <param name="ct">A cancellation token.</param>
        public async Task WarmOmemoDeviceListAsync(JID                bareJid,
                                                   CancellationToken  ct = default)
        {

            try
            {

                await KnownOmemoDeviceListAsync(bareJid, ct);

                if (LegacyOmemo is not null)
                    await KnownLegacyOmemoDeviceListAsync(bareJid, ct);

            }
            catch (Exception e)
            {
                _logger.LogDebug("OMEMO: the device list of {Jid} could not be fetched in advance: {Reason}",
                                 bareJid, e.Message);
            }

        }

        /// <summary>
        /// XEP-0384: Fetches the bundle of a particular device.
        /// </summary>
        /// <remarks>
        /// <b>The signature is checked here and not only at the caller.</b> A bundle
        /// comes from the server of the peer - that is, from the party OMEMO
        /// protects against. Passing an unchecked bundle on would mean leaving the
        /// check to whoever is most likely to forget it.
        ///
        /// <b>A bundle that is there and is refused here is not an absent one.</b>
        /// Both come back null and the second value keeps them apart: a bundle that
        /// cannot be read, or that does not verify, has said nothing at all about
        /// whether its owner does OMEMO - and a caller that read it as "nothing
        /// there" would answer a forged bundle by writing in the clear.
        /// </remarks>
        public async Task<(OmemoBundle? Bundle, PepLookup Lookup)> FetchOmemoBundleAsync(JID                bareJid,
                                                                                         UInt32             deviceId,
                                                                                         CancellationToken  ct = default)
        {

            var (content, lookup) = await FetchPepAsync(bareJid, OmemoPep.BundlesNode, deviceId.ToString(), ct);

            if (content is null)
                return (null, lookup);

            if (!OmemoPep.TryReadBundle(content, out var bundle))
                return (null, PepLookup.Unknown);

            if (!bundle!.SignatureIsValid())
            {
                _logger.LogWarning("OMEMO: The bundle of {Jid}/{Device} is not validly signed",
                                   bareJid, deviceId);
                return (null, PepLookup.Unknown);
            }

            return (bundle, PepLookup.Published);

        }

        /// <summary>
        /// Fetches the newest item of a PEP node, whatever it is called.
        /// </summary>
        /// <remarks>
        /// For the nodes whose item id is not known beforehand. XEP-0084's metadata
        /// node is one: its item is named after the picture, so asking for it by
        /// name would mean knowing the answer before asking.
        /// </remarks>
        private async Task<XElement?> FetchPepLatestAsync(JID                bareJid,
                                                          String             node,
                                                          CancellationToken  ct)
        {

            var id       = $"pep-{Interlocked.Increment(ref _pepCounter)}";
            var response = await SendIqAsync(id, OmemoPep.FetchIq(id, bareJid.ToString(), node), ct,
                                             expectedFrom: bareJid);

            if (response is null || response.Attr("type") != "result")
                return null;

            return response.Child(OmemoPep.PubSubNamespace, "pubsub")
                          ?.Child(OmemoPep.PubSubNamespace, "items")
                          ?.Elements().LastOrDefault(e => e.Name.LocalName == "item")
                          ?.Elements().FirstOrDefault();

        }

        /// <summary>
        /// Fetches one item of a PEP node by name.
        /// </summary>
        /// <returns>
        /// The content of the item, and what the asking produced. <b>Nothing there
        /// and nothing came back are different values</b>, and every caller that
        /// draws a conclusion from a missing item has to see which of the two it
        /// has - see <see cref="PepLookup"/>.
        /// </returns>
        private async Task<(XElement? Content, PepLookup Lookup)> FetchPepAsync(JID                bareJid,
                                                                                string             node,
                                                                                string?            itemId,
                                                                                CancellationToken  ct)
        {

            var id       = $"pep-{Interlocked.Increment(ref _pepCounter)}";
            var response = await SendIqAsync(id, OmemoPep.FetchIq(id, bareJid.ToString(), node, itemId), ct,
                                             expectedFrom: bareJid);

            var lookup   = PepAnswer.WhatItSays(response);

            if (lookup != PepLookup.Published)
                return (null, lookup);

            var content  = response!.Child(OmemoPep.PubSubNamespace, "pubsub")
                                   ?.Child(OmemoPep.PubSubNamespace, "items")
                                   ?.Elements().LastOrDefault(e => e.Name.LocalName == "item")
                                   ?.Elements().FirstOrDefault();

            // A result with nothing in it is an answer all the same: the node holds
            // no such item. Absent and not Unknown - the server spoke.
            return content is not null
                       ? (content, PepLookup.Published)
                       : (null,    PepLookup.Absent);

        }

        /// <summary>
        /// Someone else's device list has arrived - through PEP, without anyone
        /// having asked.
        /// </summary>
        public event OnXMPPConnectionOmemoDeviceListChangedDelegate? OnOmemoDeviceListChanged;

        /// <summary>
        /// The same for the older version of OMEMO, while that is spoken here - see
        /// <see cref="LegacyOmemo"/>.
        /// </summary>
        /// <remarks>
        /// An event of its own, because the two lists are two answers: a device in
        /// this one can be written to only where the older version is on.
        /// </remarks>
        public event OnXMPPConnectionOmemoDeviceListChangedDelegate? OnLegacyOmemoDeviceListChanged;

        /// <summary>
        /// One's own device identifier, as soon as it is settled - on it hangs the
        /// re-entry per section 5.2.
        /// </summary>
        public UInt32? OmemoDeviceId { get; set; }

        /// <summary>
        /// What is known about whose devices: filled by the asking below, by the
        /// notifications of <see cref="ProcessPepEventAsync"/>, and by this
        /// account's own publishing.
        /// </summary>
        /// <remarks>
        /// Public so that it can be emptied or warmed from outside - an
        /// application that knows a conversation has just been opened knows a
        /// second before this layer does. See <see cref="OmemoDeviceLists"/> for
        /// how long which answer is believed.
        /// </remarks>
        public OmemoDeviceLists OmemoDeviceLists { get; } = new();

        /// <summary>
        /// XEP-0384: does this device's identifier stand in the account's own
        /// device list - that is, can anybody encrypt to it?
        /// </summary>
        /// <remarks>
        /// <b>Switched on and announced are two different things</b>, and only the
        /// first used to be visible from outside. OMEMO can be on - key material in
        /// hand, outgoing messages encrypted - while this device stands in nobody's
        /// list, and then everyone who writes here first writes in the clear,
        /// because a contact encrypts to the devices they can see. That is what a
        /// publication which did not get through leaves behind.
        ///
        /// <b>So this is what a caller gates a retry on</b>, and not "is the
        /// manager there". Whoever gated on the manager tried exactly once and
        /// never again, which for the state above means a whole run of the program
        /// in which nobody can write to this device encrypted and nothing says so.
        /// False until the list and the bundle are both out; see
        /// <see cref="EnableOmemoAsync"/>, which may be called again.
        /// </remarks>
        public Boolean OmemoAnnounced { get; private set; }

        /// <summary>
        /// Processes a PEP notification (XEP-0163).
        /// </summary>
        /// <remarks>
        /// <b>The re-entry is a MUST of the specification</b>, and the reason is
        /// unpleasant: another device of the same person - or a tidying server - can
        /// rewrite the list and forget this device while doing so. From then on
        /// nobody writes to this device encrypted any more, and it notices nothing
        /// of it, because nothing is missing for it: it keeps getting everything
        /// that comes unencrypted.
        ///
        /// Added to, not replaced: whoever published a list here with only their own
        /// device turned the re-entry into a displacement of all other devices.
        /// </remarks>
        internal async Task ProcessPepEventAsync(XElement stanza, string from)
        {

            var items = stanza.Child("http://jabber.org/protocol/pubsub#event", "event")
                             ?.Child("http://jabber.org/protocol/pubsub#event", "items");

            // XEP-0084: somebody's picture changed. The metadata node is the one
            // that gets pushed - a few bytes saying what the picture is - and the
            // picture itself is fetched by id, by whoever does not have it. That
            // split is the whole design: three hundred contacts and a new
            // photograph is three hundred short notices, not three hundred
            // photographs.
            if (items?.Attr("node") == UserAvatar.MetadataNode)
            {
                await ProcessAvatarEventAsync(items, from);
                return;
            }

            if (items?.Attr("node") == LegacyOmemoPep.DevicesNode)
            {
                await ProcessLegacyOmemoDevicesAsync(items, JID.Parse(JID.BareTextOf(from)));
                return;
            }

            if (items?.Attr("node") != OmemoDeviceList.Node)
                return;

            var payload = items.Elements().FirstOrDefault(e => e.Name.LocalName == "item")
                              ?.Elements().FirstOrDefault();

            if (payload is null || !OmemoDeviceList.TryRead(payload, out var list) || list is null)
                return;

            // The reason a remembered list may be believed at all: this is the
            // publisher saying what is true now, unasked, and it resets the span
            // for which the answer holds. Somebody who switches OMEMO on is
            // written to encrypted from here on rather than from whenever the
            // remembered "publishes nothing" would have run out.
            OmemoDeviceLists.Remember(JID.Parse(JID.BareTextOf(from)), list, PepLookup.Published);

            await OnOmemoDeviceListChanged.InvokeAllAsync(handler => handler(Timestamp.Now, this, JID.Parse(JID.BareTextOf(from)), list, ConnectionToken), _logger);

            if (OmemoDeviceId is not UInt32 own ||
                JID.BareTextOf(from) != BareJid.ToString() ||
                list.Contains(own))
                return;

            _logger.LogWarning("OMEMO: One's own device {Device} is missing from the device list - entering it again",
                               own);

            await PublishOmemoDeviceListAsync(list.With(new OmemoDevice(own)));

        }

        #region XEP-0084: avatars

        /// <summary>
        /// XEP-0084: somebody's picture changed - or was taken down.
        /// </summary>
        /// <remarks>
        /// <b>The picture is not here.</b> What arrives is what was announced, and
        /// fetching the bytes is a second round trip that only makes sense for a
        /// client that does not already have this id - which is what the id is for.
        /// An empty list means the avatar was removed, which is a different thing
        /// from never having heard of one.
        /// </remarks>
        public event OnXMPPConnectionAvatarChangedDelegate? OnAvatarChanged;

        /// <summary>
        /// XEP-0084: a metadata item arrived through PEP.
        /// </summary>
        private async Task ProcessAvatarEventAsync(XElement items, String from)
        {

            var payload = items.Elements().FirstOrDefault(e => e.Name.LocalName == "item")
                              ?.Elements().FirstOrDefault();

            if (payload is null)
                return;

            // Three cases and not two, and this used to have two.
            //
            // An empty <metadata/> means the picture was taken down and has to
            // travel as something: a node left alone goes on announcing the old
            // picture, so removal cannot arrive as silence. An item with entries
            // means a new picture. And an item that is neither - a payload from
            // some other namespace, or a <metadata/> whose entries are all
            // unreadable - means nothing is known, and the right answer is to
            // leave whatever is on the screen alone.
            //
            // The first version of this said exactly that in a comment and did not
            // do it: both branches ended at an empty list, so an unreadable item
            // arrived as "this person has no picture". A mutation that removed the
            // distinction survived the whole suite, which is how it came out - the
            // distinction was not there to remove.
            var removed = UserAvatar.IsNoAvatar(payload);
            var infos   = removed ? [] : UserAvatar.InfosIn(payload);

            if (!removed && infos.Count == 0)
            {
                _logger.LogDebug("XEP-0084: an announcement from {From} that says nothing", from);
                return;
            }

            await OnAvatarChanged.InvokeAllAsync(
                      handler => handler(Timestamp.Now, this,
                                         JID.Parse(JID.BareTextOf(from)), infos, ConnectionToken),
                      _logger);

        }

        /// <summary>
        /// XEP-0084: publishes a picture - the data first, then what it is.
        /// </summary>
        /// <param name="image">The image.</param>
        /// <param name="type">Its media type.</param>
        /// <remarks>
        /// <b>The order is not a detail.</b> The metadata is what everybody
        /// subscribed is told, and the first thing a client does on being told is
        /// fetch the data by id. Publishing the metadata first means every
        /// subscriber asks for a picture that is not there yet - and a client that
        /// caches the miss shows nothing until the next change.
        ///
        /// Both have to succeed. A data item without metadata is a picture nobody
        /// is told about, which is only wasted space; metadata without data is the
        /// case above, so the metadata is not sent when the data did not go.
        /// </remarks>
        public async Task<AvatarInfo?> PublishAvatarAsync(Byte[]             image,
                                                          String             type,
                                                          Int32?             width   = null,
                                                          Int32?             height  = null,
                                                          CancellationToken  ct      = default)
        {

            var info = UserAvatar.Describe(image, type, width, height);

            if (!await PublishPepAsync(UserAvatar.DataNode, info.Id, UserAvatar.DataItem(image), ct))
            {
                _logger.LogWarning("XEP-0084: the picture itself could not be published; " +
                                   "the announcement is left unsent");
                return null;
            }

            return await PublishPepAsync(UserAvatar.MetadataNode, info.Id,
                                         UserAvatar.MetadataItem(info), ct)
                       ? info
                       : null;

        }

        /// <summary>
        /// XEP-0084, section 4: takes the picture down.
        /// </summary>
        /// <remarks>
        /// An empty <c>&lt;metadata/&gt;</c>, and the data node is left alone -
        /// which is what the specification asks for. Retracting the data as well
        /// would be tidier and would break every client that is still showing the
        /// old picture from its cache while it works out what happened.
        /// </remarks>
        public Task<Boolean> RemoveAvatarAsync(CancellationToken ct = default)

            => PublishPepAsync(UserAvatar.MetadataNode, "remove", UserAvatar.NoAvatarItem(), ct);

        /// <summary>
        /// XEP-0084: fetches what somebody says their picture is.
        /// </summary>
        /// <remarks>
        /// An empty list is an answer - that person has no avatar - and null is
        /// not: null says the question could not be asked. A caller deciding
        /// whether to show a placeholder or to try again needs the difference.
        /// </remarks>
        public async Task<IReadOnlyList<AvatarInfo>?> FetchAvatarInfoAsync(JID                bareJid,
                                                                           CancellationToken  ct = default)
        {

            var content = await FetchPepLatestAsync(bareJid, UserAvatar.MetadataNode, ct);

            if (content is null)
                return null;

            return UserAvatar.IsNoAvatar(content)
                       ? []
                       : UserAvatar.InfosIn(content);

        }

        /// <summary>
        /// XEP-0084: fetches the picture itself.
        /// </summary>
        /// <remarks>
        /// <b>The bytes are checked against the id they were fetched under</b>, and
        /// come back null when they do not hash to it. Not because that makes the
        /// picture trustworthy - the publisher controls both nodes - but because the
        /// id is what everything downstream caches by: bytes filed under an id they
        /// do not hash to would be shown for every later avatar that really has it.
        /// </remarks>
        public async Task<Avatar?> FetchAvatarAsync(JID                bareJid,
                                                    AvatarInfo         info,
                                                    CancellationToken  ct = default)
        {

            // The lookup is discarded here and nowhere else: a picture that is not
            // there and a picture nobody answered about are the same thing for
            // whoever wants to show one. For key material they are not.
            var (content, _) = await FetchPepAsync(bareJid, UserAvatar.DataNode, info.Id, ct);

            if (content is null)
                return null;

            var image = UserAvatar.DataIn(content, info);

            if (image is null)
            {
                _logger.LogWarning("XEP-0084: the picture {Id} of {Jid} is not the one that was announced",
                                   info.Id, bareJid);
                return null;
            }

            return new Avatar(info, image);

        }

        #endregion

        /// <summary>
        /// XEP-0384: the OMEMO manager, as soon as it is switched on.
        /// </summary>
        public OmemoManager? Omemo { get; private set; }

        /// <summary>
        /// A message that arrived encrypted - already decrypted.
        /// </summary>
        public event OnXMPPConnectionEncryptedMessageDelegate? OnEncryptedMessage;

        /// <summary>
        /// XEP-0384 with XEP-0359: one of our own encrypted lines came back from a
        /// room, and the room gave it a name.
        /// </summary>
        /// <remarks>
        /// <b>The one thing worth having from a reflection that cannot be
        /// read.</b> An OMEMO element carries no key for the device that made it,
        /// so one's own encrypted line comes back unreadable and is dropped (see
        /// <see cref="OmemoRooms.IsOwnReflection"/>). But the name the room gave
        /// it stands outside the encryption, and it is the name an answer
        /// (XEP-0461) and a retraction (XEP-0424) have to use in a room. Dropped
        /// with the rest, it left every encrypted line one wrote in a room one
        /// that could be neither answered nor taken back.
        /// </remarks>
        public event OnXMPPConnectionOwnRoomLineNamedDelegate? OnOwnRoomLineNamed;

        /// <summary>
        /// XEP-0384: a known device reports with a different identity key - and its
        /// message was refused.
        /// </summary>
        /// <remarks>
        /// Declared here and not only on the manager, because the manager exists
        /// only while OMEMO is switched on, and a listener that had to subscribe
        /// after every EnableOmemoAsync would sooner or later miss one.
        /// </remarks>
        public event OnXMPPConnectionOmemoIdentityChangedDelegate? OnOmemoIdentityChanged;

        /// <summary>
        /// XEP-0384: Switches OMEMO on - key material from the store, device list
        /// and bundle published.
        /// </summary>
        /// <remarks>
        /// <b>The device list is added to and not replaced.</b> Whoever rewrote it
        /// would thereby displace every other device of the same person - and those
        /// would get nothing any more from then on, without anyone noticing.
        ///
        /// <b>Call it again after an announcement that did not get through</b>, and
        /// only the announcing is repeated: the key material in hand is kept, the
        /// store handed in is not read a second time - so a retry cannot change
        /// this account's fingerprint by accident, and the handlers below are not
        /// wired twice. What says whether a retry is wanted is
        /// <see cref="OmemoAnnounced"/> rather than whether this returned true
        /// once, because the two came apart as soon as publishing became a thing
        /// that can fail by itself.
        /// </remarks>
        public Task<bool> EnableOmemoAsync(IOmemoStore store, CancellationToken ct = default)
            => EnableOmemoAsync(store, legacy: false, ct);

        /// <summary>
        /// XEP-0384: switches OMEMO on, and the older version with it if that is
        /// asked for - see <see cref="LegacyOmemo"/>.
        /// </summary>
        /// <returns>
        /// Whether the newer version was announced. For the older one ask
        /// <see cref="LegacyOmemoAnnounced"/>: when that one fails, nothing about the
        /// newer one is worse for it.
        /// </returns>
        public async Task<bool> EnableOmemoAsync(IOmemoStore        store,
                                                 Boolean            legacy,
                                                 CancellationToken  ct = default)
        {

            UseOmemo(store, legacy);

            // Which device lists the server pushes here it reads from the presence
            // (XEP-0163 with XEP-0115), and the last one did not ask for these yet.
            if (LegacyOmemo is not null && !_lastPresence.AskedForLegacyOmemo)
                await SendPresenceAsync(_lastPresence.Show, _lastPresence.Status);

            var announced = await AnnounceOmemoDeviceAsync(ct);

            if (LegacyOmemo is not null)
                await AnnounceLegacyOmemoDeviceAsync(ct);

            return announced;

        }

        /// <summary>
        /// XEP-0384: takes the key material in hand, without telling anybody -
        /// from here on encrypted messages are read.
        /// </summary>
        /// <remarks>
        /// <b>To be called before <see cref="ConnectAsync"/></b> by whoever has a
        /// store from an earlier run. What the server put aside in the meantime is
        /// delivered on the first presence, and that is before the connection
        /// counts as connected. <see cref="EnableOmemoAsync"/> needs a connection
        /// and therefore comes too late for exactly those messages: nobody can
        /// read them when they arrive, and they arrive only once.
        ///
        /// It does not replace <see cref="EnableOmemoAsync"/>, which has to follow
        /// once connected: a device nobody has heard of is written to by nobody.
        ///
        /// Called a second time it does nothing - the keys in hand are kept.
        /// </remarks>
        /// <param name="store">Where keys and sessions are kept.</param>
        /// <param name="legacy">
        /// Whether the older version is spoken as well - see <see cref="LegacyOmemo"/>.
        /// </param>
        /// <exception cref="ArgumentException">
        /// When the older version is asked for and the store has no place for it.
        /// </exception>
        public void UseOmemo(IOmemoStore store, Boolean legacy = false)
        {

            if (legacy && store.Legacy is null)
                throw new ArgumentException("This storage has no place for the older version of OMEMO.", nameof(store));

            if (Omemo is null)
            {

                // Not on anybody's token: what is asked for here is asked for later,
                // on account of a message, and has nothing to do with the
                // switching-on.
                Omemo = new OmemoManager(store,
                                         BareJid,
                                         jid => KnownOmemoDeviceListAsync(jid, CancellationToken.None),
                                         (jid, device) => FetchOmemoBundleAsync(jid, device, CancellationToken.None),
                                         _logger);

                Listen(Omemo);

                OmemoDeviceId = Omemo.Identity.DeviceId;

            }

            if (legacy && LegacyOmemo is null)
            {

                LegacyOmemo = new OmemoManager(store.Legacy!,
                                               BareJid,
                                               jid => KnownLegacyOmemoDeviceListAsync(jid, CancellationToken.None),
                                               (jid, device) => FetchLegacyOmemoBundleAsync(jid, device, CancellationToken.None),
                                               _logger,
                                               OmemoProtocol.Legacy,
                                               Omemo);

                Listen(LegacyOmemo);
                AnnounceInterestInLegacyOmemo();

            }

        }

        /// <summary>
        /// What an OMEMO manager wants sent, published or told.
        /// </summary>
        private void Listen(OmemoManager manager)
        {

            // A prekey used up by an incoming key exchange has been replaced, and
            // what is published has to say so. Without this the bundle in the PEP
            // node kept advertising spent keys: the next stranger takes one out of
            // it, X3DH finds it gone, and their first message is unreadable.
            //
            // Not awaited, and it must not be - the event is raised in the middle
            // of decrypting a message, and this is a round trip to the server. What
            // goes wrong is logged and nothing more: the message that has just been
            // read is not the place to report a failed publication, and the next
            // exchange raises it again anyway.
            //
            // Deliberately not on the token of this call. Switching OMEMO on is one
            // operation; publishing the refilled bundle happens hours later, set
            // off by somebody else's first message, and is over as soon as it is
            // done. Hanging it on the token that belongs to the switching-on would
            // mean a caller who scopes that token stops the refills without ever
            // being told - and this is the one failure that has no symptom on this
            // side. A lost connection needs no token here: the send throws or the
            // IQ times out, and both land in the catch below.
            manager.OnBundleChanged += (timestamp, sender, cancellationToken) =>
            {

                _ = Task.Run(async () =>
                {

                    try
                    {

                        if (!await PublishOwnOmemoBundleAsync(manager, CancellationToken.None))
                            _logger.LogWarning("OMEMO: the refilled bundle was not accepted by the server");

                    }
                    catch (Exception e)
                    {
                        _logger.LogWarning("OMEMO: the refilled bundle could not be published: {Reason}", e.Message);
                    }

                });

                return Task.CompletedTask;

            };

            // The answer to a key exchange, or a heartbeat. Off this path and logged
            // when it fails, both as above: the message that has just been read does
            // not wait for it, and a lost one is made up for by the next thing
            // somebody writes.
            manager.OnEmptyMessage += (timestamp, sender, to, message, cancellationToken) =>
            {

                _ = Task.Run(async () =>
                {

                    try
                    {
                        await SendEmptyOmemoMessageAsync(to, manager.Protocol, message);
                    }
                    catch (Exception e)
                    {
                        _logger.LogWarning("OMEMO: the empty message to {Jid} could not be sent: {Reason}", to, e.Message);
                    }

                });

                return Task.CompletedTask;

            };

            // Straight on outwards. Nothing is decided here and nothing may be:
            // the two explanations for a changed key cannot be told apart by a
            // program, and this layer has no human being to ask.
            manager.OnIdentityChanged += (timestamp, sender, change, cancellationToken)
                => OnOmemoIdentityChanged.InvokeAllAsync(
                       handler => handler(timestamp, this, change, cancellationToken),
                       _logger);

        }

        /// <summary>
        /// XEP-0384, section 6: sends a message that carries nothing but the ratchet.
        /// </summary>
        /// <remarks>
        /// <b>Not by way of the ordinary message</b>, which asks for a receipt and a
        /// marker and says that somebody is there. Nobody has written this one, so
        /// there is nothing to confirm and nobody present.
        ///
        /// To the bare address, because an OMEMO device is not a resource and nothing
        /// says which one it is. With a <c>&lt;store/&gt;</c> hint (XEP-0334): the
        /// device may be away by now, and from the outside this looks like a message
        /// not worth keeping.
        /// </remarks>
        private Task SendEmptyOmemoMessageAsync(JID to, OmemoProtocol protocol, OmemoEncryptedElement message)

            => SendAsync($"<message to='{XmlEscaping.Escape(to.Bare.ToString())}' type='chat' id='{GenerateMessageId()}'>" +
                         protocol.ToXml(message).ToString(SaveOptions.DisableFormatting) +
                         "<store xmlns='urn:xmpp:hints'/></message>");

        private readonly SemaphoreSlim _publishingOmemoBundle = new(1, 1);

        /// <summary>
        /// XEP-0384: publishes this device's bundle as it is now.
        /// </summary>
        /// <remarks>
        /// One at a time, and the bundle is taken only once it is one's turn. The
        /// announcement and the refill after a spent prekey can meet - they do when
        /// a first message was waiting on the server - and the older of the two
        /// arriving last would leave the spent key on offer.
        /// </remarks>
        private async Task<Boolean> PublishOwnOmemoBundleAsync(OmemoManager manager, CancellationToken ct)
        {

            await _publishingOmemoBundle.WaitAsync(ct);

            try
            {
                return ReferenceEquals(manager, LegacyOmemo)
                           ? await PublishOpenPepAsync(LegacyOmemoPep.BundleNode(manager.Identity.DeviceId),
                                                       LegacyOmemoPep.ItemId,
                                                       LegacyOmemoPep.ToXml(manager.Identity.Bundle()),
                                                       ct)
                           : await PublishOmemoBundleAsync(manager.Identity.DeviceId, manager.Identity.Bundle(), ct);
            }
            finally
            {
                _publishingOmemoBundle.Release();
            }

        }

        /// <summary>
        /// XEP-0384: puts this device into the account's own device list and
        /// publishes its bundle.
        /// </summary>
        /// <remarks>
        /// <b>Apart from the switching on because it can fail on its own</b>, and
        /// then it is the only part worth doing again: the keys are in hand, what
        /// is missing is that anybody knows about them. <see cref="OmemoAnnounced"/>
        /// is what it leaves behind, and nothing but both publications getting
        /// through sets it.
        ///
        /// <b>The list is added to and not replaced</b>, for the reason
        /// <see cref="EnableOmemoAsync"/> gives - and added to what came back,
        /// which is where the next paragraph comes in.
        /// </remarks>
        private async Task<Boolean> AnnounceOmemoDeviceAsync(CancellationToken ct)
        {

            var (existing, lookup) = await FetchOmemoDeviceListAsync(BareJid, ct);

            // "Nothing came back" is not "there is no list", and here the
            // difference decides whether this account's other devices survive the
            // next line. Taken for an empty list, what gets published is this
            // device alone - which is precisely the harm the remark above warns
            // about, brought about by nothing worse than a server that was slow.
            // The other devices go on running and simply stop being encrypted to,
            // and that is the one failure with no symptom on this side.
            //
            // Nothing is published then, and OMEMO stays on with it: the keys are
            // good, what is written from here goes out encrypted as before, and the
            // only thing missing is the announcement - which is what the caller is
            // told, and what it may ask for again.
            if (existing is null && lookup == PepLookup.Unknown)
            {

                _logger.LogWarning("OMEMO: no answer about this account's own device list; this device " +
                                   "stays unannounced rather than publishing a list that would displace " +
                                   "the account's other devices");

                return false;

            }

            var extended = (existing ?? new OmemoDeviceList([])).With(new OmemoDevice(Omemo!.Identity.DeviceId));

            if (!await PublishOmemoDeviceListAsync(extended, ct))
                return false;

            if (!await PublishOwnOmemoBundleAsync(Omemo, ct))
                return false;

            OmemoAnnounced = true;

            return true;

        }

        #region The older OMEMO (eu.siacs.conversations.axolotl)

        /// <summary>
        /// The same device in the older version of OMEMO, or null when it is not
        /// spoken.
        /// </summary>
        /// <remarks>
        /// <b>Off unless asked for.</b> Conversations, Gajim and Dino speak nothing
        /// else, so without it a contact using one of them is written to in the
        /// clear. But it protects less: only the text is encrypted, and what a
        /// message answers or corrects can be read on the way.
        ///
        /// A device that can read the newer version is never written to in this one.
        /// It is for one-to-one chats; in a room only the newer version is used.
        /// </remarks>
        public OmemoManager? LegacyOmemo { get; private set; }

        /// <summary>
        /// The same as <see cref="OmemoDeviceLists"/>, for the older version.
        /// </summary>
        public OmemoDeviceLists LegacyOmemoDeviceLists { get; } = new();

        /// <summary>
        /// Does this device stand in the account's own device list of the older
        /// version? See <see cref="OmemoAnnounced"/>.
        /// </summary>
        public Boolean LegacyOmemoAnnounced { get; private set; }

        /// <summary>
        /// Somebody else's server pushes their device list only to whoever has said
        /// that they want it.
        /// </summary>
        private void AnnounceInterestInLegacyOmemo()
        {

            if (LegacyOmemo is not null && Disco?.LocalFeatures.Contains(LegacyOmemoInterest) == false)
                Disco.LocalFeatures.Add(LegacyOmemoInterest);

        }

        private const String LegacyOmemoInterest = LegacyOmemoPep.DevicesNode + "+notify";

        /// <summary>
        /// The presence sent last, so that it can be sent again with other features
        /// and say the same about the human being.
        /// </summary>
        private (String? Show, String? Status, Boolean AskedForLegacyOmemo) _lastPresence;

        /// <summary>
        /// Publishes to a node everybody may read, and opens it when it was there
        /// before and was not open.
        /// </summary>
        private async Task<Boolean> PublishOpenPepAsync(String             node,
                                                        String             itemId,
                                                        XElement           payload,
                                                        CancellationToken  ct)
        {

            var answer = await AskPepAsync(id => OmemoPep.PublishIq(id, node, itemId, payload), ct);

            if (IsPreconditionNotMet(answer))
            {

                var opened = await AskPepAsync(id => OmemoPep.OpenIq(id, node), ct);

                if (opened?.Attr("type") == "result")
                    answer = await AskPepAsync(id => OmemoPep.PublishIq(id, node, itemId, payload), ct);

            }

            if (answer?.Attr("type") == "result")
                return true;

            _logger.LogWarning("PEP: {Node} was not published: {Reason}",
                               node, answer is null ? "no answer" : DescribeRejection(answer));

            return false;

        }

        /// <summary>
        /// Somebody's device list of the older version.
        /// </summary>
        /// <returns>See <see cref="FetchOmemoDeviceListAsync"/>.</returns>
        public async Task<(OmemoDeviceList? List, PepLookup Lookup)> FetchLegacyOmemoDeviceListAsync(JID                bareJid,
                                                                                                     CancellationToken  ct = default)
        {

            var (content, lookup) = await FetchPepAsync(bareJid, LegacyOmemoPep.DevicesNode, null, ct);

            if (content is null)
                return (null, lookup);

            if (LegacyOmemoPep.TryReadDeviceList(content, out var list))
                return (list, PepLookup.Published);

            _logger.LogWarning("OMEMO: what {Jid} publishes as a device list of the older version cannot be read", bareJid);

            return (null, PepLookup.Unknown);

        }

        private async Task<(OmemoDeviceList? List, PepLookup Lookup)> KnownLegacyOmemoDeviceListAsync(JID                bareJid,
                                                                                                      CancellationToken  ct)
        {

            if (LegacyOmemoDeviceLists.Get(bareJid) is { } remembered)
                return remembered;

            var answer = await FetchLegacyOmemoDeviceListAsync(bareJid, ct);

            LegacyOmemoDeviceLists.Remember(bareJid, answer.List, answer.Lookup);

            return answer;

        }

        /// <summary>
        /// The bundle of a device in the older version, its signature checked.
        /// </summary>
        /// <returns>See <see cref="FetchOmemoBundleAsync"/>.</returns>
        public async Task<(OmemoBundle? Bundle, PepLookup Lookup)> FetchLegacyOmemoBundleAsync(JID                bareJid,
                                                                                               UInt32             deviceId,
                                                                                               CancellationToken  ct = default)
        {

            var (content, lookup) = await FetchPepAsync(bareJid, LegacyOmemoPep.BundleNode(deviceId), null, ct);

            if (content is null)
                return (null, lookup);

            if (!LegacyOmemoPep.TryReadBundle(content, out var bundle))
                return (null, PepLookup.Unknown);

            if (!OmemoProtocol.Legacy.SignatureIsValid(bundle!))
            {
                _logger.LogWarning("OMEMO: The bundle of {Jid}/{Device} in the older version is not validly signed",
                                   bareJid, deviceId);
                return (null, PepLookup.Unknown);
            }

            return (bundle, PepLookup.Published);

        }

        private async Task<Boolean> PublishLegacyOmemoDeviceListAsync(OmemoDeviceList list, CancellationToken ct)
        {

            if (!await PublishOpenPepAsync(LegacyOmemoPep.DevicesNode, LegacyOmemoPep.ItemId, LegacyOmemoPep.ToXml(list), ct))
                return false;

            LegacyOmemoDeviceLists.Remember(BareJid, list, PepLookup.Published);

            return true;

        }

        /// <summary>
        /// Enters this device into the list and publishes its keys. An unanswered
        /// question about the list publishes nothing, for the reason given at
        /// <see cref="AnnounceOmemoDeviceAsync"/>.
        /// </summary>
        /// <remarks>
        /// The keys first: from the moment the device stands in the list somebody may
        /// want to write to it.
        /// </remarks>
        private async Task<Boolean> AnnounceLegacyOmemoDeviceAsync(CancellationToken ct)
        {

            var (existing, lookup) = await FetchLegacyOmemoDeviceListAsync(BareJid, ct);

            if (existing is null && lookup == PepLookup.Unknown)
            {
                _logger.LogWarning("OMEMO: no answer about this account's own device list of the older version; " +
                                   "this device stays unannounced in it");
                return false;
            }

            LegacyOmemoAnnounced = await PublishOwnOmemoBundleAsync(LegacyOmemo!, ct) &&
                                   await PublishLegacyOmemoDeviceListAsync(
                                             (existing ?? new OmemoDeviceList([])).With(new OmemoDevice(LegacyOmemo!.Identity.DeviceId)),
                                             ct);

            return LegacyOmemoAnnounced;

        }

        /// <summary>
        /// Takes this device out of the device list of the older version.
        /// </summary>
        /// <returns>
        /// Whether it stands in there no longer. False when the server did not say
        /// or refused - then ask again.
        /// </returns>
        /// <remarks>
        /// <b>To be called once the older version is switched off again.</b> As long
        /// as the device stands in the list, others encrypt to it, and nobody here
        /// can read what they write.
        /// </remarks>
        /// <exception cref="InvalidOperationException">
        /// While the older version is spoken, or without OMEMO at all.
        /// </exception>
        public async Task<Boolean> WithdrawLegacyOmemoDeviceAsync(CancellationToken ct = default)
        {

            if (LegacyOmemo is not null || Omemo is null)
                throw new InvalidOperationException("The device is taken out of the list only where OMEMO is on and its older version is not.");

            var (existing, lookup) = await FetchLegacyOmemoDeviceListAsync(BareJid, ct);

            if (existing is null)
                return lookup == PepLookup.Absent;

            var own = Omemo.Identity.DeviceId;

            return !existing.Contains(own) ||
                   await PublishLegacyOmemoDeviceListAsync(
                             new OmemoDeviceList([.. existing.Devices.Where(device => device.Id != own)]),
                             ct);

        }

        /// <summary>
        /// A device list of the older version was pushed: it is remembered, and this
        /// device entered again when another one of this account forgot it.
        /// </summary>
        private async Task ProcessLegacyOmemoDevicesAsync(XElement items, JID from)
        {

            var payload = items.Elements().LastOrDefault(e => e.Name.LocalName == "item")?.Elements().FirstOrDefault();

            if (LegacyOmemo is null ||
                payload is null     ||
                !LegacyOmemoPep.TryReadDeviceList(payload, out var list))
                return;

            LegacyOmemoDeviceLists.Remember(from, list, PepLookup.Published);

            await OnLegacyOmemoDeviceListChanged.InvokeAllAsync(handler => handler(Timestamp.Now, this, from, list!, ConnectionToken), _logger);

            var own = LegacyOmemo.Identity.DeviceId;

            if (from == BareJid && LegacyOmemoAnnounced && !list!.Contains(own))
            {

                _logger.LogWarning("OMEMO: One's own device {Device} is missing from the device list of the older " +
                                   "version - entering it again", own);

                await PublishLegacyOmemoDeviceListAsync(list.With(new OmemoDevice(own)), ConnectionToken);

            }

        }

        /// <summary>
        /// What may stand beside an encrypted text in the older version: which
        /// message it answers, corrects or takes back.
        /// </summary>
        /// <remarks>
        /// That version has no other place for it, and without it a correction would
        /// arrive as a second message. <b>A list of what may, and not of what may
        /// not:</b> the address of an encrypted file is among the things handed in
        /// here, and its key stands on it.
        /// </remarks>
        internal static IEnumerable<XElement> BesideLegacyText(IEnumerable<XElement> elements)
            => elements.Where(element => (element.Name.LocalName, element.Name.NamespaceName) is
                                             ("replace",  MessageCorrection.Namespace) or
                                             ("reply",    MessageReply.Namespace)      or
                                             ("fallback", FallbackIndication.Namespace) or
                                             ("retract",  MessageRetraction.Namespace));

        /// <summary>
        /// What is believed of that when it comes in: what a message answers or
        /// corrects, and nothing else.
        /// </summary>
        /// <remarks>
        /// None of it is protected, so a server can put it there. With an answer or a
        /// correction the whole text that was written is still shown. A
        /// <c>&lt;retract/&gt;</c> could empty an earlier message, and a
        /// <c>&lt;fallback/&gt;</c> could pass part of the sentence off as a mere
        /// quotation and have it hidden - the price for leaving that one out is a
        /// quotation that is shown twice.
        /// </remarks>
        private static OmemoDecrypted WithWhatStoodBeside(OmemoDecrypted decrypted, XElement stanza)
            => decrypted with {
                   Content = [.. decrypted.Content,
                              .. BesideLegacyText(stanza.Elements()).Where(element => element.Name.LocalName is "replace" or "reply")]
               };

        #endregion

        /// <summary>
        /// XEP-0384: Sends an encrypted message.
        /// </summary>
        /// <returns>
        /// The id of the stanza, the devices skipped, and whether anybody on the
        /// far side can read it at all.
        /// </returns>
        /// <remarks>
        /// <b>The same stanza a plain message gets</b>, down to the receipt request
        /// and the marker - see <see cref="SendMessageStanzaAsync"/>. It did not
        /// use to be, and the difference was not cosmetic: without the id being
        /// tracked, the read marker that comes back for this very message is
        /// refused as a forgery.
        ///
        /// Addressed to the bare JID, unlike a plain message: OMEMO encrypts to
        /// every device of the recipient, and the server is the one that hands it
        /// to all of them.
        ///
        /// <b>No correction (XEP-0308) here.</b> A <c>&lt;replace/&gt;</c> beside
        /// the <c>&lt;encrypted/&gt;</c> would say in the clear which message is
        /// being rewritten; <see cref="SendEncryptedCorrectionAsync"/> puts it
        /// inside the envelope, which is where a reader of this library takes it
        /// from.
        /// </remarks>
        /// <exception cref="InvalidOperationException">
        /// When OMEMO is not switched on. <b>Here it throws and does not send
        /// unencrypted:</b> whoever wanted to write encrypted and sends unencrypted
        /// has made the worst of all mistakes - and silently at that.
        /// </exception>
        public Task<OmemoSent> SendEncryptedMessageAsync(
            JID to, string body, CancellationToken ct = default)

            => SendEncryptedContentAsync(to, body, [], ct);

        /// <summary>
        /// XEP-0384 with XEP-0461: sends an encrypted answer to a particular
        /// message.
        /// </summary>
        /// <param name="to">Who the answer goes to.</param>
        /// <param name="body">The answer.</param>
        /// <param name="replyToId">The name of the message being answered.</param>
        /// <param name="replyToAuthor">Who wrote that message, or null.</param>
        /// <param name="quotedText">Its text, to be carried along as quoted lines - or null to leave them out.</param>
        /// <param name="quotedAuthor">Whose text that is, above the quotation.</param>
        /// <remarks>
        /// <b>The reference goes inside the envelope, next to the body it is
        /// about</b> (XEP-0420), and so does the marking that says which part of
        /// the body is only the quotation. Beside the &lt;encrypted/&gt; the
        /// &lt;reply/&gt; would tell anybody watching the connection who answered
        /// whom and when - the shape of a conversation, in the clear, around
        /// words that were not.
        ///
        /// The body and the extras come out of <see cref="MessageReply.Compose"/>
        /// for the reason <see cref="SendReplyAsync"/> gives: the quotation and
        /// the numbers that say where it ends have to agree exactly, and they are
        /// only certain to when one method writes both.
        /// </remarks>
        public Task<OmemoSent> SendEncryptedReplyAsync(JID                to,
                                                       string             body,
                                                       string             replyToId,
                                                       JID?               replyToAuthor  = null,
                                                       string?            quotedText     = null,
                                                       string?            quotedAuthor   = null,
                                                       CancellationToken  ct             = default)
        {

            if (string.IsNullOrEmpty(replyToId))
                throw new ArgumentException("A reply needs the message it answers.",
                                            nameof(replyToId));

            var composed = MessageReply.Compose(body, replyToId, replyToAuthor, quotedText, quotedAuthor);

            return SendEncryptedContentAsync(to, composed.Body, Elements(composed.Extras), ct);

        }

        /// <summary>
        /// The elements of a piece of XML that is a sequence of them, to be put
        /// into an envelope.
        /// </summary>
        private static IReadOnlyList<XElement> Elements(string xml)

            => XElement.Parse($"<extras>{xml}</extras>").Elements().ToList();

        /// <summary>
        /// XEP-0384 with XEP-0308: replaces the text of an encrypted message.
        /// </summary>
        /// <param name="to">Who the corrected message went to.</param>
        /// <param name="body">The complete new text.</param>
        /// <param name="correctsId">
        /// The <c>id</c> of the original message - the original's even for a
        /// correction of a correction (section 5, since 1.1.0).
        /// </param>
        /// <remarks>
        /// <b>The &lt;replace/&gt; goes inside the envelope</b>, next to the text
        /// it replaces. Beside the &lt;encrypted/&gt; it would say in the clear
        /// which message is being rewritten - and a reader of this library takes
        /// a correction of an encrypted message only from inside the envelope,
        /// because one from outside could put somebody else's words in the place
        /// of an authenticated line.
        ///
        /// A plain correction of an encrypted message would carry the corrected
        /// text in the clear - the very words that were encrypted a moment ago.
        /// This is the way to correct one at all.
        /// </remarks>
        public Task<OmemoSent> SendEncryptedCorrectionAsync(JID                to,
                                                            string             body,
                                                            string             correctsId,
                                                            CancellationToken  ct = default)
        {

            if (string.IsNullOrEmpty(correctsId))
                throw new ArgumentException("A correction needs the message it replaces.",
                                            nameof(correctsId));

            return SendEncryptedContentAsync(to, body, Elements(MessageCorrection.ReplaceXml(correctsId)), ct);

        }

        /// <summary>
        /// XEP-0384 with XEP-0424: takes back an encrypted message.
        /// </summary>
        /// <param name="to">Who the message went to.</param>
        /// <param name="retractedId">The <c>id</c> of the message taken back.</param>
        /// <remarks>
        /// <b>The &lt;retract/&gt; goes inside the envelope</b>, for the reason
        /// <see cref="SendEncryptedCorrectionAsync"/> gives and with the same
        /// fallback sentence and marking a plain retraction carries (see
        /// <see cref="MessageRetraction.Extras"/>). The storage hint stays
        /// outside, where the server can read it; inside it would be a note to
        /// nobody.
        ///
        /// No receipt and no marker, as for the plain one: there is nothing here
        /// anybody is meant to read.
        /// </remarks>
        public Task<OmemoSent> SendEncryptedRetractionAsync(JID                to,
                                                            string             retractedId,
                                                            CancellationToken  ct = default)
        {

            if (string.IsNullOrEmpty(retractedId))
                throw new ArgumentException("A retraction needs the message it takes back.",
                                            nameof(retractedId));

            var extras = Elements(MessageRetraction.Extras(retractedId))
                             .Where(element => element.Name.NamespaceName != "urn:xmpp:hints")
                             .ToList();

            return SendEncryptedContentAsync(to,
                                             MessageRetraction.FallbackBody,
                                             extras,
                                             ct,
                                             requestReceipt:  false,
                                             markable:        false);

        }

        /// <summary>
        /// XEP-0384 with XEP-0066: says where a file is, and says it encrypted.
        /// </summary>
        /// <param name="to">Who is told.</param>
        /// <param name="url">The address - for an encrypted file the <c>aesgcm://</c> one, key and all.</param>
        /// <remarks>
        /// <b>What <see cref="SendFileMessageAsync"/> says in the clear</b>, and
        /// for an <c>aesgcm://</c> address that is the difference between a file
        /// the storage cannot read and one nobody on the way can: the key travels
        /// on the address, so whoever carries the message carries the key. This is
        /// what XEP-0454 is written for.
        ///
        /// Body and <c>&lt;x/&gt;</c> both go inside the envelope. Beside the
        /// &lt;encrypted/&gt; the second would hand out what the first conceals.
        ///
        /// No receipt and no marker, as for the plain one.
        /// </remarks>
        public Task<OmemoSent> SendEncryptedFileMessageAsync(JID                to,
                                                             Uri                url,
                                                             CancellationToken  ct = default)

            => SendEncryptedContentAsync(to,
                                         url.AbsoluteUri,
                                         [OutOfBandData.Xml(url)],
                                         ct,
                                         requestReceipt:  false,
                                         markable:        false);

        private async Task<OmemoSent> SendEncryptedContentAsync(JID                     to,
                                                                string                  body,
                                                                IReadOnlyList<XElement> extras,
                                                                CancellationToken       ct,
                                                                bool                    requestReceipt  = true,
                                                                bool                    markable        = true)
        {

            if (Omemo is null)
                throw new InvalidOperationException(
                          "OMEMO is not switched on. This message will not be sent unencrypted - " +
                          "that would be the worst of all mistakes, and a silent one.");

            XNamespace client = "jabber:client";

            XElement[] content = [new XElement(client + "body", body), .. extras];

            var result     = await Omemo.EncryptAsync([to], content);
            var skipped    = result.Skipped;
            var encrypted  = result.Element.Keys.Count > 0
                                 ? result.Element.ToXml().ToString(SaveOptions.DisableFormatting)
                                 : "";
            var legacy     = false;

            // Whoever could not be reached that way is tried in the older version,
            // and both go out in one message: each device finds its own part.
            if (LegacyOmemo is not null)
            {

                var older = await LegacyOmemo.EncryptAsync([to], content, result.Element.Keys);

                skipped  = OmemoEncryptionResult.SkippedInBoth(result, older);
                legacy   = older.Element.Keys.ContainsKey(to.Bare);

                if (older.Element.Keys.Count > 0)
                    encrypted += LegacyOmemo.Protocol.ToXml(older.Element).ToString(SaveOptions.DisableFormatting) +
                                 String.Concat(BesideLegacyText(extras).Select(element => element.ToString(SaveOptions.DisableFormatting))) +
                                 $"<encryption xmlns='urn:xmpp:eme:0' name='OMEMO' namespace='{LegacyOmemo.Protocol.Namespace}'/>";

            }

            // Not one key for this recipient, so nothing goes out. What would go
            // out is an <encrypted/> whose header carries the sender's device and
            // nothing else: the recipient's client reports an OMEMO message with
            // no key for its device, and the sender's own further devices cannot
            // read it either. It is noise with a timestamp.
            //
            // The caller is told rather than thrown at, and it is the caller that
            // decides what follows - the clear, or refusing to write at all. That
            // decision needs both halves below, and above all NoOmemoThere: a
            // recipient who was shown to publish nothing is a different thing from
            // one nobody could get an answer about, and only the first of the two
            // may ever become a message in the clear.
            if (!legacy && !result.Element.Keys.ContainsKey(to.Bare))
                return new OmemoSent(
                           null,
                           skipped,
                           Readable:      false,
                           NoOmemoThere:  (result with { Skipped = skipped }).NoOmemoFor(to)
                       );

            // A <store/> per XEP-0334, so that the storage keeps it: from the
            // outside this message looks like one without content, and a server
            // deciding by the <body/> would throw it away.
            var messageId = await SendMessageStanzaAsync(
                                      to.Bare,
                                      encrypted + "<store xmlns='urn:xmpp:hints'/>",
                                      requestReceipt,
                                      markable,
                                      MessageType.Chat,
                                      corrects:        null);

            return new OmemoSent(
                       messageId,
                       skipped,
                       Readable:      true,
                       NoOmemoThere:  false,
                       Legacy:        legacy
                   );

        }

        /// <summary>
        /// XEP-0384 in a room: says something that only the people in it can read.
        /// </summary>
        /// <remarks>
        /// <b>The room must be non-anonymous, and this refuses rather than
        /// improvising.</b> One encrypts to the devices of a real address, and a
        /// semi-anonymous room gives a participant nothing but nicknames - so there
        /// is no set of recipients to compute. <see cref="OmemoRooms"/> carries the
        /// reasoning; <see cref="MakeRoomNonAnonymousAsync"/> is what changes it,
        /// and it changes the room for everybody in it.
        ///
        /// <b>No receipt and no marker</b>, unlike the one-to-one case above. In a
        /// room every occupant would answer, so asking twenty people to confirm
        /// delivery produces twenty stanzas everybody present sees - and the plain
        /// <see cref="XMPPClient.SendRoomMessageAsync"/> has said the same since
        /// D116.
        ///
        /// The <c>&lt;store/&gt;</c> hint stays, and for the same reason as
        /// one-to-one: from the outside this message has no content, and an archive
        /// deciding by the <c>&lt;body/&gt;</c> would drop it. In a room that is
        /// worse than it sounds - what a room archives is what somebody joining
        /// later is shown.
        /// </remarks>
        /// <exception cref="InvalidOperationException">
        /// When OMEMO is not switched on - it will not fall back to sending in the
        /// clear, here least of all.
        /// </exception>
        public Task<OmemoRoomSent> SendEncryptedRoomMessageAsync(
            JID room, string body, CancellationToken ct = default)

            => SendEncryptedRoomContentAsync(room, body, [], ct);

        /// <summary>
        /// XEP-0384 with XEP-0461 in a room: an encrypted answer to a line said
        /// there.
        /// </summary>
        /// <param name="room">The room.</param>
        /// <param name="body">The answer.</param>
        /// <param name="replyToId">
        /// The name <b>the room</b> gave the line being answered - never the id on
        /// its stanza, which everybody present may see differently (XEP-0461,
        /// section 4).
        /// </param>
        /// <param name="replyToAuthor">The occupant who wrote it, or null.</param>
        /// <param name="quotedText">Its text, to be carried along as quoted lines - or null to leave them out.</param>
        /// <param name="quotedAuthor">Whose text that is - in a room there is more than one person it could be.</param>
        /// <remarks>
        /// Inside the envelope for the reason <see cref="SendEncryptedReplyAsync"/>
        /// gives, and under the conditions <see cref="SendEncryptedRoomMessageAsync"/>
        /// names.
        /// </remarks>
        public Task<OmemoRoomSent> SendEncryptedRoomReplyAsync(JID                room,
                                                               string             body,
                                                               string             replyToId,
                                                               JID?               replyToAuthor  = null,
                                                               string?            quotedText     = null,
                                                               string?            quotedAuthor   = null,
                                                               CancellationToken  ct             = default)
        {

            if (string.IsNullOrEmpty(replyToId))
                throw new ArgumentException("A reply needs the message it answers.",
                                            nameof(replyToId));

            var composed = MessageReply.Compose(body, replyToId, replyToAuthor, quotedText, quotedAuthor);

            return SendEncryptedRoomContentAsync(room, composed.Body, Elements(composed.Extras), ct);

        }

        /// <summary>
        /// XEP-0384 with XEP-0308 in a room: replaces the text of an encrypted
        /// line said there.
        /// </summary>
        /// <param name="room">The room.</param>
        /// <param name="body">The complete new text.</param>
        /// <param name="correctsId">The <c>id</c> of the original line.</param>
        /// <remarks>
        /// Inside the envelope for the reason <see cref="SendEncryptedCorrectionAsync"/>
        /// gives, and under the conditions <see cref="SendEncryptedRoomMessageAsync"/>
        /// names.
        /// </remarks>
        public Task<OmemoRoomSent> SendEncryptedRoomCorrectionAsync(JID                room,
                                                                    string             body,
                                                                    string             correctsId,
                                                                    CancellationToken  ct = default)
        {

            if (string.IsNullOrEmpty(correctsId))
                throw new ArgumentException("A correction needs the line it replaces.",
                                            nameof(correctsId));

            return SendEncryptedRoomContentAsync(room, body, Elements(MessageCorrection.ReplaceXml(correctsId)), ct);

        }

        /// <summary>
        /// XEP-0384 with XEP-0424 in a room: takes back an encrypted line said
        /// there.
        /// </summary>
        /// <param name="room">The room.</param>
        /// <param name="retractedId">
        /// The name <b>the room</b> gave the line - XEP-0424 asks for it in so
        /// many words, and for an encrypted line of one's own it arrives on
        /// <see cref="OnOwnRoomLineNamed"/>.
        /// </param>
        /// <remarks>
        /// Inside the envelope for the reason <see cref="SendEncryptedRetractionAsync"/>
        /// gives, with its fallback sentence and marking, and under the conditions
        /// <see cref="SendEncryptedRoomMessageAsync"/> names. The storage hint is
        /// put outside by the room send itself.
        ///
        /// Missing until now, so a line written encrypted in a room could only be
        /// taken back in the clear - which names the line, and says to everybody
        /// watching that its author wanted it gone.
        /// </remarks>
        public Task<OmemoRoomSent> SendEncryptedRoomRetractionAsync(JID                room,
                                                                    string             retractedId,
                                                                    CancellationToken  ct = default)
        {

            if (string.IsNullOrEmpty(retractedId))
                throw new ArgumentException("A retraction needs the line it takes back.",
                                            nameof(retractedId));

            var extras = Elements(MessageRetraction.Extras(retractedId))
                             .Where(element => element.Name.NamespaceName != "urn:xmpp:hints")
                             .ToList();

            return SendEncryptedRoomContentAsync(room, MessageRetraction.FallbackBody, extras, ct);

        }

        /// <summary>
        /// XEP-0384 with XEP-0066 in a room: says where a file is, and says it
        /// encrypted.
        /// </summary>
        /// <param name="room">The room.</param>
        /// <param name="url">The address - for an encrypted file the <c>aesgcm://</c> one, key and all.</param>
        /// <remarks>
        /// Inside the envelope for the reason <see cref="SendEncryptedFileMessageAsync"/>
        /// gives, and under the conditions <see cref="SendEncryptedRoomMessageAsync"/>
        /// names. In a room it counts twice: what the room archives is shown to
        /// whoever joins later, and with it would be the key.
        /// </remarks>
        public Task<OmemoRoomSent> SendEncryptedRoomFileMessageAsync(JID                room,
                                                                     Uri                url,
                                                                     CancellationToken  ct = default)

            => SendEncryptedRoomContentAsync(room, url.AbsoluteUri, [OutOfBandData.Xml(url)], ct);

        private async Task<OmemoRoomSent> SendEncryptedRoomContentAsync(JID                     room,
                                                                        string                  body,
                                                                        IReadOnlyList<XElement> extras,
                                                                        CancellationToken       ct)
        {

            if (Omemo is null)
                throw new InvalidOperationException(
                          "OMEMO is not switched on. This message will not be sent unencrypted - " +
                          "that would be the worst of all mistakes, and a silent one.");

            if (Muc?.Room(room) is not MucRoom joined)
                return new OmemoRoomSent(null, [], [], $"{room.Bare} has not been entered");

            // The refusal names who is missing; Skipped is about devices, and no
            // device was even reached for.
            if (OmemoRooms.WhyNot(joined) is String why)
                return new OmemoRoomSent(null, [], [], why);

            var recipients = OmemoRooms.RecipientsOf(joined);

            XNamespace client = "jabber:client";

            var result = await Omemo.EncryptAsync(recipients.Jids,
                                                  [new XElement(client + "body", body), .. extras]);

            // Not one occupant with a key, so nothing goes into the room - for the
            // reason one to one, and one more besides: what a room keeps is what
            // somebody joining later is shown, and an unreadable line stays there
            // for all of them. Some occupants without a key is another matter and
            // goes out: those who have one read it, and Skipped names the rest.
            if (result.Element.Keys.Count == 0)
                return new OmemoRoomSent(
                           null,
                           recipients.Jids,
                           result.Skipped,
                           "nobody in this room has a device this message could have been read on"
                       );

            var messageId = await SendMessageStanzaAsync(
                                      room.Bare,
                                      result.Element.ToXml().ToString(SaveOptions.DisableFormatting) +
                                          "<store xmlns='urn:xmpp:hints'/>",
                                      requestReceipt:  false,
                                      markable:        false,
                                      MessageType.GroupChat,
                                      corrects:        null);

            return new OmemoRoomSent(messageId, recipients.Jids, result.Skipped, null);

        }

        /// <summary>
        /// Takes an encrypted message out of a room in.
        /// </summary>
        /// <remarks>
        /// Apart from <see cref="TryProcessEncrypted"/> because the sender has to
        /// be looked up before anything is attempted, and because two of the three
        /// outcomes here are not failures:
        ///
        /// <list type="bullet">
        /// <item><b>Our own line, coming back.</b> A room sends every message to
        ///       everybody, the sender included, and an OMEMO element carries no key
        ///       for the device that made it - a device cannot keep a ratchet with
        ///       itself. So every line this client writes in a room returns as one
        ///       it cannot read. Silently dropped: it is not a failure, it is the
        ///       protocol.</item>
        /// <item><b>A sender the room will not name.</b> In a semi-anonymous room
        ///       nobody but a moderator learns who an occupant is, and one cannot
        ///       look up a session for a nickname. Reported once, as a notice - not
        ///       as an error, because nothing is broken: the room is simply not one
        ///       this can be done in.</item>
        /// <item><b>A message from somebody we can name.</b> Decrypted against
        ///       their real address, and the envelope inside is compared with it -
        ///       see <see cref="OmemoRooms"/> for why that comparison is what makes
        ///       this safe at all.</item>
        /// </list>
        ///
        /// Nothing is acknowledged either way. In a room a receipt would be seen by
        /// everybody present, which is what <see cref="XMPPClient.SendRoomMessageAsync"/>
        /// has said since D116.
        /// </remarks>
        private void TryProcessEncryptedGroupChat(XElement           element,
                                                  JID                from,
                                                  CancellationToken  CancellationToken = default)
        {

            if (Omemo is null || !OmemoEncryptedElement.TryRead(element, out var encrypted))
                return;

            if (Muc?.Room(from) is not MucRoom room)
            {
                _logger.LogDebug("OMEMO: an encrypted message from {From}, which is no room we are in", from);
                return;
            }

            if (OmemoRooms.IsOwnReflection(room, from))
            {

                // Unreadable, and not to be reported as such - but the room's name
                // for it is outside the encryption, taken under the same check a
                // plain message gets: only from the room it claims to be from.
                if (element.Attr("id") is String sentAs &&
                    StableIds.StanzaId(element, from) is String named)
                {
                    _ = OnOwnRoomLineNamed.InvokeAllAsync(handler => handler(Timestamp.Now, this, from, sentAs, named, CancellationToken), _logger);
                }

                return;

            }

            if (OmemoRooms.SenderOf(room, from) is not JID sender)
            {
                _logger.LogInformation(
                    "OMEMO: {From} wrote encrypted and the room does not say who that is. A " +
                    "semi-anonymous room cannot carry this - see muc#roomconfig_whois.", from);
                return;
            }

            DecryptInTurn(async () =>
            {

                var decrypted = await Omemo.DecryptAsync(encrypted!, sender);

                if (decrypted is null)
                    return;

                var body = decrypted.Content
                                    .FirstOrDefault(e => e.Name.LocalName == "body")
                                   ?.Value;

                if (body is null)
                    return;

                await OnEncryptedMessage.InvokeAllAsync(handler => handler(
                                                                Timestamp.Now,
                                                                this,
                                                                // The occupant address and not the real
                                                                // one: in a room a message comes from
                                                                // somebody's place in it, and a client
                                                                // showing the real address would put a
                                                                // name on screen that the room shows
                                                                // nowhere else. Who it really is stands
                                                                // in the decrypted result.
                                                                DecryptedMessage(element, from, body, decrypted, MessageType.GroupChat),
                                                                decrypted,
                                                                CancellationToken), _logger);

            });

        }

        /// <summary>
        /// Takes an encrypted message in.
        /// </summary>
        /// <param name="Answer">
        /// Whether to acknowledge it the way a plain message is acknowledged -
        /// <b>false for a carbon</b>, which was addressed to another device of ours:
        /// saying "delivered" for a delivery that happened somewhere else states
        /// something untrue about where the message is.
        /// </param>
        /// <returns>true when it was processed - then it no longer goes the ordinary way.</returns>
        private bool TryProcessEncrypted(XElement element, JID from, Boolean Answer = true, CancellationToken CancellationToken = default)
        {

            if (Omemo is null)
                return false;

            var manager = Omemo;

            OmemoEncryptedElement.TryRead(element, out var encrypted);

            // In the older version only what has a key for this device. Everything
            // else goes the ordinary way, because there a sentence may stand beside
            // it that says what it was - and that is more than nothing.
            if (encrypted?.KeyFor(BareJid, Omemo.Identity.DeviceId) is null &&
                LegacyOmemo is not null                                     &&
                LegacyOmemoProtocol.TryRead(element, BareJid, out var older) &&
                older!.KeyFor(BareJid, LegacyOmemo.Identity.DeviceId) is not null)
            {
                manager    = LegacyOmemo;
                encrypted  = older;
            }

            if (encrypted is null)
                return false;

            DecryptInTurn(async () =>
            {

                var decrypted = await manager.DecryptAsync(encrypted, from);

                if (decrypted?.IsLegacy == true)
                    decrypted = WithWhatStoodBeside(decrypted, element);

                if (decrypted is null)
                    return;

                var body = decrypted.Content
                                    .FirstOrDefault(e => e.Name.LocalName == "body")
                                   ?.Value;

                if (body is null)
                    return;

                await OnEncryptedMessage.InvokeAllAsync(handler => handler(
                                                                Timestamp.Now,
                                                                this,
                                                                DecryptedMessage(element, from, body, decrypted, MessageType.Chat),
                                                                decrypted,
                                                                CancellationToken), _logger);

                // XEP-0184 and XEP-0333: the same answers a plain message gets.
                // The sender asks for them on an encrypted stanza like on any
                // other now, and this branch returns before the place that used to
                // answer - so an encrypted message got its tick from nobody, which
                // looked to whoever wrote it like a message that never arrived.
                if (Answer && element.Attr("id") is String messageId)
                {

                    if (ReceiptBuilder.HasReceiptRequest(element))
                        _ = SendReceiptAsync(from, messageId);

                    if (ChatMarkers.IsMarkable(element))
                        _ = SendChatMarkerAsync(from, messageId, ChatMarkerType.Received);

                }

            });

            return true;

        }

        /// <summary>
        /// The message an opened envelope amounts to: its body, and what the
        /// envelope says about that body.
        /// </summary>
        /// <remarks>
        /// <b>What the sender says about the message is read from inside the
        /// envelope and nowhere else</b>: whether it answers something and which
        /// part of it is only the quotation (XEP-0461, XEP-0428), whether it
        /// replaces an earlier one (XEP-0308), whether it takes one back
        /// (XEP-0424), whether it is about a file (XEP-0066, XEP-0454). XEP-0420 puts the elements that belong to the content into
        /// the content, and these are exactly that. The stanza around the envelope
        /// is anybody's to rewrite on the way: a &lt;replace/&gt; out there could
        /// put the words of one authenticated message in the place of another, a
        /// &lt;retract/&gt; could empty one, a &lt;fallback/&gt; could mark half
        /// of a sentence as "only a quotation". The envelope is the part nobody
        /// could have touched. In the older OMEMO there is no envelope, and what is
        /// taken from outside there is decided in <see cref="WithWhatStoodBeside"/>.
        ///
        /// <b>What the servers on the way say about it is read from outside</b>,
        /// because that is where only they can put it: the name a room gave the
        /// message (XEP-0359), under the same check a plain message gets - only
        /// from the entity whose name it claims to be - and the stamp of a
        /// message that was held (XEP-0203), on the stanza itself and not on
        /// anything it carries, as for a plain one (D59). Without the first an
        /// encrypted line in a room could be neither answered nor taken back;
        /// without the second an encrypted message delivered late showed the time
        /// it arrived.
        /// </remarks>
        private XMPPMessage DecryptedMessage(XElement        element,
                                             JID             from,
                                             string          body,
                                             OmemoDecrypted  decrypted,
                                             MessageType     type)
        {

            var envelope  = new XElement(XName.Get("message", "jabber:client"), decrypted.Content);

            var received  = DateTime.Now;
            var written   = DelayedDelivery.TryRead(element, out var stamp, out var heldBy)
                                ? stamp.ToLocalTime().DateTime
                                : received;

            return new XMPPMessage(from,
                                   JID.TryParse(element.Attr("to")) ?? FullJid,
                                   body,
                                   element.Attr("id"),
                                   written,
                                   type,
                                   ReceivedAt:  received,
                                   DelayedBy:   JID.TryParse(heldBy),
                                   ReplacesId:  MessageCorrection.ReplacedId(envelope),
                                   RepliesTo:   MessageReply.RepliesTo(envelope),
                                   QuoteRange:  MessageReply.QuoteRangeIn(envelope, body),
                                   StanzaId:    StableIds.StanzaId(element, from),
                                   RetractsId:  MessageRetraction.RetractedId(envelope),
                                   FileUrl:     OutOfBandData.UrlIn(envelope, body) ?? AesGcmUrl.InBody(body)) {

                       Decrypted = true

                   };

        }

        #endregion

        /// <summary>
        /// XEP-0352: Tells the server whether a human being is looking right now.
        /// </summary>
        /// <param name="active">
        /// false when the device is lying in the pocket - the server then holds back
        /// what can wait.
        /// </param>
        /// <returns>
        /// false when the server has not announced the extension. Then it stays at
        /// the active state, and on both sides at that: a client that noted its wish
        /// down anyway would take the server for thrifty while it keeps sending
        /// everything.
        /// </returns>
        public async Task<bool> SetClientStateAsync(bool active)
        {

            if (!SupportsClientStateIndication)
            {
                _logger.LogWarning("XEP-0352: The server offers no client state indication.");
                return false;
            }

            await SendAsync(active
                                ? ClientStateIndication.ActiveXml
                                : ClientStateIndication.InactiveXml);

            // Only after the successful send. If the send throws, the state on the
            // server is unchanged, and the two sides would otherwise disagree about
            // what is being held back right now.
            ClientIsActive = active;

            return true;

        }

        /// <summary>
        /// Fetches the roster (RFC 6121, section 2.1) - versioned when the server
        /// offers it.
        /// </summary>
        /// <remarks>
        /// The first time an empty <c>ver=''</c> goes out. That is not a placeholder
        /// but the statement "I can do versioning, but I have nothing yet"
        /// (RFC 6121, section 2.6.1): the server sends the full roster and this time
        /// with a version along with it.
        /// </remarks>
        private async Task RequestRosterAsync(Boolean versioned, CancellationToken ct)
        {

            var response = await SendIqAsync(
                               "roster1",
                               RosterStanzaBuilder.GetRoster(versioned ? Roster.Version ?? "" : null),
                               ct);

            if (response is null)
            {
                _logger.LogWarning("No answer to the roster request");
                return;
            }

            if (response.Attr("type") != "result")
            {
                _logger.LogWarning("Roster request refused: {Reason}", DescribeRejection(response));
                return;
            }

            var query = response.Child(RosterStanzaBuilder.Namespace, "query");

            // RFC 6121, section 2.6.2: A result entirely without a <query/> means
            // "unchanged" - the cache stays as it is. That only holds, though, when
            // we asked in a versioned manner at all; otherwise it would simply be a
            // server that has sent nothing.
            if (query is null)
            {

                if (versioned)
                    _logger.LogDebug("Roster unchanged (version {Version}), {Count} contacts from the cache",
                                     Roster.Version, Roster.Items.Count);
                else
                    _logger.LogWarning("Roster answer without a <query/>");

                return;

            }

            var state = new List<RosterItem>();

            foreach (var itemElement in query.Children(RosterStanzaBuilder.Namespace, "item"))
            {

                var jidText = itemElement.Attr("jid");

                if (string.IsNullOrEmpty(jidText))
                    continue;

                // As with the push: one unreadable entry costs that entry and not
                // the roster.
                if (!JID.TryParse(jidText, out var jid))
                {
                    _logger.LogDebug("A roster entry for '{Jid}' was discarded - that is not an address", jidText);
                    continue;
                }

                state.Add(ToRosterItem(itemElement, jid));

            }

            // Replace and do not add to: the result is the complete roster
            // (RFC 6121, section 2.1.4). Whoever only merges here keeps a contact
            // the server has long stopped carrying.
            await Roster.ReplaceAllAsync(state);

            // The version belongs to exactly this state and is therefore only taken
            // over after that state has been merged in.
            if (query.Attr("ver") is string version)
                Roster.Version = version;

            _logger.LogInformation("Roster loaded: {Count} contacts (version {Version})",
                                   Roster.Items.Count, Roster.Version ?? "none");
        }

        // ===== PUBLIC API =====

        public async Task SendPresenceAsync(string? show = null, string? status = null)
        {
            var sb = new StringBuilder("<presence>");
            if (!string.IsNullOrEmpty(show))
                sb.Append($"<show>{XmlEscaping.Escape(show)}</show>");
            if (!string.IsNullOrEmpty(status))
                sb.Append($"<status>{XmlEscaping.Escape(status)}</status>");

            // RFC 6121, section 4.7.2.3: The priority stands behind show and status,
            // the way the section enumerates them.
            if (PresencePriority.HasValue)
                sb.Append($"<priority>{PresencePriority.Value}</priority>");

            // XEP-0115: Entity Capabilities
            if (EntityCaps != null)
            {
                sb.Append(EntityCaps.GetCapsElement());
            }

            sb.Append("</presence>");

            _lastPresence = (show, status, Disco?.LocalFeatures.Contains(LegacyOmemoInterest) == true);

            await SendAsync(sb.ToString());
        }

        /// <summary>
        /// Sends a message.
        /// </summary>
        /// <param name="type">
        /// The kind of the message (RFC 6121, section 5.2.2). The default is
        /// <see cref="MessageType.Chat"/> - this client is one for one-on-one
        /// conversations.
        /// </param>
        /// <param name="requestReceipt">
        /// Request a delivery receipt (XEP-0184). Is passed over for messages where
        /// no answer is to be expected: in a room everyone present would get to see
        /// the acknowledgements, and a shout wants none.
        /// </param>
        public Task<string> SendMessageAsync(JID          to,
                                             string       body,
                                             bool         requestReceipt  = true,
                                             bool         markable        = true,
                                             MessageType  type            = MessageType.Chat,
                                             string?      corrects        = null)

            => SendMessageStanzaAsync(to,
                                      $"<body>{XmlEscaping.Escape(body)}</body>",
                                      requestReceipt,
                                      markable,
                                      type,
                                      corrects);

        /// <summary>
        /// The message stanza both ways of sending share: the id, the receipt
        /// request, the marker, the chat state and the correction. Only the content
        /// differs - a <c>&lt;body/&gt;</c> for a plain message, an
        /// <c>&lt;encrypted/&gt;</c> for an OMEMO one.
        /// </summary>
        /// <remarks>
        /// <b>One method, because two of them drifted.</b> The encrypted send was
        /// written separately and had none of this: no id given back, no receipt
        /// request, no marker, no chat state. The missing id was the expensive one -
        /// a receipt or a marker is only accepted for a message the tracker knows
        /// was sent to that address, so an untracked message turns its own honest
        /// read marker into a reported spoofing attempt.
        /// </remarks>
        /// <param name="Content">The already serialised inside of the stanza.</param>
        /// <param name="extras">
        /// Further elements of the stanza, already serialised - the reference of
        /// XEP-0461 and the marking of XEP-0428 are built by whoever also built the
        /// body, because the offsets in the second only mean anything next to the
        /// first.
        /// </param>
        /// <summary>
        /// XEP-0424: takes back something that was said.
        /// </summary>
        /// <param name="retractedId">
        /// The message being taken back, by the name everybody who can see it
        /// agrees on - <see cref="XMPPMessage.RetractableId"/>.
        /// </param>
        /// <remarks>
        /// <b>No receipt and no marker.</b> A retraction is not a thing to
        /// acknowledge having read: the point of it is that there is nothing to
        /// read, and asking for a receipt would put the taken-back message back
        /// into the conversation as an acknowledgement of itself.
        ///
        /// The body is the fallback and nothing else. It is sent rather than
        /// left out because a client that has never heard of the extension shows
        /// the body or shows nothing at all, and nothing at all is a message
        /// that silently did not arrive.
        /// </remarks>
        public Task<string> SendRetractionAsync(JID          to,
                                                String       retractedId,
                                                MessageType  type = MessageType.Chat)

            => SendMessageStanzaAsync(to,
                                      $"<body>{XmlEscaping.Escape(MessageRetraction.FallbackBody)}</body>",
                                      requestReceipt:  false,
                                      markable:        false,
                                      type:            type,
                                      corrects:        null,
                                      extras:          MessageRetraction.Extras(retractedId));

        /// <summary>
        /// XEP-0045, section 7.5: a message to one occupant of a room.
        /// </summary>
        /// <remarks>
        /// Its own way in rather than an argument on the ordinary send, because of
        /// the one thing that is peculiar to it: the empty <c>&lt;x/&gt;</c> the
        /// section asks a sender to add. Everything else - the receipt, the marker,
        /// the chat state - is what a one-to-one conversation gets, and a private
        /// message in a room is one.
        /// </remarks>
        public Task<string> SendRoomPrivateMessageAsync(JID to, String body)

            => SendMessageStanzaAsync(to,
                                      $"<body>{XmlEscaping.Escape(body)}</body>",
                                      requestReceipt:  true,
                                      markable:        true,
                                      type:            MessageType.Chat,
                                      corrects:        null,
                                      extras:          MultiUserChat.PrivateMark().ToString());

        private async Task<string> SendMessageStanzaAsync(JID          to,
                                                          string       Content,
                                                          bool         requestReceipt,
                                                          bool         markable,
                                                          MessageType  type,
                                                          string?      corrects,
                                                          string?      extras = null)
        {
            var messageId = GenerateMessageId();

            var typeAttr = type.AsAttribute() is string t ? $" type='{t}'" : "";

            var sb = new StringBuilder();
            sb.Append($"<message to='{XmlEscaping.Escape(to.ToString())}'{typeAttr} id='{messageId}'>");
            sb.Append(Content);

            // XEP-0308: An id of its own and the full new text - the <replace/> only
            // names which message is being superseded. A recipient without this
            // extension displays it as a second message, and that is intended: ugly,
            // but complete.
            if (corrects is not null)
                sb.Append(MessageCorrection.ReplaceXml(corrects));

            if (extras is not null)
                sb.Append(extras);

            // What expects no answer gets none requested either.
            if (!type.ExpectsAReply())
            {
                requestReceipt  = false;
                markable        = false;
            }

            // XEP-0184: receipt request
            if (requestReceipt)
            {
                sb.Append(ReceiptBuilder.RequestXml);
                Receipts.TrackMessage(messageId, to);
            }

            // XEP-0333: Chat Markers - markable
            if (markable)
            {
                sb.Append(ChatMarkers.Markable);

                // Tracked for the same reason a receipt request is: a marker is an
                // answer about this message, and an answer is only worth something
                // when it comes from whoever it was addressed to. Both flags write
                // into the same memory; TrackMessage bears being called twice.
                Receipts.TrackMessage(messageId, to);
            }

            // XEP-0085: Chat State
            sb.Append(ChatState.Active.ToXml());
            sb.Append("</message>");

            var xml = sb.ToString();

            // XEP-0198: the counting along happens centrally in SendAsync.
            await SendAsync(xml);
            return messageId;
        }

        /// <summary>
        /// XEP-0363 and XEP-0066: puts a file on the server and says where.
        /// </summary>
        /// <param name="to">Who is being told about it.</param>
        /// <param name="content">The bytes.</param>
        /// <param name="size">How many there are - the number the slot is asked for.</param>
        /// <param name="filename">The name it should keep.</param>
        /// <param name="contentType">What it is, or null to say nothing.</param>
        /// <remarks>
        /// <b>The upload is the part that can fail, and it fails before anything is
        /// said.</b> The order matters: a message naming an address that the file
        /// never reached is worse than no message at all, because it is indistinguishable
        /// from a file that will be there in a moment.
        ///
        /// The address goes into the body <em>and</em> into an
        /// <c>&lt;x xmlns='jabber:x:oob'/&gt;</c>, which is what XEP-0363, section 5
        /// asks for - see <see cref="OutOfBandData"/> for why both.
        ///
        /// No receipt is requested and no marker set. Those are about a message
        /// having been read; what matters here is whether the file was fetched, and
        /// nothing in XMPP reports that - the fetch happens over HTTP, at a server
        /// this client is not talking to.
        /// </remarks>
        public async Task<FileSent> SendFileAsync(JID                to,
                                                  Stream             content,
                                                  Int64              size,
                                                  String             filename,
                                                  String?            contentType        = null,
                                                  MessageType        type               = MessageType.Chat,
                                                  CancellationToken  cancellationToken  = default)
        {

            if (Upload is null)
                return new FileSent(new UploadOutcome(null), null);

            var outcome = await Upload.UploadAsync(content, size, filename, contentType,
                                                   CancellationToken: cancellationToken);

            if (outcome.Url is null)
                return new FileSent(outcome, null);

            var messageId = await SendFileMessageAsync(to, outcome.Url, type, cancellationToken);

            return new FileSent(outcome, messageId);

        }

        /// <summary>
        /// XEP-0066: says where a file is, and says it twice.
        /// </summary>
        /// <remarks>
        /// Split out from <see cref="SendFileAsync"/> because XEP-0454 needs the
        /// same message for a different address: there the upload and the address
        /// that is sent are not the same thing at all - the ciphertext goes to an
        /// <c>https</c> URL and what travels is the <c>aesgcm://</c> one, key and
        /// all.
        ///
        /// The address goes into the body <em>and</em> into an
        /// <c>&lt;x xmlns='jabber:x:oob'/&gt;</c> - see <see cref="OutOfBandData"/>
        /// for why both, and why they have to agree.
        /// </remarks>
        public Task<String> SendFileMessageAsync(JID                to,
                                                 Uri                url,
                                                 MessageType        type               = MessageType.Chat,
                                                 CancellationToken  cancellationToken  = default)

            => SendMessageStanzaAsync(
                   to,
                   $"<body>{XmlEscaping.Escape(url.AbsoluteUri)}</body>" +
                   OutOfBandData.Xml(url).ToString(SaveOptions.DisableFormatting),
                   requestReceipt:  false,
                   markable:        false,
                   type:            type,
                   corrects:        null
               );

        /// <summary>
        /// XEP-0461: Sends an answer to a particular message.
        /// </summary>
        /// <param name="to">Who the answer goes to.</param>
        /// <param name="body">The answer.</param>
        /// <param name="replyToId">
        /// The name of the message being answered - not simply its <c>id</c>; see
        /// <see cref="XMPPMessage.ReplyableId"/>, which works it out.
        /// </param>
        /// <param name="replyToAuthor">Who wrote that message, or null.</param>
        /// <param name="quotedText">
        /// Its text, when the answer is to carry it along as quoted lines for
        /// clients that do not know the extension. Null leaves them out.
        /// </param>
        /// <param name="quotedAuthor">
        /// Whose text that is, put above the quotation. Worth having in a room and
        /// usually not between two people, where there is only one other person it
        /// could be.
        /// </param>
        /// <remarks>
        /// <b>The body is written here and not by the caller</b>, and that is the
        /// whole reason this method exists rather than two parameters on
        /// <see cref="SendMessageAsync"/>. The quotation and the offsets that say
        /// where it ends have to agree exactly - in the counting of XEP-0426, after
        /// the line endings have been settled. A caller who pastes the quotation
        /// into the body themselves and passes a number alongside has two chances to
        /// be right and takes both risks; here there is one text, and the number is
        /// read off it.
        /// </remarks>
        public Task<string> SendReplyAsync(JID          to,
                                           string       body,
                                           string       replyToId,
                                           JID?         replyToAuthor   = null,
                                           string?      quotedText      = null,
                                           string?      quotedAuthor    = null,
                                           bool         requestReceipt  = true,
                                           bool         markable        = true,
                                           MessageType  type            = MessageType.Chat)
        {

            // Not a null check for its own sake: at this point the caller has
            // claimed there is a message to answer. Sending a <reply id=''/> would
            // put an answer to nothing on the wire, and the far side would have to
            // decide what that means.
            if (string.IsNullOrEmpty(replyToId))
                throw new ArgumentException("A reply needs the message it answers.",
                                            nameof(replyToId));

            var composed = MessageReply.Compose(body,
                                                replyToId,
                                                replyToAuthor,
                                                quotedText,
                                                quotedAuthor);

            return SendMessageStanzaAsync(to,
                                          $"<body>{XmlEscaping.Escape(composed.Body)}</body>",
                                          requestReceipt,
                                          markable,
                                          type,
                                          corrects: null,
                                          extras:   composed.Extras);

        }

        /// <summary>
        /// XEP-0045, section 10.1.2: accepts the default configuration of a room
        /// that has just come into being.
        /// </summary>
        /// <remarks>
        /// <b>A room that a join brought into being is locked</b> (section 10.1.2),
        /// and stays locked until its owner configures it. Nobody else can enter in
        /// the meantime - so a client that creates a room and then does nothing has
        /// a room only it can see, and no error anywhere says so.
        ///
        /// The empty submit is the specification's way of saying "the defaults will
        /// do", and it is the whole of the owner protocol this library speaks.
        /// Everything else an owner can do - the configuration form, destroying a
        /// room, the affiliation lists - is not here.
        /// </remarks>
        /// <returns>
        /// Whether the service accepted it. False also for a timeout, and for the
        /// refusal a service sends when the asker is not the owner.
        /// </returns>
        public async Task<bool> CreateInstantRoomAsync(JID                room,
                                                       CancellationToken  CancellationToken = default)
        {

            var answer = await SendIqAsync(

                             room.Bare,
                             "set",

                             new XElement(XName.Get("query", "http://jabber.org/protocol/muc#owner"),
                                 new XElement(XName.Get("x", "jabber:x:data"),
                                     new XAttribute("type", "submit"))),

                             CancellationToken

                         );

            return answer?.Attr("type") == "result";

        }

        #region XEP-0045, section 10.2: configuring a room

        /// <summary>
        /// XEP-0045, section 10.2: asks a room what it is set to.
        /// </summary>
        /// <returns>
        /// The data form (XEP-0004), or null when the service refused - which it
        /// does to anybody who is not the owner.
        /// </returns>
        public async Task<XElement?> FetchRoomConfigAsync(JID                room,
                                                          CancellationToken  CancellationToken = default)
        {

            var answer = await SendIqAsync(room.Bare, "get",
                                           MultiUserChat.ConfigQuery(),
                                           CancellationToken);

            if (answer?.Attr("type") != "result")
            {
                _logger.LogDebug("XEP-0045: {Room} would not hand out its configuration", room);
                return null;
            }

            return answer.Child(MultiUserChat.OwnerNamespace, "query")
                        ?.Child(DataForm.Namespace, "x");

        }

        /// <summary>
        /// XEP-0045, section 10.2: changes some settings of a room and leaves the
        /// rest alone.
        /// </summary>
        /// <param name="values">
        /// The settings to change, by field name -
        /// <see cref="MultiUserChat.WhoIsField"/> and the like.
        /// </param>
        /// <remarks>
        /// <b>Fetch, change, send the whole thing back.</b> Two round trips where
        /// one looks enough, and the one is wrong: a configuration form is the
        /// room's entire state, so a submit carrying only the changed field tells
        /// the service every other setting is now unset. A service that believes it
        /// resets the password, the member list and whether the room persists - and
        /// answers <c>result</c>, because nothing about the request was malformed.
        /// </remarks>
        /// <returns>
        /// Whether the room is now set the way it was asked for. <b>False when a
        /// field was not in the form</b>, and that case is worth the separate
        /// thought: a service that does not offer a setting has not refused
        /// anything, so the submit would succeed and the caller would believe a
        /// room is non-anonymous when nobody ever asked it to be. Nothing is sent
        /// then.
        /// </returns>
        public async Task<bool> ConfigureRoomAsync(JID                                  room,
                                                   IReadOnlyDictionary<string, string>  values,
                                                   CancellationToken                    CancellationToken = default)
        {

            var form = await FetchRoomConfigAsync(room, CancellationToken);

            if (form is null)
                return false;

            var submit = MultiUserChat.ConfigWith(form, values, out var missing);

            if (missing.Count > 0)
            {
                _logger.LogWarning("XEP-0045: {Room} offers no {Fields}, so it was left as it was",
                                   room, String.Join(", ", missing));
                return false;
            }

            var answer = await SendIqAsync(room.Bare, "set",
                                           MultiUserChat.ConfigSubmit(submit),
                                           CancellationToken);

            return answer?.Attr("type") == "result";

        }

        /// <summary>
        /// XEP-0045, section 10.2.1: makes a room show everybody's real address.
        /// </summary>
        /// <remarks>
        /// The one configuration this library has a reason of its own to make, and
        /// the reason is <see cref="OmemoRooms"/>: in a semi-anonymous room a
        /// participant sees nicknames, and one cannot encrypt to a nickname.
        ///
        /// <b>It changes what the room is, for everybody in it and from now on.</b>
        /// Whoever is in that room can see who everybody else really is - which is
        /// the price of being able to encrypt to them, and is not a price a client
        /// may pay on somebody's behalf without saying so.
        /// </remarks>
        public Task<bool> MakeRoomNonAnonymousAsync(JID                room,
                                                    CancellationToken  CancellationToken = default)

            => ConfigureRoomAsync(room,
                                  new Dictionary<string, string> {
                                      { MultiUserChat.WhoIsField, MultiUserChat.WhoIsAnyone }
                                  },
                                  CancellationToken);

        #endregion

        public async Task SendChatStateAsync(JID to, ChatState state)
        {
            await SendAsync($"<message to='{XmlEscaping.Escape(to.ToString())}' type='chat'>{state.ToXml()}</message>");
        }

        public async Task SendReceiptAsync(JID to, string messageId)
        {
            await SendAsync(ReceiptBuilder.CreateReceipt(to, messageId));
        }

        /// <summary>
        /// XEP-0333: Sends a chat marker
        /// </summary>
        public async Task SendChatMarkerAsync(JID to, string refMessageId, ChatMarkerType type)
        {
            await SendAsync(ChatMarkers.CreateMarker(to, refMessageId, type));
        }

        /// <summary>
        /// XEP-0199: Sends a ping
        /// </summary>
        public Task<TimeSpan?> PingAsync(JID? to = null, CancellationToken ct = default)
        {
            return Ping?.PingAsync(to, ct) ?? Task.FromResult<TimeSpan?>(null);
        }

        /// <summary>
        /// XEP-0030: Queries service discovery info
        /// </summary>
        public Task<DiscoInfo?> DiscoverInfoAsync(JID jid, CancellationToken ct = default)
        {
            return Disco?.QueryInfoAsync(jid, ct: ct) ?? Task.FromResult<DiscoInfo?>(null);
        }

        /// <summary>
        /// XEP-0030: Queries service discovery items
        /// </summary>
        public Task<DiscoItems?> DiscoverItemsAsync(JID jid, CancellationToken ct = default)
        {
            return Disco?.QueryItemsAsync(jid, ct: ct) ?? Task.FromResult<DiscoItems?>(null);
        }

        /// <summary>
        /// XEP-0198: Requests an ack from the server
        /// </summary>
        public Task RequestAckAsync()
        {
            return StreamManagement?.RequestAckAsync() ?? Task.CompletedTask;
        }

        public async Task SendRawAsync(string xml) => await SendAsync(xml);

        // Roster operations
        public async Task AddContactAsync(JID jid, string? name = null, IEnumerable<string>? groups = null)
        {

            await SendAsync(RosterStanzaBuilder.SetItem(jid, name, groups));

            // Before the subscribe goes out, not after: the answer can be back
            // before this method has returned, and a note taken too late is a note
            // the answer has already walked past. What it is for is in
            // Roster.NoteOwnSubscriptionRequest.
            Roster.NoteOwnSubscriptionRequest(jid);

            await SendAsync(RosterStanzaBuilder.Subscribe(jid));

        }

        public async Task RemoveContactAsync(JID jid) => await SendAsync(RosterStanzaBuilder.RemoveItem(jid));
        public async Task AcceptSubscriptionAsync(JID jid) => await SendAsync(RosterStanzaBuilder.Subscribed(jid));
        public async Task DenySubscriptionAsync(JID jid) => await SendAsync(RosterStanzaBuilder.Unsubscribed(jid));

        /// <summary>
        /// Cancels one's own subscription to the presence of a contact (RFC 6121,
        /// section 3.3).
        /// </summary>
        /// <remarks>
        /// The fourth of the four transitions from section 3 - and until D57 the
        /// only one this client could not offer, although the building block for it
        /// stood there and the server has mastered it since S3b. Whoever wants to
        /// get rid of the contact entirely takes
        /// <see cref="RemoveContactAsync"/>; here they stay in the roster, only
        /// their presence no longer comes.
        ///
        /// The difference to <see cref="DenySubscriptionAsync"/> is the direction:
        /// there it is about what the contact sees of me, here about what I see of
        /// them.
        /// </remarks>
        public async Task CancelSubscriptionAsync(JID jid) => await SendAsync(RosterStanzaBuilder.Unsubscribe(jid));
        #region PubSub (XEP-0060) - outgoing

        /// <summary>
        /// The identifier of the next PubSub request.
        /// </summary>
        /// <remarks>
        /// One per request, and therefore a counter. Until D71 every
        /// <c>subscribe</c> carried the same fixed identifier <c>pubsub-sub</c> - as
        /// long as nobody assigned the answers, that did not show; as soon as
        /// somebody does, the second request would get the answer to the first.
        /// </remarks>
        private Int32 _pubSubCounter;

        private String NextPubSubId()
            => $"pubsub-{Interlocked.Increment(ref _pubSubCounter)}";

        /// <summary>
        /// XEP-0060, section 6.1: Subscribes to a node and <b>waits for the
        /// answer</b>.
        /// </summary>
        /// <param name="service">
        /// The service or the account subscribed at; without one the PubSub service
        /// of one's own domain.
        /// </param>
        /// <returns>
        /// What the service has said - <b>together with its state</b> - or null on a
        /// rejection, on an answer without a promise and on silence.
        /// </returns>
        /// <remarks>
        /// <b>A <c>pending</c> is not a promise, but it is information.</b> Until
        /// D95 it was discarded and the caller got <c>null</c> - the same answer as
        /// to a rejection. That was right for the question "am I subscribed" and
        /// wrong for the question "what have I applied for": the identifier of the
        /// application comes from the service, and without it this client cannot
        /// assign the later promise to any question of its own.
        ///
        /// It is therefore entered, but as what it is.
        /// <see cref="PubSubManager.IsSubscribed"/> counts only what was promised -
        /// whoever booked a <c>pending</c> as a subscription waited for reports that
        /// have not even been decided on yet.
        /// </remarks>
        public async Task<PubSubSubscription?> PubSubSubscribeAsync(String             nodeId,
                                                                    JID?               service  = null,
                                                                    CancellationToken  ct       = default)
        {

            var target   = service ?? PubSub!.PubSubService;
            var id       = NextPubSubId();
            var answer   = await SendIqAsync(id, PubSubBuilder.Subscribe(target, nodeId, BareJid, id), ct,
                                             expectedFrom: target);

            if (answer is null)
            {
                _logger.LogWarning("PubSub: no answer to the subscribing to {Node} at {Service}", nodeId, target);
                return null;
            }

            if (answer.Attr("type") != "result")
            {
                _logger.LogWarning("PubSub: {Node} at {Service} refused: {Reason}",
                                   nodeId, target, DescribeRejection(answer));
                return null;
            }

            if (!PubSubSubscription.TryRead(answer, target, out var subscription))
            {
                _logger.LogWarning("PubSub: the answer to the subscribing to {Node} contains no promise", nodeId);
                return null;
            }

            // Only what the service knows: a state this client could not read has
            // become None at PubSubSubscription.StateOf - and a subscription that is
            // none does not belong in the bookkeeping.
            if (subscription!.State is not (PubSubSubscriptionState.Subscribed or PubSubSubscriptionState.Pending))
            {
                _logger.LogInformation("PubSub: {Node} at {Service} stands at {State} - not a subscription",
                                       nodeId, target, subscription.State);
                return null;
            }

            if (subscription.State == PubSubSubscriptionState.Pending)
                _logger.LogInformation("PubSub: {Node} at {Service} is applied for and not promised yet",
                                       nodeId, target);

            PubSub!.AddSubscription(subscription);

            return subscription;

        }

        /// <summary>
        /// XEP-0060, section 6.2: Ends a subscription.
        /// </summary>
        /// <param name="subId">
        /// Which subscription is meant. Without one this only works as long as there
        /// is exactly one.
        /// </param>
        /// <remarks>
        /// The <c>subid</c> from the promise goes along when there is one. It is
        /// prescribed as soon as a JID holds several subscriptions to the same node
        /// (section 6.2.3.1), and names the single one unambiguously too.
        ///
        /// <b>With several and without an identifier it is not even asked.</b> The
        /// service would refuse it with <c>&lt;subid-required/&gt;</c>; this client
        /// knows that itself. What it does not do is more important: pick one. That
        /// might end the wrong one, and the caller would take it for the one meant.
        ///
        /// The entry only falls after the <c>result</c>. Deleting it beforehand
        /// would be the same mistake as entering it beforehand, only the other way
        /// round: one would lose the reports of a subscription that still exists.
        /// </remarks>
        public async Task<Boolean> PubSubUnsubscribeAsync(String             nodeId,
                                                          JID?               service  = null,
                                                          String?            subId    = null,
                                                          CancellationToken  ct       = default)
        {

            if (!TryPickSubscription(nodeId, subId, service, out var target, out var used))
                return false;

            var id       = NextPubSubId();
            var answer   = await SendIqAsync(id,
                                             PubSubBuilder.Unsubscribe(target, nodeId, BareJid, id, used),
                                             ct,
                                             expectedFrom: target);

            if (answer is null || answer.Attr("type") != "result")
            {
                _logger.LogWarning("PubSub: {Node} at {Service} not unsubscribed: {Reason}",
                                   nodeId, target,
                                   answer is null ? "no answer" : DescribeRejection(answer));
                return false;
            }

            PubSub!.RemoveSubscription(nodeId, used);

            return true;

        }

        /// <summary>
        /// XEP-0060, section 5.6: Fetches one's own subscriptions from the service
        /// and takes them over into the bookkeeping.
        /// </summary>
        /// <returns>
        /// What the service says, or null on a rejection and on silence. <b>An empty
        /// list is something other than null</b>: it means "none", and the
        /// bookkeeping is emptied accordingly.
        /// </returns>
        /// <remarks>
        /// <b>The way out of the fix after a connection drop.</b> The bookkeeping of
        /// this client lives in memory and is created anew at every connection
        /// setup; the subscriptions continue to exist at the service. Without this
        /// request the client afterwards knows not a single identifier any more -
        /// and with several subscriptions to the same node cannot end any of them.
        ///
        /// It does <b>not</b> happen by itself: a client that spoke to a PubSub
        /// service unasked at every connection setup would send a request for a
        /// feature most never use - and against an address that possibly does not
        /// exist at all.
        /// </remarks>
        public async Task<IReadOnlyList<PubSubSubscription>?> PubSubGetSubscriptionsAsync(JID?               service  = null,
                                                                                          String?            nodeId   = null,
                                                                                          CancellationToken  ct       = default)
        {

            var target   = service ?? PubSub!.PubSubService;
            var id       = NextPubSubId();
            var answer   = await SendIqAsync(id, PubSubBuilder.GetSubscriptions(target, id, nodeId), ct,
                                             expectedFrom: target);

            if (answer is null || answer.Attr("type") != "result")
            {
                _logger.LogWarning("PubSub: the subscriptions at {Service} not read: {Reason}",
                                   target,
                                   answer is null ? "no answer" : DescribeRejection(answer));
                return null;
            }

            var list = answer.Child(PubSubSubscription.Namespace, "pubsub")
                            ?.Child(PubSubSubscription.Namespace, "subscriptions");

            if (list is null)
            {
                _logger.LogWarning("PubSub: the answer from {Service} contains no enumeration", target);
                return null;
            }

            var entries = list.Children(PubSubSubscription.Namespace, "subscription")
                              .Where (e => e.Attr("node") is not null)
                              .Select(e => new PubSubSubscription(e.Attr("node")!,
                                                                  target,
                                                                  e.Attr("subid"),
                                                                  PubSubSubscription.StateOf(e.Attr("subscription"))))
                              .Where (a => a.State == PubSubSubscriptionState.Subscribed)
                              .ToList();

            // A restriction to one node says nothing about the rest: what the
            // service was not supposed to enumerate must not count as ended here.
            if (nodeId is null)
                PubSub!.ReplaceSubscriptionsOf(target, entries);

            else
                foreach (var subscription in entries)
                    PubSub!.AddSubscription(subscription);

            return entries;

        }

        /// <summary>
        /// XEP-0060, section 5.7: Fetches one's own roles - what am I where?
        /// </summary>
        /// <returns>
        /// Per node the role, or null on a rejection and on silence.
        /// </returns>
        public async Task<IReadOnlyList<(String NodeId, PubSubAffiliation Affiliation)>?>
            PubSubGetAffiliationsAsync(JID? service = null, CancellationToken ct = default)

            => await ReadAffiliationsAsync(PubSubBuilder.GetAffiliations(service ?? PubSub!.PubSubService,
                                                                         NextPubSubId()),
                                           PubSubSubscription.Namespace, "node", ct);

        /// <summary>
        /// XEP-0060, section 8.9.1: Fetches, as the owner, the roles at a node.
        /// </summary>
        /// <returns>
        /// Per entry the JID and its role, or null - <b>because the node belongs to
        /// someone else, for instance.</b> That is not an empty list: "I do not
        /// know" and "there is nobody" are two answers.
        /// </returns>
        public async Task<IReadOnlyList<(String Jid, PubSubAffiliation Affiliation)>?>
            PubSubGetNodeAffiliationsAsync(String             nodeId,
                                           JID?               service  = null,
                                           CancellationToken  ct       = default)

            => await ReadAffiliationsAsync(PubSubBuilder.GetNodeAffiliations(service ?? PubSub!.PubSubService,
                                                                             nodeId, NextPubSubId()),
                                           PubSubBuilder.OwnerNamespace, "jid", ct);

        /// <summary>
        /// XEP-0060, section 8.9.2: Sets, as the owner, a role.
        /// </summary>
        public async Task<Boolean> PubSubSetAffiliationAsync(String             nodeId,
                                                             JID                jid,
                                                             PubSubAffiliation  affiliation,
                                                             JID?               service  = null,
                                                             CancellationToken  ct       = default)

            => await PubSubRequestAsync(PubSubBuilder.SetAffiliation(service ?? PubSub!.PubSubService,
                                                                     nodeId, NextPubSubId(), jid,
                                                                     PubSubAffiliations.NameOf(affiliation)),
                                        "setting a role", nodeId, ct);

        /// <summary>
        /// XEP-0060, section 8.8.1: Fetches, as the owner, the subscribers of a
        /// node.
        /// </summary>
        /// <returns>
        /// Per entry the JID, the identifier and the state, or null on a rejection
        /// and on silence - <b>because the node belongs to someone else, for
        /// instance</b>. That is not an empty list: "I do not know" and "there is
        /// nobody" are two answers.
        /// </returns>
        /// <remarks>
        /// <b>The state is read strictly here, unlike in one's own promise.</b>
        /// There an unknown name as "not subscribed" is the cautious assumption:
        /// whoever wrongly considers themselves not subscribed asks again. Here the
        /// same leniency would be the opposite of cautious - the owner would take a
        /// subscriber the service carries for absent, and might remove another one
        /// in their place. An unreadable entry therefore makes the whole list fail,
        /// as with the roles.
        /// </remarks>
        public async Task<IReadOnlyList<(String Jid, String? SubId, PubSubSubscriptionState State)>?>
            PubSubGetNodeSubscribersAsync(String             nodeId,
                                          JID?               service  = null,
                                          CancellationToken  ct       = default)
        {

            var target   = service ?? PubSub!.PubSubService;
            var id       = NextPubSubId();
            var answer   = await SendIqAsync(id, PubSubBuilder.GetNodeSubscriptions(target, nodeId, id), ct,
                                             expectedFrom: target);

            if (answer is null || answer.Attr("type") != "result")
            {
                _logger.LogWarning("PubSub: the subscribers of {Node} not read: {Reason}",
                                   nodeId,
                                   answer is null ? "no answer" : DescribeRejection(answer));
                return null;
            }

            var list = answer.Child(PubSubBuilder.OwnerNamespace, "pubsub")
                            ?.Child(PubSubBuilder.OwnerNamespace, "subscriptions");

            if (list is null)
            {
                _logger.LogWarning("PubSub: the answer about {Node} contains no subscriber list", nodeId);
                return null;
            }

            var entries = new List<(String, String?, PubSubSubscriptionState)>();

            foreach (var entry in list.Children(PubSubBuilder.OwnerNamespace, "subscription"))
            {

                if (entry.Attr("jid") is not String who ||
                    !PubSubSubscription.TryReadState(entry.Attr("subscription"), out var state))
                {
                    _logger.LogWarning("PubSub: unreadable entry in the subscriber list: {Entry}", entry);
                    return null;
                }

                // The identifier may be missing - a service does not have to hand
                // one out as long as there is only one (section 12.19).
                entries.Add((who, entry.Attr("subid"), state));

            }

            return entries;

        }

        /// <summary>
        /// XEP-0060, section 8.8.2: Ends, as the owner, a subscription to a node of
        /// one's own.
        /// </summary>
        /// <param name="subId">
        /// A particular subscription, or null for all of this JID at this node.
        /// </param>
        public async Task<Boolean> PubSubRemoveSubscriberAsync(String             nodeId,
                                                               JID                jid,
                                                               String?            subId    = null,
                                                               JID?               service  = null,
                                                               CancellationToken  ct       = default)

            => await PubSubRequestAsync(PubSubBuilder.RemoveSubscriber(service ?? PubSub!.PubSubService,
                                                                        nodeId, NextPubSubId(), jid, subId),
                                        "removing a subscriber", nodeId, ct);

        /// <summary>
        /// Reads a role list - both look the same, only the namespace and the
        /// identifying attribute differ.
        /// </summary>
        /// <remarks>
        /// <b>An entry with an unknown role makes the whole list fail</b>, instead
        /// of being silently missing. A list from which individual lines disappear
        /// is worse than none: whoever looks at it takes someone for without rights
        /// who is not.
        /// </remarks>
        private async Task<IReadOnlyList<(String, PubSubAffiliation)>?> ReadAffiliationsAsync(String             iq,
                                                                                              String             ns,
                                                                                              String             key,
                                                                                              CancellationToken  ct)
        {

            // Parsed once and asked twice. The identifier was already read back out
            // of the finished XML rather than made up a second time; the address it
            // goes to is read from the same place and for the same reason, so that
            // what is waited for cannot drift from what was sent.
            var request  = XElement.Parse(iq);
            var id       = request.Attr("id")!;
            var answer   = await SendIqAsync(id, iq, ct, expectedFrom: JID.TryParse(request.Attr("to")));

            if (answer is null || answer.Attr("type") != "result")
            {
                _logger.LogWarning("PubSub: the roles not read: {Reason}",
                                   answer is null ? "no answer" : DescribeRejection(answer));
                return null;
            }

            var list = answer.Child(ns, "pubsub")?.Child(ns, "affiliations");

            if (list is null)
            {
                _logger.LogWarning("PubSub: the answer contains no role list");
                return null;
            }

            var entries = new List<(String, PubSubAffiliation)>();

            foreach (var entry in list.Children(ns, "affiliation"))
            {

                if (entry.Attr(key) is not String who ||
                    !PubSubAffiliations.TryRead(entry.Attr("affiliation"), out var role))
                {
                    _logger.LogWarning("PubSub: unreadable entry in the role list: {Entry}", entry);
                    return null;
                }

                entries.Add((who, role));

            }

            return entries;

        }

        /// <summary>
        /// XEP-0060, section 6.3.1: Fetches the settings of a subscription.
        /// </summary>
        /// <returns>
        /// What the service says, or null on a rejection and on silence.
        /// </returns>
        /// <remarks>
        /// <b>It is asked even when the settings already stand in one's own
        /// bookkeeping.</b> There stands what this client has set - another device
        /// of the same account may have reconfigured the same subscription in the
        /// meantime, and then one's own entry would be a memory and not a piece of
        /// information.
        /// </remarks>
        public async Task<PubSubSubscriptionOptions?> PubSubGetOptionsAsync(String             nodeId,
                                                                            JID?               service  = null,
                                                                            String?            subId    = null,
                                                                            CancellationToken  ct       = default)
        {

            if (!TryPickSubscription(nodeId, subId, service, out var target, out var used))
                return null;

            var id       = NextPubSubId();
            var answer   = await SendIqAsync(id, PubSubBuilder.GetOptions(target, nodeId, BareJid, id, used), ct,
                                             expectedFrom: target);

            if (answer is null || answer.Attr("type") != "result")
            {
                _logger.LogWarning("PubSub: settings of {Node} at {Service} not read: {Reason}",
                                   nodeId, target,
                                   answer is null ? "no answer" : DescribeRejection(answer));
                return null;
            }

            var form = answer.Child(PubSubSubscription.Namespace, "pubsub")
                            ?.Child(PubSubSubscription.Namespace, "options")
                            ?.Child(PubSubSubscriptionOptions.DataFormNamespace, "x");

            if (form is null || !PubSubSubscriptionOptions.TryReadForm(form, out var options))
            {
                _logger.LogWarning("PubSub: the answer about the settings of {Node} contains no readable form",
                                   nodeId);
                return null;
            }

            PubSub!.SetOptions(nodeId, used, options!);

            return options;

        }

        /// <summary>
        /// XEP-0060, section 6.3.5: Configures a subscription.
        /// </summary>
        /// <remarks>
        /// It is noted down only after the <c>result</c>. A refused wish as the
        /// state in force would be the same mistake as a subscription entered before
        /// the promise - only one level down.
        /// </remarks>
        public async Task<Boolean> PubSubSetOptionsAsync(String                     nodeId,
                                                         PubSubSubscriptionOptions  options,
                                                         JID?                    service  = null,
                                                         String?                    subId    = null,
                                                         CancellationToken          ct       = default)
        {

            if (!TryPickSubscription(nodeId, subId, service, out var target, out var used))
                return false;

            var id       = NextPubSubId();
            var answer   = await SendIqAsync(id,
                                             PubSubBuilder.SetOptions(target, nodeId, BareJid, id, used,
                                                                      options.ToSubmit()
                                                                             .ToString(SaveOptions.DisableFormatting)),
                                             ct,
                                             expectedFrom: target);

            if (answer is null || answer.Attr("type") != "result")
            {
                _logger.LogWarning("PubSub: settings of {Node} at {Service} not set: {Reason}",
                                   nodeId, target,
                                   answer is null ? "no answer" : DescribeRejection(answer));
                return false;
            }

            PubSub!.SetOptions(nodeId, used, options);

            return true;

        }

        /// <summary>
        /// Works out which subscription is meant and where the request goes.
        /// </summary>
        /// <returns>
        /// false when there are several and no identifier says which - then it is
        /// not even asked. The same rule as when unsubscribing, and for the same
        /// reason: the client does not pick one.
        /// </returns>
        private Boolean TryPickSubscription(String       nodeId,
                                            String?      subId,
                                            JID?         service,
                                            out JID      target,
                                            out String?  usedSubId)
        {

            var subscriptions = PubSub!.SubscriptionsOf(nodeId);

            target     = service ?? PubSub!.PubSubService;
            usedSubId  = subId;

            if (subId is null && subscriptions.Count > 1)
            {
                _logger.LogWarning("PubSub: {Count} subscriptions to {Node} - without a subid there is no saying which one is meant",
                                   subscriptions.Count, nodeId);
                return false;
            }

            var meant = subId is not null
                            ? subscriptions.FirstOrDefault(a => String.Equals(a.SubId, subId, StringComparison.Ordinal))
                            : subscriptions.FirstOrDefault();

            target     = service ?? meant?.ServiceJid ?? PubSub!.PubSubService;
            usedSubId  = subId ?? meant?.SubId;

            return true;

        }

        /// <summary>
        /// XEP-0060, section 7.1: Publishes an item.
        /// </summary>
        public async Task<Boolean> PubSubPublishAsync(String             nodeId,
                                                      String             itemId,
                                                      String             payload,
                                                      JID?               service  = null,
                                                      CancellationToken  ct       = default)

            => await PubSubRequestAsync(PubSubBuilder.Publish(service ?? PubSub!.PubSubService,
                                                              nodeId, itemId, payload, NextPubSubId()),
                                        "publishing", nodeId, ct);

        /// <summary>
        /// XEP-0060, section 8.1: Creates a node, optionally right away with its
        /// settings.
        /// </summary>
        /// <remarks>
        /// Creating and configuring in one go, because two steps would have a gap:
        /// between the creating and the configuring the node would stand open, and
        /// whoever asks during that time gets in.
        /// </remarks>
        public async Task<Boolean> PubSubCreateNodeAsync(String                    nodeId,
                                                         PubSubNodeConfiguration?  configuration  = null,
                                                         JID?                   service        = null,
                                                         CancellationToken         ct             = default)

            => await PubSubRequestAsync(PubSubBuilder.CreateNode(service ?? PubSub!.PubSubService,
                                                                 nodeId, NextPubSubId(),
                                                                 configuration?.ToSubmit()
                                                                               .ToString(SaveOptions.DisableFormatting)),
                                        "creating", nodeId, ct);

        /// <summary>
        /// XEP-0060, section 8.2.1: Fetches the settings of a node.
        /// </summary>
        /// <returns>
        /// What the service says, or null on a rejection and on silence - and also
        /// when there is nothing in the offer this client understands.
        /// </returns>
        public async Task<PubSubNodeConfiguration?> PubSubGetNodeConfigAsync(String             nodeId,
                                                                             JID?               service  = null,
                                                                             CancellationToken  ct       = default)
        {

            var target   = service ?? PubSub!.PubSubService;
            var id       = NextPubSubId();
            var answer   = await SendIqAsync(id, PubSubBuilder.GetNodeConfig(target, nodeId, id), ct,
                                             expectedFrom: target);

            if (answer is null || answer.Attr("type") != "result")
            {
                _logger.LogWarning("PubSub: settings of the node {Node} at {Service} not read: {Reason}",
                                   nodeId, target,
                                   answer is null ? "no answer" : DescribeRejection(answer));
                return null;
            }

            var form = answer.Child(PubSubBuilder.OwnerNamespace, "pubsub")
                            ?.Child(PubSubBuilder.OwnerNamespace, "configure")
                            ?.Child(DataForm.Namespace, "x");

            if (form is null || !PubSubNodeConfiguration.TryReadForm(form, out var configuration))
            {
                _logger.LogWarning("PubSub: the answer about the node {Node} contains no readable form", nodeId);
                return null;
            }

            return configuration;

        }

        /// <summary>
        /// XEP-0060, section 8.2.4: Configures a node.
        /// </summary>
        public async Task<Boolean> PubSubConfigureNodeAsync(String                   nodeId,
                                                            PubSubNodeConfiguration  configuration,
                                                            JID?                  service  = null,
                                                            CancellationToken        ct       = default)

            => await PubSubRequestAsync(PubSubBuilder.SetNodeConfig(service ?? PubSub!.PubSubService,
                                                                    nodeId, NextPubSubId(),
                                                                    configuration.ToSubmit()
                                                                                 .ToString(SaveOptions.DisableFormatting)),
                                        "configuring", nodeId, ct);

        /// <summary>
        /// XEP-0060, section 8.6.2: Answers an application for a subscription.
        /// </summary>
        /// <param name="request">The application as it was presented.</param>
        /// <param name="allow">Agree or refuse.</param>
        /// <remarks>
        /// <b>The application goes back the way it came</b> - with the node, the
        /// applicant and the identifier. Getting them made up or left out would be
        /// indistinguishable, for the service, from the answer to a different
        /// application; the same JID may ask several times.
        ///
        /// Without an answer from the service: a message is not answered. Whether it
        /// took effect is said by the subscriber list - or by the report that
        /// arrives at the applicant.
        /// </remarks>
        public async Task PubSubAnswerSubscriptionRequestAsync(PubSubSubscribeAuthorization  request,
                                                               Boolean                       allow,
                                                               JID?                       service  = null)
        {

            var target = service ?? PubSub!.PubSubService;

            await SendAsync($"<message to='{XmlEscaping.Escape(target.ToString())}'>" +
                            (request with { Allow = allow }).ToSubmit()
                                                            .ToString(SaveOptions.DisableFormatting) +
                            "</message>");

        }

        /// <summary>
        /// XEP-0060, section 7.2: Retracts a single item.
        /// </summary>
        /// <remarks>
        /// <b>The bookkeeping stays untouched</b>, and that from two directions: the
        /// node continues to exist, and so does every subscription to it - and what
        /// this client has of the item, it does not carry. What it carries are
        /// subscriptions; the items lie at the service.
        /// </remarks>
        public async Task<Boolean> PubSubRetractAsync(String             nodeId,
                                                      String             itemId,
                                                      JID?               service  = null,
                                                      CancellationToken  ct       = default)

            => await PubSubRequestAsync(PubSubBuilder.Retract(service ?? PubSub!.PubSubService,
                                                              nodeId, itemId, NextPubSubId()),
                                        "retracting", nodeId, ct);

        /// <summary>
        /// XEP-0060, section 8.4: Deletes a node.
        /// </summary>
        /// <remarks>
        /// <b>Afterwards one's own subscription to it is gone too</b>, and this
        /// client has to strike it out itself: the report per section 8.4.2 goes to
        /// everyone except the one who deleted. Whoever relied on it would be the
        /// only one left holding an entry about a node they removed themselves.
        /// </remarks>
        public async Task<Boolean> PubSubDeleteNodeAsync(String             nodeId,
                                                         JID?               service  = null,
                                                         CancellationToken  ct       = default)
        {

            var target = service ?? PubSub!.PubSubService;

            if (!await PubSubRequestAsync(PubSubBuilder.DeleteNode(target, nodeId, NextPubSubId()),
                                          "deleting", nodeId, ct))
            {
                return false;
            }

            PubSub!.RemoveSubscriptionsOf(nodeId, target);

            return true;

        }

        /// <summary>
        /// XEP-0060, section 8.5: Purges a node.
        /// </summary>
        /// <remarks>
        /// And leaves the bookkeeping alone: the node continues to exist, the
        /// subscription to it as well - the next publication comes to the same
        /// address.
        /// </remarks>
        public async Task<Boolean> PubSubPurgeNodeAsync(String             nodeId,
                                                        JID?               service  = null,
                                                        CancellationToken  ct       = default)

            => await PubSubRequestAsync(PubSubBuilder.PurgeNode(service ?? PubSub!.PubSubService,
                                                                 nodeId, NextPubSubId()),
                                        "purging", nodeId, ct);

        /// <summary>
        /// Sends a PubSub request and reports whether the service agreed.
        /// </summary>
        /// <remarks>
        /// The identifier already stands in the finished XML - which is why it is
        /// read back out here instead of handed out anew. Two places that make up an
        /// identifier will at some point make up two different ones.
        /// </remarks>
        private async Task<Boolean> PubSubRequestAsync(String             iq,
                                                       String             what,
                                                       String             nodeId,
                                                       CancellationToken  ct)
        {

            // Parsed once and asked twice. The identifier was already read back out
            // of the finished XML rather than made up a second time; the address it
            // goes to is read from the same place and for the same reason, so that
            // what is waited for cannot drift from what was sent.
            var request  = XElement.Parse(iq);
            var id       = request.Attr("id")!;
            var answer   = await SendIqAsync(id, iq, ct, expectedFrom: JID.TryParse(request.Attr("to")));

            if (answer is null || answer.Attr("type") != "result")
            {
                _logger.LogWarning("PubSub: {What} in {Node} failed: {Reason}",
                                   what, nodeId,
                                   answer is null ? "no answer" : DescribeRejection(answer));
                return false;
            }

            return true;

        }

        #endregion

        /// <summary>
        /// XEP-0060, section 6.5: Fetches the items of a node.
        /// </summary>
        /// <returns>
        /// The items, or null on a rejection and on silence. An empty list is
        /// something else: the node was reachable and had nothing.
        /// </returns>
        /// <remarks>
        /// Until D71 this method sent the request off and was done. The answer
        /// arrived, was assigned to no waiting party and fell out of the reception -
        /// the items it was about, nobody ever saw.
        /// </remarks>
        public async Task<IReadOnlyList<PubSubItem>?> PubSubGetItemsAsync(String             nodeId,
                                                                          Int32?             maxItems  = null,
                                                                          JID?            service   = null,
                                                                          CancellationToken  ct        = default)
        {

            var target   = service ?? PubSub!.PubSubService;
            var id       = NextPubSubId();
            var answer   = await SendIqAsync(id, PubSubBuilder.GetItems(target, nodeId, maxItems, id), ct,
                                             expectedFrom: target);

            if (answer is null || answer.Attr("type") != "result")
            {
                _logger.LogWarning("PubSub: {Node} at {Service} not retrieved: {Reason}",
                                   nodeId, target,
                                   answer is null ? "no answer" : DescribeRejection(answer));
                return null;
            }

            var items = answer.Child(PubSubSubscription.Namespace, "pubsub")
                             ?.Child(PubSubSubscription.Namespace, "items");

            if (items is null)
                return null;

            return [.. items.Children(PubSubSubscription.Namespace, "item")
                            .Where (item => item.Attr("id") is not null)
                            .Select(item => new PubSubItem(item.Attr("id")!,
                                                           items.Attr("node") ?? nodeId,
                                                           String.Concat(item.Nodes())))];

        }

        // ===== HELPERS =====

        private string GenerateMessageId() => $"msg-{Interlocked.Increment(ref _messageIdCounter)}-{Guid.NewGuid():N}";

        // ExtractAttribute, ExtractAttributeValue and ExtractElement have been
        // dropped. They found attributes and elements somewhere in the text instead
        // of at the element meant, demanded a <body> without attributes and returned
        // entities raw. The replacement are the extension methods in
        // StanzaExtensions, which work on the parsed XElement.

        // ExtractSaslMechanisms has been dropped; the negotiation now reads through
        // StreamNegotiation from the parsed <features/>.

        private static SubscriptionState ParseSubscription(string? sub) => sub switch
        {
            "to" => SubscriptionState.To,
            "from" => SubscriptionState.From,
            "both" => SubscriptionState.Both,
            "remove" => SubscriptionState.Remove,
            _ => SubscriptionState.None
        };

        /// <summary>
        /// Tears the connection down without a close handshake - simulates a network
        /// outage and triggers the reconnect.
        /// </summary>
        /// <remarks>
        /// The counterpart to <c>XMPPSession.Kill()</c> on the server side. For a
        /// run against a <b>foreign</b> peer there is no other way: there the
        /// session cannot be cut from the other side, and a proper
        /// <see cref="DisconnectAsync"/> is precisely not what is to be checked - a
        /// stream that said goodbye is not resumed.
        ///
        /// <c>Abort</c> and not <c>CloseAsync</c>: only that lays the socket down
        /// without sending a close frame.
        /// </remarks>
        public void KillConnection()
            => _webSocket?.Abort();

        public async Task DisconnectAsync()
        {

            _intentionalDisconnect = true;

            // Before anything else: an attempt waiting for its turn would otherwise
            // take it after this method has returned, and sign the account in again
            // behind the back of whoever just signed it out.
            await StopConnectingAsync();

            // Close the stream cleanly first, then cancel: SendAsync uses the token
            // of the connection, an earlier cancel would prevent the <close/>.
            try
            {
                var webSocket = _webSocket;

                if (webSocket?.State == WebSocketState.Open)
                {
                    await SendAsync("<close xmlns='urn:ietf:params:xml:ns:xmpp-framing'/>");

                    await CloseWebSocketAsync(webSocket, WebSocketCloseStatus.NormalClosure, "Goodbye");
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Error while closing the connection (ignored)");
            }

            await ShutdownConnectionAsync();

            await SetStateAsync(ConnectionState.Disconnected);

        }

        public async ValueTask DisposeAsync()
        {
            await DisconnectAsync();

            Upload?.Dispose();

            _sendLock.Dispose();
        }

    }

}
