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

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Ratatoskr.Server;

#endregion

namespace org.GraphDefined.Vanaheimr.Ratatoskr.Tests
{

    /// <summary>
    /// A server-to-server stream writes one frame after the other, whoever
    /// wants to send.
    /// </summary>
    /// <remarks>
    /// Two have something to say at the same time more often than one would
    /// think: the answer to our stream header can be here before the writing of
    /// it has returned, and whoever reads it sends the dialback key at once. An
    /// SslStream refuses the second write. The connection then ended before it
    /// stood, the message for it was lost, and all that showed was a test that
    /// failed every now and then on a busy machine.
    /// </remarks>
    [TestFixture]
    public class S2SStreamSendingTests
    {

        #region Data

        private List<String>          _sent       = null!;
        private TaskCompletionSource  _firstHeld  = null!;
        private Int32                 _writing;
        private Int32                 _mostAtOnce;

        #endregion

        #region SetUp / helper functions

        [SetUp]
        public void Clear()
        {
            _sent        = [];
            _firstHeld   = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _writing     = 0;
            _mostAtOnce  = 0;
        }

        /// <summary>
        /// A transport whose first write takes until the test lets it go.
        /// </summary>
        private async Task SendSlowly(String frame, CancellationToken _)
        {

            Boolean first;

            lock (_sent)
            {
                first        = _sent.Count == 0;
                _sent.Add(frame);
                _mostAtOnce  = Math.Max(_mostAtOnce, ++_writing);
            }

            try
            {
                if (first)
                    await _firstHeld.Task;
            }
            finally
            {
                lock (_sent)
                    _writing--;
            }

        }

        private Int32 SentCount
        {
            get { lock (_sent) return _sent.Count; }
        }

        private static String OpenFromRight

            => "<open xmlns='urn:ietf:params:xml:ns:xmpp-framing' " +
               "from='right.example' to='left.example' id='s1' version='1.0'/>";

        private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

        #endregion


        #region TheAnswerToTheHeader_WaitsForTheHeader()

        /// <summary>
        /// The case that occurred: the far end answers our stream header while
        /// we are still writing it.
        /// </summary>
        [Test]
        public async Task TheAnswerToTheHeader_WaitsForTheHeader()
        {

            var stream   = S2SStream.Initiate("left.example", "right.example", SendSlowly, secret: "secret");

            var opening  = stream.OpenAsync();
            var reading  = stream.ProcessFrameAsync(OpenFromRight);

            await Task.Delay(100);

            Assert.That(SentCount, Is.EqualTo(1),
                        "The dialback key was written into the middle of the stream header.");

            _firstHeld.SetResult();

            await Task.WhenAll(opening, reading).WaitAsync(Patience);

            Assert.Multiple(() =>
            {
                Assert.That(_sent,        Has.Count.EqualTo(2));
                Assert.That(_sent[0],     Does.StartWith("<open"));
                Assert.That(_sent[1],     Does.StartWith("<db:result"));
                Assert.That(_mostAtOnce,  Is.EqualTo(1));
            });

        }

        #endregion

        #region AFailedWrite_DoesNotHoldUpTheNext()

        /// <summary>
        /// Whoever fails makes room all the same - otherwise one write gone
        /// wrong would silence the stream for good.
        /// </summary>
        [Test]
        public async Task AFailedWrite_DoesNotHoldUpTheNext()
        {

            var stream   = S2SStream.Initiate("left.example", "right.example", SendSlowly, secret: "secret");

            var opening  = stream.OpenAsync();
            var reading  = stream.ProcessFrameAsync(OpenFromRight);

            _firstHeld.SetException(new IOException("The line is down."));

            await Assert.ThrowsAsync<IOException>(() => opening);

            await reading.WaitAsync(Patience);

            Assert.That(_sent, Has.Count.EqualTo(2));

        }

        #endregion

        #region WhoeverGivesUpWaiting_LetsNobodyPast()

        /// <summary>
        /// A send that is cancelled while it waits is not written - and does
        /// not make room for the next one while the first is still at it.
        /// </summary>
        [Test]
        public async Task WhoeverGivesUpWaiting_LetsNobodyPast()
        {

            var stream     = S2SStream.Initiate("left.example", "right.example", SendSlowly, secret: "secret");

            using var cts  = new CancellationTokenSource();

            var opening    = stream.OpenAsync();
            var givesUp    = stream.OpenAsync(cts.Token);
            var reading    = stream.ProcessFrameAsync(OpenFromRight);

            await cts.CancelAsync();

            await Assert.CatchAsync<OperationCanceledException>(() => givesUp.WaitAsync(Patience));

            await Task.Delay(100);

            Assert.That(SentCount, Is.EqualTo(1), "Somebody was let past.");

            _firstHeld.SetResult();

            await Task.WhenAll(opening, reading).WaitAsync(Patience);

            Assert.Multiple(() =>
            {
                Assert.That(_sent,        Has.Count.EqualTo(2));
                Assert.That(_mostAtOnce,  Is.EqualTo(1));
            });

        }

        #endregion

    }

}
