// A live 1v1's video call (puttr-app multiplayer/GameLobby.js). A random opponent's saved round is RandomMatch.cs.
//
//   LiveVideo            POST /video/agora/token {channelName: "MP_<gameId>", uid: profile.id},
//                        the opponent large, yourself small at the top right with a mute button
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace PuttrApp
{
    /// <summary>The video in a live 1v1 (GameLobby): Agora on channel MP_{game id}, as the numeric profile id.</summary>
    public sealed class LiveVideo
    {
        public readonly VisualElement Root;
        readonly Label _status;
        bool _muted, _on;

        public LiveVideo(string gameId)
        {
            _status = Ui.Text("Connecting video", "muted center", Ui.Regular);
            Label mic = Ui.Text("Mute", "scope-text", Ui.Bold);
            VisualElement mute = Ui.Box("scope", mic);
            mute.style.position = Position.Absolute; mute.style.left = 8; mute.style.bottom = 8;
            mute.OnTap(() => { _muted = !_muted; Capture.One.Mute(_muted); mic.text = _muted ? "Unmute" : "Mute"; mute.style.backgroundColor = _muted ? (StyleColor)(Color)Ui.Red : new StyleColor(StyleKeyword.Null); });
            Root = Ui.Box("sheet-card", _status);
            Root.style.height = 220;
            Root.style.justifyContent = Justify.Center;
            Root.Add(mute);
            // A game made while play records are held (-app2HoldPlay) has a local id ("local-1"), the same on every phone:
            // a call on that channel would put strangers on each other's screens.
            if (gameId.StartsWith("local-", System.StringComparison.Ordinal)) { Root.style.display = DisplayStyle.None; return; }
            if (!Capture.Supported || Kid.IsKid(App.I.Profile)) { _status.text = Capture.Supported ? "" : "Video needs the phone app."; Root.style.display = Capture.Supported ? DisplayStyle.None : DisplayStyle.Flex; return; }
            int uid = J.Int(App.I.Profile, "id");
            if (uid <= 0) uid = Random.Range(1, 10000000);
            Capture.One.BeginCall("MP_" + gameId, uid);
            _on = true;
            Capture.One.Changed += Place;
            Root.RegisterCallback<GeometryChangedEvent>(_ => Place());
            Root.RegisterCallback<DetachFromPanelEvent>(_ => Stop());
            Root.schedule.Execute(Place).Every(1000).Until(() => !_on);
        }

        // The native views sit over the app: the opponent fills this card, you sit small in its top right.
        void Place()
        {
            if (!_on || Root.panel == null) return;
            Rect all = Root.panel.visualTree.layout, r = Root.worldBound;
            if (all.width <= 0 || all.height <= 0) return;
            Rect share = new Rect(r.x / all.width, r.y / all.height, r.width / all.width, r.height / all.height);
            bool joined = Capture.One.RemoteUid != 0;
            _status.text = Capture.One.Now == Capture.State.Failed ? Capture.One.Problem : joined ? "" : "Waiting on opponent...";
            Capture.One.PlaceRemote(joined ? share : new Rect(0, 0, 0, 0));
            float w = share.width * 0.3f, h = w * (all.width / all.height) * (177f / 123f);
            Capture.One.Place(new Rect(share.xMax - w - 0.02f, share.y + 0.01f, w, Mathf.Min(h, share.height * 0.9f)));
        }

        /// <summary>
        /// The match is over: end the call and take the card away. The native views sit over the app, so they
        /// must go before the final screen is drawn where they were.
        /// </summary>
        public void End()
        {
            Stop();
            Root.style.display = DisplayStyle.None;
        }

        void Stop()
        {
            if (!_on) return;
            _on = false;
            Capture.One.Changed -= Place;
            Capture.One.End();
        }
    }
}
