// Mini Golf: six parks of eighteen crazy golf holes, played nine or eighteen at a time (PuttrArcade MiniGolfMode.cs;
// the holes are MiniGolfCourse.cs and MiniGolfParks.cs). The first park is The Boardwalk, whose first six holes are
// Windmill's; then Tiki Falls, Neon Arcade, Black Diamond, Dead Man's Cove and Lunar Links.
//
// TESTERS ONLY for now (Matt, 2026-11-28): it has its own top tab on Play, shown to a profile with isTester, and it
// is in no other list: not Local, not Tracks, not Versus, not Venue Mode. That is why its row lives here and not in
// ArcadeExtras. The games row (puttr-api migrations/add_mini_golf_game.sql, id 1622) stays published = 0.
using System.Collections.Generic;
using PuttrArcade;
using UnityEngine;
using UnityEngine.UIElements;

namespace PuttrApp
{
    public static class MiniGolf
    {
        public const string GameType = "MINIGOLF";
        public const string Tab = "Mini Golf";

        const string Json = "{\"id\": 1622, \"gameType\": \"MINIGOLF\", \"title\": \"Mini Golf\", \"description\": \"Crazy golf in six parks, from a seaside boardwalk to the Moon. Nine holes or eighteen. Fewest strokes wins.\", \"rules\": \"Play the front nine, the back nine or all eighteen, and every Player plays a hole out before the next. Each putt is one stroke, and the ball plays on from where it stops. Putt from the distance on screen. Inside 11 feet it is the real putt: make it and it drops, miss and it rolls out just as far and as wide as it did on the mat. Longer, putt a quarter of the way: the miss is scaled back up. Under 3 feet is a gimme for one stroke. Water costs a stroke, a shut door sends the ball back, and six strokes is the most on a hole. Fewest wins.\", \"difficulty\": 4, \"putts\": 0, \"distance\": 0, \"multiPlayer\": 3, \"hasLeaderboard\": 0, \"isOnline\": 0, \"gameCat\": \"MINIGOLF\", \"skills\": \"speed,angle\", \"leaderboardOrder\": \"asc\"}";

        static object _row;

        /// <summary>The catalogue row: this app is its only catalogue.</summary>
        public static object Row => _row ?? (_row = J.Parse(Json));

        /// <summary>Who is offered Mini Golf: a profile with isTester (and a fixture run or the editor, to check it).</summary>
        public static bool Offered(object profile) => Fixtures.On || Application.isEditor || J.Flag(profile, "isTester");
    }

    /// <summary>Play's Mini Golf tab: the parks, one row each. A row opens that park's page.</summary>
    public sealed class MiniGolfScreen : AppScreen
    {
        public MiniGolfScreen(App app)
        {
            GolfPark[] parks = MiniGolfCourse.Parks;
            Root = Page.Make(app, MiniGolf.Tab, out VisualElement body);

            var top = Ui.Box("pad");
            Label eyebrow = Ui.Caps("Tester preview   ·   " + parks.Length + " parks");
            eyebrow.style.marginTop = 16;
            top.Add(eyebrow);
            Label name = Ui.Title("Mini Golf");
            name.style.marginTop = 4;
            top.Add(name);
            Label blurb = Ui.Text("Eighteen holes of crazy golf in every park. Play the front nine, the back nine or all eighteen.", "sub wrap", Ui.Regular);
            blurb.style.marginTop = 8;
            top.Add(blurb);
            body.Add(top);

            body.Add(Ui.Section("Parks"));
            VisualElement block = Ui.Box("card vs-list");
            for (int i = 0; i < parks.Length; i++)
            {
                GolfPark park = parks[i];
                int index = i;
                Label number = Ui.Num((i + 1).ToString(), "num-20");
                number.style.width = 34;
                VisualElement words = Ui.Box("grow", Ui.Text(park.Name, "body", Ui.Bold), Ui.Text(park.Tags, "body-2", Ui.Regular));
                Label par = Ui.Caps("Par " + park.Par(0, park.Holes.Length));
                par.style.marginLeft = 12;
                block.Add(Ui.Box(i == 0 ? "vs-row vs-row-first" : "vs-row", number, words, par).OnTap(() => app.Push(new MiniGolfParkScreen(app, index))));
            }
            body.Add(Ui.Box("pad", block));
        }
    }

    /// <summary>One park's page: the park, Play, and its two nines hole by hole.</summary>
    public sealed class MiniGolfParkScreen : AppScreen
    {
        public const string ParkPref = "app2.miniGolfPark";

        public MiniGolfParkScreen(App app, int index)
        {
            GolfPark[] parks = MiniGolfCourse.Parks;
            index = Mathf.Clamp(index, 0, parks.Length - 1);
            GolfPark park = parks[index];
            Root = Page.Make(app, park.Name, out VisualElement body);
            int half = park.Holes.Length / 2;

            var top = Ui.Box("pad");
            Label eyebrow = Ui.Caps("Park " + (index + 1) + " of " + parks.Length + "   ·   " + park.Tags);
            eyebrow.style.marginTop = 16;
            top.Add(eyebrow);
            Label blurb = Ui.Text(park.Blurb, "sub wrap", Ui.Regular);
            blurb.style.marginTop = 8;
            blurb.style.marginBottom = 16;
            top.Add(blurb);
            top.Add(Ui.StatStrip((park.Holes.Length.ToString(), "Holes"), (park.Par(0, park.Holes.Length).ToString(), "Par"), ("1 to 4", "Players")));
            // The one main button: the game page, where the nine, the Players and the difficulty are picked.
            VisualElement play = Ui.Button("Play", () =>
            {
                MiniGolfMode.ParkIndex = index;
                PlayerPrefs.SetInt(ParkPref, index);
                app.Push(new GameScreen(app, MiniGolf.Row));
            });
            play.style.marginTop = 16;
            top.Add(play);
            body.Add(top);

            for (int nine = 0; nine < 2; nine++)
            {
                int from = nine * half;
                body.Add(Ui.Section(park.Nines[nine] + "   ·   " + (nine == 0 ? "Front 9" : "Back 9") + "   ·   Par " + park.Par(from, half)));
                VisualElement block = Ui.Box("card vs-list");
                for (int i = from; i < from + half; i++)
                {
                    GolfHole hole = park.Holes[i];
                    Label number = Ui.Num((i + 1).ToString(), "num-20");
                    number.style.width = 34;
                    VisualElement words = Ui.Box("grow", Ui.Text(hole.Name, "body", Ui.Bold), Ui.Text(hole.Hook, "body-2", Ui.Regular));
                    Label par = Ui.Caps("Par " + hole.Par);
                    par.style.marginLeft = 12;
                    block.Add(Ui.Box(i == from ? "vs-row vs-row-first" : "vs-row", number, words, par));
                }
                body.Add(Ui.Box("pad", block));
            }
        }
    }
}
