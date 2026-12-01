// Versus: a 1v1 played in turns (puttr-app components/versus). The challenger picks a friend and a
// game and plays first; the friend plays the same putts against that round, putt by putt (VersusMatch.cs).
// Nothing to accept: a challenge is taken by playing it. The API scores both turns and says who won.
//
//   POST /versus/create {gameId, challengedUserId, duration 1D|3D|1W, message}   -> the row (id, seed)
//   GET  /versus/inbox                     {sent, received}, each row from the viewer's side
//   GET  /versus/:id                       {versus, challengerPutts, challengedPutts}
//   POST /versus/:id/complete {userGameId, tape} after each turn's game is over (GameBridge, Rounds.cs)
//
// The challenged Player hears nothing until the first round is in (the API sends the push then, and keeps the
// row out of their inbox until then). The first Player's score is sealed: the answering Player sees it putt by
// putt as they play, and the first Player sees the result by opening the match (Seen).
//
// Puttr Club members only, to send and to answer (Matt, 2026-11-27). Off for Kid profiles.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace PuttrApp
{
    public static class VersusMath
    {
        public static bool Done(object row) { string s = J.Str(row, "status"); return s == "COMPLETE" || s == "EXPIRED"; }

        /// <summary>The app's "my turn": the challenger until they have played, then the one challenged until they have.</summary>
        public static bool MyTurn(object row) => MyTurn(row, Auth.Uid);

        public static bool MyTurn(object row, string me)
        {
            if (Done(row)) return false;
            bool challenger = J.Str(row, "challengerId") == me;
            bool first = J.Str(row, "challengerUserGameId").Length > 0 && J.Str(row, "challengerUserGameId") != "0";
            bool second = J.Str(row, "challengedUserGameId").Length > 0 && J.Str(row, "challengedUserGameId") != "0";
            return challenger ? !first : first && !second;
        }

        public static string Outcome(object row, out Color colour)
        {
            colour = Ui.Faint;
            if (J.Str(row, "status") != "COMPLETE") return null;
            bool challenger = J.Str(row, "challengerId") == Auth.Uid;
            double mine = J.Num(row, challenger ? "challengerScore" : "challengedScore"), theirs = J.Num(row, challenger ? "challengedScore" : "challengerScore");
            string winner = J.Str(row, "winnerId");
            string score = Fmt(mine) + "–" + Fmt(theirs);
            if (winner.Length == 0) { colour = Ui.Amber; return "Tied " + score; }
            if (winner == Auth.Uid) { colour = Ui.Bright; return "You won " + score; }
            colour = Ui.Red;
            return "You lost " + score;
        }

        public static string Left(object row)
        {
            DateTime? ends = ProfileMath.Date(row, "expiresAt");
            if (ends == null) return "";
            TimeSpan left = ends.Value - DateTime.UtcNow;
            if (left.TotalSeconds <= 0) return "";
            return (left.TotalDays >= 1 ? (int)left.TotalDays + "d" : left.TotalHours >= 1 ? (int)left.TotalHours + "h" : Math.Max(1, (int)left.TotalMinutes) + "m") + " left";
        }

        public static string Fmt(double v) => v.ToString(v % 1 == 0 ? "#,0" : "#,0.#", CultureInfo.InvariantCulture);

        /// <summary>The challenger's own challenge before their round is in: not sent yet.</summary>
        public static bool Draft(object row) => !Done(row) && (J.Str(row, "challengerUserGameId").Length == 0 || J.Str(row, "challengerUserGameId") == "0");

        // A finished match's result is sealed until this Player has opened it (or watched it happen, as the Player
        // who answered did). Kept on the device: a match seen on another device is revealed again there.
        static string SeenKey(string id) => "app2.versus.seen." + Auth.Uid + "." + id;
        public static bool Seen(string id) => string.IsNullOrEmpty(id) || PlayerPrefs.GetInt(SeenKey(id), 0) == 1;
        /// <summary>Seen on this device, or on another (the row's own seen time for this Player's side).</summary>
        public static bool Seen(object row)
        {
            if (Seen(J.Str(row, "id"))) return true;
            return J.Str(row, J.Str(row, "challengerId") == Auth.Uid ? "challengerSeenAt" : "challengedSeenAt").Length > 0;
        }
        /// <param name="tell">Tell the API too (POST /versus/:id/seen), so the match is revealed on every device.</param>
        public static void MarkSeen(string id, bool tell = true)
        {
            if (string.IsNullOrEmpty(id) || Seen(id)) return;
            PlayerPrefs.SetInt(SeenKey(id), 1);
            PlayerPrefs.Save();
            if (tell && !Fixtures.On) App.Run(Api.Post("/versus/" + id + "/seen", new Dictionary<string, object>(), _ => { }, _ => { }));
        }
        /// <summary>A finished match this Player has not opened: its result is not shown anywhere yet.</summary>
        public static bool Sealed(object row) => J.Str(row, "status") == "COMPLETE" && !Seen(row);

        /// <summary>A rematch, or a first challenge from the Rivals strip: the setup page with the Player picked, so it
        /// goes with a message and a call-out like any other challenge.</summary>
        public static void Rematch(App app, object game, string opponent, string name, string photo)
        {
            var friend = new Dictionary<string, object> { { "displayName", name }, { "photoURL", photo } };
            Club.Require(app, "Versus", () => app.Push(new VersusSetupScreen(app, game, opponent, friend)));
        }

        /// <summary>The finished matches between this Player and another, from this Player's side.</summary>
        public static void Record(List<object> rows, string them, string me, out int won, out int lost, out int tied)
        {
            won = lost = tied = 0;
            foreach (object r in rows)
            {
                if (J.Str(r, "status") != "COMPLETE") continue;
                string other = J.Str(r, "challengerId") == me ? J.Str(r, "challengedId") : J.Str(r, "challengerId");
                if (other != them) continue;
                string winner = J.Str(r, "winnerId");
                if (winner.Length == 0) tied++; else if (winner == me) won++; else lost++;
            }
        }

        /// <summary>
        /// A game a Player can challenge another to: any game on the Play tab that ends in a score a Player makes on
        /// their own, where the higher score wins (the API picks the winner that way). So: not the retired Standard
        /// and Streak catalogue or a custom game, not Practice or Compare, not a game for two or more only, not a
        /// sensor game (the other Player may have no sensor), and not one where the lower score wins. (Matt,
        /// 2026-11-24: "all the games in the play tab that have a final score... remove the legacy games".)
        /// </summary>
        public static bool Eligible(object game)
        {
            string type = J.Str(game, "gameType").ToUpperInvariant();
            if (type == "STANDARD" || type == "STREAK") return false;
            if (type == FreePuttScreen.GameType || type == "FITTING" || type == "LAB" || type == "ASSESSMENT" || type == "FULLWORKOUT") return false;
            if (J.Str(game, "gameCat") == "SENSOR") return false;
            if (J.Str(game, "leaderboardOrder") == "asc") return false;
            int who = J.Int(game, "multiPlayer");
            if (who != 0 && who != 3) return false;   // 1 and 2 are for two or more only
            if (GameBridge.Retired(game) || !GameBridge.Playable(game)) return false;
            RuleGame rules = RuleCatalog.Make(game);
            return rules == null || (!rules.LowerIsBetter && rules.MinPlayers <= 1);
        }

        /// <summary>The games to offer, as the Play tab lists them: the catalogue and the arcade's own, most played first.</summary>
        public static List<object> Games(List<object> catalogue)
        {
            var all = new List<object>(catalogue ?? new List<object>());
            foreach (object extra in ArcadeExtras.All)
                if (!all.Exists(g => J.Str(g, "gameType") == J.Str(extra, "gameType"))) all.Add(extra);
            List<object> games = all.FindAll(Eligible);
            games.Sort((x, y) => J.Num(y, "last30").CompareTo(J.Num(x, "last30")));
            return games;
        }

        /// <summary>Plays this Player's turn of a match: the match is read for the round it answers (GET /versus/:id),
        /// the game's own row is found in the catalogue (a Versus row only names it), then it plays as it does from
        /// the Play tab, with the turn's score sent when it is over.</summary>
        public static void Play(App app, object row)
        {
            string id = J.Str(row, "id");
            App.Run(Api.Get("/versus/" + id, detail => Play(app, J.Str(row, "gameId"), VersusTurn.From(detail, Auth.Uid), J.Get(row, "game")),
                _ => app.Toast("Could not load the match. Check your connection.")));
        }

        public static void Play(App app, string gameId, VersusTurn turn, object fallback)
        {
            App.Run(Api.Kept("/games/ALL", data =>
            {
                var all = new List<object>(J.List(data));
                all.AddRange(ArcadeExtras.All);
                object game = all.Find(g => J.Str(g, "id") == gameId) ?? fallback;
                if (game == null || !GameBridge.Playable(game)) { app.Toast("That game is not in this build yet."); return; }
                // Under -app2HoldPlay (Api.Held: /versus/) the turn can be played, but its score will not reach the opponent.
                if (Api.Holds("/versus/")) app.Toast(Api.NotSaved + ": your turn will not be sent.");
                app.Games.PlayVersus(game, turn);
            }, _ => app.Toast("Could not load the game. Check your connection.")));
        }

        /// <summary>Opens a row: the Player who answers sees the matchup first, the challenger's unplayed round plays,
        /// anything else shows the match.</summary>
        public static void Open(App app, object row)
        {
            if (!MyTurn(row)) { app.Push(new VersusResultsScreen(app, J.Str(row, "id"))); return; }
            if (J.Str(row, "challengerId") == Auth.Uid) Club.Require(app, "Versus", () => Play(app, row));
            else app.Push(new VersusMatchScreen(app, row));
        }
    }

    public sealed class VersusInboxScreen : AppScreen
    {
        readonly App _app;
        readonly VisualElement _body;

        public VersusInboxScreen(App app)
        {
            _app = app;
            Root = Page.Make(app, "Versus", out _body);
            _body.Add(Page.Loading());
        }

        public override void Shown()
        {
            if (Kid.Blocked(_app, Kid.Online, _body)) return;
            // A match is filmed, and a TV has no camera: Versus is played on a phone or tablet (Matt, 2026-11-27).
            if (Tv.On) { _body.Clear(); _body.Add(Page.Note("Versus is played on a phone or tablet, where your round is filmed.")); return; }
            App.Run(Api.Get("/versus/inbox", data =>
            {
                var rows = new List<object>();
                foreach (object r in J.List(J.Get(data, "sent"))) { if (r is Dictionary<string, object> d) d["sent"] = true; rows.Add(r); }
                rows.AddRange(J.List(J.Get(data, "received")));
                Draw(rows);
            }, _ => { _body.Clear(); _body.Add(Page.Note("Could not load your Versus games.")); }));
        }

        void Draw(List<object> rows)
        {
            _body.Clear();
            _body.Add(Ui.Box("pad", Ui.Button("Challenge a Player", () => Club.Require(_app, "Versus", () => _app.Push(new VersusPickerScreen(_app))))));
            if (rows.Count == 0) { _body.Add(Page.Note("No Versus games yet. Challenge a Player to play the same putts and beat your score.")); return; }
            rows.Sort((a, b) => string.CompareOrdinal(J.Str(b, "createdAt"), J.Str(a, "createdAt")));
            Rivals(rows);
            // Two blocks of rows. Each row says where it stands (Your turn, Waiting, the result, Expired), so the
            // headers do not say it again: games still in play (my turn first), then the finished ones.
            // A finished match not opened yet leads, its result still sealed.
            (string title, Predicate<object>[] which)[] sections =
            {
                ("Ready to watch", new Predicate<object>[] { VersusMath.Sealed }),
                ("In play", new Predicate<object>[] { VersusMath.MyTurn, r => !VersusMath.Done(r) && !VersusMath.MyTurn(r) }),
                ("Finished", new Predicate<object>[] { r => J.Str(r, "status") == "COMPLETE" && !VersusMath.Sealed(r), r => J.Str(r, "status") == "EXPIRED" }),
            };
            foreach (var s in sections)
            {
                var mine = new List<object>();
                foreach (Predicate<object> which in s.which) mine.AddRange(rows.FindAll(which));
                if (mine.Count == 0) continue;
                _body.Add(Ui.Section(s.title + "   ·   " + mine.Count));
                VisualElement block = Ui.Box("card vs-list");
                for (int i = 0; i < mine.Count; i++) block.Add(Row(mine[i], i == 0));
                _body.Add(Ui.Box("pad", block));
            }
        }

        // Rivals: the people played most, with the record against each and a rematch.
        void Rivals(List<object> rows)
        {
            var by = new Dictionary<string, List<object>>();
            foreach (object r in rows) { string id = J.Str(r, "opponentId"); if (!by.TryGetValue(id, out List<object> l)) by[id] = l = new List<object>(); l.Add(r); }
            var order = new List<string>(by.Keys);
            order.Sort((a, b) => by[b].Count.CompareTo(by[a].Count));
            if (order.Count == 0) return;
            _body.Add(Ui.Section("Rivals"));
            ScrollView strip = Ui.Scroll(true);
            for (int i = 0; i < Mathf.Min(10, order.Count); i++)
            {
                List<object> games = by[order[i]];
                object latest = games[0];
                int w = 0, l = 0, t = 0;
                foreach (object g in games)
                {
                    if (J.Str(g, "status") != "COMPLETE" || VersusMath.Sealed(g)) continue;
                    string win = J.Str(g, "winnerId");
                    if (win.Length == 0) t++; else if (win == Auth.Uid) w++; else l++;
                }
                string name = J.Str(latest, "opponentName", "A Player");
                Label record = Ui.Caps(w + l + t > 0 ? w + "W · " + l + "L · " + t + "T" : "In progress", "caps center vs-record");
                if (w + l + t > 0) record.style.color = w > l ? Ui.Bright : l > w ? Ui.Red : Ui.Faint;
                string opponent = order[i], gameId = J.Str(latest, "gameId");
                VisualElement card = Ui.Box("card rival-card", Ui.Avatar(name, J.Str(latest, "opponentPhoto"), true), Ui.Text(name, "vs-name vs-name-mid", Ui.Bold), record,
                    Ui.Button(w + l + t > 0 ? "Rematch" : "Challenge", () => VersusMath.Rematch(_app, J.Get(latest, "game") ?? latest, opponent, name, J.Str(latest, "opponentPhoto")), "btn btn-ghost vs-small"));
                card.OnTap(() => _app.Push(new VersusRivalScreen(_app, opponent, name, J.Str(latest, "opponentPhoto"))));
                if (i == 0) card.style.marginLeft = 16;
                strip.Add(card);
            }
            _body.Add(strip);
        }

        // One row of the block: who, the game and which way it went, and on the right where it stands.
        VisualElement Row(object r, bool first)
        {
            string name = J.Str(r, "opponentName", "A Player");
            bool sent = J.Flag(r, "sent") || J.Str(r, "challengerId") == Auth.Uid;
            bool draft = sent && VersusMath.Draft(r);
            VisualElement words = Ui.Box("vs-words", Ui.Text(name, "vs-name", Ui.Bold), Ui.Text(J.Str(r, "gameTitle") + "  ·  " + (draft ? "Not sent yet" : sent ? "Sent" : "Called you out"), "body-2", Ui.Regular));
            if (J.Str(r, "message").Length > 0) words.Add(Ui.Text("\"" + J.Str(r, "message") + "\"", "muted", Ui.Regular));
            VisualElement side = Ui.Box("vs-side");
            string outcome = VersusMath.Outcome(r, out Color colour);
            if (VersusMath.Sealed(r)) side.Add(Ui.Caps("Watch the match", "caps caps-green"));
            else if (outcome != null) { Label o = Ui.Caps(outcome, "caps"); o.style.color = colour; side.Add(o); }
            else if (VersusMath.Done(r)) side.Add(Ui.Caps("Expired", "caps"));
            else
            {
                side.Add(VersusMath.MyTurn(r) ? Ui.Caps(draft ? "Play your round" : "Your turn", "caps caps-green") : Ui.Caps("Waiting", "caps"));
                if (VersusMath.Left(r).Length > 0) side.Add(Ui.Text(VersusMath.Left(r), "muted", Ui.Medium).Margin(4));
            }
            object row = r;
            return Ui.Box(first ? "vs-row vs-row-first" : "vs-row", Ui.Avatar(name, J.Str(r, "opponentPhoto")), words, side).OnTap(() => VersusMath.Open(_app, row));
        }
    }

    public sealed partial class VersusResultsScreen : AppScreen
    {
        readonly App _app;
        readonly VisualElement _body;
        readonly string _id;

        public VersusResultsScreen(App app, string id)
        {
            _app = app;
            _id = id;
            Root = Page.Make(app, "Versus results", out _body);
            _body.Add(Page.Loading());
        }

        public override void Shown() => App.Run(Api.Get("/versus/" + _id, Draw, _ => { _body.Clear(); _body.Add(Page.Note("Could not load this Versus game.")); }));

        void Draw(object data)
        {
            _body.Clear();
            object v = J.Get(data, "versus") ?? data;
            bool challenger = J.Str(v, "challengerId") == Auth.Uid;
            string me = challenger ? "challenger" : "challenged", them = challenger ? "challenged" : "challenger";
            string winner = J.Str(v, "winnerId");
            bool complete = J.Str(v, "status") == "COMPLETE";
            // Sealed: a finished match this Player has not watched yet (the Player who went first), and the first
            // round's score for a Player who has still to answer it.
            bool unwatched = complete && !VersusMath.Seen(v);
            bool toAnswer = !challenger && VersusMath.MyTurn(v);
            string banner = unwatched ? "The match is in" : !complete ? (J.Str(v, "status") == "EXPIRED" ? "Expired" : VersusMath.Draft(v) ? "Not sent yet" : "In progress") : winner.Length == 0 ? "It's a tie" : winner == Auth.Uid ? "You won!" : "You lost";
            _body.Add(Ui.Box("pad", Ui.Box("card center-box", Ui.Title(banner, "title center"), Ui.Text(J.Str(v, "gameTitle", J.Str(J.Get(v, "game"), "title")), "body-2 center", Ui.Regular).Margin(4))));
            List<double> myMarks = VersusTurn.MarksOf(VersusTurn.Tape(v, me + "Tape")), theirMarks = VersusTurn.MarksOf(VersusTurn.Tape(v, them + "Tape"));
            if (unwatched) { Sealed(v, data, me, them, myMarks, theirMarks); return; }
            VisualElement Side(string who, string label)
            {
                string name = label ?? J.Str(v, who + "Name", "Opponent");
                string game = J.Str(v, who + "UserGameId");
                VisualElement card = Ui.Box("card vs-half center-box", Ui.Caps(label != null ? "You" : name, "caps vs-half-name"), Ui.Avatar(name, J.Str(v, who + "Photo"), true).Margin(8),
                    Ui.Num(toAnswer && label == null ? "Sealed" : J.Get(v, who + "Score") != null && game.Length > 0 ? VersusMath.Fmt(J.Num(v, who + "Score")) : "–", toAnswer && label == null ? "num-20 center" : "num-44 center").Margin(8));
                if (game.Length > 0 && game != "0" && !(toAnswer && label == null)) card.Add(Ui.Button("View game", () => _app.Push(new GameViewScreen(_app, game)), "btn btn-ghost vs-small"));
                return card;
            }
            _body.Add(Ui.Box("pad", Ui.Box("row", Side(me, J.Str(_app.Profile, "displayName", "You")), FreePuttScreen.Space(0).Width(12), Side(them, null))).Margin(12));
            if (J.Str(v, "message").Length > 0) _body.Add(Page.Note("\"" + J.Str(v, "message") + "\""));
            // The clips: the challenger's call-out and, once the match is over, the other Player's reply.
            void Tape(string url, string label, string what, bool theirs)
            {
                if (!url.StartsWith("http")) return;
                _body.Add(Ui.Box("pad", VersusTapeBox.Make(_app, Root, _id, url, label, what, theirs)).Margin(12));
            }
            if (complete) Tape(J.Str(v, "replyVideo"), VersusTurn.Short(J.Str(v, "challengedName", "The")) + "'s reply", "reply", challenger);
            if (!toAnswer) Tape(J.Str(v, "introVideo"), VersusTurn.Short(J.Str(v, "challengerName", "The")) + "'s call-out", "intro", !challenger);
            // The whole match again, putt by putt, with both films.
            if (complete) _body.Add(Ui.Box("pad", Ui.Secondary("Watch the match", () => _app.Push(new VersusCutScreen(_app, data)))).Margin(12));
            if (VersusMath.MyTurn(v)) _body.Add(Ui.Box("pad", Ui.Button(challenger ? "Play your round" : "Play the match", () => { _app.Pop(); VersusMath.Open(_app, v); })).Margin(12));
            if (toAnswer) return;   // the first round's putts stay sealed with its score
            VisualElement cells = VersusTurn.Cells(VersusTurn.Short(J.Str(v, them + "Name", "Them")), theirMarks, "You", myMarks);
            if (cells != null) { _body.Add(Ui.Section("The match")); _body.Add(Ui.Box("pad", Ui.Box("card", cells))); }
            if (complete)
            {
                string opponent = J.Str(v, them + "Id");
                _body.Add(Ui.Box("pad", Ui.Button("Rematch", () => VersusMath.Rematch(_app, J.Get(v, "game") ?? v, opponent, J.Str(v, them + "Name", "A Player"), J.Str(v, them + "Photo")))).Margin(12));
            }
            // Putt by putt: mine against theirs, matched by distance.
            List<object> mine = J.List(J.Get(data, me + "Putts")), theirs = new List<object>(J.List(J.Get(data, them + "Putts")));
            if (mine.Count + theirs.Count == 0) return;
            // Putt by putt: each putt's two compact PuttCards side by side, yours then theirs, each opening its detail.
            if (PuttCards.Sheet != null && !Root.styleSheets.Contains(PuttCards.Sheet)) Root.styleSheets.Add(PuttCards.Sheet);
            _body.Add(Ui.Section("Putt by putt"));
            VisualElement list = Ui.Box("pc-list");
            string theirName = J.Str(v, them + "Name", "Opponent").ToUpperInvariant();
            int n = Mathf.Max(mine.Count, theirs.Count);
            for (int i = 0; i < n; i++)
            {
                object a = i < mine.Count ? mine[i] : null;
                object b = null;
                if (a != null) { b = theirs.Find(p => J.Int(p, "distance") == J.Int(a, "distance")); if (b != null) theirs.Remove(b); }
                else if (theirs.Count > 0) { b = theirs[0]; theirs.RemoveAt(0); }
                VisualElement Half(object p, string who, string classes) => Ui.Box(classes, Ui.Text(who, "pc-side-who", Ui.Bold), p != null ? PuttCards.Card(p, i, Root, null, true) : Ui.Box("pc-card pc-compact pc-none", Ui.Text("–", "pc-break", Ui.Regular)));
                list.Add(Ui.Text("PUTT " + (i + 1), "kick pc-pair-head", Ui.Bold));
                list.Add(Ui.Box("pc-pair", Half(a, "YOU", "pc-side pc-side-left"), Half(b, theirName, "pc-side")));
            }
            _body.Add(Ui.Box("pad", list));
        }
    }

    // (VersusResultsScreen continues: the sealed match)
    public sealed partial class VersusResultsScreen
    {
        /// <summary>A finished match not watched yet: both scores start at nothing, and Reveal plays the match back a
        /// putt at a time, each Player's running score and the putts that scored, to the result.</summary>
        void Sealed(object v, object data, string me, string them, List<double> myMarks, List<double> theirMarks)
        {
            string theirName = VersusTurn.Short(J.Str(v, them + "Name", "Them"));
            double mine = J.Num(v, me + "Score"), theirs = J.Num(v, them + "Score");
            int length = Mathf.Max(myMarks.Count, theirMarks.Count);
            Label myScore = Ui.Num("–", "num-44 center"), theirScore = Ui.Num("–", "num-44 center"), putt = Ui.Caps("Sealed", "caps center");
            VisualElement cells = new VisualElement();
            _body.Add(Ui.Box("pad", Ui.Box("row",
                Ui.Box("card vs-half center-box", Ui.Caps("You", "caps vs-half-name"), myScore.Margin(8)), FreePuttScreen.Space(0).Width(12),
                Ui.Box("card vs-half center-box", Ui.Caps(theirName, "caps vs-half-name"), theirScore.Margin(8)))).Margin(12));
            _body.Add(Ui.Box("pad", Ui.Box("card", putt, cells)).Margin(12));
            VisualElement button = null;
            void Finish() { VersusMath.MarkSeen(_id); Draw(data); }
            void Step(int k)
            {
                if (Root.panel == null) return;   // the page was left part way: the match stays sealed
                if (k > length) { Root.schedule.Execute(Finish).StartingIn(900); return; }
                myScore.text = VersusMath.Fmt(VersusTurn.TheirsAfter(myMarks, mine, k));
                theirScore.text = VersusMath.Fmt(VersusTurn.TheirsAfter(theirMarks, theirs, k));
                putt.text = "PUTT " + k + " OF " + length;
                cells.Clear();
                VisualElement row = VersusTurn.Cells(theirName, theirMarks, "You", myMarks, k);
                if (row != null) cells.Add(row.Margin(12));
                Root.schedule.Execute(() => Step(k + 1)).StartingIn(k == length ? 1300 : 700);
            }
            // With the putts to hand the match is watched (the cut: both films, or the putts on the mat), and the
            // result is its last frame. The score-by-score reveal is what is left for a match with no putts on record.
            bool cut = J.List(J.Get(data, "challengerPutts")).Count + J.List(J.Get(data, "challengedPutts")).Count > 0;
            button = Ui.Button(cut ? "Watch the match" : "Reveal the match", () =>
            {
                if (cut) { _app.Push(new VersusCutScreen(_app, data)); return; }
                button.SetEnabled(false);
                if (length == 0) Finish(); else Step(1);
            });
            _body.Add(Ui.Box("pad", button).Margin(12));
            _body.Add(Ui.Box("pad", Ui.Text(cut || length > 0 ? "The match plays back putt by putt, then the result." : theirName + " has answered. Reveal the result.", "body-2 wrap center", Ui.Medium)).Margin(12));
        }
    }

    /// <summary>Which game to challenge with: the Versus games this build can play, most played first.</summary>
    public sealed class VersusPickerScreen : AppScreen
    {
        /// <param name="friendId">A Player already chosen (a profile's Challenge to Versus): the setup opens with them picked.</param>
        /// <param name="friend">Their profile row, so they can be shown even when you do not follow them.</param>
        public VersusPickerScreen(App app, string friendId = null, object friend = null)
        {
            string name = J.Str(friend, "displayName");
            Root = Page.Make(app, string.IsNullOrEmpty(friendId) ? "Challenge a Player" : "Challenge " + (name.Length > 0 ? name : "a Player"), out VisualElement body);
            body.Add(Ui.Box("pad", Ui.Text("Pick a game. You play first and set the score to beat.", "sub", Ui.Regular)));
            VisualElement list = Ui.Box("pad");
            body.Add(list);
            list.Add(Spinner.Small());
            App.Run(Api.Get("/games/ALL", data =>
            {
                list.Clear();
                List<object> games = VersusMath.Games(J.List(data));
                if (games.Count == 0) { list.Add(Ui.Text("No Versus games are in this build yet.", "sub", Ui.Regular)); return; }
                // The game cards Home and Play use (Matt, 2026-11-24), in a grid.
                VisualElement block = Ui.Box("vs-grid");
                foreach (object each in games)
                {
                    object game = each;
                    block.Add(GameCards.Make(game, GameTags.Skill(game) + " · " + GameTags.Length(game), false, false)
                        .OnTap(() => app.Push(new VersusSetupScreen(app, game, friendId, friend))));
                }
                list.Add(block.Margin(12));
            }));
        }
    }

    /// <summary>The search field over a strip of the Players you follow (Versus and Live setup): typing hides the ones whose name does not match.</summary>
    public static class FriendSearch
    {
        /// <summary>Adds the field and its "no match" line to the box; the caller adds the strip after.</summary>
        public static void Add(VisualElement box, ScrollView row, List<(string name, VisualElement item)> people)
        {
            Label none = Ui.Text("No one you follow has that name.", "sub", Ui.Regular);
            none.style.display = DisplayStyle.None;
            var search = new TextField();
            search.textEdition.placeholder = "Search who you follow...";
            search.textEdition.hidePlaceholderOnFocus = false;
            search.AddToClassList("field");
            search.Face(Ui.Medium);
            search.RegisterValueChangedCallback(change =>
            {
                string asked = change.newValue.Trim();
                int shown = 0;
                foreach (var each in people)
                {
                    bool match = asked.Length == 0 || each.name.IndexOf(asked, StringComparison.OrdinalIgnoreCase) >= 0;
                    each.item.style.display = match ? DisplayStyle.Flex : DisplayStyle.None;
                    if (match) shown++;
                }
                none.style.display = shown == 0 ? DisplayStyle.Flex : DisplayStyle.None;
                row.scrollOffset = Vector2.zero;   // the matches start at the left
            });
            box.Add(search);
            box.Add(none);
        }
    }

    /// <summary>Who to challenge, how long they have, and a message (VersusFriendPicker + VersusOptions).</summary>
    public sealed class VersusSetupScreen : AppScreen
    {
        static readonly string[] Durations = { "1D", "3D", "1W" };
        readonly App _app;
        readonly object _game;
        readonly VisualElement _friends;
        readonly TextField _message;
        readonly object _seed;
        string _friend;
        int _duration = 1;

        /// <param name="friendId">Picked already (from a profile's Challenge to Versus).</param>
        /// <param name="friend">That Player's row, shown first in the strip even when you do not follow them.</param>
        public VersusSetupScreen(App app, object game, string friendId = null, object friend = null)
        {
            _app = app;
            _game = game;
            _friend = friendId;
            if (!string.IsNullOrEmpty(friendId))
                _seed = new Dictionary<string, object> { { "userId", friendId }, { "displayName", J.Str(friend, "displayName", "A Player") }, { "photoURL", J.Str(friend, "photoURL") } };
            Root = Page.Make(app, J.Str(game, "title", "Versus"), out VisualElement body);
            _friends = Ui.Box("pad");
            _message = new TextField { maxLength = 100 };
            _message.textEdition.placeholder = "Message (optional)";
            _message.textEdition.hidePlaceholderOnFocus = false;
            _message.AddToClassList("field");
            body.Add(Ui.Section("Who"));
            body.Add(_friends);
            body.Add(Ui.Section("Time to respond"));
            body.Add(Ui.Box("pad", FreePuttScreen.Choice(new[] { "1 day", "3 days", "1 week" }, 1, i => _duration = i)));
            body.Add(Ui.Box("pad", _message.Face(Ui.Medium)).Margin(12));
            body.Add(Ui.Box("pad", Ui.Text("You play first. They hear about it when your round is in, and play the same putts.", "body-2 wrap", Ui.Medium)).Margin(12));
            Page.Foot(app, body, Ui.Button("Let's play", Go));
            _friends.Add(Spinner.Small());
            App.Run(Api.Get("/profile/following/", data => Friends(J.List(data)), _ => Friends(new List<object>())));
        }

        void Friends(List<object> people)
        {
            _friends.Clear();
            // The Player chosen before this page leads the strip (added when they are not someone you follow).
            if (_seed != null && !people.Exists(p => J.Str(p, "userId") == _friend)) people.Insert(0, _seed);
            if (people.Count == 0) { _friends.Add(Ui.Text("Follow Players to challenge them.", "sub", Ui.Regular)); _friends.Add(Ui.Secondary("Find Players", () => _app.Push(new FindPlayersScreen(_app)))); return; }
            // The strip is built once: a tap or a search changes classes on it, so it stays where it was swiped to.
            ScrollView row = Ui.Scroll(true);
            var picks = new List<(string id, string name, VisualElement pick)>();
            foreach (object p in people)
            {
                string id = J.Str(p, "userId"), name = J.Str(p, "displayName", "A Player");
                VisualElement pick = Ui.Box(id == _friend ? "friend friend-on" : "friend", Ui.Avatar(name, J.Str(p, "photoURL"), true), Ui.Text(name, "muted center", Ui.Medium));
                pick.OnTap(() => { _friend = id; foreach (var each in picks) each.pick.EnableInClassList("friend-on", each.id == id); });
                picks.Add((id, name, pick));
                row.Add(pick);
            }
            var names = new List<(string name, VisualElement item)>();
            foreach (var each in picks) names.Add((each.name, each.pick));
            FriendSearch.Add(_friends, row, names);
            _friends.Add(row.Margin(12));
        }

        void Go()
        {
            if (string.IsNullOrEmpty(_friend)) { _app.Toast("Pick who to challenge."); return; }
            App.Run(Send(_app, _game, _friend, Durations[_duration], _message.value.Trim(), true));
        }

        /// <summary>Creates the challenge and starts the challenger's turn.</summary>
        public static System.Collections.IEnumerator Send(App app, object game, string friend, string duration, string message, bool popSetup = false)
        {
            object created = null;
            string failed = null;
            // The call-out's camera starts now, while the challenge is made, so its page does not open on a wait.
            bool film = VersusFilm.CanFilm(app.Profile) && !Api.Holds("/versus/");
            string warm = film ? VersusFilm.Warm() : null;
            var body = new Dictionary<string, object> { { "gameId", J.Str(game, "gameId", J.Str(game, "id")) }, { "challengedUserId", friend }, { "duration", duration }, { "message", string.IsNullOrEmpty(message) ? null : message } };
            yield return Api.Post("/versus/create", body, data => created = data, why => failed = why);
            if (created == null) { if (warm != null) Capture.One.End(); app.Toast(failed == "offline" ? "No connection. Try again." : failed != null && failed.Contains("club_required") ? "Versus is for Puttr Club members." : "Could not send the challenge."); yield break; }
            if (popSetup) app.Pop();
            // Under -app2HoldPlay /versus/create is answered on the device: no challenge exists, so the friend hears nothing.
            if (Api.IsLocal(J.Str(created, "id"))) app.Toast(Api.NotSaved + ": the challenge was not sent.");
            // The challenger plays first: the game as the Play tab plays it. The challenge reaches the other Player
            // when this round's score is sent, at the end.
            VersusTurn turn = VersusTurn.First(created, null);
            string id = turn.Id;
            // A call-out first, for a Player whose rounds are filmed: up to 15 seconds to camera, or Skip. Then the round.
            if (film && !Api.IsLocal(id))
                app.Push(new VersusClipScreen(app, id, false, turn.TheirName, _ => app.Games.PlayVersus(game, turn), warm));
            else { if (warm != null) Capture.One.End(); app.Games.PlayVersus(game, turn); }
        }
    }

    /// <summary>Home's Versus card: games touched in the last week, my turn first.</summary>
    public static class VersusCard
    {
        public static void Fill(App app, VisualElement slot)
        {
            if (J.Flag(app.Profile, "isKid") || Tv.On) return;   // a TV has no camera: Versus is not played there
            App.Run(Api.Get("/versus/inbox", data =>
            {
                slot.Clear();
                var rows = new List<object>(J.List(J.Get(data, "sent")));
                rows.AddRange(J.List(J.Get(data, "received")));
                DateTime week = DateTime.UtcNow.AddDays(-7);
                rows = rows.FindAll(r => J.Str(r, "status") != "EXPIRED" && (ProfileMath.Date(r, "updatedAt") ?? ProfileMath.Date(r, "createdAt") ?? DateTime.MinValue) > week);
                if (rows.Count == 0) return;
                int Rank(object r) => VersusMath.Sealed(r) || VersusMath.MyTurn(r) ? 0 : VersusMath.Done(r) ? 2 : 1;
                rows.Sort((a, b) => Rank(a) != Rank(b) ? Rank(a).CompareTo(Rank(b)) : string.CompareOrdinal(J.Str(b, "createdAt"), J.Str(a, "createdAt")));
                slot.Add(Ui.Section("Versus", "See all", () => app.Push(new VersusInboxScreen(app))));
                ScrollView strip = Ui.Scroll(true);
                for (int i = 0; i < rows.Count; i++)
                {
                    object r = rows[i];
                    string name = J.Str(r, "opponentName", "A Player");
                    string chip = VersusMath.Sealed(r) ? "Watch the match" : VersusMath.MyTurn(r) ? (VersusMath.Draft(r) ? "Play your round" : "Your turn") : VersusMath.Outcome(r, out _) ?? "Waiting";
                    VisualElement card = Ui.Box("card versus-card", Ui.Box("row", Ui.Avatar(name, J.Str(r, "opponentPhoto")), Ui.Box("vs-words", Ui.Text(name, "vs-name", Ui.Bold), Ui.Text(J.Str(r, "gameTitle") + (VersusMath.Done(r) ? "" : "   ·   " + VersusMath.Left(r)), "muted", Ui.Regular))),
                        Ui.Caps(chip, VersusMath.MyTurn(r) || VersusMath.Sealed(r) ? "caps caps-green" : "caps").Margin(12));
                    card.OnTap(() => VersusMath.Open(app, r));
                    if (i == 0) card.style.marginLeft = 16;
                    strip.Add(card);
                }
                slot.Add(strip);
            }));
        }
    }
}
