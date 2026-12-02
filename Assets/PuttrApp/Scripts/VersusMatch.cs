// A Versus match as it is played (docs/versus-tape, step 1: the match without video).
//
// The Player who challenges plays first; the challenge is sent when that round is saved. The Player who answers
// plays the same putts (the row's seed deals them) at the same level, with the first round beside them putt by
// putt: before each putt the score bug shows what the other Player did with it and where the match stands. The
// first Player's total is never shown ahead of the putts that made it.
//
// A round's "tape" goes to the API with its score (POST /versus/:id/complete {userGameId, tape}):
//   {"level": 1, "feet": 0, "marks": [225, 375, ...]}   level and feet only from the first round
// marks is the running score after each putt, which is what lets the other side be revealed a putt at a time.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace PuttrApp
{
    /// <summary>One Player's turn of a Versus match, from the game page to the game over page.</summary>
    public sealed class VersusTurn
    {
        public string Id, TheirName = "A Player", TheirPhoto = "", GameTitle = "";
        /// <summary>The match's shared deal (friend_versus.seed). 0: an older row, each game deals its own.</summary>
        public int Seed;
        /// <summary>True for the Player who answers: the first round is there to play against.</summary>
        public bool Answering;
        /// <summary>The level the first round was played at, which the answer is held to. -1: not set, or a game with no levels.</summary>
        public int Level = -1;
        /// <summary>On Fire's distance in the first round (0 mixed). -1: not set.</summary>
        public int Feet = -1;
        /// <summary>A rule game's own options in the first round (RuleGame.OptionState), which the answer is set up with. Null: none.</summary>
        public object Options;
        /// <summary>When this Player watched each of the other's putts (UTC), so the match's cut can find the reaction on this round's film.</summary>
        public readonly List<string> Watched = new List<string>();
        /// <summary>The other Player's round on film (game_videos rows), and their call-out. Empty: no tape.</summary>
        public List<object> TheirVideos = new List<object>();
        public string IntroVideo = "";
        public double TheirScore;
        public List<double> TheirMarks = new List<double>();
        public List<object> TheirPutts = new List<object>();
        /// <summary>This round's running score after each putt.</summary>
        public readonly List<double> Marks = new List<double>();
        public string TimeLeft = "";
        /// <summary>A random opponent's saved round, not a Versus match (RandomMatch.cs): nothing is filmed, nobody is
        /// waiting, and the result goes to POST /random/match. Their round is RoundId (0: a round from before the
        /// draw kept rounds, known by TheirGameId).</summary>
        public bool Random;
        public int RoundId, TheirGameId;
        public string TheirId = "";
        public object Game;
        /// <summary>A round played alone, kept for the draw (POST /random/round): no bug, no block, no opponent.</summary>
        public bool Quiet;
        /// <summary>The quiet turn of the game now being played, or null.</summary>
        public static VersusTurn Keeping;

        /// <summary>The turn a round names by its VersusId: the match being played, or the round being kept.</summary>
        public static VersusTurn Of(string id) => Live != null && Live.Id == id ? Live : Keeping != null && Keeping.Id == id ? Keeping : null;

        /// <summary>The turn in the game now being played, or the one just finished (until another game starts).</summary>
        public static VersusTurn Live;
        /// <summary>The game over page has shown this turn's block.</summary>
        public bool Shown;
        /// <summary>The API's answer to the turn's score, once it has come.</summary>
        public object Result;

        // Read from the game while it is played (GameBridge sets them at the game's start).
        public Func<double> Score = () => 0;
        public Func<int> Taken = () => 0;

        /// <summary>The challenger's own turn, from the row /versus/create answered with.</summary>
        public static VersusTurn First(object row, string theirName)
        {
            return new VersusTurn { Id = J.Str(row, "id"), Seed = J.Int(row, "seed"), TheirName = Short(theirName ?? J.Str(row, "challengedName", J.Str(row, "opponentName", "A Player"))), TheirPhoto = J.Str(row, "challengedPhoto", J.Str(row, "opponentPhoto")), GameTitle = J.Str(row, "gameTitle"), TimeLeft = VersusMath.Left(row) };
        }

        /// <summary>The turn for whoever is up in this match (GET /versus/:id), from their side.</summary>
        public static VersusTurn From(object detail, string me)
        {
            object v = J.Get(detail, "versus") ?? detail;
            bool challenger = J.Str(v, "challengerId") == me;
            string them = challenger ? "challenged" : "challenger";
            var turn = new VersusTurn
            {
                Id = J.Str(v, "id"), Seed = J.Int(v, "seed"), Answering = !challenger,
                TheirName = Short(J.Str(v, them + "Name", J.Str(v, "opponentName", "A Player"))), TheirPhoto = J.Str(v, them + "Photo", J.Str(v, "opponentPhoto")),
                GameTitle = J.Str(v, "gameTitle", J.Str(J.Get(v, "game"), "title")), TimeLeft = VersusMath.Left(v),
            };
            if (!turn.Answering) return turn;
            object tape = Tape(v, "challengerTape");
            if (J.Get(tape, "level") != null) turn.Level = J.Int(tape, "level");
            if (J.Get(tape, "feet") != null) turn.Feet = J.Int(tape, "feet");
            turn.Options = J.Get(tape, "options");
            turn.TheirVideos = new List<object>(J.List(J.Get(detail, "challengerVideos")));
            turn.IntroVideo = J.Str(v, "introVideo");
            turn.TheirMarks = MarksOf(tape);
            turn.TheirPutts = new List<object>(J.List(J.Get(detail, "challengerPutts")));
            turn.TheirScore = J.Num(v, "challengerScore");
            return turn;
        }

        /// <summary>A round's tape off a row: the API keeps it as the JSON text the app sent.</summary>
        public static object Tape(object row, string key)
        {
            object tape = J.Get(row, key);
            return tape is string text ? (text.Length > 0 ? J.Parse(text) : null) : tape;
        }

        public static List<double> MarksOf(object tape)
        {
            var marks = new List<double>();
            foreach (object m in J.List(J.Get(tape, "marks"))) marks.Add(m is double d ? d : m is long l ? l : m is int i ? i : double.TryParse(Convert.ToString(m, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ? parsed : 0);
            return marks;
        }

        /// <summary>A first name for the score bug ("Ava"), where the whole name will not fit.</summary>
        public static string Short(string name)
        {
            name = (name ?? "").Trim();
            int space = name.IndexOf(' ');
            return name.Length == 0 ? "A Player" : space > 0 ? name.Substring(0, space) : name;
        }

        /// <summary>Keeps Marks in step with the game: called a few times a second while it is played. A putt's score
        /// can land a moment after the putt is taken, so the last mark follows the score until the next putt.</summary>
        float _sampled = -1000f;
        /// <summary>True for the game over page that ends this turn's game: the game was being played moments ago, and
        /// the page has not shown the block yet. A turn left part way never reaches a page of its own.</summary>
        public bool JustPlayed => !Shown && Time.realtimeSinceStartup - _sampled < 30f;

        public void Sample()
        {
            _sampled = Time.realtimeSinceStartup;
            int taken = Mathf.Max(0, Taken());
            double score = Score();
            while (Marks.Count < taken) Marks.Add(Marks.Count > 0 ? Marks[Marks.Count - 1] : 0);
            if (taken > 0 && Marks.Count == taken) Marks[taken - 1] = score;
        }

        /// <summary>The other Player's score once they had played this many putts: the only part of it this Player
        /// has earned the right to see. Their round may be shorter than this one (a game that ends on a miss).</summary>
        public double TheirsAfter(int putts) => TheirsAfter(TheirMarks, TheirScore, putts);

        public static double TheirsAfter(List<double> marks, double final, int putts)
        {
            if (putts <= 0) return 0;
            if (marks == null || marks.Count == 0) return final;
            return putts >= marks.Count ? marks[marks.Count - 1] : marks[putts - 1];
        }

        /// <summary>How many putts the other Player's round ran to (0: not known).</summary>
        public int TheirLength => TheirMarks.Count > 0 ? TheirMarks.Count : TheirPutts.Count;

        /// <summary>What goes to the API with the turn's score.</summary>
        public Dictionary<string, object> TapeOut()
        {
            var marks = new List<object>();
            foreach (double m in Marks) marks.Add(Math.Round(m, 2));
            var tape = new Dictionary<string, object> { { "marks", marks } };
            // A round in the draw is played against as a first round is: what it was played at goes with it.
            if (!Answering || Random) { tape["level"] = Level; tape["feet"] = Feet; if (Options != null) tape["options"] = Options; }
            if (Random || Quiet) tape["seed"] = Seed;
            if (Watched.Count > 0) { var seen = new List<object>(); foreach (string at in Watched) seen.Add(at); tape["watched"] = seen; }
            return tape;
        }

        /// <summary>"150 behind", "Level", "50 ahead": this Player against the other after the same number of putts.</summary>
        public static string Gap(double mine, double theirs)
        {
            double gap = Math.Round(mine - theirs, 1);
            return gap == 0 ? "Level" : VersusMath.Fmt(Math.Abs(gap)) + (gap > 0 ? " ahead" : " behind");
        }

        /// <summary>What the other Player did with one putt, for the bug's line: "5 ft · center · holed".</summary>
        public static string PuttLine(object putt)
        {
            if (putt == null) return "";
            int feet = J.Int(putt, "distance"), tee = J.Int(putt, "tee");
            string from = feet > 0 ? feet + " ft" : "";
            if (tee >= 1 && tee <= 3) from += (from.Length > 0 ? "   ·   " : "") + new[] { "left", "center", "right" }[tee - 1];
            return from + (from.Length > 0 ? "   ·   " : "") + (J.Flag(putt, "made") ? "holed" : "missed");
        }

        // ── The game over page's block ──

        /// <summary>The Versus part of the game over page: sent (the first round), or the result (the answer).</summary>
        public VisualElement OverBlock(App app, double mine)
        {
            Shown = true;
            if (Marks.Count > 0) Marks[Marks.Count - 1] = mine;   // the saved score is the last word
            VisualElement card = Ui.Box("card vs-over");
            if (Random) return RandomMatch.OverBlock(app, this, mine, card);
            if (!Answering)
            {
                card.Add(Ui.Box("row vs-over-head", Ui.Avatar(TheirName, TheirPhoto), Ui.Box("grow",
                    Ui.Caps("Versus   ·   sent to " + TheirName, "caps caps-green"),
                    Ui.Text(TheirName + " plays the same putts" + (TimeLeft.Length > 0 ? " and has " + TimeLeft.Replace(" left", "") : "") + ". You will hear when the match is ready to watch.", "body-2 wrap", Ui.Medium).Margin(4))));
                return card;
            }
            VersusMath.MarkSeen(Id, false);   // this Player watched it happen (the API marks it too, with the score)
            Label head = Ui.Caps("Versus   ·   " + (mine > TheirScore ? "you beat " + TheirName : mine < TheirScore ? TheirName + " won" : "tied with " + TheirName), "caps");
            head.style.color = mine > TheirScore ? Ui.Bright : mine < TheirScore ? Ui.Red : Ui.Amber;
            card.Add(Ui.Box("row vs-over-head", VersusHud.Face(this, "vs-over-avatar"), head));
            card.Add(Ui.Box("row vs-over-score", Ui.Num(VersusMath.Fmt(mine), "num"), Ui.Num(VersusMath.Fmt(TheirScore), "num-20 vs-over-theirs")).Margin(8));
            VisualElement cells = Cells(TheirName, TheirMarks, "You", Marks);
            if (cells != null) card.Add(cells.Margin(12));
            string id = Id;
            card.Add(Ui.Secondary("See the match", () => app.Push(new VersusResultsScreen(app, id))).Margin(12));
            // The last word: ten seconds to camera, which closes the other Player's cut of the match.
            if (VersusFilm.CanFilm(app.Profile))
            {
                VisualElement reply = null;
                string name = TheirName;
                reply = Ui.Secondary("Record a reply", () => app.Push(new VersusClipScreen(app, id, true, name, sent => { if (sent) { reply.SetEnabled(false); app.Toast("Reply sent to " + name + "."); } })));
                card.Add(reply.Margin(8));
            }
            return card;
        }

        /// <summary>Putt by putt, a row each: a cell filled for a putt that scored. Null with no marks on either side.</summary>
        public static VisualElement Cells(string theirName, List<double> theirs, string myName, List<double> mine, int upTo = int.MaxValue)
        {
            int n = Mathf.Max(theirs != null ? theirs.Count : 0, mine != null ? mine.Count : 0);
            if (n == 0) return null;
            VisualElement Row(string name, List<double> marks, bool me)
            {
                VisualElement row = Ui.Box("vs-cells", Ui.Caps(name, me ? "caps vs-cells-name vs-cells-me" : "caps vs-cells-name"));
                for (int i = 0; i < n; i++)
                {
                    bool played = marks != null && i < marks.Count && i < upTo;
                    bool scored = played && marks[i] > (i > 0 ? marks[i - 1] : 0);
                    row.Add(Ui.Box(scored ? "vs-cell vs-cell-on" : played ? "vs-cell" : "vs-cell vs-cell-none"));
                }
                return row;
            }
            return Ui.Box("", Row(theirName, theirs, false), Row(myName, mine, true));
        }
    }

    /// <summary>
    /// The score bug over a Versus game (docs/design-guidelines.md, Score bug): both Players and the putt in one solid
    /// strip, and under it one line for what the other Player did with the putt now being played.
    /// </summary>
    public sealed class VersusHud
    {
        public readonly VisualElement Root;
        /// <summary>The bug of the Versus game now being played when that game has a panel of its own (a rule game, a
        /// round): the panel puts it where its own score bug goes, in place of it, so the game has one bug and not two.
        /// Null for an arcade game (the bug floats in the logo's place there) and when no Versus game is on.</summary>
        public static VersusHud Docked;
        /// <summary>The game's own words for how far through it is ("PUTT 3 OF 9"), when it has them.</summary>
        public Func<string> Progress;
        readonly VisualElement _host;
        readonly VersusTurn _turn;
        readonly Label _theirs, _mine, _putt, _line, _gap;
        readonly App _app;
        VersusClipCard _clip;
        int _clipFor = -1;      // the putt (0 based) whose clip has been shown or is waiting
        float _clipAt;          // when to show it: a moment after the last putt, so the game's own result is seen first

        /// <param name="host">Docked in a panel: the panel's root, which the clip card goes over. Null: floating.</param>
        public VersusHud(App app, VersusTurn turn, VisualElement host = null)
        {
            _host = host;
            _turn = turn;
            _app = app;
            _theirs = Ui.Num(turn.Answering ? "0" : "–", "num-20 vs-bug-num");
            _mine = Ui.Num("0", "num-20 vs-bug-num");
            _putt = Ui.Caps("Putt 1", "caps vs-bug-putt");
            _line = Ui.Caps("", "caps vs-bug-line");
            _gap = Ui.Caps("", "caps vs-bug-gap");
            VisualElement bug = Ui.Box("vs-bug",
                Ui.Box("vs-bug-side", Ui.Box("row vs-bug-who", Face(turn, "vs-bug-avatar"), Ui.Caps(turn.TheirName, "caps vs-bug-name")), _theirs),
                Ui.Box("vs-bug-mid", _putt),
                Ui.Box("vs-bug-side vs-bug-right", Ui.Caps("You", "caps vs-bug-name"), _mine));
            Root = Ui.Box("vs-hud", bug, Ui.Box("vs-bug-under", Ui.Text("/", "vs-bug-slash ital", Ui.Bold), _line, _gap));
            Root.pickingMode = PickingMode.Ignore;
            foreach (VisualElement e in Root.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
            // Clear of the notch, in the place of the game's logo and name: top left, beside the pause button.
            if (host != null) Root.AddToClassList("vs-hud-docked");
            else Root.RegisterCallback<GeometryChangedEvent>(_ => Place(app));
            Root.schedule.Execute(Show).Every(300);
            // A panel takes its bug out and puts it back each time it redraws: only a floating bug going is the game going.
            if (host == null) Root.RegisterCallback<DetachFromPanelEvent>(_ => { PuttrArcade.Hud.AppTopPx = 0f; Dispose(); });
            Show();
        }

        public void Dispose() { if (_clip != null) { _clip.Dispose(); _clip = null; } }

        /// <summary>The other Player's avatar at a small size (the score bug, the clip card): their photo, else their letter.</summary>
        public static VisualElement Face(VersusTurn turn, string classes)
        {
            VisualElement face = Ui.Avatar(turn.TheirName, turn.TheirPhoto);
            foreach (string c in classes.Split(' ')) face.AddToClassList(c);
            return face;
        }

        // Before each putt of the answer, the other Player's own: once, a moment after the putt before it.
        void Clip(int taken)
        {
            VisualElement over = _host ?? Root.parent;
            if (!_turn.Answering || over == null) return;
            if (_clip == null) _clip = new VersusClipCard(_app, _turn, over) { PictureEnd = _host != null ? 0.5f : 0.74f };
            _clip.Tick();
            if (taken != _clipFor)
            {
                _clipFor = taken;
                _clipAt = Time.realtimeSinceStartup + (taken == 0 ? 1.5f : 3.5f);
                if (_clip.Up) _clip.Hide();   // this Player has putted: the clip is over
                return;
            }
            if (_clipAt > 0f && Time.realtimeSinceStartup >= _clipAt)
            {
                // After the distance and tee have been called (Matt, 2026-11-30), not over them: a few seconds at most.
                if (GameVoice.Speaking && Time.realtimeSinceStartup < _clipAt + 4f) return;
                _clipAt = 0f;
                if (taken < _turn.TheirPutts.Count) _clip.Show(taken);
            }
        }

        void Place(App app)
        {
            Root.style.top = app.SafeInsets().w + 6;
            Root.EnableInClassList("vs-hud-wide", Screen.width > Screen.height);
            // The arcade's own interface keeps clear of the bug (On Fire's tee chip goes under it).
            float high = Root.panel != null ? Root.panel.visualTree.layout.height : 0f;
            PuttrArcade.Hud.AppTopPx = high > 0f ? Root.worldBound.yMax * Screen.height / high : 0f;
        }

        void Show()
        {
            _turn.Sample();
            int taken = Mathf.Max(0, _turn.Taken());
            double mine = _turn.Score();
            Clip(taken);
            _mine.text = VersusMath.Fmt(mine);
            string progress = Progress != null ? Progress() : null;
            _putt.text = string.IsNullOrEmpty(progress) ? "PUTT " + (taken + 1) : progress.ToUpperInvariant();
            if (!_turn.Answering)
            {
                _line.text = (_turn.TheirName + " plays these putts next").ToUpperInvariant();
                _gap.text = "";
                return;
            }
            // The putt now up: what the other Player did with it, and their score with it counted.
            int length = _turn.TheirLength;
            bool ranOut = length > 0 && taken >= length;
            _theirs.text = _turn.TheirMarks.Count == 0 ? "–" : VersusMath.Fmt(_turn.TheirsAfter(taken + 1));
            object theirPutt = taken < _turn.TheirPutts.Count ? _turn.TheirPutts[taken] : null;
            _line.text = (ranOut ? _turn.TheirName + " finished on " + VersusMath.Fmt(_turn.TheirScore)
                : theirPutt != null ? _turn.TheirName + "   ·   " + VersusTurn.PuttLine(theirPutt) : _turn.TheirName + " played first").ToUpperInvariant();
            // The gap is counted after the same number of putts each, so it is fair at every putt.
            bool known = _turn.TheirMarks.Count > 0 && taken > 0;
            double theirs = ranOut ? _turn.TheirScore : _turn.TheirsAfter(taken);
            _gap.text = known ? VersusTurn.Gap(mine, theirs).ToUpperInvariant() : "";
            _gap.style.color = !known || mine == theirs ? Ui.Faint : mine > theirs ? Ui.Bright : Ui.Amber;
            // While the other Player's putt is on the screen (their film, their ball on the mat) it is their turn: the
            // bug goes to their colour and says whose putt this is and that this Player's is next (Matt, 2026-11-30: it
            // was not clear the putt being shown was the other Player's, or that it was not yet time to putt).
            bool their = _clip != null && _clip.Their;
            Root.EnableInClassList("vs-hud-theirs", their);
            if (their)
            {
                _line.text = (_turn.TheirName + "'s putt " + (_clip.Showing + 1)).ToUpperInvariant();
                _gap.text = "YOUR PUTT IS NEXT";
                _gap.style.color = Ui.Soft;
            }
        }
    }

    /// <summary>
    /// The matchup: what the answering Player sees before they play. Who called them out, the game, the time left,
    /// the series between the two, and nothing of the score they are up against.
    /// </summary>
    public sealed class VersusMatchScreen : AppScreen
    {
        readonly App _app;
        readonly object _row;
        readonly VisualElement _series = new VisualElement();

        public VersusMatchScreen(App app, object row)
        {
            _app = app;
            _row = row;
            string name = J.Str(row, "opponentName", J.Str(row, "challengerName", "A Player")), left = VersusMath.Left(row);
            object game = J.Get(row, "game");
            string title = J.Str(row, "gameTitle", J.Str(game, "title", "a game"));
            int putts = J.Int(game, "putts");
            Root = Page.Make(app, "Versus", out VisualElement body);

            VisualElement card = Ui.Box("card vs-match");
            card.Add(Ui.Box("row vs-match-who", Ui.Avatar(name, J.Str(row, "opponentPhoto", J.Str(row, "challengerPhoto")), true), Ui.Box("vs-words",
                Ui.Caps(left.Length > 0 ? left : "Versus", left.Length > 0 ? "caps vs-amber" : "caps caps-green"),
                Ui.Title(VersusTurn.Short(name) + " called you out", "title-20 wrap"))));
            card.Add(Ui.Caps(title + (putts > 0 ? "   ·   " + putts + " putts" : "") + "   ·   same putts for both", "caps").Margin(12));
            if (J.Str(row, "message").Length > 0) card.Add(Ui.Text("“" + J.Str(row, "message") + "”", "body wrap", Ui.Medium).Margin(12));
            body.Add(Ui.Box("pad", card));
            body.Add(_series);
            body.Add(Ui.Box("pad", Ui.Text(VersusTurn.Short(name) + "'s score is sealed. You find out one putt at a time as you play.", "body-2 wrap", Ui.Medium)).Margin(12));
            Page.Foot(app, body,
                Ui.Button("Play the match", () => Club.Require(app, "Versus", () => { app.Pop(); VersusMath.Play(app, row); })),
                Ui.Secondary("Not now", app.Pop));
            App.Run(Api.Get("/versus/inbox", Series, _ => { }));
            // The call-out, when the challenger filmed one: in a window at the top of the card, its name on the bar under it.
            App.Run(Api.Get("/versus/" + J.Str(row, "id"), detail =>
            {
                string url = J.Str(J.Get(detail, "versus") ?? detail, "introVideo");
                if (!url.StartsWith("http")) return;
                card.Insert(0, VersusTapeBox.Make(app, Root, J.Str(row, "id"), url, "Call-out", "intro", true));
            }, _ => { }));
        }

        // The series: finished matches between the two, from this Player's side.
        void Series(object inbox)
        {
            string them = J.Str(_row, "opponentId", J.Str(_row, "challengerId"));
            var rows = new List<object>(J.List(J.Get(inbox, "sent")));
            rows.AddRange(J.List(J.Get(inbox, "received")));
            VersusMath.Record(rows, them, Auth.Uid, out int won, out int lost, out int tied);
            if (won + lost + tied == 0) return;
            _series.Clear();
            _series.Add(Ui.Section("The series"));
            _series.Add(Ui.Box("pad", Ui.StatStrip((won.ToString(), "You"), (lost.ToString(), VersusTurn.Short(J.Str(_row, "opponentName", "Them"))), (tied.ToString(), "Tied"))));
        }
    }
}
