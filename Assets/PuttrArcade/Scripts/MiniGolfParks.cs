// Mini Golf: the five parks after The Boardwalk. Tiki Falls, Neon Arcade, Black Diamond, Dead Man's Cove and
// Lunar Links, eighteen holes each, in two nines (docs/mini-golf/index.html is where they were first drawn up).
//
// The holes are data, on the same plan as The Boardwalk's (MiniGolfCourse.cs): x -55..55, z -32..32, four units
// to a foot. A stroke is aimed at the next point on the route, so a par is one more than the route has legs,
// give or take a hazard. MiniGolfCourse.Check walks every route: no leg may cross a kerb or water.
using UnityEngine;

namespace PuttrArcade
{
    public static partial class MiniGolfCourse
    {
        // ── Shorthand ───────────────────────────────────────────────────────

        static Vector2[] Box(float x0, float x1, float z0, float z1) => new[] { P(x0, z0), P(x1, z0), P(x1, z1), P(x0, z1) };
        /// <summary>A straight lane the length of the plan, this far either side of the middle.</summary>
        static Vector2[] Lane(float half) => Box(-55, 55, -half, half);
        /// <summary>A lane that opens into a round end where the cup is (Ice Cream Hill's shape).</summary>
        static Vector2[] Spoon() => new[] { P(-55, -10), P(-5, -10), P(12, -26), P(44, -26), P(55, -12), P(55, 12), P(44, 26), P(12, 26), P(-5, 10), P(-55, 10) };
        /// <summary>The Clown's shape: a narrow lane into a wide room.</summary>
        static Vector2[] Keyhole() => new[] { P(-55, -9), P(8, -9), P(20, -24), P(46, -24), P(55, -12), P(55, 12), P(46, 24), P(20, 24), P(8, 9), P(-55, 9) };
        /// <summary>Bank Shot's dog-leg, and the same turned over.</summary>
        static Vector2[] DogLeg(bool flip = false)
        {
            float k = flip ? -1f : 1f;
            return new[] { P(-55, -30 * k), P(20.5f, -30 * k), P(35, -15.5f * k), P(35, 30 * k), P(17, 30 * k), P(17, -12 * k), P(-55, -12 * k) };
        }
        static Vector2[] DogLegWay(bool flip = false) => new[] { P(-47, flip ? 21 : -21), P(26, flip ? 21 : -21), P(26, flip ? -22 : 22) };
        static Vector2[] Octagon() => new[] { P(-40, -22), P(40, -22), P(55, -8), P(55, 8), P(40, 22), P(-40, 22), P(-55, 8), P(-55, -8) };

        static GolfRect R(float x0, float x1, float z0, float z1) => new GolfRect(x0, x1, z0, z1);
        static GolfOval O(float x, float z, float rx, float rz) => new GolfOval(x, z, rx, rz);
        static GolfBumper B(float x, float z, float r = 4f) => new GolfBumper { X = x, Z = z, R = r };
        static GolfBumper Foot(float x, float z, float r) => new GolfBumper { X = x, Z = z, R = r, Solid = true };

        /// <summary>A kerb across a lane that runs along x, with a way through this wide either side of z.</summary>
        static GolfSeg[] Slot(float x, float lane, float half, float z = 0f) => new[] { S(x, -lane, x, z - half), S(x, z + half, x, lane) };
        static GolfSeg[] Join(params GolfSeg[][] sets)
        {
            var all = new System.Collections.Generic.List<GolfSeg>();
            foreach (GolfSeg[] set in sets) all.AddRange(set);
            return all.ToArray();
        }

        /// <summary>A door in a Slot: open for part of every period.</summary>
        static GolfGate Door(GolfGateKind kind, float x, float half, float period, float open, float shift = 0f, float z = 0f, string says = null)
            => new GolfGate { Kind = kind, At = P(x, z), Line = S(x, z - half, x, z + half), Period = period, Open = open, Shift = shift, Says = says };

        static GolfZone Zone(GolfZoneLook look, GolfRect rect, float pushX = 0f, float pushZ = 0f, float grip = 1f, float period = 0f, bool flip = false)
            => new GolfZone { Look = look, Rect = rect, Push = P(pushX, pushZ), Grip = grip, Period = period, Flip = flip };

        static GolfHill Bowl(float x, float z, float r, float push = 80f, bool well = false) => new GolfHill { X = x, Z = z, R = r, Height = -1f, Push = push, Well = well };

        /// <summary>One way in, one way out, whatever the pace.</summary>
        static GolfPipe Pipe(GolfPipeLook look, Vector2 from, Vector2 to, Vector2 dir, float speed, string says, float inR = 3.2f, bool fly = false)
            => new GolfPipe { Look = look, In = from, InR = inR, Out = new[] { to }, Dir = new[] { dir }, UpTo = new[] { float.MaxValue }, Speed = new[] { speed }, Says = new[] { says }, Fly = fly };

        /// <summary>A way in whose way out is picked by pace: soft, right, firm. The route's point is 12 past the way in,
        /// so the right pace arrives at about 36.</summary>
        static GolfPipe Paced(GolfPipeLook look, Vector2 from, Vector2[] to, Vector2[] dir, float[] speed, string[] says, bool fly = false)
            => new GolfPipe { Look = look, In = from, InR = 3.2f, Out = to, Dir = dir, UpTo = new[] { 26f, 44f, float.MaxValue }, Speed = speed, Says = says, Fly = fly };

        static GolfMover Mover(GolfMoverLook look, float ax, float az, float bx, float bz, float period, float r = 3f, float shift = 0f, bool loop = false, string says = null)
            => new GolfMover { Look = look, A = P(ax, az), B = P(bx, bz), Period = period, R = r, Shift = shift, Loop = loop, Says = says ?? Said(look) };

        static string Said(GolfMoverLook look)
        {
            switch (look)
            {
                case GolfMoverLook.Barrel: return "Off a barrel";
                case GolfMoverLook.Snowball: return "Hit by a snowball";
                case GolfMoverLook.Ghost: return "A ghost got it";
                case GolfMoverLook.Rover: return "Off the rover";
                case GolfMoverLook.Rock: return "Off a rock";
                case GolfMoverLook.Comet: return "Hit by the comet";
                case GolfMoverLook.Shot: return "Hit by a cannonball";
                case GolfMoverLook.Zamboni: return "Off the ice machine";
                case GolfMoverLook.Bumper: return "Off a bumper";
                default: return "Off a crab";
            }
        }

        static readonly Vector2 East = new Vector2(1, 0), West = new Vector2(-1, 0);

        // ── Tiki Falls ──────────────────────────────────────────────────────

        public static readonly GolfPark TikiFalls = new GolfPark
        {
            Theme = GolfTheme.Tiki, Tags = "Currents · Falls · Lava",
            Name = "Tiki Falls",
            Blurb = "A jungle lagoon that climbs to a volcano. Rivers carry the ball, a waterfall hides a cup, and the back nine swaps water for lava.",
            Nines = new[] { "The Lagoon", "The Volcano" },
            Holes = new[]
            {
                // ── The Lagoon ──
                new GolfHole
                {
                    Name = "Bamboo Alley", Par = 2, Hook = "A narrow straight between bamboo kerbs.",
                    Outline = Lane(7), Way = new[] { P(-46, 0), P(40, 0) },
                },
                // Two stretches of open lagoon. A ball with the pace to have rolled across carries each.
                new GolfHole
                {
                    Name = "Stepping Stones", Par = 3, Hook = "Felt islands across the lagoon. Carry the water twice.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(0, 0), P(46, 0) },
                    Gaps = new[] { R(-22, -10, -12, 12), R(10, 22, -12, 12) },
                },
                // A kerb shuts the low side of the green. The log goes through it and rolls the ball to the cup.
                new GolfHole
                {
                    Name = "Log Flume", Par = 2, Hook = "A hollow log is the short cut. Reach it and it does the rest.",
                    Outline = Box(-55, 55, -22, 22), Way = new[] { P(-46, -12), P(-4, -12), P(40, -12) },
                    Walls = new[] { S(0, -22, 0, 6) },
                    Pipes = new[] { Pipe(GolfPipeLook.Log, P(-4, -12), P(6, -12), East, 55f, "Through the log!") },
                },
                // The river runs across the lane. The line bends upstream to allow for it.
                new GolfHole
                {
                    Name = "Lazy River", Par = 3, Hook = "The current carries the ball downstream. The line allows for it.",
                    Outline = Box(-55, 55, -20, 20), Way = new[] { P(-46, 0), P(44, 0) },
                    Zones = new[] { Zone(GolfZoneLook.River, R(-12, 12, -20, 20), 0, -40) },
                },
                // Three idols in a wall. The middle mouth is a pipe to the cup; the others spit the ball back.
                new GolfHole
                {
                    Name = "Tiki Heads", Par = 3, Hook = "Three idols. The middle mouth is a pipe to the cup.",
                    Outline = Box(-55, 55, -16, 16), Way = new[] { P(-46, 0), P(-1, 0), P(44, 0) },
                    Walls = new[] { S(2.5f, -16, 2.5f, 16) },
                    Pipes = new[]
                    {
                        Pipe(GolfPipeLook.Idol, P(-1, 0), P(30, 0), East, 37f, "The idol sent it to the cup!", 3f),
                        Pipe(GolfPipeLook.Idol, P(-1, -10), P(-30, -10), West, 18f, "The idol spat it back", 3f),
                        Pipe(GolfPipeLook.Idol, P(-1, 10), P(-30, 10), West, 18f, "The idol spat it back", 3f),
                    },
                },
                new GolfHole
                {
                    Name = "Rope Bridge", Par = 3, Hook = "A plank's width over the water. Line is everything.",
                    Outline = Lane(14), Way = new[] { P(-46, 0), P(0, 0), P(46, 0) },
                    Sea = new[] { R(-20, 20, -14, -4), R(-20, 20, 4, 14) },
                },
                // The whole green leans toward the camera. Not so hard that a ball cannot stop on it.
                new GolfHole
                {
                    Name = "Monsoon", Par = 3, Hook = "The whole green drains to one side.",
                    Outline = Box(-55, 55, -18, 18), Way = new[] { P(-46, 4), P(44, 4) },
                    Zones = new[] { Zone(GolfZoneLook.Slope, R(-55, 55, -18, 18), 0, -28) },
                },
                new GolfHole
                {
                    Name = "Hidden Temple", Par = 4, Hook = "Two rooms. The door opens on the drum.",
                    Outline = Box(-55, 55, -20, 20), Way = new[] { P(-46, -10), P(-12, 8), P(20, 8), P(44, -10) },
                    Walls = Slot(0, 20, 4.5f, 8),
                    Gates = new[] { Door(GolfGateKind.Door, 0, 4.5f, 3f, 0.5f, 0f, 8) },
                },
                new GolfHole
                {
                    Name = "The Falls", Par = 3, Hook = "The cup is behind the waterfall. Go when the curtain parts.",
                    Outline = Box(-55, 55, -16, 16), Way = new[] { P(-46, 0), P(8, 0), P(42, 0) },
                    Gates = new[] { new GolfGate { Kind = GolfGateKind.Curtain, At = P(24, 0), Line = S(24, -15, 24, 15), Period = 4f, Open = 0.5f, Says = "The falls sent it back" } },
                },

                // ── The Volcano ──
                new GolfHole
                {
                    Name = "Ash Field", Par = 3, Hook = "Ash as far as you can see, and one firm path.",
                    Outline = Box(-55, 55, -22, 22), Way = new[] { P(-46, 0), P(0, 0), P(44, 0) },
                    Sand = new[] { O(0, 14, 50, 9), O(0, -14, 50, 9) },
                },
                // The Helter Skelter, in rock: soft drops out the back, right comes out by the cup, firm comes straight back.
                new GolfHole
                {
                    Name = "Lava Tubes", Par = 3, Hook = "Three tubes. Pace picks one; only one comes out by the cup.",
                    Outline = Box(-46, 55, -22, 22), Way = new[] { P(-36, 12), P(3, 12), P(44, -14) },
                    Bumpers = new[] { Foot(0, 12, 7) }, Lava = true,
                    Pipes = new[] { new GolfPipe
                    {
                        Look = GolfPipeLook.Tower, In = P(-9, 12), InR = 3f,
                        Out = new[] { P(10.5f, 12), P(16, -14), P(-12.5f, 12) }, Dir = new[] { East, East, West },
                        UpTo = new[] { 26f, 44f, float.MaxValue }, Speed = new[] { 14f, 51.8f, 50f }, Scaled = 1, BestIn = 35.9f,
                        Says = new[] { "Too soft: the near tube", "The far tube, by the cup!", "Too firm: straight back out" },
                    } },
                },
                // Three legs up the slope, through the gap at the end of each kerb.
                new GolfHole
                {
                    Name = "Switchback", Par = 4, Hook = "Zig-zag up the slope, each leg uphill.",
                    Outline = Box(-55, 55, -28, 28), Way = new[] { P(-46, -19), P(43, -10), P(-43, 10), P(46, 19) },
                    Walls = new[] { S(-55, -9, 30, -9), S(-30, 9, 55, 9) },
                    Zones = new[] { Zone(GolfZoneLook.Slope, R(-55, 55, -28, 28), 0, -12) },
                },
                new GolfHole
                {
                    Name = "Obsidian", Par = 2, Hook = "Black glass. A miss rolls twice as far.",
                    Outline = Lane(10), Way = new[] { P(-46, 0), P(40, 0) }, Grip = 0.5f,
                    Zones = new[] { Zone(GolfZoneLook.Glass, R(-55, 55, -10, 10)) },
                },
                new GolfHole
                {
                    Name = "Vent", Par = 3, Hook = "Steam vents puff the ball along on the beat.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(46, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Vent, R(-24, -12, -12, 12), 70, 0, 1f, 2f), Zone(GolfZoneLook.Vent, R(8, 20, -12, 12), 70, 0, 1f, 2f) },
                },
                new GolfHole
                {
                    Name = "Rim Walk", Par = 3, Hook = "Round the crater's edge, with lava inside it.",
                    Outline = Box(-55, 55, -28, 28), Way = new[] { P(-46, -6), P(0, 21), P(46, -6) },
                    Water = new[] { O(0, -6, 26, 17) }, Lava = true,
                },
                new GolfHole
                {
                    Name = "Magma Flow", Par = 4, Hook = "A lava channel wanders across the lane.",
                    Outline = Lane(14), Way = new[] { P(-46, 0), P(-12, 9), P(14, -9), P(46, 0) },
                    Water = new[] { O(-12, -6, 5, 10), O(14, 6, 5, 10) }, Lava = true,
                },
                new GolfHole
                {
                    Name = "The Offering", Par = 2, Hook = "Reach the stone bowl and it funnels in.",
                    Outline = Spoon(), Way = new[] { P(-46, 0), P(34, 0) },
                    Hills = new[] { Bowl(34, 0, 14) },
                },
                new GolfHole
                {
                    Name = "Eruption", Par = 4, Hook = "Up the cone to a cup at the top. Short rolls all the way back.",
                    Outline = Spoon(), Way = new[] { P(-46, 0), P(-4, 0), P(30, 0) },
                    Hills = new[] { new GolfHill { X = 30, Z = 0, R = 22, Height = 7f, Push = 110f } }, Lava = true,
                    Water = new[] { O(14, -21, 5, 2.5f), O(46, 18, 4, 3) },
                },
            },
        };

        // ── Neon Arcade ─────────────────────────────────────────────────────

        public static readonly GolfPark NeonArcade = new GolfPark
        {
            Theme = GolfTheme.Neon, Tags = "Bumpers · Warps · Boosters",
            Name = "Neon Arcade",
            Blurb = "Blacklight golf inside a pinball table. Bumpers kick, portals swallow the ball and speed strips fire it down the lane.",
            Nines = new[] { "Player One", "Bonus Round" },
            Holes = new[]
            {
                // ── Player One ──
                new GolfHole
                {
                    Name = "Insert Coin", Par = 2, Hook = "Straight through a slot one ball wide.",
                    Outline = Lane(10), Way = new[] { P(-46, 0), P(42, 0) },
                    Walls = Slot(0, 10, 4f),
                },
                new GolfHole
                {
                    Name = "Multiball", Par = 3, Hook = "Three bumpers beside the line, and a funnel to the cup.",
                    Outline = new[] { P(-55, -24), P(10, -24), P(34, -8), P(55, -8), P(55, 8), P(34, 8), P(10, 24), P(-55, 24) },
                    Way = new[] { P(-46, 0), P(47, 0) },
                    Bumpers = new[] { B(-10, -7), B(6, 7), B(22, -7) },
                },
                // A kerb cuts the green in two. The portal is the only way across, and it sends the ball at the cup.
                new GolfHole
                {
                    Name = "Warp Zone", Par = 2, Hook = "Two greens, one portal. In here, out there.",
                    Outline = Box(-55, 55, -22, 22), Way = new[] { P(-46, -10), P(-12, -10), P(40, 10) },
                    Walls = new[] { S(0, -22, 0, 22) },
                    Pipes = new[] { Pipe(GolfPipeLook.Portal, P(-12, -10), P(12, 10), East, 50f, "Warped!") },
                },
                new GolfHole
                {
                    Name = "Flippers", Par = 3, Hook = "Two flippers flap on the beat. Thread them both.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(-24, 0), P(46, 0) },
                    Walls = Join(Slot(-8, 12, 4.5f), Slot(14, 12, 4.5f)),
                    Gates = new[] { Door(GolfGateKind.Door, -8, 4.5f, 2.4f, 0.5f, 0f, 0f, "A flipper sent it back"), Door(GolfGateKind.Door, 14, 4.5f, 2.4f, 0.5f, 1.2f, 0f, "A flipper sent it back") },
                },
                new GolfHole
                {
                    Name = "Speed Strip", Par = 2, Hook = "The strip fires any ball that touches it. The line allows for it.",
                    Outline = Lane(10), Way = new[] { P(-46, 0), P(42, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Boost, R(-20, 0, -10, 10), 90, 0) },
                },
                new GolfHole
                {
                    Name = "Snake", Par = 4, Hook = "A long corridor of turns.",
                    Outline = Box(-55, 55, -28, 28), Way = new[] { P(-40, -18), P(-24, 14), P(10, -14), P(40, 16) },
                    Walls = new[] { S(-20, -28, -20, 2), S(15, -2, 15, 28) },
                },
                // One leg, the length of the lane: a putt with the pace to reach the cup goes through the bricks.
                new GolfHole
                {
                    Name = "Brick Wall", Par = 3, Hook = "A firm putt breaks through. A soft one stops at the bricks.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(46, 0) },
                    Gates = new[] { new GolfGate { Kind = GolfGateKind.Bricks, At = P(0, 0), Line = S(0, -11, 0, 11), Need = 40f, Says = "Not hard enough for the bricks" } },
                },
                new GolfHole
                {
                    Name = "Spinner", Par = 3, Hook = "A turning cross in the middle of the lane.",
                    Outline = Lane(14), Way = new[] { P(-46, -8), P(46, -8) },
                    Spinners = new[] { new GolfSpinner { X = 0, Z = 0, R = 10, Arms = 4, Period = 4f } },
                },
                new GolfHole
                {
                    Name = "High Score", Par = 3, Hook = "Rings of light round the cup. Reach them and it rolls in.",
                    Outline = Spoon(), Way = new[] { P(-46, 0), P(30, 0) },
                    Bumpers = new[] { B(-22, -5.5f, 3), B(-30, 5.5f, 3) },
                    Hills = new[] { Bowl(30, 0, 16, 80f, true) },
                },

                // ── Bonus Round ──
                new GolfHole
                {
                    Name = "Level Up", Par = 3, Hook = "Three steps up, a ramp at each.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(10, 0), P(46, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Slope, R(-28, -20, -12, 12), -45, 0), Zone(GolfZoneLook.Slope, R(-4, 4, -12, 12), -45, 0), Zone(GolfZoneLook.Slope, R(22, 30, -12, 12), -45, 0) },
                },
                new GolfHole
                {
                    Name = "Laser Grid", Par = 3, Hook = "Beams switch on and off. A lit one sends it back.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(-4, 0), P(46, 0) },
                    Gates = new[]
                    {
                        new GolfGate { Kind = GolfGateKind.Laser, At = P(-14, 0), Line = S(-14, -11, -14, 11), Period = 3f, Open = 0.5f, Says = "A laser sent it back" },
                        new GolfGate { Kind = GolfGateKind.Laser, At = P(6, 0), Line = S(6, -11, 6, 11), Period = 3f, Open = 0.5f, Shift = 1f, Says = "A laser sent it back" },
                        new GolfGate { Kind = GolfGateKind.Laser, At = P(26, 0), Line = S(26, -11, 26, 11), Period = 3f, Open = 0.5f, Shift = 2f, Says = "A laser sent it back" },
                    },
                },
                new GolfHole
                {
                    Name = "Tilt", Par = 3, Hook = "The floor leans one way, then the other.",
                    Outline = Lane(16), Way = new[] { P(-46, 0), P(0, 0), P(46, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Tilt, R(-55, 55, -16, 16), 0, 38, 1f, 5f, true) },
                },
                // Three rooms. Each portal throws the ball at the next, and the last throws it at the cup.
                new GolfHole
                {
                    Name = "Wormhole", Par = 2, Hook = "A chain of portals. Reach the first and ride them all.",
                    Outline = Box(-55, 55, -24, 24), Way = new[] { P(-46, -12), P(-26, -12), P(44, -12) },
                    Walls = new[] { S(-18, -24, -18, 24), S(18, -24, 18, 24) },
                    Pipes = new[]
                    {
                        Pipe(GolfPipeLook.Portal, P(-26, -12), P(-12, 12), East, 46f, "Warped!"),
                        Pipe(GolfPipeLook.Portal, P(10, 12), P(26, -12), East, 40f, "Through the wormhole!"),
                    },
                },
                new GolfHole
                {
                    Name = "Ghost Maze", Par = 4, Hook = "Four ghosts patrol the corridors.",
                    Outline = Box(-55, 55, -28, 28), Way = new[] { P(-40, 18), P(-24, -14), P(10, 14), P(40, -16) },
                    Walls = new[] { S(-20, -2, -20, 28), S(15, -28, 15, 2) },
                    Movers = new[]
                    {
                        Mover(GolfMoverLook.Ghost, -46, 2, -28, 2, 3.4f), Mover(GolfMoverLook.Ghost, -8, -22, -8, 20, 4.2f, 3f, 1f),
                        Mover(GolfMoverLook.Ghost, 26, -20, 26, 20, 3.6f, 3f, 2f), Mover(GolfMoverLook.Ghost, 30, -6, 50, -6, 3f, 3f, 0.5f),
                    },
                },
                new GolfHole
                {
                    Name = "Claw", Par = 3, Hook = "The claw drops the ball where your pace says.",
                    Outline = Box(-55, 55, -16, 16), Way = new[] { P(-46, 0), P(2, 0), P(40, 0) },
                    Pipes = new[] { Paced(GolfPipeLook.Claw, P(-10, 0), new[] { P(8, -10), P(30, 0), P(50, 10) }, new[] { East, East, West }, new[] { 6f, 30f, 6f },
                        new[] { "Too soft: the claw dropped it short", "The claw set it down by the cup", "Too firm: the claw carried it long" }, true) },
                },
                new GolfHole
                {
                    Name = "Turbo", Par = 2, Hook = "A booster, then the loop. The line allows for both.",
                    Outline = Lane(9), Way = new[] { P(-46, 0), P(44, 0) },
                    Walls = new[] { S(-12, -9, -3, -3.6f), S(-12, 9, -3, 3.6f), S(3, -3.6f, 12, -9), S(3, 3.6f, 12, 9) },
                    Unseen = new[] { S(-3, -3.6f, 3, -3.6f), S(-3, 3.6f, 3, 3.6f) },
                    Loop = new GolfLoop { X = 0, Z = 0, R = 8, Need = 45 },
                    Zones = new[] { Zone(GolfZoneLook.Boost, R(-34, -18, -9, 9), 80, 0) },
                },
                new GolfHole
                {
                    Name = "Boss Fight", Par = 4, Hook = "A wheel of bumpers turns round the cup.",
                    Outline = Box(-55, 55, -24, 24), Way = new[] { P(-46, 0), P(-6, 0), P(28, 0) },
                    Movers = new[]
                    {
                        new GolfMover { Look = GolfMoverLook.Bumper, A = P(28, 0), B = P(13, 0f), R = 3, Period = 6f, Orbit = true, Says = "Off a bumper" },
                        new GolfMover { Look = GolfMoverLook.Bumper, A = P(28, 0), B = P(13, 0.25f), R = 3, Period = 6f, Orbit = true, Says = "Off a bumper" },
                        new GolfMover { Look = GolfMoverLook.Bumper, A = P(28, 0), B = P(13, 0.5f), R = 3, Period = 6f, Orbit = true, Says = "Off a bumper" },
                        new GolfMover { Look = GolfMoverLook.Bumper, A = P(28, 0), B = P(13, 0.75f), R = 3, Period = 6f, Orbit = true, Says = "Off a bumper" },
                    },
                },
                new GolfHole
                {
                    Name = "Game Over", Par = 3, Hook = "Up the middle and through the last door before it shuts.",
                    Outline = Keyhole(), Way = new[] { P(-46, 0), P(10, 0), P(40, 0) },
                    Walls = new[] { S(26, -24, 26, -5), S(26, 5, 26, 24) },
                    Gates = new[] { Door(GolfGateKind.Door, 26, 5f, 2.4f, 0.5f) },
                },
            },
        };

        // ── Black Diamond ───────────────────────────────────────────────────

        public static readonly GolfPark BlackDiamond = new GolfPark
        {
            Theme = GolfTheme.Diamond, Tags = "Ice · Jumps · Snowballs",
            Name = "Black Diamond",
            Blurb = "A ski resort in miniature. Ice halves the grip, snowbanks kill the bounce and the back nine runs downhill. Pace is the whole game here.",
            Nines = new[] { "Bunny Slope", "Black Run" },
            Holes = new[]
            {
                // ── Bunny Slope ──
                new GolfHole
                {
                    Name = "First Tracks", Par = 2, Hook = "Straight and downhill.",
                    Outline = Lane(10), Way = new[] { P(-46, 0), P(40, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Slope, R(-55, 55, -10, 10), 25, 0) },
                },
                new GolfHole
                {
                    Name = "Ice Rink", Par = 3, Hook = "Sheet ice from boards to boards. A miss runs twice as far.",
                    Outline = Octagon(), Way = new[] { P(-46, 0), P(0, -12), P(46, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Ice, R(-36, 36, -17, 17), 0, 0, 0.5f) },
                    Bumpers = new[] { B(0, 0) },
                },
                new GolfHole
                {
                    Name = "Slalom", Par = 3, Hook = "Red gate, blue gate, red gate.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(0, 0), P(46, 0) },
                    Walls = new[] { S(-20, -12, -20, -5), S(2, 5, 2, 12), S(24, -12, 24, -5) },
                    Flags = true,
                },
                new GolfHole
                {
                    Name = "Snowbank", Par = 3, Hook = "Soft walls: nothing bounces, so no bank shots.",
                    Outline = DogLeg(), Way = DogLegWay(), Keep = 0.15f,
                },
                // The ravine runs across the lane. A chair carries the ball over, when one is at the gate.
                new GolfHole
                {
                    Name = "Chairlift", Par = 3, Hook = "A chair carries the ball over the ravine when one arrives.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(-6, 0), P(44, 0) },
                    Walls = new[] { S(-16.5f, -12, -16.5f, -4.5f), S(-16.5f, 4.5f, -16.5f, 12), S(16.5f, -12, 16.5f, -4.5f), S(16.5f, 4.5f, 16.5f, 12) },
                    Sea = new[] { R(-14, 14, -12, 12) }, Wet = "In the ravine", WetTitle = "IN THE RAVINE",
                    Gates = new[] { new GolfGate { Kind = GolfGateKind.Door, At = P(-17.4f, 0), Line = S(-17.4f, -4.5f, -17.4f, 4.5f), Period = 4f, Open = 0.5f, Says = "No chair at the gate" } },
                    Pipes = new[] { Pipe(GolfPipeLook.Chair, P(-13.5f, 0), P(18.5f, 0), East, 22f, "Over on the chairlift!", 4.5f, true) },
                },
                new GolfHole
                {
                    Name = "Curling", Par = 2, Hook = "The cup is the button. Die it in the house.",
                    Outline = Lane(13), Way = new[] { P(-46, 0), P(36, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Ice, R(-55, 55, -13, 13), 0, 0, 0.5f) },
                    Hills = new[] { Bowl(36, 0, 12, 50f, true) },
                },
                new GolfHole
                {
                    Name = "Moguls", Par = 3, Hook = "A field of bumps that push the ball about.",
                    Outline = Box(-55, 55, -18, 18), Way = new[] { P(-46, 0), P(46, 0) },
                    Hills = new[]
                    {
                        new GolfHill { X = -20, Z = -7, R = 8, Height = 2.5f, Push = 70f }, new GolfHill { X = -4, Z = 8, R = 8, Height = 2.5f, Push = 70f },
                        new GolfHill { X = 12, Z = -7, R = 8, Height = 2.5f, Push = 70f }, new GolfHill { X = 28, Z = 8, R = 7, Height = 2.2f, Push = 70f },
                    },
                },
                new GolfHole
                {
                    Name = "Frozen Pond", Par = 3, Hook = "Stop on the thin ice and it cracks: one stroke.",
                    Outline = Box(-55, 55, -18, 18), Way = new[] { P(-46, 0), P(-26, 0), P(46, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Ice, R(-18, 18, -12, 12), 0, 0, 0.5f) },
                    Trap = O(0, 0, 18, 12), TrapSays = "The ice cracked",
                },
                // The lodge is a box of kerbs with a door. In at the door, out by the hearth, rolling at the cup.
                new GolfHole
                {
                    Name = "Lodge Fire", Par = 3, Hook = "In through the lodge door, out by the hearth.",
                    Outline = Box(-55, 55, -18, 18), Way = new[] { P(-46, 0), P(-3, 0), P(44, 10) },
                    Unseen = new[] { S(-3, -7, 11, -7), S(11, -7, 11, 7), S(11, 7, -3, 7), S(-3, -7, -3, -3.5f), S(-3, 3.5f, -3, 7) },
                    Pipes = new[] { Pipe(GolfPipeLook.Lodge, P(-3, 0), P(26, 10), East, 40f, "Out by the hearth!") },
                },

                // ── Black Run ──
                new GolfHole
                {
                    Name = "Ski Jump", Par = 3, Hook = "Down the ramp and over the gap.",
                    Outline = Lane(10), Way = new[] { P(-46, 0), P(40, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Slope, R(-36, -12, -10, 10), 35, 0) },
                    Gaps = new[] { R(-8, 10, -10, 10) }, Wet = "In the gap", WetTitle = "SHORT OF THE LANDING",
                },
                new GolfHole
                {
                    Name = "Half Pipe", Par = 3, Hook = "Banked walls swing the ball back to the middle.",
                    Outline = Lane(16), Way = new[] { P(-46, 0), P(0, 0), P(46, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Slope, R(-30, 30, 4, 16), 0, -60), Zone(GolfZoneLook.Slope, R(-30, 30, -16, -4), 0, 60) },
                },
                new GolfHole
                {
                    Name = "Avalanche", Par = 4, Hook = "Snowballs roll across the lane on the beat.",
                    Outline = Lane(14), Way = new[] { P(-46, 0), P(-5, 0), P(17, 0), P(46, 0) },
                    Movers = new[]
                    {
                        Mover(GolfMoverLook.Snowball, -16, 16, -16, -16, 2.2f, 3.5f, 0f, true), Mover(GolfMoverLook.Snowball, 6, 16, 6, -16, 2.8f, 3.5f, 0.7f, true),
                        Mover(GolfMoverLook.Snowball, 28, 16, 28, -16, 2.5f, 3.5f, 1.4f, true),
                    },
                },
                new GolfHole
                {
                    Name = "Ice Cave", Par = 3, Hook = "A tunnel of ice, slick all the way round the bend.",
                    Outline = DogLeg(true), Way = DogLegWay(true), Grip = 0.5f,
                },
                new GolfHole
                {
                    Name = "Crevasse", Par = 3, Hook = "A crack in the glacier. Carry it.",
                    Outline = Lane(10), Way = new[] { P(-46, 0), P(40, 0) },
                    Gaps = new[] { R(-4, 10, -10, 10) }, Wet = "In the crevasse", WetTitle = "IN THE CREVASSE",
                },
                new GolfHole
                {
                    Name = "Yeti", Par = 3, Hook = "One arm swats the lane. Go while it is raised.",
                    Outline = Lane(14), Way = new[] { P(-46, 0), P(-8, 0), P(44, 0) },
                    Walls = Slot(10, 14, 5f),
                    Gates = new[] { Door(GolfGateKind.Yeti, 10, 5f, 3.5f, 0.5f, 0f, 0f, "The yeti swatted it back") },
                },
                new GolfHole
                {
                    Name = "Tree Run", Par = 4, Hook = "A forest of pines, each one a bumper.",
                    Outline = Box(-55, 55, -22, 22), Way = new[] { P(-46, 0), P(-12, -3), P(18, 3), P(46, 4) },
                    Bumpers = new[] { B(-26, 4, 3), B(-14, -12, 3), B(-4, 8, 3), B(8, -6, 3), B(18, 12, 3), B(28, -2, 3), B(-36, -12, 3), B(0, -18, 3), B(34, 14, 3) },
                },
                new GolfHole
                {
                    Name = "Zamboni", Par = 2, Hook = "Fresh ice, and the machine beside the line.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(42, 0) }, Grip = 0.5f,
                    Movers = new[] { Mover(GolfMoverLook.Zamboni, -20, 7.5f, 30, 7.5f, 6f, 4f) },
                },
                new GolfHole
                {
                    Name = "Après", Par = 3, Hook = "Downhill to the hot tub. Reach it and it funnels in.",
                    Outline = Spoon(), Way = new[] { P(-46, 0), P(30, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Slope, R(-50, 0, -10, 10), 25, 0) },
                    Hills = new[] { Bowl(30, 0, 16) },
                },
            },
        };

        // ── Dead Man's Cove ─────────────────────────────────────────────────

        public static readonly GolfPark DeadMansCove = new GolfPark
        {
            Theme = GolfTheme.Cove, Tags = "Cannons · Whirlpools · Tides",
            Name = "Dead Man's Cove",
            Blurb = "A pirate harbour at night. The ball is fired from a cannon, held by a whirlpool and chased by the tide, and the 18th hides the cup in a treasure chest.",
            Nines = new[] { "The Shallows", "The Black Tide" },
            Holes = new[]
            {
                // ── The Shallows ──
                new GolfHole
                {
                    Name = "Gangplank", Par = 2, Hook = "One plank over the water. Keep it straight.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(42, 0) },
                    Sea = new[] { R(-30, 30, -12, -4), R(-30, 30, 4, 12) },
                },
                new GolfHole
                {
                    Name = "Crow's Nest", Par = 3, Hook = "Into the mast, down to the deck.",
                    Outline = Box(-55, 55, -18, 18), Way = new[] { P(-46, -8), P(-9.5f, -8), P(42, 8) },
                    Bumpers = new[] { Foot(-4, -8, 4) },
                    Pipes = new[] { Pipe(GolfPipeLook.Mast, P(-9.5f, -8), P(24, 8), East, 40f, "Down the mast!", 3f) },
                },
                new GolfHole
                {
                    Name = "Cannon", Par = 3, Hook = "Roll into the breech. Pace sets how far it fires.",
                    Outline = Lane(14), Way = new[] { P(-46, 0), P(-8, 0), P(40, 0) },
                    Sea = new[] { R(-6, 2, -14, 14) },
                    Pipes = new[] { Paced(GolfPipeLook.Cannon, P(-20, 0), new[] { P(8, 0), P(30, 0), P(50, 0) }, new[] { East, East, West }, new[] { 8f, 30f, 4f },
                        new[] { "A damp squib", "Fired at the cup!", "Too firm: fired over the green" }, true) },
                },
                new GolfHole
                {
                    Name = "Barrels", Par = 3, Hook = "Barrels roll across the deck.",
                    Outline = Lane(14), Way = new[] { P(-46, 0), P(-2, 0), P(46, 0) },
                    Movers = new[]
                    {
                        Mover(GolfMoverLook.Barrel, -14, 16, -14, -16, 2.6f, 3.2f, 0f, true), Mover(GolfMoverLook.Barrel, 10, -16, 10, 16, 3.1f, 3.2f, 0.8f, true),
                        Mover(GolfMoverLook.Barrel, 30, 16, 30, -16, 2.3f, 3.2f, 1.5f, true),
                    },
                },
                new GolfHole
                {
                    Name = "The Wheel", Par = 3, Hook = "The ship's wheel turns in the lane.",
                    Outline = Lane(13), Way = new[] { P(-46, -6), P(46, -6) },
                    Spinners = new[] { new GolfSpinner { X = 0, Z = 0, R = 9, Arms = 6, Period = 6f } },
                },
                new GolfHole
                {
                    Name = "Powder Room", Par = 4, Hook = "A tight maze between the crates.",
                    Outline = Box(-55, 55, -22, 22), Way = new[] { P(-46, -8), P(-12, 8), P(10, -14), P(46, 8) },
                    Walls = new[] { S(-22, -22, -22, 0), S(0, 0, 0, 22), S(22, 0, 22, 22) },
                },
                new GolfHole
                {
                    Name = "Tide Pool", Par = 3, Hook = "The tide covers the lane, then leaves it.",
                    Outline = Box(-55, 55, -20, 20), Way = new[] { P(-46, 0), P(-24, 0), P(46, 0) },
                    Tides = new[] { new GolfTide { Rect = R(-12, 12, -20, 20), Period = 6f } },
                },
                new GolfHole
                {
                    Name = "Skull Rock", Par = 3, Hook = "In one eye, out the mouth. The other eye sends you back.",
                    Outline = Box(-55, 55, -18, 18), Way = new[] { P(-46, 0), P(-22, -8), P(0, -8), P(40, 0) },
                    Walls = new[] { S(2.8f, -18, 2.8f, 18) },
                    Pipes = new[]
                    {
                        Pipe(GolfPipeLook.Idol, P(0, -8), P(24, 0), East, 38f, "Out of the mouth!", 3f),
                        Pipe(GolfPipeLook.Idol, P(0, 8), P(-30, 8), West, 15f, "The wrong eye", 3f),
                    },
                },
                new GolfHole
                {
                    Name = "X Marks the Spot", Par = 2, Hook = "The cup sits in a cross of sand.",
                    Outline = Box(-55, 55, -16, 16), Way = new[] { P(-46, 0), P(34, 0) },
                    Sand = new[] { O(34, 10, 9, 4), O(34, -10, 9, 4), O(47, 0, 4, 6) },
                },

                // ── The Black Tide ──
                new GolfHole
                {
                    Name = "Broadside", Par = 3, Hook = "Three cannons fire across the lane in turn.",
                    Outline = Lane(14), Way = new[] { P(-46, 0), P(-5, 0), P(46, 0) },
                    Movers = new[]
                    {
                        Mover(GolfMoverLook.Shot, -16, 16, -16, -16, 3f, 2.2f, 0f, true), Mover(GolfMoverLook.Shot, 6, 16, 6, -16, 3f, 2.2f, 1f, true),
                        Mover(GolfMoverLook.Shot, 28, 16, 28, -16, 3f, 2.2f, 2f, true),
                    },
                },
                new GolfHole
                {
                    Name = "Kraken", Par = 4, Hook = "Tentacles rise and fall across the lane.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(-3, 0), P(46, 0) },
                    Gates = new[]
                    {
                        new GolfGate { Kind = GolfGateKind.Tentacle, At = P(-14, 0), Line = S(-14, -11, -14, 11), Period = 4f, Open = 0.55f, Says = "A tentacle sent it back" },
                        new GolfGate { Kind = GolfGateKind.Tentacle, At = P(8, 0), Line = S(8, -11, 8, 11), Period = 4f, Open = 0.55f, Shift = 1.3f, Says = "A tentacle sent it back" },
                        new GolfGate { Kind = GolfGateKind.Tentacle, At = P(30, 0), Line = S(30, -11, 30, 11), Period = 4f, Open = 0.55f, Shift = 2.6f, Says = "A tentacle sent it back" },
                    },
                },
                new GolfHole
                {
                    Name = "Rigging", Par = 3, Hook = "Up the net ramp to the top deck.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(40, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Slope, R(-20, 10, -12, 12), -35, 0) },
                },
                // The kerb shuts the straight way. The whirlpool at the end of it takes the ball and holds it in its middle.
                new GolfHole
                {
                    Name = "Davy Jones", Par = 3, Hook = "Give the ball to the whirlpool: it holds it round the wall.",
                    Outline = Box(-55, 55, -22, 22), Way = new[] { P(-44, -12), P(0, 14), P(44, -12) },
                    Walls = new[] { S(0, -22, 0, 3) },
                    Hills = new[] { Bowl(0, 14, 8, 70f, true) },
                },
                new GolfHole
                {
                    Name = "Mutiny", Par = 3, Hook = "The deck leans with the swell.",
                    Outline = Lane(15), Way = new[] { P(-46, 0), P(0, 0), P(46, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Tilt, R(-55, 55, -15, 15), 0, 34, 1f, 4f, true) },
                    Bumpers = new[] { B(-22, -9, 3), B(22, 9, 3) },
                },
                // The straight line is through the door that opens and shuts. The gap beside it is always open.
                new GolfHole
                {
                    Name = "Parley", Par = 2, Hook = "Two ways through: the gap, or the door on the ace line.",
                    Outline = Box(-55, 55, -18, 18), Way = new[] { P(-46, 8), P(42, 8) },
                    Walls = new[] { S(10, -18, 10, -13.5f), S(10, -4.5f, 10, 3.5f), S(10, 12.5f, 10, 18) },
                    Gates = new[] { Door(GolfGateKind.Door, 10, 4.5f, 3f, 0.4f, 0f, 8) },
                },
                new GolfHole
                {
                    Name = "Shipwreck", Par = 4, Hook = "Through the broken hull, one deck to the next.",
                    Outline = Box(-55, 55, -24, 24), Way = new[] { P(-44, -14), P(-20, 14), P(8, -12), P(44, 12) },
                    Walls = new[] { S(-10, -24, -10, 0), S(20, 0, 20, 24) },
                    Sand = new[] { O(-36, 18, 9, 3.5f), O(36, -18, 9, 3.5f) },
                },
                new GolfHole
                {
                    Name = "Walk the Plank", Par = 2, Hook = "The cup is at the end of it. Too firm is the sea.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(38, 0) },
                    Sea = new[] { R(10, 55, -12, -4.5f), R(10, 55, 4.5f, 12), R(43.5f, 55, -12, 12) },
                },
                new GolfHole
                {
                    Name = "Treasure", Par = 3, Hook = "Into the chest while the lid is up.",
                    Outline = Keyhole(), Way = new[] { P(-46, 0), P(10, 0), P(40, 0) },
                    Walls = new[] { S(26, -24, 26, -5), S(26, 5, 26, 24) },
                    Gates = new[] { Door(GolfGateKind.Lid, 26, 5f, 3f, 0.55f, 0f, 0f, "The lid was shut") },
                },
            },
        };

        // ── Lunar Links ─────────────────────────────────────────────────────

        public static readonly GolfPark LunarLinks = new GolfPark
        {
            Theme = GolfTheme.Lunar, Tags = "Low gravity · Wells · Airlocks", Grip = 0.7f,
            Name = "Lunar Links",
            Blurb = "A course on the Moon. The dust barely slows the ball, a moon's pull holds it, and the cup on 17 is a black hole. The hardest park.",
            Nines = new[] { "Tranquility", "Far Side" },
            Holes = new[]
            {
                // ── Tranquility ──
                new GolfHole
                {
                    Name = "Liftoff", Par = 2, Hook = "A launch rail fires the ball down the lane.",
                    Outline = Lane(10), Way = new[] { P(-46, 0), P(42, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Boost, R(-34, -14, -10, 10), 80, 0) },
                },
                new GolfHole
                {
                    Name = "Crater", Par = 3, Hook = "The cup is at the bottom. Reach the bowl and it does the rest.",
                    Outline = Box(-55, 55, -22, 22), Way = new[] { P(-46, 0), P(26, 0) },
                    Bumpers = new[] { B(-18, -6.5f, 3.5f), B(-6, 6.5f, 3.5f) },
                    Hills = new[] { Bowl(26, 0, 18, 70f) },
                },
                new GolfHole
                {
                    Name = "Low G", Par = 3, Hook = "A third of the grip. A miss runs on and on.",
                    Outline = DogLeg(), Way = DogLegWay(), Grip = 0.5f,
                },
                // Two doors, half a turn apart: never both open. The first leg stops between them.
                new GolfHole
                {
                    Name = "Airlock", Par = 3, Hook = "Two doors, never both open.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(4, 0), P(46, 0) },
                    Walls = Join(Slot(-6, 12, 4.5f), Slot(14, 12, 4.5f)),
                    Gates = new[] { Door(GolfGateKind.Door, -6, 4.5f, 4f, 0.45f, 0f, 0f, "The airlock was shut"), Door(GolfGateKind.Door, 14, 4.5f, 4f, 0.45f, 2f, 0f, "The airlock was shut") },
                },
                new GolfHole
                {
                    Name = "Slingshot", Par = 3, Hook = "Give the ball to the moon's pull: it holds it round the wall.",
                    Outline = Box(-55, 55, -22, 22), Way = new[] { P(-44, 12), P(0, -14), P(44, 12) },
                    Walls = new[] { S(0, -3, 0, 22) },
                    Hills = new[] { Bowl(0, -14, 8, 60f, true) },
                },
                new GolfHole
                {
                    Name = "Rover", Par = 3, Hook = "The rover drives back and forth across the line.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(46, 0) },
                    Movers = new[] { Mover(GolfMoverLook.Rover, -10, -8, 20, 8, 5f, 4f) },
                },
                new GolfHole
                {
                    Name = "Solar Array", Par = 4, Hook = "Panels stand in the way. Zig, then zag.",
                    Outline = Box(-55, 55, -24, 24), Way = new[] { P(-46, 10), P(0, -12), P(24, 12), P(46, 12) },
                    Walls = new[] { S(-14, 24, -14, 0), S(14, -24, 14, -4) },
                },
                new GolfHole
                {
                    Name = "Docking", Par = 4, Hook = "A turning ring with one gap. The cup is inside.",
                    Outline = Box(-55, 55, -22, 22), Way = new[] { P(-46, 0), P(4, 0), P(28, 0) },
                    Spinners = new[] { new GolfSpinner { X = 28, Z = 0, R = 12, Ring = true, Gap = 80f, Period = 7f } },
                },
                new GolfHole
                {
                    Name = "One Small Step", Par = 2, Hook = "A green the shape of a boot print.",
                    Outline = new[] { P(-50, -9), P(-14, -9), P(-8, -5), P(4, -5), P(12, -14), P(42, -14), P(52, -6), P(52, 6), P(42, 14), P(12, 14), P(4, 5), P(-8, 5), P(-14, 9), P(-50, 9) },
                    Way = new[] { P(-42, 0), P(40, 0) },
                },

                // ── Far Side ──
                new GolfHole
                {
                    Name = "Asteroid Belt", Par = 4, Hook = "Drifting rocks, each a bumper.",
                    Outline = Box(-55, 55, -18, 18), Way = new[] { P(-46, 0), P(-12, 0), P(22, 0), P(46, 0) },
                    Movers = new[]
                    {
                        Mover(GolfMoverLook.Rock, -26, -12, -22, 12, 9f, 3.5f), Mover(GolfMoverLook.Rock, -2, 12, 4, -12, 11f, 3.5f, 2f),
                        Mover(GolfMoverLook.Rock, 12, -12, 14, 12, 8f, 3.5f, 4f), Mover(GolfMoverLook.Rock, 34, 10, 36, -10, 10f, 3.5f, 1f),
                    },
                },
                new GolfHole
                {
                    Name = "Wormhole", Par = 3, Hook = "Pace decides which end you come out of.",
                    Outline = Box(-55, 55, -16, 16), Way = new[] { P(-46, 0), P(2, 0), P(40, 10) },
                    Pipes = new[] { Paced(GolfPipeLook.Portal, P(-10, 0), new[] { P(-30, -10), P(26, 10), P(50, -10) }, new[] { West, East, West }, new[] { 8f, 36f, 6f },
                        new[] { "Too soft: back where you started", "Out by the cup!", "Too firm: out at the far end" }) },
                },
                new GolfHole
                {
                    Name = "Zero G", Par = 3, Hook = "Nothing holds the ball on the strip: it keeps its pace.",
                    Outline = Lane(12), Way = new[] { P(-46, 0), P(46, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Glass, R(-20, 20, -12, 12), 0, 0, 0.05f) },
                },
                new GolfHole
                {
                    Name = "Binary", Par = 4, Hook = "Two wells. Each one holds the ball for the next stroke.",
                    Outline = Box(-55, 55, -22, 22), Way = new[] { P(-46, -8), P(-14, 8), P(14, -8), P(46, 8) },
                    Hills = new[] { Bowl(-14, 8, 8, 60f, true), Bowl(14, -8, 8, 60f, true) },
                },
                new GolfHole
                {
                    Name = "Comet", Par = 3, Hook = "It crosses once in a long while. Do not be there.",
                    Outline = Box(-55, 55, -16, 16), Way = new[] { P(-46, 0), P(0, 0), P(46, 0) },
                    Movers = new[] { Mover(GolfMoverLook.Comet, 70, 30, -70, -30, 8f, 5f, 0f, true) },
                },
                new GolfHole
                {
                    Name = "Mag Rail", Par = 2, Hook = "The rail carries the ball. The line allows for it.",
                    Outline = Lane(10), Way = new[] { P(-46, 0), P(42, 0) },
                    Zones = new[] { Zone(GolfZoneLook.Boost, R(-30, 10, -10, 10), 40, 0) },
                },
                new GolfHole
                {
                    Name = "Eclipse", Par = 3, Hook = "The lights go out as the ball rolls. Read the route first.",
                    Outline = DogLeg(true), Way = DogLegWay(true), Dark = true,
                },
                new GolfHole
                {
                    Name = "Black Hole", Par = 3, Hook = "Reach its pull and it takes the ball all the way in.",
                    Outline = new[] { P(-25, -28), P(25, -28), P(55, -10), P(55, 10), P(25, 28), P(-25, 28), P(-55, 10), P(-55, -10) },
                    Way = new[] { P(-46, 0), P(8, 0) },
                    Hills = new[] { Bowl(8, 0, 24, 90f, true) },
                },
                new GolfHole
                {
                    Name = "Re-entry", Par = 4, Hook = "A long way down, past the heat shields.",
                    Outline = new[] { P(-55, -30), P(-5.5f, -30), P(9, -15.5f), P(9, 12), P(55, 12), P(55, 30), P(5.5f, 30), P(-9, 15.5f), P(-9, -12), P(-55, -12) },
                    Way = new[] { P(-46, -21), P(0, -21), P(0, 21), P(46, 21) },
                    Zones = new[] { Zone(GolfZoneLook.Slope, R(-9, 9, -12, 12), 0, 18) },
                    Bumpers = new[] { B(-24, -26, 2.5f), B(24, 16, 2.5f) },
                },
            },
        };
    }
}
