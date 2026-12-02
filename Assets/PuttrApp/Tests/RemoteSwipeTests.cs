// The Siri Remote's touch surface as d-pad steps (RemoteSwipe): one swipe, one step, one way. Frames are
// "time,stickX,stickY,dpadX,dpadY", as a traced Apple TV build logs them ("[remote] down | ..."): paste the part
// after the "|" of a swipe that went wrong into Recorded below and it is checked from then on.
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace PuttrApp.Tests
{
    public class RemoteSwipeTests
    {
        // A swipe at 60 frames a second: the stick goes from rest to `to` over `frames`, holds, then the thumb lifts.
        // The d-pad snaps to whichever of the eight ways the stick is past half way in.
        static string Swipe(float start, Vector2 to, int frames = 6, int hold = 4, Vector2? settle = null)
        {
            var sb = new StringBuilder();
            float t = start;
            void Add(Vector2 stick, Vector2? dpad = null)
            {
                Vector2 d = dpad ?? new Vector2(Mathf.Abs(stick.x) > 0.5f ? Mathf.Sign(stick.x) : 0f, Mathf.Abs(stick.y) > 0.5f ? Mathf.Sign(stick.y) : 0f);
                if (sb.Length > 0) sb.Append(';');
                sb.Append(RemoteSwipe.Frame(t, stick, d));
                t += 1f / 60f;
            }
            for (int i = 1; i <= frames; i++) Add(to * (i / (float)frames));
            for (int i = 0; i < hold; i++) Add(to);
            if (settle.HasValue) for (int i = 0; i < 4; i++) Add(Vector2.zero, settle.Value);
            for (int i = 0; i < 30; i++) Add(Vector2.zero);
            return sb.ToString();
        }

        static string Steps(string frames) => string.Join(",", RemoteSwipe.Replay(frames));

        [Test]
        public void AStraightSwipeIsOneStep()
        {
            Assert.AreEqual("down", Steps(Swipe(0f, new Vector2(0f, -1f))));
            Assert.AreEqual("up", Steps(Swipe(0f, new Vector2(0f, 1f))));
            Assert.AreEqual("left", Steps(Swipe(0f, new Vector2(-1f, 0f))));
            Assert.AreEqual("right", Steps(Swipe(0f, new Vector2(1f, 0f))));
        }

        // The bug: down crosses the step point first, right crosses a few frames later, and both stepped.
        [Test]
        public void ADownSwipeThatDriftsRightIsOnlyDown()
        {
            Assert.AreEqual("down", Steps(Swipe(0f, new Vector2(0.7f, -1f))));
            Assert.AreEqual("down", Steps(Swipe(0f, new Vector2(0.95f, -1f), frames: 12)));
        }

        // Frames at 60 a second from stick positions; the d-pad snaps as in Swipe.
        static string Frames(params Vector2[] sticks)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < sticks.Length; i++)
            {
                Vector2 s = sticks[i];
                if (i > 0) sb.Append(';');
                sb.Append(RemoteSwipe.Frame(i / 60f, s, new Vector2(Mathf.Abs(s.x) > 0.5f ? Mathf.Sign(s.x) : 0f, Mathf.Abs(s.y) > 0.5f ? Mathf.Sign(s.y) : 0f)));
            }
            return sb.ToString();
        }

        static Vector2[] Rest(int frames) => new Vector2[frames];

        // Down first, then the thumb curls right without lifting.
        [Test]
        public void ASwipeThatCurvesIsOnlyItsFirstWay()
        {
            var sticks = new List<Vector2> { new Vector2(0f, -0.3f), new Vector2(0.1f, -0.7f), new Vector2(0.1f, -0.9f) };
            for (int i = 1; i <= 8; i++) sticks.Add(new Vector2(0.1f + 0.1f * i, -0.9f));
            sticks.AddRange(Rest(30));
            Assert.AreEqual("down", Steps(Frames(sticks.ToArray())));
        }

        // The stick comes to rest while the d-pad is still snapped to a diagonal.
        [Test]
        public void ADiagonalLeftOnTheDpadAddsNothing()
        {
            Assert.AreEqual("down", Steps(Swipe(0f, new Vector2(0.2f, -1f), settle: new Vector2(1f, -1f))));
        }

        // The d-pad both ways at once is not a push: nothing steps until the stick has gone far enough, and then
        // the way the stick went.
        [Test]
        public void ADpadDiagonalIsNotAStep()
        {
            var swipe = new RemoteSwipe();
            Assert.IsNull(swipe.Read(Vector2.zero, new Vector2(-1f, 1f), 0f));
            Assert.IsNull(swipe.Read(new Vector2(-0.1f, 0.25f), new Vector2(-0.71f, 0.71f), 0.017f));
            Assert.AreEqual("up", swipe.Read(new Vector2(-0.3f, 0.7f), new Vector2(-0.71f, 0.71f), 0.034f));
        }

        [Test]
        public void TheSwingBackIsNotAStepBack()
        {
            var sticks = new List<Vector2> { new Vector2(0f, -0.3f), new Vector2(0f, -0.7f), new Vector2(0f, -1f), new Vector2(0f, -0.6f) };
            sticks.AddRange(Rest(15));                                               // at rest long enough to unlock
            sticks.Add(new Vector2(0f, 0.6f)); sticks.Add(new Vector2(0f, 0.8f));    // the swing back, a third of a second after the step
            sticks.AddRange(Rest(30));
            Assert.AreEqual("down", Steps(Frames(sticks.ToArray())));
        }

        [Test]
        public void TwoSwipesAreTwoSteps()
        {
            Assert.AreEqual("down,down", Steps(Swipe(0f, new Vector2(0f, -1f)) + ";" + Swipe(1f, new Vector2(0f, -1f))));
            Assert.AreEqual("down,right", Steps(Swipe(0f, new Vector2(0f, -1f)) + ";" + Swipe(1f, new Vector2(1f, 0f))));
        }

        // Swipes one straight after another, the thumb off the surface for a twelfth of a second between them: the
        // second and third were swallowed whole while the first one's lock waited for a longer rest.
        [Test]
        public void QuickSwipesInARowAllStep()
        {
            var sticks = new List<Vector2>();
            for (int n = 0; n < 3; n++)
            {
                for (int i = 1; i <= 5; i++) sticks.Add(new Vector2(0f, 0.2f * i));
                sticks.AddRange(Rest(5));
            }
            sticks.AddRange(Rest(30));
            Assert.AreEqual("up,up,up", Steps(Frames(sticks.ToArray())));
        }

        // A short swipe that takes a third of a second and never reaches the step point (the thumb reaching up
        // has less room than coming down): one step, on the lift.
        [Test]
        public void AShortUnhurriedSwipeIsOneStep()
        {
            var sticks = new List<Vector2>();
            for (int i = 1; i <= 20; i++) sticks.Add(new Vector2(0.02f, 0.3f * i / 20f));
            sticks.AddRange(Rest(30));
            Assert.AreEqual("up", Steps(Frames(sticks.ToArray())));
        }

        // A click on the surface shifts the thumb a little: OK, and no step with it.
        [Test]
        public void AClickThatShiftsTheThumbIsNoStep()
        {
            var swipe = new RemoteSwipe();
            Assert.IsNull(swipe.Read(new Vector2(0f, 0.1f), Vector2.zero, 0f));
            Assert.IsNull(swipe.Read(new Vector2(0f, 0.25f), Vector2.zero, 0.02f));
            swipe.Clicked();
            Assert.IsNull(swipe.Read(Vector2.zero, Vector2.zero, 0.04f));
            Assert.IsNull(swipe.Read(Vector2.zero, Vector2.zero, 0.2f));
        }

        [Test]
        public void IsBusyFromTheFirstTouchUntilJustAfterTheSwipe()
        {
            var swipe = new RemoteSwipe();
            Assert.IsFalse(swipe.Busy(0f));
            swipe.Read(new Vector2(0.1f, -0.3f), Vector2.zero, 1f);
            Assert.IsTrue(swipe.Busy(1f));
            swipe.Read(new Vector2(0.1f, -0.9f), Vector2.zero, 1.05f);
            swipe.Read(Vector2.zero, Vector2.zero, 1.1f);
            Assert.IsTrue(swipe.Busy(1.3f));
            swipe.Read(Vector2.zero, Vector2.zero, 1.6f);
            Assert.IsFalse(swipe.Busy(1.6f));
        }

        // A short quick swipe lifts before the step point: still one step, on the lift.
        [Test]
        public void AFlickIsOneStep()
        {
            Assert.AreEqual("right", Steps(Frames(new Vector2(0.1f, 0f), new Vector2(0.25f, 0.02f), new Vector2(0.38f, 0.03f), Vector2.zero, Vector2.zero, Vector2.zero)));
            // Too small to mean anything.
            Assert.AreEqual("", Steps(Frames(new Vector2(0.05f, 0f), new Vector2(0.15f, 0f), new Vector2(0.2f, 0f), Vector2.zero, Vector2.zero)));
            // A thumb that drifts that far slowly is resting, not flicking.
            var slow = new List<Vector2>();
            for (int i = 1; i <= 40; i++) slow.Add(new Vector2(0.4f * i / 40f, 0f));
            slow.AddRange(Rest(20));
            Assert.AreEqual("", Steps(Frames(slow.ToArray())));
            // A full swipe is still one step: its lift adds no flick.
            Assert.AreEqual("down", Steps(Swipe(0f, new Vector2(0f, -1f))));
        }

        // A click on the ring's edge, held: one step, then more after half a second. The thumb has not travelled.
        [Test]
        public void AHeldRingClickRepeats()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 60; i++) { if (i > 0) sb.Append(';'); sb.Append(RemoteSwipe.Frame(i / 60f, Vector2.zero, new Vector2(1f, 0f))); }
            for (int i = 60; i < 90; i++) sb.Append(';').Append(RemoteSwipe.Frame(i / 60f, Vector2.zero, Vector2.zero));
            List<string> steps = RemoteSwipe.Replay(sb.ToString());
            Assert.Greater(steps.Count, 2);
            Assert.Less(steps.Count, 7);
            foreach (string step in steps) Assert.AreEqual("right", step);
            // A short click is one step.
            Assert.AreEqual("right", Steps(RemoteSwipe.Frame(0f, Vector2.zero, new Vector2(1f, 0f)) + ";" + RemoteSwipe.Frame(0.05f, Vector2.zero, new Vector2(1f, 0f)) + ";" + RemoteSwipe.Frame(0.1f, Vector2.zero, Vector2.zero) + ";" + RemoteSwipe.Frame(0.6f, Vector2.zero, Vector2.zero)));
        }

        // A thumb left where its swipe ended is not a held click: nothing repeats, however long it rests there.
        [Test]
        public void AThumbRestingAfterASwipeDoesNotRepeat()
        {
            Assert.AreEqual("down", Steps(Swipe(0f, new Vector2(0f, -1f), hold: 120)));
        }

        // Swipes recorded from a real remote ("[remote]" lines of a traced build): the step each should give, then its frames.
        // 2026-12-01, Matt's first-generation Siri Remote (the black one), up swipes then down swipes. The d-pad is
        // both ways at once from the first frame of each touch, often before the stick has moved.
        static readonly (string want, string frames)[] Recorded =
        {
            ("up,up,up,up,up", "18.762,0.01,0.39,1,1;18.777,0.01,0.74,0.71,0.71;18.793,0.01,0.74,0.71,0.71;18.811,0.01,1,0.71,0.71;18.826,0,0,0,0;18.843,0,0,0,0;18.86,0,0,0,0;18.876,0,0,0,0;18.893,0,0,0,0;19.178,0,0,-1,1;19.195,-0.07,0.22,-0.71,0.71;19.212,-0.19,0.53,-0.71,0.71;19.228,-0.31,0.83,-0.71,0.71;19.244,-0.36,0.93,-0.71,0.71;19.261,0,0,0,0;19.277,0,0,0,0;19.293,0,0,0,0;19.31,0,0,0,0;19.327,0,0,0,0;19.611,-0.06,0.14,-1,1;19.628,-0.17,0.49,-0.71,0.71;19.645,-0.34,0.9,-0.71,0.71;19.661,-0.4,0.92,-0.71,0.71;19.678,-0.47,0.88,-0.71,0.71;19.695,0,0,0,0;19.711,0,0,0,0;19.727,0,0,0,0;19.744,0,0,0,0;19.761,0,0,0,0;20.012,0,0,1,1;20.029,-0.12,0.99,-1,0.71;20.045,-0.23,0.97,-0.71,0.71;20.062,0,0,0,0;20.078,0,0,0,0;20.094,0,0,0,0;20.111,0,0,0,0;20.128,0,0,0,0;20.446,-0.05,0.21,-1,1;20.461,-0.05,0.21,-0.71,0.71;20.478,-0.05,0.21,-0.71,0.71;20.496,-0.46,0.89,-0.71,0.71;20.512,0,0,0,0;20.528,0,0,0,0;20.545,0,0,0,0;20.561,0,0,0,0;20.578,0,0,0,0"),   // was: up,left,up,right,up
            ("up", "21.496,0,0,-1,1;21.513,-0.15,0.28,-0.71,0.71;21.53,-0.33,0.63,-0.71,0.71;21.546,-0.44,0.9,-0.71,0.71;21.563,-0.45,0.89,-0.71,0.71;21.58,0,0,0,0;21.596,0,0,0,0;21.613,0,0,0,0;21.629,0,0,0,0;21.646,0,0,0,0"),   // was: left
            ("up", "21.997,0,0,-1,1;22.014,-0.03,0.32,-0.71,0.71;22.031,-0.15,0.72,-0.71,0.71;22.047,-0.27,0.96,-0.71,0.71;22.064,-0.37,0.93,-0.71,0.71;22.081,0,0,0,0;22.096,0,0,0,0;22.113,0,0,0,0;22.13,0,0,0,0;22.146,0,0,0,0"),   // was: left
            ("up", "22.498,0,0,-1,1;22.515,-0.1,0.24,-0.71,0.71;22.532,-0.42,0.91,-0.71,0.71;22.547,-0.5,0.87,-0.71,0.71;22.564,0,0,0,0;22.58,0,0,0,0;22.597,0,0,0,0;22.613,0,0,0,0;22.63,0,0,0,0"),   // was: left
            ("up,up", "23.015,-0.04,0.17,-1,1;23.031,-0.2,0.53,-0.71,0.71;23.049,-0.39,0.92,-0.71,0.71;23.065,-0.47,0.88,-0.71,0.71;23.081,-0.53,0.85,-0.71,0.71;23.098,0,0,0,0;23.114,0,0,0,0;23.131,0,0,0,0;23.147,0,0,0,0;23.164,0,0,0,0;23.465,-0.03,0.08,-1,1;23.483,-0.2,0.53,-0.71,0.71;23.498,-0.38,0.92,-0.71,0.71;23.515,-0.45,0.89,-0.71,0.71;23.532,0,0,0,0;23.548,0,0,0,0;23.565,0,0,0,0;23.581,0,0,0,0;23.598,0,0,0,0"),   // was: up,up
            ("down,down", "24.017,0,0,1,-1;24.032,0.21,-0.39,0.71,-0.71;24.05,0.42,-0.88,0.71,-0.71;24.066,0.45,-0.89,0.71,-0.71;24.082,0.52,-0.86,0.71,-0.71;24.099,0.54,-0.84,0.71,-0.71;24.116,0,0,0,0;24.132,0,0,0,0;24.148,0,0,0,0;24.165,0,0,0,0;24.182,0,0,0,0;24.467,0.05,-0.64,1,-1;24.484,0.08,-1,0.71,-0.71;24.499,0.11,-0.99,0.71,-0.71;24.516,0,0,0,0;24.532,0,0,0,0;24.549,0,0,0,0;24.565,0,0,0,0;24.582,0,0,0,0"),   // was: right,down
            ("down,down,down,down,down", "24.933,0.01,-0.05,1,-1;24.951,0.06,-0.47,0.71,-0.71;24.966,0.06,-0.47,0.71,-0.71;24.983,0.12,-0.9,0.71,-0.71;25,0.14,-0.99,0.71,-0.71;25.016,0.17,-0.99,0.71,-0.71;25.033,0,0,0,0;25.049,0,0,0,0;25.066,0,0,0,0;25.083,0,0,0,0;25.099,0,0,0,0;25.368,0.03,-0.06,1,-1;25.385,0.15,-0.45,0.71,-0.71;25.4,0.23,-0.84,0.71,-0.71;25.433,0.25,-0.97,0.71,-0.71;25.45,0.25,-0.97,0.71,-0.71;25.467,0,0,0,0;25.483,0,0,0,0;25.5,0,0,0,0;25.517,0,0,0,0;25.533,0,0,0,0;25.834,0.26,-0.97,1,-1;25.85,0.3,-0.96,0.71,-0.71;25.867,0,0,0,0;25.883,0,0,0,0;25.9,0,0,0,0;25.917,0,0,0,0;25.933,0,0,0,0;26.235,0.03,-0.08,1,-1;26.268,0.15,-0.99,0.71,-0.71;26.284,0.18,-0.98,0.71,-0.71;26.301,0.2,-0.98,0.71,-0.71;26.318,0,0,0,0;26.334,0,0,0,0;26.351,0,0,0,0;26.367,0,0,0,0;26.384,0,0,0,0;26.702,0,0,1,-1;26.718,0.06,-0.24,0.71,-0.71;26.736,0.14,-0.54,0.71,-0.71;26.751,0.2,-0.86,0.71,-0.71;26.768,0.21,-0.98,0.71,-0.71;26.785,0.22,-0.97,0.71,-0.71;26.802,0,0,0,0;26.818,0,0,0,0;26.834,0,0,0,0;26.851,0,0,0,0;26.868,0,0,0,0"),   // was: down,down,down,down,right
            ("down,down", "27.252,0,0,1,-1;27.269,0.07,-0.28,0.71,-0.71;27.285,0.23,-0.91,0.71,-0.71;27.302,0.25,-0.97,0.71,-0.71;27.318,0.29,-0.96,0.71,-0.71;27.335,0.33,-0.94,0.71,-0.71;27.352,0.36,-0.93,0.71,-0.71;27.369,0,0,0,0;27.385,0,0,0,0;27.401,0,0,0,0;27.418,0,0,0,0;27.435,0,0,0,0;27.736,0.11,-0.38,1,-1;27.753,0.2,-0.72,0.71,-0.71;27.771,0.26,-0.97,0.71,-0.71;27.786,0.31,-0.95,0.71,-0.71;27.819,0.4,-0.92,0.71,-0.71;27.836,0.44,-0.9,0.71,-0.71;27.853,0,0,0,0;27.869,0,0,0,0;27.885,0,0,0,0;27.902,0,0,0,0;27.919,0,0,0,0"),   // was: right,down
            ("down", "28.27,0.01,-0.03,1,-1;28.287,0.13,-0.37,0.71,-0.71;28.304,0.23,-0.73,0.71,-0.71;28.32,0.34,-0.94,0.71,-0.71;28.336,0.39,-0.92,0.71,-0.71;28.353,0,0,0,0;28.369,0,0,0,0;28.386,0,0,0,0;28.403,0,0,0,0;28.419,0,0,0,0"),   // was: down
        };

        [Test]
        public void RecordedSwipesStepAsTheyShould()
        {
            foreach ((string want, string frames) in Recorded) Assert.AreEqual(want, Steps(frames));
        }
    }
}
