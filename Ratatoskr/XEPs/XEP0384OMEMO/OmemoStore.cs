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
    /// How this device stands towards a foreign one.
    /// </summary>
    public enum OmemoTrust
    {

        /// <summary>
        /// Not decided yet - the human being has never looked at the fingerprint.
        /// </summary>
        Undecided,

        /// <summary>
        /// Confirmed.
        /// </summary>
        Trusted,

        /// <summary>
        /// Expressly refused - nothing goes to this device.
        /// </summary>
        Distrusted

    }

    /// <summary>
    /// What comes out when a device is seen again.
    /// </summary>
    public enum OmemoIdentityCheck
    {

        /// <summary>
        /// This device has never been here.
        /// </summary>
        New,

        /// <summary>
        /// Known, and the key is the same as last time.
        /// </summary>
        Known,

        /// <summary>
        /// Known, but with a <b>different</b> key from last time.
        /// </summary>
        Changed

    }

    /// <summary>
    /// What this device knows about a foreign one.
    /// </summary>
    /// <param name="BareJid">Whom it belongs to.</param>
    /// <param name="DeviceId">Which device.</param>
    /// <param name="IdentityKey">Its identity key in Ed25519 form.</param>
    /// <param name="Trust">The decision of the human being in front of it.</param>
    /// <param name="FirstSeen">When it turned up for the first time.</param>
    public sealed record OmemoDeviceRecord(String          BareJid,
                                           UInt32          DeviceId,
                                           Byte[]          IdentityKey,
                                           OmemoTrust      Trust,
                                           DateTimeOffset  FirstSeen)
    {

        /// <summary>
        /// The fingerprint a human being compares.
        /// </summary>
        public String Fingerprint
            => Convert.ToHexString(IdentityKey).ToLowerInvariant();

    }

    /// <summary>
    /// One's own key material as it is stored - <b>with the secret parts</b>.
    /// </summary>
    /// <param name="DeviceId">One's own device identifier.</param>
    /// <param name="IdentityPrivateKey">The secret identity key.</param>
    /// <param name="SignedPreKeyId">The identifier of the current signed prekey.</param>
    /// <param name="SignedPreKeyPrivateKey">Its secret part.</param>
    /// <param name="SignedPreKeySignature">Its signature.</param>
    /// <param name="PreviousSignedPreKeyId">The identifier of the superseded one, or null.</param>
    /// <param name="PreviousSignedPreKeyPrivateKey">Its secret part, or null.</param>
    /// <param name="PreKeys">The prekeys in stock with their secret parts.</param>
    /// <param name="SignedPreKeyCreatedAt">
    /// When the current signed prekey came into being. Missing in files written
    /// before the rotation had a schedule, and then null - which counts as due,
    /// because an age nobody knows is not a young one.
    /// </param>
    public sealed record OmemoIdentityState(UInt32                                  DeviceId,
                                            Byte[]                                  IdentityPrivateKey,
                                            UInt32                                  SignedPreKeyId,
                                            Byte[]                                  SignedPreKeyPrivateKey,
                                            Byte[]                                  SignedPreKeySignature,
                                            UInt32?                                 PreviousSignedPreKeyId,
                                            Byte[]?                                 PreviousSignedPreKeyPrivateKey,
                                            IReadOnlyList<OmemoStoredPreKey>        PreKeys,
                                            DateTimeOffset?                         SignedPreKeyCreatedAt = null);

    /// <summary>
    /// A prekey with its secret part.
    /// </summary>
    public sealed record OmemoStoredPreKey(UInt32 Id, Byte[] PrivateKey);

    /// <summary>
    /// A stored session: the ratchet and the associated data from X3DH.
    /// </summary>
    /// <param name="Ratchet">The state of the two ratchets.</param>
    /// <param name="AssociatedData">
    /// <c>Encode(IK_A) ‖ Encode(IK_B)</c> - both identity keys, the initiator
    /// first.
    /// </param>
    /// <param name="Origin">
    /// The key exchange this session came out of. Missing in files written before
    /// it was kept, and then null: such a session is not announced again by
    /// whoever began it, and whoever was called recognises it by its messages.
    /// </param>
    /// <param name="Earlier">
    /// The sessions with the same device this one has taken the place of, the most
    /// recent first - or null when there are none. They are read in and not
    /// written in, and have no earlier ones of their own.
    /// </param>
    /// <remarks>
    /// <b>The earlier ones are kept because two people may begin at the same
    /// moment.</b> A key exchange from outside replaces the session that is there
    /// (XEP-0384, section 5.6), and when both sides have just begun one, both
    /// replace: each then writes in the session the other has given up, and
    /// nothing is readable from there on in either direction. Neither side can see
    /// it coming, and no rule about which session wins helps against a counterpart
    /// that does not follow it. Being able to read in both is what does.
    ///
    /// <b>The associated data belongs to the session and not to the ratchet</b>,
    /// which is why it stands here beside it and not in the
    /// <see cref="RatchetState"/>: the ratchet is handed it at every call and does
    /// not own it.
    ///
    /// It has to be stored all the same. It comes into being once at the key
    /// exchange and goes into every checksum afterwards; without it a restored
    /// session could indeed be continued, but not a single message in it could be
    /// read - and the reason would stand nowhere.
    /// </remarks>
    public sealed record OmemoSessionState(RatchetState         Ratchet,
                                           Byte[]               AssociatedData,
                                           OmemoSessionOrigin?  Origin = null,
                                           IReadOnlyList<OmemoSessionState>?  Earlier = null)
    {

        /// <summary>
        /// How many earlier sessions are kept.
        /// </summary>
        /// <remarks>
        /// Two people beginning at once need one. The others are for a counterpart
        /// that begins anew more than once while something is still under way. It is
        /// a small number on purpose: every one of them is keys on the disk, and a
        /// message nobody can read is tried in all of them.
        /// </remarks>
        public const Int32 MaxEarlier = 3;

        /// <summary>
        /// This session and the earlier ones, in the order they are tried in - each
        /// of them on its own.
        /// </summary>
        public IReadOnlyList<OmemoSessionState> All()
            => [this with { Earlier = null }, .. Earlier ?? []];

        /// <summary>
        /// This session in front of the given ones: from now on it is the one that
        /// is written in. What is too many falls off at the end.
        /// </summary>
        public OmemoSessionState InFrontOf(IEnumerable<OmemoSessionState> Others)
        {

            OmemoSessionState[] earlier = [.. Others.Take(MaxEarlier)];

            return this with { Earlier = earlier.Length > 0 ? earlier : null };

        }

    }

    /// <summary>
    /// The key exchange a session came out of.
    /// </summary>
    /// <param name="BegunHere">
    /// Whether this side began the session - and with that, which of the two uses
    /// below applies.
    /// </param>
    /// <param name="PreKeyId">Which prekey of the side called was used, or 0 for none.</param>
    /// <param name="SignedPreKeyId">Which signed prekey.</param>
    /// <param name="EphemeralKey">The public one-time key of the side calling.</param>
    /// <param name="Answered">
    /// Whether anything has come back in this session. Only of interest to the side
    /// that began it.
    /// </param>
    /// <remarks>
    /// <b>Kept because a key exchange is sent more than once</b> (XEP-0384, section
    /// 4.3): it goes along with every message until the other side has answered, so
    /// that a lost first message does not take all the later ones with it. Both
    /// sides need a memory for that, and it is the same one:
    ///
    /// <list type="bullet">
    /// <item><b>Whoever began</b> has to be able to send the exchange again - these
    ///       values, around a new message.</item>
    /// <item><b>Whoever was called</b> has to recognise it when it comes again. The
    ///       one-time key tells them: the same one means the same session, and only
    ///       the message inside is to be read. Taking it for a new session would
    ///       ask for a prekey that was spent the first time.</item>
    /// </list>
    ///
    /// Nothing in here is secret. All of it has been on the wire.
    /// </remarks>
    public sealed record OmemoSessionOrigin(Boolean  BegunHere,
                                            UInt32   PreKeyId,
                                            UInt32   SignedPreKeyId,
                                            Byte[]   EphemeralKey,
                                            Boolean  Answered = false)
    {

        /// <summary>
        /// Does this key exchange, coming from outside, belong to this session?
        /// </summary>
        /// <remarks>
        /// Never for a session begun here: what comes in then was begun over there,
        /// and is another one whatever it carries.
        /// </remarks>
        public Boolean IsRepeatedBy(OmemoKeyExchange Exchange)

            => !BegunHere                                &&
               PreKeyId       == Exchange.PreKeyId       &&
               SignedPreKeyId == Exchange.SignedPreKeyId &&
               EphemeralKey.SequenceEqual(Exchange.EphemeralKey);

    }

    /// <summary>
    /// The storage that outlasts a restart.
    /// </summary>
    /// <remarks>
    /// <b>Without it every reconnection is a breach of trust.</b> A new identity
    /// key means a new fingerprint, and every comparison any human being has ever
    /// made is thereby worthless. A client that produces new keys at every start
    /// looks to its contacts like an attacker - every time.
    ///
    /// <b>And the running sessions have to come along.</b> A newly begun session
    /// would have a different root key; the counterpart would get messages whose
    /// checksum is not right, and that in turn looks like an attack.
    ///
    /// What this storage contains is without exception secret: the identity key,
    /// the prekeys, every chain key. <b>Whoever reads it reads the conversations
    /// along</b> - the past ones only as far as their keys are still there, the
    /// future ones entirely.
    /// </remarks>
    public interface IOmemoStore
    {

        /// <summary>
        /// One's own key material, or null at the first start.
        /// </summary>
        OmemoIdentityState? LoadIdentity();

        /// <summary>
        /// Stores one's own key material.
        /// </summary>
        void SaveIdentity(OmemoIdentityState state);

        /// <summary>
        /// A stored session, or null.
        /// </summary>
        OmemoSessionState? LoadSession(String bareJid, UInt32 deviceId);

        /// <summary>
        /// Stores a session and replaces an existing one.
        /// </summary>
        void SaveSession(String bareJid, UInt32 deviceId, OmemoSessionState state);

        /// <summary>
        /// All devices this one knows of.
        /// </summary>
        IReadOnlyList<OmemoDeviceRecord> KnownDevices();

        /// <summary>
        /// Stores a device record and replaces an existing one.
        /// </summary>
        void SaveDevice(OmemoDeviceRecord record);

        /// <summary>
        /// The part for the older version of OMEMO, or null when this storage has
        /// none - then only the newer one can be spoken with it.
        /// </summary>
        /// <remarks>
        /// Apart from the rest, because a device may have the same number in both:
        /// its sessions are two, and so are the forms of its identity key.
        /// </remarks>
        IOmemoStore? Legacy
            => null;

    }

    /// <summary>
    /// Behaviour shared by all storages - everything that does not depend on where
    /// it is written to.
    /// </summary>
    public static class OmemoStoreExtensions
    {

        #region Loading / storing the identity

        /// <summary>
        /// One's own key material - out of the storage, or freshly produced and
        /// stored.
        /// </summary>
        /// <remarks>
        /// Both in one call, and that is deliberate: whoever loads first and then
        /// produces it themselves on null forgets the storing sooner or later - and
        /// does not notice, because at the next start something is produced again.
        /// The error would look like a new client, and that is exactly the case
        /// this storage is meant to prevent.
        /// </remarks>
        /// <param name="store">The storage.</param>
        /// <param name="protocol">The version of OMEMO, without a value the newer one.</param>
        /// <param name="sameDevice">
        /// The identity of this device in the other version. Number and identity key
        /// are taken from it, and what is stored for another one is replaced.
        /// </param>
        public static OmemoIdentity LoadOrCreateIdentity(this IOmemoStore  store,
                                                         OmemoProtocol?    protocol    = null,
                                                         OmemoIdentity?    sameDevice  = null)
        {

            if (store.LoadIdentity() is OmemoIdentityState stored &&
                (sameDevice is null ||
                 (stored.DeviceId == sameDevice.DeviceId &&
                  stored.IdentityPrivateKey.SequenceEqual(sameDevice.IdentityKey.PrivateKey))))
            {
                return OmemoIdentity.Import(stored, protocol);
            }

            var fresh = OmemoIdentity.Create(sameDevice?.DeviceId, sameDevice?.IdentityKey, protocol);

            store.SaveIdentity(fresh.Export());

            return fresh;

        }

        #endregion

        #region KnownDevice(store, bareJid, deviceId)

        /// <summary>
        /// What is on file about a foreign device, or null when it has never been
        /// here.
        /// </summary>
        /// <remarks>
        /// The same lookup three methods below used to carry each for itself. It is
        /// one method because the comparison has a rule in it that has to be the
        /// same everywhere: a bare JID is compared case-insensitively (RFC 7622,
        /// section 3.2, on the localpart of an address that was once typed by a
        /// human being), and one of three copies quietly getting that wrong is a
        /// device that counts as unknown on reading and as known on writing.
        /// </remarks>
        public static OmemoDeviceRecord? KnownDevice(this IOmemoStore  store,
                                                     String            bareJid,
                                                     UInt32            deviceId)

            => store.KnownDevices()
                    .FirstOrDefault(device => device.DeviceId == deviceId &&
                                              String.Equals(device.BareJid, bareJid,
                                                            StringComparison.OrdinalIgnoreCase));

        #endregion

        #region RecordIdentity(store, bareJid, deviceId, identityKey)

        /// <summary>
        /// Notes down the identity key of a foreign device and reports whether it
        /// is new, known or <b>a different one from last time</b>.
        /// </summary>
        /// <remarks>
        /// <b>A changed key is never taken over silently.</b> There are exactly two
        /// explanations for it: the human being has set up their device anew - or
        /// somebody is pushing in between. From outside the two cannot be told
        /// apart, and that is why it is not a decision a program can make.
        ///
        /// The old record stays standing in this case, together with its trust
        /// decision. Whoever overwrote it would turn a confirmed identity into an
        /// unconfirmed one without anybody noticing - and the warning would be gone
        /// after the first look.
        /// </remarks>
        public static OmemoIdentityCheck RecordIdentity(this IOmemoStore  store,
                                                        String            bareJid,
                                                        UInt32            deviceId,
                                                        Byte[]            identityKey)
        {

            var known = store.KnownDevice(bareJid, deviceId);

            if (known is null)
            {

                store.SaveDevice(new OmemoDeviceRecord(bareJid,
                                                       deviceId,
                                                       identityKey,
                                                       OmemoTrust.Undecided,
                                                       DateTimeOffset.UtcNow));

                return OmemoIdentityCheck.New;

            }

            return known.IdentityKey.SequenceEqual(identityKey)
                       ? OmemoIdentityCheck.Known
                       : OmemoIdentityCheck.Changed;

        }

        #endregion

        #region TrustOf(store, bareJid, deviceId) / SetTrust(...)

        /// <summary>
        /// How this device stands towards a foreign one - undecided when it is
        /// unknown.
        /// </summary>
        public static OmemoTrust TrustOf(this IOmemoStore store, String bareJid, UInt32 deviceId)
            => store.KnownDevice(bareJid, deviceId)?.Trust
                   ?? OmemoTrust.Undecided;

        /// <summary>
        /// Decides about a device.
        /// </summary>
        /// <returns>false when the device is unknown - then there is nothing to decide.</returns>
        /// <remarks>
        /// About an unknown device nothing can be decided, and that is no
        /// formality: a trust decision concerns a <i>key</i>, not a number. Whoever
        /// made it in advance for a device identifier would have made it for the
        /// first key that turns up under this number - and that can be anybody.
        /// </remarks>
        public static Boolean SetTrust(this IOmemoStore  store,
                                       String            bareJid,
                                       UInt32            deviceId,
                                       OmemoTrust        trust)
        {

            var known = store.KnownDevice(bareJid, deviceId);

            if (known is null)
                return false;

            store.SaveDevice(known with { Trust = trust });

            return true;

        }

        #endregion

    }

}
