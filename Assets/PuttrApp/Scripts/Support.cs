// Support in the app (docs/support/support-plan.md): a Player's conversations with Puttr Support.
//
//   GET  /support/tickets                    {tickets, unread}
//   POST /support/tickets                    {source: hole_warning | connect_card | camera_check, message?, context}
//   GET  /support/ticket/:id?after=<id>      {ticket, messages}; marks it read
//   POST /support/ticket/:id/message         {message}, or multipart `file` (+ message)
//   POST /support/ticket/:id/cameraCheck     multipart `file`, greenVersion, ssid (WifiScreen)
//   POST /support/ticket/:id/feedback        {solved: yes | no} and/or {rating: 1-5}
//
// The Caddie is always first (Matt, 2026-12-01): a conversation starts in CaddieScreen, and when the Caddie
// hands off its answer carries a ticketId and the same conversation carries on here with a person. The only
// tickets the app opens itself come from its own problem cards (the hole warning, "Puttr not connected") and
// a camera check sent from Settings. Nothing is said about email, and no reply time is promised.
//
// HelpScreen is the list; SupportThreadScreen is one conversation, built on ChatThread. While a thread is on
// screen it asks for new messages every four seconds; elsewhere a push brings the Player back to it.
using System;
using System.Collections.Generic;
using System.Globalization;
using Puttr;
using UnityEngine;
using UnityEngine.UIElements;

namespace PuttrApp
{
    /// <summary>What a thread shows, apart from the screen (for the tests).</summary>
    public static class SupportMath
    {
        /// <summary>The word in the thread's header. A Player is never told whose turn it is: open, or solved.</summary>
        public static string State(string status) => status == "solved" ? "SOLVED" : "OPEN";

        /// <summary>The line under a conversation's subject in the list.</summary>
        public static string Sub(string status, string preview, DateTime? last, DateTime now)
        {
            if (status == "solved") return "Solved" + (last != null ? " · " + Day(last.Value, now) : "");
            return string.IsNullOrEmpty(preview) ? "Sent to Puttr Support" : preview;
        }

        public static string Day(DateTime at, DateTime now)
        {
            if (at.Date == now.Date) return "Today";
            if (at.Date == now.Date.AddDays(-1)) return "Yesterday";
            return at.ToString(at.Year == now.Year ? "MMM d" : "MMM d, yyyy", CultureInfo.InvariantCulture);
        }

        /// <summary>The speaker line over a run of their messages.</summary>
        public static string Speaker(string sender, string name)
        {
            if (sender == "caddie") return "Caddie";
            return (string.IsNullOrEmpty(name) ? "Puttr Support" : name + " · Puttr Support");
        }

        /// <summary>The line the API writes when the Caddie hands off: the thread shows its card there.</summary>
        public static bool IsHandoff(string kind, string body) => kind == "event" && (body ?? "").StartsWith("Caddie handed off", StringComparison.Ordinal);

        /// <summary>"Did that fix it?" is asked once: on a solved conversation the Player has not answered.</summary>
        public static bool AsksIfFixed(string status, string answer) => status == "solved" && string.IsNullOrEmpty(answer);

        /// <summary>A camera check that is still wanted (the card keeps its button until one is sent).</summary>
        public static bool Wanted(string kind, string request, string state) => kind == "request" && request == "camera_check" && state != "done";

        /// <summary>The newest message id in a batch, for the next "after".</summary>
        public static int Newest(int last, IEnumerable<object> messages)
        {
            foreach (object m in messages) last = Mathf.Max(last, J.Int(m, "id"));
            return last;
        }
    }

    public static class Support
    {
        public static List<object> Tickets = new List<object>();
        public static int Unread;
        public static event Action Changed;
        static float _at = -100f;
        static string _for;

        /// <summary>The Player's conversations. Kid profiles have none (their chat is off; the account owner handles support).</summary>
        public static void Load(Action done = null)
        {
            App app = App.I;
            if (app == null || app.Profile == null || Kid.IsKid(app.Profile)) { done?.Invoke(); return; }
            _at = Time.realtimeSinceStartup; _for = Auth.Uid;
            App.Run(Api.Get("/support/tickets", data =>
            {
                Tickets = J.List(J.Get(data, "tickets"));
                Unread = J.Int(data, "unread");
                Changed?.Invoke();
                done?.Invoke();
            }, _ => done?.Invoke()));
        }

        /// <summary>Loads again when what is held is another Player's, or older than a quarter of a minute (a push just came in).</summary>
        public static void Freshen()
        {
            if (_for != Auth.Uid) { Tickets = new List<object>(); Unread = 0; }
            if (_for != Auth.Uid || Time.realtimeSinceStartup - _at > 15f) Load();
        }

        /// <summary>"Need help?": the list once the Player has a conversation, straight to the Caddie until then.</summary>
        public static void Open(App app)
        {
            if (_for == Auth.Uid && Tickets.Count > 0) app.Push(new HelpScreen(app));
            else app.Push(new CaddieScreen(app));
        }

        /// <summary>What the team is told without asking: the app, the phone, and the Puttr as it is now.</summary>
        public static Dictionary<string, object> Context()
        {
            var c = new Dictionary<string, object>
            {
                { "app", "puttr2" }, { "appVersion", Application.version }, { "platform", Application.platform.ToString() },
                { "device", SystemInfo.deviceModel }, { "os", SystemInfo.operatingSystem },
            };
            PuttrConsole console = Green.Peek;
            if (console == null) { c["connected"] = false; return c; }
            c["connected"] = console.Online;
            if (console.Link != null) c["link"] = console.Link;
            string version = console.Bluetooth != null && console.Bluetooth.Connected ? console.Bluetooth.Version : console.Version;
            if (!string.IsNullOrEmpty(version)) c["firmware"] = version;
            if (console.useBluetooth && console.Bluetooth != null) c["bluetooth"] = console.Bluetooth.State.ToString();
            if (console.HasHole)
            {
                c["hole"] = new List<object> { (double)Mathf.Round(console.Hole.X), (double)Mathf.Round(console.Hole.Y), (double)Mathf.Round(console.Hole.Diameter) };
                c["holeAssumed"] = console.HoleIsAssumed;
                c["holeInRange"] = console.HoleCalibrated;
            }
            return c;
        }

        /// <summary>"Message support" on one of the app's own problem cards: opens (or adds to) that problem's conversation.</summary>
        public static void FromProblem(App app, string source)
        {
            if (Kid.IsKid(app.Profile)) { app.Toast("Support is on the account owner's profile."); return; }
            Analytics.Track("support_opened", new Dictionary<string, object> { { "source", source } });
            App.Run(Api.Post("/support/tickets", new Dictionary<string, object> { { "source", source }, { "context", Context() } }, data =>
            {
                string id = J.Str(J.Get(data, "ticket"), "id");
                if (id.Length == 0) { app.Toast("Could not reach Puttr Support. Try again."); return; }
                Load();
                app.Push(new SupportThreadScreen(app, id));
            }, _ => app.Toast("Could not reach Puttr Support. Try again.")));
        }

        /// <summary>A small unread mark that keeps itself current (the Settings help bar).</summary>
        public static VisualElement Dot()
        {
            VisualElement dot = Ui.Box("sup-dot");
            void Show() => dot.style.display = Unread > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            Show();
            dot.RegisterCallback<AttachToPanelEvent>(_ => { Changed += Show; Show(); });
            dot.RegisterCallback<DetachFromPanelEvent>(_ => Changed -= Show);
            return dot;
        }
    }

    /// <summary>Help: the Player's conversations, and the way to start one (the Caddie).</summary>
    public sealed class HelpScreen : AppScreen
    {
        readonly App _app;
        readonly VisualElement _body;

        public HelpScreen(App app)
        {
            _app = app;
            Root = Page.Make(app, "Help", out _body);
            Page.Foot(app, _body, Ui.Button("Ask the Caddie", () => app.Push(new CaddieScreen(app))));
            Draw();
        }

        public override void Shown() => Support.Load(Draw);

        void Draw()
        {
            _body.Clear();
            _body.Add(Ui.Section("Your conversations"));
            if (Support.Tickets.Count == 0) _body.Add(Page.Note("Nothing yet. Ask the Caddie, and if it can't fix it a person from Puttr Support replies here."));
            else
            {
                var rows = new List<VisualElement>();
                DateTime now = DateTime.Now;
                foreach (object t in Support.Tickets)
                {
                    string id = J.Str(t, "id");
                    bool unread = J.Int(t, "unread") > 0;
                    DateTime? last = ProfileMath.Date(t, "lastMessageAt")?.ToLocalTime();
                    VisualElement words = Ui.Box("grow sup-words",
                        Ui.Text(J.Str(t, "subject", "Support"), "set-title sup-clip", Ui.Bold),
                        Ui.Text(SupportMath.Sub(J.Str(t, "status"), J.Str(t, "lastMessagePreview"), last, now), "set-sub sup-clip", Ui.Medium));
                    VisualElement right = unread ? (VisualElement)Ui.Caps("New reply", "caps sup-new") : Ui.Icon("CaretRight", 16, Ui.Faint);
                    rows.Add(Ui.Box("set-row", words, right).OnTap(() => _app.Push(new SupportThreadScreen(_app, id))));
                }
                _body.Add(Rows.Card(rows.ToArray()));
            }
            _body.Add(Ui.Section("Your Puttr"));
            _body.Add(Rows.Card(
                Rows.Row("FilmReel", "Setup guide", () => SetupGuide.Play(Root)),
                Rows.Row("VideoCamera", "Camera check", () => _app.Push(new WifiScreen(_app)))));
        }
    }

    /// <summary>One conversation with Puttr Support.</summary>
    public sealed class SupportThreadScreen : AppScreen
    {
        const int PollMs = 4000;

        readonly App _app;
        readonly string _id;
        readonly ChatThread _thread;
        readonly Label _state;
        readonly HashSet<int> _seen = new HashSet<int>();
        readonly List<(VisualElement card, int messageId)> _asks = new List<(VisualElement, int)>();
        object _ticket;
        VisualElement _fixed;
        int _last, _sending;
        bool _asking, _loaded, _handoff;   // _handoff: the hand-off card is waiting for the Caddie's closing line

        public SupportThreadScreen(App app, string ticketId)
        {
            _app = app;
            _id = ticketId;
            _thread = new ChatThread(null, null, "Message Puttr Support", Send, null, PhotoPicker.Supported ? Attach : (Action)null);
            _thread.Append(Ui.Box("chat-loading", Spinner.Big()));
            VisualElement header = Ui.Header("Support", app.Pop);
            _state = Ui.Caps("", "caps sup-state");
            header.Q(className: "back-balance")?.Add(_state);
            Root = Ui.Box("chat-screen", header, _thread.Root);
            Root.schedule.Execute(() => { if (_loaded && _app.Front == this && !Fixtures.On) Ask(); }).Every(PollMs);
        }

        public override void Shown() => Ask();
        public override void Hidden() => _thread.Blur();

        // ── Reading ──────────────────────────────────────────────────────────

        void Ask()
        {
            if (_asking || _sending > 0) return;
            _asking = true;
            App.Run(Api.Get("/support/ticket/" + _id + (_last > 0 ? "?after=" + _last : ""), data =>
            {
                _asking = false;
                if (!_loaded) { _loaded = true; _thread.Clear(); }
                Take(data);
            }, _ =>
            {
                _asking = false;
                if (_loaded) return;   // a poll that missed: the next one tries again
                _thread.Clear();
                _thread.Card(Ui.Box("card", Ui.Text("Could not load this conversation. Check your connection and open it again.", "body-2", Ui.Regular)));
            }));
        }

        void Take(object data)
        {
            bool hadUnread = J.Int(_ticket, "unread") > 0 || Support.Unread > 0;
            _ticket = J.Get(data, "ticket") ?? _ticket;
            List<object> messages = J.List(J.Get(data, "messages"));
            bool added = false;
            foreach (object m in messages)
            {
                int id = J.Int(m, "id");
                if (id > 0 && !_seen.Add(id)) continue;
                Show(m);
                added = true;
            }
            if (_handoff) { _handoff = false; _thread.Card(Handoff()); }
            _last = SupportMath.Newest(_last, messages);
            Settle();
            if (added) _thread.ToEnd();
            if (hadUnread) { Support.Load(); Inbox.Load(); }   // reading it cleared the count and its bell entry
        }

        // The header's word, the camera check cards, and "Did that fix it?", as the conversation stands now.
        void Settle()
        {
            string status = J.Str(_ticket, "status");
            _state.text = SupportMath.State(status);
            _thread.Placeholder = status == "solved" ? "Message to reopen" : "Message Puttr Support";
            _fixed?.RemoveFromHierarchy();
            _fixed = null;
            if (SupportMath.AsksIfFixed(status, J.Str(_ticket, "solvedAnswer")) || (status == "solved" && J.Int(_ticket, "rating") == 0))
            {
                _fixed = Fixed();
                _thread.Card(_fixed);
            }
        }

        void Show(object m)
        {
            string sender = J.Str(m, "sender"), kind = J.Str(m, "kind"), body = J.Str(m, "body");
            object data = J.Get(m, "data");
            DateTime at = ChatUi.At(m, "created_at");
            bool mine = sender == "player";
            string who = mine ? null : SupportMath.Speaker(sender, J.Str(m, "senderName"));
            Func<VisualElement> face = sender == "caddie" ? CaddieScreen.Face : (Func<VisualElement>)(() => Ui.Avatar(J.Str(m, "senderName", "Puttr Support"), J.Str(m, "senderPhoto")));
            // The hand-off card sits under the Caddie's closing line ("I've passed this to the team"), which the API
            // stores just after the hand-off itself.
            if (_handoff)
            {
                _handoff = false;
                if (sender == "caddie" && kind == "text") { Say(false, body, at, who, face); _thread.Card(Handoff()); return; }
                _thread.Card(Handoff());
            }
            switch (kind)
            {
                case "event":
                    if (SupportMath.IsHandoff(kind, body)) _handoff = true;
                    else _thread.Event(body + " · " + at.ToString("h:mm tt", CultureInfo.InvariantCulture));
                    return;
                case "image":
                    _thread.Picture(mine, J.Str(data, "url"), null, at, who, face);
                    if (body.Length > 0) Say(mine, body, at, who, face);
                    return;
                case "camera_check":
                    _thread.Picture(mine, J.Str(data, "url"), "Camera check · " + at.ToString("h:mm tt", CultureInfo.InvariantCulture), at, who, face);
                    foreach ((VisualElement card, int _) in _asks) Answered(card);
                    _asks.Clear();
                    return;
                case "request":
                    if (body.Length > 0) Say(false, body, at, who, face);
                    VisualElement ask = CameraAsk(SupportMath.Wanted(kind, J.Str(data, "request"), J.Str(data, "state")));
                    if (SupportMath.Wanted(kind, J.Str(data, "request"), J.Str(data, "state"))) _asks.Add((ask, J.Int(m, "id")));
                    _thread.Card(ask);
                    return;
                default:
                    if (body.Length > 0) Say(mine, body, at, who, face);
                    return;
            }
        }

        void Say(bool mine, string text, DateTime at, string who, Func<VisualElement> face)
        {
            if (mine) _thread.Mine(text, at, true);
            else _thread.Theirs(text, at, who, face);
        }

        // ── The cards ────────────────────────────────────────────────────────

        static VisualElement Handoff() => Ui.Box("card",
            Ui.Caps("Sent to Puttr Support", "caps caps-green"),
            Ui.Text("A person will reply right here as soon as possible. We'll send you a notification.", "body-2", Ui.Regular).Margin(8),
            Ui.Caps("Shared with the team").Margin(12),
            Ui.Text("This chat, your app and phone, and your Puttr's firmware and last hole reading.", "body-2 sup-faint", Ui.Regular).Margin(4));

        VisualElement CameraAsk(bool wanted)
        {
            VisualElement card = Ui.Box("card",
                Ui.Caps("Camera check", "caps caps-green"),
                Ui.Text("Sends one picture from your Puttr's camera to this conversation. Stand clear of the mat first.", "body-2", Ui.Regular).Margin(8));
            if (wanted) card.Add(Ui.Button("Send camera check", () => _app.Push(new WifiScreen(_app, _id))).Margin(12));
            else Answered(card);
            return card;
        }

        static void Answered(VisualElement card)
        {
            VisualElement button = card.Q(className: "btn");
            button?.RemoveFromHierarchy();
            if (card.Q(className: "sup-sent") == null) card.Add(Ui.Caps("Sent", "caps sup-sent").Margin(12));
        }

        // "Did that fix it?" and the stars, once an admin has solved it.
        VisualElement Fixed()
        {
            VisualElement card = Ui.Box("card");
            if (SupportMath.AsksIfFixed(J.Str(_ticket, "status"), J.Str(_ticket, "solvedAnswer")))
            {
                card.Add(Ui.Caps("Did that fix it?", "caps caps-green"));
                card.Add(Ui.Box("row sup-pair",
                    Ui.Secondary("Yes", () => Feed(new Dictionary<string, object> { { "solved", "yes" } })),
                    Ui.Box("sup-gap"),
                    Ui.Secondary("Not yet", () => Feed(new Dictionary<string, object> { { "solved", "no" } }))).Margin(12));
            }
            if (J.Int(_ticket, "rating") == 0)
            {
                card.Add(Ui.Caps("Rate the help").Margin(card.childCount > 0 ? 16 : 0));
                VisualElement row = Ui.Box("row sup-stars");
                var stars = new List<Feedback.Star>();
                for (int i = 1; i <= 5; i++)
                {
                    int value = i;
                    var star = new Feedback.Star();
                    star.OnTap(() =>
                    {
                        for (int s = 0; s < stars.Count; s++) stars[s].On = s < value;
                        Feed(new Dictionary<string, object> { { "rating", (double)value } }, false);
                    });
                    stars.Add(star);
                    row.Add(star);
                }
                card.Add(row.Margin(8));
            }
            return card;
        }

        void Feed(Dictionary<string, object> body, bool settle = true)
        {
            App.Run(Api.Post("/support/ticket/" + _id + "/feedback", body, data =>
            {
                _ticket = J.Get(data, "ticket") ?? _ticket;
                if (body.ContainsKey("rating")) _app.Toast("Thanks for the rating.");
                if (settle) { Settle(); Ask(); }
                Support.Load();
            }, _ => _app.Toast("Could not save that. Try again.")));
        }

        // ── Writing ──────────────────────────────────────────────────────────

        void Send(string message) => Post(message, _thread.Mine(message, DateTime.Now));

        void Post(string message, ChatThread.Sent sent)
        {
            _sending++;
            sent.Sending();
            App.Run(Api.Post("/support/ticket/" + _id + "/message", new Dictionary<string, object> { { "message", message } }, data =>
            {
                _sending--;
                int id = J.Int(data, "id");
                if (id > 0) { _seen.Add(id); _last = Mathf.Max(_last, id); }
                sent.Delivered();
                bool reopened = J.Str(_ticket, "status") == "solved";
                _ticket = J.Get(data, "ticket") ?? _ticket;
                Settle();
                if (reopened) Ask();
            }, _ => { _sending--; sent.Failed(() => Post(message, sent)); }));
        }

        void Attach()
        {
            PhotoPicker.Pick(path =>
            {
                if (string.IsNullOrEmpty(path)) return;
                _app.Toast("Sending your photo...");
                _sending++;
                App.Run(Form.UploadPhoto(path, "/support/ticket/" + _id + "/message", "file", answer =>
                {
                    _sending--;
                    if (answer == null) { _app.Toast("Could not send the photo. Try again."); return; }
                    Ask();   // the picture comes back as a message, from where it was stored
                }));
            });
        }
    }
}
