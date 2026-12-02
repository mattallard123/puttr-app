// What each TV platform needs at run time, below the TV mode itself (Tv.cs). App.Awake calls Init() when Tv.On.
//
//   Apple TV  the Siri Remote: Menu stays in the app below its first screen (AtRoot says when it may leave),
//             swipes and clicks are read as single d-pad steps (a swipe is one step, never two, never the
//             wrong way: RemoteSwipe) and handed to Tv.Press, and the touch
//             surface never lands as a tap. The EventSystem's own navigate / submit / cancel stay on too (a remote
//             this reader does not see still moves focus); Tv takes a press that arrives both ways once, and takes no
//             move from the EventSystem while this reader has the swipe (Tv.RemoteBusy).
//   Android TV  landscape, always. The remote's d-pad, OK and Back arrive as arrow keys, Enter and Escape,
//             which the EventSystem turns into navigation events as on a desktop: nothing to do here.
//   Samsung   the web build. The page (Assets/WebGLTemplates/PuttrTV) sends the remote's Back key to
//             App.TvBackKey; Exit() closes the Tizen app (Back on the first screen).
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PuttrApp
{
    public static class TvPlatform
    {
        /// <summary>True when the app is on its first screen, where the remote's Menu / Back may leave it. Set by the app.</summary>
        public static Func<bool> AtRoot;

        /// <summary>Apple TV: the remote drives the app's focus (Tv.Press). Turn off while a game reads the remote itself.</summary>
        public static bool RemoteToUi = true;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void PuttrTv_Exit();
#endif

        static bool _started;

        public static void Init()
        {
            if (_started) return;
            _started = true;
#if UNITY_TVOS
            UnityEngine.tvOS.Remote.allowExitToHome = false;
            UnityEngine.tvOS.Remote.reportAbsoluteDpadValues = false;   // a swipe, not where the thumb rests
            UnityEngine.tvOS.Remote.allowRemoteRotation = false;
            UnityEngine.tvOS.Remote.touchesEnabled = false;             // the touch surface is a d-pad, never a pointer
            var go = new GameObject("Puttr TV remote");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<SiriRemote>();
#elif UNITY_ANDROID && !UNITY_EDITOR
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
#endif
        }

        /// <summary>Leave the app (Back on the first screen). Apple TV apps may not quit themselves: Menu does it.</summary>
        public static void Exit()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            PuttrTv_Exit();
#elif UNITY_ANDROID && !UNITY_EDITOR
            Application.Quit();
#endif
        }

#if UNITY_TVOS
        sealed class SiriRemote : MonoBehaviour
        {
            readonly RemoteSwipe _swipe = new RemoteSwipe();
            float _keysAt = -9f, _padAt = -9f;
            // Tv.Trace: the frames of the swipe under way and what it stepped, logged as one line when it ends.
            readonly System.Text.StringBuilder _trace = new System.Text.StringBuilder();
            string _traceSteps = "";
            int _traceFrames;

#if !UNITY_EDITOR
            // The simulator (Device Hub) is not a game controller and its keyboard never reaches the Input System:
            // Assets/Plugins/tvOS/PuttrTvPresses.m names what arrives to OnSimPress. On a real Apple TV it does nothing.
            [DllImport("__Internal")] static extern void PuttrTvPresses_Start(string target);
            void Start() { PuttrTvPresses_Start(gameObject.name); }
#endif
            // "left", "ok", "back": a remote button, straight to the focus. "key:44:1": a keyboard key by its HID usage,
            // down (1) or up (0), put into the Input System's keyboard so everything that reads keys sees it (the
            // arrows here, and the test putts in a game: Space, 1 to 6, the letters).
            readonly HashSet<Key> _simDown = new HashSet<Key>();
            readonly List<Key> _simUp = new List<Key>();
            int _simDownFrame = -1;

            public void OnSimPress(string what)
            {
                if (!what.StartsWith("key:"))
                {
                    if (!RemoteToUi || !Tv.On || Time.unscaledTime - _padAt < 0.2f || Time.unscaledTime - _keysAt < 0.05f) return;
                    _keysAt = Time.unscaledTime;
                    Tv.Press(what);
                    return;
                }
                string[] p = what.Split(':');
                if (p.Length != 3 || !int.TryParse(p[1], out int usage)) return;
                Key key = SimKey(usage);
                if (key == Key.None) return;
                if (p[2] == "1") { _simDown.Add(key); _simDownFrame = Time.frameCount; SimSend(); }
                else _simUp.Add(key);   // let go next frame at the earliest: a tap is down and up at once
            }

            static Key SimKey(int usage)
            {
                if (usage >= 4 && usage <= 29) return Key.A + (usage - 4);
                if (usage >= 30 && usage <= 38) return Key.Digit1 + (usage - 30);
                switch (usage)
                {
                    case 39: return Key.Digit0;
                    case 40: return Key.Enter;
                    case 41: return Key.Escape;
                    case 42: return Key.Backspace;
                    case 43: return Key.Tab;
                    case 44: return Key.Space;
                    case 79: return Key.RightArrow;
                    case 80: return Key.LeftArrow;
                    case 81: return Key.DownArrow;
                    case 82: return Key.UpArrow;
                    case 88: return Key.NumpadEnter;
                    default: return Key.None;
                }
            }

            void SimSend()
            {
                Keyboard kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
                var keys = new Key[_simDown.Count];
                _simDown.CopyTo(keys);
                InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));
            }

            void LateUpdate()
            {
                if (_simUp.Count == 0 || Time.frameCount <= _simDownFrame) return;
                foreach (Key key in _simUp) _simDown.Remove(key);
                _simUp.Clear();
                SimSend();
            }

            bool? _exitSet;   // what allowExitToHome was last set to here (null: set it again)

            void Awake() { Tv.RemoteBusy = Busy; }

            // The surface is being touched, or a swipe has only just ended: the EventSystem's reading of it is not wanted.
            bool Busy()
            {
                if (!RemoteToUi) return false;
                Gamepad pad = Gamepad.current;
                if (pad == null) return false;
                return _swipe.Busy(Time.unscaledTime) || pad.leftStick.ReadValue() != Vector2.zero || pad.dpad.ReadValue() != Vector2.zero;
            }

            void Update()
            {
                // While the TV's keyboard is up the setting is Unity's: it turns the remote over to UIKit so swipes and
                // clicks work the on-screen keys (Keyboard.mm showUI), and puts our value back when the keyboard goes.
                // Setting it here every frame took the remote away from the keyboard again (Matt, 2026-11-28: the
                // keyboard could not be worked with the remote).
                if (Tv.KeyboardUp || TouchScreenKeyboard.visible) { _exitSet = null; return; }
                bool root = AtRoot != null && AtRoot();
                if (_exitSet != root) { UnityEngine.tvOS.Remote.allowExitToHome = root; _exitSet = root; }
                if (!RemoteToUi || !Tv.On) return;
                ReadPad();
                ReadKeys();
            }

            void ReadPad()
            {
                Gamepad pad = Gamepad.current;
                if (pad == null) return;
                // The touch surface arrives as both a stick that follows the thumb and a d-pad that snaps
                // to eight ways (and lands on diagonals): RemoteSwipe makes one step of the two.
                Vector2 d = pad.dpad.ReadValue(), stick = pad.leftStick.ReadValue();
                // A click on the d-pad ring can go down and up inside one frame.
                if (pad.dpad.left.wasPressedThisFrame) d.x = -1f; else if (pad.dpad.right.wasPressedThisFrame) d.x = 1f;
                if (pad.dpad.down.wasPressedThisFrame) d.y = -1f; else if (pad.dpad.up.wasPressedThisFrame) d.y = 1f;
                float now = Time.unscaledTime;
                string step = _swipe.Read(stick, d, now);
                bool keysJustActed = now - _keysAt < 0.2f;
                if (step != null && keysJustActed) step = null;
                if (Tv.Trace) Trace(now, stick, d, step);
                if (step != null) { _padAt = now; Tv.Press(step); }
                if (pad.buttonSouth.wasPressedThisFrame) _swipe.Clicked();
                if (keysJustActed) return;
                if (pad.buttonSouth.wasPressedThisFrame) { _padAt = now; Tv.Press("ok"); }
                else if (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame) { _padAt = now; Tv.Press("back"); }
            }

            // "[remote] down | time,stickX,stickY,dpadX,dpadY;...": one line a swipe, which RemoteSwipe.Replay reads back.
            void Trace(float now, Vector2 stick, Vector2 d, string step)
            {
                bool touched = stick != Vector2.zero || d != Vector2.zero;
                if (touched || _swipe.Busy(now))
                {
                    if (_traceFrames++ < 400) { if (_trace.Length > 0) _trace.Append(';'); _trace.Append(RemoteSwipe.Frame(now, stick, d)); }
                    if (step != null) _traceSteps += (_traceSteps == "" ? "" : ",") + step;
                    return;
                }
                if (_trace.Length == 0) return;
                Debug.Log("[remote] " + (_traceSteps == "" ? "none" : _traceSteps) + " | " + _trace);
                _trace.Clear(); _traceSteps = ""; _traceFrames = 0;
            }

            // The simulator's keyboard, and a remote that also arrives as arrow keys (taken once, not twice).
            void ReadKeys()
            {
                Keyboard kb = Keyboard.current;
                if (kb == null || Time.unscaledTime - _padAt < 0.2f) return;
                string key = kb.leftArrowKey.wasPressedThisFrame ? "left" : kb.rightArrowKey.wasPressedThisFrame ? "right"
                    : kb.upArrowKey.wasPressedThisFrame ? "up" : kb.downArrowKey.wasPressedThisFrame ? "down"
                    : kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ? "ok"
                    : kb.escapeKey.wasPressedThisFrame ? "back" : null;
                if (key == null) return;
                _keysAt = Time.unscaledTime;
                Tv.Press(key);
            }
        }
#endif
    }
}
