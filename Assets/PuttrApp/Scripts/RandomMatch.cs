// Random opponent (docs/random-opponent): a Player plays another Player's saved round. Nobody waits on anybody.
//
//   RandomHomeScreen    Play > Online > Random: rounds of yours that were beaten (Play back), then the games
//   RandomMatchScreen   the matchup: whose round, when they played it, Play / New opponent
//   RandomMatch         the turn (a VersusTurn with Random set), what goes to the API, the game over block
//
// The game itself is a Versus answer without the film (GameBridge.PlayRandom): the round's seed deals the same
// putts, its level and options are the game's, the score bug counts the other Player up putt by putt and their
// ball rolls in blue on this Player's mat. Every round a Player plays alone is kept for the draw (GameBridge.Keep).
//
// API (puttr-api src/random.js): GET /random/home, GET /random/draw/:gameId?skip=, GET /random/round/:id,
// POST /random/match, POST /random/round, POST /random/setting. Free for every Player; not for a Kid profile.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace PuttrApp
{
    public static class RandomMatch
    {
        /// <summary>A random match's turn id starts with this (a Versus match's is its row's number).</summary>
        public const string IdPrefix = "random-";

        /// <summary>Not for a Kid profile (the API refuses it too), and not on a host's screen.</summary>
        public static bool Offered(App app) => !Kid.IsKid(app.Profile) && !HostMode.On;

        /// <summary>The games a saved round can be played against: the ones Versus offers, which end in a score a
        /// Player makes alone with the higher score winning (Matt, 2026-12-02: "all games that have a score", not
        /// the ones played against each other, like Cricket or match play).</summary>
        public static bool Eligible(object game) => VersusMath.Eligible(game);

        public static void Open(App app, object game) => app.Push(new RandomMatchScreen(app, game));

        /// <summary>A play back, from a push or the Home card: the game is found by its id, then the round is opened.</summary>
        public static void OpenBack(App app, string gameId, int roundId, object from = null)
        {
            App.Run(Api.Kept("/games/ALL", data =>
            {
                var all = new List<object>(J.List(data));
                all.AddRange(ArcadeExtras.All);
                object game = all.Find(g => J.Str(g, "id") == gameId);
                if (game == null || !GameBridge.Playable(game)) { app.Toast("That game is not in this build yet."); return; }
                app.Push(new RandomMatchScreen(app, game, roundId, from));
            }, _ => app.Toast("Could not load the game. Check your connection.")));
        }

        /// <summary>The turn played against a drawn round ({round, opponent, putts} from the API).</summary>
        public static VersusTurn Turn(object game, object draw)
        {
            object round = J.Get(draw, "round"), them = J.Get(draw, "opponent"), tape = VersusTurn.Tape(round, "tape");
            int roundId = J.Int(round, "id"), theirGame = J.Int(round, "userGameId");
            var turn = new VersusTurn
            {
                Id = IdPrefix + (roundId > 0 ? roundId.ToString() : "g" + theirGame), Random = true, Answering = true, RoundId = roundId, TheirGameId = theirGame,
                TheirId = J.Str(them, "userId"), Game = game, Seed = J.Int(round, "seed"),
                TheirName = VersusTurn.Short(J.Str(them, "displayName")), TheirPhoto = J.Str(them, "photoURL"), GameTitle = J.Str(game, "title"),
                TheirScore = J.Num(round, "score"), TheirMarks = VersusTurn.MarksOf(tape), TheirPutts = new List<object>(J.List(J.Get(draw, "putts"))),
            };
            if (J.Get(tape, "level") != null) turn.Level = J.Int(tape, "level");
            if (J.Get(tape, "feet") != null) turn.Feet = J.Int(tape, "feet");
            turn.Options = J.Get(tape, "options");
            if (turn.Seed == 0) turn.Script = ScriptOf(draw);
            return turn;
        }

        /// <summary>The putts of a round with no seed ({deal: [{distance, tee}]} from the API), or null when any of them
        /// is not a putt the game could call (a distance or tee out of range): then nothing is scripted.</summary>
        public static List<TournamentMath.Dealt> ScriptOf(object draw)
        {
            var script = new List<TournamentMath.Dealt>();
            foreach (object p in J.List(J.Get(draw, "deal")))
            {
                int feet = J.Int(p, "distance"), tee = J.Int(p, "tee");
                if (feet < 1 || feet > 14 || tee < 1 || tee > 3) return null;
                script.Add(new TournamentMath.Dealt { Feet = feet, Tee = tee });
            }
            return script.Count > 0 ? script : null;
        }

        /// <summary>POST /random/match: this Player's saved game, its tape, and the round it was played against.</summary>
        public static Dictionary<string, object> Body(VersusTurn turn, string userGameId)
        {
            var body = new Dictionary<string, object> { { "userGameId", int.TryParse(userGameId, out int id) ? id : 0 }, { "tape", J.Write(turn.TapeOut()) } };
            if (turn.RoundId > 0) body["roundId"] = turn.RoundId; else body["theirUserGameId"] = turn.TheirGameId;
            return body;
        }

        /// <summary>"28 Nov", or "today" / "yesterday".</summary>
        public static string Day(object row, string key)
        {
            DateTime? at = ProfileMath.Date(row, key);
            if (at == null) return "";
            DateTime local = at.Value.ToLocalTime().Date, today = DateTime.Now.Date;
            return local == today ? "Today" : local == today.AddDays(-1) ? "Yesterday" : local.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The game over page's block for a random match: who won, both scores putt by putt, what next.</summary>
        public static VisualElement OverBlock(App app, VersusTurn turn, double mine, VisualElement card)
        {
            string name = turn.TheirName;
            Label head = Ui.Caps("Random opponent   ·   " + (mine > turn.TheirScore ? "you beat " + name : mine < turn.TheirScore ? name + " won" : "tied with " + name), "caps");
            head.style.color = mine > turn.TheirScore ? Ui.Bright : mine < turn.TheirScore ? Ui.Red : Ui.Amber;
            card.Add(Ui.Box("row vs-over-head", VersusHud.Face(turn, "vs-over-avatar"), head));
            card.Add(Ui.Box("row vs-over-score", Ui.Num(VersusMath.Fmt(mine), "num"), Ui.Num(VersusMath.Fmt(turn.TheirScore), "num-20 vs-over-theirs")).Margin(8));
            VisualElement cells = VersusTurn.Cells(name, turn.TheirMarks, "You", turn.Marks);
            if (cells != null) card.Add(cells.Margin(12));
            // The record against random opponents, once the API has recorded this match.
            Label record = Ui.Caps("", "caps");
            record.style.display = DisplayStyle.None;
            card.Add(record.Margin(12));
            card.schedule.Execute(() =>
            {
                object r = J.Get(turn.Result, "record");
                if (r == null) return;
                record.text = ("Against random opponents   ·   won " + J.Int(r, "won") + "   ·   lost " + J.Int(r, "lost")).ToUpperInvariant();
                record.style.display = DisplayStyle.Flex;
            }).Every(400).Until(() => J.Get(turn.Result, "record") != null && record.style.display == DisplayStyle.Flex);
            // A real match with this Player, on film, is Versus (Puttr Club); a phone or tablet only.
            object game = turn.Game;
            string them = turn.TheirId;
            if (them.Length > 0 && game != null && !Tv.On && VersusMath.Eligible(game) && !J.Flag(app.Profile, "isCoach"))
            {
                var friend = new Dictionary<string, object> { { "userId", them }, { "displayName", name }, { "photoURL", turn.TheirPhoto } };
                card.Add(Ui.Secondary("Challenge " + name + " to Versus", () => Club.Require(app, "Versus", () => app.Push(new VersusSetupScreen(app, game, them, friend)))).Margin(12));
            }
            if (them.Length > 0) card.Add(Ui.Secondary(name + "'s profile", () => ProfileScreen.Open(app, them)).Margin(8));
            return card;
        }
    }

    /// <summary>
    /// Play > Online > Random. Rounds of this Player's that another Player beat lead the page (Play back); under
    /// them the games, each a tile that opens its matchup. The tiles are the page's action: it has no main button.
    /// </summary>
    public sealed class RandomHomeScreen : AppScreen
    {
        readonly App _app;
        readonly VisualElement _body;
        object _home;
        List<object> _games;

        public RandomHomeScreen(App app)
        {
            _app = app;
            Root = Page.Make(app, "Random opponent", out _body);
            _body.Add(Page.Loading());
        }

        public override void Shown()
        {
            if (Kid.Blocked(_app, Kid.Online, _body)) return;
            App.Run(Api.Kept("/games/ALL", data => { _games = VersusMath.Games(J.List(data)); Draw(); },
                _ => { _body.Clear(); _body.Add(Page.Note("Could not load the games. Check your connection.")); }));
            // The games show without it: who is waiting to be played back, and how many Players each game has.
            App.Run(Api.Get("/random/home", data => { _home = data; Draw(); }, _ => { }));
        }

        void Draw()
        {
            if (_games == null) return;
            _body.Clear();
            List<object> back = new List<object>(J.List(J.Get(_home, "playBack")));
            if (back.Count > 0)
            {
                _body.Add(Ui.Section("Play back"));
                var rows = new List<VisualElement>();
                foreach (object each in back)
                {
                    object row = each;
                    string name = J.Str(row, "displayName", "A Player");
                    VisualElement line = Ui.Box("set-row",
                        Ui.Avatar(name, J.Str(row, "photoURL")),
                        Ui.Box("grow set-words rm-back-words", Ui.Text(name + " beat your round", "set-title", Ui.Bold),
                            Ui.Text(J.Str(row, "gameTitle", "A game") + "   ·   " + VersusMath.Fmt(J.Num(row, "theirScore")) + " to " + VersusMath.Fmt(J.Num(row, "myScore")), "set-sub", Ui.Regular)),
                        Ui.Caps("Play", "caps caps-green"));
                    line.OnTap(() => RandomMatch.OpenBack(_app, J.Str(row, "gameId"), J.Int(row, "roundId"), row));
                    rows.Add(line);
                }
                _body.Add(Ui.Box("pad", Rows.Card(rows.ToArray())));
            }
            if (_games.Count == 0) { _body.Add(Page.Note("No games to play against another Player are in this build yet.")); return; }
            // How many Players have a round to play against, a game.
            var players = new Dictionary<string, int>();
            foreach (object g in J.List(J.Get(_home, "games"))) players[J.Str(g, "gameId")] = J.Int(g, "players");
            object record = J.Get(_home, "record");
            int won = J.Int(record, "won"), lost = J.Int(record, "lost");
            _body.Add(Ui.Section("Pick a game", won + lost > 0 ? "Won " + won + "   ·   lost " + lost : null));
            VisualElement grid = Ui.Box("vs-grid");
            foreach (object each in _games)
            {
                object game = each;
                players.TryGetValue(J.Str(game, "id"), out int n);
                string line = n > 0 ? n + (n == 1 ? " Player" : " Players") : GameTags.Skill(game) + " · " + GameTags.Length(game);
                grid.Add(GameCards.Make(game, line, false, false).OnTap(() => RandomMatch.Open(_app, game)));
            }
            _body.Add(Ui.Box("pad", grid));
        }
    }

    /// <summary>
    /// The matchup with a random opponent: a short shuffle through the Players nearest in handicap, then whose
    /// round this is and when they played it, with their score still to come. Play is the page's one main button;
    /// New opponent draws again. A play back opens on the round that beat this Player's, with no shuffle.
    /// </summary>
    public sealed class RandomMatchScreen : AppScreen
    {
        readonly App _app;
        readonly object _game, _from;
        readonly int _roundId;
        readonly VisualElement _body, _main = new VisualElement();
        readonly List<string> _skipped = new List<string>();
        object _draw;
        bool _loading, _none, _failed, _spinning, _starting;
        object _face;
        int _run;

        /// <param name="roundId">A play back: this round and no other. 0: draw one.</param>
        /// <param name="from">The Play back row it was opened from ({theirScore, myScore}), for the page's words.</param>
        public RandomMatchScreen(App app, object game, int roundId = 0, object from = null)
        {
            _app = app; _game = game; _roundId = roundId; _from = from;
            Root = Page.Make(app, J.Str(game, "title", "Random opponent"), out _body);
            if (Kid.Blocked(app, Kid.Online, _body)) return;
            _body.Add(_main);
            Load();
        }

        void Load()
        {
            int run = ++_run;
            _loading = true; _none = _failed = false; _draw = null;
            Draw();
            string path = _roundId > 0 ? "/random/round/" + _roundId : "/random/draw/" + J.Str(_game, "id") + (_skipped.Count > 0 ? "?skip=" + string.Join(",", _skipped) : "");
            App.Run(Api.Get(path, data =>
            {
                if (run != _run) return;
                _loading = false;
                _draw = data;
                if (J.Get(data, "round") == null) { _draw = null; _none = true; Draw(); return; }
                List<object> faces = new List<object>(J.List(J.Get(data, "faces")));
                if (_roundId == 0 && faces.Count > 1) App.Run(Shuffle(faces, run)); else Draw();
            }, why =>
            {
                if (run != _run) return;
                _loading = false;
                // Nobody has a round of this game yet (404 {error: "none"}); anything else is the connection.
                if (J.Str(Api.LastFailure, "error") == "none" || why == "http_404") _none = true; else _failed = true;
                Draw();
            }));
        }

        // The legacy app's slot machine: a face every 30 ms, slowing by a fifth each time, landing on the pick.
        IEnumerator Shuffle(List<object> faces, int run)
        {
            _spinning = true;
            float wait = 0.03f;
            int at = UnityEngine.Random.Range(0, faces.Count);
            while (wait < 0.4f && run == _run && Root.panel != null)
            {
                _face = faces[at++ % faces.Count];
                Draw();
                yield return new WaitForSecondsRealtime(wait);
                wait *= 1.2f;
            }
            _spinning = false;
            if (run == _run) Draw();
        }

        void Draw()
        {
            _main.Clear();
            string title = J.Str(_game, "title", "this game");
            if (_failed)
            {
                _main.Add(Page.Note("Could not find an opponent. Check your connection."));
                Page.Foot(_app, _body, Ui.Button("Try again", Load));
                return;
            }
            if (_none)
            {
                // A play back whose round has gone (the Player turned random opponents off), or a game nobody has played.
                _main.Add(Ui.Box("pad", Ui.Box("card center-box", Ui.Title(_roundId > 0 ? "That round has gone" : "No rounds to play yet", "title-20 center wrap"),
                    Ui.Text(_roundId > 0 ? "It is no longer there to play against. Draw another opponent instead."
                        : "Nobody has a round of " + title + " to play against yet. Play it now, and your round is here for the next Player.", "body-2 center wrap", Ui.Regular).Margin(8))));
                if (_roundId > 0) Page.Foot(_app, _body, Ui.Button("Find an opponent", () => { _app.Pop(); RandomMatch.Open(_app, _game); }));
                else Page.Foot(_app, _body, Ui.Button("Play " + title, () => { _app.Pop(); _app.Games.Open(_game); }), Ui.Secondary("Pick another game", _app.Pop));
                return;
            }

            // Still finding one: the matchup is up at once, the opponent's slot turning the Puttr mark (Matt, 2026-12-03:
            // load inline, not a spinner over an empty page). Play waits for the round.
            bool finding = _loading && !_spinning;
            object round = J.Get(_draw, "round"), them = _spinning ? _face : J.Get(_draw, "opponent");
            string name = finding ? "Finding an opponent" : J.Str(them, "displayName", "A Player"), first = VersusTurn.Short(name);
            // The same putts for both: the round's seed, or its own putts dealt again in a game that can be told them.
            bool back = _roundId > 0, seeded = J.Int(round, "seed") != 0, scripted = !seeded && RandomMatch.ScriptOf(_draw) != null && RuleCatalog.Make(_game) != null;
            object tape = VersusTurn.Tape(round, "tape");
            bool marks = J.List(J.Get(tape, "marks")).Count > 0;

            VisualElement Side(string who, VisualElement face, string under) => Ui.Box("rm-who", face, Ui.Text(who, "body center wrap", Ui.Bold).Margin(8), Ui.Caps(under, "caps center rm-under").Margin(4));
            string theirs = finding || _spinning ? "" : Under(J.Str(them, "homeTown"), J.Str(them, "handicap"));
            VisualElement theirFace = finding ? Finding() : Ui.Avatar(name, J.Str(them, "photoURL"), true);
            VisualElement card = Ui.Box("card rm-card",
                Ui.Box("rm-vs", Side("You", Ui.Avatar("You", J.Str(_app.Profile, "photoURL"), true), Under("", J.Str(_app.Profile, "handicap"))), Ui.Title("vs", "title-20 rm-mid"), Side(name, theirFace, theirs)));
            if (finding)
            {
                _main.Add(Ui.Box("pad", card));
                Buttons(false);
                return;
            }
            if (!_spinning)
            {
                int putts = J.Int(_game, "putts");
                object series = J.Get(_draw, "series");
                int won = J.Int(series, "won"), lost = J.Int(series, "lost");
                string day = RandomMatch.Day(round, "playedAt");
                var cells = new List<(string, string)>();
                if (won + lost > 0) cells.Add((won + " – " + lost, "Series")); else if (putts > 0) cells.Add((putts.ToString(), "Putts"));
                if (day.Length > 0) cells.Add((day, "Played"));
                // A play back knows the score to beat (the push said it); a drawn round's score stays hidden till the end.
                if (back) cells.Add((VersusMath.Fmt(J.Num(round, "score")), "To beat"));
                card.Add(Ui.StatStrip(cells.ToArray()).Margin(16));
            }
            _main.Add(Ui.Box("pad", card));
            if (_spinning) { Buttons(false); return; }

            string words = back
                ? first + " beat your round" + (_from != null ? ", " + VersusMath.Fmt(J.Num(_from, "theirScore")) + " to " + VersusMath.Fmt(J.Num(_from, "myScore")) : "") + ". Play the round " + first + " played and take it back."
                : seeded ? "You play " + first + "'s round putt for putt: the same distances and tees, in the same order. " + first + "'s putt shows in blue before each of yours."
                : scripted ? "You play " + first + "'s round putt for putt: the same distances and tees, in the same order."
                : "You play against the round " + first + " played. Your putts are dealt fresh, and " + first + "'s score " + (marks ? "counts up beside yours as you play." : "shows when you finish.");
            _main.Add(Ui.Box("pad", Ui.Text(words, "body-2 wrap", Ui.Medium)).Margin(12));

            Buttons(!_starting);
            // -app2RandomPlay: press Play once the round is drawn (for checking the start from a script).
            if (!_devPlayed && Array.IndexOf(Environment.GetCommandLineArgs(), "-app2RandomPlay") >= 0) { _devPlayed = true; Root.schedule.Execute(Play).StartingIn(800); }
        }
        static bool _devPlayed;

        // The same buttons from the moment the page opens, so the foot never jumps; they wait for the round.
        void Buttons(bool ready)
        {
            bool back = _roundId > 0;
            VisualElement play = Ui.Button(_starting ? "Starting…" : back ? "Play back" : "Play", Play);
            play.SetEnabled(ready);
            if (back) { Page.Foot(_app, _body, play); return; }
            VisualElement another = Ui.Secondary("New opponent", Another);
            another.SetEnabled(ready);
            Page.Foot(_app, _body, play, another);
        }

        /// <summary>The opponent's slot while the draw is on its way: an empty avatar with the Puttr mark turning in it.</summary>
        static VisualElement Finding()
        {
            VisualElement slot = Ui.Box("avatar avatar-big rm-finding");
            slot.style.backgroundColor = Ui.Surface2;
            Image mark = Spinner.Mark(28f, Spinner.Tint);
            slot.Add(mark);
            float started = Time.realtimeSinceStartup;
            slot.schedule.Execute(() => mark.style.rotate = new Rotate((Time.realtimeSinceStartup - started) * 300f % 360f)).Every(16);
            return slot;
        }

        static string Under(string town, string handicap)
        {
            if (handicap.StartsWith("-")) handicap = "+" + handicap.Substring(1);
            string hcp = handicap.Length > 0 ? handicap + " HCP" : "";
            return town.Length > 0 && hcp.Length > 0 ? town + "   ·   " + hcp : town.Length > 0 ? town : hcp;
        }

        void Another()
        {
            string them = J.Str(J.Get(_draw, "opponent"), "userId");
            if (them.Length > 0 && !_skipped.Contains(them)) _skipped.Add(them);
            Load();
        }

        void Play()
        {
            if (_draw == null || _starting) return;
            if (!ConnectGate.Clear(_app)) return;   // no Puttr, no game: said here, with the matchup still up
            VersusTurn turn = RandomMatch.Turn(_game, _draw);
            // The matchup stays up, saying it is starting, until the game is built and fades in over it (Matt,
            // 2026-12-03: it used to go at once and leave the list of games on show). It leaves the stack now, so
            // the game ends on the page under it.
            _starting = true;
            Draw();
            if (_app.Games.PlayRandom(_game, turn)) _app.Forget(this);
            else { _starting = false; Draw(); }
        }
    }

    /// <summary>Home's Play back strip: rounds of this Player's that another Player beat, each a card that opens the
    /// round that beat it. Nothing when there are none.</summary>
    public static class RandomCard
    {
        public static void Fill(App app, VisualElement slot)
        {
            if (!RandomMatch.Offered(app)) { slot.Clear(); return; }
            App.Run(Api.Get("/random/home", data =>
            {
                slot.Clear();
                List<object> rows = new List<object>(J.List(J.Get(data, "playBack")));
                if (rows.Count == 0) return;
                slot.Add(Ui.Section("Play back"));
                ScrollView strip = Ui.Scroll(true);
                for (int i = 0; i < rows.Count; i++)
                {
                    object r = rows[i];
                    string name = J.Str(r, "displayName", "A Player");
                    VisualElement card = Ui.Box("card versus-card", Ui.Box("row", Ui.Avatar(name, J.Str(r, "photoURL")), Ui.Box("vs-words", Ui.Text(name, "vs-name", Ui.Bold),
                        Ui.Text(J.Str(r, "gameTitle") + "   ·   " + VersusMath.Fmt(J.Num(r, "theirScore")) + " to " + VersusMath.Fmt(J.Num(r, "myScore")), "muted", Ui.Regular))),
                        Ui.Caps("Beat your round   ·   play back", "caps caps-green").Margin(12));
                    card.OnTap(() => RandomMatch.OpenBack(app, J.Str(r, "gameId"), J.Int(r, "roundId"), r));
                    if (i == 0) card.style.marginLeft = 16;
                    strip.Add(card);
                }
                slot.Add(strip);
            }, _ => { }));
        }
    }
}
