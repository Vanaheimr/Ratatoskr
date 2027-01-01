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
    /// How the older OMEMO publishes devices and their keys.
    /// </summary>
    /// <remarks>
    /// Every device has a node of its own for its bundle, where the newer version
    /// keeps all of them in one. So no device can push out the keys of another here.
    /// </remarks>
    public static class LegacyOmemoPep
    {

        /// <summary>
        /// The node of the device list.
        /// </summary>
        public const String DevicesNode = "eu.siacs.conversations.axolotl.devicelist";

        /// <summary>
        /// The id an entry is published under.
        /// </summary>
        /// <remarks>
        /// Not asked for when reading: the specification does not prescribe one, so
        /// the newest entry is taken, whatever it is called.
        /// </remarks>
        public const String ItemId      = "current";

        /// <summary>
        /// The node of the bundle of one device.
        /// </summary>
        public static String BundleNode(UInt32 DeviceId)
            => $"eu.siacs.conversations.axolotl.bundles:{DeviceId}";


        #region The device list

        /// <summary>
        /// The list as XML. Labels are not part of this version.
        /// </summary>
        public static XElement ToXml(OmemoDeviceList List)
        {

            XNamespace ns = LegacyOmemoProtocol.LegacyNamespace;

            return new XElement(ns + "list",
                                List.Devices.Select(device => new XElement(ns + "device",
                                                                           new XAttribute("id", device.Id))));

        }

        public static Boolean TryReadDeviceList(XElement XML, out OmemoDeviceList? List)
        {

            List = null;

            if (XML.Name != XName.Get("list", LegacyOmemoProtocol.LegacyNamespace))
                return false;

            var devices = new List<OmemoDevice>();

            foreach (var device in XML.Children(LegacyOmemoProtocol.LegacyNamespace, "device"))
                if (UInt32.TryParse(device.Attr("id"), out var id) && id > 0)
                    devices.Add(new OmemoDevice(id));

            List = new OmemoDeviceList(devices);

            return true;

        }

        #endregion

        #region The bundle

        public static XElement ToXml(OmemoBundle Bundle)
        {

            XNamespace ns = LegacyOmemoProtocol.LegacyNamespace;

            static String Key(Byte[] PublicKey)
                => Convert.ToBase64String(LegacyOmemoProtocol.WithType(PublicKey));

            return new XElement(ns + "bundle",
                                new XElement(ns + "signedPreKeyPublic",
                                             new XAttribute("signedPreKeyId", Bundle.SignedPreKeyId),
                                             Key(Bundle.SignedPreKey)),
                                new XElement(ns + "signedPreKeySignature",
                                             Convert.ToBase64String(Bundle.SignedPreKeySignature)),
                                new XElement(ns + "identityKey",
                                             Key(Bundle.IdentityKey)),
                                new XElement(ns + "prekeys",
                                             Bundle.PreKeys.Select(preKey =>
                                                 new XElement(ns + "preKeyPublic",
                                                              new XAttribute("preKeyId", preKey.Id),
                                                              Key(preKey.PublicKey)))));

        }

        /// <summary>
        /// Reads a bundle. Its signature is not checked here.
        /// </summary>
        public static Boolean TryReadBundle(XElement XML, out OmemoBundle? Bundle)
        {

            Bundle = null;

            const String ns = LegacyOmemoProtocol.LegacyNamespace;

            if (XML.Name != XName.Get("bundle", ns))
                return false;

            static Byte[] Key(XElement? Element)
                => LegacyOmemoProtocol.WithoutType(Convert.FromBase64String(Element?.Value.Trim() ?? ""));

            try
            {

                var signedPreKey = XML.Child(ns, "signedPreKeyPublic");

                if (!UInt32.TryParse(signedPreKey?.Attr("signedPreKeyId"), out var signedPreKeyId))
                    return false;

                var preKeys = new List<OmemoPreKey>();

                foreach (var preKey in XML.Child(ns, "prekeys")?.Children(ns, "preKeyPublic") ?? [])
                {

                    // The number 0 stands for "without a prekey" in a key exchange
                    // here, so a prekey of that number is left to others.
                    if (!UInt32.TryParse(preKey.Attr("preKeyId"), out var id) || id == 0)
                        continue;

                    try
                    {
                        preKeys.Add(new OmemoPreKey(id, Key(preKey)));
                    }
                    catch (FormatException)
                    {
                        // One crooked prekey does not take the others with it.
                    }

                }

                var signature = Convert.FromBase64String(XML.Child(ns, "signedPreKeySignature")?.Value.Trim() ?? "");

                if (signature.Length != Curve25519.SignatureLength)
                    return false;

                Bundle = new OmemoBundle(Key(XML.Child(ns, "identityKey")),
                                         signedPreKeyId,
                                         Key(signedPreKey),
                                         signature,
                                         preKeys);

                return true;

            }
            catch (FormatException)
            {
                return false;
            }

        }

        #endregion

    }

}
