// What the app reports about the Puttr by itself, so support does not have to ask (docs/support/support-plan.md,
// "Puttr health"). Four events on the ordinary analytics log (Analytics.Track), read back by puttr-api
// src/supportHealth.js for an admin's Player page, the flags on a ticket, and what the Caddie is told:
//
//   puttr_connected       firmware, link (bluetooth | wifi), seconds it took, hole_x / hole_y / hole_d, hole_assumed
//   puttr_connect_failed  reason (not_found | connect_error | bluetooth_off | no_permission), error, tries
//   puttr_dropped         seconds connected, when the Puttr went away in the middle of a game
//   hole_warning_shown    hole_x / hole_y / hole_d, firmware (sent from ConnectGate, where the warning comes up)
//
// A failure is only counted while the Player is trying to connect: the connect card or the "Puttr not connected"
// card is up. An app left open on a desk with no Puttr near is not a failure. At most one failure a minute, so a
// retry loop cannot flood the log. Nothing is sent from the editor or under -app2Fixture (Analytics holds it).
using Puttr;
using UnityEngine;
using UnityEngine.UIElements;

namespace PuttrApp
{
    public static class PuttrHealth
    {
        /// <summary>Looking this long with the card up, and nothing found: a failed connect.</summary>
        public const float FailAfter = 30f;
        /// <summary>A connect is reported this long after it happens, once the firmware and the hole have been read.</summary>
        public const float Settle = 3f;
        /// <summary>The least time between two failures reported.</summary>
        public const float Again = 60f;

        /// <summary>Why the app is not connected, or null when there is nothing to say (no Bluetooth on this device at all).</summary>
        public static string Reason(bool useBluetooth, BluetoothState state)
        {
            if (!useBluetooth) return "not_found";   // the Wi-Fi socket: the Puttr is not answering on the network
            switch (state)
            {
                case BluetoothState.NotAllowed: return "no_permission";
                case BluetoothState.Off: return "bluetooth_off";
                case BluetoothState.Connecting: return "connect_error";
                case BluetoothState.Scanning: return "not_found";
                default: return null;
            }
        }

        /// <summary>Bluetooth off or refused is known at once; "not found" only after looking for a while.</summary>
        public static bool Ready(string reason, float lookedFor) => reason == "bluetooth_off" || reason == "no_permission" || lookedFor >= FailAfter;

        public static bool Due(float last, float now) => now - last >= Again;

        static bool _online, _sent;
        static float _onlineAt, _lookingSince = -1f, _lastFail = -1000f;
        static int _tries;

        /// <summary>Called once the app is up: watches the Puttr's connection once a second.</summary>
        public static void Begin(App app) => app.Toasts.schedule.Execute(() => Tick(app)).Every(1000);

        static void Tick(App app)
        {
            if (Fixtures.On || app.Profile == null) return;
            PuttrConsole c = Green.Peek;
            if (c == null) return;
            float now = Time.realtimeSinceStartup;
            bool online = c.Online;
            if (online)
            {
                if (!_online) { _onlineAt = now; _sent = false; }
                if (!_sent && now - _onlineAt >= Settle)
                {
                    _sent = true;
                    bool bluetooth = c.Bluetooth != null && c.Bluetooth.Connected;
                    string version = bluetooth ? c.Bluetooth.Version : c.Version;
                    float took = _lookingSince >= 0f ? _onlineAt - _lookingSince : -1f;
                    Analytics.Track("puttr_connected",
                        "firmware", version ?? "", "link", bluetooth ? "bluetooth" : "wifi", "seconds", Mathf.Round(took), "tries", _tries,
                        "hole_x", c.HasHole ? Mathf.Round(c.Hole.X) : 0f, "hole_y", c.HasHole ? Mathf.Round(c.Hole.Y) : 0f, "hole_d", c.HasHole ? Mathf.Round(c.Hole.Diameter) : 0f,
                        "hole_assumed", !c.HasHole || c.HoleIsAssumed);
                    _tries = 0;
                }
                _lookingSince = -1f;
            }
            else
            {
                if (_online && app.Games != null && app.Games.Busy) Analytics.Track("puttr_dropped", "seconds", Mathf.Round(now - _onlineAt));
                bool wanted = ConnectSheet.Showing > 0 || ConnectGate.Up;
                if (!wanted) _lookingSince = -1f;
                else
                {
                    if (_lookingSince < 0f) _lookingSince = now;
                    string reason = Reason(c.useBluetooth, c.Bluetooth != null ? c.Bluetooth.State : BluetoothState.Unavailable);
                    if (reason != null && Ready(reason, now - _lookingSince) && Due(_lastFail, now))
                    {
                        _lastFail = now;
                        _tries++;
                        Analytics.Track("puttr_connect_failed", "reason", reason, "error", c.Bluetooth != null ? c.Bluetooth.LastError ?? "" : "", "tries", _tries, "seconds", Mathf.Round(now - _lookingSince));
                    }
                }
            }
            _online = online;
        }
    }
}
