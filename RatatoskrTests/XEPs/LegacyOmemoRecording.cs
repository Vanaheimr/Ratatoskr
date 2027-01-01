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

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Tests
{

    /// <summary>
    /// Two conversations with python-oldmemo 2.1.0, as they went over the wire.
    /// </summary>
    /// <remarks>
    /// A client nobody here wrote is the only thing that can say whether the older
    /// OMEMO was understood: two of our own agree with each other about anything.
    /// So what it wrote is kept here, together with what this side had in its
    /// storage at that moment - including secret keys, which belong to nobody and
    /// were made for this.
    ///
    /// Of the two identities one has the sign of its Ed25519 form set and the other
    /// one has not, because that bit travels in a place of its own. Of the prekeys
    /// of the bundles only two are left each.
    /// </remarks>
    internal static class LegacyOmemoRecording
    {

        /// <summary>
        /// A conversation: our storage, their bundle and what they wrote.
        /// </summary>
        internal sealed record Conversation(String Store, String Bundle, String[] Messages);

        /// <summary>
        /// They begin, and both messages bring the key exchange along.
        /// </summary>
        internal static readonly Conversation TheyBegin = new (
            """{"Identity":{"DeviceId":78594417,"IdentityPrivateKey":"UPng8XOkQV/f9tsCM0PzGp5uHQ8aLAGlWJgsbYOOEXM=","SignedPreKeyId":1,"SignedPreKeyPrivateKey":"WBdES7nrn/cj6AsCPiE4wwi3g5/A5grl3EPNY2/1sF8=","SignedPreKeySignature":"odQBOTAvj9p4NmDhrAEUDhihAbbeAIPC9dxEw9wlKireNzZltpxQY+/51dE23x7XnIQMmofeLgSHrmL7vQySAw==","PreKeys":[{"Id":1,"PrivateKey":"oNQ/1TEFhxMIT8cArro93s1pes7liuqYYxADmhTdDFg="},{"Id":2,"PrivateKey":"ENlSrEHJO2UnHVM60nMxGth77hwHvLSiqVJiuPReLGs="},{"Id":3,"PrivateKey":"GM8/ji2AJoilahxFwT6ex2z3zs7zamOu5rYZGFertH4="}],"SignedPreKeyCreatedAt":"2027-01-01T00:31:55.9885494+00:00"},"Sessions":[],"Devices":[],"Legacy":{"Identity":{"DeviceId":78594417,"IdentityPrivateKey":"UPng8XOkQV/f9tsCM0PzGp5uHQ8aLAGlWJgsbYOOEXM=","SignedPreKeyId":1,"SignedPreKeyPrivateKey":"UJPZkCe32o/GdfHFpGEljDEwOOI/ixcMndwPK5RBt2M=","SignedPreKeySignature":"oluqw4vYTCTsbeFZXMa7g6D/FoNieDmNLycIVopgArn9YfCa10HeHG7hwyA8cydHEXg+LkJ37NFBDVSSrAKUBg==","PreKeys":[{"Id":1,"PrivateKey":"qNjmTGNNcxzCjFLHKLtQAe5hr1ieopdVxtJzgpYPk20="},{"Id":2,"PrivateKey":"2PEEnH62KERytyGhpFxmORMDCnE56XTVElo1dDm8eEM="},{"Id":3,"PrivateKey":"KCwCIdvFA3wNSgyyBjgaDXwEIOzKyAjW4F9WPxzMMFs="}],"SignedPreKeyCreatedAt":"2027-01-01T00:31:56.0387951+00:00"},"Sessions":[],"Devices":[]}}""",
            """<bundle xmlns="eu.siacs.conversations.axolotl"><signedPreKeyPublic signedPreKeyId="1">BcVZoMOJcJwF3T46VITORid8MfnpB+jgah4vfOx19Gkv</signedPreKeyPublic><signedPreKeySignature>UzFKnMHAm0sIotzok9W06SzjdM6X4VA3oEBrcLU+9pS2OJXFCWXGnmoy41cWMa9r2kip6IHbjAyf6s0vzyB5ig==</signedPreKeySignature><identityKey>BfVKUMxOlmpl4NlI9cROnSdTcpubsJM0oCPQoK6t3QZR</identityKey><prekeys><preKeyPublic preKeyId="2">BdRluEEwe3s4lj1JlCNVoVVodCi+qJLvxiYUN2Oxcu0A</preKeyPublic><preKeyPublic preKeyId="11">Bca5Qxwz0Pmi8tigxAXH3nccN/n8mnz3MZEvqmR45VML</preKeyPublic></prekeys></bundle>""",
            [
                """<encrypted xmlns="eu.siacs.conversations.axolotl"><header sid="2145758884"><key rid="78594417" prekey="true">MwgBEiEFnMYGCDHfs08jbF/yEVPhR7N+Qr4qerqwxwt2pwJqixIaIQX1SlDMTpZqZeDZSPXETp0nU3Kbm7CTNKAj0KCurd0GUSJiMwohBe1dK0RWZIqTUZovbsPPOZ3kXDHBLlqL7mm0tMMMlg8+EAAYACIwkfXMEQlGtp5Ir9TO2lBkrI37384tYhy5rY1z1byFbMDIsBNCP8HIeK4lmWLq9z8+dNtDNt/WsfMwAQ==</key><iv>qQBdIkxlypZEpAFy</iv></header><payload>R3N+75lhSjKxymxOACsgWK/GJw5G</payload></encrypted>""",
                """<encrypted xmlns="eu.siacs.conversations.axolotl"><header sid="2145758884"><key rid="78594417" prekey="true">MwgBEiEFnMYGCDHfs08jbF/yEVPhR7N+Qr4qerqwxwt2pwJqixIaIQX1SlDMTpZqZeDZSPXETp0nU3Kbm7CTNKAj0KCurd0GUSJiMwohBe1dK0RWZIqTUZovbsPPOZ3kXDHBLlqL7mm0tMMMlg8+EAEYACIwlpxbm/7eSgEZ1z4bHKVo2k2elDfN4dXZtiYWTNk/RtvIqzBepvxs/wBUbv2n3WnZ+qd12pTwRKswAQ==</key><iv>8D4BN6gSeflPIMNc</iv></header><payload>cGk7WC1a5ILZAZPQ+4q8GA==</payload></encrypted>"""
            ]
        );

        /// <summary>
        /// We began; an empty message answers us, and then they write twice.
        /// </summary>
        internal static readonly Conversation WeBegin = new (
            """{"Identity":{"DeviceId":726409188,"IdentityPrivateKey":"4OwciJwUeFLdbvbEnTfHw777jadnD9sMdQN5YWX/aXY=","SignedPreKeyId":1,"SignedPreKeyPrivateKey":"kMdIq2JUkLMiNRFZy8U59y+QlXRfMqA1uo67c6uCWU4=","SignedPreKeySignature":"P/SrdD9qrGuRbWdxWvXtWY99Aw3418bck0xzXtYFQ2Mu0GgCDXRdzife2z9UZTo8I0QWcW+PHxGsMlI9cJ3gBw==","PreKeys":[{"Id":1,"PrivateKey":"GJ1j2i46ZRU19KoioS48JPqP0zs6KLjItbvECrFu010="},{"Id":2,"PrivateKey":"aDxKhus2JTE3i2LeAV/62niqGLTClZPERUzEDfNJEkc="},{"Id":3,"PrivateKey":"YOoKqm8fug2xLPDqDtQy5uvZVaP2S9M/t0y9O+VT/n8="}],"SignedPreKeyCreatedAt":"2027-01-01T00:31:57.3431724+00:00"},"Sessions":[],"Devices":[],"Legacy":{"Identity":{"DeviceId":726409188,"IdentityPrivateKey":"4OwciJwUeFLdbvbEnTfHw777jadnD9sMdQN5YWX/aXY=","SignedPreKeyId":1,"SignedPreKeyPrivateKey":"oFf1nRGIxYUDN3dNsDurZqUEo3NImjIEXMnyOrAgpXU=","SignedPreKeySignature":"Vuj1+jU/PMijNleklloo60tMc9wlDx0KWgFL/gZLp7SspAoMQrmQb3RzT7htL99U0qAfWS6mNFWH8d/Ntw7tCQ==","PreKeys":[{"Id":1,"PrivateKey":"OGv4ULPwbD5M3+AkTXZg3INUn8UyWigBAYolR9i773U="},{"Id":2,"PrivateKey":"0Ovmnv1ygCHyqsXxBcNjrsps6X8LJ+sByyqliMhr41o="},{"Id":3,"PrivateKey":"8N5HJ7gMm/XVsw0u5TI0h3sEtO3Us0vMPRtrMIwXjWc="}],"SignedPreKeyCreatedAt":"2027-01-01T00:31:57.3626614+00:00"},"Sessions":[{"BareJid":"oracle@example.org","DeviceId":75179904,"State":{"Ratchet":{"OwnRatchetPrivateKey":"wBIX11kceuuUfmrIXGVPihR/XY6ltvg2pvSYkH5zZWk=","RemoteRatchetKey":"ag+eFwJp/Bj+uWsYwG5dfb6mPKGbbwkQOQWtNZsNNlg=","RootKey":"sfBuWEYXFwRO6PC0Kag4LlvMjMudD8O9MBSP4eyJCKc=","SendChain":"0Rr1w/8AtzjDLW8rEPD8f0RaMW0SrEFLUPmzgyHFuWw=","SendCount":1,"ReceiveCount":0,"PreviousSendCount":0,"SkippedKeys":[]},"AssociatedData":"BbyEkcQUTXVGh3At5PILfGek2MW81wui/6U+wOkG5BtgBcFpHV+uwazz45Gcecohyo1HKjo/zGrqlaAcfY2TOZlv","Origin":{"BegunHere":true,"PreKeyId":40,"SignedPreKeyId":1,"EphemeralKey":"1LdT4UqThky930ZcuzXqTqaQmwR7PJ4ktH9vu3k4u30=","Answered":false}}}],"Devices":[{"BareJid":"oracle@example.org","DeviceId":75179904,"IdentityKey":"wWkdX67BrPPjkZx5yiHKjUcqOj/MauqVoBx9jZM5mW8=","Trust":0,"FirstSeen":"2027-01-01T00:31:58.5058446+00:00","Fingerprint":"c1691d5faec1acf3e3919c79ca21ca8d472a3a3fcc6aea95a01c7d8d9339996f"}]}}""",
            """<bundle xmlns="eu.siacs.conversations.axolotl"><signedPreKeyPublic signedPreKeyId="1">BWoPnhcCafwY/rlrGMBuXX2+pjyhm28JEDkFrTWbDTZY</signedPreKeyPublic><signedPreKeySignature>wxfMt4lzJSxxWZMy3XfcwcUxQoazNb0OrvYpsH7LBLEVm3WMTbTAAj9FDD7V6vdc+2jkm/X9MwdQluHY+BBICg==</signedPreKeySignature><identityKey>BcFpHV+uwazz45Gcecohyo1HKjo/zGrqlaAcfY2TOZlv</identityKey><prekeys><preKeyPublic preKeyId="2">BVJW228UtwcwaatOIiEcqqZgSMVaMxH6lzOWtXIcQRYr</preKeyPublic><preKeyPublic preKeyId="5">BTjAzHvfdI/wAsMK9PGlaqKvTtDj9MJ+OOPxue0nnkhd</preKeyPublic></prekeys></bundle>""",
            [
                """<encrypted xmlns="eu.siacs.conversations.axolotl"><header sid="75179904"><key rid="726409188">MwohBTXWLM1iVTPB/6box2m6l5ZceAsVNNa/DF/0UIBVa/cwEAAYACIgGZaI1tdfcaOcQFxu5bh2B1Y82DFHwVv1WEOveQ5hCBtzET/Coxx2gA==</key><iv>LlX5AyswbkXPsMKN</iv></header></encrypted>""",
                """<encrypted xmlns="eu.siacs.conversations.axolotl"><header sid="75179904"><key rid="726409188">MwohBTXWLM1iVTPB/6box2m6l5ZceAsVNNa/DF/0UIBVa/cwEAEYACIwftXk55p3OAeGUs5xQy0UF4kBJGGZ/MFHnVVkGKS7G6/TvhvGhAXw0RWFAOSzeP9Pzj0Btm7Bf2w=</key><iv>aoqclckZhm/yqJht</iv></header><payload>vt18hm8MM+0NgNpDeaOPzu0nFgaP</payload></encrypted>""",
                """<encrypted xmlns="eu.siacs.conversations.axolotl"><header sid="75179904"><key rid="726409188">MwohBTXWLM1iVTPB/6box2m6l5ZceAsVNNa/DF/0UIBVa/cwEAIYACIwL8dhAvI2T6XlWAHg79uorhCrFEObvgrui96GkCe3TZsbPuk5dJeD84a9Wf06f0wvV3UNNSgm5bc=</key><iv>Lwk9Ux7Vl9zs9qvs</iv></header><payload>avB6Rzt5EzH7O7LgmQoVqQ==</payload></encrypted>"""
            ]
        );

    }

}
