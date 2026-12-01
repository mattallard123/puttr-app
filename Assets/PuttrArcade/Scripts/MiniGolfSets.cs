// Mini Golf: what each park looks like, and the pieces the five parks after The Boardwalk brought with them.
//
// A park has its own paint (felt, kerbs, posts, water), its own set (what stands round the hole, and its light),
// and its own look for a bumper. The pieces here are drawn from primitives, as the rest of the game is: doors
// that keep time, portals and other ways in, patches of felt that push or slip, bars that turn, a tide, and
// the things that cross a lane.
using System.Collections.Generic;
using UnityEngine;

namespace PuttrArcade
{
    public sealed partial class MiniGolfMode
    {
        readonly Dictionary<GolfTheme, Paint> _paints = new Dictionary<GolfTheme, Paint>();
        readonly Dictionary<GolfTheme, GameObject> _sets = new Dictionary<GolfTheme, GameObject>();
        readonly Dictionary<GolfTheme, Light[]> _lamps = new Dictionary<GolfTheme, Light[]>();
        readonly Dictionary<Light, float> _bright = new Dictionary<Light, float>();
        GolfTheme _setShown;
        bool _rolling;
        float _dim = 1f;

        // ── Parks ───────────────────────────────────────────────────────────

        /// <summary>Puts this park's set up, and takes the others down. A set is built the first time it is wanted.</summary>
        void ShowPark(GolfPark park)
        {
            if (_paint == null) return;
            if (!_sets.TryGetValue(park.Theme, out GameObject set))
            {
                set = new GameObject(park.Name + " set");
                set.transform.SetParent(Root, false);
                Paint paint = PaintFor(park.Theme);
                switch (park.Theme)
                {
                    case GolfTheme.Tiki: BuildTiki(set.transform, paint); break;
                    case GolfTheme.Neon: BuildNeon(set.transform, paint); break;
                    case GolfTheme.Diamond: BuildDiamond(set.transform, paint); break;
                    case GolfTheme.Cove: BuildCove(set.transform, paint); break;
                    case GolfTheme.Lunar: BuildLunar(set.transform, paint); break;
                    default: BuildBoardwalk(set.transform); break;
                }
                _sets[park.Theme] = set;
                Light[] lamps = set.GetComponentsInChildren<Light>(true);
                _lamps[park.Theme] = lamps;
                foreach (Light lamp in lamps) _bright[lamp] = lamp.intensity;
            }
            foreach (KeyValuePair<GolfTheme, GameObject> other in _sets) other.Value.SetActive(other.Key == park.Theme);
            _setShown = park.Theme;
            _dim = 1f;
            foreach (Light lamp in _lamps[park.Theme]) lamp.intensity = _bright[lamp];
        }

        // On a dark hole the lights go down while the ball rolls, and come back up for the next stroke.
        void Lights()
        {
            if (!_lamps.TryGetValue(_setShown, out Light[] lamps)) return;
            float want = _rolling && Hole.Dark && !Over ? 0.08f : 1f;
            if (Mathf.Approximately(_dim, want)) return;
            _dim = Mathf.MoveTowards(_dim, want, Time.deltaTime * 2.5f);
            foreach (Light lamp in lamps) lamp.intensity = _bright[lamp] * _dim;
        }

        static Material Paintwork(float r, float g, float b, float smooth = 0.35f) => Make.Lit(new Color(r, g, b), smooth);
        static Material Lamp(float r, float g, float b, float power = 1.5f) => Make.Emissive(new Color(r, g, b), new Color(r, g, b) * power);

        Paint PaintFor(GolfTheme theme)
        {
            if (_paints.TryGetValue(theme, out Paint made)) return made;
            var paint = new Paint();
            foreach (System.Reflection.FieldInfo field in typeof(Paint).GetFields()) field.SetValue(paint, field.GetValue(_paint));
            paint.Theme = theme;
            switch (theme)
            {
                case GolfTheme.Tiki:
                    paint.Felt = Make.Lit(new Color(0.7f, 1f, 0.95f), 0.12f, 0f, _turf, _blades, 0.8f);
                    paint.Kerb = Paintwork(0.82f, 0.66f, 0.31f);
                    paint.Post = Paintwork(0.36f, 0.22f, 0.1f);
                    paint.Water = Make.Lit(new Color(0.1f, 0.62f, 0.7f), 0.92f);
                    paint.Bank = Paintwork(0.33f, 0.3f, 0.28f, 0.2f);
                    paint.Sand = Paintwork(0.5f, 0.47f, 0.43f, 0.08f);
                    paint.Accent = Paintwork(1f, 0.42f, 0.17f, 0.4f);
                    paint.Flag = paint.Accent;
                    break;
                case GolfTheme.Neon:
                    paint.Felt = Paintwork(0.17f, 0.12f, 0.45f, 0.4f);
                    paint.Kerb = Lamp(1f, 0.24f, 0.65f, 1.3f);
                    paint.Post = Lamp(0.15f, 0.9f, 1f, 1.5f);
                    paint.Accent = paint.Post;
                    paint.Red = paint.Kerb;
                    paint.Blue = paint.Post;
                    paint.Yellow = Lamp(1f, 0.85f, 0.2f, 1.4f);
                    paint.Flag = paint.Yellow;
                    paint.Water = Lamp(0.1f, 0.7f, 0.9f, 1.2f);
                    paint.Sand = Paintwork(0.36f, 0.22f, 0.62f, 0.1f);
                    paint.Bank = Paintwork(0.06f, 0.05f, 0.12f, 0.6f);
                    paint.Wood = Paintwork(0.12f, 0.1f, 0.2f, 0.5f);
                    break;
                case GolfTheme.Diamond:
                    paint.Felt = Paintwork(0.52f, 0.68f, 0.82f, 0.2f);
                    paint.Slick = Make.Lit(new Color(0.3f, 0.55f, 0.82f), 0.97f);
                    paint.Kerb = Paintwork(0.48f, 0.29f, 0.16f);
                    paint.Water = Make.Lit(new Color(0.37f, 0.71f, 0.86f), 0.9f);
                    paint.Sand = Paintwork(0.95f, 0.97f, 1f, 0.1f);
                    paint.Bank = Paintwork(0.8f, 0.85f, 0.9f, 0.3f);
                    break;
                case GolfTheme.Cove:
                    paint.Felt = Make.Lit(new Color(0.62f, 0.9f, 0.85f), 0.12f, 0f, _turf, _blades, 0.8f);
                    paint.Kerb = Paintwork(0.36f, 0.23f, 0.13f);
                    paint.Post = Make.Lit(new Color(0.85f, 0.68f, 0.3f), 0.7f, 0.6f);
                    paint.Accent = paint.Post;
                    paint.Water = Make.Lit(new Color(0.06f, 0.25f, 0.36f), 0.92f);
                    paint.Bank = Paintwork(0.25f, 0.27f, 0.3f, 0.2f);
                    break;
                case GolfTheme.Lunar:
                    paint.Felt = Paintwork(0.5f, 0.53f, 0.58f, 0.15f);
                    paint.Slick = Make.Lit(new Color(0.3f, 0.34f, 0.44f), 0.95f);
                    paint.Kerb = Paintwork(0.93f, 0.94f, 0.95f, 0.5f);
                    paint.Post = Paintwork(1f, 0.54f, 0.24f, 0.5f);
                    paint.Accent = Lamp(1f, 0.54f, 0.24f, 1.1f);
                    paint.Flag = paint.Post;
                    paint.Water = Make.Lit(new Color(0.2f, 0.26f, 0.38f), 0.8f);
                    paint.Sand = Paintwork(0.36f, 0.37f, 0.4f, 0.05f);
                    paint.Bank = Paintwork(0.4f, 0.41f, 0.44f, 0.15f);
                    break;
            }
            _paints[theme] = paint;
            return paint;
        }

        /// <summary>Four walls of flat colour a long way off, so the Tee camera has something behind the hole.</summary>
        static void Sky(Transform root, Color color)
        {
            Material sky = Make.Glow(color, false);
            const float far = 520f, tall = 500f;
            float[] turn = { 0f, 90f, -90f, 180f };
            Vector3[] at = { new Vector3(0f, tall * 0.5f - 60f, far), new Vector3(far, tall * 0.5f - 60f, 0f), new Vector3(-far, tall * 0.5f - 60f, 0f), new Vector3(0f, tall * 0.5f - 60f, -far) };
            for (int i = 0; i < 4; i++)
                Card("Sky", root, at[i], new Vector2(far * 2f + 4f, tall), sky).transform.localRotation = Quaternion.Euler(0f, turn[i], 0f);
        }

        static GameObject Ground(Transform root, Material material, float y = -3f)
        {
            GameObject ground = Shape(PrimitiveType.Cube, "Ground", root, new Vector3(0f, y, 20f), new Vector3(1200f, 6f, 1100f), material);
            ground.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ground;
        }

        // Tiki Falls: jungle floor, a lagoon either side, palms and torches along the back, the volcano behind them.
        void BuildTiki(Transform root, Paint paint)
        {
            Sun(root, new Vector3(48f, 140f, 0f), new Color(1f, 0.93f, 0.8f), 1.5f);
            Sun(root, new Vector3(40f, -30f, 0f), new Color(0.7f, 0.95f, 0.9f), 0.8f).shadows = LightShadows.None;
            Sky(root, new Color(0.32f, 0.62f, 0.66f));
            Ground(root, Paintwork(0.09f, 0.22f, 0.13f, 0.1f));
            Material leaf = Paintwork(0.14f, 0.5f, 0.24f, 0.3f), rock = paint.Bank;
            foreach (float x in new[] { -150f, 150f })
                Make.MeshObject("Lagoon", root, Make.Disc(60f), paint.Water).transform.localPosition = new Vector3(x, 0.05f, 30f);
            for (int i = 0; i < 9; i++)
            {
                float x = -112f + i * 28f, z = 60f + (i % 2) * 9f, lean = (i % 3 - 1) * 5f;
                var top = new Vector3(x + lean, 30f + (i % 2) * 5f, z);
                Props.Rod("Trunk", root, new Vector3(x, 0f, z), top, 1.3f, paint.Wood);
                for (int l = 0; l < 6; l++)
                {
                    float a = l * 60f * Mathf.Deg2Rad;
                    GameObject frond = Shape(PrimitiveType.Sphere, "Frond", root, top + new Vector3(Mathf.Cos(a) * 7f, -1.5f, Mathf.Sin(a) * 7f), new Vector3(15f, 1.4f, 4.4f), leaf);
                    frond.transform.localRotation = Quaternion.Euler(0f, -l * 60f, -18f);
                }
            }
            foreach (float x in new[] { -70f, -42f, 42f, 70f })
            {
                Props.Rod("Torch", root, new Vector3(x, 0f, 46f), new Vector3(x, 11f, 46f), 0.5f, paint.Wood);
                Shape(PrimitiveType.Sphere, "Flame", root, new Vector3(x, 12.6f, 46f), new Vector3(2.4f, 3.6f, 2.4f), paint.Lava);
            }
            // The volcano, and the lava down its side.
            Make.MeshObject("Volcano", root, Frustum(70f, 16f, 80f), rock).transform.localPosition = new Vector3(60f, 0f, 150f);
            Shape(PrimitiveType.Cube, "Crater", root, new Vector3(60f, 80.5f, 150f), new Vector3(30f, 1f, 30f), paint.Lava);
            Props.Rod("Lava", root, new Vector3(52f, 80f, 134f), new Vector3(30f, 2f, 82f), 2.4f, paint.Lava);
            // A cliff with the falls coming off it.
            Shape(PrimitiveType.Cube, "Cliff", root, new Vector3(-95f, 22f, 100f), new Vector3(80f, 44f, 30f), rock);
            Shape(PrimitiveType.Cube, "Falls", root, new Vector3(-95f, 21f, 84.6f), new Vector3(22f, 42f, 0.6f), Make.Lit(new Color(0.75f, 0.93f, 1f), 0.9f));
        }

        // Neon Arcade: a black floor with a grid of light, a wall of signs and a row of cabinets.
        void BuildNeon(Transform root, Paint paint)
        {
            Sun(root, new Vector3(55f, 150f, 0f), new Color(0.8f, 0.78f, 1f), 1.1f);
            Sun(root, new Vector3(40f, -30f, 0f), new Color(1f, 0.6f, 0.9f), 0.55f).shadows = LightShadows.None;
            Sky(root, new Color(0.03f, 0.015f, 0.07f));
            Ground(root, Make.Lit(new Color(0.03f, 0.02f, 0.07f), 0.25f));
            Material line = Lamp(0.45f, 0.2f, 0.9f, 1.2f);
            for (float x = -160f; x <= 160f; x += 20f)
                Shape(PrimitiveType.Cube, "Grid", root, new Vector3(x, 0.03f, 20f), new Vector3(0.5f, 0.06f, 300f), line).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (float z = -120f; z <= 160f; z += 20f)
                Shape(PrimitiveType.Cube, "Grid", root, new Vector3(0f, 0.03f, z), new Vector3(340f, 0.06f, 0.5f), line).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Shape(PrimitiveType.Cube, "Wall", root, new Vector3(0f, 40f, 96f), new Vector3(340f, 80f, 4f), Make.Lit(new Color(0.05f, 0.03f, 0.1f), 0.5f));
            Material[] tubes = { paint.Kerb, paint.Post, paint.Yellow };
            for (int i = 0; i < 7; i++)
            {
                float x = -120f + i * 40f;
                GameObject ring = Make.MeshObject("Sign", root, Band(9f + (i % 3) * 3f, 1.2f, 40), tubes[i % 3]);
                ring.transform.localPosition = new Vector3(x, 34f + (i % 2) * 14f, 93f);
            }
            for (int i = 0; i < 8; i++)
            {
                float x = -105f + i * 30f;
                Shape(PrimitiveType.Cube, "Cabinet", root, new Vector3(x, 9f, 70f), new Vector3(10f, 18f, 8f), Make.Lit(new Color(0.08f, 0.06f, 0.16f), 0.6f));
                Shape(PrimitiveType.Cube, "Screen", root, new Vector3(x, 12f, 65.8f), new Vector3(7.4f, 5.4f, 0.3f), tubes[i % 3]);
                Shape(PrimitiveType.Cube, "Marquee", root, new Vector3(x, 17f, 65.8f), new Vector3(9f, 1.6f, 0.3f), tubes[(i + 1) % 3]);
            }
        }

        static Material _pine, _snow;

        static void Pine(Transform root, Vector3 at, float size)
        {
            if (_pine == null) { _pine = Paintwork(0.1f, 0.35f, 0.22f, 0.2f); _snow = Paintwork(0.96f, 0.98f, 1f, 0.3f); }
            Shape(PrimitiveType.Cylinder, "Trunk", root, at + new Vector3(0f, size * 0.5f, 0f), new Vector3(size * 0.35f, size * 0.5f, size * 0.35f), Paintwork(0.36f, 0.22f, 0.1f));
            for (int i = 0; i < 3; i++)
                Make.MeshObject("Boughs", root, Frustum(size * (1.5f - i * 0.38f), 0.1f, size * 1.7f), _pine).transform.localPosition = at + new Vector3(0f, size * (0.8f + i * 1.15f), 0f);
            Shape(PrimitiveType.Sphere, "Snow", root, at + new Vector3(0f, size * 4.75f, 0f), Vector3.one * size * 0.7f, _snow);
        }

        // Black Diamond: snow, a line of pines, the lodge, the lift, and the mountains behind.
        void BuildDiamond(Transform root, Paint paint)
        {
            Sun(root, new Vector3(46f, 150f, 0f), new Color(1f, 0.98f, 0.95f), 1.15f);
            Sun(root, new Vector3(40f, -25f, 0f), new Color(0.8f, 0.9f, 1f), 0.55f).shadows = LightShadows.None;
            Sky(root, new Color(0.6f, 0.78f, 0.95f));
            Ground(root, Paintwork(0.66f, 0.73f, 0.82f, 0.1f));
            for (int i = 0; i < 12; i++) Pine(root, new Vector3(-118f + i * 21f + (i % 2) * 5f, 0f, 58f + (i % 3) * 8f), 5f + (i % 3));
            foreach (float x in new[] { -112f, 112f }) for (int i = 0; i < 4; i++) Pine(root, new Vector3(x + (i % 2) * 9f, 0f, -40f + i * 24f), 5f);
            Material peak = Paintwork(0.82f, 0.87f, 0.93f, 0.2f);
            float[] px = { -150f, -40f, 70f, 170f }, ph = { 90f, 120f, 100f, 80f };
            for (int i = 0; i < px.Length; i++)
                Make.MeshObject("Peak", root, Frustum(80f, 4f, ph[i]), peak).transform.localPosition = new Vector3(px[i], 0f, 190f + (i % 2) * 30f);
            // The lodge.
            Shape(PrimitiveType.Cube, "Lodge", root, new Vector3(-92f, 7f, 84f), new Vector3(34f, 14f, 18f), paint.Wood);
            Make.MeshObject("Lodge roof", root, Frustum(21f, 2f, 10f), paint.Red).transform.localPosition = new Vector3(-92f, 14f, 84f);
            for (int i = -1; i <= 1; i++) Shape(PrimitiveType.Cube, "Window", root, new Vector3(-92f + i * 10f, 8f, 74.8f), new Vector3(5f, 5f, 0.3f), paint.Glass);
            // The lift: pylons and a cable along the back.
            for (int i = 0; i < 4; i++)
            {
                float x = -20f + i * 44f;
                Props.Rod("Pylon", root, new Vector3(x, 0f, 88f), new Vector3(x, 30f + i * 6f, 88f), 0.8f, paint.Steel);
                if (i > 0) Props.Rod("Cable", root, new Vector3(x - 44f, 24f + i * 6f, 88f), new Vector3(x, 30f + i * 6f, 88f), 0.2f, paint.Dark);
                Shape(PrimitiveType.Cube, "Chair", root, new Vector3(x - 20f, 22f + i * 6f, 88f), new Vector3(5f, 3f, 2f), paint.Red);
            }
        }

        // Dead Man's Cove: a dark sea, a dock, the ship at anchor, Skull Rock and a low moon.
        void BuildCove(Transform root, Paint paint)
        {
            Sun(root, new Vector3(42f, 150f, 0f), new Color(0.72f, 0.82f, 1f), 1.25f);
            Sun(root, new Vector3(35f, -40f, 0f), new Color(1f, 0.75f, 0.45f), 0.6f).shadows = LightShadows.None;
            Sky(root, new Color(0.03f, 0.07f, 0.13f));
            Shape(PrimitiveType.Cube, "Sea", root, new Vector3(0f, -9f, 20f), new Vector3(1200f, 2f, 1100f), Make.Lit(new Color(0.04f, 0.16f, 0.26f), 0.92f));
            Material plank = Make.Lit(new Color(0.36f, 0.27f, 0.19f), 0.25f, 0f, Make.Wood(11));
            plank.SetTextureScale("_BaseMap", new Vector2(6f, 10f));
            Shape(PrimitiveType.Cube, "Dock", root, new Vector3(0f, -3f, 6f), new Vector3(236f, 6f, 150f), plank);
            Material rope = Paintwork(0.6f, 0.52f, 0.36f, 0.2f);
            foreach (float z in new[] { 79f, -67f })
            {
                for (float x = -112f; x <= 112f; x += 32f)
                {
                    Shape(PrimitiveType.Cylinder, "Post", root, new Vector3(x, 5f, z), new Vector3(2f, 5f, 2f), paint.Wood);
                    Shape(PrimitiveType.Sphere, "Lantern", root, new Vector3(x, 11.4f, z), Vector3.one * 2.6f, paint.Glass);
                }
                Props.Rod("Rope", root, new Vector3(-112f, 7f, z), new Vector3(112f, 7f, z), 0.3f, rope);
            }
            // The ship.
            var ship = new GameObject("Ship").transform;
            ship.SetParent(root, false);
            ship.localPosition = new Vector3(10f, -8f, 128f);
            Material hull = Paintwork(0.2f, 0.13f, 0.08f, 0.3f), sail = Paintwork(0.8f, 0.76f, 0.66f, 0.2f);
            Shape(PrimitiveType.Cube, "Hull", ship, new Vector3(0f, 10f, 0f), new Vector3(130f, 20f, 26f), hull);
            Shape(PrimitiveType.Cube, "Stern", ship, new Vector3(54f, 26f, 0f), new Vector3(24f, 14f, 26f), hull);
            for (int i = -1; i <= 1; i++)
            {
                float x = i * 36f, tall = 70f - Mathf.Abs(i) * 12f;
                Props.Rod("Mast", ship, new Vector3(x, 20f, 0f), new Vector3(x, 20f + tall, 0f), 1.2f, hull);
                Shape(PrimitiveType.Cube, "Sail", ship, new Vector3(x, 20f + tall * 0.6f, -1.6f), new Vector3(30f, tall * 0.55f, 0.6f), sail);
            }
            for (int i = 0; i < 5; i++) Shape(PrimitiveType.Cube, "Port", ship, new Vector3(-44f + i * 20f, 13f, -13.2f), new Vector3(4f, 3f, 0.4f), paint.Glass);
            // Skull Rock.
            Shape(PrimitiveType.Sphere, "Skull Rock", root, new Vector3(-104f, 10f, 96f), new Vector3(44f, 46f, 40f), paint.Bank);
            foreach (float x in new[] { -112f, -96f }) Shape(PrimitiveType.Sphere, "Eye", root, new Vector3(x, 18f, 78f), new Vector3(9f, 11f, 6f), paint.Dark);
            Shape(PrimitiveType.Sphere, "Moon", root, new Vector3(120f, 150f, 420f), Vector3.one * 60f, Lamp(0.95f, 0.95f, 0.85f, 1.3f));
        }

        // Lunar Links: grey dust, craters and boulders, the lander, a flag, and the Earth in a black sky.
        void BuildLunar(Transform root, Paint paint)
        {
            Sun(root, new Vector3(40f, 140f, 0f), Color.white, 1.8f);
            Sun(root, new Vector3(40f, -30f, 0f), new Color(0.6f, 0.7f, 1f), 0.3f).shadows = LightShadows.None;
            Sky(root, new Color(0.004f, 0.005f, 0.012f));
            Ground(root, Paintwork(0.4f, 0.41f, 0.44f, 0.08f));
            Material shade = Paintwork(0.27f, 0.28f, 0.31f, 0.05f), rim = Paintwork(0.5f, 0.51f, 0.54f, 0.05f);
            var random = new System.Random(7);
            for (int i = 0; i < 16; i++)
            {
                float x = -150f + (float)random.NextDouble() * 300f, z = 46f + (float)random.NextDouble() * 110f, r = 6f + (float)random.NextDouble() * 12f;
                if (i >= 12) { x = (i % 2 == 0 ? -1f : 1f) * (90f + (float)random.NextDouble() * 50f); z = -50f + (float)random.NextDouble() * 80f; }
                GameObject pit = Make.MeshObject("Crater", root, Make.Disc(r), shade);
                pit.transform.localPosition = new Vector3(x, 0.05f, z);
                pit.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                GameObject lip = Make.MeshObject("Crater rim", root, Make.Ring(r, r + 1.6f), rim);
                lip.transform.localPosition = new Vector3(x, 0.08f, z);
                lip.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            for (int i = 0; i < 14; i++)
            {
                float x = -140f + (float)random.NextDouble() * 280f, z = 48f + (float)random.NextDouble() * 60f, r = 2f + (float)random.NextDouble() * 5f;
                Shape(PrimitiveType.Sphere, "Boulder", root, new Vector3(x, r * 0.3f, z), new Vector3(r * 2f, r * 1.3f, r * 1.7f), paint.Bank);
            }
            // The lander.
            var lander = new GameObject("Lander").transform;
            lander.SetParent(root, false);
            lander.localPosition = new Vector3(-88f, 0f, 68f);
            Material foil = Make.Lit(new Color(0.85f, 0.65f, 0.2f), 0.8f, 0.7f);
            Shape(PrimitiveType.Cube, "Stage", lander, new Vector3(0f, 9f, 0f), new Vector3(16f, 8f, 16f), foil);
            Shape(PrimitiveType.Cylinder, "Cabin", lander, new Vector3(0f, 17f, 0f), new Vector3(10f, 4f, 10f), paint.Steel);
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                var foot = new Vector3(Mathf.Cos(a) * 15f, 0.4f, Mathf.Sin(a) * 15f);
                Props.Rod("Leg", lander, new Vector3(Mathf.Cos(a) * 8f, 8f, Mathf.Sin(a) * 8f), foot, 0.5f, paint.Steel);
                Shape(PrimitiveType.Cylinder, "Pad", lander, foot, new Vector3(4f, 0.4f, 4f), paint.Steel);
            }
            Props.Rod("Flag pole", root, new Vector3(-62f, 0f, 62f), new Vector3(-62f, 16f, 62f), 0.25f, paint.White);
            Shape(PrimitiveType.Cube, "Flag", root, new Vector3(-58f, 13.6f, 62f), new Vector3(8f, 4.6f, 0.2f), paint.Post);
            Shape(PrimitiveType.Sphere, "Earth", root, new Vector3(-150f, 190f, 440f), Vector3.one * 70f, Lamp(0.2f, 0.45f, 0.9f, 1.1f));
            Material star = Make.Glow(new Color(1f, 1f, 1f, 0.9f), false);
            for (int i = 0; i < 140; i++)
            {
                float size = 1.2f + (float)random.NextDouble() * 2.2f;
                Card("Star", root, new Vector3(-500f + (float)random.NextDouble() * 1000f, 10f + (float)random.NextDouble() * 400f, 515f), new Vector2(size, size), star);
            }
        }

        // ── Pieces ──────────────────────────────────────────────────────────

        // A bumper, as each park makes one: a drum, an idol, a light, a pine, a barrel, a rock.
        static void BuildBumper(Transform bumper, float r, Paint paint)
        {
            switch (paint.Theme)
            {
                case GolfTheme.Tiki:
                    Shape(PrimitiveType.Cylinder, "Idol", bumper, new Vector3(0f, 2.2f, 0f), new Vector3(r * 1.9f, 2.2f, r * 1.9f), paint.Bank);
                    Shape(PrimitiveType.Sphere, "Crown", bumper, new Vector3(0f, 4.6f, 0f), new Vector3(r * 1.6f, 2.2f, r * 1.6f), paint.Accent);
                    break;
                case GolfTheme.Neon:
                    Shape(PrimitiveType.Cylinder, "Drum", bumper, new Vector3(0f, 1.3f, 0f), new Vector3(r * 2f, 1.3f, r * 2f), paint.Bank);
                    Shape(PrimitiveType.Cylinder, "Band", bumper, new Vector3(0f, 2.7f, 0f), new Vector3(r * 2.05f, 0.25f, r * 2.05f), paint.Post);
                    Shape(PrimitiveType.Sphere, "Dome", bumper, new Vector3(0f, 2.8f, 0f), new Vector3(r * 1.6f, 2.6f, r * 1.6f), paint.Kerb);
                    break;
                case GolfTheme.Diamond:
                    Pine(bumper, Vector3.zero, r * 0.72f);
                    break;
                case GolfTheme.Cove:
                    Shape(PrimitiveType.Cylinder, "Barrel", bumper, new Vector3(0f, 2.4f, 0f), new Vector3(r * 1.9f, 2.4f, r * 1.9f), paint.Wood);
                    foreach (float y in new[] { 1.1f, 3.7f }) Shape(PrimitiveType.Cylinder, "Hoop", bumper, new Vector3(0f, y, 0f), new Vector3(r * 2f, 0.2f, r * 2f), paint.Steel);
                    break;
                case GolfTheme.Lunar:
                    Shape(PrimitiveType.Sphere, "Rock", bumper, new Vector3(0f, r * 0.5f, 0f), new Vector3(r * 2f, r * 1.5f, r * 1.9f), paint.Bank);
                    break;
                default:
                    Shape(PrimitiveType.Cylinder, "Drum", bumper, new Vector3(0f, 1.3f, 0f), new Vector3(r * 2f, 1.3f, r * 2f), paint.White);
                    Shape(PrimitiveType.Sphere, "Dome", bumper, new Vector3(0f, 2.6f, 0f), new Vector3(r * 1.8f, 3f, r * 1.8f), paint.Red);
                    break;
            }
        }

        static void Flat(GameObject thing) => thing.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // A bowl is flat to look at: rings on the felt show where it pulls. A well's rings are lit.
        static void BuildBowl(Transform root, GolfHill hill, Paint paint)
        {
            Material ring = hill.Well ? paint.Accent : Make.Glow(new Color(0f, 0f, 0f, 0.32f), false);
            GameObject floor = Make.MeshObject("Bowl", root, Make.Disc(hill.R), Make.Glow(new Color(0f, 0f, 0f, hill.Well ? 0.3f : 0.14f), false));
            floor.transform.localPosition = new Vector3(hill.X, FeltY + 0.04f, hill.Z);
            Flat(floor);
            for (int i = 0; i < 4; i++)
            {
                float r = hill.R * (1f - i * 0.24f);
                GameObject line = Make.MeshObject("Bowl ring", root, Make.Ring(r - 0.4f, r), ring);
                line.transform.localPosition = new Vector3(hill.X, FeltY + 0.07f, hill.Z);
                Flat(line);
            }
        }

        static GameObject Hoop(Transform root, Vector2 at, float radius, Material material, float along = 0f)
        {
            GameObject hoop = Make.MeshObject("Portal", root, Band(radius, 0.9f, 40), material);
            hoop.transform.localPosition = new Vector3(at.x, FeltY + radius - 0.3f, at.y);
            hoop.transform.localRotation = Quaternion.Euler(0f, 90f - along, 0f);
            return hoop;
        }

        // A way in that is not a tower: a mouth on the felt and something standing over it, and a ring where each way out is.
        static void BuildPipe(Transform root, GolfHole hole, GolfPipe pipe, Paint paint)
        {
            GameObject mouth = Make.MeshObject("Way in", root, Make.Disc(pipe.InR * 0.8f), paint.Dark);
            mouth.transform.localPosition = Flat(pipe.In, 0.07f);
            Flat(mouth);
            Vector2 last = pipe.Out[pipe.Out.Length - 1], first = pipe.Out[0];
            switch (pipe.Look)
            {
                case GolfPipeLook.Log:
                    Props.Rod("Log", root, Flat(pipe.In + new Vector2(0.5f, 0f), 2.7f), Flat(first - new Vector2(0.5f, 0f), 2.7f), 2.8f, paint.Wood);
                    break;
                case GolfPipeLook.Cannon:
                    Props.Rod("Barrel", root, Flat(pipe.In + new Vector2(-1f, 0f), 2.4f), Flat(pipe.In + new Vector2(9f, 0f), 8f), 2.3f, paint.Dark);
                    foreach (float z in new[] { -3.2f, 3.2f })
                        Shape(PrimitiveType.Cylinder, "Wheel", root, Flat(pipe.In + new Vector2(3f, z), 2.6f), new Vector3(5.2f, 0.4f, 5.2f), paint.Wood).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;
                case GolfPipeLook.Chair:
                    Props.Rod("Pylon", root, Flat(pipe.In + new Vector2(0f, 7f), 0f), Flat(pipe.In + new Vector2(0f, 7f), 20f), 0.6f, paint.Steel);
                    Props.Rod("Pylon", root, Flat(first + new Vector2(0f, 7f), 0f), Flat(first + new Vector2(0f, 7f), 20f), 0.6f, paint.Steel);
                    Props.Rod("Arm", root, Flat(pipe.In + new Vector2(0f, 7f), 20f), Flat(pipe.In, 20f), 0.4f, paint.Steel);
                    Props.Rod("Arm", root, Flat(first + new Vector2(0f, 7f), 20f), Flat(first, 20f), 0.4f, paint.Steel);
                    Props.Rod("Cable", root, Flat(pipe.In, 20f), Flat(first, 20f), 0.2f, paint.Dark);
                    Vector2 mid = (pipe.In + first) * 0.5f;
                    Props.Rod("Hanger", root, Flat(mid, 20f), Flat(mid, 13f), 0.15f, paint.Dark);
                    Shape(PrimitiveType.Cube, "Chair", root, Flat(mid, 12f), new Vector3(4f, 2.4f, 3f), paint.Red);
                    break;
                case GolfPipeLook.Claw:
                    Props.Rod("Post", root, Flat(pipe.In + new Vector2(-4f, 12f), 0f), Flat(pipe.In + new Vector2(-4f, 12f), 22f), 0.6f, paint.Steel);
                    Props.Rod("Post", root, Flat(last + new Vector2(2f, 12f), 0f), Flat(last + new Vector2(2f, 12f), 22f), 0.6f, paint.Steel);
                    Props.Rod("Rail", root, Flat(pipe.In + new Vector2(-4f, 12f), 22f), Flat(last + new Vector2(2f, 12f), 22f), 0.5f, paint.Post);
                    Props.Rod("Arm", root, Flat(pipe.In + new Vector2(0f, 12f), 22f), Flat(pipe.In, 22f), 0.4f, paint.Steel);
                    Props.Rod("Line", root, Flat(pipe.In, 22f), Flat(pipe.In, 11f), 0.15f, paint.Steel);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 120f * Mathf.Deg2Rad;
                        Props.Rod("Finger", root, Flat(pipe.In, 11f), Flat(pipe.In + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 2.6f, 7f), 0.3f, paint.Steel);
                    }
                    break;
                case GolfPipeLook.Mast:
                    if (hole.Bumpers.Length > 0)
                    {
                        var foot = new Vector2(hole.Bumpers[0].X, hole.Bumpers[0].Z);
                        Shape(PrimitiveType.Cylinder, "Mast", root, Flat(foot, 17f), new Vector3(hole.Bumpers[0].R * 1.6f, 17f, hole.Bumpers[0].R * 1.6f), paint.Wood);
                        Shape(PrimitiveType.Cylinder, "Nest", root, Flat(foot, 30f), new Vector3(11f, 2f, 11f), paint.Wood);
                        Shape(PrimitiveType.Cube, "Yard", root, Flat(foot, 24f), new Vector3(1f, 1f, 26f), paint.Wood);
                        Shape(PrimitiveType.Cube, "Sail", root, Flat(foot + new Vector2(0.9f, 0f), 17f), new Vector3(0.3f, 13f, 22f), paint.Skin);
                    }
                    break;
                case GolfPipeLook.Lodge:
                    Shape(PrimitiveType.Cube, "Lodge", root, Flat(pipe.In + new Vector2(7f, 0f), 4.6f), new Vector3(14f, 9.2f, 14f), paint.Wood);
                    Make.MeshObject("Lodge roof", root, Frustum(8.6f, 1f, 6f), paint.Red).transform.localPosition = Flat(pipe.In + new Vector2(7f, 0f), 9.2f);
                    Shape(PrimitiveType.Cube, "Door", root, Flat(pipe.In + new Vector2(-0.05f, 0f), 2.6f), new Vector3(0.3f, 5.2f, 6f), paint.Dark);
                    Shape(PrimitiveType.Cube, "Chimney", root, Flat(pipe.In + new Vector2(11f, 4f), 13f), new Vector3(2.6f, 6f, 2.6f), paint.Bank);
                    break;
                case GolfPipeLook.Idol:
                    Shape(PrimitiveType.Cube, "Idol", root, Flat(pipe.In + new Vector2(3.4f, 0f), 5.5f), new Vector3(3f, 11f, 7.6f), paint.Bank);
                    Shape(PrimitiveType.Cube, "Mouth", root, Flat(pipe.In + new Vector2(1.8f, 0f), 2f), new Vector3(0.3f, 3.6f, 5f), paint.Dark);
                    foreach (float z in new[] { -1.9f, 1.9f }) Shape(PrimitiveType.Sphere, "Eye", root, Flat(pipe.In + new Vector2(1.8f, z), 7.4f), new Vector3(0.8f, 1.8f, 1.8f), paint.Glass);
                    Shape(PrimitiveType.Cube, "Brow", root, Flat(pipe.In + new Vector2(1.7f, 0f), 9f), new Vector3(0.8f, 1f, 7f), paint.Accent);
                    break;
                default:
                    Hoop(root, pipe.In, pipe.InR + 0.6f, paint.Accent);
                    break;
            }
            for (int i = 0; i < pipe.Out.Length; i++)
            {
                GameObject ring = Make.MeshObject("Way out", root, Make.Ring(2f, 2.7f), paint.Accent);
                ring.transform.localPosition = Flat(pipe.Out[i], 0.07f);
                Flat(ring);
                if (pipe.Look == GolfPipeLook.Portal)
                    Hoop(root, pipe.Out[i] - pipe.Dir[i].normalized * 2.4f, 3f, paint.Kerb, Mathf.Atan2(pipe.Dir[i].y, pipe.Dir[i].x) * Mathf.Rad2Deg);
            }
        }

        static Material _brick, _tentacle, _fur, _curtain, _beam;

        // The doors that keep time and were not on The Boardwalk: each is a thing across its line that gets out of the way.
        static void BuildDoors(Course course, Transform root, GolfHole hole, Paint paint)
        {
            course.Doors = new Transform[hole.Gates.Length];
            if (_brick == null)
            {
                _brick = Paintwork(0.72f, 0.3f, 0.2f, 0.2f);
                _tentacle = Paintwork(0.5f, 0.22f, 0.58f, 0.6f);
                _fur = Paintwork(0.95f, 0.96f, 0.98f, 0.2f);
                _curtain = Make.Transparent(new Color(0.62f, 0.88f, 1f, 0.72f), 0.9f);
                _beam = Lamp(1f, 0.12f, 0.2f, 2.2f);
            }
            for (int g = 0; g < hole.Gates.Length; g++)
            {
                GolfGate gate = hole.Gates[g];
                if (gate.Kind < GolfGateKind.Door) continue;
                Vector2 along = gate.Line.B - gate.Line.A, mid = (gate.Line.A + gate.Line.B) * 0.5f;
                float length = along.magnitude;
                var frame = new GameObject("Gate").transform;
                frame.SetParent(root, false);
                frame.localPosition = new Vector3(mid.x, 0f, mid.y);
                frame.localRotation = Quaternion.Euler(0f, -Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg, 0f);
                var door = new GameObject("Door").transform;
                door.SetParent(frame, false);
                course.Doors[g] = door;
                float half = length * 0.5f;
                switch (gate.Kind)
                {
                    case GolfGateKind.Curtain:
                        Shape(PrimitiveType.Cube, "Falls", door, new Vector3(0f, FeltY + 7f, 0f), new Vector3(length, 14f, 0.6f), _curtain);
                        foreach (float x in new[] { -half - 1.6f, half + 1.6f }) Shape(PrimitiveType.Cube, "Rock", frame, new Vector3(x, 8.5f, 0f), new Vector3(3.6f, 17f, 5f), paint.Bank);
                        Shape(PrimitiveType.Cube, "Ledge", frame, new Vector3(0f, 17f, 0.6f), new Vector3(length + 7f, 2.4f, 6f), paint.Bank);
                        Shape(PrimitiveType.Cube, "Stream", frame, new Vector3(0f, 18.3f, 0.6f), new Vector3(length, 0.3f, 4.4f), paint.Water);
                        break;
                    case GolfGateKind.Laser:
                        Flat(Shape(PrimitiveType.Cube, "Beam", door, new Vector3(0f, FeltY + BallR, 0f), new Vector3(length, 0.5f, 0.5f), _beam));
                        foreach (float x in new[] { -half, half }) Shape(PrimitiveType.Cylinder, "Emitter", frame, new Vector3(x, 2.2f, 0f), new Vector3(1.6f, 2.2f, 1.6f), paint.Bank);
                        break;
                    case GolfGateKind.Bricks:
                        for (int row = 0; row < 3; row++)
                            for (float x = -half + 1.5f + (row % 2) * 1.5f; x < half - 0.5f; x += 3.1f)
                                Shape(PrimitiveType.Cube, "Brick", door, new Vector3(x, FeltY + 0.75f + row * 1.5f, 0f), new Vector3(2.9f, 1.4f, 1.4f), row % 2 == 0 ? _brick : paint.Kerb);
                        break;
                    case GolfGateKind.Yeti:
                        Shape(PrimitiveType.Cube, "Arm", door, new Vector3(0f, FeltY + 1.6f, 0f), new Vector3(length, 2.6f, 2.6f), _fur);
                        Shape(PrimitiveType.Sphere, "Fist", door, new Vector3(-half, FeltY + 1.8f, 0f), Vector3.one * 4f, _fur);
                        Shape(PrimitiveType.Sphere, "Body", frame, new Vector3(half + 9f, 8f, 0f), new Vector3(13f, 17f, 12f), _fur);
                        Shape(PrimitiveType.Sphere, "Head", frame, new Vector3(half + 8f, 18.5f, 0f), Vector3.one * 8f, _fur);
                        foreach (float z in new[] { -1.6f, 1.6f }) Shape(PrimitiveType.Sphere, "Eye", frame, new Vector3(half + 5.6f, 19.4f, z), Vector3.one * 1.3f, paint.Dark);
                        break;
                    case GolfGateKind.Tentacle:
                        for (float x = -half + 1.6f; x < half; x += 3.6f)
                        {
                            Shape(PrimitiveType.Cylinder, "Tentacle", door, new Vector3(x, FeltY + 3.4f, 0f), new Vector3(2.4f, 3.4f, 2.4f), _tentacle);
                            Shape(PrimitiveType.Sphere, "Tip", door, new Vector3(x, FeltY + 7f, 0f), new Vector3(2.4f, 3f, 2.4f), _tentacle);
                        }
                        break;
                    case GolfGateKind.Lid:
                        Shape(PrimitiveType.Cube, "Lid", door, new Vector3(0f, FeltY + DoorTop * 0.5f, 0f), new Vector3(length, DoorTop, 1f), paint.Wood);
                        Shape(PrimitiveType.Cube, "Band", door, new Vector3(0f, FeltY + DoorTop * 0.5f, -0.6f), new Vector3(length, 1.2f, 0.3f), paint.Post);
                        Shape(PrimitiveType.Cube, "Lock", door, new Vector3(0f, FeltY + DoorTop * 0.5f, -0.8f), new Vector3(2f, 2.4f, 0.4f), paint.Post);
                        foreach (float x in new[] { -half - 0.6f, half + 0.6f }) Shape(PrimitiveType.Cube, "Chest post", frame, new Vector3(x, 4.2f, 0f), new Vector3(1.6f, 8.4f, 2.4f), paint.Post);
                        break;
                    default:
                        Shape(PrimitiveType.Cube, "Door", door, new Vector3(0f, FeltY + DoorTop * 0.5f, 0f), new Vector3(length - 0.4f, DoorTop, 0.8f), paint.Accent);
                        foreach (float x in new[] { -half - 0.4f, half + 0.4f }) Shape(PrimitiveType.Cube, "Jamb", frame, new Vector3(x, 4.4f, 0f), new Vector3(1.2f, 8.8f, 2.6f), paint.White);
                        break;
                }
            }
        }

        // An arrow head on the felt, pointing along +x of its parent.
        static void Chevron(Transform parent, Vector3 at, float turn, Material material, float size = 2.4f)
        {
            var head = new GameObject("Chevron").transform;
            head.SetParent(parent, false);
            head.localPosition = at;
            head.localRotation = Quaternion.Euler(0f, turn, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject bar = Shape(PrimitiveType.Cube, "Bar", head, new Vector3(-size * 0.35f, 0f, side * size * 0.3f), new Vector3(size, 0.05f, 0.5f), material);
                bar.transform.localRotation = Quaternion.Euler(0f, side * 40f, 0f);
                Flat(bar);
            }
        }

        static Material _blackGlass, _arrow, _arrowLit, _puff, _river;

        // Felt that slips or pushes: a slab for what it is, and arrow heads for which way it pushes.
        static void BuildZones(Course course, Transform root, GolfHole hole, Paint paint)
        {
            course.Puffs = new GameObject[hole.Zones.Length];
            if (_blackGlass == null)
            {
                _blackGlass = Make.Lit(new Color(0.03f, 0.03f, 0.05f), 0.98f);
                _arrow = Make.Glow(new Color(0f, 0f, 0f, 0.3f), false);
                _arrowLit = Lamp(1f, 0.9f, 0.3f, 1.6f);
                _puff = Make.Transparent(new Color(1f, 1f, 1f, 0.5f), 0.2f);
                _river = Make.Transparent(new Color(0.2f, 0.7f, 0.85f, 0.85f), 0.92f);
            }
            for (int i = 0; i < hole.Zones.Length; i++)
            {
                GolfZone zone = hole.Zones[i];
                GolfRect r = zone.Rect;
                Material arrows = _arrow;
                switch (zone.Look)
                {
                    case GolfZoneLook.Ice: Slab("Ice", root, r, 0.05f, paint.Slick); break;
                    case GolfZoneLook.Glass: Slab("Glass", root, r, 0.05f, _blackGlass); break;
                    case GolfZoneLook.River: Slab("River", root, r, 0.06f, _river); arrows = paint.Glow; break;
                    case GolfZoneLook.Boost: Slab("Strip", root, r, 0.05f, paint.Bank); arrows = _arrowLit; break;
                    case GolfZoneLook.Vent:
                        Slab("Vent", root, r, 0.05f, paint.Bank);
                        arrows = paint.Glow;
                        course.Puffs[i] = Shape(PrimitiveType.Cube, "Steam", root, new Vector3((r.X0 + r.X1) * 0.5f, FeltY + 3f, (r.Z0 + r.Z1) * 0.5f), new Vector3(r.X1 - r.X0, 5f, r.Z1 - r.Z0 - 4f), _puff);
                        Flat(course.Puffs[i]);
                        break;
                }
                if (zone.Push == Vector2.zero) continue;
                float turn = -Mathf.Atan2(zone.Push.y, zone.Push.x) * Mathf.Rad2Deg;
                float wide = r.X1 - r.X0, deep = r.Z1 - r.Z0;
                int across = Mathf.Clamp(Mathf.RoundToInt(wide / 14f), 1, 8), down = Mathf.Clamp(Mathf.RoundToInt(deep / 11f), 1, 4);
                for (int a = 0; a < across; a++)
                    for (int d = 0; d < down; d++)
                    {
                        var at = new Vector3(r.X0 + wide * (a + 0.5f) / across, FeltY + 0.1f, r.Z0 + deep * (d + 0.5f) / down);
                        Chevron(root, at, turn, arrows);
                        if (zone.Flip) Chevron(root, at, turn + 180f, arrows);
                    }
            }
        }

        static void BuildSpinners(Course course, Transform root, GolfHole hole, Paint paint)
        {
            course.Spinners = new Transform[hole.Spinners.Length];
            var bars = new List<GolfSeg>();
            for (int i = 0; i < hole.Spinners.Length; i++)
            {
                GolfSpinner spin = hole.Spinners[i];
                var hub = new GameObject("Spinner").transform;
                hub.SetParent(root, false);
                hub.localPosition = new Vector3(spin.X, FeltY, spin.Z);
                course.Spinners[i] = hub;
                var center = new Vector2(spin.X, spin.Z);
                SpinnerBars(spin, 0f, bars);
                foreach (GolfSeg bar in bars)
                {
                    Vector2 a = bar.A - center, b = bar.B - center, along = b - a, mid = (a + b) * 0.5f;
                    GameObject arm = Shape(PrimitiveType.Cube, "Bar", hub, new Vector3(mid.x, 1.5f, mid.y), new Vector3(along.magnitude + (spin.Ring ? 0.6f : 0f), 2.6f, 1f), spin.Ring ? paint.Kerb : paint.Accent);
                    arm.transform.localRotation = Quaternion.Euler(0f, -Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg, 0f);
                    if (!spin.Ring) Shape(PrimitiveType.Sphere, "Knob", hub, new Vector3(b.x, 1.5f, b.y), Vector3.one * 2f, paint.Post);
                }
                if (!spin.Ring) Shape(PrimitiveType.Cylinder, "Hub", hub, new Vector3(0f, 1.8f, 0f), new Vector3(3.4f, 1.8f, 3.4f), paint.Post);
            }
        }

        static void BuildTides(Course course, Transform root, GolfHole hole, Paint paint)
        {
            course.Tides = new Transform[hole.Tides.Length];
            for (int i = 0; i < hole.Tides.Length; i++)
            {
                GolfRect r = hole.Tides[i].Rect;
                // Wet sand where the tide comes and goes, and the water itself, which rises over it.
                Slab("Tide line", root, r, 0.04f, paint.Sand);
                var tide = new GameObject("Tide").transform;
                tide.SetParent(root, false);
                Flat(Shape(PrimitiveType.Cube, "Water", tide, new Vector3((r.X0 + r.X1) * 0.5f, FeltY + 0.1f, (r.Z0 + r.Z1) * 0.5f), new Vector3(r.X1 - r.X0, 0.16f, r.Z1 - r.Z0 - KerbHalf * 2f), paint.Water));
                course.Tides[i] = tide;
            }
        }

        static readonly Color[] GhostColours = { new Color(1f, 0.25f, 0.3f), new Color(1f, 0.6f, 0.85f), new Color(0.2f, 0.9f, 1f), new Color(1f, 0.65f, 0.2f) };
        static int _ghosts;

        // Something that crosses a lane. Things that roll are built round their own middle, so they can turn.
        static Transform BuildMover(Transform root, GolfMover m, Paint paint)
        {
            var thing = new GameObject(m.Look.ToString()).transform;
            thing.SetParent(root, false);
            float r = m.R;
            switch (m.Look)
            {
                case GolfMoverLook.Barrel:
                    Shape(PrimitiveType.Cylinder, "Barrel", thing, Vector3.zero, new Vector3(r * 1.8f, r * 1.1f, r * 1.8f), paint.Wood).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    foreach (float x in new[] { -r * 0.6f, r * 0.6f })
                        Shape(PrimitiveType.Cylinder, "Hoop", thing, new Vector3(x, 0f, 0f), new Vector3(r * 1.9f, 0.15f, r * 1.9f), paint.Steel).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    break;
                case GolfMoverLook.Snowball:
                    Shape(PrimitiveType.Sphere, "Snowball", thing, Vector3.zero, Vector3.one * r * 2f, Paintwork(0.96f, 0.98f, 1f, 0.3f));
                    Shape(PrimitiveType.Sphere, "Lump", thing, new Vector3(r * 0.5f, r * 0.5f, 0f), Vector3.one * r * 0.8f, paint.Bank);
                    break;
                case GolfMoverLook.Shot:
                    Shape(PrimitiveType.Sphere, "Cannonball", thing, Vector3.zero, Vector3.one * r * 2f, Make.Lit(new Color(0.08f, 0.08f, 0.09f), 0.7f, 0.6f));
                    break;
                case GolfMoverLook.Ghost:
                    Color c = GhostColours[_ghosts++ % GhostColours.Length];
                    Material sheet = Make.Emissive(c, c * 1.2f);
                    Shape(PrimitiveType.Sphere, "Head", thing, new Vector3(0f, 3.4f, 0f), Vector3.one * r * 2f, sheet);
                    Shape(PrimitiveType.Cylinder, "Sheet", thing, new Vector3(0f, 1.7f, 0f), new Vector3(r * 2f, 1.7f, r * 2f), sheet);
                    foreach (float x in new[] { -1f, 1f })
                    {
                        Shape(PrimitiveType.Sphere, "Eye", thing, new Vector3(x, 3.8f, -r * 0.85f), Vector3.one * 1.3f, paint.White);
                        Shape(PrimitiveType.Sphere, "Pupil", thing, new Vector3(x, 3.8f, -r * 0.85f - 0.5f), Vector3.one * 0.6f, paint.Dark);
                    }
                    break;
                case GolfMoverLook.Rover:
                    Shape(PrimitiveType.Cube, "Body", thing, new Vector3(0f, 2.4f, 0f), new Vector3(r * 1.7f, 1.6f, r * 1.3f), paint.Steel);
                    Shape(PrimitiveType.Cube, "Panel", thing, new Vector3(0f, 3.5f, 0f), new Vector3(r * 1.9f, 0.2f, r * 1.5f), Make.Lit(new Color(0.1f, 0.16f, 0.4f), 0.9f));
                    Props.Rod("Mast", thing, new Vector3(r * 0.5f, 3.4f, 0f), new Vector3(r * 0.5f, 6.4f, 0f), 0.15f, paint.Steel);
                    Shape(PrimitiveType.Sphere, "Eye", thing, new Vector3(r * 0.5f, 6.6f, 0f), Vector3.one * 1f, paint.Post);
                    foreach (float x in new[] { -r * 0.7f, 0f, r * 0.7f })
                        foreach (float z in new[] { -r * 0.75f, r * 0.75f })
                            Shape(PrimitiveType.Cylinder, "Wheel", thing, new Vector3(x, 1f, z), new Vector3(2f, 0.4f, 2f), paint.Dark).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;
                case GolfMoverLook.Rock:
                    Shape(PrimitiveType.Sphere, "Rock", thing, new Vector3(0f, r * 0.7f, 0f), new Vector3(r * 2f, r * 1.5f, r * 1.8f), paint.Bank);
                    Shape(PrimitiveType.Sphere, "Lump", thing, new Vector3(r * 0.5f, r * 1.1f, r * 0.2f), Vector3.one * r, paint.Bank);
                    break;
                case GolfMoverLook.Comet:
                    Material ice = Lamp(0.7f, 0.9f, 1f, 1.8f);
                    Shape(PrimitiveType.Sphere, "Comet", thing, new Vector3(0f, r, 0f), Vector3.one * r * 2f, ice);
                    Vector2 back = (m.A - m.B).normalized;
                    Props.Rod("Tail", thing, new Vector3(0f, r, 0f), new Vector3(back.x * r * 6f, r, back.y * r * 6f), r * 0.5f, Make.Glow(new Color(0.7f, 0.9f, 1f, 0.5f)));
                    break;
                case GolfMoverLook.Zamboni:
                    Shape(PrimitiveType.Cube, "Body", thing, new Vector3(0f, 2.6f, 0f), new Vector3(r * 2f, 3.6f, r * 1.3f), paint.Blue);
                    Shape(PrimitiveType.Cube, "Top", thing, new Vector3(-r * 0.3f, 5f, 0f), new Vector3(r * 1.1f, 1.4f, r * 1.2f), paint.White);
                    foreach (float x in new[] { -r * 0.6f, r * 0.6f })
                        foreach (float z in new[] { -r * 0.7f, r * 0.7f })
                            Shape(PrimitiveType.Cylinder, "Wheel", thing, new Vector3(x, 1f, z), new Vector3(2f, 0.4f, 2f), paint.Dark).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;
                default:
                    BuildBumper(thing, r, paint);
                    break;
            }
            return thing;
        }

        // A slalom pole at the open end of a stub of kerb, with a pennant.
        static void SlalomFlag(Transform root, GolfSeg wall, Material cloth)
        {
            Vector2 at = Mathf.Abs(wall.A.y) < Mathf.Abs(wall.B.y) ? wall.A : wall.B;
            Props.Rod("Pole", root, Flat(at, 0f), Flat(at, 11f), 0.3f, cloth);
            Make.MeshObject("Pennant", root, Pennant(5f, 3f), cloth).transform.localPosition = Flat(at, 7.6f);
        }

        // ── Each frame ──────────────────────────────────────────────────────

        static bool Rolls(GolfMoverLook look) => look == GolfMoverLook.Barrel || look == GolfMoverLook.Snowball || look == GolfMoverLook.Shot;

        void TickPieces(Course course, GolfHole hole)
        {
            if (course.Doors != null)
                for (int g = 0; g < hole.Gates.Length && g < course.Doors.Length; g++)
                {
                    Transform door = course.Doors[g];
                    if (door == null) continue;
                    GolfGate gate = hole.Gates[g];
                    if (gate.Kind == GolfGateKind.Bricks)
                    {
                        // Broken through, the wall is gone until the ball has stopped.
                        if (!_rolling && !door.gameObject.activeSelf) door.gameObject.SetActive(true);
                        continue;
                    }
                    bool shut = Shut(gate, _time);
                    bool sinks = gate.Kind == GolfGateKind.Laser || gate.Kind == GolfGateKind.Tentacle;
                    Slide(door, shut ? 0f : sinks ? -(DoorTop + 4f) : gate.Kind == GolfGateKind.Curtain ? 15f : DoorTop + 0.8f);
                }
            if (course.Puffs != null)
                for (int i = 0; i < course.Puffs.Length; i++)
                    if (course.Puffs[i] != null) course.Puffs[i].SetActive(Blow(hole.Zones[i], _time) > 0.5f);
            if (course.Spinners != null)
                for (int i = 0; i < course.Spinners.Length; i++)
                    course.Spinners[i].localRotation = Quaternion.Euler(0f, -SpinAngle(hole.Spinners[i], _time) * Mathf.Rad2Deg, 0f);
            if (course.Tides != null)
                for (int i = 0; i < course.Tides.Length; i++)
                    Slide(course.Tides[i], Flooded(hole.Tides[i], _time) ? 0f : -1.4f);
        }

        void Broken(Course course, int gate)
        {
            if (course.Doors != null && gate < course.Doors.Length && course.Doors[gate] != null) course.Doors[gate].gameObject.SetActive(false);
        }
    }
}
