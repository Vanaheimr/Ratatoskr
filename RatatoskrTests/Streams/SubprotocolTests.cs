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

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Hermod.HTTP;
using org.GraphDefined.Vanaheimr.Ratatoskr;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Tests
{

    /// <summary>
    /// RFC 7395, section 3.1: a WebSocket on which the server has not chosen
    /// <c>xmpp</c> is no XMPP connection, and the client closes it.
    /// </summary>
    /// <remarks>
    /// The WebSocket of .NET refuses an answer that names a subprotocol nobody
    /// offered, and says nothing about one that names none at all - RFC 6455
    /// allows that. So this client used to send its stream header to whatever
    /// WebSocket happened to live at the address, and then reported that no
    /// stream features had come in time.
    ///
    /// The far end is written here and is not <c>XMPPServer</c>: that one
    /// always chooses <c>xmpp</c>, and it is the other answers that are wanted.
    /// </remarks>
    [TestFixture]
    public class SubprotocolTests
    {

        #region (class) FarEnd

        /// <summary>
        /// Completes the upgrade with the given answer about the subprotocol and
        /// writes down what the client does then.
        /// </summary>
        private sealed class FarEnd : IDisposable
        {

            private readonly TcpListener  listener  = new (IPAddress.Loopback, 0);
            private readonly String?      subprotocol;
            private readonly Boolean      answersClose;

            public FarEnd(String?  Subprotocol,
                          Boolean  AnswersClose = true)
            {

                subprotocol   = Subprotocol;
                answersClose  = AnswersClose;

                listener.Start();
                Ended = Task.Run(ServeAsync);

            }

            public Int32                   Port
                => ((IPEndPoint) listener.LocalEndpoint).Port;

            /// <summary>
            /// The upgrade request of the client.
            /// </summary>
            public String                  Request        { get; private set; } = "";

            /// <summary>
            /// Every text frame the client sent.
            /// </summary>
            public ConcurrentQueue<String> Frames         { get; } = new();

            /// <summary>
            /// The reason in the client's close frame, when there was one.
            /// </summary>
            public WebSocketCloseStatus?   CloseStatus    { get; private set; }

            /// <summary>
            /// Over as soon as the client has let go of the TCP connection.
            /// </summary>
            public Task                    Ended          { get; }

            private async Task ServeAsync()
            {

                using var tcp     = await listener.AcceptTcpClientAsync();
                using var stream  = tcp.GetStream();

                var request = new StringBuilder();
                var single  = new Byte[1];

                while (!request.ToString().EndsWith("\r\n\r\n") && await stream.ReadAsync(single) == 1)
                    request.Append((Char) single[0]);

                Request = request.ToString();

                var key     = Request.Split("\r\n").
                                      First(line => line.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase))
                                      [18..].Trim();

                var accept  = Convert.ToBase64String(
                                  SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));

                await stream.WriteAsync(Encoding.ASCII.GetBytes(
                          "HTTP/1.1 101 Switching Protocols\r\n" +
                          "Upgrade: websocket\r\n" +
                          "Connection: Upgrade\r\n" +
                         $"Sec-WebSocket-Accept: {accept}\r\n" +
                         (subprotocol is null ? "" : $"Sec-WebSocket-Protocol: {subprotocol}\r\n") +
                          "\r\n"));

                try
                {

                    using var webSocket = WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true });

                    var buffer = new Byte[16384];

                    while (true)
                    {

                        var result = await webSocket.ReceiveAsync(buffer, CancellationToken.None);

                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            CloseStatus = result.CloseStatus;
                            break;
                        }

                        Frames.Enqueue(Encoding.UTF8.GetString(buffer, 0, result.Count));

                    }

                    if (answersClose)
                        await webSocket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);

                    // Says nothing more and does not hang up either: whether the
                    // connection ends is up to the client.
                    else
                        while (await stream.ReadAsync(buffer) > 0) { }

                }
                catch (Exception e) when (e is WebSocketException or IOException)
                {
                    // Torn down without a close frame. CloseStatus says so.
                }

            }

            public void Dispose()
                => listener.Dispose();

        }

        #endregion

        #region (private static) ClientFor(farEnd, Dialled = false)

        private static XMPPClient ClientFor(FarEnd   farEnd,
                                            Boolean  Dialled = false)

            => new (new XMPPConnection(JID.Parse("alice@chat.invalid"),
                                       "pw",
                                       URL.Parse($"ws://{(Dialled ? "chat.invalid" : "127.0.0.1")}:{farEnd.Port}/xmpp")) {
                        KeepaliveEnabled      = false,
                        MaxReconnectAttempts  = 0,
                        DialAddress           = Dialled ? IPAddress.Loopback : null
                    });

        #endregion


        #region AServerThatChoosesNoSubprotocol_IsLeft(Dialled, Answer)

        /// <summary>
        /// No subprotocol in the answer, or an empty one: the client says why it
        /// ends the connection, ends it, and has sent nothing of XMPP.
        /// </summary>
        /// <remarks>
        /// On both ways a connection is made, because the one through a dial
        /// address is made by a handler of our own.
        /// </remarks>
        [Test]
        public async Task AServerThatChoosesNoSubprotocol_IsLeft([Values]            Boolean  Dialled,
                                                                 [Values(null, "")]  String?  Answer)
        {

            using var       farEnd  = new FarEnd(Answer);
            await using var client  = ClientFor(farEnd, Dialled);

            var exception = await Assert.ThrowsAsync<XMPPProtocolException>(
                                async () => await client.ConnectAsync().WaitAsync(TimeSpan.FromSeconds(30)));

            // Before the client is disposed: that would end the connection too.
            await farEnd.Ended.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Multiple(() => {

                Assert.That(farEnd.Request,      Does.Contain("Sec-WebSocket-Protocol: xmpp\r\n"),
                            "The client has to offer what it insists on.");

                Assert.That(farEnd.Frames,       Is.Empty,
                            "The client began a stream on a WebSocket that is not one for XMPP.");

                Assert.That(farEnd.CloseStatus,  Is.EqualTo(WebSocketCloseStatus.ProtocolError),
                            "The client did not say why it left.");

                Assert.That(exception!.Message,  Does.Contain("subprotocol"),
                            "The caller is not told what was wrong with the server.");

                Assert.That(client.IsConnected,  Is.False);

            });

        }

        #endregion

        #region AServerThatDoesNotAnswerTheClose_IsLeftAllTheSame()

        /// <summary>
        /// Whoever lives at the wrong address need not know how to say goodbye.
        /// The client waits for it, but not for ever, and hangs up.
        /// </summary>
        [Test]
        public async Task AServerThatDoesNotAnswerTheClose_IsLeftAllTheSame()
        {

            using var       farEnd  = new FarEnd(null, AnswersClose: false);
            await using var client  = ClientFor(farEnd);

            await Assert.ThrowsAsync<XMPPProtocolException>(
                async () => await client.ConnectAsync().WaitAsync(TimeSpan.FromSeconds(30)));

            await farEnd.Ended.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.That(farEnd.CloseStatus, Is.EqualTo(WebSocketCloseStatus.ProtocolError));

        }

        #endregion

        #region AServerThatChoosesAnother_IsLeft()

        /// <summary>
        /// A subprotocol nobody offered. .NET refuses this one by itself, and
        /// that it keeps doing so is what the check of our own relies on.
        /// </summary>
        [Test]
        public async Task AServerThatChoosesAnother_IsLeft()
        {

            using var       farEnd  = new FarEnd("mqtt");
            await using var client  = ClientFor(farEnd);

            await Assert.ThrowsAsync<XMPPProtocolException>(
                async () => await client.ConnectAsync().WaitAsync(TimeSpan.FromSeconds(30)));

            await farEnd.Ended.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.That(farEnd.Frames, Is.Empty);

        }

        #endregion

        #region AServerThatChoosesXMPP_GetsTheStream(Answer)

        /// <summary>
        /// The counter-check: the same far end, choosing what was offered, gets
        /// the stream header. In capitals as well, because .NET compares without
        /// regard to case and a check behind it must not be stricter by accident.
        /// </summary>
        [TestCase("xmpp")]
        [TestCase("XMPP")]
        public async Task AServerThatChoosesXMPP_GetsTheStream(String Answer)
        {

            using var       farEnd      = new FarEnd(Answer);
            await using var client      = ClientFor(farEnd);

            using var       cts         = new CancellationTokenSource();
            var             connecting  = client.ConnectAsync(cts.Token);

            var deadline = DateTime.UtcNow.AddSeconds(10);

            while (farEnd.Frames.IsEmpty && !connecting.IsCompleted && DateTime.UtcNow < deadline)
                await Task.Delay(20);

            Assert.That(farEnd.Frames.FirstOrDefault(), Does.StartWith("<open "));

            // It would wait for the features of a server that has none.
            await cts.CancelAsync();
            await Assert.CatchAsync(async () => await connecting);

        }

        #endregion

    }

}
