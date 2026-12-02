// Admin > Analytics: the numbers of the "Puttr App Analytics" Atlas Charts dashboard, in the app.
// One answer from puttr-api (src/adminAnalytics.js, GET /admin/analytics?days=N): Players active a day, the
// most played games, Players active a month and platforms come from the events in MongoDB; putts a day come
// from the nightly rollup in MySQL (a putt is never an event), so that line ends at yesterday.
//
// A part the API could not read comes back null, and its card says so; the rest still draw.

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace PuttrApp
{
    public static class AdminAnalytics
    {
        static readonly (int days, string name)[] Ranges = { (7, "7 days"), (30, "30 days"), (90, "90 days"), (365, "1 year") };
        static int _range = 1;   // 30 days until another is picked; kept while the app runs

        /// <summary>Draws the page into Admin's list, and again when a range is picked.</summary>
        public static void Show(VisualElement list, Func<bool> still)
        {
            list.Clear();
            list.Add(Ui.Box("pad", Adm.Scopes(Array.ConvertAll(Ranges, r => r.name), _range, i => { _range = i; Show(list, still); })));
            VisualElement body = new VisualElement();
            body.Add(Page.Loading());
            list.Add(body);
            int asked = _range;
            App.Run(Api.Get("/admin/analytics?days=" + Ranges[asked].days, d =>
            {
                if (asked != _range || !still()) return;
                body.Clear();
                Fill(body, d, Ranges[asked].name);
            }, _ =>
            {
                if (asked != _range || !still()) return;
                body.Clear();
                body.Add(Page.Note("Could not load analytics. Check your connection and that this account is an admin."));
            }));
        }

        static void Fill(VisualElement body, object d, string range)
        {
            object totals = J.Get(d, "totals"), games = J.Get(d, "games");
            string Count(object o, string key) => o != null && J.Get(o, key) != null ? Adm.N(J.Num(o, key)) : "-";

            // All time, then the range: two strips, so five numbers still read on a phone. Games are games started.
            body.Add(Ui.Section("All time"));
            body.Add(Ui.Box("pad", Ui.StatStrip((Count(totals, "members"), "Club members"), (Count(totals, "players"), "Players"))));
            body.Add(Ui.Section("Last " + range));
            body.Add(Ui.Box("pad", Ui.StatStrip((Count(d, "active_players"), "Active Players"), (Count(d, "putts_total"), "Putts"), (Count(games, "started"), "Games"))));

            VisualElement cols = Ui.Box("cols");
            cols.Add(Card("Putts a day", Trend(J.Get(d, "putts_by_day"), "putts", "putts")));
            cols.Add(Card("Active Players a day", Trend(J.Get(d, "active_by_day"), "users", "Players")));
            cols.Add(Card("Top 10 games", Bars(J.Get(d, "top_games"), "plays")));
            cols.Add(Card("Active Players a month", Months(J.Get(d, "monthly_active"))));
            cols.Add(Card("Players by platform", Bars(J.Get(d, "platforms"), "users")));
            body.Add(cols);
        }

        static VisualElement Card(string title, VisualElement chart)
        {
            VisualElement col = Ui.Box("col");
            col.Add(Ui.Section(title));
            col.Add(Ui.Box("pad", Ui.Box("glass ana-card", chart ?? Ui.Text("No data for this yet.", "adm-line", Ui.Medium))));
            return col;
        }

        static DateTime Day(string ymd) => DateTime.TryParseExact(ymd, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime day) ? day : DateTime.MinValue;

        static VisualElement Trend(object rows, string key, string unit)
        {
            List<object> list = J.List(rows);
            if (list.Count < 2) return null;
            var points = new List<(DateTime day, double value)>();
            foreach (object r in list) points.Add((Day(J.Str(r, "day")), J.Num(r, key)));
            return new TrendChart(points, unit);
        }

        /// <summary>Rows of a name, a bar as long as its share of the longest, and the number.</summary>
        static VisualElement Bars(object rows, string key)
        {
            List<object> list = J.List(rows);
            if (list.Count == 0) return null;
            double most = 1;
            foreach (object r in list) most = Math.Max(most, J.Num(r, key));
            VisualElement box = new VisualElement();
            foreach (object r in list)
            {
                VisualElement fill = Ui.Box("ana-bar-fill");
                fill.style.width = Length.Percent((float)(J.Num(r, key) / most * 100.0));
                Label name = Ui.Text(J.Str(r, "name"), "ana-bar-name", Ui.Medium);
                box.Add(Ui.Box("ana-bar", name, Ui.Box("ana-bar-track", fill), Ui.Text(Adm.N(J.Num(r, key)), "ana-bar-n ital", Ui.Bold)));
            }
            return box;
        }

        /// <summary>A column a month: the number, the bar, the month's letter. A month from before events were kept has no column.</summary>
        static VisualElement Months(object rows)
        {
            List<object> list = J.List(rows);
            if (list.Count == 0) return null;
            double most = 1;
            foreach (object r in list) most = Math.Max(most, J.Num(r, "users"));
            VisualElement row = Ui.Box("ana-months");
            foreach (object r in list)
            {
                bool has = J.Get(r, "users") != null;
                double n = J.Num(r, "users");
                DateTime month = Day(J.Str(r, "month") + "-01");
                VisualElement bar = Ui.Box("ana-month-bar");
                bar.style.height = Length.Percent(has ? Mathf.Max(1f, (float)(n / most * 100.0)) : 0f);
                row.Add(Ui.Box("ana-month",
                    Ui.Text(has ? Short(n) : "", "ana-month-n", Ui.Bold),
                    Ui.Box("ana-month-track", bar),
                    Ui.Text(month.ToString("MMM", CultureInfo.InvariantCulture).ToUpperInvariant(), "ana-month-name", Ui.Bold)));
            }
            return row;
        }

        /// <summary>1,884 → "1.9K": a column is too narrow for the whole number.</summary>
        public static string Short(double n) => n >= 10000 ? (n / 1000.0).ToString("0", CultureInfo.InvariantCulture) + "K"
            : n >= 1000 ? (n / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + "K" : n.ToString("0", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A value a day as a straight-jointed line from zero, with four grid lines and about five dates under it. Under a
    /// mouse (or a finger) the nearest day is marked and named in the corner: a line of 365 days has no room for dots.
    /// </summary>
    public sealed class TrendChart : VisualElement
    {
        readonly List<(DateTime day, double value)> _points;
        readonly string _unit;
        readonly VisualElement _canvas;
        readonly Label _read;
        const float Left = 40f, Bottom = 22f, Top = 22f, Right = 10f;
        int _at = -1;

        public TrendChart(List<(DateTime day, double value)> points, string unit)
        {
            _points = points;
            _unit = unit;
            AddToClassList("ana-trend");
            _canvas = new VisualElement { pickingMode = PickingMode.Ignore };
            _canvas.AddToClassList("fill");
            _canvas.style.position = Position.Absolute;
            _canvas.style.left = _canvas.style.top = _canvas.style.right = _canvas.style.bottom = 0;
            _canvas.generateVisualContent += Draw;
            _read = Ui.Text("", "ana-read", Ui.Bold);
            RegisterCallback<GeometryChangedEvent>(_ => Labels());
            RegisterCallback<PointerMoveEvent>(e => Point(e.localPosition.x));
            RegisterCallback<PointerDownEvent>(e => Point(e.localPosition.x));
            RegisterCallback<PointerLeaveEvent>(_ => { _at = -1; Read(); });
        }

        double Ceiling()
        {
            double most = 1;
            foreach ((DateTime day, double value) p in _points) most = Math.Max(most, p.value);
            // The round number at or above the tallest: 1, 2 or 5 times a power of ten for each of the four steps.
            double raw = most / 4.0, pow = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(raw, 1e-9))));
            double lead = raw / pow, step = (lead <= 1 ? 1 : lead <= 2 ? 2 : lead <= 2.5 ? 2.5 : lead <= 5 ? 5 : 10) * pow;
            return Math.Max(4, Math.Ceiling(step) * 4);
        }

        Vector2 At(int index, float width, float height, double ceiling)
        {
            float x = Left + (width - Left - Right) * (index / (float)(_points.Count - 1));
            float y = Top + (height - Top - Bottom) * (1f - (float)(_points[index].value / ceiling));
            return new Vector2(x, y);
        }

        void Point(float x)
        {
            float width = contentRect.width;
            if (width <= Left + Right) return;
            int at = Mathf.Clamp(Mathf.RoundToInt((x - Left) / (width - Left - Right) * (_points.Count - 1)), 0, _points.Count - 1);
            if (at == _at) return;
            _at = at;
            Read();
        }

        void Read()
        {
            _read.text = _at < 0 ? "" : (_points[_at].day.ToString("MMM d", CultureInfo.InvariantCulture) + "  ·  " + Adm.N(_points[_at].value) + " " + _unit).ToUpperInvariant();
            _canvas.MarkDirtyRepaint();
            Perf.Wake();
        }

        void Labels()
        {
            float width = contentRect.width, height = contentRect.height;
            if (width <= 0f || height <= 0f) return;
            Clear();
            Add(_canvas);
            double ceiling = Ceiling();
            for (int line = 0; line <= 4; line++)
            {
                Label value = Ui.Text(AdminAnalytics.Short(ceiling * line / 4), "chart-label", Ui.Regular);
                value.style.left = 0;
                value.style.width = Left - 6f;
                value.style.top = Top + (height - Top - Bottom) * (1f - line / 4f) - 7f;
                value.style.unityTextAlign = TextAnchor.MiddleRight;
                Add(value);
            }
            // About five dates, the first and the last among them, each kept inside the chart's own width.
            int marks = Mathf.Min(_points.Count, width < 420f ? 4 : 6);
            for (int m = 0; m < marks; m++)
            {
                int i = Mathf.RoundToInt(m * (_points.Count - 1) / (float)(marks - 1));
                Label day = Ui.Text(_points[i].day.ToString("MMM d", CultureInfo.InvariantCulture), "chart-label", Ui.Regular);
                day.style.left = Mathf.Clamp(At(i, width, height, ceiling).x - 24f, 0f, width - 48f);
                day.style.width = 48f;
                day.style.top = height - Bottom + 6f;
                day.style.unityTextAlign = TextAnchor.MiddleCenter;
                Add(day);
            }
            Add(_read);
        }

        void Draw(MeshGenerationContext context)
        {
            Rect r = context.visualElement.contentRect;
            float width = r.width, height = r.height;
            if (width <= 0f || height <= 0f || _points.Count < 2) return;
            double ceiling = Ceiling();
            Painter2D p = context.painter2D;

            p.strokeColor = Ui.Line;
            p.lineWidth = 1f;
            for (int line = 0; line <= 4; line++)
            {
                float y = Top + (height - Top - Bottom) * (1f - line / 4f);
                p.BeginPath(); p.MoveTo(new Vector2(Left, y)); p.LineTo(new Vector2(width - Right, y)); p.Stroke();
            }

            p.strokeColor = Ui.Bright;
            p.lineWidth = 2f;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(At(0, width, height, ceiling));
            for (int i = 1; i < _points.Count; i++) p.LineTo(At(i, width, height, ceiling));
            p.Stroke();

            if (_at < 0) return;
            Vector2 at = At(_at, width, height, ceiling);
            p.strokeColor = Ui.Surface3;
            p.lineWidth = 1f;
            p.BeginPath(); p.MoveTo(new Vector2(at.x, Top)); p.LineTo(new Vector2(at.x, height - Bottom)); p.Stroke();
            p.fillColor = Ui.Bright;
            p.BeginPath(); p.Arc(at, 4f, 0f, 360f); p.Fill();
        }
    }
}
