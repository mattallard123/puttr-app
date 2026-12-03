// Plays a Puttr Arcade game from the app and saves it to the Player's account (RoundSaver), as the Puttr app does.
// Under -app2HoldPlay (development) nothing is written (Api.Held), and the messages here say so.
//
// The arcade is built the first time a game is played and kept, switched off, between games.
// It listens to the app's one Puttr connection (Green.Console).
using System.Collections.Generic;
using Puttr;
using PuttrArcade;
using UnityEngine;

namespace PuttrApp
{
    public sealed class GameBridge
    {
        readonly App _app;
        GameObject _arcadeObject;
        Arcade _arcade;
        RoundSaver _saver;
        bool _playing;
        /// <summary>-app2AutoPutt: a keyboard-style test putt into the game being played (never saved).</summary>
        public void TestPutt() { if (_arcade != null && _playing) RoundSaver.AsTest(_arcade.TestPutt); }
        string _playingName;
        /// <summary>The score of the round that just finished, until the Player is back in the app.</summary>
        int? _finishedScore;

        public GameBridge(App app)
        {
            _app = app;
            Arcade.AppJudge = Judge;
            Arcade.AppGameStarted += OnStarted;
            Arcade.AppPutt += OnPutt;
            Arcade.AppGameEnded += OnEnded;
            Arcade.AppExit += OnExit;
            Arcade.AppExitWarning = ExitWarning;
            // A Versus match: the other Player's putt rolled on this Player's own mat, in the game's own picture, when
            // the game shows the mat (VersusClipCard asks first, and falls back to its own top-down path when not).
            VersusClipCard.SceneShows = () => _playing && _arcade != null && _arcade.CanGhost;
            VersusClipCard.ToScene = putt =>
            {
                if (!_playing || _arcade == null) return false;
                List<BallPoint> path = PuttrAnalysis.ParsePath(J.Str(putt, "ballPath"));
                if (path == null || !PuttrAnalysis.TryParseHole(J.Str(putt, "holeBounds"), out Hole hole)) return false;
                return _arcade.Ghost(path, hole, J.Int(putt, "made") == 1, Ui.Blue);
            };
            // An arcade game the app ends on its own game over page (the same test as LeaveArcadeAfter): no end card first.
            Arcade.AppOwnsGameOver = () => !HostMode.On && _playing && _rule == null && _round == null && _practice == null && _live == null;
            Arcade.AppExitConfirmed = () => _postOnExit = true;
            // Start over (the pause card): a game played as itself goes back to its first putt (OnStarted, RestartRule).
            // A round, a practice session, a live match and a Versus turn are not the arcade's to start again.
            Arcade.AppCanStartOver = () => _round == null && _practice == null && _live == null && _versusNow == null;
            // The games' announcer (On Fire's calls, every game's distance and tee) speaks through the app's commentary,
            // which fetches the Puttr app's recordings and minds the Commentary switch.
            GameAudio.Speaker = GameVoice.Say;
            GameAudio.Commentary = () => GameVoice.On;
            GameAudio.SetCommentary = on => GameVoice.On = on;
            // League Night plays the week's game through these (LeagueRound.Play).
            LeagueRound.PlayRules = PlayRuleRound;
            LeagueRound.PlayList = (round, channelType) => StartRound(round, "League Night", channelType);
        }

        /// <summary>
        /// The streak games, retired from this build (Matt, 2026-11-16): On Fire's Distance option plays them.
        /// A fixed distance saves as the old game for that distance, so its board and history carry on.
        /// Ladder and Up & Back (a distance that climbs) are retired with them.
        /// </summary>
        public static readonly Dictionary<int, int> StreakGameByFeet = new Dictionary<int, int>
        {
            { 3, 73 }, { 4, 74 }, { 5, 75 }, { 6, 76 }, { 7, 78 }, { 8, 79 }, { 9, 80 }, { 10, 81 }, { 11, 82 },
        };

        /// <summary>A catalog game this build no longer offers: the Puttr streak and standard games (Straight Up, Three to
        /// Five...), which stay in the legacy app (Matt, 2026-11-17). Custom streak and standard games still play.</summary>
        public static bool Retired(object game)
        {
            string type = J.Str(game, "gameType").ToUpperInvariant();
            return (type == "STREAK" || type == "STANDARD") && J.Int(game, "creatorId") == 0 && J.Str(game, "userId").Length == 0;
        }

        /// <summary>The arcade game that plays an API game, or null if it has not been brought over.</summary>
        public static string ArcadeNameFor(object game)
        {
            string type = J.Str(game, "gameType").ToUpperInvariant();
            foreach (KeyValuePair<string, string> a in ArcadeGames) if (a.Value == type) return a.Key;
            return type == "ONFIRE" ? "On Fire" : null;
        }

        /// <summary>True for a game this build can play: an arcade game, one of the app's own screens, or a putt-list game on the 3D ramp.</summary>
        public static bool Playable(object game) => ArcadeNameFor(game) != null || J.Str(game, "gameType").ToUpperInvariant() == FreePuttScreen.GameType || RuleFor(game) != null || RuleCatalog.Has(game);

        /// <summary>A game the lists offer to play: not retired, and one this build can play. Home's "Jump back in"
        /// uses it, so a game last played in the legacy app that has not been brought over gets no tile.</summary>
        public static bool Offered(object game) => !Retired(game) && Playable(game);

        /// <summary>
        /// A catalog game that is a fixed list of putts scored putt by putt plays on the 3D ramp as a round:
        /// STANDARD scores a make's distance (games/Standard.js), CENTERCUT its distance less the share off line.
        /// </summary>
        public static RoundRule? RuleFor(object game)
        {
            string type = J.Str(game, "gameType").ToUpperInvariant();
            if (TournamentMath.Putts(game).Count == 0) return null;
            if (type == "STANDARD") return RoundRule.Feet;
            if (type == "CENTERCUT") return RoundRule.CenterCut;
            if (type == "STREAK") return RoundRule.Make; // until the first miss (PlayCatalog sets StopOnMiss)
            return null;
        }

        // A Versus turn waiting for its game to start (PlayVersus), and the one being played now.
        string _versusNext, _versusNow;
        bool _versusOpening;
        VersusTurn _versusTurn;
        PuttrArcade.GameMode _versusGame;

        /// <summary>The Versus turn about to be played, for the game page (its level is the first round's), or null.</summary>
        public VersusTurn Versus => _versusNext != null ? _versusTurn : null;

        // A Versus turn that was set up and never started: its shared deal and its level go with it.
        void DropVersus()
        {
            _versusNext = null;
            _versusTurn = null;
            PuttrArcade.Arcade.DealDice = null;
            GameLevels.Forced = -1;
        }

        /// <summary>A Versus turn is about to be played: the game page keeps it to one Player.</summary>
        public bool VersusPending => _versusNext != null;

        /// <summary>
        /// A Versus turn: the game opens as it does from the Play tab (its own page, then the game), played alone, and
        /// when its score is saved the turn is sent (POST /versus/:id/complete). A putt-list catalogue game still goes
        /// as a round, which sends its own turn.
        /// </summary>
        public void PlayVersus(object game, VersusTurn turn)
        {
            string versusId = turn.Id;
            DropVersus();
            _versusTurn = turn;
            if (RuleFor(game) != null) { PlayCatalog(game, versusId); return; }   // a fixed list of putts: the same for both already
            _versusNext = versusId;
            // The match's deal: both Players' games draw every random distance and tee from the same seed. The answer
            // is also held to the first round's level, and to its distance in On Fire.
            if (turn.Seed != 0) PuttrArcade.Arcade.DealDice = new System.Random(turn.Seed);
            if (turn.Answering) GameLevels.Forced = turn.Level;
            if (turn.Answering && turn.Feet >= 0) PuttrArcade.OnFireMode.FixedFeet = turn.Feet;
            _versusOpening = true;
            try { if (!Open(game)) { DropVersus(); _app.Toast("That game is not in this build yet."); } }
            finally { _versusOpening = false; }
        }

        /// <summary>A Versus turn straight into its game, past the game page (-app2Open versus:TYPE).</summary>
        public void PlayVersusNow(object game, RuleGame rules, VersusTurn turn)
        {
            DropVersus();
            _versusTurn = turn;
            _versusNext = turn.Id;
            if (turn.Seed != 0) PuttrArcade.Arcade.DealDice = new System.Random(turn.Seed);
            if (turn.Answering) GameLevels.Forced = turn.Level;
            if (rules != null) PlayRule(game, rules); else PlayWith(J.Str(game, "title"), new List<string> { "You" });
        }

        /// <summary>
        /// A random opponent's round (RandomMatch.cs): the game starts straight from the matchup page, on the round's
        /// own deal, level and options, and when its score is saved the match is recorded (POST /random/match).
        /// </summary>
        /// <returns>True when the game is starting; false when it could not (no Puttr, not in this build).</returns>
        public bool PlayRandom(object game, VersusTurn turn)
        {
            DropVersus();
            _versusTurn = turn;
            if (RuleFor(game) != null) { PlayCatalog(game, turn.Id); return _playing || _round != null; }   // a fixed list of putts: the same for both already
            if (!ConnectGate.Clear(_app)) { DropVersus(); return false; }
            _versusNext = turn.Id;
            if (turn.Seed != 0) PuttrArcade.Arcade.DealDice = new System.Random(turn.Seed);
            GameLevels.Forced = turn.Level;
            string arcade = ArcadeNameFor(game);
            if (arcade != null && turn.Feet >= 0) PuttrArcade.OnFireMode.FixedFeet = turn.Feet;
            RuleGame rules = arcade == null ? RuleCatalog.Make(game) : null;
            string me = PlayerPicker.Short(_app.Profile);
            if (arcade != null && WithPlayers.ContainsKey(arcade)) { Arcade.EmbeddedPuttr = false; Arcade.EmbeddedFirst = 0; PlayWith(arcade, new List<string> { me }, title: J.Str(game, "title")); }
            else if (arcade != null) { _title = J.Str(game, "title"); Play(arcade); }
            else if (rules != null) { rules.Names = new List<string> { me }; rules.UserIds = null; rules.First = 0; rules.Bot = -1; PlayRule(game, rules); }
            if (!_playing && _rule == null) { DropVersus(); if (arcade == null && rules == null) _app.Toast("That game is not in this build yet."); return false; }
            return true;
        }

        // A round played alone is kept for the draw: it is dealt from a seed of its own, and its tape (the seed, the
        // level, the running score) goes to the API when it is saved, so another Player can play the same putts.
        // Not for a Kid profile, a host's screen, or made-up putts.
        VersusTurn Keep()
        {
            if (_versusNext != null || _round != null || _live != null || _practice != null) return null;
            if (HostMode.On || Fixtures.On || Kid.IsKid(_app.Profile) || string.IsNullOrEmpty(Auth.Uid)) return null;
            var turn = new VersusTurn { Id = "keep-" + System.Guid.NewGuid().ToString("N"), Quiet = true, Seed = 1 + UnityEngine.Random.Range(0, 2000000000) };
            _versusTurn = turn;
            _versusNext = turn.Id;
            return turn;
        }

        System.Collections.IEnumerator SendKept(VersusTurn turn, string round)
        {
            if (Api.IsLocal(round) || !int.TryParse(round, out int id) || id <= 0) yield break;
            turn.Sample();
            if (turn.Marks.Count == 0) yield break;
            yield return Api.Post("/random/round", new Dictionary<string, object> { { "userGameId", id }, { "tape", J.Write(turn.TapeOut()) } }, _ => { }, why => Perf.Note("random: round not kept (" + why + ")"));
        }

        System.Collections.IEnumerator SendRandom(VersusTurn turn, string round)
        {
            if (Api.IsLocal(round)) { _app.Toast(Api.NotSaved + ": this match was not recorded."); yield break; }
            turn.Sample();
            yield return Api.Post("/random/match", RandomMatch.Body(turn, round), d => turn.Result = d, why => Perf.Note("random: match not recorded (" + why + ")"));
        }

        // A kept round has no bug to keep its marks: they are read here while the game is played.
        System.Collections.IEnumerator SampleKept(VersusTurn turn, int run)
        {
            while (run == _arcadeRun && _playing && VersusTurn.Keeping == turn) { turn.Sample(); yield return new WaitForSecondsRealtime(0.3f); }
        }

        System.Collections.IEnumerator SendVersus(VersusTurn turn, string round)
        {
            if (Api.IsLocal(round)) { _app.Toast(Api.NotSaved + ": your Versus score was not sent to your opponent."); yield break; }
            object answer = null;
            string failed = null;
            turn.Sample();
            yield return Api.Post("/versus/" + turn.Id + "/complete", new Dictionary<string, object> { { "userGameId", int.TryParse(round, out int id) ? id : 0 }, { "tape", J.Write(turn.TapeOut()) } }, d => answer = d, w => failed = w);
            if (answer == null) { Perf.Note("versus: turn not sent (" + failed + ")"); _app.Toast("Your Versus score could not be sent. Check your connection."); yield break; }
            // Said on the game over page (VersusTurn.OverBlock), not in a toast.
            turn.Result = answer;
        }

        // The score bug goes over the game: in the game's own panel when it has one, else as the only thing on the
        // app's layer (an arcade game draws everything else itself).
        VersusHud _versusHud;
        bool _versusFilming;

        // A Versus round on tape: the camera with its sound, recorded against the round's saved game, as a tournament
        // round is recorded without sound. It never holds the game up: with no camera, a camera refused or a recorder
        // that will not start, the round is simply played without a tape.
        System.Collections.IEnumerator FilmVersus(int run)
        {
            if (!VersusFilm.CanFilm(_app.Profile) || (_versusTurn != null && (_versusTurn.Random || _versusTurn.Quiet))) yield break;
            string id = null;
            // For as long as the game is up: the round opens at the start with a real Puttr (OnStarted), else on the first putt.
            while (true)
            {
                if (run != _arcadeRun || !_playing) yield break;
                id = _round != null ? _round.UserGameId : _saver.RoundId;
                if (!string.IsNullOrEmpty(id)) break;
                yield return null;
            }
            if (string.IsNullOrEmpty(id) || id == "0" || Api.IsLocal(id) || run != _arcadeRun || !_playing) yield break;
            _versusFilming = true;
            Capture.One.Begin("VSGAME", id, null, false, sound: true);
            if (_rulePanel != null) _rulePanel.Filmed = true;
            // The Player's own picture: a small tile in the bottom right of the picture, as a League game's.
            while (run == _arcadeRun && _playing && _versusFilming)
            {
                if (Capture.One.Now == Capture.State.Failed) { Perf.Note("versus: no tape (" + Capture.One.Problem + ")"); StopVersusFilm(); yield break; }
                float aspect = Screen.height > 0 ? Screen.width / (float)Screen.height : 0.46f;
                bool wide = Screen.width > Screen.height;
                float picture = _rule != null || _round != null ? 0.5f : 0.74f;   // where the game's picture ends on a phone held upright
                if (wide) { float h = 0.10f * aspect * 16f / 9f; Capture.One.Place(new Rect(0.88f, 1f - h - 0.06f, 0.10f, h)); }
                else { float h = 0.22f * aspect * 16f / 9f; Capture.One.Place(new Rect(0.76f, picture - h - 0.01f, 0.22f, h)); }
                yield return new WaitForSecondsRealtime(1f);
            }
        }

        void StopVersusFilm()
        {
            if (!_versusFilming) return;
            _versusFilming = false;
            Capture.One.End();
        }
        void ShowVersusHud(VersusTurn turn)
        {
            UnityEngine.UIElements.VisualElement panel = _rulePanel != null && _rule != null ? _rulePanel.Root : _roundPanel != null && _round != null ? _roundPanel.Root : null;
            var hud = _versusHud = new VersusHud(_app, turn, panel);
            if (panel != null)
            {
                // A game with a panel has a score bug of its own: the match's bug takes its place there (one bug, in
                // the game's own layout), and says how far through the game is in the game's own words.
                RuleGame rule = _rule;
                CompetitionRound round = _round;
                hud.Progress = () => rule != null ? (rule.Over ? "FINAL" : rule.Progress) : round != null ? (round.Session.Done ? "FINAL" : "PUTT " + (round.Session.Index + 1) + " OF " + round.Session.Putts.Count) : null;
                VersusHud.Docked = hud;
                if (_rule != null) _rulePanel.Show(); else _roundPanel.Show();
                return;
            }
            _app.GameOverlay(hud.Root);
            // An arcade game draws its own interface: the bug takes the place of the logo and game name, beside the pause button.
            if (_arcade != null && _arcade.Hud != null) _arcade.Hud.ShowBrand(false);
        }

        /// <summary>Opens whatever plays this API game. False if nothing does yet.</summary>
        public bool Open(object game)
        {
            if (!_versusOpening) DropVersus();   // any other way into a game drops a Versus turn that was never started
            Analytics.Selected(game, Analytics.CurrentScreen);
            string arcade = ArcadeNameFor(game);
            // Games with a setup (who plays, options) set up on their own page, with the Start button.
            if (arcade != null && WithPlayers.ContainsKey(arcade)) { _app.Push(new GameScreen(_app, game)); return true; }
            if (arcade != null) { _title = J.Str(game, "title"); Play(arcade); return true; }
            // Practice sets up on the game page like every game (GameScreen), then plays.
            if (J.Str(game, "gameType").ToUpperInvariant() == FreePuttScreen.GameType) { _app.Push(new GameScreen(_app, game)); return true; }
            if (RuleFor(game) != null) { if (!ConnectGate.Clear(_app)) return true; _app.Pop(); PlayCatalog(game, null); return true; }
            RuleGame rules = RuleCatalog.Make(game);
            if (rules != null) { _app.Push(new GameScreen(_app, game)); return true; }
            return false;
        }

        /// <summary>A catalog putt-list game as itself, or as a Versus turn (versusId).</summary>
        public void PlayCatalog(object game, string versusId)
        {
            RoundRule rule = RuleFor(game) ?? RoundRule.Feet;
            string title = J.Str(game, "title", "Game");
            // Played alone as itself, the round is kept for the draw (Keep): it names its quiet turn as a match names its own.
            string keepId = null;
            if (versusId == null && !_playing && _round == null) { DropVersus(); VersusTurn kept = Keep(); if (kept != null) { keepId = kept.Id; _versusNext = null; } }
            bool random = versusId != null && _versusTurn != null && _versusTurn.Id == versusId && _versusTurn.Random;
            var session = new RoundSession { Title = title, Detail = versusId == null ? "" : random ? "vs " + _versusTurn.TheirName : "Versus", Rule = rule, Putts = TournamentMath.Putts(game), StopOnMiss = J.Str(game, "gameType").ToUpperInvariant() == "STREAK" };
            StartRound(new CompetitionRound(CompetitionRound.Kind.Game, session, J.Str(game, "id")) { VersusId = versusId, KeepId = keepId, Round = game }, title, null);
        }

        /// <summary>A quest level: its putts, one point a make (a Precision level only inside the angle window), a Streak level over at the first miss.</summary>
        public void PlayQuest(object quest, object level)
        {
            string type = J.Str(level, "levelType").ToUpperInvariant();
            object stars = J.Get(level, "levelStars");
            if (stars is string text) stars = J.Parse(text);
            var session = new RoundSession
            {
                Title = "Level " + J.Int(level, "levelNum"), Detail = J.Str(quest, "title"),
                Rule = type == "REDUCER" ? RoundRule.Precision : RoundRule.Make, StopOnMiss = type == "STREAK", Putts = TournamentMath.Putts(level),
            };
            StartRound(new CompetitionRound(CompetitionRound.Kind.Quest, session, null) { QuestId = J.Str(quest, "id"), LevelId = J.Str(level, "id"), LevelStars = J.List(stars), Tournament = quest, Round = level }, "Level " + J.Int(level, "levelNum"), null);
        }

        /// <summary>A lesson's drill: its putts, a make from the front scoring its distance. Saved nowhere, as in the app.</summary>
        public void PlayLessonDrill(object lesson)
        {
            var session = new RoundSession { Title = "Drill", Detail = J.Str(lesson, "title"), Rule = RoundRule.Feet, Putts = TournamentMath.Putts(new Dictionary<string, object> { { "puttData", J.Get(lesson, "drillPutts") } }) };
            var round = new CompetitionRound(CompetitionRound.Kind.Drill, session, null) { Round = lesson };
            string type = J.Str(lesson, "drillType").ToUpperInvariant();
            // LessonDrill SPEED: the score is the spread of the rollouts (max minus min, lower is better), not the makes.
            if (type == "SPEED") round.OnDone = left => _app.Push(new SpeedDrillResultScreen(_app, left));
            // TEMPO: the metronome ticks through the drill (85 bpm unless the Player set another).
            if (type == "TEMPO") Metronome.Start(Metronome.Bpm);
            StartRound(round, "Drill", null);
        }

        /// <summary>The coach's first-run read: five putts at 6 ft, straight; done gets the round. Its putts are saved as
        /// the app's calibration saves them (CoachSession.js mode 'calibration'): to user_putts with no game (gameId and
        /// userGameId 0), and no game row is opened or closed.</summary>
        public void PlayCalibration(System.Action<CompetitionRound> done)
        {
            var putts = new List<TournamentMath.Dealt>();
            for (int i = 0; i < 5; i++) putts.Add(new TournamentMath.Dealt { Feet = 6, Tee = 2 });
            var session = new RoundSession { Title = "Five putts, 6 ft, straight", Detail = "Calibration", Rule = RoundRule.Feet, Putts = putts };
            StartRound(new CompetitionRound(CompetitionRound.Kind.Practice, session, null) { OnDone = done, Unlinked = true }, "Calibration", null);
        }

        // ── A rule game (RuleGames.cs): its rules over the ramp, its panel under it ──────

        RuleGame _rule;
        object _ruleGame;
        RulePanel _rulePanel;

        // ── The game page's backdrop: the game's own set, the camera swinging slowly round it ──

        string _backdropWanted;

        /// <summary>Which arcade set stands behind a game's page: its own game, its rule game's 3D world, else the ramp.</summary>
        public static string BackdropFor(object game, RuleGame rules)
        {
            string arcade = ArcadeNameFor(game);
            if (arcade != null) return arcade;
            if (rules != null && RuleViews.For(rules.GameType) != null) return PuttrArcade.RuleStageMode.Title;
            return FreePuttMode.Title;
        }

        /// <summary>Puts the set up behind the game page; ready() once it shows (the first time, the arcade builds first).</summary>
        public void ShowBackdrop(object game, RuleGame rules, System.Action ready)
        {
            if (_playing) return;
            string mode = BackdropFor(game, rules);
            if (mode == PuttrArcade.RuleStageMode.Title)
            {
                PuttrArcade.RuleStageMode.NextScene = RuleViews.For(rules.GameType);
                try { PuttrArcade.RuleStageMode.StartView = RuleViews.State(rules); } catch (System.Exception) { PuttrArcade.RuleStageMode.StartView = null; }
            }
            _backdropWanted = mode;
            App.Run(Backdrop(mode, ready));
        }

        System.Collections.IEnumerator Backdrop(string mode, System.Action ready)
        {
            if (_arcadeObject == null)
            {
                PuttrArcade.Loader.Quiet = true;   // builds behind the page, out of sight
                MakeArcade(null);
            }
            else _arcadeObject.SetActive(true);
            while (_arcade == null || !_arcade.IsReady) yield return null;
            if (_playing || _backdropWanted != mode) yield break;
            _arcade.Backdrop(_arcade.IndexOf(mode));
            ready?.Invoke();
        }

        public void HideBackdrop()
        {
            _backdropWanted = null;
            if (_playing || _arcade == null) return;
            _arcade.EndBackdrop();
            _arcadeObject.SetActive(false);
        }

        void MakeArcade(string gameName)
        {
            PuttrConsole console = Green.Console;
            // An Android TV or stick: the light picture (no depth of field, motion blur or grain, fewer pixels).
            if (Tv.On && Application.platform == RuntimePlatform.Android) Arcade.ForceLight = true;
            Arcade.Embedded = true;
            Arcade.EmbeddedGameName = gameName;
            // Built switched off, so the console the arcade asks for on its own object never starts:
            // the arcade uses the app's (Arcade.SharedConsole).
            _arcadeObject = new GameObject("Puttr Arcade");
            _arcadeObject.SetActive(false);
            Object.DontDestroyOnLoad(_arcadeObject);
            _arcade = _arcadeObject.AddComponent<Arcade>();
            foreach (PuttrConsole own in _arcadeObject.GetComponents<PuttrConsole>()) if (own != console) own.enabled = false;
            _arcadeObject.SetActive(true); // builds itself behind its own loader, then starts the game (if one is named)
        }

        // ── Starting: the page stays up until the game is ready, then fades into it ──
        //
        // Matt, 2026-11-30: Start used to hide the app at once and leave whatever was behind it (or the full-screen
        // Puttr loader, the launch screen's own picture) on show while the game was built, which read as a crash.
        // Now the page a game is started from stays put, with nothing on it to press, until the arcade and the
        // game's set are built; then the game is started under it and the page fades away. The full-screen loader
        // is never shown inside the app after launch.

        bool _starting;
        int _startRun;

        /// <summary>The page a game is started from, when it shows the wait itself (the game page's Start button):
        /// told true when a start has to wait for the arcade or the game's set to be built, false once the game is
        /// up. With nobody listening, the app draws a spinner over the page if the wait is more than a moment.</summary>
        public System.Action<bool> StartWaits;

        System.Collections.IEnumerator StartWhenReady(string arcadeName, UnityEngine.UIElements.VisualElement panel)
        {
            int run = ++_startRun;
            _starting = true;
            bool waits = _arcade == null || !_arcade.IsReady || !_arcade.IsBuilt(_arcade.IndexOf(arcadeName));
            System.Action<bool> page = StartWaits;
            _app.HoldForGame(true, waits && page == null);
            try
            {
                if (waits)
                {
                    page?.Invoke(true);
                    // The wait is drawn before the work that holds the screen still.
                    yield return null;
                    yield return null;
                    PuttrArcade.Loader.Quiet = true;
                    if (_arcadeObject == null) MakeArcade(null); else _arcadeObject.SetActive(true);
                    while (_arcade == null || !_arcade.IsReady) yield return null;
                    if (!_playing || run != _startRun) yield break;
                    _arcade.Prepare(_arcade.IndexOf(arcadeName));
                    yield return null;   // the build's long frame is over before the fade starts
                }
                else _arcadeObject.SetActive(true);
                if (!_playing || run != _startRun) yield break;
                _app.EnterGame(panel, true);
                _arcade.Launch(_arcade.IndexOf(arcadeName));
                // The game's own interface draws over the app's layer: it comes on when the page has gone.
                if (_arcade.Hud != null) _arcade.Hud.SetShown(false);
                yield return _app.GameFade();
                if (_playing && _arcade != null && _arcade.Hud != null) _arcade.Hud.SetShown(true);
            }
            finally
            {
                if (run == _startRun)
                {
                    _starting = false;
                    _app.HoldForGame(false);
                    if (waits) page?.Invoke(false);
                }
            }
        }

        public void PlayRule(object game, RuleGame rules)
        {
            if (_playing || (_round != null && _round.Rules != rules) || _live != null || _rule != null) return;
            if (!ConnectGate.Clear(_app)) return;   // no Puttr, no game (puttr-app BleGate)
            _rule = rules;
            _ruleGame = game;
            if (_round == null && rules.Players == 1 && rules.Bot < 0) Keep();
            // A Versus turn: the game's rolls come from the match's seed, and the answer is played at the first round's level.
            if (_versusNext != null && _versusTurn != null && _round == null)
            {
                if (_versusTurn.Seed != 0) rules.Seed(_versusTurn.Seed);
                else if (_versusTurn.Random) rules.Script = _versusTurn.Script;   // a round with no seed: its own putts, in order
                // The game's own options: the answer is set up as the first round was, which says how it was set up.
                if (_versusTurn.Answering) rules.ApplyOptions(_versusTurn.Options); else _versusTurn.Options = rules.OptionState();
                if (_versusTurn.Answering && _versusTurn.Level >= 0 && rules.DifficultyNotes != null) { rules.Levels = null; rules.Difficulty = _versusTurn.Level; }
            }
            rules.Start();
            FreePuttMode.Label = rules.Title;
            FreePuttMode.Silent = true;
            FreePuttMode.Counts = putt => Verdicts.Of(putt, _rule != null ? _rule.Feet : 6, _rule != null ? _rule.Tee : 2).Made;
            // On Puttr's turn only Puttr's own (simulated) putt counts.
            Arcade.AppAcceptsPutts = () => _rule != null && !_rule.Over && (_rule.P != _rule.Bot || _botShot);
            _rulePanel = new RulePanel(_app, rules, () => { if (_arcade != null) _arcade.Leave(); });
            System.Func<PuttrArcade.RuleScene> scene = RuleViews.For(rules.GameType);
            rules.Changed = () => { DealRule(); if (_rulePanel != null) _rulePanel.Show(); if (scene != null) PuttrArcade.RuleStageMode.Instance?.Changed(RuleViews.State(rules)); GameVoice.RuleChanged(rules); };
            DealRule();
            // The game's commentary (its own voice and calls, as the app's game screen): the start line, the distance and
            // tee of each putt, the reaction. A League game played as its own game speaks the same (Matt, 2026-11-24:
            // League Night's Center Cut had no calls, as the round was left to call it and never did).
            GameVoice.RuleStart(rules);
            if (scene != null)
            {
                // Its own 3D world over the panel (RuleScene), in place of the plain mat.
                PuttrArcade.RuleStageMode.NextScene = scene;
                PuttrArcade.RuleStageMode.StartView = RuleViews.State(rules);
                PuttrArcade.RuleStageMode.Label = rules.Title;
                PuttrArcade.RuleStageMode.Bed = rules.Bed;
                _ruleBegun = null;
                Play(PuttrArcade.RuleStageMode.Title);
            }
            else { _ruleBegun = null; Play(FreePuttMode.Title); }
            // The game's own row, so its board and history are the game's (Play looks the row up by type otherwise).
            if (_round == null && J.Str(game, "id").Length > 0) _saver.UseGame(J.Str(game, "id"));
            if (scene == null) App.Run(StartBed(rules));
            if (Fixtures.On) App.Run(DemoPutts());
            if (rules.P == rules.Bot) App.Run(BotTurn(rules, 3f));   // Puttr goes first
        }

        // ── Puttr as a Player: a simulated putt on its turn, played like any other, never saved ──

        bool _botShot, _botAnswered;
        int _botRun;   // a game started over leaves the turn Puttr was waiting on behind

        // "Start over" on the pause card starts the arcade's mode again; the game itself is the app's, so it is put
        // back to its first putt here (Matt, 2026-12-02: Start over went back into the game being played).
        RuleGame _ruleBegun;
        bool _begun;

        void RestartRule(RuleGame g)
        {
            _botRun++;
            _botShot = false;
            g.Start();
            g.Changed?.Invoke();   // the deal, the panel, the 3D scene, the voice
            GameVoice.RuleStart(g);
            if (g.P == g.Bot) App.Run(BotTurn(g, 3f));
        }
        readonly System.Random _botDice = new System.Random();

        System.Collections.IEnumerator BotTurn(RuleGame g, float wait)
        {
            int run = _botRun;
            while (_arcade == null || !_arcade.IsReady || _starting) yield return null;
            yield return new WaitForSecondsRealtime(wait);
            if (run != _botRun || _rule != g || g.Over || g.P != g.Bot || !_playing) yield break;
            g.BotPrepare(_botDice);
            DealRule();
            if (_rulePanel != null) _rulePanel.Show();
            yield return new WaitForSecondsRealtime(1.2f);
            if (run != _botRun || _rule != g || g.Over || g.P != g.Bot || !_playing) yield break;
            // More short ones holed than long ones, by the level on Puttr's row, a centred line when it goes in.
            double make = GameLevels.PuttrMakes(g.BotLevel, g.Feet);
            bool good = _botDice.NextDouble() < make;
            float line = good ? (float)(_botDice.NextDouble() * 1.4 - 0.7) : (float)((_botDice.NextDouble() < 0.5 ? -1 : 1) * (1.4 + _botDice.NextDouble() * 2.6));
            float speed = good ? 34f + (float)_botDice.NextDouble() * 12f : 28f + (float)_botDice.NextDouble() * 40f;
            float heading = g.Tee == 1 ? 3f : g.Tee == 3 ? -3f : 0f;
            PuttrConsole console = Green.Console;
            Hole hole = console.HasHole ? console.Hole : PuttrSamples.SampleHole;
            _botShot = true;
            _botAnswered = false;
            console.Inject(PuttrSamples.Synthesize(line, speed, heading + (float)(_botDice.NextDouble() * 2 - 1), hole), true);
            yield return new WaitForSecondsRealtime(2f);
            if (_botAnswered || run != _botRun) yield break;
            _botShot = false;   // turned away (no hole yet): try again
            if (_rule == g && !g.Over && g.P == g.Bot) App.Run(BotTurn(g, 1f));
        }

        // The arcade is built on the first game: its sound is there once it is ready.
        System.Collections.IEnumerator StartBed(RuleGame rules)
        {
            while (_arcade == null || !_arcade.IsReady || _starting) yield return null;
            if (_rule == rules && rules.Bed != null) _arcade.Audio.GameBed(rules.Bed, 0.3f);
        }

        void DealRule()
        {
            if (_rule == null) return;
            FreePuttMode.Feet = _rule.Feet;
            FreePuttMode.TeeNow = _rule.Tee;
            Green.Console.distanceFt = _rule.Feet;
            Green.Console.tee = _rule.Tee;
        }

        // ── Free putt: the 3D game with the session's numbers beside it ──────

        PracticeSession _practice;
        PracticePanel _panel;

        static System.Collections.IEnumerator Later(System.Action act) { yield return null; act(); }

        public void PlayPractice(PracticeSession session, string title = null)
        {
            if (_playing) return;
            if (!ConnectGate.Clear(_app)) return;   // no Puttr, no game (puttr-app BleGate)
            _title = title;
            _practice = session;
            FreePuttMode.Feet = session.Feet;
            FreePuttMode.TeeNow = session.Tee;
            _panel = new PracticePanel(_app, session, () => { if (_arcade != null) _arcade.Leave(); });
            Play(FreePuttMode.Title);
            GameVoice.PracticeStart();   // Open.js startUserGame: the caddie's opener
            if (Fixtures.On) App.Run(DemoPutts());
        }

        // With made-up data there is no Puttr: a few made-up putts, so the screen has something to show. Never saved.
        System.Collections.IEnumerator DemoPutts()
        {
            while (_arcade == null || !_arcade.IsReady || _starting) yield return null;
            var dice = new System.Random(11);
            for (int i = 0; i < 12 && _playing; i++)   // enough for a nine-putt game to reach its final screen
            {
                yield return new WaitForSecondsRealtime(i == 0 ? 1.2f : 4.5f);
                bool good = i % 3 != 1;
                float line = good ? (float)(dice.NextDouble() * 1.4 - 0.7) : (float)(dice.NextDouble() * 7.0 - 3.5);
                float speed = good ? 34f + (float)dice.NextDouble() * 14f : 30f + (float)dice.NextDouble() * 40f;
                if (_playing) Green.Console.Inject(PuttrSamples.Synthesize(line, speed, (float)(dice.NextDouble() * 4.0 - 2.0), PuttrSamples.SampleHole), true);
            }
        }

        // ── A round of a tournament, or a League Night game ──────────────────

        CompetitionRound _round;
        RoundPanel _roundPanel;
        LiveMatch _live;
        LivePanel _livePanel;

        /// <summary>A live 1v1 (Live.cs): this Player's putts go to the room; the panel shows both scores.</summary>
        public void PlayLive(object game)
        {
            if (_playing || _round != null || _live != null) return;
            if (Kid.IsKid(_app.Profile)) { _app.Toast("Online play is off for Kid profiles."); return; }
            if (!ConnectGate.Clear(_app)) return;   // no Puttr, no game (puttr-app BleGate)
            _live = LiveMatch.Start(game);
            _livePanel = new LivePanel(_live, () => { if (_arcade != null) _arcade.Leave(); });
            // The game being played, when the room names it; else "Live".
            string liveTitle = J.Str(game, "gameTitle", J.Str(game, "title"));
            FreePuttMode.Label = liveTitle.Length > 0 ? liveTitle : "Live";
            FreePuttMode.Counts = putt => putt.Made;
            Arcade.AppAcceptsPutts = () => _live != null && _live.MyTurn && !TurnsAwayTestPutt();
            _live.Changed += DealLive;
            DealLive();
            Play(FreePuttMode.Title);
        }

        void DealLive()
        {
            if (_live == null) return;
            TournamentMath.Dealt next = _live.Now;
            FreePuttMode.Feet = next.Feet;
            FreePuttMode.TeeNow = next.Tee;
            Green.Console.distanceFt = next.Feet;
            Green.Console.tee = next.Tee;
        }

        /// <summary>Round n of a tournament: its putts as dealt, a make scoring its distance in feet.</summary>
        public void PlayRound(object tournament, object round, int number)
        {
            var session = new RoundSession { Title = "Round " + number, Detail = J.Str(tournament, "title"), Rule = RoundRule.Feet, Putts = TournamentMath.Putts(round) };
            StartRound(new CompetitionRound(CompetitionRound.Kind.Tournament, session, J.Str(round, "gameId")) { Tournament = tournament, Round = round, RoundNumber = number }, "Round " + number, "TOURNAMENT");
        }

        /// <summary>This week's League Night game: nine putts, one from each distance, scored by how true they roll in.</summary>
        public void PlayLeague(object season, object week, string team) => LeagueRound.Play(_app, season, week, team);

        /// <summary>A League Night game played as the week's own rule game (LeagueRound.Play): opened, filmed and entered as a
        /// round (CompetitionRound), dealt and scored by the game (round.Rules) in its own scene.</summary>
        public void PlayRuleRound(CompetitionRound round, object game)
        {
            if (_playing || _round != null || _live != null || _rule != null || round.Rules == null) return;
            if (!ConnectGate.Clear(_app)) return;   // before the round is opened on the server or the camera asked for
            string channelType = round.Rules.GameType;
            bool film = Capture.Supported;
            if (film)
            {
                Capture.CameraAccess access = Capture.Has;
                if (access == Capture.CameraAccess.Refused) { CameraNeeded("League games", "game", false); return; }
                if (access == Capture.CameraAccess.None)
                {
                    if (Green.RealFor(true)) { CameraNeeded("League games", "game", true); return; }
                    film = false;
                }
            }
            _round = round;
            App.Run(round.Open(problem =>
            {
                if (problem != null) { _round = null; _app.Toast(problem); return; }
                if (film)
                {
                    if (round.How == CompetitionRound.Mode.Local) Capture.One.BeginPreview(channelType);
                    else Capture.One.Begin(channelType, round.UserGameId, null, round.Live);
                }
                PlayRule(game, round.Rules);
                if (_rule != round.Rules) { _round = null; Capture.One.End(); round.Abandon(); return; }
                // As any League game: no putt counts until the recording runs. The rule panel knows nothing of the camera.
                // And a game that is being saved or entered takes real putts only: no keyboard or on-screen test putt.
                Arcade.AppAcceptsPutts = () => _rule != null && !_rule.Over && (Capture.One.Now == Capture.State.Off || Capture.One.Ready)
                    && !(round.How != CompetitionRound.Mode.Local && TurnsAwayTestPutt());
                _rulePanel.TakesTestPutts = () => round.How == CompetitionRound.Mode.Local;
                if (film) { _rulePanel.Filmed = true; _rulePanel.Root.Add(LeagueRound.Overlay(_app)); }
            }));
        }

        /// <summary>Today's coach session: the putts the analysis dealt, saved as the coach's session.</summary>
        public void PlayCoach(List<TournamentMath.Dealt> putts, string title)
        {
            var session = new RoundSession { Title = "Today's session", Detail = title, Rule = RoundRule.Feet, Putts = putts };
            StartRound(new CompetitionRound(CompetitionRound.Kind.Coach, session, null), "Session", null);
        }

        /// <summary>A drill on the weakest spots, from Full analysis: saved as practice.</summary>
        public void PlayDrill(List<TournamentMath.Dealt> putts)
        {
            var session = new RoundSession { Title = "Drill", Detail = "Worst to first", Rule = RoundRule.Feet, Putts = putts };
            StartRound(new CompetitionRound(CompetitionRound.Kind.Practice, session, null), "Drill", null);
        }

        void StartRound(CompetitionRound round, string label, string channelType)
        {
            if (_playing || _round != null) return;
            _versusNext = null;   // a round sends its own Versus turn (CompetitionRound.VersusId)
            if (string.IsNullOrEmpty(round.VersusId) && string.IsNullOrEmpty(round.KeepId)) DropVersus();
            if (!ConnectGate.Clear(_app)) return;   // no Puttr, no game (puttr-app BleGate)
            if (round.Session.Putts.Count == 0) { _app.Toast("This round has no putts set yet."); return; }
            string kicker = round.Session.Detail.Length > 0 ? round.Session.Detail : round.Session.Title;
            _app.Push(new MatchupScreen(_app, round.Session, kicker, label == "Session" ? round.Session.Title : label, () => Begin(round, label, channelType)));
        }

        /// <summary>The name a round goes by in the game (the top bar, the pause card): the tournament's own name, "Today's
        /// session" for the coach's, else its label ("League Night", "Level 3", "Drill", a catalogue game's title).</summary>
        static string RoundName(CompetitionRound round, string label)
        {
            if (round.What == CompetitionRound.Kind.Tournament && round.Session.Detail.Length > 0) return round.Session.Detail;
            if (round.What == CompetitionRound.Kind.Coach) return round.Session.Title;
            return label;
        }

        void Begin(CompetitionRound round, string label, string channelType)
        {
            if (_playing || _round != null) return;
            // A tournament round or a league game is played on camera (TournamentGame.js / LeagueGame.js): camera
            // access is settled before the round is even opened. Where Puttr cannot film at all (the Editor, a TV)
            // the round plays without it, as before.
            bool film = channelType != null && Capture.Supported;
            if (film)
            {
                Capture.CameraAccess access = Capture.Has;
                if (access == Capture.CameraAccess.Refused) { CameraNeeded(label == "League Night" ? "League games" : "Tournament rounds", label == "League Night" ? "game" : "round", false); return; }
                if (access == Capture.CameraAccess.None)
                {
                    // No camera on this device (the Simulator): real putts cannot be entered unrecorded; test putts play on.
                    if (Green.RealFor(round.Competition)) { CameraNeeded(label == "League Night" ? "League games" : "Tournament rounds", label == "League Night" ? "game" : "round", true); return; }
                    film = false;
                }
            }
            _round = round;
            PuttrConsole console = Green.Console;
            App.Run(round.Open(problem =>
            {
                if (problem != null) { _round = null; _app.Toast(problem); return; }
                if (round.Session.Done) { _round = null; _app.Toast("You have already played this round."); return; }
                FreePuttMode.Label = RoundName(round, label);
                _calledFirst = false;
                Deal();
                _roundPanel = new RoundPanel(_app, round, () => { if (_arcade != null) _arcade.Leave(); });
                // On camera: a tournament records in parts (a part starts at the putt the round was opened or
                // picked up at), the league in one. With test putts nothing is saved, so the camera runs unrecorded.
                // (Tournament and League Night rounds are live: their games and recordings go to production even under -app2HoldPlay.)
                if (film)
                {
                    if (round.How == CompetitionRound.Mode.Local) Capture.One.BeginPreview(channelType);
                    else Capture.One.Begin(channelType, round.UserGameId, round.What == CompetitionRound.Kind.Tournament ? round.Session.Index : (int?)null, round.Live);
                }
                // A holed putt counts only if it came in from the front; the call says so.
                FreePuttMode.Counts = putt =>
                {
                    if (_round == null || _round.Session.Done) return putt.Made;
                    TournamentMath.Dealt now = _round.Session.Now;
                    AppPutt.Verdict v = Verdicts.Of(putt, now.Feet, now.Tee);
                    return RoundSession.Score(_round.Session.Rule, now.Feet, now.Tee, v.Count, v.Entry, now.Angle) > 0;
                };
                // A round that is being saved or entered takes real putts only (TurnsAwayTestPutt); a lesson drill saves
                // nothing. A tester with the test putt buttons on may play one in their own practice (the coach session,
                // a drill, a catalog game, a quest level): OnPutt then makes it a test round. Never in a tournament
                // round or a League game.
                Arcade.AppAcceptsPutts = () => _round != null && !_round.Session.Done && (_versusFilming || Capture.One.Now == Capture.State.Off || Capture.One.Ready)
                    && (TestPutts.RoundTakes(TestPutts.Available(_app.Profile), _round.What, _round.How) || !TurnsAwayTestPutt());
                // Each putt's distance and tee is called, in a tournament round as in a League game (Matt, 2026-11-24).
                // Today's coach session too, with the coach's opening line first and a word on every putt (CoachPutt).
                if (round.What == CompetitionRound.Kind.League || round.What == CompetitionRound.Kind.Tournament || round.What == CompetitionRound.Kind.Coach) App.Run(CallFirst(round));
                Play(FreePuttMode.Title);
                // A catalogue game played as a round speaks as the app's game screen did (Standard.js, Streak.js, CenterCut.js).
                string voiced = VoicedType(round);
                if (voiced != null) GameVoice.RoundStart(voiced, round.Session.Now.Feet, round.Session.Now.Tee);
                if (Fixtures.On) App.Run(DemoPutts());
            }));
        }

        /// <summary>The gameType a round speaks as: a catalogue game's (a Versus turn or a ghost game too). Tournament rounds,
        /// quests, drills and the coach's sessions had no commentary in the app (League Night calls its own putts).</summary>
        static string VoicedType(CompetitionRound round) => round != null && round.What == CompetitionRound.Kind.Game ? J.Str(round.Round, "gameType") : null;

        float _testPuttToldAt = -10f;

        /// <summary>
        /// A test putt (the keyboard's, or an on-screen test button's) played while a real Puttr is connected. A round
        /// or a live game saves each putt as it is scored, so there the putt is not played at all (it would go in as a
        /// real one, into a tournament even); -app2SaveTestPutts lets it through. Games saved by RoundSaver play it
        /// and leave it out of the save instead.
        /// </summary>
        bool TurnsAwayTestPutt()
        {
            bool competition = _live != null || (_round != null && _round.Competition);
            if (!Green.RealFor(competition) || Green.SavesTestIn(competition) || !RoundSaver.TestPuttNow) return false;
            _answered = true;   // the reason is said here
            if (Time.realtimeSinceStartup - _testPuttToldAt > 3f)
            {
                _testPuttToldAt = Time.realtimeSinceStartup;
                PuttStrip.Say(_live != null ? "Test putts are off in a live match." : _round != null && TestPutts.Available(_app.Profile) ? "Test putts are off in a tournament round or a League game." : "Test putts are off while a Puttr is connected.");
            }
            return true;
        }

        // ── A putt that did not count: say why ───────────────────────────────
        // A game panel hides the app's toast, and the arcade drops a putt it will not take without a word. The
        // console's Putt event, the arcade's checks and OnPutt all run inside one call, so a putt the arcade judged
        // that reached neither OnPutt nor a refusal with its own message by the next frame was dropped: the panel's
        // strip says why (PuttStrip.Say). A path the console itself turns away as not a ball (a hand, a club) is
        // left unsaid, as in the app: it happens every time a ball is picked up.

        int _judged;
        bool _answered, _hearsRejects;

        bool Judge(PuttResult putt, int feet, int tee)
        {
            bool ball = Verdicts.Judge(putt, feet, tee);
            // Only a game with one of the app's panels: an arcade game takes a putt as a button on its own screens too.
            if (!ball || !_playing || (_rule == null && _round == null && _live == null && _practice == null) || (_arcade != null && _arcade.demo)) return ball;
            _answered = false;
            int mine = ++_judged;
            App.Run(Unanswered(mine));
            return true;
        }

        System.Collections.IEnumerator Unanswered(int judged)
        {
            yield return null;
            if (judged != _judged || _answered || !_playing) yield break;
            PuttStrip.Say(WhyNot());
        }

        // Why the game would not take a putt just now; null when there is nothing worth saying (the game is over).
        string WhyNot()
        {
            if (_live != null) return _live.Over ? null : !_live.MyTurn ? "Not your turn: that putt did not count." : TooSoon;
            if (_rule != null)
            {
                if (_rule.Over) return null;
                if (_rule.P == _rule.Bot) return "Puttr's turn: that putt did not count.";
            }
            if (_round != null && _round.Session.Done) return null;
            if ((_round != null || _rule != null) && !_versusFilming && Capture.One.Now != Capture.State.Off && !Capture.One.Ready) return "The camera is not recording yet: that putt did not count.";
            return TooSoon;
        }

        const string TooSoon = "That putt did not count: the last one was still playing. Wait for the replay, then putt.";

        // The console's own refusals. "repeat" is the same ball seen again as it leaves the ramp, and "not-a-ball" a
        // hand or a club: neither is news. No hole is: nothing can count until the Puttr has found it.
        void OnRejected(IReadOnlyList<BallPoint> path, string reason)
        {
            if (_playing && reason == "no-hole") PuttStrip.Say("Your Puttr has not found the hole yet. Clear the ramp and restart it.");
        }

        /// <summary>CaptureGuard.js's CapturePermissionModal: a round cannot start without the camera.</summary>
        void CameraNeeded(string subject, string unit, bool noCamera)
        {
            Perf.Note("round: not started, camera " + (noCamera ? "unavailable" : "refused"));
            UnityEngine.UIElements.VisualElement dim = null;
            UnityEngine.UIElements.VisualElement card = Ui.Box("modal",
                Ui.Icon("VideoCamera", 32, Ui.Red),
                Ui.Text("Camera access required", "h2", Ui.Bold).Margin(10),
                Ui.Text(noCamera
                    ? "No camera is available on this device, so a " + unit + " cannot be recorded here."
                    : subject + " are recorded for replay and verification. Allow camera and microphone access in Settings, then start your " + unit + ".", "sub", Ui.Regular).Margin(6));
            if (!noCamera && Application.platform == RuntimePlatform.IPhonePlayer)
                card.Add(Ui.Button("Open Settings", () => { dim.RemoveFromHierarchy(); Application.OpenURL("app-settings:"); }));
            card.Add(Ui.Button(noCamera ? "OK" : "Not now", () => dim.RemoveFromHierarchy(), "btn btn-ghost"));
            card.RegisterCallback<UnityEngine.UIElements.ClickEvent>(e => e.StopPropagation());
            dim = Ui.Box("modal-dim", card).OnBackdropTap(() => dim.RemoveFromHierarchy());
            _app.Toasts.Add(dim);
        }

        // League Night calls each putt aloud, "6 footer, Center tee" (LeagueGame.js speakText). The first call waits
        // for the camera to join its channel and 0.3 s more, so the audio session has settled and the line is not
        // clipped; if the camera never says so, it goes after 4 s anyway.
        bool _calledFirst;
        static readonly string[] TeeCall = { "Left", "Center", "Right" };
        static string Call(TournamentMath.Dealt d) => d.Feet + " footer, " + TeeCall[Mathf.Clamp(d.Tee, 1, 3) - 1] + " tee";

        System.Collections.IEnumerator CallFirst(CompetitionRound round)
        {
            var lines = new List<string>();
            foreach (TournamentMath.Dealt d in round.Session.Putts) { string call = Call(d); if (!lines.Contains(call)) lines.Add(call); }
            bool coach = round.What == CompetitionRound.Kind.Coach;
            string intro = coach && SessionIntro.TryGetValue(CoachVoice.Persona.Id, out string words) ? words : null;
            if (intro != null) lines.Add(intro);
            CoachVoice.Warm(lines);
            if (coach && CoachVoice.On) App.Run(WarmFeedback(round));
            float until = Time.realtimeSinceStartup + 4f;
            bool filming = Capture.One.Now != Capture.State.Off;
            while (filming && !Capture.One.Joined && Time.realtimeSinceStartup < until && _round == round) yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
            if (_round != round || _calledFirst || round.Session.Done) yield break;
            _calledFirst = true;
            CoachVoice.Say(intro);
            CoachVoice.Say(Call(round.Session.Now));
        }

        // The coach's line as today's session starts (CoachPersonas.js sessionIntro, the one of each that does not
        // count the putts: a session is the Player's daily goal long, not five).
        static readonly Dictionary<string, string> SessionIntro = new Dictionary<string, string>
        {
            { "maya", "Quick one today, let's build on what's working." }, { "theo", "Controlled set, watch the pace." },
            { "riley", "Lock in. I want clean reps." }, { "jax", "We're cooking today, here we go!" },
        };

        // The make and miss lines, fetched one at a time behind the session (CoachSession.js prewarmCoachLines), so the
        // coach answers a putt at once. Each is fetched once per coach, ever.
        System.Collections.IEnumerator WarmFeedback(CompetitionRound round)
        {
            string voice = CoachVoice.Persona.VoiceId;
            foreach (string[] pool in new[] { LabMath.MakeCenter, LabMath.Make, LabMath.MakeEdge, LabMath.Miss })
                foreach (string line in pool)
                {
                    if (_round != round) yield break;
                    yield return CoachVoice.Clip(voice, line, false, null);
                }
        }

        /// <summary>
        /// A putt in today's coach session (CoachSession.js handlePutt): the coach's word on it, matched to where the ball
        /// went, then the next putt's distance and tee when it is a different spot. What was still being said is about a
        /// putt that has gone, so it is cut.
        /// </summary>
        void CoachPutt(AppPutt.Verdict v, TournamentMath.Dealt played, RoundSession session)
        {
            _calledFirst = true;   // putted through the opening: it is not said late
            CoachVoice.Hush();
            if (v != null) CoachVoice.Say(LabMath.Feedback(v));
            if (session.Done) return;
            TournamentMath.Dealt next = session.Now;
            if (next.Feet != played.Feet || next.Tee != played.Tee) CoachVoice.Say(Call(next));
        }

        void Deal()
        {
            if (_round == null || _round.Session.Done) return;
            TournamentMath.Dealt next = _round.Session.Now;
            if ((_round.What == CompetitionRound.Kind.League || _round.What == CompetitionRound.Kind.Tournament) && _calledFirst) CoachVoice.Say(Call(next));
            FreePuttMode.Feet = next.Feet;
            FreePuttMode.TeeNow = next.Tee;
            Green.Console.distanceFt = next.Feet;
            Green.Console.tee = next.Tee;
        }

        // Play again: a coach session or a drill can be; a tournament round or a league game cannot (once each).
        System.Action Again(CompetitionRound left)
        {
            List<TournamentMath.Dealt> putts = left.Session.Putts;
            if (left.What == CompetitionRound.Kind.Coach) return () => PlayCoach(putts, left.Session.Detail);
            if (left.What == CompetitionRound.Kind.Practice) return () => PlayDrill(putts);
            if (left.What == CompetitionRound.Kind.Quest) { object q = left.Tournament, l = left.Round; return () => PlayQuest(q, l); }
            if (left.What == CompetitionRound.Kind.Drill) { object lesson = left.Round; return () => PlayLessonDrill(lesson); }
            if (left.What == CompetitionRound.Kind.Game && string.IsNullOrEmpty(left.VersusId)) { object g = left.Round; return () => PlayCatalog(g, null); }
            return null;
        }

        System.Collections.IEnumerator LeaveRuleAfter(RuleGame g, float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            // The last putt's call plays out before the results (Matt, 2026-11-21: the Lab's was cut off), up to 12 s more.
            float waited = 0f;
            while (GameVoice.Speaking && waited < 12f) { waited += Time.unscaledDeltaTime; yield return null; }
            if (waited > 0f) yield return new WaitForSecondsRealtime(0.4f);
            if (_rule == g && _arcade != null) _arcade.Leave();
        }

        System.Collections.IEnumerator LeaveAfter(CompetitionRound round, float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            if (_round == round && _arcade != null) _arcade.Leave();
        }

        /// <summary>The API gameType an arcade game saves as.</summary>
        /// <summary>The Puttr Arcade games that play an API game, and the gameType each saves as.</summary>
        internal static readonly Dictionary<string, string> ArcadeGames = new Dictionary<string, string>
        {
            { "On Fire", "ARCADESTREAK" }, { "Archery", "TARGET" }, { "Cricket", "CRICKET" }, { "Derby", "DERBY" }, { "Major League", "MAJORLEAGUE" }, { "Lanes", "BOWLING" }, { "Balloon Pop", "BALLOONPOP" }, { "Beer Pong", "BEERPONG" }, { "Putt Star", "ROCK" },
            // Brought over from Puttr Arcade (ArcadeExtras, unpublished rows 1611-1618).
            { "Dead Weight", "DEADWEIGHT" }, { "Send It", "SENDIT" }, { "Slingshot", "SLINGSHOT" }, { "Spot Kick", "SPOTKICK" },
            { "Tug of War", "TUGOFWAR" }, { "Turf War", "TURFWAR" }, { "Under the Cup", "UNDERTHECUP" }, { "Windmill", "WINDMILL" }, { "Putt-ball", "PUTTBALL" },
            // Testers only, from its own tab on Play (MiniGolf.cs, unpublished row 1622).
            { PuttrArcade.MiniGolfMode.Title, MiniGolf.GameType },
        };

        static string GameTypeFor(string arcadeName) => ArcadeGames.TryGetValue(arcadeName, out string type) ? type : arcadeName == FreePuttMode.Title ? FreePuttScreen.GameType : null;

        /// <summary>
        /// Arcade games set up with Players on the game page (PlayerPicker): { min, max, puttr }. puttr 1: the game's
        /// SoloOpponent is Puttr, so Puttr can be added as the other side (and counts toward min, as in Beer Pong);
        /// alone the Player plays Puttr's house side. Every arcade game with MaxPlayers above 1 is here.
        /// </summary>
        public static readonly Dictionary<string, int[]> WithPlayers = new Dictionary<string, int[]>
        {
            { "Beer Pong", new[] { 2, 2, 1 } },
            { "Cricket", new[] { 2, 4, 1 } }, { "Major League", new[] { 2, 4, 1 } },
            { "Tug of War", new[] { 2, 4, 1 } }, { "Turf War", new[] { 2, 4, 1 } },
            { "Archery", new[] { 1, 4, 0 } }, { "Derby", new[] { 1, 4, 0 } }, { "Lanes", new[] { 1, 4, 0 } }, { "Balloon Pop", new[] { 1, 4, 0 } },
            { "Dead Weight", new[] { 1, 4, 1 } }, { "Send It", new[] { 1, 4, 0 } }, { "Slingshot", new[] { 1, 4, 0 } }, { "Spot Kick", new[] { 1, 4, 0 } },
            { "Under the Cup", new[] { 1, 4, 0 } }, { "Windmill", new[] { 1, 4, 0 } }, { "Putt-ball", new[] { 1, 4, 0 } },
            { PuttrArcade.MiniGolfMode.Title, new[] { 1, 4, 0 } },
        };

        /// <summary>Played in two sides: an even number of Players (2 or 4), or one against Puttr.</summary>
        public static readonly HashSet<string> TeamGames = new HashSet<string> { "Tug of War", "Turf War" };

        /// <summary>The seat the signed-in Player has in the arcade game being played.</summary>
        int _me;
        /// <summary>Who each seat of the arcade game saves as (PlayerPicker.UserIds, in seat order), or null when one Player plays.</summary>
        List<string> _userIds;

        /// <summary>An arcade game for these Players, in seat order (the first seat putts first). me is the signed-in
        /// Player's seat. Saved as the app saves a pass-and-play game: every putt under the Player who hit it (userIds:
        /// a profile's own user id, RoundSaver.Guest for a guest), and every Player's score when it ends.</summary>
        /// <param name="levels">Easy, Medium or Hard for each seat (the game page's Difficulty); null plays the level remembered for the game.</param>
        /// <param name="title">The catalogue row's title: the name the game shows while it is played.</param>
        public void PlayWith(string arcadeName, List<string> names, int me = 0, List<string> userIds = null, int[] levels = null, string title = null)
        {
            if (_playing) return;
            if (!ConnectGate.Clear(_app)) return;   // before the seats are set for a game that will not start
            Arcade.EmbeddedPlayers = names.Count;
            Arcade.EmbeddedNames = names.ToArray();
            _me = Mathf.Clamp(me, 0, Mathf.Max(0, names.Count - 1));
            _userIds = userIds;
            _levels = levels;
            _title = title;
            Play(arcadeName, true);
        }

        // An arcade game's putts and final scores, for its game over page, and how to start it again.
        readonly List<GameOverPutt> _arcadePutts = new List<GameOverPutt>();
        int[] _endScores;
        bool _endLowWins;   // strokes: the lowest score wins (Windmill, Mini Golf)
        System.Action _arcadeAgain;
        int _arcadeRun;

        // The last putt is seen for a beat, then the app's game over page takes over (every game ends on the same
        // page: Matt, 2026-11-24). The arcade's own end card is not shown first (Matt, 2026-11-30:
        // Arcade.AppOwnsGameOver); what the page is still waiting for (XP) is a placeholder on the page itself.
        System.Collections.IEnumerator LeaveArcadeAfter(int run, float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
            if (_playing && run == _arcadeRun && _arcade != null && _rule == null && _round == null && _practice == null && _live == null) _arcade.Leave();
        }

        /// <summary>An arcade game's game over page: the score (or the standings), the best, the putts.</summary>
        void ShowArcadeOver(string title)
        {
            int[] scores = _endScores ?? new[] { _finishedScore ?? 0 };
            int made = 0, mine = 0;
            foreach (GameOverPutt p in _arcadePutts) { mine++; if (p.Good) made++; }
            var spec = new GameOverSpec
            {
                Eyebrow = "Final   ·   " + title,
                GameId = _saver.GameId,
                ReviewId = _saver.Real > 0 ? _saver.RoundId ?? _saver.LastRoundId : null,
                RateAs = title,
                Again = _arcadeAgain,
                Putts = new List<GameOverPutt>(_arcadePutts),
                Note = SavedNote(_saver),
            };
            if (scores.Length <= 1)
            {
                spec.Score = (_finishedScore ?? 0).ToString();
                spec.ScoreCaption = mine > 0 ? made + " of " + mine + " holed" : null;
                spec.ScoreValue = _finishedScore ?? 0;
            }
            else
            {
                string[] names = Arcade.EmbeddedNames;
                var order = new List<int>();
                for (int i = 0; i < scores.Length; i++) order.Add(i);
                order.Sort((a, b) => _endLowWins ? scores[a].CompareTo(scores[b]) : scores[b].CompareTo(scores[a]));
                string Name(int i) => names != null && i < names.Length ? names[i] : "Player " + (i + 1);
                bool tie = order.Count > 1 && scores[order[0]] == scores[order[1]];
                spec.Outcome = tie ? "All square" : Name(order[0]) + " wins";
                spec.Standings = new List<(string, string, Color)>();
                foreach (int i in order) spec.Standings.Add((Name(i), scores[i].ToString(), RulePanel.PlayerColour(i)));
            }
            _app.Push(new GameOverScreen(GameOver.Build(_app, spec)));
        }

        /// <summary>For the game about to start, then cleared: the catalogue title it was opened by, and each seat's level.</summary>
        string _title;
        int[] _levels;

        public void Play(string arcadeName) => Play(arcadeName, false);

        void Play(string arcadeName, bool withPlayers)
        {
            if (_playing) return;
            if (!ConnectGate.Clear(_app)) return;   // no Puttr, no game (puttr-app BleGate)
            if (!withPlayers) { Arcade.EmbeddedPuttr = false; Arcade.EmbeddedPlayers = 1; Arcade.EmbeddedNames = null; Arcade.EmbeddedFirst = 0; _me = 0; _userIds = null; }
            // An arcade game played alone as itself is kept for the draw, dealt from a seed of its own.
            if (_rule == null && _round == null && _live == null && ArcadeGames.ContainsKey(arcadeName) && Arcade.EmbeddedPlayers == 1 && !Arcade.EmbeddedPuttr)
            {
                VersusTurn kept = Keep();
                if (kept != null) PuttrArcade.Arcade.DealDice = new System.Random(kept.Seed);
            }
            _playing = true;
            _finishedScore = null;
            _playingName = arcadeName;
            // For the game over page: the putts as they are played, and how to play the same game again.
            _arcadePutts.Clear();
            _endScores = null;
            _begun = false;
            {
                string[] names = Arcade.EmbeddedNames != null ? (string[])Arcade.EmbeddedNames.Clone() : null;
                int me = _me, first = Arcade.EmbeddedFirst;
                bool puttr = Arcade.EmbeddedPuttr;
                List<string> ids = _userIds;
                int[] levels = _levels;
                string title = _title;
                _arcadeAgain = () => App.Run(Later(() =>
                {
                    if (withPlayers && names != null) { Arcade.EmbeddedFirst = first; Arcade.EmbeddedPuttr = puttr; PlayWith(arcadeName, new List<string>(names), me, ids, levels, title); }
                    else { _title = title; Play(arcadeName); }
                }));
            }
            // A round saves itself (CompetitionRound); anything else is saved as the game it is.
            _saver = new RoundSaver(_round != null || _live != null ? null : _rule != null ? _rule.GameType : GameTypeFor(arcadeName));
            // Analytics knows the game by name as well as by type (a round names itself: CompetitionRound.Open).
            if (_round == null && _live == null) Analytics.Playing(_rule != null ? _rule.GameType : GameTypeFor(arcadeName), _title ?? arcadeName, "game");
            // The name shown in the game: the catalogue row's for a game opened from one; a rule game or a round names
            // itself through its mode's label. Then the difficulty (GameLevels): the arcade's level for each seat and
            // the pause card's line. A level whose scores are not comparable with the board's is saved, not posted.
            Arcade.EmbeddedTitle = _rule == null && _round == null && _live == null ? _title : null;
            bool posts = GameLevels.Launch(arcadeName, GameTypeFor(arcadeName), withPlayers ? _levels : null, Arcade.EmbeddedNames, _me);
            if (_rule != null) { posts = _rule.PostsBoard; Arcade.EmbeddedPauseNote = GameLevels.PauseNote(_rule); }
            _saver.PostsBoard = posts;
            // The distance the app's own screen posted the score with, so the app's board for it shows this round too.
            if (_rule != null) _saver.BoardDistance = RoundSaver.BoardDistanceFor(_rule.GameType, _rule.Feet, _rule.DifficultyNotes == null, GameLevels.Innings);
            else if (arcadeName == "Major League") _saver.BoardDistance = RoundSaver.BoardDistanceFor("MAJORLEAGUE", 0, true, GameLevels.Innings);
            _title = null; _levels = null;
            // On Fire from a fixed distance saves as the retired streak game for it (Six Pack for 6 ft...).
            if (_round == null && _live == null && arcadeName == "On Fire" && StreakGameByFeet.TryGetValue(PuttrArcade.OnFireMode.FixedFeet, out int streakGame)) _saver.UseGame(streakGame.ToString());
            Perf.Mark("game opened");
            if (arcadeName != FreePuttMode.Title) { _practice = null; _panel = null; }
            if (_round == null && _live == null && _rule == null) { FreePuttMode.Label = null; Arcade.AppAcceptsPutts = null; FreePuttMode.Counts = null; }
            UnityEngine.UIElements.VisualElement panel = _live != null ? _livePanel.Root : _rule != null ? _rulePanel.Root : _round != null ? _roundPanel.Root : _panel != null ? _panel.Root : null;
            // A live match's panel (Live.cs) has no strip of its own: one over it, for "not your turn" and the like.
            if (_live != null) panel.Add(new PuttStrip(_app, () => false, true) { BesideSheet = true }.Root);
            PuttrConsole console = Green.Console; // made here if this is the first thing to need it
            if (!_hearsRejects) { _hearsRejects = true; console.Rejected += OnRejected; }

            _backdropWanted = null;
            // The page stays up until the game is ready, then fades into it (StartWhenReady).
            App.Run(StartWhenReady(arcadeName, panel));
        }

        void OnStarted(GameMode game, int players)
        {
            // A rule game plays on a one-Player arcade mode: its own count of Players is the round's.
            _arcadeRun++;
            // The second start of the same game is "Start over": the game over page counts from here, and a rule game
            // goes back to its first putt.
            if (_playing) { if (_begun) { _arcadePutts.Clear(); _endScores = null; _finishedScore = null; } _begun = true; }
            if (_playing && _rule != null && _round == null) { if (_ruleBegun == _rule) RestartRule(_rule); _ruleBegun = _rule; }
            // A Versus turn that will be filmed opens its saved round now, not on the first putt: the film is recorded
            // against the round's id, so waiting for a putt left the first putt (or, after 15 seconds, the whole game)
            // off the tape (Matt, 2026-11-30).
            if (_playing) _saver.Begin(_rule != null ? _rule.Players : players, openNow: _versusNext != null && _versusTurn != null && !_versusTurn.Random && !_versusTurn.Quiet && VersusFilm.CanFilm(_app.Profile));
            // A Versus turn rides on a game played alone: its score goes to the opponent once the round is saved.
            _versusNow = null;
            _saver.Over = null;
            VersusTurn turn = null;
            if (_versusHud != null) { _versusHud.Dispose(); _versusHud.Root.RemoveFromHierarchy(); _versusHud = null; VersusHud.Docked = null; if (_arcade != null && _arcade.Hud != null) _arcade.Hud.ShowBrand(true); }   // the last game's bug
            if (_playing && _versusNext != null)
            {
                string versus = _versusNext;
                _versusNext = null;
                if ((_rule != null ? _rule.Players : players) == 1 && _versusTurn != null && _versusTurn.Id == versus)
                {
                    turn = _versusTurn;
                    if (!turn.Quiet) _versusNow = versus;   // a kept round is the Player's own game: it can be started over
                    _saver.Over = turn.Quiet ? (System.Action<string>)(round => App.Run(SendKept(turn, round))) : turn.Random ? round => App.Run(SendRandom(turn, round)) : round => App.Run(SendVersus(turn, round));
                }
                else if (_versusTurn == null || !_versusTurn.Quiet) _app.Toast("A Versus turn is played on your own: this game will not be sent.");
            }
            // A catalogue game played as a round sends its own turn (CompetitionRound.VersusId): it still gets the bug.
            else if (_playing && _round != null && _versusTurn != null && (_round.VersusId == _versusTurn.Id || _round.KeepId == _versusTurn.Id)) turn = _versusTurn;
            VersusTurn.Keeping = null;
            if (turn == null) { DropVersus(); VersusTurn.Live = null; }
            else
            {
                // What the first round was played at goes with it, so the answer can be played the same.
                if (!turn.Answering)
                {
                    turn.Level = _rule != null ? (_rule.DifficultyNotes != null ? _rule.Difficulty : -1) : _round != null ? -1 : GameLevels.Last;
                    turn.Feet = _playingName == "On Fire" ? PuttrArcade.OnFireMode.FixedFeet : -1;
                }
                _versusGame = game;
                RuleGame rule = _rule;
                CompetitionRound round = _round;
                int me = _me;
                turn.Marks.Clear();
                turn.Shown = false;
                turn.Score = () => rule != null ? (rule.Score.Length > 0 ? rule.Score[0] : 0) : round != null ? round.Session.Total : _versusGame != null ? _versusGame.Score(me) : 0;
                turn.Taken = () => rule != null ? rule.Shots.Count : round != null ? round.Session.Index : _arcadePutts.Count;
                GameLevels.Forced = -1;   // the level is set: the next game is its own
                if (turn.Quiet)
                {
                    VersusTurn.Live = null;
                    VersusTurn.Keeping = turn;
                    App.Run(SampleKept(turn, _arcadeRun));
                }
                else
                {
                    VersusTurn.Live = turn;
                    ShowVersusHud(turn);
                    App.Run(FilmVersus(_arcadeRun));
                }
            }
            // The announcer's recordings, ahead of the first putt: On Fire calls through GameAudio.Say, Beer Pong opens here.
            if (_playing && (_playingName == "On Fire" || _playingName == "Beer Pong")) GameVoice.Warm(GameVoice.English);
            if (_playing && _playingName == "Beer Pong") GameVoice.Opener(GameVoice.English);
        }

        void OnPutt(GameMode game, PuttResult putt)
        {
            Perf.Wake(8f);   // the putt plays out (replay, scene, read) at full rate
            if (HostMode.On) { if (_playing) HostMode.Touch(); else HostMode.Putted(); }   // someone is there; with no game on, the attract screen steps aside
            if (!_playing) return;
            _answered = true;   // the game took it (Unanswered)
            GameVoice.ShotPlayed();   // a call still waiting is about the putt just played
            if (_live != null)
            {
                // A live match writes every putt it scores (/multiplayer/savePutt, the game state): a test putt (no Puttr,
                // the simulator, the demo, the keyboard or a test button) is not played into it at all. Made-up data
                // (Fixtures) sends nothing, so its sample match plays on.
                if (!Fixtures.On && (RoundSaver.TestPutt(_arcade != null && _arcade.demo) || (!Green.SaveTestFlag && (RoundSaver.TestPuttNow || !Green.ConsoleReal)))) { PuttStrip.Say("Test putts are not played in a live match."); return; }
                _live.Mine(putt);
                return;
            }
            if (_rule != null)
            {
                if (_rule.Over) return;
                bool bot = _botShot && _rule.P == _rule.Bot;
                _botShot = false;
                int feet = _rule.Feet, tee = _rule.Tee, who = _rule.P;
                AppPutt.Verdict rv = Verdicts.Of(putt, feet, tee);
                // A test putt (the demo, the simulator, the keyboard even with a Puttr connected) is played, never saved.
                bool test = RoundSaver.TestPutt(_arcade != null && _arcade.demo);
                // A sensor game pairs the putt with its Vertex stroke first: with none, the putt does not count (SensorStroke.cs).
                SensorGame sensor = _rule as SensorGame;
                if (sensor != null && !sensor.Arm(test)) { PuttStrip.Say(SensorGame.NoStroke); return; }   // in the panel: the app's toast is hidden in a game
                // Saved under whoever hit it, as the app does (savePutt with playerNames[i].userId): the signed-in
                // Player, another profile on this account, or no one for a guest. Puttr's putts are never saved.
                // Compare's seats are putters, not people: the app saves those putts under no one (Fitting.js), so a
                // putter trial stays out of the Player's stats.
                bool puttr = bot || who == _rule.Bot;
                string saveAs = _rule is CompareGame ? RoundSaver.Guest : who == 0 ? null : RoundSaver.SeatUser(_rule.UserIds, who, 0, Auth.Uid);
                // Host mode: nobody at the Puttr is the host. A member's putt is theirs; anyone else's is no one's.
                bool hosted = HostMode.On && !(_rule is CompareGame);
                if (hosted) saveAs = HostMode.SaveAs(_rule.UserIds, who);
                if (_round == null && !puttr && (hosted ? saveAs != null : who == 0 || saveAs != null)) _saver.Putt(feet, tee, rv.SavedMade, putt, test, sensor?.SensorData, saveAs);
                Shot called = _rule.Putt(rv, putt);
                if (_round != null) _round.RulePutt(called, putt);   // a League game: the round saves the putt and keeps the tally
                // The commentary: the reaction, whose turn, the next putt (the buzzer for a back-door make is the arcade's).
                if (GameVoice.RuleShot(_rule, called, who) && _arcade != null) _arcade.Audio.Buzzer();
                if (game is PuttrArcade.RuleStageMode) PuttrArcade.RuleStageMode.Pending = RuleViews.Of(_rule, called, rv, putt);
                string sound = _rule.SoundFor(called);
                if (sound != null && _arcade != null) _arcade.Audio.Library(sound);
                // Each game ends on its own win sound now (SoundFor returns it when Over), so no shared rule_win on top.
                DealRule();
                _rulePanel.Show();
                if (bot) _botAnswered = true;
                if (!_rule.Over && _rule.P == _rule.Bot) App.Run(BotTurn(_rule, 3.5f));   // Puttr's turn next: after the scene plays out
                if (_rule.Over)
                {
                    if (_round != null)
                    {
                        // A League game: the recording closes and the score is entered, then a moment to see the last read.
                        Capture.One.End();
                        CompetitionRound finishing = _round;
                        RuleGame played = _rule;
                        App.Run(finishing.Finish(() => { if (_rulePanel != null) _rulePanel.Show(); App.Run(LeaveRuleAfter(played, 3f)); }));
                    }
                    else
                    {
                        EndRule(_rule);
                        App.Run(LeaveRuleAfter(_rule, 3f));
                    }
                }
                return;
            }
            if (_round != null)
            {
                RoundSession session = _round.Session;
                if (session.Done) return;
                TournamentMath.Dealt dealt = session.Now;
                // A tester's test putt in a round opened to be saved (AppAcceptsPutts let it in): the round is a test
                // round from here, so neither this putt nor the score is sent, and the panel and result card say so.
                if (RoundSaver.TestPuttNow && Green.RealFor(_round.Competition) && !Green.SavesTestIn(_round.Competition)) _round.MarkTest();
                session.Add(putt);
                // user_putts.made as the app's screen for this kind of round writes it (CompetitionRound.MadeFlag).
                _round.Putt(putt, dealt, CompetitionRound.MadeFlag(_round.What, _round.Unlinked, Verdicts.Of(putt, dealt.Feet, dealt.Tee), session.LastScore));
                Deal();
                if (_round.What == CompetitionRound.Kind.Coach) CoachPutt(Verdicts.Of(putt, dealt.Feet, dealt.Tee), dealt, session);
                string voiced = VoicedType(_round);
                if (voiced != null && GameVoice.RoundPutt(voiced, Verdicts.Of(putt, dealt.Feet, dealt.Tee), dealt.Feet, dealt.Tee, session.Done ? (TournamentMath.Dealt?)null : session.Now) && _arcade != null) _arcade.Audio.Buzzer();
                _roundPanel.Show();
                if (session.Done)
                {
                    Capture.One.End();
                    CompetitionRound finishing = _round;
                    // Entered, then a moment to see the last read, then the Final screen.
                    App.Run(finishing.Finish(() =>
                    {
                        if (_roundPanel != null) _roundPanel.Show();
                        App.Run(LeaveAfter(finishing, 3f));
                    }));
                }
                return;
            }
            AppPutt.Verdict verdict = Verdicts.Of(putt, game.PuttFeet > 0 ? game.PuttFeet : 6, game.PuttTee > 0 ? game.PuttTee : 2);
            // Saved under whoever hit it (the app's savePutt with the putting Player's userId): the signed-in Player,
            // another profile on this account, or no one for a guest.
            bool own = game.Putter == _me && !HostMode.On;
            string hitBy = HostMode.On ? HostMode.SaveAs(_userIds, game.Putter) : own ? null : RoundSaver.SeatUser(_userIds, game.Putter, _me, Auth.Uid);
            if (own || hitBy != null) _saver.Putt(game.PuttFeet, game.PuttTee, verdict.SavedMade, putt, _arcade != null && _arcade.demo, null, hitBy);
            if (_practice == null)
            {
                string[] seats = Arcade.EmbeddedNames;
                string by = seats != null && seats.Length > 1 && game.Putter >= 0 && game.Putter < seats.Length ? seats[game.Putter] + "   \u00B7   " : "";
                _arcadePutts.Add(new GameOverPutt { From = by + GameOver.From(game.PuttFeet > 0 ? game.PuttFeet : 6, game.PuttTee > 0 ? game.PuttTee : 2), Call = GameOver.CallOf(verdict), Good = verdict.Made });
            }
            // Beer Pong's announcer (BeerPong.js): a make or a miss, for whoever putted.
            if (_playingName == "Beer Pong" && _practice == null) { bool cup = game is PuttrArcade.BeerPongMode bp ? bp.Cups(putt) : putt.Made; if (cup) GameVoice.Made(GameVoice.English); else GameVoice.Missed(GameVoice.English); }
            if (game.Putter != _me) return;
            if (_practice == null || !(game is FreePuttMode)) return;
            _practice.LastVerdict = verdict;
            int puttFeet = game.PuttFeet > 0 ? game.PuttFeet : _practice.Feet, puttTee = game.PuttTee > 0 ? game.PuttTee : _practice.Tee;
            bool goal = _practice.Add(PracticePutt.From(verdict, puttFeet, puttTee, putt));
            if (goal && _arcade != null) _arcade.Audio.Library("freeputt_goal", 0.8f);   // silent until recorded
            // Random tees: the session has dealt the next one.
            FreePuttMode.Feet = _practice.Feet;
            FreePuttMode.TeeNow = _practice.Tee;
            if (GameVoice.PracticePutt(verdict, puttFeet, puttTee) && _arcade != null) _arcade.Audio.Buzzer();
            _panel.Putted(goal);
        }

        void OnEnded(GameMode game, int[] scores)
        {
            if (!_playing || scores.Length == 0) return;
            int mine = scores[Mathf.Clamp(_me, 0, scores.Length - 1)];
            _finishedScore = mine;
            _endScores = (int[])scores.Clone();
            _endLowWins = game.LowerIsBetter;
            if (!HostMode.On) App.Run(LeaveArcadeAfter(_arcadeRun, 0.8f));
            if (HostMode.On)
            {
                // Host mode: each seat saves as whoever sat in it (a member, or no one), and the board keeps one row
                // a game, so it carries the game's best score under that Player's name.
                var seats = new List<double>();
                var who = new List<string>();
                for (int i = 0; i < scores.Length; i++) { seats.Add(scores[i]); who.Add(HostMode.SaveAs(_userIds, i)); }
                int top = HostMode.Winner(seats, HostMode.LowWins);
                HostMode.Scored(Arcade.EmbeddedNames, top, who);
                _finishedScore = scores[top];
                _saver.EndHosted(seats, who, top);
                return;
            }
            if (scores.Length == 1) { _saver.End(mine); return; }
            // Pass and play: every Player's score, so each profile that putted gets its own round (the app's multiplayerGameOver).
            var all = new List<double>();
            foreach (int score in scores) all.Add(score);
            _saver.End(all, _userIds, _me);
        }

        // A rule game is over: one Player closes the round with their score; more close it with everyone's. Compare's
        // seats are putters, all putted by the one Player, so it closes as a game played alone.
        void EndRule(RuleGame g)
        {
            if (HostMode.On && !(g is CompareGame))
            {
                // Host mode: as OnEnded. The best score a person made (never Puttr's) goes on the host's board.
                var seats = new List<double>();
                var who = new List<string>();
                var people = new List<double>();
                for (int i = 0; i < g.Players; i++)
                {
                    double score = g.Players < 2 ? g.Saved : g.SavedFor(i);
                    seats.Add(score);
                    who.Add(i == g.Bot ? null : HostMode.SaveAs(g.UserIds, i));
                    people.Add(i == g.Bot ? (HostMode.LowWins ? double.MaxValue : double.MinValue) : score);
                }
                int top = HostMode.Winner(people, HostMode.LowWins);
                HostMode.Scored(g.Names, top, who);
                _saver.EndHosted(seats, who, top);
                return;
            }
            if (g.Players < 2 || g is CompareGame) { _saver.End(g.Saved); return; }
            var scores = new List<double>();
            var ids = new List<string>();
            for (int i = 0; i < g.Players; i++)
            {
                scores.Add(g.SavedFor(i));
                ids.Add(i == g.Bot ? null : RoundSaver.SeatUser(g.UserIds, i, 0, Auth.Uid));
            }
            _saver.End(scores, ids, 0);
        }

        /// <summary>What to tell the Player when a finished round's writes were held (-app2HoldPlay only): null in normal
        /// use, when it was test putts (the result card says so), or when it saves nothing anyway (a lesson drill).</summary>
        public static string HeldNote(CompetitionRound round) => HeldNote(round, Api.HoldsPlay);

        /// <summary>The note apart from the launch flag (for the tests).</summary>
        public static string HeldNote(CompetitionRound round, bool holdsPlay)
        {
            if (round == null || !holdsPlay || round.Live || round.How == CompetitionRound.Mode.Local || round.What == CompetitionRound.Kind.Drill) return null;
            if (!string.IsNullOrEmpty(round.VersusId)) return Api.NotSaved + (round.VersusId.StartsWith(RandomMatch.IdPrefix) ? ": this match was not recorded." : ": your Versus score was not sent to your opponent.");
            if (round.What == CompetitionRound.Kind.Quest) return Api.NotSaved + ": this level's putts and stars.";
            return Api.NotSaved + ": this round.";
        }

        // After a game saved by RoundSaver. The Puttr app says nothing about saving when a game ends, and neither does
        // this; only putts held under -app2HoldPlay, and a round of test putts (which nothing saves), are said.
        static string SavedNote(RoundSaver saver)
        {
            int held = Api.HoldsPlay ? saver.Real : saver.Held;
            if (held > 0) return Api.PuttsNotSaved(held);
            if (saver.Skipped > 0 && saver.Real == 0) return "Test putts are not saved. Putt on a Puttr to save a round.";
            return null;
        }

        float _tvBackAt = -10f;

        /// <summary>A game is up.</summary>
        public bool Busy => _playing;

        /// <summary>Back on a TV remote during a game: the first press warns, a second within 3 seconds leaves it.</summary>
        public bool TvBack()
        {
            if (_starting) return true;   // a game is on its way up: there is nothing to go back from yet
            if (!_playing || _arcade == null) return false;
            if (Time.realtimeSinceStartup - _tvBackAt > 3f)
            {
                _tvBackAt = Time.realtimeSinceStartup;
                _app.Toast("Press Back again to leave the game.");
                return true;
            }
            _tvBackAt = -10f;
            _arcade.Leave();
            return true;
        }

        // ── Leaving a tournament round part way ──────────────────────────────
        // A tournament round is played once. Left before the first putt, nothing has happened and it can be started
        // later. Left after a putt, the score so far is the round's score (Matt, 2026-11-26): the Player is told so
        // first, on the game's own card, and going ahead posts it. A bad start cannot be quit and played again.

        bool _postOnExit;

        /// <summary>True for an entered tournament round with a putt played and more to play.</summary>
        static bool PostsIfLeft(CompetitionRound round) => round != null && round.What == CompetitionRound.Kind.Tournament
            && round.How == CompetitionRound.Mode.Entered && !round.Finished && !round.Session.Done && round.Session.Index > 0;

        /// <summary>The leave card's words (Arcade.AppExitWarning): the headline, then its notes. Null: nothing to warn of.</summary>
        string[] ExitWarning()
        {
            _postOnExit = false;
            if (_rule != null || !PostsIfLeft(_round)) return null;
            RoundSession s = _round.Session;
            return new[]
            {
                "Your round will be posted",
                "You have played " + s.Index + " of " + s.Putts.Count + " putts. Leave now and " + RoundSession.Points(s.Total) + " ft is posted as your Round " + _round.RoundNumber + " score.",
                "A posted round cannot be played again.",
            };
        }

        void OnExit()
        {
            if (!_playing) return;
            _playing = false;
            StopVersusFilm();
            if (_versusHud != null) { _versusHud.Dispose(); VersusHud.Docked = null; }   // the game's panel goes with the game; its bug must not turn up in the next one
            bool post = _postOnExit;
            _postOnExit = false;
            // A finished game's last word (who won) is let finish; a game left part way goes quiet at once.
            if ((_rule != null && _rule.Over) || (_round != null && _round.Session.Done)) GameVoice.Leave(); else GameVoice.Hush();
            // A coach session left part way: the coach stops too (its last word on a finished one plays out).
            if (_round != null && _round.What == CompetitionRound.Kind.Coach && !_round.Session.Done) CoachVoice.Hush();
            _arcadeObject.SetActive(false);
            if (_live != null)
            {
                LiveMatch left = _live;
                _live = null;
                _livePanel = null;
                Arcade.AppAcceptsPutts = null;
                FreePuttMode.Label = null;
                FreePuttMode.Counts = null;
                left.Changed -= DealLive;
                string result = left.Over ? (left.WinnerId == Auth.Uid ? "You won " : "You lost ") + RoundSession.Points(left.Score(left.Me)) + " to " + RoundSession.Points(left.Score(left.Me == 1 ? 2 : 1)) + "." : "You left the game. Open it from Live games to carry on.";
                left.Close();
                _app.LeaveGame();
                _app.ExitToTab();
                if (!left.Over) _app.Toast(result);   // a finished match already showed its result screen
                return;
            }
            if (_rule != null && _round != null)
            {
                // A League game played as its rule game: closed as a round, shown as the game.
                CompetitionRound left = _round;
                _round = null; _rule = null; _ruleGame = null; _rulePanel = null;
                FreePuttMode.Silent = false;
                if (_arcade != null) _arcade.Audio.GameBed(null);
                Arcade.AppAcceptsPutts = null;
                FreePuttMode.Label = null;
                FreePuttMode.Counts = null;
                Capture.One.End();
                left.Abandon();   // does nothing once the round has finished
                _app.LeaveGame();
                Perf.Mark("league game closed, " + left.Session.Index + " putts, " + left.How);
                if (!left.Rules.Over) { _app.ExitToTab(); return; }
                _app.Push(new LeagueFinalScreen(_app, left));
                return;
            }
            if (_rule != null)
            {
                RuleGame left = _rule;
                object row = _ruleGame;
                _rule = null; _ruleGame = null; _rulePanel = null;
                FreePuttMode.Silent = false;
                if (_arcade != null) _arcade.Audio.GameBed(null);
                Arcade.AppAcceptsPutts = null;
                FreePuttMode.Label = null;
                FreePuttMode.Counts = null;
                if (!left.Over) _saver.Abandon();
                _app.LeaveGame();
                if (!left.Over) { _app.ExitToTab(); return; }   // left part way: Exit
                // A Greenlands stage has its own card: stars and what opened, or out of balls (Greenlands.cs).
                if (left is StageGame stage) { Greenlands.Finished(_app, stage, _saver.Real > 0); return; }
                // Play again: the same Players in the same seats, saved as the same people (and Puttr still Puttr).
                if (left.Over) _app.Push(new RuleFinalScreen(_app, row, left, () => { RuleGame again = RuleCatalog.Make(row); if (again == null) return; again.Names = left.Names; again.UserIds = left.UserIds; again.Bot = left.Bot; again.BotLevel = left.BotLevel; again.First = left.First; again.Difficulty = left.Difficulty; again.Levels = left.Levels; App.Run(Later(() => PlayRule(row, again))); }, _saver.Real > 0 ? _saver.RoundId ?? _saver.LastRoundId : null));
                if (left.Over) { string note = SavedNote(_saver); if (note != null) _app.Toast(note); }
                return;
            }
            if (_round != null)
            {
                CompetitionRound left = _round;
                _round = null;
                _roundPanel = null;
                Arcade.AppAcceptsPutts = null;
                FreePuttMode.Label = null;
                Capture.One.End();
                Metronome.Stop();
                // Left part way: a tournament round stays open to pick up again, the coach's session row is left as the
                // app leaves it, and anything else is marked abandoned (CompetitionRound.Abandon knows which).
                // A tournament round left after a putt, with the Player's go-ahead (ExitWarning): the score so far is
                // posted as the round's score and its game closed, so the round is played and cannot be started again.
                bool posted = post && PostsIfLeft(left);
                if (posted)
                {
                    double score = left.Score;
                    int number = left.RoundNumber;
                    App.Run(left.Finish(() => _app.Toast(left.Problem == null
                        ? "Round " + number + " posted: " + RoundSession.Points(score) + " ft."
                        : "Round " + number + " could not be posted. Open the round again to finish it.")));
                }
                else left.Abandon();
                _app.LeaveGame();
                Perf.Mark("round closed, " + left.Session.Index + " of " + left.Session.Putts.Count + " putts, " + left.How + (posted ? ", posted as it stood" : ""));
                if (left.Session.Done && left.OnDone != null) { left.OnDone(left); return; }
                if (!left.Session.Done) { _app.ExitToTab(); return; }   // left part way: Exit
                if (left.Session.Done) _app.Push(new FinalScreen(_app, left, left.Session.Detail.Length > 0 && left.What != CompetitionRound.Kind.Coach ? left.Session.Title + "   \u00B7   " + left.Session.Detail : left.Session.Title, Again(left)));
                // The result card's own line (CompetitionRound.Outcome) does not know about the hold: say it here.
                string heldNote = HeldNote(left);
                if (heldNote != null) _app.Toast(heldNote);
                return;
            }
            if (_practice != null)
            {
                // Free putt has no way to lose: leaving it is finishing it. The app saves a score of 0.
                PracticeSession done = _practice;
                _practice = null;
                _panel = null;
                _saver.End(0);
                _app.LeaveGame();
                _app.ExitToTab();   // Exit: back to the main screen of the tab it came from
                Perf.Mark("free putt ended, " + done.Total + " putts, " + _saver.Sent + " sent, " + _saver.Held + " held, " + _saver.Skipped + " test putts skipped");
                if (done.Total > 0)
                {
                    // The session's numbers; what became of the putts only when they were not saved (held, or test putts).
                    string went = Api.HoldsPlay && _saver.Real > 0 ? " " + Api.NotSaved + "." : _saver.Real == 0 ? " Test putts are not saved." : "";
                    _app.Toast(done.Total + (done.Total == 1 ? " putt" : " putts") + ", " + done.MakePercent + "% made." + went);
                }
                return;
            }
            _saver.Abandon(); // does nothing if the round was finished
            _app.LeaveGame();
            Perf.Mark("game closed, " + _saver.Sent + " putts sent, " + _saver.Held + " held, " + _saver.Skipped + " test putts skipped");
            // A finished arcade game ends on the app's game over page, as every game does (the rating is on it). An
            // event or venue host goes back to its own screen, as before.
            if (_finishedScore.HasValue && !HostMode.On) { ShowArcadeOver(_title ?? _playingName); return; }
            // Left part way: back to the main screen of the tab the game came from.
            _app.ExitToTab();
            string saved = SavedNote(_saver);
            if (saved != null) _app.Toast(saved);
            if (_finishedScore.HasValue) Feedback.AskGame(_app, _title ?? _playingName);
        }
    }
}
