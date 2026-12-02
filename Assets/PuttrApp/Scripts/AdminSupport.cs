// Support for admins (docs/support/support-plan.md): the queue on Admin's Support tab, and a ticket.
//
//   GET  /admin/support/tickets?view=open|mine|waiting|solved   {view, counts{open, waiting, mine}, tickets}
//   GET  /admin/support/ticket/:id?after=<id>                   {ticket, player, messages}; marks it read for admins
//   POST /admin/support/ticket/:id/message                      {kind: text | note | request, message, request}
//   POST /admin/support/ticket/:id/assign                       {assigneeId | null}
//   POST /admin/support/ticket/:id/status                       {status: solved | open}
//   POST /admin/support/tickets                                 {userId, message}: an admin writes first
//   GET  /admin/support/admins, /admin/support/user/:userId, /admin/support/savedReplies (POST to save, .../savedReply/:id/remove)
//
// Every admin sees every ticket; who a ticket is given to says who is on it and hides nothing. A reply to a
// ticket nobody has takes it. A note is for admins only: the API never sends one to the Player.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace PuttrApp
{
    /// <summary>What the queue and a ticket say, apart from the screens (for the tests).</summary>
    public static class AdminSupportMath
    {
        // No "Mine" view (Matt, 2026-12-01): each row already says who has it.
        public static readonly (string key, string name)[] Views = { ("open", "Needs reply"), ("waiting", "Waiting"), ("solved", "Solved"), ("feedback", "Feedback") };

        /// <summary>The number on a view's chip: how many tickets are in Needs reply or Waiting. Solved has none.</summary>
        public static int ViewCount(string view, object counts) => view == "open" ? J.Int(counts, "open") : view == "waiting" ? J.Int(counts, "waiting") : view == "feedback" ? J.Int(counts, "feedback") : 0;

        /// <summary>A rating as a row says it: "2 OF 5", or "NO RATING" for words alone.</summary>
        public static string Rating(int rating) => rating >= 1 && rating <= 5 ? rating + " OF 5" : "NO RATING";

        /// <summary>How a rating reads: 0 bad (one or two), 1 middling (three), 2 fine (four, five, or none given).</summary>
        public static int RatingLevel(int rating) => rating >= 1 && rating <= 2 ? 0 : rating == 3 ? 1 : 2;

        /// <summary>Where a piece of feedback stands, for the right of its row: answered, seen, or nothing.</summary>
        public static string FeedbackState(object row) => J.Str(row, "ticketId").Length > 0 ? "REPLIED" : J.Flag(row, "handled") ? "DONE" : "";

        /// <summary>The section header over the queue.</summary>
        public static string Title(string view, int count)
        {
            switch (view)
            {
                case "open": return count == 0 ? "Nothing needs a reply" : count + (count == 1 ? " needs a reply" : " need a reply");
                case "waiting": return count + " waiting on the Player";
                case "feedback": return count == 0 ? "Nothing new" : count + " to look at";
                default: return count + " solved";
            }
        }

        /// <summary>How long, short enough for a row: now, 12m, 3h, 2d, then the date.</summary>
        public static string Short(DateTime? thenUtc, DateTime nowUtc)
        {
            if (thenUtc == null) return "";
            TimeSpan gone = nowUtc - thenUtc.Value;
            if (gone.TotalMinutes < 1) return "now";
            if (gone.TotalHours < 1) return (int)gone.TotalMinutes + "m";
            if (gone.TotalDays < 1) return (int)gone.TotalHours + "h";
            if (gone.TotalDays < 30) return (int)gone.TotalDays + "d";
            return thenUtc.Value.ToLocalTime().ToString("MMM d", CultureInfo.InvariantCulture);
        }

        /// <summary>The facts over a ticket's thread, joined with dots: Club, Coach, the phone, the app, the firmware.</summary>
        public static string Facts(bool member, bool coach, object context)
        {
            var parts = new List<string> { member ? "Club" : "Not Club" };
            if (coach) parts.Add("Coach");
            if (J.Str(context, "device").Length > 0) parts.Add(J.Str(context, "device"));
            if (J.Str(context, "appVersion").Length > 0) parts.Add("App " + J.Str(context, "appVersion"));
            if (J.Str(context, "firmware").Length > 0) parts.Add("FW " + J.Str(context, "firmware"));
            return string.Join(" · ", parts);
        }

        /// <summary>What was wrong with the Puttr when the ticket was opened, or null: a hole out of range, or no Puttr connected.</summary>
        public static string Trouble(object context)
        {
            if (context == null) return null;
            List<object> hole = J.List(J.Get(context, "hole"));
            if (hole.Count == 3 && J.Get(context, "holeInRange") is bool inRange && !inRange && !(J.Get(context, "holeAssumed") is bool assumed && assumed))
                return "Hole out of range · x " + Num(hole[0]) + " y " + Num(hole[1]) + " d " + Num(hole[2]);
            if (J.Get(context, "connected") is bool connected && !connected) return "No Puttr connected when sent";
            return null;
        }

        static string Num(object v) => v is double d ? ((int)Math.Round(d)).ToString(CultureInfo.InvariantCulture) : (v ?? "").ToString();

        /// <summary>A flag's colour by its level: red for bad, amber for one to watch (Puttr health, API supportHealthRules).</summary>
        public static bool Bad(object flag) => J.Str(flag, "level") == "bad";

        /// <summary>The Bluetooth line of Puttr health. An app that does not report yet says so: "0 failed" would be a guess.</summary>
        public static string Bluetooth(object health, DateTime nowUtc)
        {
            if (!J.Flag(health, "reporting")) return "Not reported by their app yet";
            DateTime? last = ProfileMath.Date(health, "lastConnectAt");
            int fails = J.Int(health, "fails7");
            string connected = last == null ? "No connect in 30 days" : "Connected " + Short(last, nowUtc) + (Short(last, nowUtc) == "now" ? "" : " ago");
            return connected + " · " + fails + " failed in 7 days";
        }

        /// <summary>"4 in 7 days", "None in 30 days", "2 in 30 days".</summary>
        public static string HoleReads(object health)
        {
            int week = J.Int(health, "holeWarnings7"), month = J.Int(health, "holeWarnings30");
            if (week > 0) return week + " in 7 days";
            return month > 0 ? month + " in 30 days" : J.Flag(health, "reporting") ? "None in 30 days" : "Not reported by their app yet";
        }

        public static string Firmware(object health)
        {
            string have = J.Str(health, "firmware"), latest = J.Str(health, "latestFirmware");
            if (have.Length == 0) return "Not known";
            return J.Flag(health, "firmwareBehind") && latest.Length > 0 ? have + " · " + latest + " is out" : have + (latest == have ? " · latest" : "");
        }

        // ── Orders (puttr-api supportOrdersRules) ───────────────────────────

        /// <summary>Where an order is, in words: "Delivered Nov 12", "In transit", "Not shipped".</summary>
        public static string OrderState(object order)
        {
            string day(string key) { DateTime? d = ProfileMath.Date(order, key); return d == null ? "" : " " + d.Value.ToLocalTime().ToString("MMM d", CultureInfo.InvariantCulture); }
            switch (J.Str(order, "state"))
            {
                case "delivered": return "Delivered" + day("deliveredAt");
                case "in_transit": return "In transit";
                case "shipped": return "Shipped" + day("shippedAt");
                case "part_shipped": return "Part shipped";
                case "not_shipped": return "Not shipped";
                case "no_shipping": return "Nothing to ship";
                case "refunded": return "Refunded";
                case "cancelled": return "Cancelled";
                default: return "";
            }
        }

        /// <summary>An order still to be watched: on its way, or not sent yet.</summary>
        public static bool OrderOpen(string state) => state == "in_transit" || state == "not_shipped" || state == "part_shipped";

        /// <summary>"$499.00", "€39.00", or "39.00 CAD" for a currency with no sign here.</summary>
        public static string Money(object money)
        {
            if (money == null) return "";
            string amount = J.Num(money, "amount").ToString("0.00", CultureInfo.InvariantCulture), currency = J.Str(money, "currency", "USD");
            switch (currency) { case "USD": return "$" + amount; case "EUR": return "€" + amount; case "GBP": return "£" + amount; default: return amount + " " + currency; }
        }

        /// <summary>What was bought, on one line: "Puttr · Puttr Club, 1 year", "2 × Mirror".</summary>
        public static string Items(object order)
        {
            var parts = new List<string>();
            foreach (object i in J.List(J.Get(order, "items"))) parts.Add((J.Int(i, "quantity") > 1 ? J.Int(i, "quantity") + " × " : "") + J.Str(i, "title"));
            return string.Join(" · ", parts);
        }

        /// <summary>The line under the items: the day it was bought and the first tracking number.</summary>
        public static string Shipping(object order)
        {
            DateTime? bought = ProfileMath.Date(order, "createdAt");
            string line = bought == null ? "" : bought.Value.ToLocalTime().ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
            object track = J.List(J.Get(order, "tracking")).Count > 0 ? J.List(J.Get(order, "tracking"))[0] : null;
            if (track != null && J.Str(track, "number").Length > 0) line += (line.Length > 0 ? " · " : "") + (J.Str(track, "company").Length > 0 ? J.Str(track, "company") + " " : "") + J.Str(track, "number");
            return line;
        }

        /// <summary>The order on a ticket's facts: "Order #7812 · Not shipped".</summary>
        public static string OrderFact(object order) => order == null ? null : "Order #" + J.Str(order, "number") + " · " + OrderState(order);

        /// <summary>The Admin tab's name with what is waiting: Admin, Admin (3), Admin (9+).</summary>
        public static string TabName(int open) => open <= 0 ? "Admin" : "Admin (" + (open > 9 ? "9+" : open.ToString()) + ")";

        /// <summary>Whose side of the thread a message is on for an admin: the team's on the right.</summary>
        public static bool Ours(string sender) => sender == "admin";
    }

    public static class AdminSupport
    {
        /// <summary>Tickets needing a reply, for the Support tab's count and the Admin tab's name.</summary>
        public static int Open;
        public static event Action Changed;
        static float _at = -100f;

        public static void Count(int open) { if (open == Open) return; Open = open; Changed?.Invoke(); }

        /// <summary>Reads the count again (a push came in, the app came to the front), at most every quarter minute.</summary>
        public static void Freshen(App app, bool now = false)
        {
            if (app == null || !Adm.IsAdmin(app.Profile)) { Count(0); return; }
            if (!now && Time.realtimeSinceStartup - _at < 15f) return;
            _at = Time.realtimeSinceStartup;
            App.Run(Api.Get("/admin/support/tickets?view=open", d => Count(J.Int(J.Get(d, "counts"), "open")), _ => { }));
        }

        /// <summary>The queue, under Admin's Support tab.</summary>
        public static void Queue(App app, VisualElement into, string view, Action<string> pick, object data)
        {
            into.Clear();
            object counts = J.Get(data, "counts");
            Count(J.Int(counts, "open"));
            int index = Array.FindIndex(AdminSupportMath.Views, v => v.key == view);
            // Needs reply and Waiting carry how many are in them (Matt, 2026-12-01); Solved only grows, so it has none.
            into.Add(Ui.Box("pad", Adm.Scopes(Array.ConvertAll(AdminSupportMath.Views, v => v.name), index, i => pick(AdminSupportMath.Views[i].key),
                i => AdminSupportMath.ViewCount(AdminSupportMath.Views[i].key, counts))));
            if (view == "feedback") { Feedback(app, into, pick, data); return; }
            List<object> rows = J.List(J.Get(data, "tickets"));
            into.Add(Ui.Section(AdminSupportMath.Title(view, rows.Count)));
            if (rows.Count == 0) return;
            VisualElement col = Adm.List();
            DateTime now = DateTime.UtcNow;
            foreach (object r in rows)
            {
                string id = J.Str(r, "id");
                string name = J.Str(r, "playerName", "A Player");
                VisualElement words = Adm.Words(name + (J.Flag(r, "isCoach") ? "  ·  Coach" : ""), J.Str(r, "lastMessagePreview"), J.Str(r, "subject"));
                DateTime? since = ProfileMath.Date(r, "waitingSince") ?? ProfileMath.Date(r, "lastMessageAt");
                string who = J.Str(r, "assigneeName");
                VisualElement right = Ui.Box("sup-right", Ui.Text(AdminSupportMath.Short(since, now), "adm-line", Ui.Medium),
                    who.Length > 0 ? Ui.Text(who, "adm-line sup-who", Ui.Bold) : Ui.Text("Unassigned", "adm-line sup-second", Ui.Medium));
                foreach (object flag in J.List(J.Get(r, "flags")))
                    words.Add(Adm.Status(J.Str(flag, "label").ToUpperInvariant(), AdminSupportMath.Bad(flag) ? Ui.Red : Ui.Amber, "caps sup-wrap sup-flag"));
                VisualElement row = Adm.ListRow(col, Ui.Avatar(name, J.Str(r, "playerPhoto")), words, right);
                if (J.Int(r, "unread") > 0) row.Insert(0, Ui.Box("sup-dot sup-dot-row"));
                row.OnTap(() => app.Push(new AdminTicketScreen(app, id)));
            }
            into.Add(col);
        }

        static Color RatingColour(int rating) { int level = AdminSupportMath.RatingLevel(rating); return level == 0 ? Ui.Red : level == 1 ? Ui.Amber : Ui.Faint; }

        /// <summary>What Players said on the app's feedback card, newest first (puttr-api app_feedback, 90 days). A dot marks
        /// one still to look at: it has words, or three stars or fewer. A tap opens it to answer or mark done.</summary>
        static void Feedback(App app, VisualElement into, Action<string> pick, object data)
        {
            List<object> rows = J.List(J.Get(data, "feedback"));
            into.Add(Ui.Section(AdminSupportMath.Title("feedback", J.Int(J.Get(data, "counts"), "feedback"))));
            if (rows.Count == 0) return;
            VisualElement col = Adm.List();
            DateTime now = DateTime.UtcNow;
            foreach (object r in rows)
            {
                object row = r;
                string name = J.Str(r, "name", "A Player");
                int rating = J.Int(r, "rating");
                VisualElement words = Adm.Words(name, J.Str(r, "comment"), J.Str(r, "about"));
                string state = AdminSupportMath.FeedbackState(r);
                VisualElement right = Ui.Box("sup-right", Ui.Text(AdminSupportMath.Short(ProfileMath.Date(r, "at"), now), "adm-line", Ui.Medium),
                    Adm.Status(AdminSupportMath.Rating(rating), RatingColour(rating), "caps adm-status sup-rating"));
                if (state.Length > 0) right.Add(Ui.Text(state, "adm-line sup-second", Ui.Medium));
                VisualElement line = Adm.ListRow(col, Ui.Avatar(name, J.Str(r, "photo")), words, right);
                if (J.Flag(r, "isNew")) line.Insert(0, Ui.Box("sup-dot sup-dot-row"));
                line.OnTap(() => FeedbackSheet(app, into, row, () => pick("feedback")));
            }
            into.Add(col);
        }

        /// <summary>One piece of feedback in full. Reply opens a conversation in the Player's app with what they said at
        /// the top; Done takes it off the count.</summary>
        static void FeedbackSheet(App app, VisualElement over, object r, Action again)
        {
            string id = J.Str(r, "id"), userId = J.Str(r, "userId"), ticket = J.Str(r, "ticketId"), comment = J.Str(r, "comment"), device = J.Str(r, "device");
            int rating = J.Int(r, "rating");
            VisualElement dim = null;
            VisualElement card = Ui.Box("modal", Ui.Title(J.Str(r, "name", "A Player"), "title-20"),
                Adm.Status(AdminSupportMath.Rating(rating) + "  ·  " + J.Str(r, "about").ToUpperInvariant(), RatingColour(rating), "caps sup-wrap").Margin(8));
            if (comment.Length > 0) card.Add(Ui.Text(comment, "body", Ui.Regular).Margin(12));
            if (device.Length > 0) card.Add(Ui.Text(device, "body-2", Ui.Regular).Margin(8));
            if (ticket.Length > 0)
                card.Add(Ui.Button("Open conversation", () => { dim.RemoveFromHierarchy(); app.Push(new AdminTicketScreen(app, ticket)); }).Margin(16));
            else if (J.Flag(r, "canReply"))
            {
                var field = new TextField { multiline = true, maxLength = 4000 };
                field.textEdition.placeholder = "Your reply";
                field.textEdition.hidePlaceholderOnFocus = false;
                field.AddToClassList("field"); field.AddToClassList("sup-area");
                card.Add(field.Face(Ui.Medium).Margin(16));
                card.Add(Ui.Text("Starts a conversation from Puttr Support. They get a notification and reply in the app.", "body-2", Ui.Regular).Margin(8));
                card.Add(Ui.Button("Reply", () =>
                {
                    string text = field.value.Trim();
                    if (text.Length == 0) return;
                    dim.RemoveFromHierarchy();
                    App.Run(Api.Post("/admin/support/feedback/" + id + "/reply", new Dictionary<string, object> { { "message", text } },
                        d => { again(); string t = J.Str(d, "ticketId"); if (t.Length > 0) app.Push(new AdminTicketScreen(app, t)); },
                        _ => app.Toast("Could not send it. Try again.")));
                }).Margin(12));
            }
            if (ticket.Length == 0 && J.Flag(r, "isNew"))
                card.Add(Ui.Secondary("Mark done", () =>
                {
                    dim.RemoveFromHierarchy();
                    App.Run(Api.Post("/admin/support/feedback/" + id + "/done", new Dictionary<string, object>(), _ => again(), _ => app.Toast("Could not save that. Try again.")));
                }).Margin(8));
            if (userId.Length > 0) card.Add(Ui.Button("Open Player", () => { dim.RemoveFromHierarchy(); app.Push(new AdminUserScreen(app, userId)); }, "btn btn-ghost"));
            card.Add(Ui.Button("Close", () => dim.RemoveFromHierarchy(), "btn btn-ghost"));
            card.RegisterCallback<ClickEvent>(e => e.StopPropagation());
            dim = Ui.Box("modal-dim", card);
            dim.RegisterCallback<ClickEvent>(_ => dim.RemoveFromHierarchy());
            App.Layer(over).Add(dim);
        }

        /// <summary>Puttr health on a Player's admin page: what their Puttr has been doing, from the app's own reports
        /// and their saved putts (puttr-api supportHealth). Flags first, then the last hole reading drawn on the mat's ramp.</summary>
        public static void Health(VisualElement into, object health)
        {
            into.Clear();
            if (health == null) return;
            into.Add(Ui.Section("Puttr health"));
            VisualElement card = Ui.Box("glass adm-card");
            foreach (object flag in J.List(J.Get(health, "flags")))
                card.Add(Adm.Status(J.Str(flag, "label").ToUpperInvariant(), AdminSupportMath.Bad(flag) ? Ui.Red : Ui.Amber, "caps sup-wrap sup-flag-top"));
            object hole = J.Get(health, "lastHole");
            if (hole != null)
            {
                bool inRange = J.Get(hole, "inRange") is bool ok && ok;
                DateTime? at = ProfileMath.Date(hole, "at");
                VisualElement bar = Ui.Box("row sup-hole-bar",
                    Adm.Status(inRange ? "HOLE IN RANGE" : "HOLE OUT OF RANGE", inRange ? Ui.Bright : Ui.Red, "caps"),
                    Ui.Box("grow"),
                    Ui.Caps("x " + J.Int(hole, "x") + " y " + J.Int(hole, "y") + " d " + J.Int(hole, "d") + (at != null ? " · " + AdminSupportMath.Short(at, DateTime.UtcNow) : "")));
                card.Add(Ui.Box("window sup-hole", new HoleView(J.Int(hole, "x"), J.Int(hole, "y"), J.Int(hole, "d"), inRange, J.Get(health, "holeWindow")), bar));
            }
            object putts = J.Get(health, "putts30");
            object check = J.Get(health, "lastCheck");
            string found = string.Join(", ", J.List(J.Get(check, "findings")).ConvertAll(f => f as string ?? ""));
            card.Add(Adm.Row("Bad hole reads", AdminSupportMath.HoleReads(health), J.Int(health, "holeWarnings7") > 0 ? Ui.Amber : (Color?)null));
            card.Add(Adm.Row("Putts affected, 30 days", J.Int(putts, "total") > 0 ? J.Int(putts, "badHole") + " of " + J.Int(putts, "total") : "No putts", J.Int(putts, "badHole") > 0 ? Ui.Amber : (Color?)null));
            card.Add(Adm.Row("Bluetooth", AdminSupportMath.Bluetooth(health, DateTime.UtcNow), J.Int(health, "failsSinceConnect") >= 3 ? Ui.Red : (Color?)null));
            if (J.Int(health, "drops7") > 0) card.Add(Adm.Row("Dropped in a game", J.Int(health, "drops7") + " in 7 days", Ui.Amber));
            card.Add(Adm.Row("Firmware", AdminSupportMath.Firmware(health), J.Flag(health, "firmwareBehind") ? Ui.Amber : (Color?)null));
            card.Add(Adm.Row("Camera check", check == null ? "None sent" : Adm.Ago(check, "at") + (found.Length > 0 ? " · " + found : ""), null));
            card[card.childCount - 1].AddToClassList("adm-last");
            into.Add(Ui.Box("pad", card));
        }

        /// <summary>The circle the Puttr read as the hole, drawn where it was on the mat's ramp: the same picture of the
        /// camera's view a putt's ball path is drawn on (AdminPutts.PathView), with a faint ring where the hole belongs.</summary>
        sealed class HoleView : VisualElement
        {
            // The camera frame is 640 wide; the visible ramp is the middle 475 of it, from the top edge down 350.
            const float CamW = 640f, SeenW = 475f, SeenH = 350f, SeenX = (CamW - SeenW) * 0.5f;
            readonly float _x, _y, _d, _x0 = 270, _x1 = 370, _y0 = 30, _y1 = 170, _d0 = 80, _d1 = 130;
            readonly bool _ok;

            public HoleView(float x, float y, float d, bool ok, object window)
            {
                _x = x; _y = y; _d = d; _ok = ok;
                List<object> wx = J.List(J.Get(window, "x")), wy = J.List(J.Get(window, "y")), wd = J.List(J.Get(window, "d"));
                if (wx.Count == 2 && wx[0] is double a && wx[1] is double b) { _x0 = (float)a; _x1 = (float)b; }
                if (wy.Count == 2 && wy[0] is double c && wy[1] is double e) { _y0 = (float)c; _y1 = (float)e; }
                if (wd.Count == 2 && wd[0] is double f && wd[1] is double g) { _d0 = (float)f; _d1 = (float)g; }
                AddToClassList("sup-hole-view");
                // Drawn on a child, so the ramp's edge cuts off a circle the camera placed partly outside it.
                var canvas = new VisualElement { pickingMode = PickingMode.Ignore };
                canvas.style.position = Position.Absolute;
                canvas.style.left = canvas.style.top = canvas.style.right = canvas.style.bottom = 0;
                canvas.generateVisualContent += Draw;
                Add(canvas);
                RegisterCallback<GeometryChangedEvent>(_ =>
                {
                    float want = Mathf.Round(resolvedStyle.width * SeenH / SeenW);
                    if (want > 0f && Mathf.Abs(resolvedStyle.height - want) > 1f) style.height = want;
                });
            }

            void Draw(MeshGenerationContext context)
            {
                Rect r = context.visualElement.contentRect;
                if (r.width <= 0f) return;
                float k = r.width / SeenW;
                Vector2 To(float px, float py) => new Vector2((px - SeenX) * k, py * k);
                Painter2D p = context.painter2D;
                p.fillColor = Ui.Surface2;
                p.BeginPath(); p.MoveTo(Vector2.zero); p.LineTo(new Vector2(r.width, 0)); p.LineTo(new Vector2(r.width, r.height)); p.LineTo(new Vector2(0, r.height)); p.ClosePath(); p.Fill();
                // Where the hole belongs: the middle of the window a correct reading falls in, at its middle size.
                p.lineWidth = 1f;
                p.strokeColor = Ui.Faint;
                p.BeginPath(); p.Arc(To((_x0 + _x1) * 0.5f, (_y0 + _y1) * 0.5f), (_d0 + _d1) * 0.25f * k, 0f, 360f); p.Stroke();
                // The circle it captured, at the place and size it read: solid with a ring, as a putt's hole is drawn.
                Vector2 at = To(_x, _y);
                float radius = Mathf.Max(3f, _d * 0.5f * k);
                p.fillColor = _ok ? (Color)Ui.Bright : Ui.Red;
                p.BeginPath(); p.Arc(at, radius + 3f, 0f, 360f); p.Fill();
                p.fillColor = Ui.Base;
                p.BeginPath(); p.Arc(at, radius, 0f, 360f); p.Fill();
            }
        }

        /// <summary>A Player's Shopify orders on their admin page, read live (puttr-api supportOrders). A row opens the
        /// order's details; "Link an order" ties one bought under another email to this Player by its number.</summary>
        public static void Orders(App app, VisualElement into, string userId, bool fresh = false)
        {
            into.Clear();
            into.Add(Ui.Section("Orders", "Link an order", () => Link(app, into, userId)));
            VisualElement list = new VisualElement();
            list.Add(Page.Loading());
            into.Add(list);
            App.Run(Api.Get("/admin/user/orders/" + userId + (fresh ? "?fresh=1" : ""), d =>
            {
                list.Clear();
                List<object> rows = J.List(J.Get(d, "orders"));
                if (J.List(J.Get(d, "failed")).Count > 0) list.Add(Ui.Box("pad", Ui.Text("Shopify did not answer every search, so this may not be all of them.", "body-2", Ui.Regular)));
                if (rows.Count == 0)
                {
                    string email = J.Str(d, "searchedEmail");
                    list.Add(Ui.Box("pad", Ui.Text("No orders found" + (email.Length > 0 ? " for " + email : "") + ". If they bought under another email, link the order by its number.", "body-2", Ui.Regular)));
                    return;
                }
                VisualElement col = Adm.List();
                foreach (object o in rows)
                {
                    object order = o;
                    string state = J.Str(o, "state");
                    Color colour = state == "delivered" ? Ui.Bright : OrderWatch(state) ? Ui.Amber : state == "refunded" || state == "cancelled" ? Ui.Red : Ui.Faint;
                    Adm.ListRow(col, Adm.Words("#" + J.Str(o, "number") + "  ·  " + AdminSupportMath.Money(J.Get(o, "total")), AdminSupportMath.Items(o), AdminSupportMath.Shipping(o)),
                        Adm.Status(AdminSupportMath.OrderState(o).ToUpperInvariant(), colour, "caps sup-order-state"))
                        .OnTap(() => Order(app, into, userId, order));
                }
                list.Add(col);
            }, _ => { list.Clear(); list.Add(Ui.Box("pad", Ui.Text("Could not reach Shopify for their orders. Tap to try again.", "body-2", Ui.Regular)).OnTap(() => Orders(app, into, userId, true))); }));
        }

        static bool OrderWatch(string state) => AdminSupportMath.OrderOpen(state);

        // One order: who bought it, where it went, whether it turned Club on, and the ways out to tracking and Shopify.
        static void Order(App app, VisualElement over, string userId, object o)
        {
            VisualElement dim = null;
            VisualElement card = Ui.Box("modal", Ui.Title("Order #" + J.Str(o, "number"), "title-20"));
            card.Add(Adm.Row("Status", AdminSupportMath.OrderState(o)));
            card.Add(Adm.Row("Bought as", J.Str(o, "email")));
            card.Add(Adm.Row("Ship to", J.Str(o, "shipTo")));
            card.Add(Adm.Row("Total", AdminSupportMath.Money(J.Get(o, "total")) + (J.Str(o, "paid").Length > 0 ? " · " + J.Str(o, "paid").Replace('_', ' ').ToLowerInvariant() : "")));
            card.Add(Adm.Row("Refunded", J.Num(J.Get(o, "refunded"), "amount") > 0 ? AdminSupportMath.Money(J.Get(o, "refunded")) : "None", J.Num(J.Get(o, "refunded"), "amount") > 0 ? Ui.Red : (Color?)null));
            card.Add(Adm.Row("Puttr Club", J.Flag(o, "clubActivated") ? "Turned on with this order" : "Not turned on with this order"));
            foreach (object t in J.List(J.Get(o, "tracking"))) card.Add(Adm.Row(J.Str(t, "company", "Tracking"), J.Str(t, "number")));
            card.Add(Adm.Row("Found by", string.Join(", ", J.List(J.Get(o, "matchedBy")).ConvertAll(m => (m as string) == "customer" ? "their Shopify customer" : (m as string) == "email" ? "their email" : (m as string) == "activation" ? "Club activation" : "linked by an admin"))));
            object first = J.List(J.Get(o, "tracking")).Count > 0 ? J.List(J.Get(o, "tracking"))[0] : null;
            string track = J.Str(first, "url"), shop = J.Str(o, "adminUrl");
            if (track.Length > 0) card.Add(Ui.Secondary("Tracking", () => Application.OpenURL(track)).Margin(12));
            if (shop.Length > 0) card.Add(Ui.Secondary("Open in Shopify", () => Application.OpenURL(shop)).Margin(8));
            if (J.List(J.Get(o, "matchedBy")).Contains("linked"))
                card.Add(Ui.Button("Unlink from this Player", () =>
                {
                    dim.RemoveFromHierarchy();
                    App.Run(Api.Post("/admin/user/" + userId + "/unlinkOrder", new Dictionary<string, object> { { "orderNumber", J.Str(o, "number") } }, _ => Orders(app, over, userId, true), _ => app.Toast("Could not unlink it.")));
                }, "btn btn-ghost").Margin(8));
            card.Add(Ui.Button("Close", () => dim.RemoveFromHierarchy(), "btn btn-ghost").Margin(8));
            card.RegisterCallback<ClickEvent>(e => e.StopPropagation());
            dim = Ui.Box("modal-dim", card).OnBackdropTap(() => dim.RemoveFromHierarchy());
            App.Layer(over).Add(dim);
        }

        static void Link(App app, VisualElement over, string userId)
        {
            VisualElement dim = null;
            var field = new TextField { maxLength = 16 };
            field.textEdition.placeholder = "Order number, e.g. 7777";
            field.textEdition.hidePlaceholderOnFocus = false;
            field.AddToClassList("field");
            Label error = Ui.Text("", "body-2", Ui.Medium);
            error.style.color = Ui.Red;
            VisualElement card = Ui.Box("modal", Ui.Title("Link an order", "title-20"),
                Ui.Text("For an order bought under another email (a gift, or Apple's hidden address). It is checked in Shopify, then shown with this Player's orders.", "body-2", Ui.Regular).Margin(8),
                field.Face(Ui.Medium).Margin(12), error,
                Ui.Button("Link", () =>
                {
                    string number = field.value.Trim().TrimStart('#');
                    if (number.Length == 0) return;
                    error.text = "Checking...";
                    App.Run(Api.Post("/admin/user/" + userId + "/linkOrder", new Dictionary<string, object> { { "orderNumber", number } },
                        _ => { dim.RemoveFromHierarchy(); app.Toast("Order #" + number + " linked."); Orders(app, over, userId, true); },
                        why => error.text = why == "http_404" ? "No order with that number in Shopify." : why == "http_400" ? "That is not an order number." : "Could not reach Shopify. Try again."));
                }),
                Ui.Button("Cancel", () => dim.RemoveFromHierarchy(), "btn btn-ghost"));
            card.RegisterCallback<ClickEvent>(e => e.StopPropagation());
            dim = Ui.Box("modal-dim", card);
            App.Layer(over).Add(dim);
        }

        /// <summary>A Player's conversations, on their admin page, and the way to write to them first.</summary>
        public static void ForPlayer(App app, VisualElement into, string userId, string name)
        {
            into.Clear();
            into.Add(Ui.Section("Support"));
            VisualElement list = new VisualElement();
            into.Add(list);
            into.Add(Ui.Box("pad", Ui.Secondary("Message " + (string.IsNullOrEmpty(name) ? "this Player" : name), () => Write(app, into, userId, name))).Margin(8));
            App.Run(Api.Get("/admin/support/user/" + userId, d =>
            {
                List<object> rows = J.List(J.Get(d, "tickets"));
                if (rows.Count == 0) { list.Add(Ui.Box("pad", Ui.Text("No conversations with Puttr Support.", "body-2", Ui.Regular))); return; }
                VisualElement col = Adm.List();
                DateTime now = DateTime.Now;
                foreach (object r in rows)
                {
                    string id = J.Str(r, "id");
                    string status = J.Str(r, "status");
                    Adm.ListRow(col, Adm.Words(J.Str(r, "subject", "Support"), J.Str(r, "lastMessagePreview")),
                        Adm.Status(status == "open" ? "NEEDS REPLY" : status == "waiting" ? "WAITING" : "SOLVED", status == "open" ? Ui.Amber : Ui.Faint))
                        .OnTap(() => app.Push(new AdminTicketScreen(app, id)));
                }
                list.Add(col);
            }, _ => list.Add(Ui.Box("pad", Ui.Text("Could not load their conversations.", "body-2", Ui.Regular)))));
        }

        static void Write(App app, VisualElement over, string userId, string name)
        {
            VisualElement dim = null;
            var field = new TextField { multiline = true, maxLength = 4000 };
            field.textEdition.placeholder = "Your message";
            field.textEdition.hidePlaceholderOnFocus = false;
            field.AddToClassList("field"); field.AddToClassList("sup-area");
            VisualElement card = Ui.Box("modal", Ui.Title("Message " + (string.IsNullOrEmpty(name) ? "this Player" : name), "title-20"),
                Ui.Text("Starts a conversation from Puttr Support. They get a notification and reply in the app.", "body-2", Ui.Regular).Margin(8), field.Face(Ui.Medium).Margin(12),
                Ui.Button("Send", () =>
                {
                    string text = field.value.Trim();
                    if (text.Length == 0) return;
                    dim.RemoveFromHierarchy();
                    App.Run(Api.Post("/admin/support/tickets", new Dictionary<string, object> { { "userId", userId }, { "message", text } },
                        d => { string id = J.Str(d, "ticketId"); if (id.Length > 0) app.Push(new AdminTicketScreen(app, id)); },
                        _ => app.Toast("Could not send it. Try again.")));
                }),
                Ui.Button("Cancel", () => dim.RemoveFromHierarchy(), "btn btn-ghost"));
            card.RegisterCallback<ClickEvent>(e => e.StopPropagation());
            dim = Ui.Box("modal-dim", card);
            App.Layer(over).Add(dim);
        }
    }

    /// <summary>One ticket, as an admin sees it: the facts, the whole thread with notes, and the tools.</summary>
    public sealed class AdminTicketScreen : AppScreen
    {
        const int PollMs = 4000;

        readonly App _app;
        readonly string _id;
        readonly ChatThread _thread;
        readonly VisualElement _facts, _tools;
        readonly Label _title;
        readonly HashSet<int> _seen = new HashSet<int>();
        object _order;                     // the newest order still on its way, when there is one (sent with the first read)
        object _ticket, _player, _flags;   // _flags: what the Player's Puttr has been doing (sent with the first read)
        int _last, _sending;
        bool _asking, _loaded, _note;

        public AdminTicketScreen(App app, string id)
        {
            _app = app;
            _id = id;
            _thread = new ChatThread(null, null, "Reply", Send);
            _thread.Append(Ui.Box("chat-loading", Spinner.Big()));
            VisualElement header = Ui.Header("Ticket", app.Pop);
            _title = header.Q<Label>(className: "top-title");
            _facts = Ui.Box("sup-facts");
            _tools = Ui.Box("sup-tools");
            _thread.Root.Insert(1, _tools);   // between the thread and the composer
            Root = Ui.Box("chat-screen", header, _facts, _thread.Root);
            Root.schedule.Execute(() => { if (_loaded && _app.Front == this && !Fixtures.On) Ask(); }).Every(PollMs);
        }

        public override void Shown() => Ask();
        public override void Hidden() { _thread.Blur(); AdminSupport.Freshen(_app, true); }

        // ── Reading ──────────────────────────────────────────────────────────

        void Ask()
        {
            if (_asking || _sending > 0) return;
            _asking = true;
            App.Run(Api.Get("/admin/support/ticket/" + _id + (_last > 0 ? "?after=" + _last : ""), data =>
            {
                _asking = false;
                if (!_loaded) { _loaded = true; _thread.Clear(); }
                _ticket = J.Get(data, "ticket") ?? _ticket;
                _player = J.Get(data, "player") ?? _player;
                _flags = J.Get(data, "flags") ?? _flags;
                _order = J.Get(data, "order") ?? _order;
                List<object> messages = J.List(J.Get(data, "messages"));
                bool added = false;
                foreach (object m in messages)
                {
                    int id = J.Int(m, "id");
                    if (id > 0 && !_seen.Add(id)) continue;
                    Show(m);
                    added = true;
                }
                _last = SupportMath.Newest(_last, messages);
                Settle();
                if (added) _thread.ToEnd();
            }, _ =>
            {
                _asking = false;
                if (_loaded) return;
                _thread.Clear();
                _thread.Card(Ui.Box("card", Ui.Text("Could not load this ticket.", "body-2", Ui.Regular)));
            }));
        }

        string PlayerName => J.Str(_player, "name", "Player");
        string First => PlayerName.Split(' ')[0];

        // The header, the facts and the tools, as the ticket stands now.
        void Settle()
        {
            if (_title != null) _title.text = PlayerName;
            string status = J.Str(_ticket, "status");
            _facts.Clear();
            object context = J.Get(_ticket, "context");
            string userId = J.Str(_ticket, "userId");
            VisualElement strip = Ui.Box("card sup-strip",
                Ui.Box("grow sup-words",
                    Ui.Caps(AdminSupportMath.Facts(J.Flag(_player, "isMember"), J.Flag(_ticket, "isCoach"), context), "caps sup-wrap"),
                    Ui.Text(J.Str(_ticket, "subject") + "  ·  " + (status == "open" ? "Needs reply" : status == "waiting" ? "Waiting on " + First : "Solved")
                        + "  ·  " + (J.Str(_ticket, "assigneeName").Length > 0 ? J.Str(_ticket, "assigneeName") : "Unassigned"), "adm-line", Ui.Medium)),
                Ui.Icon("CaretRight", 16, Ui.Faint));
            string trouble = AdminSupportMath.Trouble(context);
            if (trouble != null) strip[0].Add(Adm.Status(trouble.ToUpperInvariant(), Ui.Amber, "caps sup-wrap sup-trouble"));
            if (_order != null) strip[0].Add(Adm.Status(AdminSupportMath.OrderFact(_order).ToUpperInvariant(), Ui.Amber, "caps sup-wrap sup-trouble"));
            foreach (object flag in J.List(_flags))
                strip[0].Add(Adm.Status(J.Str(flag, "label").ToUpperInvariant(), AdminSupportMath.Bad(flag) ? Ui.Red : Ui.Amber, "caps sup-wrap sup-trouble"));
            if (userId.Length > 0) strip.OnTap(() => _app.Push(new AdminUserScreen(_app, userId)));
            _facts.Add(strip);

            _tools.Clear();
            ScrollView modes = Ui.Scroll(true);
            modes.AddToClassList("sup-modes");
            void Mode(string name, bool on, Action tap)
            {
                VisualElement chip = Ui.Box(on ? "scope scope-on" : "scope", Ui.Text(name.ToUpperInvariant(), "scope-text", Ui.Bold)).OnTap(tap);
                if (modes.contentContainer.childCount == 0) chip.style.marginLeft = 12;
                modes.Add(chip);
            }
            Mode("Reply", !_note, () => { _note = false; Settle(); });
            Mode("Note", _note, () => { _note = true; Settle(); });
            Mode("Saved replies", false, Saved);
            Mode("Ask camera check", false, () => Dialog.Ask(Root, "Ask for a camera check?", First + " gets a card with a button that sends one picture from their Puttr's camera into this conversation.", "Ask",
                () => Post(new Dictionary<string, object> { { "kind", "request" }, { "request", "camera_check" } }, null)));
            Mode("Assign", false, Assign);
            Mode(status == "solved" ? "Reopen" : "Solve", false, () => Status(status == "solved" ? "open" : "solved"));
            _tools.Add(modes);
            _thread.Placeholder = _note ? "Note for admins (" + First + " never sees it)" : "Reply to " + First;
        }

        void Show(object m)
        {
            string sender = J.Str(m, "sender"), kind = J.Str(m, "kind"), body = J.Str(m, "body");
            object data = J.Get(m, "data");
            DateTime at = ChatUi.At(m, "created_at");
            string time = at.ToString("h:mm tt", CultureInfo.InvariantCulture);
            bool ours = AdminSupportMath.Ours(sender);
            string who = sender == "caddie" ? "Caddie" : J.Str(_player, "name", "Player");
            Func<VisualElement> face = sender == "caddie" ? CaddieScreen.Face : (Func<VisualElement>)(() => Ui.Avatar(J.Str(_player, "name", "Player"), J.Str(_player, "photoURL")));
            switch (kind)
            {
                case "event": _thread.Event(body + " · " + time); return;
                case "note": _thread.Card(Note(body, sender == "caddie" ? "Caddie" : J.Str(m, "senderName", "Admin"), time)); return;
                case "request": _thread.Event((J.Str(m, "senderName", "An admin")) + " asked for a camera check" + (J.Str(data, "state") == "done" ? " (sent)" : "") + " · " + time);
                    if (body.Length > 0) _thread.Mine(body, at, true);
                    return;
                case "image":
                    _thread.Picture(ours, J.Str(data, "url"), null, at, who, face);
                    if (body.Length > 0) Say(ours, body, at, who, face);
                    return;
                case "camera_check":
                    _thread.Picture(false, J.Str(data, "url"), "Camera check · " + time, at, who, face);
                    VisualElement found = Findings(data);
                    if (found != null) _thread.Card(found);
                    return;
                default:
                    if (body.Length > 0) Say(ours, body, at, who, face);
                    return;
            }
        }

        void Say(bool ours, string text, DateTime at, string who, Func<VisualElement> face)
        {
            if (ours) _thread.Mine(text, at, true);
            else _thread.Theirs(text, at, who, face);
        }

        static VisualElement Note(string text, string by, string time) => Ui.Box("card sup-note",
            Adm.Status("NOTE · ONLY ADMINS SEE THIS", Ui.Amber, "caps"),
            Ui.Text(text, "body-2 sup-note-text", Ui.Regular).Margin(8),
            Ui.Text(by + " · " + time, "adm-line", Ui.Medium));

        // What the analyzer saw in a camera check: for admins only (the API strips it from what the Player gets).
        static VisualElement Findings(object data)
        {
            object analysis = J.Get(data, "analysis");
            if (analysis == null) return null;
            VisualElement card = Ui.Box("card", Adm.Sub("What the analyzer found"));
            object metrics = J.Get(analysis, "metrics"), hole = J.Get(metrics, "hole");
            var facts = new List<string>();
            if (J.Str(data, "greenVersion").Length > 0) facts.Add("Firmware " + J.Str(data, "greenVersion"));
            if (J.Str(data, "ssid").Length > 0) facts.Add("Wi-Fi " + J.Str(data, "ssid"));
            facts.Add(hole != null ? "Hole x " + J.Int(hole, "x") + " y " + J.Int(hole, "y") + " d " + J.Int(hole, "diameter") : "Hole not found");
            if (metrics != null) facts.Add("Brightness " + J.Int(metrics, "meanBrightness") + " of 255");
            card.Add(Ui.Text(string.Join("  ·  ", facts), "adm-line", Ui.Medium));
            List<object> findings = J.List(J.Get(analysis, "findings"));
            if (findings.Count == 0) card.Add(Ui.Text("Nothing wrong found in the picture.", "body-2", Ui.Regular).Margin(8));
            foreach (object f in findings)
            {
                string severity = J.Str(f, "severity").ToUpperInvariant();
                card.Add(Adm.Status(severity + " · " + J.Str(f, "title").ToUpperInvariant(), severity == "ERROR" || severity == "HIGH" ? Ui.Red : Ui.Amber, "caps sup-wrap").Margin(12));
                if (J.Str(f, "fix").Length > 0) card.Add(Ui.Text(J.Str(f, "fix"), "body-2", Ui.Regular).Margin(4));
            }
            return card;
        }

        // ── Writing ──────────────────────────────────────────────────────────

        void Send(string message)
        {
            if (_note) { Post(new Dictionary<string, object> { { "kind", "note" }, { "message", message } }, null); return; }
            Post(new Dictionary<string, object> { { "kind", "text" }, { "message", message } }, _thread.Mine(message, DateTime.Now));
        }

        // sent: my bubble for a reply (its id is marked seen so the poll does not show it twice); null for a note or a
        // request, which the next read brings back as the thread shows them.
        void Post(Dictionary<string, object> body, ChatThread.Sent sent)
        {
            _sending++;
            sent?.Sending();
            App.Run(Api.Post("/admin/support/ticket/" + _id + "/message", body, data =>
            {
                _sending--;
                int id = J.Int(data, "id");
                if (sent != null && id > 0) { _seen.Add(id); sent.Delivered(); }
                Ask();   // the note or request itself, the "took this ticket" line, the new status
            }, _ =>
            {
                _sending--;
                if (sent != null) sent.Failed(() => Post(body, sent)); else _app.Toast("Could not save that. Try again.");
            }));
        }

        void Status(string status)
        {
            App.Run(Api.Post("/admin/support/ticket/" + _id + "/status", new Dictionary<string, object> { { "status", status } }, _ =>
            {
                _app.Toast(status == "solved" ? "Solved. " + First + " is asked if it is fixed." : "Reopened.");
                Ask();
                AdminSupport.Freshen(_app, true);
            }, _ => _app.Toast("Could not change it. Try again.")));
        }

        VisualElement Sheet(string title, out VisualElement list)
        {
            VisualElement dim = null;
            list = new VisualElement();
            VisualElement card = Ui.Box("modal", Ui.Title(title, "title-20"), list, Ui.Button("Close", () => dim.RemoveFromHierarchy(), "btn btn-ghost").Margin(12));
            card.RegisterCallback<ClickEvent>(e => e.StopPropagation());
            dim = Ui.Box("modal-dim", card).OnBackdropTap(() => dim.RemoveFromHierarchy());
            App.Layer(Root).Add(dim);
            return dim;
        }

        void Assign()
        {
            VisualElement dim = Sheet("Give this ticket to", out VisualElement list);
            list.Add(Page.Loading());
            App.Run(Api.Get("/admin/support/admins", d =>
            {
                list.Clear();
                VisualElement col = Ui.Box("sup-pick");
                string has = J.Str(_ticket, "assigneeId");
                void Row(string name, string id)
                {
                    VisualElement row = Ui.Box("set-row", Ui.Box("grow", Ui.Text(name, "set-title", Ui.Bold)), id == has || (id == null && has.Length == 0) ? Ui.Icon("Check", 16, Ui.Bright) : new VisualElement());
                    row.OnTap(() =>
                    {
                        dim.RemoveFromHierarchy();
                        App.Run(Api.Post("/admin/support/ticket/" + _id + "/assign", new Dictionary<string, object> { { "assigneeId", id } }, _ => Ask(), _ => _app.Toast("Could not change it. Try again.")));
                    });
                    col.Add(row);
                }
                foreach (object a in J.List(J.Get(d, "admins"))) Row(J.Str(a, "name", "Admin") + (J.Str(a, "userId") == Auth.Uid ? " (you)" : ""), J.Str(a, "userId"));
                Row("Nobody", null);
                col[col.childCount - 1].AddToClassList("set-row-last");
                list.Add(col);
            }, _ => { list.Clear(); list.Add(Ui.Text("Could not load the admins.", "body-2", Ui.Regular)); }));
        }

        // Saved replies: a tap puts one in the composer to send or change; they are kept for every admin.
        void Saved()
        {
            VisualElement dim = Sheet("Saved replies", out VisualElement list);
            void Draw(object d)
            {
                list.Clear();
                List<object> replies = J.List(J.Get(d, "replies"));
                if (replies.Count == 0) list.Add(Ui.Text("None yet. Save the answers you give most.", "body-2", Ui.Regular).Margin(8));
                VisualElement col = Ui.Box("sup-pick");
                foreach (object r in replies)
                {
                    string body = J.Str(r, "body"), rid = J.Str(r, "id");
                    VisualElement row = Ui.Box("set-row", Ui.Box("grow sup-words", Ui.Text(J.Str(r, "title"), "set-title sup-clip", Ui.Bold), Ui.Text(body, "set-sub sup-clip", Ui.Medium)),
                        Adm.Mini("Remove", () => App.Run(Api.Post("/admin/support/savedReply/" + rid + "/remove", new Dictionary<string, object>(), _ => Load(), _ => _app.Toast("Could not remove it.")))));
                    row.OnTap(() => { dim.RemoveFromHierarchy(); _note = false; Settle(); _thread.Draft = body; });
                    col.Add(row);
                }
                if (col.childCount > 0) { col[col.childCount - 1].AddToClassList("set-row-last"); list.Add(col); }
                var title = new TextField { maxLength = 80 }; title.textEdition.placeholder = "Name, e.g. Hole fixes"; title.textEdition.hidePlaceholderOnFocus = false; title.AddToClassList("field");
                var text = new TextField { multiline = true, maxLength = 4000 }; text.textEdition.placeholder = "The reply"; text.textEdition.hidePlaceholderOnFocus = false; text.AddToClassList("field"); text.AddToClassList("sup-area");
                list.Add(Adm.Sub("New saved reply").Margin(16));
                list.Add(title.Face(Ui.Medium).Margin(8));
                list.Add(text.Face(Ui.Medium));
                list.Add(Ui.Secondary("Save", () =>
                {
                    if (title.value.Trim().Length == 0 || text.value.Trim().Length == 0) { _app.Toast("Give it a name and the reply."); return; }
                    App.Run(Api.Post("/admin/support/savedReplies", new Dictionary<string, object> { { "title", title.value.Trim() }, { "body", text.value.Trim() } }, Draw, _ => _app.Toast("Could not save it.")));
                }));
            }
            void Load() { list.Clear(); list.Add(Page.Loading()); App.Run(Api.Get("/admin/support/savedReplies", Draw, _ => { list.Clear(); list.Add(Ui.Text("Could not load them.", "body-2", Ui.Regular)); })); }
            Load();
        }
    }
}
