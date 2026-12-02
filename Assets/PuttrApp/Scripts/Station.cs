// Several Puttrs in one room (events and venues), one device each: staff pair this device to its own Puttr once, and
// in Event or Venue mode it then connects to that Puttr and no other, even when it is switched off (it waits).
//
// Every Puttr advertises under the same name and has no light or number to tell them apart, so the pairing is proved
// with a putt: the device connects to the Puttr staff are standing at, and a ball rolled into it shows up here or it
// does not. The pairing (the Puttr's Bluetooth identity and a station name, "Bay 3") is kept on this device, never in
// the brand kit, which every device signed in to the host's account shares.
//
// Mockups: docs/multi-puttr/mockups.html. The lock itself is PuttrConsole.LockBluetooth.
using System;
using System.Collections.Generic;
using System.Linq;
using Puttr;
using UnityEngine;
using UnityEngine.UIElements;

namespace PuttrApp
{
    public static class Station
    {
        const string KeyId = "app2.station.id", KeyName = "app2.station.name";
        static string _previewId, _previewName;

        /// <summary>The paired Puttr's Bluetooth identity on this device, or empty.</summary>
        public static string Id => _previewId ?? PlayerPrefs.GetString(KeyId, "");
        /// <summary>What staff called this station: "Bay 3".</summary>
        public static string Name => _previewName ?? CleanName(PlayerPrefs.GetString(KeyName, ""));
        public static bool Paired => Id.Length > 0;
        /// <summary>The lock is on: paired, and in Event or Venue mode. Outside host mode the device connects as any other.</summary>
        public static bool Locked => IsLocked(Paired, HostMode.On);
        /// <summary>The rule itself (for the tests).</summary>
        public static bool IsLocked(bool paired, bool hostMode) => paired && hostMode;

        /// <summary>A pairing that lasts until the app closes and is never saved: for checking the screens from a script.</summary>
        public static void Preview(string name) { _previewId = "fixture"; _previewName = name; }

        public static void Pair(string id, string name)
        {
            PlayerPrefs.SetString(KeyId, id ?? "");
            PlayerPrefs.SetString(KeyName, CleanName(name));
            PlayerPrefs.Save();
            Analytics.Track("station_paired");
            Apply();
        }

        public static void Rename(string name) { PlayerPrefs.SetString(KeyName, CleanName(name)); PlayerPrefs.Save(); }

        public static void Unpair()
        {
            PlayerPrefs.DeleteKey(KeyId);
            PlayerPrefs.DeleteKey(KeyName);
            PlayerPrefs.Save();
            Analytics.Track("station_unpaired");
            Apply();
        }

        /// <summary>Puts the lock on the connection, or takes it off: after pairing, and as host mode starts and stops.</summary>
        public static void Apply()
        {
            PuttrConsole c = Green.Peek;
            if (c != null) c.LockBluetooth(Locked ? Id : "");
        }

        /// <summary>A station's name as kept: trimmed, one line, 20 characters at most, "Station" when nothing was typed.</summary>
        public static string CleanName(string typed)
        {
            string name = (typed ?? "").Replace("\n", " ").Replace("\t", " ").Trim();
            if (name.Length > 20) name = name.Substring(0, 20).Trim();
            return name.Length > 0 ? name : "Station";
        }

        /// <summary>Signal bars, 1 to 4, from dBm: about -50 beside the Puttr, -90 at the edge of range. Unknown is 1.</summary>
        public static int Bars(int rssi) => rssi == 0 ? 1 : rssi >= -55 ? 4 : rssi >= -67 ? 3 : rssi >= -80 ? 2 : 1;

        /// <summary>What this device is called on the pairing pages.</summary>
        public static string Device => Tv.On ? "TV" : DeviceWord(SystemInfo.deviceModel);
        public static string DeviceWord(string model) => (model ?? "").StartsWith("iPad") ? "iPad" : (model ?? "").StartsWith("iPhone") ? "iPhone" : "device";

        /// <summary>The row that opens the pairing page (the brand kit's Staff section, the staff pad).</summary>
        public static string RowLabel => Paired ? "This " + Device + "'s Puttr: " + Name : "Pair this " + Device + " to a Puttr";

        /// <summary>True when this station's own Puttr is the one connected.</summary>
        public static bool Connected
        {
            get
            {
                if (Fixtures.On) return true;
                PuttrConsole c = Green.Peek;
                return c != null && c.Bluetooth.Connected && c.Bluetooth.ConnectedId == Id;
            }
        }

        /// <summary>The words on the host home's pill: "BAY 3 · CONNECTED".</summary>
        public static string PillWords(string name, bool connected) => (name + "   ·   " + (connected ? "Connected" : "Looking")).ToUpperInvariant();

        /// <summary>A status dot: the one full circle the interface allows.</summary>
        public static VisualElement Dot(Color colour)
        {
            var dot = new VisualElement();
            dot.style.width = dot.style.height = 8;
            dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius = dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = 4;
            dot.style.backgroundColor = colour;
            dot.style.marginRight = 8;
            dot.style.flexShrink = 0;
            return dot;
        }

        /// <summary>The host home's pill: the station and whether its own Puttr is connected, kept up to date.</summary>
        public static VisualElement Pill()
        {
            VisualElement dot = Dot(Ui.Amber);
            Label words = Ui.Caps("", "caps");
            words.style.color = Color.white;
            VisualElement pill = Ui.Box("pill", dot, words);
            pill.style.alignSelf = Align.FlexStart;
            pill.style.marginTop = 8;
            void Show() { bool on = Connected; dot.style.backgroundColor = on ? Ui.Bright : Ui.Amber; words.text = PillWords(Name, on); }
            Show();
            pill.schedule.Execute(Show).Every(1000);
            return pill;
        }
    }

    /// <summary>
    /// "This iPad's Puttr": pairing in three steps (stand at the Puttr, roll a ball into it, name the station), and
    /// once paired the station's own page (its connection, rename, check with a putt, pair a different one, unpair).
    /// </summary>
    public sealed class StationScreen : AppScreen
    {
        enum Step { Paired, Find, Prove, Name }

        readonly App _app;
        readonly VisualElement _body;
        readonly VisualElement _live = new VisualElement();
        readonly PuttrConsole _c;
        Step _step;
        List<PuttrBluetooth.Device> _order = new List<PuttrBluetooth.Device>();
        int _at;
        string _candidate = "", _seen = "", _note = "";
        bool _check, _rename, _listening;

        /// <param name="preview">A step to open at, with made-up Puttrs (checking the layout from a script): find, prove, name, paired.</param>
        public StationScreen(App app, string preview = null)
        {
            _app = app;
            Root = Page.Make(app, "This " + Station.Device + "'s Puttr", out _body);
            _c = Fixtures.On ? null : Green.Console;
            _step = Station.Paired ? Step.Paired : Step.Find;
            if (preview == "prove" || preview == "name") { _order = Devices(); _candidate = _order[0].Id; _step = preview == "prove" ? Step.Prove : Step.Name; _seen = "Putt seen   ·   Holed"; }
            else if (preview == "find") _step = Step.Find;
            Root.schedule.Execute(Tick).Every(1000);
        }

        public override void Shown() { Listen(true); Enter(_step); }

        // Leaving, by Back or to another page: the connection goes back to what the pairing says.
        public override void Hidden()
        {
            Listen(false);
            if (_c == null) return;
            _c.HoldBluetooth = false;
            Station.Apply();
        }

        void Listen(bool on)
        {
            if (_c == null || on == _listening) return;
            _listening = on;
            if (on) { _c.Putt += OnPutt; _c.Rejected += OnRejected; }
            else { _c.Putt -= OnPutt; _c.Rejected -= OnRejected; }
        }

        // Puttrs in range, nearest first. A Puttr another device holds does not advertise, so it is not here.
        List<PuttrBluetooth.Device> Devices()
        {
            if (_c != null) return _c.Bluetooth.Devices.ToList();
            return new List<PuttrBluetooth.Device>
            {
                new PuttrBluetooth.Device { Id = "fixture", Name = "Puttr", Rssi = -48 },
                new PuttrBluetooth.Device { Id = "fixture-2", Name = "Puttr", Rssi = -66 },
                new PuttrBluetooth.Device { Id = "fixture-3", Name = "Puttr", Rssi = -84 },
            };
        }

        bool OnCandidate => _c == null || (_c.Bluetooth.Connected && _c.Bluetooth.ConnectedId == _candidate);

        void Enter(Step step)
        {
            _step = step;
            _note = "";
            if (_c != null)
            {
                switch (step)
                {
                    // Nothing is connected to while staff choose: the Puttr this device held is let go, so it is listed too.
                    case Step.Find:
                        _c.HoldBluetooth = true;
                        _c.LockBluetooth("");
                        if (_c.Bluetooth.Connected) _c.Bluetooth.Disconnect(); else _c.Bluetooth.Rescan();
                        break;
                    case Step.Prove:
                        _c.HoldBluetooth = false;
                        _c.LockBluetooth(_candidate);
                        break;
                    // The station's own page shows its own Puttr's connection, in host mode or out of it.
                    case Step.Paired:
                        _c.HoldBluetooth = false;
                        _c.LockBluetooth(Station.Id);
                        break;
                }
            }
            Draw();
        }

        void Draw()
        {
            _body.Clear();
            _live.Clear();
            switch (_step)
            {
                case Step.Find: DrawFind(); break;
                case Step.Prove: DrawProve(); break;
                case Step.Name: DrawName(); break;
                default: DrawPaired(); break;
            }
            Tick();
        }

        // What changes by itself, once a second: the list of Puttrs in range, and whether this one is connected.
        void Tick()
        {
            if (Root == null || Root.panel == null) return;
            _live.Clear();
            if (_step == Step.Find) FillList();
            else if (_step == Step.Prove) FillProve();
            else if (_step == Step.Paired) FillPaired();
        }

        static VisualElement Head(string eyebrow, string title, string words) => Ui.Box("",
            Ui.Caps(eyebrow, "caps caps-green"), Ui.Title(title, "title-20").Margin(4), Ui.Text(words, "body-2 wrap", Ui.Regular).Margin(8));

        static VisualElement Bars(int rssi)
        {
            int lit = Station.Bars(rssi);
            VisualElement bars = Ui.Box("row");
            bars.style.alignItems = Align.FlexEnd;
            bars.style.width = 32;
            bars.style.height = 20;
            bars.style.flexShrink = 0;
            bars.style.marginRight = 12;
            for (int i = 0; i < 4; i++)
            {
                var bar = new VisualElement();
                bar.style.width = 5;
                bar.style.height = 5 + i * 5;
                bar.style.marginRight = 3;
                bar.style.backgroundColor = i < lit ? Ui.Bright : Ui.Surface2;
                bars.Add(bar);
            }
            return bars;
        }

        // ── Step 1: stand at the Puttr ──

        void DrawFind()
        {
            _body.Add(Ui.Box("pad", Head("Step 1 of 3", "Stand at the Puttr", "Hold this " + Station.Device + " beside the Puttr it belongs to. The nearest one is listed first."),
                Ui.Caps("Puttrs in range", "caps").Margin(24), _live,
                Ui.Text("A Puttr already connected to another device is not listed. Pair the stations one at a time.", "body-2 wrap", Ui.Regular).Margin(12)));
            bool any = Devices().Count > 0;
            VisualElement go = Ui.Button("Use the nearest", () => { if (Devices().Count > 0) Try(Devices(), 0); }, any ? "btn" : "btn btn-off");
            Page.Foot(_app, _body, go);
        }

        void FillList()
        {
            List<PuttrBluetooth.Device> found = Devices();
            if (found.Count == 0)
            {
                BluetoothState state = _c != null ? _c.Bluetooth.State : BluetoothState.Scanning;
                string words = !PuttrBluetooth.Supported ? "This device has no Bluetooth, so it cannot be paired to one Puttr."
                    : state == BluetoothState.Off ? "Bluetooth is off. Turn it on in this device's settings."
                    : state == BluetoothState.NotAllowed ? "Puttr is not allowed to use Bluetooth. Allow it in this device's settings."
                    : "Looking for Puttrs. Check the one beside you is switched on.";
                _live.Add(Ui.Box("card", Ui.Text(words, "body-2 wrap", Ui.Regular)).Margin(8));
                return;
            }
            VisualElement list = Ui.Box("glass set-card");
            for (int i = 0; i < found.Count; i++)
            {
                int at = i;
                string name = string.IsNullOrWhiteSpace(found[i].Name) ? "Puttr" : found[i].Name.Trim();
                list.Add(Ui.Box("set-row", Bars(found[i].Rssi), Ui.Box("grow set-words", Ui.Text(name, "set-title", Ui.Bold), Ui.Text(i == 0 ? "Nearest" : "Further away", "set-sub", Ui.Regular)), Ui.Icon("CaretRight", 16, Ui.Faint))
                    .OnTap(() => Try(found, at)));
            }
            list[list.childCount - 1].AddToClassList("set-row-last");
            _live.Add(list.Margin(8));
        }

        void Try(List<PuttrBluetooth.Device> order, int at)
        {
            _order = order;
            _at = at;
            _candidate = order[at].Id;
            _check = false;
            Enter(Step.Prove);
        }

        // ── Step 2: roll a ball into it ──

        void DrawProve()
        {
            string words = _check ? "Putt one ball on " + Station.Name + "'s Puttr. If this " + Station.Device + " sees it, the pairing is still right."
                : "Putt one ball on the Puttr in front of you. If this " + Station.Device + " sees it, you have the right one.";
            _body.Add(Ui.Box("pad", Head(_check ? Station.Name : "Step 2 of 3", "Roll a ball into it", words), _live));
            VisualElement next = _check ? Ui.Secondary("Done", () => Enter(Step.Paired))
                : _order.Count > 1 ? Ui.Secondary("Try the next Puttr", () => { _at = (_at + 1) % _order.Count; _candidate = _order[_at].Id; Enter(Step.Prove); })
                : Ui.Secondary("Look again", () => Enter(Step.Find));
            Page.Foot(_app, _body, next);
        }

        void FillProve()
        {
            bool on = OnCandidate;
            Label words = Ui.Caps(on ? "Connected   ·   Waiting for a putt" : "Connecting", "caps");
            words.style.color = Color.white;
            VisualElement pill = Ui.Box("pill", Station.Dot(on ? Ui.Amber : Ui.Faint), words);
            pill.style.alignSelf = Align.FlexStart;
            _live.Add(pill.Margin(24));
            string under = _note.Length > 0 ? _note
                : !_check && _order.Count > 1 ? "Puttr " + (_at + 1) + " of " + _order.Count + " in range. If the ball rolls and nothing shows here, this is a neighbour's Puttr: try the next one."
                : "If the ball rolls and nothing shows here, this is not the Puttr in front of you.";
            _live.Add(Ui.Text(under, "body-2 wrap", Ui.Regular).Margin(12));
        }

        void OnPutt(PuttResult putt)
        {
            if (_step != Step.Prove || !OnCandidate) return;
            if (putt == null || !putt.Valid) { OnRejected(null, null); return; }
            _seen = "Putt seen   ·   " + (putt.Made ? "Holed" : "Missed");
            if (_check) { _app.Toast("Putt seen. This is " + Station.Name + "'s Puttr."); Enter(Step.Paired); }
            else Enter(Step.Name);
        }

        void OnRejected(IReadOnlyList<BallPoint> path, string why)
        {
            if (_step != Step.Prove || !OnCandidate) return;
            _note = "This Puttr saw something, but not a putt. Roll one ball into the hole.";
            Tick();
        }

        // ── Step 3: name this station ──

        void DrawName()
        {
            string start = _rename || Station.Paired ? Station.Name : "Bay 1";
            string typed = start;
            VisualElement chips = Ui.Box("row");
            chips.style.flexWrap = Wrap.Wrap;
            VisualElement entry;
            Action<string> put = null;
            if (Tv.CanType) { entry = Tv.TextEntry(start, "Station name", t => typed = t); }
            else
            {
                var field = new TextField { value = start, maxLength = 20 };
                field.textEdition.placeholder = "Station name";
                field.textEdition.hidePlaceholderOnFocus = false;
                field.AddToClassList("field");
                field.RegisterValueChangedCallback(e => { typed = e.newValue; Light(chips, typed); });
                put = t => field.value = t;
                entry = field.Face(Ui.Medium);
            }
            for (int i = 1; i <= 6; i++)
            {
                string bay = "Bay " + i;
                VisualElement chip = Ui.Box("fchip", Ui.Text(bay.ToUpperInvariant(), "fchip-t", Ui.Bold)).OnTap(() => { typed = bay; put?.Invoke(bay); Light(chips, bay); });
                chip.userData = bay;
                chip.style.marginBottom = 8;
                chips.Add(chip);
            }
            Light(chips, start);
            VisualElement seen = !_rename && _seen.Length > 0 ? Ui.Caps(_seen, "caps caps-green").Margin(16) : null;
            _body.Add(Ui.Box("pad", Head(_rename ? Station.Name : "Step 3 of 3", "Name this station", "Guests and staff see this name on the screen, so everyone knows which " + Station.Device + " goes with which Puttr."),
                seen, entry.Margin(12), chips.Margin(12)));
            Page.Foot(_app, _body, Ui.Button(_rename ? "Save" : "Lock to this Puttr", () =>
            {
                string name = Station.CleanName(typed);
                if (_rename) Station.Rename(name);
                else
                {
                    Station.Pair(_candidate, name);
                    _c?.UseBluetooth(_candidate);   // remembered out of host mode too
                    _app.Toast(name + " is paired to this Puttr.");
                }
                _rename = false;
                Enter(Step.Paired);
            }));
        }

        static void Light(VisualElement chips, string name)
        {
            foreach (VisualElement chip in chips.Children())
            {
                bool on = string.Equals(chip.userData as string, (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
                chip.EnableInClassList("fchip-on", on);
                Label t = chip.Q<Label>();
                if (t != null) t.style.color = on ? Color.black : Color.white;
            }
        }

        // ── Paired: the station's own page ──

        void DrawPaired()
        {
            string name = Station.Name;
            VisualElement rows = Ui.Box("glass set-card", _live,
                Rows.Row("GearSix", "Station name", () => { _rename = true; Enter(Step.Name); }),
                Rows.Row("Target", "Check with a putt", () => { _check = true; _candidate = Station.Id; _order = new List<PuttrBluetooth.Device>(); Enter(Step.Prove); }));
            rows[rows.childCount - 1].AddToClassList("set-row-last");
            _body.Add(Ui.Box("pad", Ui.Caps("Paired", "caps caps-green"), Ui.Title(name, "title-20").Margin(4), rows.Margin(12),
                Ui.Text(HostMode.On ? "This " + Station.Device + " only connects to " + name + "'s Puttr. If that Puttr is off, it waits for it."
                    : "In Event and Venue mode this " + Station.Device + " only connects to " + name + "'s Puttr. Outside them it connects as usual.", "body-2 wrap", Ui.Regular).Margin(12),
                Ui.Secondary("Pair a different Puttr", () => Enter(Step.Find)).Margin(24),
                Ui.Button("Unpair", () => Dialog.Ask(_app.Toasts, "Unpair " + name + "?", "This " + Station.Device + " will connect to any Puttr nearby again, as it did before.", "Unpair", () =>
                {
                    Station.Unpair();
                    _app.Toast("Unpaired.");
                    Enter(Step.Find);
                }, true), "btn btn-red").Margin(8)));
            Page.Foot(_app, _body);
        }

        void FillPaired()
        {
            bool on = Station.Connected;
            string version = _c != null && on ? _c.Bluetooth.Version : null;
            string sub = on ? "Over Bluetooth" + (string.IsNullOrEmpty(version) ? "" : "   ·   Firmware " + version) : "Check it is plugged in and switched on";
            _live.Add(Ui.Box("set-row", Ui.Box("grow set-words", Ui.Text(on ? "Connected" : "Looking for its Puttr", "set-title", Ui.Bold), Ui.Text(sub, "set-sub", Ui.Regular)), Station.Dot(on ? Ui.Bright : Ui.Amber)));
        }
    }
}
