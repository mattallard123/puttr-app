// Mini Golf: a park of eighteen holes, played nine or eighteen at a time. The first park is The Boardwalk.
//
// It plays as Windmill does (WindmillMode.cs), whose six holes are this park's first six:
//
//   stroke every real putt is one stroke on the hole on screen. The ball plays on from where it stops,
//          up to six strokes a hole.
//   aim    every hole has a route from tee to cup. The stroke sets off toward the next point on it.
//   mat    a stroke of 11 ft or less is putted from its real length, a longer one from a quarter of it,
//          and the mat putt's miss is scaled back up by that ratio.
//   make   inside the level's window it runs the dotted line exactly; outside it burns the edge.
//   gimme  a ball that stops under 3 ft from the cup taps in, for a stroke.
//
// The holes are data (MiniGolfCourse.cs). Beyond Windmill's kerbs, bumpers, sand, water and mill, a hole can
// have: doorways that open and shut on a clock (the lighthouse, the big wheel, the clown), a loop, a mound,
// a tower with a slide whose way out is picked by pace, crabs that walk the lane, missing planks to carry,
// the penny pusher's shelf, and a gull.
using System.Collections;
using System.Collections.Generic;
using Puttr;
using UnityEngine;

namespace PuttrArcade
{
    public sealed partial class MiniGolfMode : StageMode
    {
        public const string Title = "Mini Golf";

        /// <summary>0 the front nine, 1 the back nine, 2 all eighteen (MiniGolfCourse.Rounds). Set by the app's game page.</summary>
        public static int Round;

        /// <summary>Which park is played, counting into MiniGolfCourse.Parks. Set by the app's park page.</summary>
        public static int ParkIndex;

        public static GolfPark Park => MiniGolfCourse.Parks[Mathf.Clamp(ParkIndex, 0, MiniGolfCourse.Parks.Length - 1)];

        /// <summary>The camera: 0 Broadcast (the whole hole, from the side), 1 Tee (behind the ball), 2 Top (straight down).
        /// Left and right change it, and so does the pill on screen. Kept between rounds.</summary>
        public static int View;
        public static readonly string[] Views = { "Broadcast", "Tee", "Top" };
        const string ViewPref = "app2.miniGolfCam";
        public override string ViewName => Views[Mathf.Clamp(View, 0, Views.Length - 1)];
        public override void Nudge(int direction)
        {
            View = (View + (direction < 0 ? Views.Length - 1 : 1)) % Views.Length;
            PlayerPrefs.SetInt(ViewPref, View);
            Arcade.Hud.SetView(ViewName);
        }

        public override string Name => Title;
        public override string VoicePrefix => "windmill";   // the same calls: a distance, and the center tee
        public override bool DealsTee => false;
        public override int Putter => _player;
        public override string Blurb => "Crazy golf in six parks.\nNine holes or eighteen.\nFewest strokes wins.";
        public override GameAudio.Scene Sound => GameAudio.Scene.Table;
        // Its own park and fanfare once recorded; Windmill's until then.
        public override string BedSlot => GameAudio.Has("minigolf_park_loop") ? "minigolf_park_loop" : WindmillBed;
        public override string EndSlot => GameAudio.Has("minigolf_ace") ? "minigolf_ace" : WindmillEnd;
        static string WindmillBed => "windmill" + "_park_loop";
        static string WindmillEnd => "windmill" + "_ace";
        public override int Score(int player) => Totals()[player];
        public override string ScoreWord(int n) => n == 1 ? "stroke" : "strokes";
        public override bool LowerIsBetter => true;
        public override string ScoreUnit => "strokes";
        public override string Rule => "Each putt is one stroke. Pace sets how far it rolls, line bends the shot.";
        public override string Icon => "Joystick";
        public override Color Accent => new Color(0.85f, 0.27f, 0.23f);
        public override string[] Tags => new[] { "9 or 18 holes", "Line and pace" };
        public override int Difficulty => 2;
        public override int MaxPlayers => 4;
        public override string[] HowTo => new[]
        {
            "Nine holes or all eighteen, and every Player plays a hole out before the next. Each putt is one stroke, and the ball plays on from where it stops.",
            "Putt from the distance on screen. Inside 11 feet it is the real putt: make it and it drops, miss and it rolls out just as far and as wide as it did on the mat. Longer, putt a quarter of the way: the miss is scaled back up.",
            "Under 3 feet is a gimme for one stroke. Water costs a stroke, a shut door sends the ball back, and six strokes is the most on a hole. Fewest wins.",
        };

        const int MaxStrokes = 6;
        const float UnitsPerFoot = 4f;
        const float BallR = 1.5f, CupR = 3.2f;
        const float Gimme = 3f * UnitsPerFoot;
        const float RealUpToFt = 11f, LagDivisor = 4f;
        const float FeltY = 1.2f, KerbTop = 3.4f, KerbHalf = 1f;
        const float Reach = BallR + KerbHalf;

        // The stroke.
        const float Decel = 43f, SandDrag = 3f, StopSpeed = 1.2f;
        const float WallKeep = 0.7f, BumperKick = 12f, CaptureSpeed = 62f;
        const int MaxKicks = 4;
        const float NearPoint = 8f;
        const float Step = 1f / 240f;
        /// <summary>How hard a mound pushes at its edge, in units a second squared: over twice what the felt holds back.</summary>
        const float HillPush = 95f;

        // The windmill.
        const float BladeSpeed = 45f, BlockDeg = 12f, BladeLength = 13f;
        const float DoorTop = 5.5f, HubUp = 9f, BladesOut = 7.8f;

        // The big wheel: eight cars, its hub just above the deck, so half of it turns in the sea under the lane.
        const int WheelCars = 8;
        const float WheelR = 13.5f, WheelHub = 3f;

        static Vector2 P(float x, float z) => new Vector2(x, z);

        // What was built for one hole.
        sealed class Course
        {
            public GameObject Root;
            public GolfSeg[] Solid;
            public Transform[] Bumpers;
            public float[] Pulse;
            public Transform Blades, Lamp, Door, Jaw, Wheel, Gull;
            public Transform[] Cars, Movers, Blocks, Doors, Spinners, Tides;
            public GameObject[] Puffs;
        }

        // Broadcast is the view every hole is laid out for. Tee stands behind the ball and looks down the stroke;
        // Top looks straight down on the plan.
        bool Live => _order != null && _score != null && !Over && !_posing;
        Vector2 AimDir
        {
            get
            {
                Vector2 d = Target(Hole, _lie) - _lie;
                return d.sqrMagnitude > 0.01f ? d.normalized : Vector2.right;
            }
        }
        public override Vector3 CameraPosition
        {
            get
            {
                if (!Live || View == 0) return At(0f, 133f, -98f);
                if (View == 2) return At(0f, 205f, -5f);
                Vector2 back = _lie - AimDir * 44f;
                return At(back.x, 25f, back.y);
            }
        }
        public override Vector3 CameraLook
        {
            get
            {
                if (!Live || View == 0) return At(0f, 0f, -3f);
                if (View == 2) return At(0f, 0f, 0f);
                Vector2 on = _lie + AimDir * 30f;
                return At(on.x, 0f, on.y);
            }
        }
        public override float CameraFov => Live && View == 1 ? 40f : 30f;
        public override float ShadowDistance => 320f;

        // The card: the windmill hole, from low enough to see the mill stand up.
        public override Vector3 CardFrom => At(0f, 62f, -78f);
        public override Vector3 CardLook => At(0f, 9f, 2f);
        public override float CardFov => 30f;
        // The card is always The Boardwalk's windmill, whichever park was played last.
        bool _posing;
        public override void PoseForCard() { _posing = true; ShowPark(MiniGolfCourse.Boardwalk); Show(MiniGolfCourse.Boardwalk.Holes[2]); }
        public override void AfterCard() { _posing = false; ShowPark(Park); Show(Hole); }

        readonly Dictionary<GolfHole, Course> _courses = new Dictionary<GolfHole, Course>();
        Course _shown;
        Paint _paint;
        Transform _ball;
        GameObject _shadow;
        LineRenderer _aim;
        int[] _order = { 0 };
        int _players, _at, _player, _strokes;
        int[,] _score;
        Vector2 _lie;
        float _time;
        bool _announce;

        GolfHole Hole => Park.Holes[Mathf.Clamp(_order[Mathf.Clamp(_at, 0, _order.Length - 1)], 0, Park.Holes.Length - 1)];
        int HoleNumber => _order[Mathf.Clamp(_at, 0, _order.Length - 1)] + 1;

        // ── The set ─────────────────────────────────────────────────────────

        sealed class Paint
        {
            public Material Felt, Kerb, Wood, Red, White, Dark, Sand, Water, Bank, Flag, Tee, Yellow, Blue, Steel, Glass, Skin;
            // What a park changes (MiniGolfSets.cs): the corner posts, its own colour, slick felt, lava, and light.
            public Material Post, Accent, Slick, Lava, Glow;
            public GolfTheme Theme;
        }

        Texture2D _turf, _blades;

        public override void Build()
        {
            Props.Grass(out _turf, out _blades);
            Texture2D turf = _turf, blades = _blades;
            _paint = new Paint
            {
                Felt = Make.Lit(new Color(0.85f, 1f, 1.15f), 0.12f, 0f, turf, blades, 0.8f),
                Kerb = Make.Lit(new Color(0.93f, 0.9f, 0.82f), 0.35f),
                Wood = Make.Lit(new Color(0.5f, 0.32f, 0.16f), 0.3f),
                Red = Make.Lit(new Color(0.8f, 0.2f, 0.16f), 0.4f),
                White = Make.Lit(new Color(0.95f, 0.94f, 0.9f), 0.4f),
                Dark = Make.Lit(new Color(0.02f, 0.05f, 0.03f), 0.1f),
                Sand = Make.Lit(new Color(0.82f, 0.71f, 0.48f), 0.08f),
                Water = Make.Lit(new Color(0.1f, 0.4f, 0.78f), 0.92f),
                Bank = Make.Lit(new Color(0.42f, 0.44f, 0.46f), 0.3f),
                Flag = Make.Lit(Make.Amber, 0.3f),
                Tee = Make.Glow(new Color(1f, 1f, 1f, 0.4f), false),
                Yellow = Make.Lit(new Color(0.93f, 0.76f, 0.2f), 0.4f),
                Blue = Make.Lit(new Color(0.26f, 0.6f, 0.85f), 0.4f),
                Steel = Make.Lit(new Color(0.72f, 0.75f, 0.78f), 0.8f, 0.6f),
                Glass = Make.Emissive(new Color(1f, 0.93f, 0.6f), new Color(1f, 0.85f, 0.45f) * 1.6f),
                Skin = Make.Lit(new Color(0.97f, 0.9f, 0.82f), 0.3f),
            };
            _paint.Post = _paint.Red;
            _paint.Accent = _paint.Red;
            _paint.Slick = Make.Lit(new Color(0.74f, 0.88f, 0.97f), 0.95f);
            _paint.Lava = Make.Emissive(new Color(1f, 0.36f, 0.06f), new Color(1f, 0.26f, 0.02f) * 0.9f, 0.3f);
            _paint.Glow = Make.Glow(new Color(1f, 1f, 1f, 0.6f), false);
            _paint.Theme = GolfTheme.Boardwalk;
            _paints[GolfTheme.Boardwalk] = _paint;
            ShowPark(Park);

            Make.Ball(out Texture2D dimples, out Texture2D dimpleNormal);
            _ball = Shape(PrimitiveType.Sphere, "Ball", Root, Vector3.zero, Vector3.one * BallR * 2f, Make.Lit(Color.white, 0.6f, 0f, dimples, dimpleNormal, 0.6f)).transform;
            _shadow = Card("Ball shadow", Root, Vector3.zero, new Vector2(BallR * 3.4f, BallR * 3.4f), Make.Glow(new Color(0f, 0f, 0f, 0.5f), false, Make.SoftDot()));
            _shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            _aim = Stroke(Root, "Aim", new Color(1f, 1f, 1f, 0.9f), 0.7f, false);
            Material dots = Make.Glow(new Color(1f, 1f, 1f, 0.9f), false, Dashes());
            dots.SetTextureScale("_MainTex", new Vector2(0.4f, 1f));
            _aim.sharedMaterial = dots;
            _aim.textureMode = LineTextureMode.Tile;
            _aim.numCapVertices = 0;

            Show(Park.Holes[0]);
            _lie = Park.Holes[0].Tee;
            PlaceBall(_lie, 0f);
        }

        // The park: a plank deck over the sea, a rail with red-topped posts, beach huts and a lighthouse along the back.
        void BuildBoardwalk(Transform Root)
        {
            Sun(Root, new Vector3(50f, 150f, 0f), new Color(1f, 0.97f, 0.9f), 1.6f);
            Sun(Root, new Vector3(42f, -24f, 0f), new Color(0.82f, 0.9f, 1f), 0.85f).shadows = LightShadows.None;
            Sky(Root, new Color(0.55f, 0.78f, 0.93f));
            Shape(PrimitiveType.Cube, "Sea", Root, new Vector3(0f, -9f, 20f), new Vector3(1200f, 2f, 900f), Make.Lit(new Color(0.12f, 0.42f, 0.66f), 0.9f));
            Material plank = Make.Lit(new Color(0.62f, 0.47f, 0.31f), 0.25f, 0f, Make.Wood(11));
            plank.SetTextureScale("_BaseMap", new Vector2(6f, 10f));
            Shape(PrimitiveType.Cube, "Deck", Root, new Vector3(0f, -3f, 6f), new Vector3(236f, 6f, 150f), plank);
            Material seam = Make.Lit(new Color(0.3f, 0.21f, 0.13f), 0.1f);
            for (float x = -112f; x <= 112f; x += 8f)
                Shape(PrimitiveType.Cube, "Seam", Root, new Vector3(x, 0.02f, 6f), new Vector3(0.35f, 0.06f, 150f), seam).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Material rope = Make.Lit(new Color(0.8f, 0.72f, 0.55f), 0.2f);
            foreach (float z in new[] { 79f, -67f })
            {
                for (float x = -112f; x <= 112f; x += 16f)
                {
                    Shape(PrimitiveType.Cylinder, "Post", Root, new Vector3(x, 4f, z), new Vector3(1.6f, 4f, 1.6f), _paint.White);
                    Shape(PrimitiveType.Sphere, "Post cap", Root, new Vector3(x, 8.4f, z), Vector3.one * 2.2f, _paint.Red);
                }
                Props.Rod("Rope", Root, new Vector3(-112f, 6.4f, z), new Vector3(112f, 6.4f, z), 0.3f, rope);
            }
            Material[] huts = { _paint.Yellow, _paint.Blue, _paint.Red, Make.Lit(new Color(0.42f, 0.77f, 0.54f), 0.4f) };
            for (int i = 0; i < huts.Length; i++)
            {
                float x = -100f + i * 15f;
                Shape(PrimitiveType.Cube, "Hut", Root, new Vector3(x, 6f, 66f), new Vector3(12f, 12f, 11f), huts[i]);
                Make.MeshObject("Hut roof", Root, Frustum(7.4f, 0.3f, 5f), _paint.White).transform.localPosition = new Vector3(x, 12f, 66f);
                Shape(PrimitiveType.Cube, "Hut door", Root, new Vector3(x, 4f, 60.4f), new Vector3(4f, 8f, 0.3f), _paint.White);
            }
            var tower = new GameObject("Park lighthouse").transform;
            tower.SetParent(Root, false);
            tower.localPosition = new Vector3(98f, 0f, 64f);
            for (int i = 0; i < 5; i++)
                Shape(PrimitiveType.Cylinder, "Band", tower, new Vector3(0f, 3.5f + i * 7f, 0f), new Vector3(13f - i * 1.3f, 3.5f, 13f - i * 1.3f), i % 2 == 0 ? _paint.Red : _paint.White);
            Shape(PrimitiveType.Cylinder, "Gallery", tower, new Vector3(0f, 35.4f, 0f), new Vector3(10f, 0.4f, 10f), _paint.Dark);
            Shape(PrimitiveType.Cylinder, "Lamp", tower, new Vector3(0f, 38.2f, 0f), new Vector3(5f, 2.4f, 5f), _paint.Glass);
            Make.MeshObject("Cap", tower, Frustum(3.6f, 0.2f, 4f), _paint.Red).transform.localPosition = new Vector3(0f, 40.6f, 0f);
        }

        // A hole is built the first time it is shown, and only the hole in play is switched on.
        void Show(GolfHole hole)
        {
            if (_paint == null) return;
            if (!_courses.TryGetValue(hole, out Course course)) _courses[hole] = course = BuildHole(hole);
            if (_shown != null && _shown != course) _shown.Root.SetActive(false);
            course.Root.SetActive(true);
            _shown = course;
        }

        Course Built => _courses[Hole];

        GolfPark ParkOf(GolfHole hole)
        {
            foreach (GolfPark park in MiniGolfCourse.Parks) if (System.Array.IndexOf(park.Holes, hole) >= 0) return park;
            return Park;
        }

        Course BuildHole(GolfHole hole)
        {
            GolfPark park = ParkOf(hole);
            Paint paint = PaintFor(park.Theme);
            int index = System.Array.IndexOf(park.Holes, hole);
            var course = new Course { Root = new GameObject(park.Name + " " + (index + 1)) };
            Transform root = course.Root.transform;
            root.SetParent(Root, false);

            var solid = new List<GolfSeg>();
            Make.MeshObject("Felt", root, Felt(hole.Outline), hole.Grip < 1f ? paint.Slick : paint.Felt).transform.localPosition = new Vector3(0f, FeltY, 0f);
            for (int i = 0; i < hole.Outline.Length; i++)
            {
                var edge = new GolfSeg { A = hole.Outline[i], B = hole.Outline[(i + 1) % hole.Outline.Length] };
                solid.Add(edge);
                Kerb(root, edge, paint.Kerb);
                Post(root, edge.A, paint.Post);
            }
            for (int i = 0; i < hole.Walls.Length; i++)
            {
                GolfSeg wall = hole.Walls[i];
                solid.Add(wall);
                Kerb(root, wall, paint.Kerb);
                Post(root, wall.A, paint.Kerb);
                Post(root, wall.B, paint.Kerb);
                if (hole.Chairs) Chair(root, wall, i % 4 < 2 ? paint.Red : paint.Blue, paint);
                if (hole.Flags) SlalomFlag(root, wall, i % 2 == 0 ? paint.Red : paint.Blue);
            }
            solid.AddRange(hole.Unseen);
            course.Solid = solid.ToArray();

            foreach (GolfOval sand in hole.Sand) Patch("Sand", root, sand, 0f, 0.05f, paint.Sand);
            Material wet = hole.Lava ? paint.Lava : paint.Water;
            foreach (GolfOval water in hole.Water)
            {
                Patch("Pond edge", root, water, 1.2f, 0.04f, paint.Bank);
                Patch("Water", root, water, 0f, 0.07f, wet);
            }
            foreach (GolfRect sea in hole.Sea) Slab("Sea", root, sea, 0.07f, hole.Wet == "In the ravine" ? paint.Dark : wet);
            foreach (GolfRect gap in hole.Gaps)
            {
                // Missing planks: the sea shows through, with a red lip to take off from on either side.
                Slab("Gap", root, gap, 0.07f, hole.Wet == "In the water" ? wet : paint.Dark);
                foreach (float x in new[] { gap.X0 - 1.6f, gap.X1 + 1.6f })
                {
                    GameObject lip = Shape(PrimitiveType.Cube, "Lip", root, new Vector3(x, FeltY + 0.5f, (gap.Z0 + gap.Z1) * 0.5f), new Vector3(3.4f, 0.4f, gap.Z1 - gap.Z0 - 2.4f), paint.Red);
                    lip.transform.localRotation = Quaternion.Euler(0f, 0f, x < gap.X0 ? 16f : -16f);
                }
            }

            course.Bumpers = new Transform[hole.Bumpers.Length];
            course.Pulse = new float[hole.Bumpers.Length];
            for (int i = 0; i < hole.Bumpers.Length; i++)
            {
                GolfBumper b = hole.Bumpers[i];
                var bumper = new GameObject("Bumper").transform;
                bumper.SetParent(root, false);
                bumper.localPosition = new Vector3(b.X, FeltY, b.Z);
                course.Bumpers[i] = bumper;
                if (b.Solid) continue;
                BuildBumper(bumper, b.R, paint);
            }

            foreach (GolfGate gate in hole.Gates)
            {
                if (gate.Kind == GolfGateKind.Mill) course.Blades = BuildMill(root, gate.At, paint);
                if (gate.Kind == GolfGateKind.Lighthouse) BuildLighthouse(course, root, gate, paint);
                if (gate.Kind == GolfGateKind.Wheel) BuildWheel(course, root, gate, paint);
                if (gate.Kind == GolfGateKind.Clown) BuildClown(course, root, gate, paint);
            }
            if (hole.Loop != null) BuildLoop(root, hole.Loop, paint);
            foreach (GolfHill hill in hole.Hills)
            {
                if (hill.Height > 0f) BuildHill(root, hill, paint);
                else BuildBowl(root, hill, paint);
            }
            foreach (GolfPipe pipe in hole.Pipes)
            {
                if (pipe.Wheel) continue;
                if (pipe.Look == GolfPipeLook.Tower) BuildTower(root, hole, pipe, paint);
                else BuildPipe(root, hole, pipe, paint);
            }
            BuildDoors(course, root, hole, paint);
            BuildZones(course, root, hole, paint);
            BuildSpinners(course, root, hole, paint);
            BuildTides(course, root, hole, paint);

            course.Movers = new Transform[hole.Movers.Length];
            for (int i = 0; i < hole.Movers.Length; i++) course.Movers[i] = hole.Movers[i].Look == GolfMoverLook.Crab ? BuildCrab(root, hole.Movers[i], paint) : BuildMover(root, hole.Movers[i], paint);
            course.Blocks = new Transform[hole.Blocks.Length];
            for (int i = 0; i < hole.Blocks.Length; i++)
            {
                GolfBlock b = hole.Blocks[i];
                var shelf = new GameObject("Shelf").transform;
                shelf.SetParent(root, false);
                Shape(PrimitiveType.Cube, "Shelf top", shelf, new Vector3(0f, FeltY + 2f, 0f), new Vector3(b.Half.x * 2f, 4f, b.Half.y * 2f), paint.Steel);
                Shape(PrimitiveType.Cube, "Shelf face", shelf, new Vector3(-b.Half.x - 0.1f, FeltY + 2f, 0f), new Vector3(0.3f, 3f, b.Half.y * 2f - 1f), paint.Yellow);
                // The cabinet it slides out of, and a few pennies.
                Shape(PrimitiveType.Cube, "Cabinet", root, new Vector3(b.A.x + b.Half.x + 1f, FeltY + 5f, b.A.y), new Vector3(4f, 10f, b.Half.y * 2f + 2f), paint.Red);
                course.Blocks[i] = shelf;
            }
            if (hole.Gull is GolfOval gull)
            {
                GameObject ring = Make.MeshObject("Gull's patch", root, Make.Ring(0.93f, 1f), Make.Glow(new Color(1f, 1f, 1f, 0.55f), false));
                ring.transform.localPosition = new Vector3(gull.X, FeltY + 0.06f, gull.Z);
                ring.transform.localScale = new Vector3(gull.RX, 1f, gull.RZ);
                ring.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                course.Gull = BuildGull(root, new Vector3(gull.X, 0f, 11.6f), paint);
            }
            if (hole.Trap is GolfOval trap)
            {
                // Thin ice: a paler patch with a ring round it.
                Patch("Thin ice", root, trap, 0f, 0.09f, Make.Transparent(new Color(0.9f, 0.97f, 1f, 0.55f), 0.95f));
                GameObject ring = Make.MeshObject("Thin ice edge", root, Make.Ring(0.95f, 1f), paint.Glow);
                ring.transform.localPosition = new Vector3(trap.X, FeltY + 0.11f, trap.Z);
                ring.transform.localScale = new Vector3(trap.RX, 1f, trap.RZ);
                ring.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            GameObject tee = Make.MeshObject("Tee", root, Make.Disc(2.2f), paint.Tee);
            tee.transform.localPosition = Flat(hole.Tee, 0.06f);
            tee.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Lay(Words(root, "TEE", Flat(hole.Tee + new Vector2(0f, -5f), 0.1f), 1.5f, new Color(1f, 1f, 1f, 0.8f)));

            Vector2 cup = hole.Cup;
            float up = Height(hole, cup);
            Make.MeshObject("Cup", root, Make.Disc(CupR), paint.Dark).transform.localPosition = Flat(cup, up + 0.05f);
            Make.MeshObject("Cup rim", root, Make.Ring(CupR, CupR + 0.35f), paint.White).transform.localPosition = Flat(cup, up + 0.06f);
            Props.Rod("Flag stick", root, Flat(cup, up), Flat(cup, up + 14f), 0.2f, paint.White);
            Make.MeshObject("Flag", root, Pennant(6f, 3.4f), paint.Flag).transform.localPosition = Flat(cup, up + 10.4f);
            course.Root.SetActive(false);
            return course;
        }

        static void Lay(TextMesh words) => words.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        static void Kerb(Transform parent, GolfSeg s, Material paint)
        {
            Vector2 along = s.B - s.A, mid = (s.A + s.B) * 0.5f;
            GameObject kerb = Shape(PrimitiveType.Cube, "Kerb", parent, new Vector3(mid.x, KerbTop * 0.5f, mid.y), new Vector3(along.magnitude, KerbTop, KerbHalf * 2f), paint);
            kerb.transform.localRotation = Quaternion.Euler(0f, -Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg, 0f);
        }

        static void Post(Transform parent, Vector2 at, Material paint)
        {
            Shape(PrimitiveType.Cylinder, "Post", parent, new Vector3(at.x, KerbTop * 0.5f + 0.15f, at.y), new Vector3(KerbHalf * 2.2f, KerbTop * 0.5f + 0.15f, KerbHalf * 2.2f), paint);
        }

        static void Patch(string name, Transform parent, GolfOval oval, float grow, float lift, Material material)
        {
            GameObject patch = Make.MeshObject(name, parent, Make.Disc(1f), material);
            patch.transform.localPosition = new Vector3(oval.X, FeltY + lift, oval.Z);
            patch.transform.localScale = new Vector3(oval.RX + grow, 1f, oval.RZ + grow);
            patch.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // A flat rectangle just proud of the felt, stopping short of the kerbs.
        static void Slab(string name, Transform parent, GolfRect r, float lift, Material material)
        {
            GameObject slab = Shape(PrimitiveType.Cube, name, parent, new Vector3((r.X0 + r.X1) * 0.5f, FeltY + lift * 0.5f, (r.Z0 + r.Z1) * 0.5f), new Vector3(r.X1 - r.X0, lift, r.Z1 - r.Z0 - KerbHalf * 2f), material);
            slab.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // A deckchair on a stub of kerb: a wooden frame and a striped sling, leaning back from the lane.
        static void Chair(Transform parent, GolfSeg wall, Material cloth, Paint paint)
        {
            Vector2 mid = (wall.A + wall.B) * 0.5f;
            float length = (wall.B - wall.A).magnitude;
            var chair = new GameObject("Deckchair").transform;
            chair.SetParent(parent, false);
            chair.localPosition = new Vector3(mid.x, KerbTop, mid.y);
            chair.localRotation = Quaternion.Euler(0f, 0f, -22f);
            Shape(PrimitiveType.Cube, "Frame", chair, new Vector3(0f, 3.4f, 0f), new Vector3(0.5f, 7.2f, length), paint.Wood);
            for (int i = 0; i < 4; i++)
            {
                float z = -length * 0.5f + (i + 0.5f) * length / 4f;
                Shape(PrimitiveType.Cube, "Sling", chair, new Vector3(-0.3f, 3.6f, z), new Vector3(0.3f, 6.2f, length / 4f - 0.1f), i % 2 == 0 ? cloth : paint.White);
            }
        }

        // A red tower on two piers, a white cap, and four white blades on the side the ball comes from (Windmill's).
        static Transform BuildMill(Transform parent, Vector2 at, Paint paint)
        {
            var mill = new GameObject("Windmill").transform;
            mill.SetParent(parent, false);
            mill.localPosition = new Vector3(at.x, 0f, at.y);
            float sill = FeltY + DoorTop;
            for (int side = -1; side <= 1; side += 2)
                Shape(PrimitiveType.Cube, "Pier", mill, new Vector3(side * 4.5f, sill * 0.5f, 0f), new Vector3(2.2f, sill, 13.2f), paint.Red);
            Shape(PrimitiveType.Cube, "Lintel", mill, new Vector3(0f, sill + 0.4f, 0f), new Vector3(13.6f, 0.8f, 13.6f), paint.White);
            Make.MeshObject("Tower", mill, Frustum(6.5f, 4f, 14f), paint.Red).transform.localPosition = new Vector3(0f, sill + 0.8f, 0f);
            Make.MeshObject("Cap", mill, Frustum(4.7f, 0.2f, 5f), paint.White).transform.localPosition = new Vector3(0f, sill + 14.8f, 0f);
            Shape(PrimitiveType.Cube, "Window", mill, new Vector3(0f, sill + 4f, -5.75f), new Vector3(2.4f, 3f, 0.4f), paint.Dark);
            float hub = sill + HubUp;
            Props.Rod("Axle", mill, new Vector3(0f, hub, -4.5f), new Vector3(0f, hub, -BladesOut - 0.5f), 0.5f, paint.Dark);
            var blades = new GameObject("Blades").transform;
            blades.SetParent(mill, false);
            blades.localPosition = new Vector3(0f, hub, -BladesOut);
            for (int i = 0; i < 4; i++)
            {
                var blade = new GameObject("Blade").transform;
                blade.SetParent(blades, false);
                blade.localRotation = Quaternion.Euler(0f, 0f, i * 90f);
                Shape(PrimitiveType.Cube, "Spar", blade, new Vector3(0f, -BladeLength * 0.5f, 0f), new Vector3(0.7f, BladeLength, 0.5f), paint.Wood);
                Shape(PrimitiveType.Cube, "Sail", blade, new Vector3(0f, -BladeLength + 4.2f, -0.1f), new Vector3(5f, 8.4f, 0.3f), paint.White);
            }
            Shape(PrimitiveType.Sphere, "Hub", blades, Vector3.zero, Vector3.one * 2.2f, paint.Dark);
            return blades;
        }

        // The lighthouse stands across a lane that runs along x: two piers, the tunnel between them, a striped
        // tower, and a lamp that turns. Its door is a slab in the mouth of the tunnel, on the tee's side.
        static void BuildLighthouse(Course course, Transform parent, GolfGate gate, Paint paint)
        {
            var house = new GameObject("Lighthouse").transform;
            house.SetParent(parent, false);
            house.localPosition = new Vector3(gate.At.x, 0f, gate.At.y);
            float sill = FeltY + DoorTop;
            for (int side = -1; side <= 1; side += 2)
                Shape(PrimitiveType.Cube, "Pier", house, new Vector3(0f, sill * 0.5f, side * 4.5f), new Vector3(13.2f, sill, 2.2f), paint.White);
            Shape(PrimitiveType.Cube, "Lintel", house, new Vector3(0f, sill + 0.4f, 0f), new Vector3(13.6f, 0.8f, 13.6f), paint.Dark);
            for (int i = 0; i < 4; i++)
                Shape(PrimitiveType.Cylinder, "Band", house, new Vector3(0f, sill + 2.8f + i * 4f, 0f), new Vector3(11f - i * 1.3f, 2f, 11f - i * 1.3f), i % 2 == 0 ? paint.Red : paint.White);
            float top = sill + 16.8f;
            Shape(PrimitiveType.Cylinder, "Gallery", house, new Vector3(0f, top + 0.3f, 0f), new Vector3(8.4f, 0.3f, 8.4f), paint.Dark);
            Shape(PrimitiveType.Cylinder, "Lantern", house, new Vector3(0f, top + 2.2f, 0f), new Vector3(4f, 1.6f, 4f), paint.Glass);
            Make.MeshObject("Cap", house, Frustum(3f, 0.2f, 3f), paint.Red).transform.localPosition = new Vector3(0f, top + 3.8f, 0f);
            // The beam: a long pale wedge that turns with the lamp.
            var lamp = new GameObject("Lamp").transform;
            lamp.SetParent(house, false);
            lamp.localPosition = new Vector3(0f, top + 2.2f, 0f);
            GameObject beam = Shape(PrimitiveType.Cube, "Beam", lamp, new Vector3(0f, 0f, 9f), new Vector3(2.6f, 1.2f, 18f), Make.Glow(new Color(1f, 0.92f, 0.6f, 0.5f)));
            beam.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            course.Lamp = lamp;
            course.Door = Shape(PrimitiveType.Cube, "Door", house, new Vector3(-6.4f, FeltY + DoorTop * 0.5f, 0f), new Vector3(0.6f, DoorTop, 6.8f), paint.Red).transform;
        }

        // The big wheel stands in the sea under the lane, face on to the camera, with a car at every eighth.
        static void BuildWheel(Course course, Transform parent, GolfGate gate, Paint paint)
        {
            var frame = new GameObject("Big wheel").transform;
            frame.SetParent(parent, false);
            frame.localPosition = new Vector3(gate.At.x, FeltY + WheelHub, gate.At.y);
            var wheel = new GameObject("Wheel").transform;
            wheel.SetParent(frame, false);
            foreach (float z in new[] { -2.2f, 2.2f })
                Make.MeshObject("Rim", wheel, Band(WheelR, 0.5f, 64), paint.White).transform.localPosition = new Vector3(0f, 0f, z);
            course.Cars = new Transform[WheelCars];
            Material[] colours = { paint.Red, paint.Yellow, paint.Blue, paint.White };
            for (int i = 0; i < WheelCars; i++)
            {
                float a = i * Mathf.PI * 2f / WheelCars;
                var rim = new Vector3(Mathf.Cos(a) * WheelR, Mathf.Sin(a) * WheelR, 0f);
                Props.Rod("Spoke", wheel, new Vector3(0f, 0f, -2.2f), rim + new Vector3(0f, 0f, -2.2f), 0.18f, paint.White);
                Props.Rod("Spoke", wheel, new Vector3(0f, 0f, 2.2f), rim + new Vector3(0f, 0f, 2.2f), 0.18f, paint.White);
                course.Cars[i] = Shape(PrimitiveType.Cube, "Car", wheel, rim, new Vector3(3.6f, 2.8f, 4f), colours[i % colours.Length]).transform;
            }
            Shape(PrimitiveType.Sphere, "Hub", wheel, Vector3.zero, Vector3.one * 3f, paint.Red);
            // Two legs to the deck on the far side, and the gate the cars pass.
            Props.Rod("Leg", frame, new Vector3(0f, 0f, 3.4f), new Vector3(-9f, -WheelHub - 1f, 13f), 0.5f, paint.Red);
            Props.Rod("Leg", frame, new Vector3(0f, 0f, 3.4f), new Vector3(9f, -WheelHub - 1f, 13f), 0.5f, paint.Red);
            course.Wheel = wheel;
            Vector2 mid = (gate.Line.A + gate.Line.B) * 0.5f;
            course.Door = Shape(PrimitiveType.Cube, "Barrier", parent, new Vector3(mid.x + 0.9f, FeltY + 2f, mid.y), new Vector3(0.6f, 4f, 8.6f), paint.Red).transform;
        }

        // The clown: a round white face standing over the doorway, a red nose, a pointed hat, and a jaw that shuts.
        static void BuildClown(Course course, Transform parent, GolfGate gate, Paint paint)
        {
            var clown = new GameObject("Clown").transform;
            clown.SetParent(parent, false);
            clown.localPosition = new Vector3(gate.At.x, 0f, gate.At.y);
            float sill = FeltY + DoorTop;
            for (int side = -1; side <= 1; side += 2)
            {
                Shape(PrimitiveType.Cube, "Cheek", clown, new Vector3(0f, sill * 0.5f, side * 6.2f), new Vector3(5f, sill, 2.4f), paint.Skin);
                Shape(PrimitiveType.Sphere, "Eye", clown, new Vector3(-2.4f, sill + 6.4f, side * 3.2f), new Vector3(1.4f, 2.6f, 2.2f), paint.Dark);
                Shape(PrimitiveType.Sphere, "Hair", clown, new Vector3(0.5f, sill + 5.6f, side * 7.4f), Vector3.one * 5.4f, paint.Red);
            }
            Shape(PrimitiveType.Sphere, "Face", clown, new Vector3(0.6f, sill + 4.6f, 0f), new Vector3(6f, 11f, 14.4f), paint.Skin);
            Shape(PrimitiveType.Sphere, "Nose", clown, new Vector3(-2.8f, sill + 3.2f, 0f), Vector3.one * 3f, paint.Red);
            Make.MeshObject("Hat", clown, Frustum(3.4f, 0.2f, 8f), paint.Blue).transform.localPosition = new Vector3(0.6f, sill + 9.2f, 0f);
            Shape(PrimitiveType.Sphere, "Bobble", clown, new Vector3(0.6f, sill + 17.6f, 0f), Vector3.one * 2f, paint.Yellow);
            Shape(PrimitiveType.Cube, "Lip", clown, new Vector3(-2.6f, sill + 0.3f, 0f), new Vector3(0.8f, 0.9f, 10.4f), paint.Red);
            // The jaw: a row of teeth that comes down across the mouth.
            var jaw = new GameObject("Jaw").transform;
            jaw.SetParent(clown, false);
            jaw.localPosition = new Vector3(-2.6f, FeltY, 0f);
            Shape(PrimitiveType.Cube, "Gum", jaw, new Vector3(0f, DoorTop * 0.5f, 0f), new Vector3(0.7f, DoorTop, 9.6f), paint.Red);
            for (int i = 0; i < 5; i++)
                Shape(PrimitiveType.Cube, "Tooth", jaw, new Vector3(-0.2f, 1.2f, -3.6f + i * 1.8f), new Vector3(0.7f, 2.4f, 1.4f), paint.White);
            course.Jaw = jaw;
        }

        // The loop: a band of felt stood on its edge in the lane, between two white rails, on four legs.
        static void BuildLoop(Transform parent, GolfLoop loop, Paint paint)
        {
            var ring = new GameObject("Loop").transform;
            ring.SetParent(parent, false);
            ring.localPosition = new Vector3(loop.X, FeltY + loop.R, loop.Z);
            Make.MeshObject("Track", ring, Band(loop.R, 5.4f, 72), paint.Felt);
            foreach (float z in new[] { -2.9f, 2.9f })
                Make.MeshObject("Rail", ring, Band(loop.R + 0.25f, 0.6f, 72), paint.White).transform.localPosition = new Vector3(0f, 0f, z);
            foreach (float z in new[] { -3.4f, 3.4f })
                foreach (float x in new[] { -1f, 1f })
                    Props.Rod("Leg", parent, new Vector3(loop.X + x * loop.R * 1.05f, 0f, loop.Z + z), new Vector3(loop.X + x * loop.R * 0.55f, FeltY + loop.R * 1.82f, loop.Z + z), 0.3f, paint.Red);
        }

        // The mound, and beside the hole a cornet with two scoops.
        static void BuildHill(Transform parent, GolfHill hill, Paint paint)
        {
            GameObject dome = Shape(PrimitiveType.Sphere, "Mound", parent, new Vector3(hill.X, FeltY, hill.Z), new Vector3(hill.R * 2f, hill.Height * 2f, hill.R * 2f), paint.Felt);
            dome.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (paint.Theme != GolfTheme.Boardwalk) return;
            var cone = new GameObject("Ice cream").transform;
            cone.SetParent(parent, false);
            cone.localPosition = new Vector3(hill.X + 24f, 0f, hill.Z + 25f);
            GameObject wafer = Make.MeshObject("Cornet", cone, Frustum(3.6f, 0.2f, 10f), Make.Lit(new Color(0.85f, 0.62f, 0.32f), 0.2f));
            wafer.transform.localPosition = new Vector3(0f, 10f, 0f);
            wafer.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
            Shape(PrimitiveType.Sphere, "Scoop", cone, new Vector3(0f, 12f, 0f), Vector3.one * 8.4f, Make.Lit(new Color(0.98f, 0.72f, 0.78f), 0.5f));
            Shape(PrimitiveType.Sphere, "Scoop", cone, new Vector3(0.4f, 17f, 0f), Vector3.one * 6.4f, paint.White);
            Shape(PrimitiveType.Sphere, "Cherry", cone, new Vector3(0.4f, 20.6f, 0f), Vector3.one * 1.8f, paint.Red);
        }

        // The helter skelter: a striped tower over the way in, a slide wound round it, and a mouth for each way out.
        static void BuildTower(Transform parent, GolfHole hole, GolfPipe pipe, Paint paint)
        {
            GolfBumper foot = hole.Bumpers[0];
            var tower = new GameObject("Helter skelter").transform;
            tower.SetParent(parent, false);
            tower.localPosition = new Vector3(foot.X, FeltY, foot.Z);
            for (int i = 0; i < 6; i++)
                Shape(PrimitiveType.Cylinder, "Band", tower, new Vector3(0f, 2f + i * 4f, 0f), new Vector3((foot.R - i * 0.75f) * 2f, 2f, (foot.R - i * 0.75f) * 2f), paint.Theme != GolfTheme.Boardwalk ? (i % 2 == 0 ? paint.Bank : paint.Dark) : i % 2 == 0 ? paint.Red : paint.Yellow);
            Make.MeshObject("Roof", tower, Frustum(3.4f, 0.2f, 6f), paint.Theme != GolfTheme.Boardwalk ? paint.Lava : paint.Blue).transform.localPosition = new Vector3(0f, 24f, 0f);
            // The slide: a rod spiralling down the outside.
            Vector3 last = Vector3.zero;
            for (int i = 0; i <= 28; i++)
            {
                float k = i / 28f, a = k * Mathf.PI * 4f, r = foot.R - k * 3.6f + 1.4f;
                var at = new Vector3(Mathf.Cos(a) * r, 1.4f + k * 20f, Mathf.Sin(a) * r);
                if (i > 0) Props.Rod("Slide", tower, last, at, 0.7f, paint.White);
                last = at;
            }
            // The way in, on the tee's side.
            Vector2 mouth = pipe.In - new Vector2(foot.X, foot.Z);
            Shape(PrimitiveType.Cube, "Way in", tower, new Vector3(mouth.x + 2.2f, 2.2f, mouth.y), new Vector3(1f, 4.4f, 6f), paint.Dark);
            // Each way out: a short dark chute on the felt, pointing the way the ball leaves.
            for (int i = 0; i < pipe.Out.Length; i++)
            {
                Vector2 o = pipe.Out[i], d = pipe.Dir[i].normalized;
                if ((o - new Vector2(foot.X, foot.Z)).magnitude < foot.R + 6f) continue;   // out of the tower itself
                GameObject chute = Shape(PrimitiveType.Cube, "Chute", parent, new Vector3(o.x - d.x * 3f, FeltY + 1.6f, o.y - d.y * 3f), new Vector3(5f, 3.2f, 5f), paint.Red);
                chute.transform.localRotation = Quaternion.Euler(0f, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, 0f);
                Shape(PrimitiveType.Cube, "Chute mouth", chute.transform, new Vector3(0.46f, -0.1f, 0f), new Vector3(0.12f, 0.7f, 0.7f), paint.Dark);
            }
        }

        static Transform BuildCrab(Transform parent, GolfMover m, Paint paint)
        {
            var crab = new GameObject("Crab").transform;
            crab.SetParent(parent, false);
            Shape(PrimitiveType.Sphere, "Shell", crab, new Vector3(0f, 1.4f, 0f), new Vector3(m.R * 2.2f, 2.6f, m.R * 1.8f), paint.Red);
            for (int side = -1; side <= 1; side += 2)
            {
                Shape(PrimitiveType.Sphere, "Claw", crab, new Vector3(side * (m.R + 0.9f), 1.6f, -1.6f), new Vector3(1.9f, 1.4f, 2.4f), paint.Red);
                Props.Rod("Stalk", crab, new Vector3(side * 0.9f, 2.4f, -1.4f), new Vector3(side * 0.9f, 3.6f, -1.6f), 0.14f, paint.Red);
                Shape(PrimitiveType.Sphere, "Eye", crab, new Vector3(side * 0.9f, 3.8f, -1.6f), Vector3.one * 0.8f, paint.White);
            }
            return crab;
        }

        static Transform BuildGull(Transform parent, Vector3 at, Paint paint)
        {
            var gull = new GameObject("Gull").transform;
            gull.SetParent(parent, false);
            gull.localPosition = at + new Vector3(0f, KerbTop + 0.4f, 0f);
            Shape(PrimitiveType.Sphere, "Body", gull, new Vector3(0f, 2.2f, 0f), new Vector3(2.6f, 3f, 4.2f), paint.White);
            Shape(PrimitiveType.Sphere, "Head", gull, new Vector3(0f, 4.4f, -1.5f), Vector3.one * 1.9f, paint.White);
            Shape(PrimitiveType.Cube, "Beak", gull, new Vector3(0f, 4.3f, -2.8f), new Vector3(0.5f, 0.5f, 1.4f), paint.Yellow);
            for (int side = -1; side <= 1; side += 2)
            {
                Shape(PrimitiveType.Sphere, "Wing", gull, new Vector3(side * 1.2f, 2.5f, 0.5f), new Vector3(0.7f, 2f, 4.4f), paint.Bank);
                Props.Rod("Leg", gull, new Vector3(side * 0.5f, 1f, 0f), new Vector3(side * 0.5f, -0.4f, 0f), 0.12f, paint.Yellow);
                Shape(PrimitiveType.Sphere, "Eye", gull, new Vector3(side * 0.7f, 4.7f, -2f), Vector3.one * 0.35f, paint.Dark);
            }
            return gull;
        }

        // ── Meshes ──────────────────────────────────────────────────────────

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        // The outline filled in, flat and facing up, by cutting off one corner at a time (Windmill's).
        static Mesh Felt(Vector2[] outline)
        {
            int n = outline.Length;
            float area = 0f;
            for (int i = 0; i < n; i++) area += Cross(outline[i], outline[(i + 1) % n]);
            var left = new List<int>();
            for (int i = 0; i < n; i++) left.Add(area > 0f ? i : n - 1 - i);
            var tris = new List<int>();
            for (int guard = 0; left.Count > 3 && guard < 500; guard++)
            {
                bool cut = false;
                for (int i = 0; i < left.Count && !cut; i++)
                {
                    int ia = left[(i + left.Count - 1) % left.Count], ib = left[i], ic = left[(i + 1) % left.Count];
                    Vector2 a = outline[ia], b = outline[ib], c = outline[ic];
                    if (Cross(b - a, c - b) <= 0f) continue;
                    bool clear = true;
                    foreach (int k in left)
                    {
                        if (k == ia || k == ib || k == ic) continue;
                        Vector2 p = outline[k];
                        if (Cross(b - a, p - a) > 0.0001f && Cross(c - b, p - b) > 0.0001f && Cross(a - c, p - c) > 0.0001f) { clear = false; break; }
                    }
                    if (!clear) continue;
                    tris.Add(ia); tris.Add(ic); tris.Add(ib);
                    left.RemoveAt(i);
                    cut = true;
                }
                if (!cut) break;
            }
            if (left.Count == 3) { tris.Add(left[0]); tris.Add(left[2]); tris.Add(left[1]); }

            var verts = new Vector3[n];
            var normals = new Vector3[n];
            var uvs = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                verts[i] = new Vector3(outline[i].x, 0f, outline[i].y);
                normals[i] = Vector3.up;
                uvs[i] = new Vector2(outline[i].y / 20f, outline[i].x / 20f);
            }
            var mesh = new Mesh { name = "Felt", vertices = verts, normals = normals, uv = uvs, triangles = tris.ToArray() };
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Face(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            int at = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f;
            tris.Add(at); tris.Add(flip ? at + 2 : at + 1); tris.Add(flip ? at + 1 : at + 2);
            tris.Add(at); tris.Add(flip ? at + 3 : at + 2); tris.Add(flip ? at + 2 : at + 3);
        }

        // A square tower that narrows as it rises: half its width at the foot and at the top.
        static Mesh Frustum(float foot, float top, float height)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float[] sx = { -1f, 1f, 1f, -1f }, sz = { -1f, -1f, 1f, 1f };
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                var a = new Vector3(sx[i] * foot, 0f, sz[i] * foot);
                var b = new Vector3(sx[j] * foot, 0f, sz[j] * foot);
                var c = new Vector3(sx[j] * top, height, sz[j] * top);
                var d = new Vector3(sx[i] * top, height, sz[i] * top);
                Face(verts, tris, a, b, c, d, a + b);
            }
            Face(verts, tris, new Vector3(-top, height, -top), new Vector3(top, height, -top), new Vector3(top, height, top), new Vector3(-top, height, top), Vector3.up);
            var mesh = new Mesh { name = "Frustum" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // A hoop standing in the x-y plane, this wide along z, seen from inside and out.
        static Mesh Band(float radius, float width, int segments)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int side = 0; side < 2; side++)
            {
                int first = verts.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments;
                    var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    for (int e = -1; e <= 1; e += 2)
                    {
                        verts.Add(radial * radius + new Vector3(0f, 0f, e * width * 0.5f));
                        normals.Add(side == 0 ? -radial : radial);
                        uvs.Add(new Vector2(e * width / 40f, a * radius / 20f));
                    }
                }
                for (int i = 0; i < segments; i++)
                {
                    int a = first + i * 2, b = a + 1, c = a + 2, d = a + 3;
                    if (side == 0) { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(b); tris.Add(d); tris.Add(c); }
                    else { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d); }
                }
            }
            var mesh = new Mesh { name = "Band" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh Pennant(float length, float height)
        {
            Vector3 a = new Vector3(0f, height, 0f), b = new Vector3(length, height * 0.5f, 0f), c = Vector3.zero;
            var mesh = new Mesh { name = "Pennant", vertices = new[] { a, b, c, a, b, c }, triangles = new[] { 0, 1, 2, 3, 5, 4 } };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Texture2D Dashes()
        {
            var tex = new Texture2D(4, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat };
            tex.SetPixels(new[] { Color.white, Color.white, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0f) });
            tex.Apply(false);
            return tex;
        }

        // ── The game ────────────────────────────────────────────────────────

        public override void Begin(int players)
        {
            _players = players;
            // -miniGolfPark n (1 to 6) and -miniGolfCam n (0 to 2): that park, that camera, for checking from a script.
            string[] args = System.Environment.GetCommandLineArgs();
            View = Mathf.Clamp(PlayerPrefs.GetInt(ViewPref, 0), 0, Views.Length - 1);
            int flag = System.Array.IndexOf(args, "-miniGolfPark");
            if (flag >= 0 && flag + 1 < args.Length && int.TryParse(args[flag + 1], out int parkArg)) ParkIndex = Mathf.Clamp(parkArg - 1, 0, MiniGolfCourse.Parks.Length - 1);
            flag = System.Array.IndexOf(args, "-miniGolfCam");
            if (flag >= 0 && flag + 1 < args.Length && int.TryParse(args[flag + 1], out int camArg)) View = Mathf.Clamp(camArg, 0, Views.Length - 1);
            ShowPark(Park);
            _order = MiniGolfCourse.Order(Park, Mathf.Clamp(Round, 0, 2));
            _at = 0;
            // -miniGolfHole n: start on that hole of the park (1 to 18), for checking a hole from a script.
            flag = System.Array.IndexOf(args, "-miniGolfHole");
            if (flag >= 0 && flag + 1 < args.Length && int.TryParse(args[flag + 1], out int start) && start >= 1 && start <= Park.Holes.Length)
            {
                _order = MiniGolfCourse.Order(Park, 2);
                _at = start - 1;
            }
            _player = 0;
            _strokes = 0;
            _score = new int[players, _order.Length];
            _nine = -1;
            ShowHole();
            Arcade.Hud.SetTurn(0, _at % 9);
            TeeUp();
            _announce = false;
        }

        // The board shows the nine in play: nine marks a Player, and the total for the round so far.
        int _nine = -1;

        void ShowHole()
        {
            Show(Hole);
            if (_at / 9 != _nine)
            {
                _nine = _at / 9;
                var names = new List<string>();
                for (int i = 0; i < _players; i++) names.Add(Arcade.PlayerName(i));
                Arcade.Hud.BuildBoard(names, Mathf.Min(9, _order.Length), "TOTAL", true, "STROKES ON EACH HOLE", 24f);
            }
            ShowScores();
            GolfHole hole = Hole;
            Arcade.Hud.SetBoardTitle("HOLE " + HoleNumber + "   ·   " + hole.Name.ToUpperInvariant() + "   ·   PAR " + hole.Par);
        }

        void TeeUp()
        {
            _lie = Hole.Tee;
            PlaceBall(_lie, 0f);
            Aim();
        }

        public override string Tee => Over || _matFt == 0 ? null : _matFt + " feet, center tee";
        public override int PuttFeet => _matFt;
        public override int PuttTee => 2;

        int _matFt;
        float _shotFt, _ratio = 1f;
        bool _toCup;

        void PlanShot(bool aloud)
        {
            GolfHole hole = Hole;
            Vector2 target = Target(hole, _lie);
            _toCup = target == hole.Cup;
            _shotFt = Mathf.Max(0.5f, (target - _lie).magnitude / UnitsPerFoot);
            float mat = _shotFt <= RealUpToFt ? _shotFt : _shotFt / LagDivisor;
            _matFt = Mathf.Clamp(Mathf.RoundToInt(mat), 3, 11);
            _ratio = _shotFt / _matFt;
            Arcade.Hud.SetTeeSign(_matFt, 2);
            if (aloud) Arcade.Audio.Voice(VoicePrefix + "_distance_" + _matFt + "_feet", VoicePrefix + "_tee_center");
        }

        float Window()
        {
            int level = Arcade.Level;
            if (_shotFt <= RealUpToFt) return level == Arcade.Easy ? 180f : level == Arcade.Medium ? 45f : 30f;
            float at20 = level == Arcade.Easy ? 10f : level == Arcade.Medium ? 5f : 3f;
            return at20 * Mathf.Min(1f, 20f / _shotFt);
        }

        public override IEnumerator Prepare()
        {
            if (Over) { Arcade.Hud.SetTeeSign(0, 0); yield break; }
            PlaceBall(_lie, 0f);
            Aim();
            PlanShot(true);
            if (_announce)
            {
                _announce = false;
                string who = _players > 1 ? Arcade.PlayerName(_player) + "   ·   " : "";
                Arcade.Hud.Banner("HOLE " + HoleNumber, who + Hole.Name + "   ·   Par " + Hole.Par, Color.white, 1.6f);
            }
        }

        public override string Prompt
        {
            get
            {
                if (Over) return "";
                string who = _players > 1 ? Arcade.PlayerName(_player) + "   ·   " : "";
                string hint = _shotFt > RealUpToFt ? "   ·   " + Mathf.RoundToInt(_shotFt) + " ft: putt a quarter of it" : "";
                return who + "Hole " + HoleNumber + "   ·   Stroke " + (_strokes + 1) + " of " + MaxStrokes + hint;
            }
        }

        static Vector2 Target(GolfHole hole, Vector2 from)
        {
            int leg = 0;
            float nearest = float.MaxValue;
            for (int i = 0; i < hole.Way.Length - 1; i++)
            {
                float d = Distance(from, hole.Way[i], hole.Way[i + 1]);
                if (d < nearest) { nearest = d; leg = i; }
            }
            int next = leg + 1;
            while (next < hole.Way.Length - 1 && (hole.Way[next] - from).magnitude < NearPoint) next++;
            return hole.Way[next];
        }

        static float Distance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        static Vector2 Turn(Vector2 d, float degrees)
        {
            float cos = Mathf.Cos(degrees * Mathf.Deg2Rad), sin = Mathf.Sin(degrees * Mathf.Deg2Rad);
            return new Vector2(d.x * cos + d.y * sin, -d.x * sin + d.y * cos);
        }

        static bool Bounce(ref Vector2 p, ref Vector2 v, GolfSeg wall, float keep)
        {
            Vector2 ab = wall.B - wall.A;
            float t = Mathf.Clamp01(Vector2.Dot(p - wall.A, ab) / ab.sqrMagnitude);
            Vector2 on = wall.A + ab * t, away = p - on;
            float gap = away.magnitude;
            if (gap >= Reach || gap < 0.0001f) return false;
            Vector2 n = away / gap;
            p = on + n * Reach;
            float into = Vector2.Dot(v, n);
            if (into >= 0f) return false;
            v = (v - 2f * into * n) * keep;
            return true;
        }

        // Off a round thing that stands at center. True if the ball was going into it.
        static bool BounceRound(ref Vector2 p, ref Vector2 v, Vector2 center, float radius, float keep)
        {
            Vector2 away = p - center;
            float gap = away.magnitude, reach = radius + BallR;
            if (gap >= reach || gap < 0.0001f) return false;
            Vector2 n = away / gap;
            p = center + n * reach;
            float into = Vector2.Dot(v, n);
            if (into >= 0f) return false;
            v = (v - 2f * into * n) * keep;
            return true;
        }

        // ── Things that move on the clock ───────────────────────────────────

        /// <summary>How far through its turn a gate is, 0 to 1. It is open for the first Open of it.</summary>
        static float Phase(GolfGate gate, float time) => Mathf.Repeat((time + gate.Shift) / gate.Period, 1f);

        static bool Shut(GolfGate gate, float time)
        {
            if (gate.Kind == GolfGateKind.Mill)
            {
                // A blade is in front of the doorway when it hangs within a few degrees of straight down.
                float a = Mathf.Repeat(time * BladeSpeed, 90f);
                return Mathf.Min(a, 90f - a) < BlockDeg;
            }
            if (gate.Need > 0f) return true;   // bricks: shut to look at, and settled by pace as the ball arrives
            return Phase(gate, time) >= gate.Open;
        }

        static Vector2 Swing(Vector2 a, Vector2 b, float period, float time) => Vector2.Lerp(a, b, 0.5f - 0.5f * Mathf.Cos(time / period * Mathf.PI * 2f));

        /// <summary>The wheel's turn, in degrees: the car at index 0 is at nine o'clock in the middle of the gate's open spell.</summary>
        static float WheelTurn(GolfGate gate, float time) => 180f - 360f / WheelCars * (time / gate.Period - gate.Open * 0.5f);

        // ── The felt's height, and the push of a mound ──────────────────────

        static float Height(GolfHole hole, Vector2 p)
        {
            float up = 0f;
            foreach (GolfHill hill in hole.Hills)
            {
                if (hill.Height <= 0f) continue;
                float d = (p - new Vector2(hill.X, hill.Z)).magnitude;
                if (d < hill.R) up += hill.Height * Mathf.Sqrt(1f - d * d / (hill.R * hill.R));
            }
            return up;
        }

        /// <summary>What pushes a ball here, in units a second squared: mounds push it off, bowls pull it in, and a
        /// zone pushes its own way. time below zero: the push a zone gives on average (for working a stroke out).</summary>
        static Vector2 Slope(GolfHole hole, Vector2 p, float time)
        {
            Vector2 push = Vector2.zero;
            foreach (GolfHill hill in hole.Hills)
            {
                Vector2 away = p - new Vector2(hill.X, hill.Z);
                float d = away.magnitude;
                if (d >= hill.R || d < 0.0001f) continue;
                float hard = hill.Push > 0f ? hill.Push : HillPush;
                push += away / d * (hard * d / hill.R) * (hill.Height < 0f ? -1f : 1f);
            }
            foreach (GolfZone zone in hole.Zones)
            {
                if (zone.Push == Vector2.zero || !zone.Rect.Holds(p)) continue;
                push += zone.Push * Blow(zone, time);
            }
            return push;
        }

        /// <summary>How much of its push a zone gives now: all of it, none of it, or (Flip) some of it either way.</summary>
        static float Blow(GolfZone zone, float time)
        {
            if (zone.Period <= 0f) return 1f;
            if (time < 0f) return zone.Flip ? 0f : 0.5f;
            if (zone.Flip) return Mathf.Sin(time / zone.Period * Mathf.PI * 2f);
            return Mathf.Repeat(time / zone.Period, 1f) < 0.5f ? 1f : 0f;
        }

        float ParkGrip => Park.Grip;

        /// <summary>How hard the felt holds the ball here, against the usual.</summary>
        float GripAt(GolfHole hole, Vector2 p)
        {
            float grip = ParkGrip * hole.Grip;
            foreach (GolfZone zone in hole.Zones) if (zone.Grip != 1f && zone.Rect.Holds(p)) grip *= zone.Grip;
            return grip;
        }

        /// <summary>A hole whose felt pushes or slips: its strokes are worked out by rolling them (Solve), and the dotted
        /// line is the path the right putt takes. A plain hole, or one with a single mound, is worked out as Windmill's.</summary>
        bool Solved(GolfHole hole)
        {
            if (hole.Zones.Length > 0 || ParkGrip * hole.Grip != 1f || hole.Hills.Length > 1) return true;
            return hole.Hills.Length == 1 && hole.Hills[0].Height < 0f;
        }

        /// <summary>Where a ball set off like this stops, with no kerbs in its way. path: the ground it covers.</summary>
        Vector2 Ghost(GolfHole hole, Vector2 p, Vector2 v, List<Vector2> path)
        {
            const float dt = 1f / 120f;
            int n = 0;
            for (float t = 0f; t < 10f; t += dt)
            {
                Vector2 push = Slope(hole, p, -1f);
                v += push * dt;
                float speed = v.magnitude, hold = Decel * GripAt(hole, p);
                float slower = speed - hold * dt;
                if (slower <= StopSpeed)
                {
                    if (push.magnitude <= hold) break;
                    v = push.normalized * (StopSpeed + 0.4f);
                }
                else v *= slower / speed;
                p += v * dt;
                if (path != null && n++ % 6 == 0) path.Add(p);
            }
            path?.Add(p);
            return p;
        }

        /// <summary>The way to set a ball off so that it stops at finish, on felt that pushes and slips.</summary>
        Vector2 Solve(GolfHole hole, Vector2 from, Vector2 finish)
        {
            float hold = Decel * Mathf.Max(0.05f, ParkGrip * hole.Grip);
            Vector2 aim = finish, bestAim = finish, bestMiss = Vector2.zero, best = Vector2.zero;
            float nearest = float.MaxValue, gain = 0.7f;
            for (int i = 0; i < 40; i++)
            {
                Vector2 d = aim - from;
                float length = Mathf.Max(0.5f, d.magnitude);
                Vector2 v = d / length * Mathf.Sqrt(2f * hold * length);
                Vector2 miss = finish - Ghost(hole, from, v, null);
                if (miss.magnitude < nearest)
                {
                    nearest = miss.magnitude; best = v; bestAim = aim; bestMiss = miss;
                    if (nearest < 0.15f) break;
                }
                else gain *= 0.5f;
                aim = bestAim + bestMiss * gain;
            }
            return best;
        }

        /// <summary>Where a mover is now.</summary>
        static Vector2 MoverAt(GolfMover m, float time)
        {
            float t = time + m.Shift;
            if (m.Orbit)
            {
                float a = (t / m.Period + m.B.y) * Mathf.PI * 2f;
                return m.A + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * m.B.x;
            }
            if (m.Loop) return Vector2.Lerp(m.A, m.B, Mathf.Repeat(t / m.Period, 1f));
            return Swing(m.A, m.B, m.Period, t);
        }

        /// <summary>How far round a spinner is, in radians.</summary>
        static float SpinAngle(GolfSpinner spin, float time) => time / spin.Period * Mathf.PI * 2f;

        const int RingParts = 18;

        /// <summary>A spinner's bars, where they are now.</summary>
        static void SpinnerBars(GolfSpinner spin, float time, List<GolfSeg> bars)
        {
            bars.Clear();
            var center = new Vector2(spin.X, spin.Z);
            float turn = SpinAngle(spin, time);
            if (!spin.Ring)
            {
                for (int i = 0; i < spin.Arms; i++)
                {
                    float a = turn + i * Mathf.PI * 2f / spin.Arms;
                    bars.Add(new GolfSeg { A = center, B = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * spin.R });
                }
                return;
            }
            float gap = spin.Gap * Mathf.Deg2Rad, each = (Mathf.PI * 2f - gap) / RingParts;
            for (int i = 0; i < RingParts; i++)
            {
                float a = turn + gap * 0.5f + i * each, b = a + each;
                bars.Add(new GolfSeg { A = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * spin.R, B = center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * spin.R });
            }
        }

        static bool Flooded(GolfTide tide, float time) => Mathf.Repeat((time + tide.Shift) / tide.Period, 1f) >= 0.5f;

        // What the mound takes from a ball that goes from one point to another, as speed squared: a putt at a cup
        // on top of it is hit that much harder, so the one that would have died in the cup on the flat still does.
        static float Climb(GolfHole hole, Vector2 from, Vector2 to)
        {
            if (hole.Hills.Length != 1 || hole.Hills[0].Height <= 0f) return 0f;
            GolfHill hill = hole.Hills[0];
            var center = new Vector2(hill.X, hill.Z);
            float a = Mathf.Min(hill.R, (from - center).magnitude), b = Mathf.Min(hill.R, (to - center).magnitude);
            return Mathf.Max(0f, (hill.Push > 0f ? hill.Push : HillPush) * (a * a - b * b) / hill.R);
        }

        enum Fate { Rolling, Stopped, Holed, Splash, Lost, Gull }
        enum Ride { None, Loop, Carry, Slide, Lob }

        public override IEnumerator Play(PuttResult putt)
        {
            GolfHole hole = Hole;
            Course course = Built;
            Hud hud = Arcade.Hud;
            _strokes++;
            ShowScores();
            _aim.positionCount = 0;

            // The stroke, read as Windmill reads it.
            Vector2 from = _lie, p = from;
            Vector2 aimAt = Target(hole, p);
            Vector2 dir = aimAt - p;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            float pace = Pace(putt);
            float legIn = Vector2.Distance(aimAt, p) / UnitsPerFoot * 12f;
            float off = putt.HasEntry ? Mathf.Abs(putt.OffCenter) : 999f;
            bool clean = putt.Made && off <= Window();
            float wideIn, longIn;
            if (clean) { wideIn = 0f; longIn = 0f; }
            else if (putt.Made)
            {
                float scale = _ratio > 1f ? _ratio * 0.5f : 1f;
                wideIn = (putt.OffCenter < 0f ? -6f : 6f) * scale;
                longIn = 18f * scale;
            }
            else
            {
                float shortBy = 0f;
                if (!putt.Launch.Reached)
                {
                    shortBy = 60f;
                    if (putt.PathInches != null) foreach (Vector2 q in putt.PathInches) shortBy = Mathf.Min(shortBy, q.magnitude);
                }
                float speed = putt.Launch.HandoffSpeedInPerSec > 0f ? putt.Launch.HandoffSpeedInPerSec : putt.Launch.SpeedInPerSec;
                wideIn = Line(putt) * _ratio;
                longIn = (putt.Launch.Reached ? PaceWords.Past(speed) : -shortBy) * _ratio;
            }
            // Slick felt: what the putt was long or short by, it is longer or shorter by here.
            if (!clean) longIn /= Mathf.Clamp(GripAt(hole, aimAt), 0.34f, 1f);
            float rimIn = (CupR + BallR) / UnitsPerFoot * 12f;
            if (!clean && _toCup && longIn > -rimIn && Mathf.Abs(wideIn) < rimIn) wideIn = (wideIn < 0f ? -1f : 1f) * rimIn;
            dir = Turn(dir, Mathf.Atan2(wideIn, Mathf.Max(6f, legIn)) * Mathf.Rad2Deg);
            float carryIn = Mathf.Sqrt(legIn * legIn + wideIn * wideIn) + longIn;
            float carry = Mathf.Max(0.5f, carryIn / 12f * UnitsPerFoot);
            bool cupOpen = clean || !_toCup;
            // A bowl round the cup takes whatever reaches it.
            float capture = CaptureSpeed;
            foreach (GolfHill hill in hole.Hills) if (hill.Height < 0f && (new Vector2(hill.X, hill.Z) - hole.Cup).magnitude < 2f) { cupOpen = true; capture = CaptureSpeed * 1.7f; }
            if (clean && _toCup) carry += CupR;
            Vector2 v = Solved(hole) ? Solve(hole, p, p + dir * carry) : dir * Mathf.Sqrt(2f * Decel * carry + Climb(hole, p, aimAt));
            _rolling = true;
            var bars = new List<GolfSeg>();
            Arcade.Audio.Thump(pace);

            Fate fate = Fate.Rolling;
            bool knockedBack = false, lipped = false, inSand = false, shot = false, rolledBack = false, through = false, looped = false, carried = false;
            string said = null, shutWord = null;
            var inGate = new bool[hole.Gates.Length];
            var gateShut = new bool[hole.Gates.Length];
            int kicks = 0;
            float clock = 0f, owed = 0f, lastKnock = -1f;
            Vector2 shown = p;
            while (fate == Fate.Rolling)
            {
                float knock = 0f;
                bool ping = false;
                Ride ride = Ride.None;
                float rideSpeed = 0f;
                int wayOut = 0;
                GolfPipe rode = null;
                Vector2 landAt = p;
                owed += Time.deltaTime;
                while (owed >= Step && fate == Fate.Rolling && ride == Ride.None)
                {
                    owed -= Step;
                    clock += Step;
                    float now = _time;
                    Vector2 before = p;

                    // A mound pushes the ball off; the felt slows it, three times as fast in sand.
                    Vector2 push = Slope(hole, p, now);
                    v += push * Step;
                    float speed = v.magnitude;
                    inSand = false;
                    foreach (GolfOval sand in hole.Sand) if (sand.Holds(p)) inSand = true;
                    float grip = GripAt(hole, p), hold = Decel * (inSand ? SandDrag : 1f) * grip;
                    float slower = speed - hold * Step;
                    if (clock > 14f) { fate = Fate.Stopped; break; }
                    if (slower <= StopSpeed)
                    {
                        // On a slope too steep to hold it, the ball sets off down the hill instead of stopping.
                        if (push.magnitude <= hold) { fate = Fate.Stopped; break; }
                        v = push.normalized * (StopSpeed + 0.4f);
                    }
                    else v *= slower / speed;
                    p += v * Step;

                    // Kerbs.
                    foreach (GolfSeg wall in course.Solid)
                        if (Bounce(ref p, ref v, wall, hole.Keep)) knock = Mathf.Max(knock, slower);

                    // Doorways: open or shut is settled as the ball arrives.
                    for (int g = 0; g < hole.Gates.Length; g++)
                    {
                        GolfGate gate = hole.Gates[g];
                        if (Distance(p, gate.Line.A, gate.Line.B) < Reach)
                        {
                            if (!inGate[g])
                            {
                                inGate[g] = true;
                                gateShut[g] = gate.Need > 0f ? v.magnitude < gate.Need * Mathf.Sqrt(grip) : Shut(gate, now);
                                if (gate.Need > 0f && !gateShut[g]) { Broken(course, g); v *= 0.8f; knock = Mathf.Max(knock, 60f); said = "Through the bricks!"; }
                            }
                            if (gateShut[g] && Bounce(ref p, ref v, gate.Line, WallKeep))
                            {
                                knockedBack = true;
                                knock = Mathf.Max(knock, 50f);
                                shutWord = gate.Says != null ? gate.Says : gate.Kind == GolfGateKind.Mill ? "The blade sent it back" : gate.Kind == GolfGateKind.Wheel ? "No car at the gate" : gate.Kind == GolfGateKind.Clown ? "The mouth was shut" : "The door was shut";
                            }
                        }
                        else
                        {
                            if (inGate[g] && !gateShut[g] && Cross(gate.Line.B - gate.Line.A, from - gate.Line.A) * Cross(gate.Line.B - gate.Line.A, p - gate.Line.A) < 0f) through = true;
                            inGate[g] = false;
                        }
                    }

                    // A way in: the slide, or a car on the wheel.
                    foreach (GolfPipe pipe in hole.Pipes)
                    {
                        if ((p - pipe.In).sqrMagnitude >= pipe.InR * pipe.InR) continue;
                        // Slick felt brings every ball in faster and takes less to send it on: both are scaled alike.
                        float slick = Mathf.Sqrt(grip), inAt = v.magnitude / slick;
                        wayOut = 0;
                        while (wayOut < pipe.UpTo.Length - 1 && inAt > pipe.UpTo[wayOut]) wayOut++;
                        rideSpeed = pipe.Speed[wayOut] * slick * (wayOut == pipe.Scaled ? Mathf.Clamp(inAt / pipe.BestIn, 0.6f, 1.25f) : 1f);
                        landAt = pipe.Out[wayOut];
                        ride = pipe.Wheel ? Ride.Carry : pipe.Fly ? Ride.Lob : Ride.Slide;
                        rode = pipe;
                        said = pipe.Says != null && wayOut < pipe.Says.Length ? pipe.Says[wayOut] : null;
                        break;
                    }
                    if (ride != Ride.None) break;

                    // Bumpers give a little back, the first few times; the foot of a tower gives nothing.
                    for (int i = 0; i < hole.Bumpers.Length; i++)
                    {
                        GolfBumper b = hole.Bumpers[i];
                        if (b.Solid) { if (BounceRound(ref p, ref v, new Vector2(b.X, b.Z), b.R, WallKeep)) knock = Mathf.Max(knock, slower); continue; }
                        var center = new Vector2(b.X, b.Z);
                        Vector2 away = p - center;
                        float gap = away.magnitude, reach = b.R + BallR;
                        if (gap >= reach || gap < 0.0001f) continue;
                        Vector2 n = away / gap;
                        p = center + n * reach;
                        float into = Vector2.Dot(v, n);
                        if (into >= 0f) continue;
                        v -= 2f * into * n;
                        if (kicks++ < MaxKicks) v += n * BumperKick; else v *= WallKeep;
                        course.Pulse[i] = 1f;
                        ping = true;
                    }

                    // Crabs, and the pusher's shelf.
                    foreach (GolfMover m in hole.Movers)
                        if (BounceRound(ref p, ref v, MoverAt(m, now), m.R, WallKeep)) { knock = Mathf.Max(knock, 40f); said = m.Says; }
                    // Bars that turn: off whichever is in the way.
                    foreach (GolfSpinner spin in hole.Spinners)
                    {
                        if ((p - new Vector2(spin.X, spin.Z)).magnitude > spin.R + Reach + 1f) continue;
                        SpinnerBars(spin, now, bars);
                        foreach (GolfSeg bar in bars)
                            if (Bounce(ref p, ref v, bar, WallKeep)) { knock = Mathf.Max(knock, 40f); said = spin.Ring ? "Off the ring" : "Off the spinner"; }
                    }
                    foreach (GolfBlock b in hole.Blocks)
                    {
                        Vector2 c = Swing(b.A, b.B, b.Period, now);
                        float x0 = c.x - b.Half.x, x1 = c.x + b.Half.x, z0 = c.y - b.Half.y, z1 = c.y + b.Half.y;
                        bool hit = Bounce(ref p, ref v, new GolfSeg(x0, z0, x0, z1), WallKeep) | Bounce(ref p, ref v, new GolfSeg(x1, z0, x1, z1), WallKeep)
                            | Bounce(ref p, ref v, new GolfSeg(x0, z0, x1, z0), WallKeep) | Bounce(ref p, ref v, new GolfSeg(x0, z1, x1, z1), WallKeep);
                        // Caught under it as it comes out: shoved back in front of it.
                        if (p.x > x0 && p.x < x1 && p.y > z0 && p.y < z1) { p.x = x0 - Reach; v = new Vector2(-Mathf.Abs(v.x) * 0.5f - 6f, v.y); hit = true; }
                        if (hit) { knock = Mathf.Max(knock, 40f); said = "The shelf pushed it back"; }
                    }

                    // The loop: fast enough goes round, too slow rolls back out.
                    GolfLoop loop = hole.Loop;
                    if (loop != null && before.x < loop.X && p.x >= loop.X && Mathf.Abs(p.y - loop.Z) < 3.6f)
                    {
                        if (v.magnitude >= loop.Need) { ride = Ride.Loop; rideSpeed = v.magnitude; p = new Vector2(loop.X, p.y); break; }
                        p = new Vector2(loop.X - 0.2f, p.y);
                        v = new Vector2(-Mathf.Abs(v.x) * 0.5f, v.y);
                        rolledBack = true;
                    }

                    // Missing planks: with the pace to have rolled across, it carries them.
                    foreach (GolfRect gap in hole.Gaps)
                    {
                        if (!gap.Holds(p)) continue;
                        float need = Mathf.Sqrt(2f * Decel * grip * (gap.X1 - gap.X0));
                        if (Mathf.Abs(v.x) < need) { fate = Fate.Splash; break; }
                        float far = v.x > 0f ? gap.X1 + BallR + 0.6f : gap.X0 - BallR - 0.6f;
                        landAt = p + v * ((far - p.x) / v.x);
                        ride = Ride.Carry;
                        rideSpeed = v.magnitude;
                        break;
                    }
                    if (ride != Ride.None || fate != Fate.Rolling) break;

                    // Water, the cup, and the edge of the world.
                    foreach (GolfOval water in hole.Water) if (water.Holds(p)) fate = Fate.Splash;
                    foreach (GolfRect sea in hole.Sea) if (sea.Holds(p)) fate = Fate.Splash;
                    foreach (GolfTide tide in hole.Tides) if (Flooded(tide, now) && tide.Rect.Holds(p)) fate = Fate.Splash;
                    if (fate == Fate.Rolling && cupOpen && (p - hole.Cup).sqrMagnitude < CupR * CupR)
                    {
                        if (v.magnitude < capture) fate = Fate.Holed;
                        else lipped = true;
                    }
                    if (fate == Fate.Rolling && (Mathf.Abs(p.x) > 75f || Mathf.Abs(p.y) > 50f)) fate = Fate.Lost;
                }

                // Show it: roll the ball over the ground it covered.
                Vector2 moved = p - shown;
                if (moved.sqrMagnitude > 0f) _ball.Rotate(new Vector3(moved.y, 0f, -moved.x), moved.magnitude / BallR * Mathf.Rad2Deg, Space.World);
                shown = p;
                PlaceBall(p, 0f, Height(hole, p));
                Arcade.Audio.SetRoll(v.magnitude * 0.5f);
                if (ping) { if (!Arcade.Audio.TryLibrary("minigolf_bumper", 0.8f, 1f + Random.Range(-0.05f, 0.05f))) Arcade.Audio.Post(); }
                else if (knock > 0f && clock - lastKnock > 0.06f) { lastKnock = clock; Arcade.Audio.Thump(knock * 0.5f); }
                if (!shot && clock > 0.5f) { shot = true; Arcade.Shot("action"); }
                yield return null;

                // Off the felt for a moment: round the loop, over the gap or the sea, or down the slide.
                if (ride == Ride.Loop)
                {
                    GolfLoop loop = hole.Loop;
                    float inner = loop.R - BallR, took = Mathf.Clamp(Mathf.PI * 2f * inner / rideSpeed, 0.45f, 1.1f);
                    for (float t = 0f; t < took; t += Time.deltaTime)
                    {
                        float a = t / took * Mathf.PI * 2f;
                        _ball.localPosition = new Vector3(loop.X + Mathf.Sin(a) * inner, FeltY + loop.R - Mathf.Cos(a) * inner, p.y);
                        _ball.Rotate(new Vector3(0f, 0f, -1f), Time.deltaTime / took * 360f * inner / BallR, Space.World);
                        _shadow.SetActive(false);
                        yield return null;
                    }
                    p = new Vector2(loop.X + 0.3f, p.y);
                    looped = true;
                }
                else if (ride == Ride.Lob)
                {
                    // Thrown: up and over to the way out, in sight all the way.
                    Vector2 start = p;
                    float took = Mathf.Clamp((landAt - start).magnitude / 34f, 0.7f, 1.6f), high = 6f + (landAt - start).magnitude * 0.22f;
                    Arcade.Audio.SetRoll(0f);
                    Arcade.Audio.Thump(40f);
                    for (float t = 0f; t < took; t += Time.deltaTime)
                    {
                        float k = t / took;
                        PlaceBall(Vector2.Lerp(start, landAt, k), 0f, high * 4f * k * (1f - k));
                        _shadow.SetActive(false);
                        yield return null;
                    }
                    p = landAt;
                    v = rode.Dir[wayOut].normalized * rideSpeed;
                    Arcade.Audio.Thump(30f);
                }
                else if (ride == Ride.Carry && rode != null && rode.Wheel)
                {
                    // On the wheel: from nine o'clock over the top to three, at the pace the wheel turns.
                    GolfGate gate = System.Array.Find(hole.Gates, g => g.Kind == GolfGateKind.Wheel);
                    float took = gate != null ? gate.Period * WheelCars * 0.5f : 3f;
                    Arcade.Audio.SetRoll(0f);
                    for (float t = 0f; t < took; t += Time.deltaTime)
                    {
                        float a = Mathf.PI * (1f - t / took);
                        _ball.localPosition = new Vector3(Mathf.Cos(a) * WheelR, FeltY + WheelHub + Mathf.Sin(a) * WheelR + 2.6f, 0f) + new Vector3(gate != null ? gate.At.x : 0f, 0f, gate != null ? gate.At.y : 0f);
                        _shadow.SetActive(false);
                        yield return null;
                    }
                    p = landAt;
                    v = rode.Dir[wayOut].normalized * rideSpeed;
                    carried = true;
                }
                else if (ride == Ride.Carry)
                {
                    Vector2 start = p;
                    float took = Mathf.Max(0.2f, (landAt - start).magnitude / rideSpeed);
                    for (float t = 0f; t < took; t += Time.deltaTime)
                    {
                        float k = t / took;
                        PlaceBall(Vector2.Lerp(start, landAt, k), 0f, 5f * 4f * k * (1f - k));
                        _shadow.SetActive(false);
                        yield return null;
                    }
                    p = landAt;
                    v *= 0.9f;
                    carried = true;
                    Arcade.Audio.Thump(30f);
                }
                else if (ride == Ride.Slide)
                {
                    // Into the tower: out of sight for a moment, then out of whichever mouth its pace picked.
                    _ball.gameObject.SetActive(false);
                    _shadow.SetActive(false);
                    Arcade.Audio.SetRoll(30f);
                    yield return new WaitForSeconds(0.9f);
                    _ball.gameObject.SetActive(true);
                    p = landAt;
                    v = rode.Dir[wayOut].normalized * rideSpeed;
                }
                if (ride != Ride.None) { owed = 0f; shown = p; PlaceBall(p, 0f, Height(hole, p)); }
            }
            Arcade.Audio.SetRoll(0f);
            _rolling = false;

            // Under 3 ft: a gimme. It taps in, for a stroke. Short of that on the gull's patch, the gull has it.
            bool gimme = false;
            if (fate == Fate.Stopped && (p - hole.Cup).magnitude < Gimme) { fate = Fate.Holed; gimme = true; _strokes++; }
            if (fate == Fate.Stopped && hole.Gull is GolfOval patch && patch.Holds(p)) fate = Fate.Gull;
            if (fate == Fate.Stopped && hole.Trap is GolfOval thin && thin.Holds(p)) fate = Fate.Gull;
            string taken = hole.Gull != null ? "The gull has it" : hole.TrapSays;
            if (fate == Fate.Holed || fate == Fate.Splash)
            {
                Vector2 to = fate == Fate.Holed ? hole.Cup : p;
                float depth = fate == Fate.Holed ? BallR * 1.5f : BallR * 2.4f, up = Height(hole, to);
                for (float t = 0f; t < 0.25f; t += Time.deltaTime)
                {
                    float k = Ease(t / 0.25f);
                    PlaceBall(Vector2.Lerp(p, to, k), depth * k, up);
                    yield return null;
                }
                PlaceBall(to, depth, up);
                _shadow.SetActive(false);
            }
            if (fate == Fate.Gull && course.Gull != null)
            {
                // The gull hops down, takes the ball, and goes back to its kerb.
                Vector3 home = course.Gull.localPosition, down = Flat(p, 0.4f);
                for (float t = 0f; t < 0.5f; t += Time.deltaTime) { course.Gull.localPosition = Vector3.Lerp(home, down, Ease(t / 0.5f)) + Vector3.up * Mathf.Sin(t / 0.5f * Mathf.PI) * 6f; yield return null; }
                _ball.gameObject.SetActive(false);
                _shadow.SetActive(false);
                for (float t = 0f; t < 0.5f; t += Time.deltaTime) { course.Gull.localPosition = Vector3.Lerp(down, home, Ease(t / 0.5f)) + Vector3.up * Mathf.Sin(t / 0.5f * Mathf.PI) * 6f; yield return null; }
                course.Gull.localPosition = home;
            }

            if (fate == Fate.Splash || fate == Fate.Gull) _strokes++; // one stroke penalty
            bool holed = fate == Fate.Holed;
            bool pickedUp = !holed && _strokes >= MaxStrokes;
            float left = (p - hole.Cup).magnitude;
            string feet = Mathf.Max(1, Mathf.RoundToInt(left / UnitsPerFoot)) + " ft to the cup";
            Color blue = new Color(0.45f, 0.75f, 1f);

            if (holed)
            {
                ShowPutt(putt, gimme ? "Gimme" : "In the cup", Make.Bright);
                hud.Banner(gimme ? "GIMME" : "IN THE CUP", (gimme ? "Under 3 feet: tapped in   ·   " : "") + Verdict(_strokes, hole.Par), Make.Bright, 2.2f);
                Arcade.Audio.Holed();
                bool ace = _strokes == 1 && !gimme && Arcade.Audio.TryLibrary("minigolf_ace", 0.9f);
                if (!ace && _strokes <= hole.Par && !Arcade.Audio.TryLibrary("minigolf_par", 0.8f)) Arcade.Audio.Coin();
                Arcade.Celebrate(_strokes <= hole.Par ? 90 : 40, At(hole.Cup.x, FeltY + 2f, hole.Cup.y));
            }
            else if (pickedUp)
            {
                ShowPutt(putt, "Picked up", Make.Red);
                hud.Banner("Picked up", (fate == Fate.Splash ? hole.Wet + ".   " : fate == Fate.Gull ? taken + ".   " : "") + "Six strokes is the most: that is a " + (MaxStrokes + 1), Make.Red, 2.2f);
                Arcade.Audio.Miss();
            }
            else if (fate == Fate.Splash)
            {
                Color hot = hole.Lava ? new Color(1f, 0.5f, 0.2f) : blue;
                ShowPutt(putt, hole.Lava ? "In the lava" : hole.Wet, hot);
                hud.Banner(hole.Lava ? "IN THE LAVA" : hole.WetTitle, "One stroke penalty. Play it again from the same spot", hot, 2.2f);
                if (!Arcade.Audio.TryLibrary("minigolf_splash", 0.85f)) Arcade.Audio.Douse();
                Arcade.Shake(0.3f);
            }
            else if (fate == Fate.Gull)
            {
                ShowPutt(putt, taken, Make.Amber);
                hud.Banner(taken.ToUpperInvariant(), "One stroke penalty. Play it again from the same spot", Make.Amber, 2.2f);
                Arcade.Audio.Miss();
            }
            else if (fate == Fate.Lost)
            {
                ShowPutt(putt, "Off the course", Make.Amber);
                hud.Banner("OFF THE COURSE", "Play it again from the same spot", Make.Amber, 2f);
                Arcade.Audio.Miss();
            }
            else if (through || looped || carried || (said != null && hole.Pipes.Length > 0 && !knockedBack))
            {
                string cheer = looped ? "Round the loop!" : said != null ? said : carried ? "Carried the gap!" : hole.Gates.Length > 0 && hole.Gates[0].Kind == GolfGateKind.Mill ? "Through the mill!" : hole.Gates.Length > 0 && hole.Gates[0].Kind == GolfGateKind.Clown ? "Into the mouth!" : hole.Gates[0].Kind == GolfGateKind.Curtain ? "Through the falls!" : hole.Gates[0].Kind == GolfGateKind.Laser ? "Through the lasers!" : hole.Gates[0].Kind == GolfGateKind.Bricks ? "Through the bricks!" : "Through the door!";
                ShowPutt(putt, feet, Make.Bright);
                hud.Banner(cheer, feet, Make.Bright, 2f);
                if (!Arcade.Audio.TryLibrary("minigolf_par", 0.65f, 1.08f)) Arcade.Audio.Coin();
            }
            else
            {
                string why = knockedBack ? shutWord : rolledBack ? "Not enough pace for the loop" : lipped ? "Too fast: it ran over the cup" : said != null ? said : putt.Made && !clean ? "Burned the edge: it has to go in nearer center cut" : inSand ? "In the sand" : "";
                bool warn = knockedBack || rolledBack;
                ShowPutt(putt, feet, warn ? Make.Amber : Color.white);
                hud.Banner(feet, why, warn ? Make.Amber : Color.white, 1.8f);
            }
            ShowScores();
            Arcade.Shot("result");
            yield return new WaitForSecondsRealtime(1.5f);
            _ball.gameObject.SetActive(true);

            if (holed || pickedUp)
            {
                _score[_player, _at] = holed ? _strokes : MaxStrokes + 1;
                _strokes = 0;
                _player++;
                if (_player >= _players)
                {
                    _player = 0;
                    _at++;
                    if (!Over) ShowHole();
                }
                if (!Over) TeeUp();
                if (Over) Arcade.Hud.SetView(null);
                _announce = true;
            }
            else
            {
                _lie = fate == Fate.Splash || fate == Fate.Lost || fate == Fate.Gull ? from : p;
                PlaceBall(_lie, 0f);
                Aim();
            }
            ShowScores();
            hud.SetTurn(Over ? -1 : _player, Over ? -1 : _at % 9);
        }

        static string Verdict(int strokes, int par)
        {
            if (strokes == 1) return "Hole in one";
            int over = strokes - par;
            string name = over <= -2 ? "Eagle" : over == -1 ? "Birdie" : over == 0 ? "Par" : over == 1 ? "Bogey" : over == 2 ? "Double bogey" : "";
            return (name.Length > 0 ? name + "   ·   " : "") + "In " + strokes + " strokes";
        }

        public override bool Over => _at >= _order.Length;

        static string ToPar(int strokes, int par) => strokes == par ? "level par" : Mathf.Abs(strokes - par) + (strokes > par ? " over par" : " under par");

        public override void Final(out string title, out string body)
        {
            int[] total = Totals();
            int par = 0;
            foreach (int index in _order) if (index < Park.Holes.Length) par += Park.Holes[index].Par;
            string holes = _order.Length + " holes";
            body = "";
            if (_players == 1)
            {
                title = total[0] + "  S T R O K E S";
                body = ToPar(total[0], par) + ". Par for the " + holes + " is " + par + ".\n";
                return;
            }
            title = Park.Name.ToUpperInvariant();
            int best = 0, ties = 0;
            for (int i = 0; i < _players; i++) if (total[i] < total[best]) best = i;
            for (int i = 0; i < _players; i++) if (total[i] == total[best]) ties++;
            for (int i = 0; i < _players; i++)
                body += Arcade.PlayerName(i) + "     " + total[i] + " strokes" + (ties == 1 && i == best ? "     winner" : "") + "\n";
            if (ties > 1) body += "A draw\n";
        }

        public override void Tick()
        {
            if (_paint == null) return;
            _time += Time.deltaTime;
            Lights();
            GolfHole hole = Hole;
            if (!_courses.TryGetValue(hole, out Course course) || !course.Root.activeSelf) return;
            for (int i = 0; i < course.Bumpers.Length; i++)
            {
                course.Pulse[i] = Mathf.MoveTowards(course.Pulse[i], 0f, Time.deltaTime * 5f);
                course.Bumpers[i].localScale = Vector3.one * (1f + course.Pulse[i] * 0.22f);
            }
            foreach (GolfGate gate in hole.Gates)
            {
                bool shut = Shut(gate, _time);
                if (gate.Kind == GolfGateKind.Mill && course.Blades != null) course.Blades.localRotation = Quaternion.Euler(0f, 0f, _time * BladeSpeed);
                if (gate.Kind == GolfGateKind.Lighthouse)
                {
                    // The beam points at the tee in the middle of the open spell, and the door lifts into the tower.
                    if (course.Lamp != null) course.Lamp.localRotation = Quaternion.Euler(0f, -90f + 360f * (Phase(gate, _time) - gate.Open * 0.5f), 0f);
                    Slide(course.Door, shut ? FeltY + DoorTop * 0.5f : FeltY + DoorTop * 1.5f + 0.4f);
                }
                if (gate.Kind == GolfGateKind.Clown) Slide(course.Jaw, shut ? FeltY : FeltY + DoorTop + 0.4f);
                if (gate.Kind == GolfGateKind.Wheel)
                {
                    float turn = WheelTurn(gate, _time);
                    if (course.Wheel != null) course.Wheel.localRotation = Quaternion.Euler(0f, 0f, turn);
                    if (course.Cars != null) foreach (Transform car in course.Cars) car.localRotation = Quaternion.Euler(0f, 0f, -turn);   // the cars hang level
                    Slide(course.Door, shut ? FeltY + 2f : FeltY - 2.4f);
                }
            }
            TickPieces(course, hole);
            for (int i = 0; i < hole.Movers.Length; i++)
            {
                GolfMover m = hole.Movers[i];
                Vector2 at = MoverAt(m, _time);
                bool hops = m.Look == GolfMoverLook.Crab || m.Look == GolfMoverLook.Ghost;
                course.Movers[i].localPosition = new Vector3(at.x, FeltY + (Rolls(m.Look) ? m.R * 0.95f : hops ? Mathf.Abs(Mathf.Sin(_time * 9f + i)) * 0.4f : 0f), at.y);
                if (Rolls(m.Look)) course.Movers[i].Rotate(new Vector3(m.B.y > m.A.y ? 1f : -1f, 0f, 0f), Time.deltaTime * 300f, Space.World);
            }
            for (int i = 0; i < hole.Blocks.Length; i++)
            {
                Vector2 at = Swing(hole.Blocks[i].A, hole.Blocks[i].B, hole.Blocks[i].Period, _time);
                course.Blocks[i].localPosition = new Vector3(at.x, 0f, at.y);
            }
        }

        // A door or a jaw moves to where it should be, quickly but not at once.
        static void Slide(Transform thing, float y)
        {
            if (thing == null) return;
            Vector3 at = thing.localPosition;
            at.y = Mathf.MoveTowards(at.y, y, Time.deltaTime * 40f);
            thing.localPosition = at;
        }

        public override void End()
        {
            if (_aim != null) _aim.positionCount = 0;
        }

        // ── Ball, aim line and scores ───────────────────────────────────────

        static Vector3 Flat(Vector2 p, float lift) => new Vector3(p.x, FeltY + lift, p.y);

        void PlaceBall(Vector2 p, float sunk, float lift = float.NaN)
        {
            if (float.IsNaN(lift)) lift = Height(Hole, p);
            _ball.localPosition = Flat(p, BallR - sunk + lift);
            _shadow.SetActive(sunk <= 0f);
            _shadow.transform.localPosition = Flat(p + new Vector2(0.5f, -0.5f), 0.09f + Height(Hole, p));
        }

        void Aim()
        {
            if (Over) { _aim.positionCount = 0; return; }
            Vector2 to = Target(Hole, _lie);
            Vector2 dir = to - _lie;
            if (dir.magnitude < BallR * 2f) { _aim.positionCount = 0; return; }
            if (Solved(Hole))
            {
                // Felt that pushes or slips: the line is the path the right putt takes.
                var path = new List<Vector2>();
                Ghost(Hole, _lie, Solve(Hole, _lie, to), path);
                _aim.positionCount = path.Count;
                for (int i = 0; i < path.Count; i++) _aim.SetPosition(i, Flat(path[i], 0.4f + Height(Hole, path[i])));
                return;
            }
            _aim.positionCount = 2;
            _aim.SetPosition(0, Flat(_lie + dir.normalized * (BallR + 0.8f), 0.4f + Height(Hole, _lie)));
            _aim.SetPosition(1, Flat(to, 0.4f + Height(Hole, to)));
        }

        int[] Totals()
        {
            var total = new int[_players];
            if (_score == null) return total;
            for (int i = 0; i < _players; i++)
                for (int h = 0; h < _order.Length; h++) total[i] += _score[i, h];
            if (!Over) total[_player] += _strokes;
            return total;
        }

        // The nine in play, a mark a hole; the total is the whole round so far.
        void ShowScores()
        {
            if (_score == null) return;
            int[] total = Totals();
            int first = Mathf.Min(_at, _order.Length - 1) / 9 * 9;
            for (int i = 0; i < _players; i++)
            {
                for (int h = first; h < first + 9 && h < _order.Length; h++)
                {
                    int s = _score[i, h], mark = h - first;
                    if (s > 0) Arcade.Hud.SetPip(i, mark, s <= Park.Holes[Mathf.Min(_order[h], Park.Holes.Length - 1)].Par ? Hud.Pip.Good : Hud.Pip.Over, s.ToString());
                    else if (i == _player && h == _at && _strokes > 0) Arcade.Hud.SetPip(i, mark, Hud.Pip.Empty, _strokes.ToString());
                    else Arcade.Hud.SetPip(i, mark, Hud.Pip.Empty, "");
                }
                Arcade.Hud.SetTotal(i, total[i]);
            }
        }
    }
}
