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

using System.Xml.Linq;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr
{

    /// <summary>
    /// What one version of OMEMO does differently from the other.
    /// </summary>
    /// <remarks>
    /// Two versions are in use and neither can read the other:
    /// <c>urn:xmpp:omemo:2</c>, and the older one under the name of the client it
    /// came from, <c>eu.siacs.conversations.axolotl</c>. Conversations, Gajim and
    /// Dino speak the older one only.
    ///
    /// Both are X3DH and a double ratchet, and how a session begins, is repeated,
    /// answered and kept is the same for both - that stays in
    /// <see cref="OmemoManager"/>, once. What differs are labels, encodings and the
    /// shape of the element, and those are here.
    /// </remarks>
    public abstract class OmemoProtocol
    {

        #region The two versions

        /// <summary>
        /// <c>urn:xmpp:omemo:2</c>, XEP-0384 from version 0.8 on.
        /// </summary>
        public static OmemoProtocol Omemo2    { get; } = new Omemo2Protocol();

        /// <summary>
        /// <c>eu.siacs.conversations.axolotl</c>, XEP-0384 up to version 0.3.
        /// </summary>
        public static OmemoProtocol Legacy    { get; } = new LegacyOmemoProtocol();

        #endregion

        #region Properties

        /// <summary>
        /// The XML namespace of the version.
        /// </summary>
        public   abstract String  Namespace           { get; }

        /// <summary>
        /// The info string of the key agreement (X3DH).
        /// </summary>
        internal abstract String  KeyAgreementInfo    { get; }

        /// <summary>
        /// The info string of the root chain.
        /// </summary>
        internal abstract String  RootChainInfo       { get; }

        /// <summary>
        /// The info string for the material of a message key.
        /// </summary>
        internal abstract String  MessageKeyInfo      { get; }

        #endregion

        #region Keys

        /// <summary>
        /// The public identity key in the form this version publishes, compares and
        /// shows as a fingerprint.
        /// </summary>
        internal abstract Byte[] PublicIdentityKey(Curve25519KeyPair IdentityKey);

        /// <summary>
        /// A published identity key in the form the key agreement needs.
        /// </summary>
        internal abstract Byte[] KeyForAgreement(Byte[] IdentityKey);

        /// <summary>
        /// The bytes of a signed prekey that the signature is made over.
        /// </summary>
        internal abstract Byte[] SignedBytes(Byte[] SignedPreKey);

        /// <summary>
        /// Whether the signature over the signed prekey of a bundle is right.
        /// </summary>
        internal abstract Boolean SignatureIsValid(OmemoBundle Bundle);

        /// <summary>
        /// The associated data of a session: both identity keys, whoever began it
        /// first.
        /// </summary>
        internal abstract Byte[] AssociatedData(Byte[] InitiatorIdentityKey, Byte[] ResponderIdentityKey);

        /// <summary>
        /// The associated data of a session, as it is needed for one message.
        /// </summary>
        /// <param name="Session">The session.</param>
        /// <param name="Sending">Whether the message goes out.</param>
        internal abstract Byte[] AssociatedDataFor(OmemoSessionState Session, Boolean Sending);

        #endregion

        #region The ratchet

        /// <summary>
        /// Up to which number the keys of the chain before are set aside, when a
        /// message announces that chain to have been so long.
        /// </summary>
        internal abstract UInt32 EndOfChain(UInt32 PreviousChainLength);

        /// <summary>
        /// The truncated HMAC of a ratchet message.
        /// </summary>
        internal abstract Byte[] Mac(Byte[] AuthKey, Byte[] AssociatedData, RatchetHeader Header, Byte[] Ciphertext);

        /// <summary>
        /// The HMAC a message that came in would have to carry.
        /// </summary>
        internal abstract Byte[] MacOf(Byte[] AuthKey, Byte[] AssociatedData, RatchetMessage Message);

        #endregion

        #region On the wire

        internal abstract Byte[]            Encode          (RatchetMessage    Message);
        internal abstract RatchetMessage    Decode          (Byte[]            Data);
        internal abstract Byte[]            EncodeExchange  (OmemoKeyExchange  Exchange);
        internal abstract OmemoKeyExchange  DecodeExchange  (Byte[]            Data);

        /// <summary>
        /// The <c>&lt;encrypted/&gt;</c> element.
        /// </summary>
        public   abstract XElement          ToXml           (OmemoEncryptedElement Element);

        #endregion

        #region The content

        /// <summary>
        /// Encrypts the content of a message.
        /// </summary>
        /// <returns>
        /// What goes to every device through its session, and what goes to all of
        /// them together.
        /// </returns>
        internal abstract (Byte[] KeyMaterial, Byte[] Payload, Byte[]? IV) Encrypt(IReadOnlyList<XElement>  Content,
                                                                                  JID                      Sender);

        /// <summary>
        /// Decrypts the content of a message, or null when it names another sender.
        /// </summary>
        /// <exception cref="System.Security.Cryptography.CryptographicException">
        /// When it was altered.
        /// </exception>
        internal abstract (IReadOnlyList<XElement> Content, JID? From)? Decrypt(OmemoEncryptedElement  Element,
                                                                               Byte[]                 KeyMaterial,
                                                                               JID                    Sender);

        /// <summary>
        /// What an empty message carries through the session: nothing anybody reads.
        /// </summary>
        internal abstract (Byte[] KeyMaterial, Byte[]? IV) Empty();

        #endregion

        public override String ToString()
            => Namespace;

    }

    /// <summary>
    /// <c>urn:xmpp:omemo:2</c>.
    /// </summary>
    internal sealed class Omemo2Protocol : OmemoProtocol
    {

        public   override String  Namespace           => OmemoEncryptedElement.Namespace;
        internal override String  KeyAgreementInfo    => X3DH.Info;
        internal override String  RootChainInfo       => DoubleRatchet.RootChainInfo;
        internal override String  MessageKeyInfo      => DoubleRatchet.MessageKeyInfo;

        /// <summary>
        /// "The public key is ALWAYS transferred in its Ed25519 form."
        /// </summary>
        internal override Byte[] PublicIdentityKey(Curve25519KeyPair IdentityKey)
            => Curve25519.MontgomeryToEdwards(IdentityKey.PublicKey);

        internal override Byte[] KeyForAgreement(Byte[] IdentityKey)
            => Curve25519.EdwardsToMontgomery(IdentityKey);

        internal override Byte[] SignedBytes(Byte[] SignedPreKey)
            => SignedPreKey;

        internal override Boolean SignatureIsValid(OmemoBundle Bundle)
            => Bundle.SignatureIsValid();

        internal override Byte[] AssociatedData(Byte[] InitiatorIdentityKey, Byte[] ResponderIdentityKey)
            => X3DH.AssociatedData(InitiatorIdentityKey, ResponderIdentityKey);

        internal override Byte[] AssociatedDataFor(OmemoSessionState Session, Boolean Sending)
            => Session.AssociatedData;

        internal override UInt32 EndOfChain(UInt32 PreviousChainLength)
            => PreviousChainLength;

        internal override Byte[] Mac(Byte[] AuthKey, Byte[] AssociatedData, RatchetHeader Header, Byte[] Ciphertext)
            => DoubleRatchet.Mac(AuthKey, AssociatedData, Header, Ciphertext);

        internal override Byte[] MacOf(Byte[] AuthKey, Byte[] AssociatedData, RatchetMessage Message)
            => DoubleRatchet.Mac(AuthKey, AssociatedData, Message.Header, Message.Ciphertext);

        internal override Byte[] Encode(RatchetMessage Message)
            => OmemoWireFormat.Encode(Message);

        internal override RatchetMessage Decode(Byte[] Data)
            => OmemoWireFormat.Decode(Data);

        internal override Byte[] EncodeExchange(OmemoKeyExchange Exchange)
            => Exchange.Encode();

        internal override OmemoKeyExchange DecodeExchange(Byte[] Data)
            => OmemoKeyExchange.Decode(Data);

        public override XElement ToXml(OmemoEncryptedElement Element)
            => Element.ToXml();

        /// <summary>
        /// The envelope per XEP-0420 - with one's own sender in it, so that the
        /// message cannot be passed on under a foreign name.
        /// </summary>
        internal override (Byte[] KeyMaterial, Byte[] Payload, Byte[]? IV) Encrypt(IReadOnlyList<XElement>  Content,
                                                                                  JID                      Sender)
        {

            var envelope = new SceEnvelope(Content,
                                           From: Sender.ToString(),
                                           Time: DateTimeOffset.UtcNow).ToXml();

            var payload  = OmemoPayloadCipher.Encrypt(
                               System.Text.Encoding.UTF8.GetBytes(envelope.ToString(SaveOptions.DisableFormatting)));

            return (payload.KeyAndHmac, payload.Ciphertext, null);

        }

        internal override (IReadOnlyList<XElement> Content, JID? From)? Decrypt(OmemoEncryptedElement  Element,
                                                                               Byte[]                 KeyMaterial,
                                                                               JID                    Sender)
        {

            var raw = OmemoPayloadCipher.Decrypt(Element.Payload!, KeyMaterial);

            return SceEnvelope.TryRead(XElement.Parse(System.Text.Encoding.UTF8.GetString(raw)),
                                       out var envelope,
                                       Sender)
                       ? (envelope!.Content, JID.TryParse(envelope.From))
                       : null;

        }

        internal override (Byte[] KeyMaterial, Byte[]? IV) Empty()
            => (new Byte[32], null);

    }

}
