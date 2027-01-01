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

#region Usings

using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Parameters;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr
{

    /// <summary>
    /// The older OMEMO, <c>eu.siacs.conversations.axolotl</c> - XEP-0384 up to
    /// version 0.3.
    /// </summary>
    /// <remarks>
    /// <b>That specification does not say how a message is encrypted.</b> It names
    /// the protocol of the Signal library, version 3, and leaves the rest to it. So
    /// the values here come from python-oldmemo, which took them from that library
    /// and names the place for each, and they are checked against it.
    ///
    /// <b>It protects less than the newer one.</b> Only the text is encrypted.
    /// What a message answers or corrects stands beside it in the clear, and no
    /// sender is named inside.
    /// </remarks>
    internal sealed class LegacyOmemoProtocol : OmemoProtocol
    {

        #region Data

        /// <summary>
        /// The XML namespace.
        /// </summary>
        public const String LegacyNamespace = "eu.siacs.conversations.axolotl";

        /// <summary>
        /// The version of the Signal protocol in front of every message: 3, and 3 as
        /// the newest one spoken.
        /// </summary>
        private const Byte VersionByte    = 0x33;

        /// <summary>
        /// What stands in front of every public key and says that it is one of
        /// Curve25519.
        /// </summary>
        private const Byte KeyType        = 0x05;

        /// <summary>
        /// Half of what the newer version keeps.
        /// </summary>
        private const Int32 MacLength     = 8;

        private const Int32 KeyLength     = 16;
        private const Int32 TagLength     = 16;
        private const Int32 IVLength      = 12;

        #endregion

        #region Properties

        public   override String  Namespace           => LegacyNamespace;
        internal override String  KeyAgreementInfo    => "WhisperText";
        internal override String  RootChainInfo       => "WhisperRatchet";
        internal override String  MessageKeyInfo      => "WhisperMessageKeys";

        #endregion

        #region Keys

        /// <summary>
        /// As it is, in Montgomery form - which is also what the clients of this
        /// version show as a fingerprint.
        /// </summary>
        internal override Byte[] PublicIdentityKey(Curve25519KeyPair IdentityKey)
            => IdentityKey.PublicKey;

        internal override Byte[] KeyForAgreement(Byte[] IdentityKey)
            => IdentityKey;

        internal override Byte[] SignedBytes(Byte[] SignedPreKey)
            => WithType(SignedPreKey);

        /// <remarks>
        /// The identity key travels in Montgomery form, and that form does not say
        /// which of two points is meant. The signature does, in the one bit of it
        /// that is always zero otherwise. Ours has it cleared, because
        /// <see cref="Curve25519.Sign"/> chooses the key so; the older signatures
        /// of the Signal library have it set for every other key.
        /// </remarks>
        internal override Boolean SignatureIsValid(OmemoBundle Bundle)
        {

            if (Bundle.IdentityKey.Length           != Curve25519.KeyLength ||
                Bundle.SignedPreKeySignature.Length != Curve25519.SignatureLength)
                return false;

            try
            {

                var signature    = (Byte[]) Bundle.SignedPreKeySignature.Clone();
                var sign         = (Byte) (signature[^1] & 0x80);
                signature[^1]   &= 0x7F;

                var identityKey  = Curve25519.MontgomeryToEdwards(Bundle.IdentityKey);
                identityKey[^1] |= sign;

                return Curve25519.VerifyEdwards(identityKey, SignedBytes(Bundle.SignedPreKey), signature);

            }
            catch (CryptographicException)
            {
                return false;
            }

        }

        internal override Byte[] AssociatedData(Byte[] InitiatorIdentityKey, Byte[] ResponderIdentityKey)
            => [.. WithType(InitiatorIdentityKey), .. WithType(ResponderIdentityKey)];

        /// <summary>
        /// Whoever <b>sends</b> comes first, and not whoever began the session.
        /// </summary>
        /// <remarks>
        /// Written down nowhere but in the code of the Signal library. As long as
        /// only the side that began it writes, both are the same - so a client that
        /// gets this wrong reads the first message and not the answer.
        /// </remarks>
        internal override Byte[] AssociatedDataFor(OmemoSessionState Session, Boolean Sending)
        {

            var data = Session.AssociatedData;
            var half = data.Length / 2;

            return Session.Origin?.BegunHere == Sending
                       ? data
                       : [.. data[half..], .. data[..half]];

        }

        internal static Byte[] WithType(Byte[] PublicKey)
            => [KeyType, .. PublicKey];

        /// <summary>
        /// A public key as it came over the wire.
        /// </summary>
        /// <exception cref="FormatException">When it is not one of Curve25519.</exception>
        internal static Byte[] WithoutType(Byte[] Data)
            => Data.Length == Curve25519.KeyLength + 1 && Data[0] == KeyType
                   ? Data[1..]
                   : throw new FormatException("That is no public key of Curve25519 with its type in front.");

        #endregion

        #region The ratchet

        /// <summary>
        /// One further than it says.
        /// </summary>
        /// <remarks>
        /// The Signal library does not send the length of the chain but the number
        /// of the last message in it, and reads neither. Taken at its word, the key
        /// of that last message would not be set aside, and when it is the one that
        /// comes late it could not be read.
        /// </remarks>
        internal override UInt32 EndOfChain(UInt32 PreviousChainLength)
            => PreviousChainLength == UInt32.MaxValue
                   ? PreviousChainLength
                   : PreviousChainLength + 1;

        internal override Byte[] Mac(Byte[] AuthKey, Byte[] AssociatedData, RatchetHeader Header, Byte[] Ciphertext)
            => Mac(AuthKey, AssociatedData, Covered(Header, Ciphertext));

        /// <summary>
        /// Over the bytes that came, and not over what would be written for them.
        /// </summary>
        internal override Byte[] MacOf(Byte[] AuthKey, Byte[] AssociatedData, RatchetMessage Message)
            => Mac(AuthKey, AssociatedData, Message.Covered ?? Covered(Message.Header, Message.Ciphertext));

        private static Byte[] Mac(Byte[] AuthKey, Byte[] AssociatedData, Byte[] Covered)
        {

            Byte[] data = [.. AssociatedData, .. Covered];

            return HMACSHA256.HashData(AuthKey, data)[..MacLength];

        }

        /// <summary>
        /// The version and the message of the Signal library: ratchet key = 1,
        /// number = 2, length of the chain before = 3, ciphertext = 4.
        /// </summary>
        private static Byte[] Covered(RatchetHeader Header, Byte[] Ciphertext)
        {

            var bytes = new List<Byte> { VersionByte };

            Protobuf.WriteBytes  (bytes, 1, WithType(Header.DhPublicKey));
            Protobuf.WriteUInt32 (bytes, 2, Header.MessageNumber);
            Protobuf.WriteUInt32 (bytes, 3, Header.PreviousChainLength);
            Protobuf.WriteBytes  (bytes, 4, Ciphertext);

            return [.. bytes];

        }

        #endregion

        #region On the wire

        /// <summary>
        /// The message, and the HMAC simply behind it.
        /// </summary>
        internal override Byte[] Encode(RatchetMessage Message)
            => [.. Message.Covered ?? Covered(Message.Header, Message.Ciphertext), .. Message.Mac];

        internal override RatchetMessage Decode(Byte[] Data)
        {

            if (Data.Length <= MacLength + 1)
                throw new FormatException("The message is too short.");

            var covered = Data[..^MacLength];

            RefuseOtherVersions(covered);

            Byte[]?  ratchetKey = null, ciphertext = null;
            UInt32?  number     = null;
            UInt32   previous   = 0;

            foreach (var (field, _, value, content) in Protobuf.Read(covered[1..]))
                switch (field)
                {
                    case 1: ratchetKey  = WithoutType(content);  break;
                    case 2: number      = (UInt32) value;        break;
                    case 3: previous    = (UInt32) value;        break;
                    case 4: ciphertext  = content;               break;
                }

            if (ratchetKey is null || number is null || ciphertext is not { Length: > 0 })
                throw new FormatException("The message is missing a mandatory field.");

            return new RatchetMessage(new RatchetHeader(ratchetKey, previous, number.Value),
                                      ciphertext,
                                      Data[^MacLength..],
                                      covered);

        }

        /// <remarks>
        /// prekey = 1, one-time key = 2, identity key = 3, message = 4, signed
        /// prekey = 6. Field 5 is a number of the Signal library that OMEMO has no
        /// use for.
        /// </remarks>
        internal override Byte[] EncodeExchange(OmemoKeyExchange Exchange)
        {

            var bytes = new List<Byte> { VersionByte };

            // Without a prekey the field is absent, and not zero.
            if (Exchange.PreKeyId != 0)
                Protobuf.WriteUInt32(bytes, 1, Exchange.PreKeyId);

            Protobuf.WriteBytes  (bytes, 2, WithType(Exchange.EphemeralKey));
            Protobuf.WriteBytes  (bytes, 3, WithType(Exchange.IdentityKey));
            Protobuf.WriteBytes  (bytes, 4, Exchange.Message);
            Protobuf.WriteUInt32 (bytes, 6, Exchange.SignedPreKeyId);

            return [.. bytes];

        }

        internal override OmemoKeyExchange DecodeExchange(Byte[] Data)
        {

            if (Data.Length < 2)
                throw new FormatException("The key exchange is too short.");

            RefuseOtherVersions(Data);

            UInt32   preKeyId     = 0;
            UInt32?  signedPreKeyId = null;
            Byte[]?  identityKey  = null, ephemeralKey = null, message = null;

            foreach (var (field, _, value, content) in Protobuf.Read(Data[1..]))
                switch (field)
                {
                    case 1: preKeyId        = (UInt32) value;        break;
                    case 2: ephemeralKey    = WithoutType(content);  break;
                    case 3: identityKey     = WithoutType(content);  break;
                    case 4: message         = content;               break;
                    case 6: signedPreKeyId  = (UInt32) value;        break;
                }

            if (signedPreKeyId is null || identityKey is null || ephemeralKey is null || message is not { Length: > 0 })
                throw new FormatException("The key exchange is missing a mandatory field.");

            return new OmemoKeyExchange(preKeyId, signedPreKeyId.Value, identityKey, ephemeralKey, message);

        }

        /// <summary>
        /// The upper half of the first byte is the version that was written in.
        /// </summary>
        private static void RefuseOtherVersions(Byte[] Data)
        {
            if (Data[0] >> 4 != VersionByte >> 4)
                throw new FormatException($"Version {Data[0] >> 4} of the protocol is not spoken here.");
        }

        #endregion

        #region ToXml(Element) / TryRead(Stanza, OwnBareJid, out Element)

        /// <remarks>
        /// The header names devices and not whose they are, so the keys of all
        /// accounts stand side by side.
        /// </remarks>
        public override XElement ToXml(OmemoEncryptedElement Element)
        {

            XNamespace ns = LegacyNamespace;

            var header = new XElement(ns + "header", new XAttribute("sid", Element.SenderDeviceId));

            foreach (var key in Element.Keys.Values.SelectMany(keys => keys))
                header.Add(new XElement(ns + "key",
                                        new XAttribute("rid", key.DeviceId),
                                        key.IsKeyExchange ? new XAttribute("prekey", "true") : null,
                                        Convert.ToBase64String(key.Data)));

            header.Add(new XElement(ns + "iv", Convert.ToBase64String(Element.IV ?? [])));

            return new XElement(ns + "encrypted",
                                header,
                                Element.Payload is not null
                                    ? new XElement(ns + "payload", Convert.ToBase64String(Element.Payload))
                                    : null);

        }

        /// <summary>
        /// Reads the element out of a stanza.
        /// </summary>
        /// <param name="Stanza">The stanza.</param>
        /// <param name="OwnBareJid">
        /// One's own account. The keys are noted down as meant for it, because the
        /// element does not say whom they are for and only ours are looked for.
        /// </param>
        /// <param name="Element">What was read.</param>
        internal static Boolean TryRead(XElement Stanza, JID OwnBareJid, out OmemoEncryptedElement? Element)
        {

            Element = null;

            var header = Stanza.Child(LegacyNamespace, "encrypted")?.Child(LegacyNamespace, "header");

            if (header is null || !UInt32.TryParse(header.Attr("sid"), out var sender))
                return false;

            try
            {

                var keys = new List<OmemoKey>();

                foreach (var key in header.Children(LegacyNamespace, "key"))
                {

                    if (!UInt32.TryParse(key.Attr("rid"), out var device))
                        return false;

                    keys.Add(new OmemoKey(device,
                                          Convert.FromBase64String(key.Value.Trim()),
                                          key.Attr("prekey") is "true" or "1"));

                }

                var iv       = header.Child(LegacyNamespace, "iv")?.Value.Trim();
                var payload  = Stanza.Child(LegacyNamespace, "encrypted")!.Child(LegacyNamespace, "payload")?.Value.Trim();

                Element = new OmemoEncryptedElement(
                              sender,
                              new Dictionary<JID, IReadOnlyList<OmemoKey>> { [OwnBareJid.Bare] = keys },
                              String.IsNullOrEmpty(payload) ? null : Convert.FromBase64String(payload),
                              String.IsNullOrEmpty(iv)      ? null : Convert.FromBase64String(iv)
                          );

                return true;

            }
            catch (FormatException)
            {
                return false;
            }

        }

        #endregion

        #region The content

        /// <summary>
        /// AES-128-GCM over the text alone. Key and tag go through the sessions,
        /// the rest goes to everybody.
        /// </summary>
        internal override (Byte[] KeyMaterial, Byte[] Payload, Byte[]? IV) Encrypt(IReadOnlyList<XElement>  Content,
                                                                                  JID                      Sender)
        {

            var text        = Encoding.UTF8.GetBytes(Content.FirstOrDefault(element => element.Name.LocalName == "body")?.Value ?? "");
            var key         = RandomNumberGenerator.GetBytes(KeyLength);
            var iv          = RandomNumberGenerator.GetBytes(IVLength);
            var ciphertext  = new Byte[text.Length];
            var tag         = new Byte[TagLength];

            using var aes = new AesGcm(key, TagLength);

            aes.Encrypt(iv, text, ciphertext, tag);

            return ([.. key, .. tag], ciphertext, iv);

        }

        /// <remarks>
        /// With BouncyCastle, because the class of .NET takes an IV of 12 bytes and
        /// nothing else, and older clients draw 16.
        /// </remarks>
        internal override (IReadOnlyList<XElement> Content, JID? From)? Decrypt(OmemoEncryptedElement  Element,
                                                                               Byte[]                 KeyMaterial,
                                                                               JID                    Sender)
        {

            if (KeyMaterial.Length != KeyLength + TagLength)
                throw new CryptographicException($"Key and tag have {KeyMaterial.Length} bytes between them, and not {KeyLength + TagLength}.");

            if (Element.IV is not { Length: 12 or 16 } iv)
                throw new CryptographicException($"The IV has {Element.IV?.Length ?? 0} bytes, and not 12 or 16.");

            var cipher  = new GcmBlockCipher(new AesEngine());
            cipher.Init(false, new AeadParameters(new KeyParameter(KeyMaterial[..KeyLength]), TagLength * 8, iv));

            Byte[] sealedText = [.. Element.Payload!, .. KeyMaterial[KeyLength..]];

            var text    = new Byte[cipher.GetOutputSize(sealedText.Length)];

            try
            {
                var length = cipher.ProcessBytes(sealedText, 0, sealedText.Length, text, 0);
                cipher.DoFinal(text, length);
            }
            catch (InvalidCipherTextException)
            {
                throw new CryptographicException("The tag of the payload is not right - it was altered on the way.");
            }

            return ([new XElement(XName.Get("body", "jabber:client"), Encoding.UTF8.GetString(text))], null);

        }

        internal override (Byte[] KeyMaterial, Byte[]? IV) Empty()
            => (RandomNumberGenerator.GetBytes(KeyLength), RandomNumberGenerator.GetBytes(IVLength));

        #endregion

    }

}
