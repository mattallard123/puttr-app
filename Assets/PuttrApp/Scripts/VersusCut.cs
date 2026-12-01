// The cut: a finished Versus match played back (docs/versus-tape, step 3).
//
// Putt by putt, the challenger's putt and then the other Player's, each from its Player's own film with the seconds
// after it. While the challenger's putt plays, the other Player's reaction to it is inset: their camera was running
// when they watched it, and their round's tape says when (VersusTurn.Watched). A putt with no film is shown in 3D on
// the mat instead. The scores move with the putts and the result comes last, so a Player who has not seen the match
// finds out by watching it.
//
// Either Player can stamp any of the other's putts with one of four calls (POST /versus/:id/stamp); the stamp shows
// on that putt on both copies. Also here: the rivalry page (every match against one Player) and report and block.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace PuttrApp
{
    /// <summary>One film playing a stretch of itself into a picture: a video player that is told a file, a start and an end.</summary>
    public sealed class TapePlayer
    {
        public readonly Image Picture = new Image { scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore };
        GameObject _go;
        VideoPlayer _video;
        RenderTexture _texture;
        string _url;
        float _start, _end;
        int _run;
        public bool Playing => _video != null && _video.isPlaying;
        /// <summary>True once the stretch asked for has played to its end (or the film failed).</summary>
        public bool Ended { get; private set; }

        public void Play(string url, float start, float end, bool sound)
        {
            Ended = false;
            int run = ++_run;
            _start = start; _end = end;
            if (_go == null)
            {
                _go = new GameObject("Versus tape");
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
                _video.errorReceived += (_, __) => Ended = true;
                _video.loopPointReached += _ => Ended = true;
                Picture.image = _texture;
            }
            _video.SetDirectAudioMute(0, !sound);
            AudioSource source = _go.GetComponent<AudioSource>();
            if (source != null) source.mute = !sound;
            void Begin(VideoPlayer p)
            {
                p.prepareCompleted -= Begin;
                if (run != _run) return;
                if (p.canSetTime) p.time = _start;
                p.Play();
            }
            if (_url == url && _video.isPrepared) Begin(_video);
            else { _url = url; _video.Stop(); _video.url = url; _video.prepareCompleted += Begin; _video.Prepare(); }
        }

        public void Tick()
        {
            if (_video == null || !_video.isPlaying) return;
            Perf.Wake(1f);
            if (_video.time >= _end) { _video.Pause(); Ended = true; }
        }

        public void Pause(bool paused) { if (_video == null || Ended) return; if (paused) _video.Pause(); else _video.Play(); }
        public void Stop() { _run++; if (_video != null && _video.isPlaying) _video.Pause(); }

        public void Dispose()
        {
            Stop();
            if (_go != null) UnityEngine.Object.Destroy(_go);
            if (_texture != null) _texture.Release();
            _go = null; _video = null; _texture = null;
        }
    }

    public static class VersusCut
    {
        public static readonly string[] Stamps = { "Ice cold", "Robbed", "Lucky", "Clutch" };

        /// <summary>One putt of the match as the cut shows it.</summary>
        public sealed class Beat
        {
            public bool Challenger;      // whose putt
            public int Index;            // which of theirs, from 0
            public object Putt;
        }

        /// <summary>The match in order: each putt of the challenger's followed by the same putt of the other Player's,
        /// until both rounds have run out (a round that ended early simply has no more beats).</summary>
        public static List<Beat> Beats(List<object> challenger, List<object> challenged)
        {
            var beats = new List<Beat>();
            int n = Mathf.Max(challenger != null ? challenger.Count : 0, challenged != null ? challenged.Count : 0);
            for (int i = 0; i < n; i++)
            {
                if (challenger != null && i < challenger.Count) beats.Add(new Beat { Challenger = true, Index = i, Putt = challenger[i] });
                if (challenged != null && i < challenged.Count) beats.Add(new Beat { Challenger = false, Index = i, Putt = challenged[i] });
            }
            return beats;
        }

        /// <summary>Where on a round's film something that happened at a given moment is: the recording that had
        /// started by then, and the seconds into it (the game replay's own way of placing a putt).</summary>
        public static bool FilmAt(List<object> videos, string when, out string url, out float seconds)
        {
            url = null; seconds = 0f;
            if (string.IsNullOrEmpty(when)) return false;
            var at = ProfileMath.Date(new Dictionary<string, object> { { "t", when } }, "t");
            if (at == null) return false;
            List<object> segments = GameReplay.Segments(videos);
            object seg = null;
            DateTime from = DateTime.MinValue;
            foreach (object s in segments)
            {
                DateTime? started = ProfileMath.Date(s, "created_at");
                if (started.HasValue && started.Value <= at.Value) { seg = s; from = started.Value; }
            }
            if (seg == null) return false;
            url = J.Str(seg, "videoUrl");
            seconds = Mathf.Max(0f, (float)(at.Value - from).TotalSeconds + 1f);
            return url.StartsWith("http");
        }

        /// <summary>The stamp one Player put on a putt of the other's (putt from 1), or null.</summary>
        public static string StampOn(List<object> stamps, string by, int putt)
        {
            foreach (object s in stamps) if (J.Str(s, "by") == by && J.Int(s, "putt") == putt) return J.Str(s, "stamp");
            return null;
        }

        public static List<object> StampsOf(object versus)
        {
            object stamps = J.Get(versus, "stamps");
            if (stamps is string text) stamps = text.Length > 0 ? J.Parse(text) : null;
            return new List<object>(J.List(stamps));
        }
    }

    /// <summary>The match, played back. Opened from a finished match; the first time, it is how the result is revealed.</summary>
    public sealed class VersusCutScreen : AppScreen
    {
        readonly App _app;
        readonly string _id, _me, _them, _theirName;
        readonly bool _iChallenged;
        readonly object _v;
        readonly List<VersusCut.Beat> _beats;
        readonly List<object> _challengerVideos, _challengedVideos, _stamps;
        readonly List<double> _challengerMarks, _challengedMarks;
        readonly List<object> _watched;
        readonly TapePlayer _main = new TapePlayer(), _inset = new TapePlayer();
        readonly VisualElement _window, _insetBox, _matBox, _chips, _ticks, _buttons;
        readonly Label _who, _line, _stamp, _left, _right, _mid;
        int _at = -1;
        float _until;
        bool _paused, _over, _film;

        public VersusCutScreen(App app, object detail)
        {
            _app = app;
            _v = J.Get(detail, "versus") ?? detail;
            _id = J.Str(_v, "id");
            _me = Auth.Uid;
            _iChallenged = J.Str(_v, "challengerId") != _me;
            _them = _iChallenged ? J.Str(_v, "challengerId") : J.Str(_v, "challengedId");
            _theirName = VersusTurn.Short(J.Str(_v, (_iChallenged ? "challenger" : "challenged") + "Name", "Them"));
            _beats = VersusCut.Beats(J.List(J.Get(detail, "challengerPutts")), J.List(J.Get(detail, "challengedPutts")));
            _challengerVideos = new List<object>(J.List(J.Get(detail, "challengerVideos")));
            _challengedVideos = new List<object>(J.List(J.Get(detail, "challengedVideos")));
            _challengerMarks = VersusTurn.MarksOf(VersusTurn.Tape(_v, "challengerTape"));
            _challengedMarks = VersusTurn.MarksOf(VersusTurn.Tape(_v, "challengedTape"));
            _watched = new List<object>(J.List(J.Get(VersusTurn.Tape(_v, "challengedTape"), "watched")));
            _stamps = VersusCut.StampsOf(_v);

            Root = Page.Make(app, "The match", out VisualElement body);
            _main.Picture.AddToClassList("vs-card-picture");
            _inset.Picture.AddToClassList("vs-card-picture");
            _insetBox = Ui.Box("window vs-cut-inset", _inset.Picture);
            _matBox = Ui.Box("vs-cut-mat");
            // With no film on either side the window is only as tall as the mat it shows.
            bool anyFilm = GameReplay.Segments(_challengerVideos).Count + GameReplay.Segments(_challengedVideos).Count > 0;
            _window = Ui.Box(anyFilm ? "window vs-cut-window" : "window vs-cut-window vs-cut-window-short", _main.Picture, _matBox, _insetBox);
            _who = Ui.Caps("", "caps caps-green");
            _line = Ui.Caps("", "caps vs-card-line");
            _stamp = Ui.Caps("", "caps vs-cut-stamp");
            _left = Ui.Num("0", "num-20 vs-bug-num"); _right = Ui.Num("0", "num-20 vs-bug-num"); _mid = Ui.Caps("", "caps vs-bug-putt");
            string challengerName = _iChallenged ? _theirName : "You", challengedName = _iChallenged ? "You" : _theirName;
            VisualElement bug = Ui.Box("vs-bug vs-cut-bug",
                Ui.Box("vs-bug-side", Ui.Caps(challengerName, "caps vs-bug-name"), _left),
                Ui.Box("vs-bug-mid", _mid),
                Ui.Box("vs-bug-side vs-bug-right", Ui.Caps(challengedName, "caps vs-bug-name"), _right));
            _ticks = Ui.Box("vs-cut-ticks");
            _chips = Ui.Box("vs-cut-chips");
            body.Add(Ui.Box("pad", _window, Ui.Box("vs-clip-under", Ui.Box("row", Ui.Box("grow", _who, _line.Margin(4)), _stamp)), bug.Margin(12), _ticks.Margin(8), _chips.Margin(12)));
            _buttons = Ui.Box("row vs-cut-buttons");
            Page.Foot(app, body, _buttons);
            Root.schedule.Execute(Tick).Every(100);
            Root.RegisterCallback<DetachFromPanelEvent>(_ => { _main.Dispose(); _inset.Dispose(); });
            if (_beats.Count == 0) Result(); else Go(0);
        }

        public override void Hidden() { _main.Stop(); _inset.Stop(); }

        List<object> VideosOf(bool challenger) => challenger ? _challengerVideos : _challengedVideos;
        List<object> PuttsOf(bool challenger)
        {
            var putts = new List<object>();
            foreach (VersusCut.Beat b in _beats) if (b.Challenger == challenger) putts.Add(b.Putt);
            return putts;
        }

        void Go(int beat)
        {
            if (beat < 0) beat = 0;
            if (beat >= _beats.Count) { Result(); return; }
            _over = false;
            _at = beat;
            _paused = false;
            VersusCut.Beat b = _beats[beat];
            bool mine = b.Challenger != _iChallenged;
            string name = mine ? "You" : _theirName;
            _who.text = (name + "   ·   putt " + (b.Index + 1)).ToUpperInvariant();
            _line.text = VersusTurn.PuttLine(b.Putt).ToUpperInvariant();
            // The scores as they stood once this putt was in.
            double challenger = VersusTurn.TheirsAfter(_challengerMarks, J.Num(_v, "challengerScore"), b.Index + 1);
            double challenged = b.Challenger ? (b.Index == 0 ? 0 : VersusTurn.TheirsAfter(_challengedMarks, J.Num(_v, "challengedScore"), b.Index)) : VersusTurn.TheirsAfter(_challengedMarks, J.Num(_v, "challengedScore"), b.Index + 1);
            _left.text = _challengerMarks.Count > 0 ? VersusMath.Fmt(challenger) : "–";
            _right.text = _challengedMarks.Count > 0 ? VersusMath.Fmt(challenged) : "–";
            _mid.text = "PUTT " + (b.Index + 1);

            // The putt's film, or the putt on the mat when it has none.
            _film = VersusFilm.ClipFor(VideosOf(b.Challenger), PuttsOf(b.Challenger), b.Index, out string url, out float start, out float end);
            _matBox.Clear();
            _main.Picture.style.display = _film ? DisplayStyle.Flex : DisplayStyle.None;
            if (_film) _main.Play(url, start, end, true);
            else
            {
                _main.Stop();
                var mat = new Live3D(Arena.Putt(b.Putt)) { Name = "versus cut putt", Fps = 30 };
                mat.AddToClassList("vs-card-mat-view");
                _matBox.Add(mat);
            }
            // The other Player's face as they watched the challenger's putt, from their own film.
            bool reaction = b.Challenger && b.Index < _watched.Count && VersusCut.FilmAt(_challengedVideos, Convert.ToString(_watched[b.Index]), out string seen, out float at);
            _insetBox.style.display = reaction ? DisplayStyle.Flex : DisplayStyle.None;
            if (reaction) { VersusCut.FilmAt(_challengedVideos, Convert.ToString(_watched[b.Index]), out seen, out at); _inset.Play(seen, at, at + (end - start > 0 ? end - start : 8f), false); } else _inset.Stop();
            _until = Time.realtimeSinceStartup + (_film ? 14f : 4.2f);   // a film that never comes does not hold the match up
            Marks();
            Buttons();
        }

        // The ticks along the match and, on the other Player's putt, the four calls.
        void Marks()
        {
            _ticks.Clear();
            for (int i = 0; i < _beats.Count; i++)
            {
                int beat = i;
                VisualElement tick = Ui.Box(i == _at ? "vs-cut-tick vs-cut-tick-on" : i < _at ? "vs-cut-tick vs-cut-tick-done" : "vs-cut-tick");
                tick.OnTap(() => Go(beat));
                _ticks.Add(tick);
            }
            _chips.Clear();
            _stamp.text = "";
            if (_at < 0 || _at >= _beats.Count) return;
            VersusCut.Beat b = _beats[_at];
            bool mine = b.Challenger != _iChallenged;
            int putt = b.Index + 1;
            if (mine)
            {
                // A putt of this Player's: what the other Player called it, if they did.
                string called = VersusCut.StampOn(_stamps, _them, putt);
                if (!string.IsNullOrEmpty(called)) _stamp.text = (_theirName + ": " + called).ToUpperInvariant();
                return;
            }
            string now = VersusCut.StampOn(_stamps, _me, putt);
            foreach (string each in VersusCut.Stamps)
            {
                string stamp = each.ToUpperInvariant();
                bool on = now == stamp;
                _chips.Add(Ui.Text(stamp, on ? "fchip fchip-on vs-cut-chip" : "fchip vs-cut-chip", Ui.Bold).OnTap(() => Stamp(putt, on ? "" : stamp)));
            }
        }

        void Stamp(int putt, string stamp)
        {
            _stamps.RemoveAll(s => J.Str(s, "by") == _me && J.Int(s, "putt") == putt);
            if (stamp.Length > 0) _stamps.Add(new Dictionary<string, object> { { "by", _me }, { "putt", (double)putt }, { "stamp", stamp } });
            Marks();
            if (!Fixtures.On) App.Run(Api.Post("/versus/" + _id + "/stamp", new Dictionary<string, object> { { "putt", putt }, { "stamp", stamp } }, _ => { }, _ => _app.Toast("That call could not be saved.")));
        }

        void Buttons()
        {
            _buttons.Clear();
            if (_over)
            {
                _buttons.Add(Ui.Button("Done", Done).Classed("grow"));
                _buttons.Add(Ui.Secondary("Watch again", () => Go(0)).Classed("grow"));
                return;
            }
            _buttons.Add(Ui.Secondary("Back", () => Go(_at - 1)).Classed("grow"));
            _buttons.Add(Ui.Secondary(_paused ? "Play" : "Pause", () => { _paused = !_paused; _main.Pause(_paused); _inset.Pause(_paused); if (!_paused) _until = Time.realtimeSinceStartup + 6f; Buttons(); }).Classed("grow"));
            _buttons.Add(Ui.Secondary(_at >= _beats.Count - 1 ? "Result" : "Next", () => Go(_at + 1)).Classed("grow"));
        }

        void Tick()
        {
            if (_over || _paused || _at < 0 || Root.panel == null) return;
            _main.Tick();
            _inset.Tick();
            bool done = _film ? _main.Ended || Time.realtimeSinceStartup > _until : Time.realtimeSinceStartup > _until;
            if (done) Go(_at + 1);
        }

        // The last thing in the cut: who won. The match is seen from here on.
        void Result()
        {
            _over = true;
            _at = _beats.Count;
            _main.Stop(); _inset.Stop();
            _insetBox.style.display = DisplayStyle.None;
            _main.Picture.style.display = DisplayStyle.None;
            _matBox.Clear();
            double mine = J.Num(_v, (_iChallenged ? "challenged" : "challenger") + "Score"), theirs = J.Num(_v, (_iChallenged ? "challenger" : "challenged") + "Score");
            string winner = J.Str(_v, "winnerId");
            Label banner = Ui.Title(winner.Length == 0 ? "It's a tie" : winner == _me ? "You won" : _theirName + " won", "title center");
            banner.style.color = winner.Length == 0 ? Ui.Amber : winner == _me ? Ui.Bright : Ui.Red;
            _matBox.Add(Ui.Box("vs-cut-result", banner, Ui.Num(VersusMath.Fmt(mine) + " – " + VersusMath.Fmt(theirs), "num-44 center").Margin(12)));
            _who.text = "FINAL";
            _line.text = J.Str(_v, "gameTitle", J.Str(J.Get(_v, "game"), "title")).ToUpperInvariant();
            _stamp.text = "";
            _left.text = VersusMath.Fmt(J.Num(_v, "challengerScore"));
            _right.text = VersusMath.Fmt(J.Num(_v, "challengedScore"));
            _mid.text = "FINAL";
            VersusMath.MarkSeen(_id);
            Marks();
            Buttons();
        }

        void Done() => _app.Pop();
    }

    /// <summary>Every match against one Player: the series, the latest clip, the matches, a rematch, and block.</summary>
    public sealed class VersusRivalScreen : AppScreen
    {
        readonly App _app;
        readonly string _them, _name, _photo;
        readonly VisualElement _body;

        public VersusRivalScreen(App app, string opponentId, string name, string photo)
        {
            _app = app; _them = opponentId; _name = name; _photo = photo;
            Root = Page.Make(app, name, out _body);
            _body.Add(Page.Loading());
        }

        public override void Shown() => App.Run(Api.Get("/versus/inbox", Draw, _ => { _body.Clear(); _body.Add(Page.Note("Could not load your matches.")); }));

        void Draw(object inbox)
        {
            _body.Clear();
            var rows = new List<object>(J.List(J.Get(inbox, "sent")));
            rows.AddRange(J.List(J.Get(inbox, "received")));
            rows = rows.FindAll(r => J.Str(r, "opponentId") == _them);
            rows.Sort((a, b) => string.CompareOrdinal(J.Str(b, "createdAt"), J.Str(a, "createdAt")));
            // Sealed matches stay out of the count: the series must not give a result away.
            var counted = rows.FindAll(r => !VersusMath.Sealed(r));
            VersusMath.Record(counted, _them, Auth.Uid, out int won, out int lost, out int tied);
            VisualElement tape = new VisualElement();
            _body.Add(tape);
            _body.Add(Ui.Section("The series"));
            _body.Add(Ui.Box("pad", Ui.StatStrip((won.ToString(), "You"), (lost.ToString(), VersusTurn.Short(_name)), (tied.ToString(), "Tied"))));
            if (rows.Count > 0)
            {
                _body.Add(Ui.Section("Matches   ·   " + rows.Count));
                VisualElement block = Ui.Box("card vs-list");
                for (int i = 0; i < rows.Count; i++)
                {
                    object r = rows[i];
                    string outcome = VersusMath.Outcome(r, out Color colour);
                    Label state = VersusMath.Sealed(r) ? Ui.Caps("Watch the match", "caps caps-green") : outcome != null ? Ui.Caps(outcome, "caps") : Ui.Caps(VersusMath.Done(r) ? "Expired" : VersusMath.MyTurn(r) ? "Your turn" : "Waiting", VersusMath.MyTurn(r) ? "caps caps-green" : "caps");
                    if (outcome != null && !VersusMath.Sealed(r)) state.style.color = colour;
                    DateTime? day = ProfileMath.Date(r, "createdAt");
                    block.Add(Ui.Box(i == 0 ? "vs-row vs-row-first" : "vs-row",
                        Ui.Box("vs-words", Ui.Text(J.Str(r, "gameTitle"), "vs-name", Ui.Bold), Ui.Text(day.HasValue ? day.Value.ToLocalTime().ToString("d MMM") : "", "body-2", Ui.Regular)),
                        Ui.Box("vs-side", state)).OnTap(() => VersusMath.Open(_app, r)));
                }
                _body.Add(Ui.Box("pad", block));
            }
            _body.Add(Ui.Box("pad", Ui.Button("Block " + VersusTurn.Short(_name), Block, "btn btn-red")).Margin(24));
            object latest = rows.Count > 0 ? rows[0] : null;
            if (latest != null) Page.Foot(_app, _body, Ui.Button("Rematch", () => VersusMath.Rematch(_app, J.Get(latest, "game") ?? latest, _them, _name, _photo)));
            // The latest clip between the two: the reply to the last finished match that this Player has watched, else its call-out.
            object last = counted.Find(r => J.Str(r, "status") == "COMPLETE");
            if (last != null) App.Run(Api.Get("/versus/" + J.Str(last, "id"), detail =>
            {
                object v = J.Get(detail, "versus") ?? detail;
                string reply = J.Str(v, "replyVideo"), intro = J.Str(v, "introVideo");
                string url = reply.StartsWith("http") ? reply : intro;
                if (!url.StartsWith("http")) return;
                string whose = VersusTurn.Short(J.Str(v, reply.StartsWith("http") ? "challengedName" : "challengerName", "The"));
                tape.Add(Ui.Box("pad", VersusTapeBox.Make(_app, Root, J.Str(v, "id"), url, whose + "'s " + (reply.StartsWith("http") ? "reply" : "call-out"), reply.StartsWith("http") ? "reply" : "intro",
                    J.Str(v, reply.StartsWith("http") ? "challengedId" : "challengerId") != Auth.Uid)));
            }, _ => { }));
        }

        void Block()
        {
            Dialog.Ask(Root, "Block " + _name + "?", "They will not be able to challenge you, their matches leave your Versus list, and any match still open between you ends.", "Block", () =>
                App.Run(Api.Post("/versus/block", new Dictionary<string, object> { { "userId", _them }, { "block", true } },
                    _ => { _app.Pop(); _app.Toast(_name + " is blocked in Versus."); }, _ => _app.Toast("Could not block. Check your connection."))), true);
        }
    }

    static class VersusUi
    {
        public static VisualElement Classed(this VisualElement e, string name) { e.AddToClassList(name); return e; }
    }

    /// <summary>A clip on a page: the film in its window, its name on the bar under it, and Report for the other Player's.</summary>
    public static class VersusTapeBox
    {
        /// <param name="what">What a report of it is about: "intro" or "reply".</param>
        /// <param name="theirs">The other Player's clip: it can be reported.</param>
        public static VisualElement Make(App app, VisualElement over, string versusId, string url, string label, string what, bool theirs)
        {
            VisualElement under = Ui.Box("vs-tape-under row", Ui.Caps(label + "   ·   tap to play", "caps caps-green grow"));
            if (theirs)
                under.Add(Ui.Text("Report", "body-2 vs-tape-report", Ui.Medium).OnTap(() => Dialog.Ask(over, "Report this clip?", "Puttr will review it. You can also block this Player from their page in Rivals.", "Report", () =>
                    App.Run(Api.Post("/versus/" + versusId + "/report", new Dictionary<string, object> { { "what", what }, { "reason", "reported from the app" } },
                        _ => app.Toast("Reported. Thank you."), _ => app.Toast("Could not send the report. Check your connection."))), true)));
            return Ui.Box("vs-tape", VideoBox.Make(url, 320), under);
        }
    }
}
