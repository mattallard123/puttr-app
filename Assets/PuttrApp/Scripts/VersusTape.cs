// A Versus match on tape (docs/versus-tape, step 2).
//
//   The round    each Player's round is filmed with its sound, as a tournament round is filmed without it
//                (Capture.Begin sound: true, channel VSGAME_<userGameId>, the game recorder). GameBridge starts it.
//   The clips    the challenger's call-out before their round, the other Player's reply after the match: up to 15
//                and 10 seconds to the front camera (VersusClipScreen). Filmed on channel VERSUS_<id>_INTRO / _REPLY
//                through the same recorder (/video/saveGame with userGameId 0), then POST /versus/:id/clip to send it.
//   Play along   before each putt of the answer, the other Player's own putt plays from their film, with the four
//                seconds after it (VersusClipCard). This Player's camera is running, so the reaction is on their tape,
//                and when each clip played is kept with the round (VersusTurn.Watched).
//
// No film on a device with no camera or with the camera refused, for a Kid profile, or for a junior (13 to 17:
// Matt, 2026-11-27): the match plays as it does without video, and the call-out is the written message.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace PuttrApp
{
    public static class VersusFilm
    {
        public const float IntroSeconds = 15f, ReplySeconds = 10f;
        /// <summary>Seconds of a putt's clip after the putt itself: the reaction.</summary>
        public const float Reaction = 4f;

        /// <summary>A junior membership (13 to 17): Versus is played, nothing is filmed.</summary>
        public static bool Junior(object profile) => J.Str(profile, "membershipSource") == "junior";

        /// <summary>Whether this Player's rounds and clips are filmed: a camera Puttr may use (or has not asked for yet),
        /// and a profile video is on for.</summary>
        /// <summary>Video off for this run (-app2VersusNoFilm): Versus is played with no call-out, no filmed round and
        /// no clips, as it is on a device with no camera. For walking the screens on a simulator.</summary>
        public static bool Off;

        public static bool CanFilm(object profile)
        {
            if (Off || !Capture.Supported || Fixtures.On) return false;
            if (Kid.IsKid(profile) || Junior(profile)) return false;
            Capture.CameraAccess has = Capture.Has;
            return has == Capture.CameraAccess.Ready || has == Capture.CameraAccess.NotAsked;
        }

        public static string Room(string versusId, bool reply) => "VERSUS_" + versusId + (reply ? "_REPLY" : "_INTRO");

        /// <summary>A channel for a call-out whose match has no id yet: the camera joins it the moment the Player sends
        /// the challenge, while the challenge is being made, so the recorder page opens with the camera already
        /// starting. The API files the take under the match's own channel when it is sent (POST /versus/:id/clip room).</summary>
        public static string WarmRoom()
        {
            const string letters = "abcdefghijklmnopqrstuvwxyz0123456789";
            var name = new System.Text.StringBuilder("VERSUSCLIP_");
            for (int i = 0; i < 16; i++) name.Append(letters[UnityEngine.Random.Range(0, letters.Length)]);
            return name.ToString();
        }

        /// <summary>Starts the camera for a call-out ahead of its page. Returns the channel it is on.</summary>
        public static string Warm()
        {
            string room = WarmRoom();
            Capture.One.BeginCall(room, UnityEngine.Random.Range(1, 10000000), true);
            Capture.One.Place(new Rect(0, 0, 0, 0));
            return room;
        }

        /// <summary>Where one putt is on the other Player's film: the game replay's own timing, run on past the putt for the reaction.</summary>
        public static bool ClipFor(List<object> videos, List<object> putts, int index, out string url, out float start, out float end)
        {
            url = null; start = end = 0f;
            List<object> segments = GameReplay.Segments(videos);
            if (segments.Count == 0 || putts == null || index < 0 || index >= putts.Count) return false;
            List<GameReplay.Clip> clips = GameReplay.Clips(segments, putts);
            GameReplay.Clip clip = clips[index];
            if (!clip.Timed || clip.Seg >= segments.Count) return false;
            url = J.Str(segments[clip.Seg], "videoUrl");
            start = clip.Start;
            end = clip.At + Reaction;
            return url.StartsWith("http");
        }
    }

    /// <summary>
    /// Films a call-out or a reply: the front camera in a window, Record, then Send or Retake. Nothing is sent until
    /// Send. Leaving the page any other way throws the take away.
    /// </summary>
    public sealed class VersusClipScreen : AppScreen
    {
        enum Step { Starting, Ready, Recording, Saving, Taken, Failed }

        readonly App _app;
        readonly string _id, _room;
        readonly bool _reply, _warm;
        readonly float _limit;
        readonly Action<bool> _done;
        readonly VisualElement _window, _fill, _buttons;
        readonly Label _status, _clock;
        Step _step = Step.Starting;
        float _since;
        bool _finished, _taken;

        /// <param name="done">Called once, after the page has gone: true when a clip was sent.</param>
        /// <param name="warmRoom">A channel the camera is already joining (VersusFilm.Warm), or null to start it here.</param>
        public VersusClipScreen(App app, string versusId, bool reply, string toName, Action<bool> done, string warmRoom = null)
        {
            _app = app; _id = versusId; _reply = reply; _done = done;
            _warm = !string.IsNullOrEmpty(warmRoom) && Capture.One.ChannelNow == warmRoom && Capture.One.Now != Capture.State.Off;
            _room = _warm ? warmRoom : VersusFilm.Room(versusId, reply);
            _limit = reply ? VersusFilm.ReplySeconds : VersusFilm.IntroSeconds;
            Root = Page.Make(app, reply ? "Your reply" : "Call-out", out VisualElement body);
            // The camera's own picture is drawn by the phone over this window (Capture.Place), so the window is only its frame.
            _window = Ui.Box("window vs-clip-window");
            _status = Ui.Caps("Starting the camera", "caps caps-green");
            _clock = Ui.Num("0:" + ((int)_limit).ToString("00"), "num-20");
            _fill = Ui.Box("vs-clip-fill");
            body.Add(Ui.Box("pad", _window, Ui.Box("vs-clip-under",
                Ui.Box("row", Ui.Box("grow", _status, Ui.Caps((reply ? "To " : "Say it to ") + VersusTurn.Short(toName) + "   ·   " + (int)_limit + " seconds", "caps").Margin(4)), _clock),
                Ui.Box("vs-clip-bar", _fill).Margin(8))));
            body.Add(Ui.Box("pad", Ui.Text(reply ? "Win or lose, the last word is yours. It plays at the end of the match." : "It is the first thing they see. Nothing is sent until your round is in.", "body-2 wrap", Ui.Medium)).Margin(12));
            _buttons = new VisualElement();
            Page.Foot(app, body, _buttons);
            Draw();
            _window.RegisterCallback<GeometryChangedEvent>(_ => Place());
            Root.schedule.Execute(Tick).Every(100);
        }

        public override void Shown()
        {
            Capture.One.Changed += Changed;
            // A camera and microphone on their own channel, nothing recorded until Record. The front lens is the first one.
            // A call-out's camera was started as the challenge was sent, and may be ready already.
            if (_warm) Changed(); else Capture.One.BeginCall(_room, UnityEngine.Random.Range(1, 10000000), true);
            Place();
        }

        public override void Hidden()
        {
            Capture.One.Changed -= Changed;
            // Left without Send (Back, or the app closed the page): the take is not used and the camera goes off.
            if (!_finished) { _finished = true; Close(false); }
        }

        void Changed()
        {
            if (_step == Step.Starting && Capture.One.Now == Capture.State.Recording && Capture.One.Joined) { _step = Step.Ready; Draw(); Place(); }
            else if (Capture.One.Now == Capture.State.Failed && _step != Step.Taken) { _step = Step.Failed; Draw(); }
        }

        // The phone's picture goes where the window is, as shares of the screen.
        void Place()
        {
            Rect r = _window.worldBound;
            VisualElement top = Root.panel != null ? Root.panel.visualTree : null;
            if (top == null || !(top.worldBound.width > 0f) || !(r.width > 0f) || !(r.height > 0f) || float.IsNaN(r.x) || float.IsNaN(r.y)) return;
            Rect whole = top.worldBound;
            Capture.One.Place(new Rect(r.x / whole.width, r.y / whole.height, r.width / whole.width, r.height / whole.height));
        }

        void Tick()
        {
            if (_step != Step.Recording) return;
            float t = Time.realtimeSinceStartup - _since;
            _fill.style.width = Length.Percent(Mathf.Clamp01(t / _limit) * 100f);
            _clock.text = "0:" + Mathf.Max(0, Mathf.CeilToInt(_limit - t)).ToString("00");
            if (t >= _limit) App.Run(Stop());
        }

        void Draw()
        {
            _buttons.Clear();
            switch (_step)
            {
                case Step.Starting: _status.text = "STARTING THE CAMERA"; _buttons.Add(Ui.Secondary("Skip", Skip)); break;
                case Step.Ready:
                    _status.text = _taken ? "READY FOR ANOTHER TAKE" : "READY";
                    _buttons.Add(Ui.Button("Record", () => App.Run(Record())));
                    _buttons.Add(Ui.Secondary("Skip", Skip));
                    break;
                case Step.Recording: _status.text = "RECORDING"; _buttons.Add(Ui.Button("Stop", () => App.Run(Stop()), "btn btn-red")); break;
                case Step.Saving: _status.text = "SAVING"; break;
                case Step.Taken:
                    _status.text = "TAKE SAVED";
                    _buttons.Add(Ui.Button(_reply ? "Send reply" : "Use it and play", () => App.Run(Send())));
                    _buttons.Add(Ui.Secondary("Retake", () => { _step = Step.Ready; _fill.style.width = 0; _clock.text = "0:" + ((int)_limit).ToString("00"); Draw(); }));
                    break;
                case Step.Failed:
                    _status.text = "NO CAMERA";
                    _buttons.Add(Ui.Text(Capture.One.Problem ?? "The clip could not be recorded.", "body-2 wrap", Ui.Medium));
                    _buttons.Add(Ui.Secondary(_reply ? "Close" : "Play without a call-out", Skip));
                    break;
            }
        }

        // The game recorder, on this clip's channel: the row that holds the film (userGameId 0: it is no game's),
        // then the cloud recorder told to film this phone.
        IEnumerator Record()
        {
            if (_step != Step.Ready) yield break;
            _step = Step.Saving; Draw();
            bool saved = false, started = false;
            yield return Api.Post("/video/saveGame/", new Dictionary<string, object> { { "roomName", _room }, { "userGameId", 0 } }, _ => saved = true, null, auth: false);
            if (saved) yield return Api.Post("/video/agora/startRecording", new Dictionary<string, object> { { "channelName", _room }, { "uid", Capture.One.Uid }, { "width", 540 }, { "height", 960 } }, _ => started = true, null, auth: false);
            if (_finished) yield break;
            if (!started) { _app.Toast("Recording could not start. Check your connection."); _step = Step.Ready; Draw(); yield break; }
            _since = Time.realtimeSinceStartup;
            _step = Step.Recording; Draw();
        }

        IEnumerator Stop()
        {
            if (_step != Step.Recording) yield break;
            _step = Step.Saving; Draw();
            bool stopped = false;
            yield return Api.Post("/video/agora/stopRecording", new Dictionary<string, object> { { "channelName", _room }, { "uid", Capture.One.Uid } }, _ => stopped = true, null, auth: false);
            if (_finished) yield break;
            if (!stopped) { _app.Toast("That take could not be saved. Try again."); _step = Step.Ready; Draw(); yield break; }
            _taken = true;
            _step = Step.Taken; Draw();
        }

        IEnumerator Send()
        {
            bool sent = false;
            var clip = new Dictionary<string, object> { { "kind", _reply ? "reply" : "intro" }, { "use", true } };
            if (_warm) clip["room"] = _room;   // filmed on the early channel: the API files it under the match's own
            yield return Api.Post("/versus/" + _id + "/clip", clip, _ => sent = true, null);
            if (!sent) { _app.Toast("The clip could not be sent. Check your connection."); yield break; }
            Finish(true);
        }

        void Skip() => Finish(false);

        void Finish(bool sent)
        {
            if (_finished) return;
            _finished = true;
            Close(sent);
            _app.Pop();
            _done?.Invoke(sent);
        }

        // The camera off; a recorder still running is stopped, and a take that is not being sent is marked unused.
        void Close(bool sent)
        {
            bool recording = _step == Step.Recording;
            string room = _room;
            int uid = Capture.One.Uid;
            Capture.One.Place(new Rect(0, 0, 0, 0));
            Capture.One.End();
            if (recording) App.Run(Api.Post("/video/agora/stopRecording", new Dictionary<string, object> { { "channelName", room }, { "uid", uid } }, null, null, auth: false));
            if (!sent && (_taken || recording)) App.Run(Api.Post("/versus/" + _id + "/clip", new Dictionary<string, object> { { "kind", _reply ? "reply" : "intro" }, { "use", false } }, null, null));
        }
    }

    /// <summary>
    /// The other Player's putt, shown before this Player's own (docs/design-guidelines.md, Tape window): their film of
    /// it with the seconds after, in a window, and what the putt was on a solid bar under it. With no film, the bar
    /// alone. It goes when the clip ends, when it is tapped, or when this Player putts.
    /// </summary>
    public sealed class VersusClipCard
    {
        readonly App _app;
        readonly VersusTurn _turn;
        readonly VisualElement _host;
        VisualElement _card;
        GameObject _go;
        VideoPlayer _video;
        RenderTexture _texture;
        Image _picture;
        string _url;
        float _end, _start;
        int _showing = -1, _run;
        bool _front;
        // The putt's own path from above, with the hole where it was (PuttPathView): after the film, or at once with no film.
        PuttPathView _path;
        VisualElement _window, _pathWindow;
        bool _pathUp;

        public VersusClipCard(App app, VersusTurn turn, VisualElement host) { _app = app; _turn = turn; _host = host; }

        /// <summary>The game being played has the mat and the hole in its picture, so the other Player's putt can be
        /// rolled there (GameBridge sets both; Arcade.Ghost). ToScene: false when the putt could not be shown.</summary>
        public static Func<bool> SceneShows;
        public static Func<object, bool> ToScene;
        object _sceneNext;   // the putt to roll on the mat once the film is over
        float _sceneUntil;   // the other Player's ball is on the mat until about then
        VisualElement _matWindow;

        /// <summary>Where the game's picture ends on a phone held upright, as a share of the screen's height (0.5 in a
        /// game with a panel under it, 0.74 in an arcade game): the tile sits in the picture's bottom left corner, across
        /// from this Player's own camera tile in the bottom right (GameBridge.FilmVersus places that one the same way).</summary>
        public float PictureEnd = 0.74f;

        /// <summary>The other Player's putt is being shown (their film, its path, or their ball on the mat): it is their
        /// turn on the screen, and the score bug says so.</summary>
        public bool Their => Up || Time.realtimeSinceStartup < _sceneUntil;

        // The tile where this Player's own camera tile is, mirrored: the same size, the same height up the screen, on
        // the left (Matt, 2026-11-30: the card used to come up over the middle of the game, on top of the putt's replay).
        void Place()
        {
            if (_card == null || _card.panel == null || _card.parent == null) return;
            Rect all = _card.panel.visualTree.layout, host = _card.parent.worldBound;
            if (all.width <= 0f || all.height <= 0f) return;
            bool wide = Screen.width > Screen.height;
            float share = wide ? 0.10f : 0.22f;
            float high = share * (all.width / all.height) * 16f / 9f;   // this Player's own tile, as a share of the screen's height
            float top = wide ? 1f - high - 0.06f : PictureEnd - high - 0.01f;
            // The mat is long and low: the tile is twice as wide as the camera tile and a little over half its height,
            // with the bottom of its window level with the bottom of the camera tile.
            float matHigh = Mathf.Max(84f, high * all.height * 0.6f);
            _card.style.left = 0.02f * all.width + (wide ? _app.SafeInsets().x : 0f) - host.x;
            _card.style.top = top * all.height + high * all.height - matHigh - host.y;
            _card.style.width = share * all.width * 2f;
            if (_matWindow != null) _matWindow.style.height = matHigh;
        }

        public bool Up => _card != null;
        public int Showing => _showing;

        /// <summary>Shows the other Player's putt number index (0 based). False when they have none to show.</summary>
        public bool Show(int index)
        {
            Hide();
            object putt = index < _turn.TheirPutts.Count ? _turn.TheirPutts[index] : null;
            if (putt == null) return false;
            _showing = index;
            int run = ++_run;
            while (_turn.Watched.Count < index) _turn.Watched.Add("");
            if (_turn.Watched.Count == index) _turn.Watched.Add(DateTime.UtcNow.ToString("o"));

            // No film in the game (Matt, 2026-11-30): the other Player's putt is shown in 3D only, and the films are
            // kept for the match's recap (VersusCutScreen). In a game that shows the mat, their ball rolls on this
            // Player's own mat and into their own hole, with nothing over the game at all (the score bug says whose
            // putt it is). In a game that does not, the putt is played on a 3D mat in a tile, bottom left.
            PuttDisplay shown = PuttDisplay.Of(putt);
            _path = null; _pathWindow = null; _pathUp = false; _sceneNext = null; _matWindow = null; _window = null;
            if (shown.Tracked && SceneShows != null && ToScene != null && SceneShows() && ToScene(putt))
            {
                _sceneUntil = Time.realtimeSinceStartup + 4f;
                return true;
            }
            var mat = new Live3D(Arena.Putt(putt)) { Name = "versus putt", Fps = 30, InGame = true };
            mat.AddToClassList("vs-card-mat-view");
            mat.pickingMode = PickingMode.Ignore;
            _matWindow = Ui.Box("window vs-card-mat", mat);
            // Whose putt it is, on a solid bar under the window: their avatar and name. What the putt was and the
            // score are the score bug's (it reads "ELDRICK'S PUTT 3" while this is up), so they are not written twice.
            VisualElement bar = Ui.Box("vs-tile-bar", VersusHud.Face(_turn, "vs-tile-avatar"), Ui.Caps(_turn.TheirName, "caps vs-tile-name"));
            _card = Ui.Box("vs-tile", _matWindow, bar);
            _card.OnTap(Hide);   // a tap skips it
            _host.Add(_card);
            Place();
            _card.schedule.Execute(Place).Every(200);   // laid out once it is on the panel, and again if the phone turns
            // Over the game's own interface while it is up (the app's layer is normally under it).
            _front = true;
            _app.GameFront(true);
            _card.schedule.Execute(() => { if (run == _run) Hide(); }).StartingIn(5000);
            return true;
        }

        void Play(string url, int run)
        {
            if (_go == null)
            {
                _go = new GameObject("Versus clip");
                UnityEngine.Object.DontDestroyOnLoad(_go);
                _video = _go.AddComponent<VideoPlayer>();
                AudioSource audio = _go.AddComponent<AudioSource>();
                _video.source = VideoSource.Url;
                _video.playOnAwake = false;
                _video.isLooping = false;
                _video.waitForFirstFrame = true;
                _video.renderMode = VideoRenderMode.RenderTexture;
                _video.audioOutputMode = VideoAudioOutputMode.AudioSource;
                _video.SetTargetAudioSource(0, audio);
                _texture = new RenderTexture(540, 960, 0);
                _video.targetTexture = _texture;
                _video.errorReceived += (_, __) => { if (_card != null) _card.schedule.Execute(EndFilm).StartingIn(2500); };
            }
            _picture.image = _texture;
            void Begin(VideoPlayer p)
            {
                p.prepareCompleted -= Begin;
                if (run != _run || _card == null) return;
                if (p.canSetTime) p.time = _start;
                p.Play();
            }
            if (_url == url && _video.isPrepared) Begin(_video);
            else { _url = url; _video.Stop(); _video.url = url; _video.prepareCompleted += Begin; _video.Prepare(); }
        }

        /// <summary>Called a few times a second while a card is up: the clip stops at its end.</summary>
        public void Tick()
        {
            if (_card == null || _video == null || !_video.isPlaying) return;
            Perf.Wake(1f);
            if (_video.time >= _end) EndFilm();
        }

        // The film is over (or never came): the putt's path takes its place and rolls; with no path to show, the card goes.
        void EndFilm()
        {
            if (_card == null) return;
            // The film is followed by the putt on the mat itself: the card gets out of its way.
            if (_sceneNext != null) { object putt = _sceneNext; _sceneNext = null; Hide(); if (ToScene != null && ToScene(putt)) _sceneUntil = Time.realtimeSinceStartup + 4f; return; }
            if (_path == null || _pathUp) { if (!_pathUp) Hide(); return; }
            if (_video != null && _video.isPlaying) _video.Pause();
            _pathUp = true;
            if (_window != null) _window.style.display = DisplayStyle.None;
            _pathWindow.style.display = DisplayStyle.Flex;
            Place();
            _path.Replay();
        }

        public void Hide()
        {
            _run++;
            if (_video != null && _video.isPlaying) _video.Pause();
            if (_card != null) { _card.RemoveFromHierarchy(); _card = null; }
            if (_front) { _front = false; _app.GameFront(false); }
        }

        /// <summary>The game is over or left: the player and its texture go.</summary>
        public void Dispose()
        {
            Hide();
            if (_go != null) UnityEngine.Object.Destroy(_go);
            if (_texture != null) _texture.Release();
            _go = null; _video = null; _texture = null;
        }
    }
}
