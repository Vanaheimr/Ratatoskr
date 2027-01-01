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

using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Xml.Linq;

using Microsoft.Extensions.Logging;

using org.GraphDefined.Vanaheimr.Illias;
using org.GraphDefined.Vanaheimr.Hermod;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr
{

#region (delegate) OnOmemoBundleChangedDelegate

    /// <summary>
    /// XEP-0384: our own bundle has changed and belongs published anew.
    /// </summary>
    public delegate Task OnOmemoBundleChangedDelegate(DateTimeOffset     Timestamp,
                                                      OmemoManager       Sender,
                                                      CancellationToken  CancellationToken);

#endregion


    /// <summary>
    /// A device that has written before reports with a <b>different</b> identity
    /// key.
    /// </summary>
    /// <param name="Jid">Whom the device belongs to.</param>
    /// <param name="DeviceId">Which device.</param>
    /// <param name="KnownKey">The key on file, which stays on file.</param>
    /// <param name="OfferedKey">The key that has just turned up, and is refused.</param>
    /// <remarks>
    /// <b>There are exactly two explanations, and from here they look the same.</b>
    /// The human being has set their device up anew, or somebody is pushing in
    /// between. Which is why this is a report and not a decision: the message that
    /// carried it is refused, the old record stands, and whoever is listening gets
    /// to say so to somebody who can ask through another channel.
    ///
    /// Both fingerprints travel with it, because the one question worth asking has
    /// to be askable: <i>is the key you have now the one I have on file?</i>
    /// </remarks>
    public sealed record OmemoIdentityChanged(JID     Jid,
                                              UInt32  DeviceId,
                                              Byte[]  KnownKey,
                                              Byte[]  OfferedKey)
    {

        /// <summary>
        /// The fingerprint this device had - the one somebody may have compared.
        /// </summary>
        public String KnownFingerprint
            => Convert.ToHexString(KnownKey).ToLowerInvariant();

        /// <summary>
        /// The fingerprint it reports with now.
        /// </summary>
        public String OfferedFingerprint
            => Convert.ToHexString(OfferedKey).ToLowerInvariant();

    }

    /// <summary>
    /// XEP-0384: a known device reports with a different identity key - and its
    /// message was refused.
    /// </summary>
    public delegate Task OnOmemoIdentityChangedDelegate(DateTimeOffset        Timestamp,
                                                        OmemoManager          Sender,
                                                        OmemoIdentityChanged  Change,
                                                        CancellationToken     CancellationToken);

    /// <summary>
    /// An empty OMEMO message is to be sent - one that carries nothing but the
    /// ratchet (XEP-0384, section 5.5.3).
    /// </summary>
    /// <param name="Timestamp">When it was written.</param>
    /// <param name="Sender">The manager.</param>
    /// <param name="To">Whose device it is for - a bare address.</param>
    /// <param name="Message">The message, with a key for that one device.</param>
    /// <param name="CancellationToken">A token to cancel the handling.</param>
    public delegate Task OnOmemoEmptyMessageDelegate(DateTimeOffset         Timestamp,
                                                     OmemoManager           Sender,
                                                     JID                    To,
                                                     OmemoEncryptedElement  Message,
                                                     CancellationToken      CancellationToken);

    /// <summary>
    /// What came out of the encryption for a single device.
    /// </summary>
    /// <param name="Jid">Whom it belongs to.</param>
    /// <param name="DeviceId">
    /// Which device - or 0 for an entry about the whole account, which is what
    /// there is to say when the devices never came to be known.
    /// </param>
    /// <param name="Reason">Why it was skipped.</param>
    /// <param name="NoOmemoThere">
    /// Whether this entry is the account having been <b>shown</b> to publish no
    /// OMEMO device at all.
    /// </param>
    /// <remarks>
    /// <b>Why that last one is a field and not a reading of the reason.</b> A
    /// caller writing a one-to-one message has exactly one decision left when the
    /// encryption reached nobody: send it in the clear instead, or refuse. Sending
    /// in the clear is right for the recipient who does no OMEMO - most of the
    /// world - and is the plain downgrade for every other case, among them a
    /// server that did not answer, a bundle that did not verify and a device whose
    /// identity key has changed. Only the server saying "there is no such node"
    /// settles it, so only that entry carries this.
    /// </remarks>
    public sealed record OmemoSkippedDevice(JID      Jid,
                                            UInt32   DeviceId,
                                            String   Reason,
                                            Boolean  NoOmemoThere = false);

    /// <summary>
    /// An encrypted message that has gone out.
    /// </summary>
    /// <param name="MessageId">
    /// The id of the stanza, or <b>null where nothing went out</b>. Not a detail
    /// either way: a delivery receipt (XEP-0184) and a read marker (XEP-0333) are
    /// answers <i>about this message</i>, so a caller that does not know its id can
    /// neither match them nor correct it later - and a caller handed an id for a
    /// stanza that was never on the wire writes that id into its history.
    /// </param>
    /// <param name="Skipped">
    /// The devices that cannot read it - <b>empty means everyone can</b>.
    /// </param>
    /// <param name="Readable">
    /// Whether at least one device of the recipient got a key.
    /// </param>
    /// <param name="NoOmemoThere">
    /// Whether the recipient has been <b>shown</b> to publish no OMEMO device:
    /// their server answered, and what it answered was that there is nothing.
    /// </param>
    /// <param name="Legacy">
    /// Whether a device of the recipient was written to in the older version of
    /// OMEMO. Then what the message answers or corrects went out in the clear.
    /// </param>
    /// <remarks>
    /// <see cref="Readable"/> is kept apart from an empty <see cref="Skipped"/>,
    /// and the difference is the one that matters to whoever wrote the message: one
    /// device of four missing is a message that arrived, none of three is a message
    /// that went out and nobody can open. The second is what writing to somebody
    /// who does not do OMEMO at all looks like, and it has to be distinguishable
    /// from success.
    ///
    /// <b><see cref="NoOmemoThere"/> is the second half of that, and it is the one
    /// a fallback has to hang on.</b> An unreadable message says that nobody could
    /// be written to; only this says whether that was the recipient's answer.
    /// Nothing came back, the bundle did not verify, the identity key has changed,
    /// the only device is one this side will not write to - in all of them the
    /// message is unreadable and the recipient has been shown nothing at all, and
    /// a sender who falls back to the clear there hands whoever arranged it the
    /// plaintext. It is false in every one of those, and false is the cautious
    /// value: whoever ignores it refuses a message now and then, whoever acts on
    /// <see cref="Readable"/> alone downgrades.
    ///
    /// Meaningless while <see cref="Readable"/> is true. The question it answers
    /// only arises for a message that reached nobody.
    ///
    /// <b>What nobody can read is not sent</b>, and that ties the two values
    /// together: <see cref="MessageId"/> is null in exactly those cases where
    /// <see cref="Readable"/> is false. A header without a single key is not a
    /// message anybody can do anything with - the far side reports an OMEMO
    /// message with no key for its device - and a sender that then falls back to
    /// the clear has sent them both.
    /// </remarks>
    public sealed record OmemoSent(String?                            MessageId,
                                   IReadOnlyList<OmemoSkippedDevice>  Skipped,
                                   Boolean                            Readable,
                                   Boolean                            NoOmemoThere = false,
                                   Boolean                            Legacy       = false);

    /// <summary>
    /// A decrypted message.
    /// </summary>
    /// <param name="Content">The content of the SCE envelope.</param>
    /// <param name="SenderDeviceId">Which device it came from.</param>
    /// <param name="Trust">How this device is classified.</param>
    /// <param name="IdentityCheck">Whether its key is new, known or a different one.</param>
    /// <param name="EnvelopeFrom">
    /// The sender <b>out of the encrypted envelope</b> - not the one from the
    /// stanza. Null where the version has no envelope.
    /// </param>
    /// <param name="Protocol">Which version of OMEMO it came in.</param>
    /// <remarks>
    /// Keeping the two senders apart is the point of the affix from XEP-0420: the
    /// outer one can be changed by anybody, the inner one cannot. They are compared
    /// when decrypting; here the inner one stands, so that a caller can also see
    /// the check and does not merely have to trust it.
    /// </remarks>
    public sealed record OmemoDecrypted(IReadOnlyList<XElement>  Content,
                                        UInt32                   SenderDeviceId,
                                        OmemoTrust               Trust,
                                        OmemoIdentityCheck       IdentityCheck,
                                        JID?                     EnvelopeFrom,
                                        OmemoProtocol?           Protocol = null)
    {

        /// <summary>
        /// Whether it came in the older version of OMEMO. Then only the text was
        /// encrypted, and no sender is named inside.
        /// </summary>
        public Boolean IsLegacy
            => ReferenceEquals(Protocol, OmemoProtocol.Legacy);

    }

    /// <summary>
    /// Brings together what the stages before have built: key material, X3DH,
    /// ratchets, wire format, PEP and storage.
    /// </summary>
    /// <remarks>
    /// <b>The hardest question here is not the encrypting but what happens with a
    /// device it does not work for.</b> A contact has four devices, one of them has
    /// no fetchable bundle. Three answers are possible, and only one is usable:
    ///
    /// <list type="bullet">
    /// <item><b>Do not send at all.</b> Then a single broken device makes the human
    ///       being unreachable - and they never learn why nobody writes to them any
    ///       more.</item>
    /// <item><b>Send unencrypted.</b> That is the worst one: the sender believes
    ///       they have encrypted. An attacker who makes a bundle unreachable
    ///       thereby gets the plaintext.</item>
    /// <item><b>Encrypted to all the rest, and say who is missing.</b> That is what
    ///       this class does - <see cref="OmemoEncryptionResult.Skipped"/> names
    ///       every skipped device together with the reason.</item>
    /// </list>
    ///
    /// <b>The same question about a whole account has the same answer</b>, and it
    /// took longer to see. A contact with no fetchable device list at all leaves
    /// nothing to encrypt to, so the middle answer above is the one that offers
    /// itself - and it is as wrong there as it is for the fourth device, with one
    /// exception: the contact who does no OMEMO and whose server says so. Most of
    /// the world is that contact, which is why the exception has to exist, and
    /// <see cref="OmemoSent.NoOmemoThere"/> is that exception and nothing beside
    /// it.
    ///
    /// <b>One's own further devices belong with it</b>, otherwise one's own
    /// computer does not see what one's own telephone has written. One's own
    /// <i>device itself</i> does not: it would have to keep a session with itself.
    /// </remarks>
    public sealed class OmemoManager
    {

        #region Data

        private readonly IOmemoStore                                _store;
        private readonly JID                                        _ownBareJid;
        private readonly Func<JID, Task<(OmemoDeviceList? List, PepLookup Lookup)>>      _fetchDeviceList;
        private readonly Func<JID, UInt32, Task<(OmemoBundle? Bundle, PepLookup Lookup)>> _fetchBundle;
        private readonly ILogger?                                   _logger;

        /// <summary>
        /// The manager of the same device for the other version of OMEMO.
        /// </summary>
        private          OmemoManager?                              _otherVersion;
        private readonly Lock                                       _lock = new();

        /// <summary>
        /// One gate per session, so that a ratchet step is never begun twice at
        /// once. Keyed by bare JID and device, because that is the granularity a
        /// ratchet has - a single gate for everything would let one unreachable
        /// bundle hold up the messages to everybody else for ten seconds.
        /// </summary>
        private readonly Dictionary<String, SemaphoreSlim>          _sessionGates = new();

        #endregion

        #region Events

        /// <summary>
        /// One's own bundle has changed and belongs published anew.
        /// </summary>
        /// <remarks>
        /// Raised when an incoming key exchange has used up a prekey and the stock
        /// has been filled back up. Whoever listens has the connection and can
        /// publish; this class has a store and no server.
        /// </remarks>
        public event OnOmemoBundleChangedDelegate? OnBundleChanged;

        /// <summary>
        /// A known device reports with a different identity key.
        /// </summary>
        /// <remarks>
        /// <b>The one alarm blind trust exists for, and until now it was a line in
        /// a log.</b> Trusting a new device without a comparison is a deliberate
        /// trade - a procedure that demands a fingerprint before the first message
        /// does not get followed, and unused encryption protects nobody. What
        /// carries that trade is the promise that a <i>change</i> afterwards is
        /// noticed. The change was detected all along and the message correctly
        /// refused; nothing said so outwards, so from the outside the device simply
        /// went quiet, which is the shape of the failure this was meant to prevent.
        ///
        /// Raised on the path where the key is seen, which is the key exchange:
        /// only a message that builds a session brings an identity key along at
        /// all. Once per such message, and not once per conversation, so a listener
        /// that wants to say it only once keeps that decision itself.
        /// </remarks>
        public event OnOmemoIdentityChangedDelegate? OnIdentityChanged;

        /// <summary>
        /// The counter from which on a message is answered with a heartbeat
        /// (XEP-0384, section 6).
        /// </summary>
        public const UInt32 HeartbeatThreshold = 53;

        /// <summary>
        /// An empty message has been written and wants to be sent.
        /// </summary>
        /// <remarks>
        /// Two occasions, both out of XEP-0384, section 6:
        ///
        /// <list type="bullet">
        /// <item><b>A session has come out of a key exchange.</b> Its sender repeats
        ///       the exchange until something comes back, and somebody who only
        ///       reads would leave it at that for good.</item>
        /// <item><b>The other side has written 53 messages without an answer.</b>
        ///       All of them hang on one ratchet key, and a new one needs a message
        ///       from here. Whoever only listens would take the ratchet's
        ///       self-healing away from the one who talks.</item>
        /// </list>
        ///
        /// <b>Without a listener none is written.</b> And none is written a second
        /// time when it could not be sent: the next thing somebody writes does the
        /// same.
        /// </remarks>
        public event OnOmemoEmptyMessageDelegate? OnEmptyMessage;

        #endregion

        #region Properties

        /// <summary>
        /// One's own key material.
        /// </summary>
        public OmemoIdentity Identity { get; }

        /// <summary>
        /// One's own fingerprint.
        /// </summary>
        public String Fingerprint => Identity.Fingerprint;

        /// <summary>
        /// The version of OMEMO this manager speaks.
        /// </summary>
        public OmemoProtocol Protocol { get; }

        /// <summary>
        /// Is anything written to a device nobody has decided about yet?
        /// </summary>
        /// <remarks>
        /// <b>Blind trust before verification.</b> On true - the default - a message
        /// goes to unconfirmed devices as well; on false only to expressly confirmed
        /// ones.
        ///
        /// The default is a trade-off and no convenience: a procedure that demands a
        /// fingerprint comparison before the first message does not get used - and
        /// unused encryption protects nobody. Whoever has compared once notices
        /// every later change; that is the gain, and it is kept even when the
        /// beginning was blind.
        /// </remarks>
        public Boolean TrustNewDevicesBlindly { get; set; } = true;

        /// <summary>
        /// How old the signed prekey may become before it is replaced.
        /// </summary>
        /// <remarks>
        /// A week. XEP-0384 asks for a periodic rotation without naming a period,
        /// and the trade-off is plain in both directions: a shorter one costs a
        /// publication and buys a narrower window, a longer one the reverse.
        ///
        /// <b>What the rotation is for is narrower than it sounds.</b> It does not
        /// protect what has already been sent - that hangs on the ratchet, which
        /// moves on by itself. It bounds how far back a stolen signed prekey opens
        /// <i>new</i> sessions: without a rotation that is the whole life of the
        /// device, with one it is an interval.
        ///
        /// <see cref="TimeSpan.Zero"/> or less rotates at every start, which is for
        /// tests and for whoever means it.
        /// </remarks>
        public TimeSpan SignedPreKeyMaxAge { get; set; } = TimeSpan.FromDays(7);

        #endregion

        #region Constructor(s)

        /// <summary>
        /// Builds the manager on a storage - and creates fresh key material when
        /// there is none yet.
        /// </summary>
        /// <param name="fetchDeviceList">
        /// Fetches an account's device list, and says whether a missing one is that
        /// account's answer or this side's failure to find out - see
        /// <see cref="PepLookup"/>. The two were one value here once, and that is
        /// the whole of how a slow server became a message in the clear.
        /// </param>
        /// <param name="fetchBundle">Fetches one device's bundle, likewise.</param>
        public OmemoManager(IOmemoStore                                                       store,
                            JID                                                               ownBareJid,
                            Func<JID, Task<(OmemoDeviceList? List, PepLookup Lookup)>>        fetchDeviceList,
                            Func<JID, UInt32, Task<(OmemoBundle? Bundle, PepLookup Lookup)>>  fetchBundle,
                            ILogger?                                                          logger        = null,
                            OmemoProtocol?                                                    protocol      = null,
                            OmemoManager?                                                     otherVersion  = null)
        {

            Protocol          = protocol ?? OmemoProtocol.Omemo2;

            if (otherVersion is not null)
            {
                _otherVersion               = otherVersion;
                otherVersion._otherVersion  = this;
            }

            _store            = store;
            _ownBareJid       = ownBareJid;
            _fetchDeviceList  = fetchDeviceList;
            _fetchBundle      = fetchBundle;
            _logger           = logger;

            Identity          = store.LoadOrCreateIdentity(Protocol, otherVersion?.Identity);

            // The rotation was buildable all along - RotateSignedPreKey with its
            // superseded key has been there - and never happened, because nothing
            // asked how old the current one was. This is that question, and it is
            // asked where the identity comes off the store.
            //
            // <b>At the switching-on and not on a clock.</b> Whoever leaves this
            // running for a month rotates once, when they start it again. That is
            // less than a timer would give and much more than never; a timer inside
            // a manager that has no thread of its own would be the wrong place for
            // it, and the caller who wants one can ask again.
            //
            // Nothing is published from here. Whoever switches OMEMO on publishes
            // the bundle right afterwards anyway, and that carries the new key.
            if (Identity.RotateSignedPreKeyIfDue(SignedPreKeyMaxAge))
            {
                _logger?.LogInformation("OMEMO: the signed prekey has been rotated; it is now {Id}",
                                        Identity.SignedPreKeyId);

                _store.SaveIdentity(Identity.Export());
            }

        }

        #endregion

        #region SessionGate(jid, deviceId)

        /// <summary>
        /// The gate of one session - created on first use and kept.
        /// </summary>
        /// <remarks>
        /// Kept and not thrown away when it becomes free, because throwing it away
        /// is the one thing that cannot be done safely here: whoever removed it
        /// while somebody was waiting on it would hand the next caller a second
        /// gate for the same session, and the two would pass each other. One
        /// semaphore per device one has ever written to is a handful of objects,
        /// and they last as long as the connection.
        /// </remarks>
        private SemaphoreSlim SessionGate(JID jid, UInt32 deviceId)
        {

            var key = $"{jid.Bare}/{deviceId}";

            lock (_lock)
            {

                if (!_sessionGates.TryGetValue(key, out var gate))
                    _sessionGates[key] = gate = new SemaphoreSlim(1, 1);

                return gate;

            }

        }

        #endregion

        #region EncryptAsync(recipients, content)

        /// <summary>
        /// Encrypts a content for all devices of the recipients and one's own
        /// further ones.
        /// </summary>
        /// <param name="reached">
        /// The devices that have a key already, because they were written to in the
        /// other version. They are left out here and not reported.
        /// </param>
        public async Task<OmemoEncryptionResult> EncryptAsync(IEnumerable<JID>                                   recipients,
                                                              IReadOnlyList<XElement>                            content,
                                                              IReadOnlyDictionary<JID, IReadOnlyList<OmemoKey>>?  reached = null)
        {

            var (keyMaterial, payload, iv) = Protocol.Encrypt(content, _ownBareJid);

            // No comparer any more: the JID brings its own, and it is the right
            // one - which the OrdinalIgnoreCase here was not, over a full address.
            var keys  = new Dictionary<JID, IReadOnlyList<OmemoKey>>();
            var skipped = new List<OmemoSkippedDevice>();

            // One's own further devices belong with it - otherwise one's own
            // computer does not see what one's own telephone has written.
            foreach (var jid in recipients.Append(_ownBareJid)
                                          .Select(recipient => recipient.Bare)
                                          .Distinct())
            {

                var (list, lookup) = await _fetchDeviceList(jid);

                // Nothing to encrypt to for this address - and the reasons for that
                // are not one reason. "They publish no device" is an answer, and a
                // caller may act on it; "nobody said" is the absence of one, and a
                // caller who takes it for an answer writes in the clear exactly
                // when somebody has arranged for the answer not to arrive.
                //
                // An empty published list belongs with the first: whoever removes
                // their last device leaves one behind, and it says what it says.
                if (list is null || list.Devices.Count == 0)
                {

                    var said = lookup != PepLookup.Unknown;

                    skipped.Add(new OmemoSkippedDevice(jid, 0,
                                                       said ? "publishes no OMEMO device"
                                                            : "no answer about their devices",
                                                       NoOmemoThere: said));
                    continue;

                }

                var forThisJid = new List<OmemoKey>();

                foreach (var device in list.Devices)
                {

                    // One's own device would have to keep a session with itself.
                    if (device.Id == Identity.DeviceId &&
                        jid == _ownBareJid)
                        continue;

                    if (reached?.GetValueOrDefault(jid)?.Any(key => key.DeviceId == device.Id) == true)
                        continue;

                    var (entry, reason) = await EncryptForAsync(jid, device.Id, keyMaterial);

                    if (entry is not null)
                        forThisJid.Add(entry);
                    else
                        skipped.Add(new OmemoSkippedDevice(jid, device.Id, reason!));

                }

                if (forThisJid.Count > 0)
                    keys[jid] = forThisJid;

            }

            return new OmemoEncryptionResult(
                       new OmemoEncryptedElement(Identity.DeviceId, keys, payload, iv),
                       skipped);

        }

        /// <summary>
        /// Encrypts the 48 bytes for a single device - and builds the session when
        /// there is none yet.
        /// </summary>
        /// <remarks>
        /// Under the gate of that session from the load to the save, and that is not
        /// tidiness. A ratchet step is a read-modify-write: the state is loaded,
        /// imported, advanced, written back. Two messages to the same device at the
        /// same time both read the same state and both produce the message with the
        /// same number - one of the two overwrites the other's saved state, and the
        /// recipient can read exactly one of them. The other is lost with a checksum
        /// error, and nothing on this side notices.
        ///
        /// The lock inside <see cref="DoubleRatchet"/> does not help against it. It
        /// guards one instance, and each of the two calls imports an instance of its
        /// own out of the same stored state.
        ///
        /// The bundle fetch lies inside the gate deliberately, although it may take
        /// seconds. Two first messages to the same device would otherwise both begin
        /// a session, and the second would throw away the first one's.
        /// </remarks>
        private async Task<(OmemoKey? Key, String? Reason)> EncryptForAsync(JID     jid,
                                                                                    UInt32  deviceId,
                                                                                    Byte[]  keyAndHmac)
        {

            var trust = TrustOf(jid, deviceId);

            if (trust == OmemoTrust.Distrusted)
                return (null, "expressly refused");

            if (trust == OmemoTrust.Undecided && !TrustNewDevicesBlindly)
                return (null, "not confirmed");

            var gate = SessionGate(jid, deviceId);
            await gate.WaitAsync();

            try
            {

                var stored = _store.LoadSession(jid.ToString(), deviceId);

                // An existing session.
                if (stored is not null)
                {

                    var ratchet   = DoubleRatchet.Import(stored.Ratchet, Protocol);
                    var message = Protocol.Encode(ratchet.Encrypt(keyAndHmac, Protocol.AssociatedDataFor(stored, Sending: true)));

                    _store.SaveSession(jid.ToString(), deviceId,
                                       stored with { Ratchet = ratchet.Export() });

                    // Begun here and nothing has come back yet: the key exchange
                    // goes along again (section 4.3). Whether the first message
                    // arrived is not known from here, and without the exchange
                    // this one is unreadable where it did not.
                    return stored.Origin is { BegunHere: true, Answered: false } origin
                               ? (new OmemoKey(deviceId, Protocol.EncodeExchange(ExchangeAround(origin, message)), true), null)
                               : (new OmemoKey(deviceId, message, false), null);

                }

                // No session - so begin one.
                var (bundle, lookup) = await _fetchBundle(jid, deviceId);

                // Said apart for the sake of whoever reads the reason: one of them
                // is worth trying again in a moment and the other is not. Neither
                // of them says anything about whether this account does OMEMO, so
                // neither carries NoOmemoThere - see OmemoSkippedDevice.
                if (bundle is null)
                    return (null, lookup == PepLookup.Unknown
                                      ? "no answer about its key material"
                                      : "no bundle published");

                // The identity key from the bundle is noted down before anything is
                // computed with it: a change belongs reported, not used silently.
                var (check, _) = RecordIdentity(jid, deviceId, bundle.IdentityKey);

                if (check == OmemoIdentityCheck.Changed)
                    return (null, "the identity key has changed");

                if (!TrustNewDevicesBlindly && TrustOf(jid, deviceId) != OmemoTrust.Trusted)
                    return (null, "not confirmed");

                var x3dh    = X3DH.Initiate(Identity, bundle);
                var fresh     = DoubleRatchet.InitiateAsSender(x3dh.SharedSecret, bundle.SignedPreKey, Protocol);
                var content  = fresh.Encrypt(keyAndHmac, x3dh.AssociatedData);

                var begun    = new OmemoSessionOrigin(BegunHere:       true,
                                                      PreKeyId:        x3dh.UsedPreKeyId ?? 0,
                                                      SignedPreKeyId:  bundle.SignedPreKeyId,
                                                      EphemeralKey:    x3dh.EphemeralKey!);

                _store.SaveSession(jid.ToString(), deviceId, new OmemoSessionState(fresh.Export(), x3dh.AssociatedData, begun));

                return (new OmemoKey(deviceId, Protocol.EncodeExchange(ExchangeAround(begun, Protocol.Encode(content))), true), null);

            }
            finally
            {
                gate.Release();
            }

        }

        /// <summary>
        /// The key exchange of a session begun here, around one of its messages -
        /// the first one as well as every later one until an answer comes.
        /// </summary>
        private OmemoKeyExchange ExchangeAround(OmemoSessionOrigin  origin,
                                                Byte[]              message)

            => new (origin.PreKeyId,
                    origin.SignedPreKeyId,
                    Identity.PublicIdentityKey,
                    origin.EphemeralKey,
                    message);

        #endregion

        #region DecryptAsync(element, senderBareJid)

        /// <summary>
        /// Decrypts a message directed at this device.
        /// </summary>
        /// <returns>
        /// null when there was nothing for this device in it or it cannot be read.
        /// </returns>
        /// <remarks>
        /// <b>A failure does not throw but yields null.</b> An unreadable message is
        /// for the recipient the same as none, and a crash could be triggered by
        /// anybody who sends nonsense. The reason stands in the log - there, where
        /// somebody who is looking will look.
        /// </remarks>
        public async Task<OmemoDecrypted?> DecryptAsync(OmemoEncryptedElement  element,
                                                        JID                    senderBareJid)
        {

            var jid     = senderBareJid.Bare;
            var entry = element.KeyFor(_ownBareJid, Identity.DeviceId);

            if (entry is null)
            {
                _logger?.LogDebug("OMEMO: the message from {Jid} was not meant for this device", jid);
                return null;
            }

            try
            {

                var (plaintext, check, empty) = await DecryptEntryAsync(jid, element.SenderDeviceId, entry);

                // A message without a payload has nothing to show and is processed
                // all the same - that is exactly what it exists for. It opens a
                // session, or it is the answer to a key exchange: section 6 has the
                // side called send an empty one so that the side calling can stop
                // repeating itself. That second kind carries no key exchange.
                if (plaintext is null || element.Payload is null)
                {
                    Announce(empty, jid);
                    return null;
                }

                if (Protocol.Decrypt(element, plaintext, senderBareJid) is not { } read)
                {
                    _logger?.LogWarning("OMEMO: the envelope from {Jid} names another sender", jid);
                    return null;
                }

                // Only now, and not as soon as the session stands: whoever passes
                // somebody else's message on as their own is not told that anybody
                // has read it.
                Announce(empty, jid);

                return new OmemoDecrypted(read.Content,
                                          element.SenderDeviceId,
                                          TrustOf(jid, element.SenderDeviceId),
                                          check,
                                          read.From,
                                          Protocol);

            }
            catch (Exception e)
            {
                _logger?.LogWarning("OMEMO: the message from {Jid}/{Device} could not be read: {Reason}",
                                    jid, element.SenderDeviceId, e.Message);
                return null;
            }

        }

        /// <summary>
        /// Fetches the 48 bytes out of the entry - by way of an existing session or
        /// by way of a key exchange.
        /// </summary>
        private async Task<(Byte[]? KeyAndHmac, OmemoIdentityCheck Check, OmemoEncryptedElement? Empty)> DecryptEntryAsync(
            JID jid, UInt32 deviceId, OmemoKey entry)
        {

            // Takes the gate itself - and must, because a semaphore is not
            // reentrant: taking it here as well would be this method waiting for
            // itself.
            if (entry.IsKeyExchange)
                return await AcceptExchangeAsync(jid, deviceId, entry);

            var gate = SessionGate(jid, deviceId);
            await gate.WaitAsync();

            try
            {

                var stored = _store.LoadSession(jid.ToString(), deviceId);

                if (stored is null)
                {
                    _logger?.LogWarning("OMEMO: no session with {Jid}/{Device}, and the message brings " +
                                        "no key exchange along", jid, deviceId);
                    return (null, OmemoIdentityCheck.New, null);
                }

                var sessions  = stored.All();
                var message   = Protocol.Decode(entry.Data);

                // Nothing in the message says which session it belongs to. The one
                // in front is right almost always; the earlier ones are asked only
                // when it is not.
                ExceptionDispatchInfo? failure = null;

                for (var i = 0; i < sessions.Count; i++)
                {

                    Byte[]             plaintext;
                    OmemoSessionState  advanced;
                    Boolean            heartbeatDue;

                    try
                    {
                        (plaintext, advanced, heartbeatDue) = ReadIn(sessions[i], message);
                    }
                    catch (Exception e)
                    {
                        failure ??= ExceptionDispatchInfo.Capture(e);
                        continue;
                    }

                    var empty = SaveInFront(jid, deviceId, advanced, sessions, i, heartbeatDue);

                    return (plaintext, OmemoIdentityCheck.Known, empty);

                }

                // What the session in front had to say about it is the reason worth
                // reporting. That it did not fit into older ones either is not news.
                failure!.Throw();

                return (null, OmemoIdentityCheck.Known, null);

            }
            finally
            {
                gate.Release();
            }

        }

        /// <summary>
        /// Decrypts a message in one session, and gives back the session as it
        /// stands afterwards. Nothing is stored here.
        /// </summary>
        /// <remarks>
        /// Whatever can be read here is an answer, and with it the key exchange of
        /// a session begun here has done its work: only somebody who received it
        /// can write in this session. What cannot be read throws, and then there is
        /// nothing to store - neither the step of the ratchet nor the answer.
        /// </remarks>
        private (Byte[] Plaintext, OmemoSessionState Session, Boolean HeartbeatDue) ReadIn(OmemoSessionState  session,
                                                                                           RatchetMessage     message)
        {

            var ratchet    = DoubleRatchet.Import(session.Ratchet, Protocol);
            var plaintext  = ratchet.Decrypt(message, Protocol.AssociatedDataFor(session, Sending: false));
            var state      = ratchet.Export();

            return (plaintext,
                    session with {
                        Ratchet  = state,
                        Origin   = session.Origin is null
                                       ? null
                                       : session.Origin with { Answered = true }
                    },
                    IsHeartbeatDue(session.Ratchet, state, message.Header));

        }

        /// <summary>
        /// Is this the first message with a counter of 53 or more under the ratchet
        /// key the other side is writing with?
        /// </summary>
        /// <param name="before">The ratchet before the message was read.</param>
        /// <param name="after">The ratchet afterwards.</param>
        /// <param name="header">The header of the message.</param>
        /// <remarks>
        /// <b>Once per ratchet key and not once per message.</b> The heartbeat is on
        /// its way while the other side goes on writing, and each of those messages
        /// is above the threshold as well.
        ///
        /// A straggler of an earlier ratchet key does not count, however high its
        /// counter: the other side has a new key already, and that is all a
        /// heartbeat is for.
        /// </remarks>
        private static Boolean IsHeartbeatDue(RatchetState   before,
                                              RatchetState   after,
                                              RatchetHeader  header)
        {

            if (header.MessageNumber < HeartbeatThreshold ||
                after.RemoteRatchetKey?.SequenceEqual(header.DhPublicKey) != true)
                return false;

            // The count is one more than the highest number read so far.
            var readSoFar = before.RemoteRatchetKey?.SequenceEqual(header.DhPublicKey) == true
                                ? before.ReceiveCount
                                : 0;

            return readSoFar <= HeartbeatThreshold;

        }

        /// <summary>
        /// Writes an empty message in a session that has just been read in - and
        /// gives back the session as it stands afterwards. Nothing is stored and
        /// nothing is sent here.
        /// </summary>
        /// <remarks>
        /// <b>It never carries a key exchange</b>, and that is what keeps two
        /// clients from answering each other for ever: whatever has been read in
        /// this session was the answer to one, if there was one to be answered.
        ///
        /// The 32 zero bytes stand where the key of the payload would be
        /// (section 5.5.3). Nobody looks at them; the header around them brings the
        /// new ratchet key.
        ///
        /// <b>Trust is not asked for</b> - section 8 exempts empty messages, because
        /// they give nothing away. A device somebody has expressly refused gets none
        /// all the same: refusing it means having nothing to do with it.
        /// </remarks>
        private (OmemoSessionState Session, OmemoEncryptedElement? Empty) WriteEmptyIn(OmemoSessionState  session,
                                                                                       JID                jid,
                                                                                       UInt32             deviceId)
        {

            // Without anybody to send it, it would be a gap in the numbering.
            if (OnEmptyMessage is null ||
                TrustOf(jid, deviceId) == OmemoTrust.Distrusted)
                return (session, null);

            var (keyMaterial, iv)  = Protocol.Empty();
            var ratchet            = DoubleRatchet.Import(session.Ratchet, Protocol);
            var message            = Protocol.Encode(ratchet.Encrypt(keyMaterial, Protocol.AssociatedDataFor(session, Sending: true)));

            return (session with { Ratchet = ratchet.Export() },
                    new OmemoEncryptedElement(
                        Identity.DeviceId,
                        new Dictionary<JID, IReadOnlyList<OmemoKey>> {
                            [jid] = [new OmemoKey(deviceId, message, IsKeyExchange: false)]
                        },
                        Payload: null,
                        IV:      iv));

        }

        /// <summary>
        /// Hands an empty message to whoever sends it, once its session is stored.
        /// </summary>
        /// <remarks>
        /// Not awaited, for the reason the bundle is not: the message that has just
        /// been read does not wait for it. The discarded task cannot fault - the
        /// invoker catches and logs every handler itself.
        /// </remarks>
        private void Announce(OmemoEncryptedElement? empty, JID jid)
        {
            if (empty is not null)
                _ = OnEmptyMessage.InvokeAllAsync(handler => handler(Timestamp.Now, this, jid, empty, CancellationToken.None), _logger);
        }

        /// <summary>
        /// Stores the session a message has just been read in, and puts it in front
        /// of the others. Only under the gate of these sessions.
        /// </summary>
        /// <remarks>
        /// <b>In front, because that is where the other side writes.</b> A
        /// counterpart that keeps one session and no more - python-omemo does - has
        /// this one and none of the others, so an answer in any other would be lost
        /// on it. Two that keep them all could go on in either; following each
        /// other they end up in the same one with the first message that is an
        /// answer to another.
        /// </remarks>
        /// <returns>The heartbeat that is to be sent now, or null.</returns>
        private OmemoEncryptedElement? SaveInFront(JID                               jid,
                                                   UInt32                            deviceId,
                                                   OmemoSessionState                 session,
                                                   IReadOnlyList<OmemoSessionState>  sessions,
                                                   Int32                             index,
                                                   Boolean                           heartbeatDue)
        {

            var (advanced, empty) = heartbeatDue
                                        ? WriteEmptyIn(session, jid, deviceId)
                                        : (session, null);

            _store.SaveSession(jid.ToString(), deviceId,
                               advanced.InFrontOf(sessions.Where((_, i) => i != index)));

            return empty;

        }

        /// <summary>
        /// Reads the message of a key exchange in the session that already came out
        /// of it - or yields null when there is none, and one has to be built.
        /// </summary>
        /// <remarks>
        /// A key exchange arrives with every message until its sender has had an
        /// answer (section 4.3), so the second one is the ordinary case and not a
        /// replay. It belongs to the session that is there - in front or behind,
        /// where one begun here at the same moment has taken its place. A second
        /// one cannot be built from it, because the prekey it names was spent by
        /// the first.
        ///
        /// <b>A session stored before its origin was written down cannot be asked
        /// whether it is the one.</b> There the message itself is: if it can be read
        /// in that session it belongs to it, and the origin is known from then on.
        /// Only a session begun over there is asked - its associated data names the
        /// other side first.
        /// </remarks>
        private (Byte[] KeyAndHmac, OmemoEncryptedElement? Empty)? DecryptRepeated(OmemoKeyExchange  exchange,
                                                                                   JID               jid,
                                                                                   UInt32            deviceId)
        {

            var stored = _store.LoadSession(jid.ToString(), deviceId);

            if (stored is null)
                return null;

            var sessions  = stored.All();
            var message   = Protocol.Decode(exchange.Message);

            for (var i = 0; i < sessions.Count; i++)
            {

                if (sessions[i].Origin?.IsRepeatedBy(exchange) != true)
                    continue;

                var (plaintext, advanced, heartbeatDue) = ReadIn(sessions[i], message);

                return (plaintext, SaveInFront(jid, deviceId, advanced, sessions, i, heartbeatDue));

            }

            for (var i = 0; i < sessions.Count; i++)
            {

                if (sessions[i].Origin is not null ||
                    !sessions[i].AssociatedData.AsSpan().StartsWith(exchange.IdentityKey))
                    continue;

                Byte[]             plaintext;
                OmemoSessionState  advanced;
                Boolean            heartbeatDue;

                try
                {
                    (plaintext, advanced, heartbeatDue) = ReadIn(sessions[i] with { Origin = OriginOf(exchange) }, message);
                }
                catch (CryptographicException)
                {
                    continue;
                }

                return (plaintext, SaveInFront(jid, deviceId, advanced, sessions, i, heartbeatDue));

            }

            return null;

        }

        /// <summary>
        /// Where a session comes from that was begun over there with this exchange.
        /// </summary>
        private static OmemoSessionOrigin OriginOf(OmemoKeyExchange exchange)

            => new (BegunHere:       false,
                    PreKeyId:        exchange.PreKeyId,
                    SignedPreKeyId:  exchange.SignedPreKeyId,
                    EphemeralKey:    exchange.EphemeralKey);

        /// <summary>
        /// Accepts a key exchange: reads its message in the session it has already
        /// led to, and otherwise creates that session.
        /// </summary>
        /// <remarks>
        /// Creating it is where a prekey is used up, and where the stock is filled
        /// back up. Both belong together, and until now only the first half happened.
        ///
        /// <b>What was published stayed as it was.</b> The bundle in the PEP node
        /// went on advertising the prekey that had just been spent, and nothing new
        /// was ever added to it. That is not only the replenishment XEP-0384 asks
        /// for going missing; it fails in operation, and loudly: a second stranger
        /// takes the same prekey out of the old bundle, <see cref="X3DH.Accept"/>
        /// finds it used up and throws, and their first message cannot be read.
        /// After a hundred first contacts the bundle consists of nothing but spent
        /// keys, and every further one runs into it - until somebody switches OMEMO
        /// off and on again, which was the only thing that published a bundle.
        /// </remarks>
        private async Task<(Byte[]? KeyAndHmac, OmemoIdentityCheck Check, OmemoEncryptedElement? Empty)> AcceptExchangeAsync(
            JID jid, UInt32 deviceId, OmemoKey entry)
        {

            var exchange = Protocol.DecodeExchange(entry.Data);

            var gate = SessionGate(jid, deviceId);
            await gate.WaitAsync();

            try
            {

                // First note down the identity key, then compute. A change is reported
                // and the message is not accepted - from outside a newly set-up device
                // cannot be told apart from an attacker, and that is not a decision a
                // program can make.
                var (check, onFile) = RecordIdentity(jid, deviceId, exchange.IdentityKey);

                if (check == OmemoIdentityCheck.Changed)
                {

                    _logger?.LogWarning("OMEMO: {Jid}/{Device} reports with a different identity key",
                                        jid, deviceId);

                    // The old record is still on file - RecordIdentity leaves it
                    // standing on purpose - so the fingerprint somebody may once
                    // have compared can still be named beside the new one.
                    //
                    // Fire-and-forget, like the bundle below and for the same
                    // reason: a listener may put this in front of a human being,
                    // and the session gate is not the place to wait for that. The
                    // discarded task cannot fault - the invoker catches and logs
                    // every handler itself.
                    if (onFile is not null)
                        _ = OnIdentityChanged.InvokeAllAsync(
                                handler => handler(Timestamp.Now,
                                                   this,
                                                   new OmemoIdentityChanged(jid.Bare,
                                                                            deviceId,
                                                                            onFile,
                                                                            exchange.IdentityKey),
                                                   CancellationToken.None),
                                _logger);

                    return (null, check, null);

                }

                if (DecryptRepeated(exchange, jid, deviceId) is var (repeated, heartbeat))
                    return (repeated, check, heartbeat);

                var x3dh = X3DH.Accept(Identity,
                                       exchange.IdentityKey,
                                       exchange.EphemeralKey,
                                       exchange.SignedPreKeyId,
                                       exchange.PreKeyId == 0 ? null : exchange.PreKeyId);

                // The one the message names, and not simply the current one: it is
                // the sender's first ratchet key as well as a part of the key
                // agreement. Accept has just found it, so it is there.
                var ratchet   = DoubleRatchet.InitiateAsReceiver(x3dh.SharedSecret, Identity.SignedPreKeyFor(exchange.SignedPreKeyId)!, Protocol);
                var plaintext  = ratchet.Decrypt(Protocol.Decode(exchange.Message), x3dh.AssociatedData);

                // The new session takes the place of the one that was there, as
                // section 5.6 has it - and the one that was there stays readable.
                // It may be one begun here a moment ago, which the other side is
                // about to go on in.
                //
                // And the side that began it is told so (section 6), with an empty
                // message: until something comes back it has to send the key
                // exchange along with everything it writes. Only here and not for
                // a repeated exchange - whoever wrote ten messages before we were
                // there is told once.
                var (answered, empty) = WriteEmptyIn(new OmemoSessionState(ratchet.Export(),
                                                                           x3dh.AssociatedData,
                                                                           OriginOf(exchange)),
                                                     jid,
                                                     deviceId);

                var session = answered.InFrontOf(_store.LoadSession(jid.ToString(), deviceId)?.All() ?? []);

                var spent = x3dh.UsedPreKeyId is not null;

                if (spent)
                    Identity.ReplenishPreKeys();

                lock (_lock)
                {

                    _store.SaveSession(jid.ToString(), deviceId, session);

                    // The prekey used up is gone - that belongs stored at once,
                    // otherwise it would be back after a restart and the message
                    // acceptable a second time. The refilled stock goes with it, and
                    // for the mirror-image reason: a key that has been handed out
                    // but not written down would be gone after a restart, and the
                    // message naming it unreadable.
                    _store.SaveIdentity(Identity.Export());

                }

                // Outside the lock and not awaited: publishing is a round trip to
                // the server, and a message being decrypted is not going to wait on
                // it. Whoever listens decides what it costs.
                //
                // The discarded task is deliberate and safe, which with a Task it
                // would otherwise not be: the invoker catches and logs every
                // handler itself, so this task cannot fault and there is no
                // unobserved exception to come back later.
                if (spent)
                    _ = OnBundleChanged.InvokeAllAsync(handler => handler(Timestamp.Now, this, CancellationToken.None), _logger);

                return (plaintext, check, empty);

            }
            finally
            {
                gate.Release();
            }

        }

        #endregion

        #region (private) TrustOf(jid, deviceId) / RecordIdentity(jid, deviceId, identityKey)

        /// <summary>
        /// How a device is classified. Where nothing was decided in this version,
        /// what was decided in the other one holds.
        /// </summary>
        private OmemoTrust TrustOf(JID jid, UInt32 deviceId)
        {

            var own    = _store.TrustOf(jid.ToString(), deviceId);
            var other  = _otherVersion?._store.TrustOf(jid.ToString(), deviceId) ?? OmemoTrust.Undecided;

            return other == OmemoTrust.Distrusted || own == OmemoTrust.Undecided
                       ? other
                       : own;

        }

        /// <summary>
        /// Notes down the identity key of a device and says whether it is the one
        /// that was there before - in either version.
        /// </summary>
        /// <returns>
        /// The comparison, and the key on file when it is another one.
        /// </returns>
        /// <remarks>
        /// <b>A device has one identity key, whichever version it is written to
        /// in.</b> Without asking the other version, a key that was refused there as
        /// a changed one would have been a new and welcome one here - and somebody
        /// pushing in between would only have had to offer the older version.
        /// </remarks>
        private (OmemoIdentityCheck Check, Byte[]? OnFile) RecordIdentity(JID jid, UInt32 deviceId, Byte[] identityKey)
        {

            if (_otherVersion is OmemoManager other &&
                other._store.KnownDevice(jid.ToString(), deviceId) is OmemoDeviceRecord there &&
                !other.Protocol.KeyForAgreement(there.IdentityKey).SequenceEqual(Protocol.KeyForAgreement(identityKey)))
            {
                return (OmemoIdentityCheck.Changed, there.IdentityKey);
            }

            var check = _store.RecordIdentity(jid.ToString(), deviceId, identityKey);

            return (check,
                    check == OmemoIdentityCheck.Changed
                        ? _store.KnownDevice(jid.ToString(), deviceId)?.IdentityKey
                        : null);

        }

        #endregion

        #region Fingerprints and trust

        /// <summary>
        /// All known devices together with fingerprint and classification.
        /// </summary>
        public IReadOnlyList<OmemoDeviceRecord> KnownDevices()
            => _store.KnownDevices();

        /// <summary>
        /// Decides about a device.
        /// </summary>
        public Boolean SetTrust(JID bareJid, UInt32 deviceId, OmemoTrust trust)
            => _store.SetTrust(bareJid.Bare.ToString(), deviceId, trust);

        #endregion

    }

    /// <summary>
    /// The result of the encryption: the stanza and who cannot read along.
    /// </summary>
    /// <param name="Element">The <c>&lt;encrypted/&gt;</c> element.</param>
    /// <param name="Skipped">
    /// The skipped devices together with the reason - <b>empty means: all are
    /// included</b>.
    /// </param>
    /// <remarks>
    /// The list is the reason why this method does not give back a mere
    /// <c>XElement</c>. A sender who does not learn that three out of four devices
    /// of their counterpart cannot read along takes their conversation for held -
    /// and wonders about the answer that does not come.
    /// </remarks>
    public sealed record OmemoEncryptionResult(OmemoEncryptedElement                Element,
                                               IReadOnlyList<OmemoSkippedDevice>    Skipped)
    {

        /// <summary>
        /// Has this recipient been <b>shown</b> to publish no OMEMO device?
        /// </summary>
        /// <remarks>
        /// Per recipient, and that is the point of it. One's own further devices
        /// are encrypted to in the same pass, so a silent answer about one's own
        /// list would otherwise speak for a contact whose list arrived perfectly
        /// well - and the other way round.
        /// </remarks>
        public Boolean NoOmemoFor(JID Recipient)

            => Skipped.Any(device => device.NoOmemoThere &&
                                     device.Jid.Bare == Recipient.Bare);

        /// <summary>
        /// Who could not be written to after both versions were tried.
        /// </summary>
        /// <param name="Newer">What the newer version said.</param>
        /// <param name="Older">What the older one said.</param>
        /// <remarks>
        /// <b>"Does no OMEMO" holds only when both servers' answers say so.</b> It is
        /// what a message in the clear hangs on. An answer about one version and
        /// silence about the other is silence.
        /// </remarks>
        internal static IReadOnlyList<OmemoSkippedDevice> SkippedInBoth(OmemoEncryptionResult  Newer,
                                                                        OmemoEncryptionResult  Older)
        {

            Boolean Reached(OmemoSkippedDevice device)
                => Newer.Element.KeyFor(device.Jid, device.DeviceId) is not null ||
                   Older.Element.KeyFor(device.Jid, device.DeviceId) is not null;

            var skipped = new List<OmemoSkippedDevice>();

            foreach (var account in Newer.Skipped.Concat(Older.Skipped).GroupBy(device => device.Jid.Bare))
            {

                var accounts = account.Where(device => device.DeviceId == 0).ToList();

                // An answer that there is nothing says something only when it came
                // for both. Silence is reported either way.
                skipped.AddRange(accounts.Where(device => !device.NoOmemoThere).Take(1));

                if (accounts.Count(device => device.NoOmemoThere) == 2)
                    skipped.Add(accounts[0]);

                skipped.AddRange(account.Where     (device => device.DeviceId != 0 && !Reached(device)).
                                         DistinctBy(device => device.DeviceId));

            }

            return skipped;

        }

    }

}
