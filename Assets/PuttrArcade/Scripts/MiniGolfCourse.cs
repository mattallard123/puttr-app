// Mini Golf: what a hole is made of, and the first park, The Boardwalk.
//
// A hole is data: an outline the felt fills, a route from tee to cup, and a list of pieces. MiniGolfMode raises
// it in 3D and plays it. Everything is on the plan: a Vector2 is (x, z), x across the screen and z away from
// the camera, four units to a foot. A hole fits in x -55..55, z -32..32, as Windmill's six do.
//
// The Boardwalk's first six holes are Windmill's six, unchanged.
using System.Collections.Generic;
using UnityEngine;

namespace PuttrArcade
{
    public struct GolfSeg
    {
        public Vector2 A, B;
        public GolfSeg(float ax, float az, float bx, float bz) { A = new Vector2(ax, az); B = new Vector2(bx, bz); }
    }

    /// <summary>A round post the ball bounces off. Solid: no kick and nothing drawn (the foot of a tower).</summary>
    public struct GolfBumper { public float X, Z, R; public bool Solid; }

    public struct GolfOval
    {
        public float X, Z, RX, RZ;
        public GolfOval(float x, float z, float rx, float rz) { X = x; Z = z; RX = rx; RZ = rz; }
        public bool Holds(Vector2 p)
        {
            float dx = (p.x - X) / RX, dz = (p.y - Z) / RZ;
            return dx * dx + dz * dz < 1f;
        }
    }

    public struct GolfRect
    {
        public float X0, X1, Z0, Z1;
        public GolfRect(float x0, float x1, float z0, float z1) { X0 = x0; X1 = x1; Z0 = z0; Z1 = z1; }
        public bool Holds(Vector2 p) => p.x > X0 && p.x < X1 && p.y > Z0 && p.y < Z1;
    }

    public enum GolfGateKind { Mill, Lighthouse, Wheel, Clown, Door, Curtain, Laser, Bricks, Yeti, Tentacle, Lid }

    /// <summary>A doorway that is open for part of every Period seconds (the mill: whenever no blade hangs in it).</summary>
    public sealed class GolfGate
    {
        public GolfGateKind Kind;
        /// <summary>The line across the doorway the ball is turned back from while it is shut.</summary>
        public GolfSeg Line;
        /// <summary>Where the thing that stands over the doorway is built.</summary>
        public Vector2 At;
        public float Period = 3f, Open = 0.5f;
        /// <summary>Seconds this gate runs ahead of the clock, so two gates on a hole keep different time.</summary>
        public float Shift;
        /// <summary>Above zero the gate keeps no time: a ball going this fast breaks through, a slower one is turned back.</summary>
        public float Need;
        /// <summary>What is said when it turns the ball back.</summary>
        public string Says;
    }

    /// <summary>A loop in a lane that runs along x. Slower than Need, the ball rolls back out.</summary>
    public sealed class GolfLoop { public float X, Z, R, Need; }

    /// <summary>A mound: the felt rises to Height in the middle, and pushes the ball away from it.</summary>
    /// <summary>Below zero it is a bowl: flat to look at, and it pulls the ball in to its middle. Push is how hard, at the
    /// edge (zero: the usual). Well: drawn as rings of light (a whirlpool, a moon's pull).</summary>
    public sealed class GolfHill { public float X, Z, R, Height, Push; public bool Well; }

    public enum GolfZoneLook { Ice, River, Slope, Boost, Vent, Glass, Tilt }

    /// <summary>A patch of felt that grips more or less than the rest, or pushes the ball. Period above zero: the push
    /// comes and goes, on for the first half of every Period; with Flip it swings one way and then the other.</summary>
    public sealed class GolfZone
    {
        public GolfRect Rect;
        public float Grip = 1f, Period;
        public Vector2 Push;
        public bool Flip;
        public GolfZoneLook Look;
    }

    /// <summary>Bars that turn about a point: a cross of Arms, or (Ring) a hoop with one gap of Gap degrees.</summary>
    public sealed class GolfSpinner { public float X, Z, R, Period = 4f, Gap = 60f; public int Arms = 4; public bool Ring; }

    /// <summary>Water that comes over the felt for the second half of every Period, and goes again.</summary>
    public sealed class GolfTide { public GolfRect Rect; public float Period = 6f, Shift; }

    public enum GolfPipeLook { Tower, Portal, Log, Cannon, Chair, Claw, Mast, Lodge, Idol }

    /// <summary>A way in and one way out or more. The pace it goes in at picks the way out: Out[i] for a pace up to UpTo[i].</summary>
    public sealed class GolfPipe
    {
        public Vector2 In;
        public float InR;
        public Vector2[] Out, Dir;
        public float[] UpTo, Speed;
        /// <summary>Out[Scaled] leaves faster or slower with the pace it came in at (BestIn is the pace that leaves at Speed).</summary>
        public int Scaled = -1;
        public float BestIn = 1f;
        /// <summary>Carried over on the big wheel, rather than down a slide.</summary>
        public bool Wheel;
        /// <summary>Thrown through the air to the way out, in sight all the way (a cannon, a chairlift, a claw).</summary>
        public bool Fly;
        public GolfPipeLook Look = GolfPipeLook.Portal;
        public string[] Says;
    }

    public enum GolfMoverLook { Crab, Barrel, Snowball, Ghost, Rover, Rock, Comet, Shot, Zamboni, Bumper }

    /// <summary>A round thing that walks from A to B and back (a crab). Loop: it goes from A to B and starts again at A.
    /// Orbit: it circles A, B.x out from it, starting B.y of a turn round.</summary>
    public sealed class GolfMover
    {
        public Vector2 A, B;
        public float R, Period, Shift;
        public bool Loop, Orbit;
        public GolfMoverLook Look;
        public string Says = "Off a crab";
    }

    /// <summary>A block that slides from A to B and back (the penny pusher's shelf).</summary>
    public sealed class GolfBlock { public Vector2 A, B, Half; public float Period; }

    public sealed class GolfHole
    {
        public string Name, Hook;
        public int Par;
        /// <summary>The outer kerb, as a closed loop. The felt fills it.</summary>
        public Vector2[] Outline;
        /// <summary>The route: tee first, cup last.</summary>
        public Vector2[] Way;
        /// <summary>Kerbs inside the outline.</summary>
        public GolfSeg[] Walls = new GolfSeg[0];
        /// <summary>Walls with no kerb of their own: the sides of a tunnel.</summary>
        public GolfSeg[] Unseen = new GolfSeg[0];
        /// <summary>Wall stubs dressed as deckchairs.</summary>
        public bool Chairs;
        /// <summary>Wall stubs dressed as slalom gates: a red or a blue flag at the open end.</summary>
        public bool Flags;
        /// <summary>How much the felt holds the ball back, against the usual (0.5: ice, it rolls twice as far).</summary>
        public float Grip = 1f;
        /// <summary>How much of its pace a ball keeps off a kerb (0.15: a snowbank).</summary>
        public float Keep = 0.7f;
        /// <summary>The water is lava.</summary>
        public bool Lava;
        /// <summary>What a ball in the water is called: on the card, and across the screen.</summary>
        public string Wet = "In the water", WetTitle = "SPLASH";
        /// <summary>The lights go down while the ball rolls.</summary>
        public bool Dark;
        public GolfBumper[] Bumpers = new GolfBumper[0];
        public GolfOval[] Sand = new GolfOval[0], Water = new GolfOval[0];
        /// <summary>Open sea across the lane: always a stroke.</summary>
        public GolfRect[] Sea = new GolfRect[0];
        /// <summary>Missing planks: a ball with the pace to have rolled across carries them, a slower one is in the sea.</summary>
        public GolfRect[] Gaps = new GolfRect[0];
        public GolfGate[] Gates = new GolfGate[0];
        public GolfLoop Loop;
        public GolfHill[] Hills = new GolfHill[0];
        public GolfPipe[] Pipes = new GolfPipe[0];
        public GolfZone[] Zones = new GolfZone[0];
        public GolfSpinner[] Spinners = new GolfSpinner[0];
        public GolfTide[] Tides = new GolfTide[0];
        public GolfMover[] Movers = new GolfMover[0];
        public GolfBlock[] Blocks = new GolfBlock[0];
        /// <summary>A ball that stops here is taken by the gull: a stroke, and back where it was played from.</summary>
        public GolfOval? Gull;
        /// <summary>A ball that stops here is lost the same way, with no gull (thin ice): TrapSays is what happened.</summary>
        public GolfOval? Trap;
        public string TrapSays = "The ice cracked";
        public Vector2 Tee => Way[0];
        public Vector2 Cup => Way[Way.Length - 1];
    }

    public enum GolfTheme { Boardwalk, Tiki, Neon, Diamond, Cove, Lunar }

    public sealed class GolfPark
    {
        public GolfTheme Theme;
        public string Name, Blurb, Tags;
        /// <summary>How much every felt in the park holds the ball back (the Moon: less).</summary>
        public float Grip = 1f;
        /// <summary>The front nine's name, then the back nine's.</summary>
        public string[] Nines;
        public GolfHole[] Holes;

        public int Par(int from, int count)
        {
            int par = 0;
            for (int i = from; i < from + count && i < Holes.Length; i++) par += Holes[i].Par;
            return par;
        }
    }

    public static partial class MiniGolfCourse
    {
        /// <summary>Every park, in the order the app lists them. MiniGolfMode.ParkIndex counts into it.</summary>
        public static GolfPark[] Parks => _parks ?? (_parks = new[] { Boardwalk, TikiFalls, NeonArcade, BlackDiamond, DeadMansCove, LunarLinks });
        static GolfPark[] _parks;

        static Vector2 P(float x, float z) => new Vector2(x, z);
        static GolfSeg S(float ax, float az, float bx, float bz) => new GolfSeg(ax, az, bx, bz);

        /// <summary>Front 9, Back 9, 18 holes: what the game page offers, and what MiniGolfMode.Round counts.</summary>
        public static readonly string[] Rounds = { "Front 9", "Back 9", "18 holes" };

        public static readonly GolfPark Boardwalk = new GolfPark
        {
            Theme = GolfTheme.Boardwalk, Tags = "Windmills · Loops · Seaside",
            Name = "The Boardwalk",
            Blurb = "Classic seaside crazy golf: painted kerbs, a red windmill, a loop and a clown to finish.",
            Nines = new[] { "The Promenade", "The Pier" },
            Holes = new[]
            {
                // ── The Promenade ──
                // 1. Straight down the middle. A firm putt can hole it in one.
                new GolfHole
                {
                    Name = "The Runway", Par = 2, Hook = "Dead straight. A firm putt holes it in one.",
                    Outline = new[] { P(-48, -10), P(48, -10), P(48, 10), P(-48, 10) },
                    Way = new[] { P(-38, 0), P(34, 0) },
                },
                // 2. A dog-leg. The angled kerb in the corner turns a straight putt up the second leg.
                new GolfHole
                {
                    Name = "Bank Shot", Par = 3, Hook = "A dog-leg: the angled kerb turns it up the second leg.",
                    Outline = new[] { P(-55, -30), P(20.5f, -30), P(35, -15.5f), P(35, 30), P(17, 30), P(17, -12), P(-55, -12) },
                    Way = new[] { P(-47, -21), P(26, -21), P(26, 22) },
                },
                // 3. The windmill: through the doorway while no blade is in front of it.
                new GolfHole
                {
                    Name = "The Windmill", Par = 2, Hook = "Through the door while no blade hangs in front of it.",
                    Outline = new[] { P(-30, -32), P(30, -32), P(30, 32), P(-30, 32) },
                    Way = new[] { P(0, -24), P(0, -10), P(0, 26) },
                    Walls = new[] { S(-30, 0, -4.5f, 0), S(4.5f, 0, 30, 0) },
                    Unseen = new[] { S(-4.5f, -6.5f, -4.5f, 6.5f), S(4.5f, -6.5f, 4.5f, 6.5f) },
                    Gates = new[] { new GolfGate { Kind = GolfGateKind.Mill, At = P(0, 0), Line = S(-4.5f, -7.1f, 4.5f, -7.1f) } },
                },
                // 4. Two bumpers, then a funnel down to the cup. The straight line goes between them.
                new GolfHole
                {
                    Name = "Pinball", Par = 3, Hook = "Two bumpers guard the cup.",
                    Outline = new[] { P(-55, -24), P(10, -24), P(34, -8), P(55, -8), P(55, 8), P(34, 8), P(10, 24), P(-55, 24) },
                    Way = new[] { P(-46, 0), P(47, 0) },
                    Bumpers = new[] { new GolfBumper { X = -8, Z = -6.5f, R = 4 }, new GolfBumper { X = 12, Z = 6.5f, R = 4 } },
                },
                // 5. A pond in the way. The route goes round the far side of it.
                new GolfHole
                {
                    Name = "The Pond", Par = 3, Hook = "Round the water, or lay up short of it.",
                    Outline = new[] { P(-55, -28), P(55, -28), P(55, 28), P(-55, 28) },
                    Way = new[] { P(-46, -6), P(0, 19), P(46, -6) },
                    Water = new[] { new GolfOval(0, -4, 20, 14) },
                },
                // 6. A long S with a bank at each turn, and sand beside the line all the way.
                new GolfHole
                {
                    Name = "The Long S", Par = 4, Hook = "A double bend with sand at both elbows.",
                    Outline = new[] { P(-55, -30), P(-5.5f, -30), P(9, -15.5f), P(9, 12), P(55, 12), P(55, 30), P(5.5f, 30), P(-9, 15.5f), P(-9, -12), P(-55, -12) },
                    Way = new[] { P(-46, -21), P(0, -21), P(0, 21), P(46, 21) },
                    Sand = new[] { new GolfOval(-20, -26, 8, 3.5f), new GolfOval(5, 0, 4.5f, 8), new GolfOval(26, 16.5f, 8, 4) },
                },
                // 7. A loop. Two angled kerbs feed the ball into it; a putt that would have died short of the far side rolls back out.
                new GolfHole
                {
                    Name = "Loop the Loop", Par = 2, Hook = "Enough pace gets round the loop; too little rolls back.",
                    Outline = new[] { P(-55, -9), P(55, -9), P(55, 9), P(-55, 9) },
                    Way = new[] { P(-46, 0), P(44, 0) },
                    Walls = new[] { S(-12, -9, -3, -3.6f), S(-12, 9, -3, 3.6f), S(3, -3.6f, 12, -9), S(3, 3.6f, 12, 9) },
                    Unseen = new[] { S(-3, -3.6f, 3, -3.6f), S(-3, 3.6f, 3, 3.6f) },
                    Loop = new GolfLoop { X = 0, Z = 0, R = 8, Need = 45 },
                },
                // 8. The lighthouse stands across the lane. Its door is open while the lamp swings toward the tee.
                new GolfHole
                {
                    Name = "Lighthouse", Par = 3, Hook = "The door opens when the lamp swings your way.",
                    Outline = new[] { P(-55, -14), P(55, -14), P(55, 14), P(-55, 14) },
                    Way = new[] { P(-46, 0), P(-16, 0), P(44, 0) },
                    Walls = new[] { S(5, -14, 5, -4.5f), S(5, 4.5f, 5, 14) },
                    Unseen = new[] { S(-1.5f, -4.5f, 11.5f, -4.5f), S(-1.5f, 4.5f, 11.5f, 4.5f) },
                    Gates = new[] { new GolfGate { Kind = GolfGateKind.Lighthouse, At = P(5, 0), Line = S(-2.1f, -4.5f, -2.1f, 4.5f), Period = 4f, Open = 0.5f } },
                },
                // 9. The cup is on top of a mound. A putt that dies on the slope rolls back off it.
                new GolfHole
                {
                    Name = "Ice Cream Hill", Par = 3, Hook = "The cup is on a mound. A dying putt rolls back off.",
                    Outline = new[] { P(-55, -10), P(-5, -10), P(12, -26), P(44, -26), P(55, -12), P(55, 12), P(44, 26), P(12, 26), P(-5, 10), P(-55, 10) },
                    Way = new[] { P(-46, 0), P(30, 0) },
                    Hills = new[] { new GolfHill { X = 30, Z = 0, R = 18, Height = 4.5f } },
                },

                // ── The Pier ──
                // 10. Three pairs of deckchairs, a gap between each pair, all on the one straight line.
                new GolfHole
                {
                    Name = "Deckchairs", Par = 2, Hook = "A slalom of striped gates.",
                    Outline = new[] { P(-55, -12), P(55, -12), P(55, 12), P(-55, 12) },
                    Way = new[] { P(-46, 0), P(46, 0) },
                    Walls = new[] { S(-20, -12, -20, -5.5f), S(-20, 5.5f, -20, 12), S(2, -12, 2, -5.5f), S(2, 5.5f, 2, 12), S(24, -12, 24, -5.5f), S(24, 5.5f, 24, 12) },
                    Chairs = true,
                },
                // 11. In at the foot of the tower. Too soft and it drops out the back; right, and the slide sends it at the cup;
                // too firm and it comes straight back out.
                new GolfHole
                {
                    Name = "Helter Skelter", Par = 3, Hook = "In at the tower, down the slide. Pace picks the exit.",
                    Outline = new[] { P(-46, -22), P(55, -22), P(55, 22), P(-46, 22) },
                    Way = new[] { P(-36, -12), P(3, -12), P(44, 14) },
                    Bumpers = new[] { new GolfBumper { X = 0, Z = -12, R = 7, Solid = true } },
                    Pipes = new[] { new GolfPipe
                    {
                        Look = GolfPipeLook.Tower,
                        In = P(-9, -12), InR = 3f,
                        Out = new[] { P(10.5f, -12), P(16, 14), P(-12.5f, -12) },
                        Dir = new[] { P(1, 0), P(1, 0), P(-1, 0) },
                        UpTo = new[] { 26f, 44f, float.MaxValue },
                        Speed = new[] { 14f, 51.8f, 50f },
                        Scaled = 1, BestIn = 35.9f,
                        Says = new[] { "Too soft: out the back of the tower", "Down the slide!", "Too firm: straight back out" },
                    } },
                },
                // 12. Three crabs walk across the lane. The line is straight; the timing is not.
                new GolfHole
                {
                    Name = "Crab Pots", Par = 3, Hook = "Crabs shuffle across the lane. Go between them.",
                    Outline = new[] { P(-55, -14), P(55, -14), P(55, 14), P(-55, 14) },
                    Way = new[] { P(-46, 0), P(46, 0) },
                    Movers = new[]
                    {
                        new GolfMover { A = P(-16, -10), B = P(-16, 10), R = 3, Period = 3.2f },
                        new GolfMover { A = P(6, 10), B = P(6, -10), R = 3, Period = 2.6f },
                        new GolfMover { A = P(28, -10), B = P(28, 10), R = 3, Period = 3.8f },
                    },
                },
                // 13. Planks are missing. A ball with the pace to have rolled across carries them.
                new GolfHole
                {
                    Name = "The Gap", Par = 3, Hook = "Missing planks. Carry them or find the sea.",
                    Outline = new[] { P(-55, -10), P(55, -10), P(55, 10), P(-55, 10) },
                    Way = new[] { P(-46, 0), P(40, 0) },
                    Gaps = new[] { new GolfRect(-6, 10, -10, 10) },
                },
                // 14. The pusher's shelf slides out over the cup and back. Arrive while it is back.
                new GolfHole
                {
                    Name = "Penny Falls", Par = 3, Hook = "The pusher shelf slides. Arrive while it is back.",
                    Outline = new[] { P(-55, -12), P(55, -12), P(55, 12), P(-55, 12) },
                    Way = new[] { P(-46, 0), P(30, 0) },
                    Blocks = new[] { new GolfBlock { A = P(42, 0), B = P(30, 0), Half = P(5, 9.5f), Period = 4f } },
                },
                // 15. The sea runs under the big wheel. A car carries the ball over, when one is at the gate.
                new GolfHole
                {
                    Name = "Ferris Wheel", Par = 3, Hook = "A car carries the ball over when one is at the gate.",
                    Outline = new[] { P(-55, -12), P(55, -12), P(55, 12), P(-55, 12) },
                    Way = new[] { P(-46, 0), P(-6, 0), P(44, 0) },
                    Walls = new[] { S(-16.5f, -12, -16.5f, -4.5f), S(-16.5f, 4.5f, -16.5f, 12), S(16.5f, -12, 16.5f, -4.5f), S(16.5f, 4.5f, 16.5f, 12) },
                    Sea = new[] { new GolfRect(-14, 14, -12, 12) },
                    Gates = new[] { new GolfGate { Kind = GolfGateKind.Wheel, At = P(0, 0), Line = S(-17.4f, -4.5f, -17.4f, 4.5f), Period = 1f, Open = 0.5f } },
                    Pipes = new[] { new GolfPipe
                    {
                        In = P(-13.5f, 0), InR = 4.5f, Wheel = true,
                        Out = new[] { P(18.5f, 0) }, Dir = new[] { P(1, 0) }, UpTo = new[] { float.MaxValue }, Speed = new[] { 22f },
                        Says = new[] { "Over on the wheel!" },
                    } },
                },
                // 16. A ribbon of felt through wet sand, in three legs.
                new GolfHole
                {
                    Name = "Low Tide", Par = 4, Hook = "A ribbon of felt through wet sand.",
                    Outline = new[] { P(-55, -26), P(55, -26), P(55, 26), P(-55, 26) },
                    Way = new[] { P(-46, -16), P(-8, -16), P(8, 16), P(46, 16) },
                    Sand = new[] { new GolfOval(-30, 6, 20, 14), new GolfOval(30, -6, 20, 14), new GolfOval(-38, -24.5f, 13, 2.2f), new GolfOval(38, 24.5f, 13, 2.2f), new GolfOval(24, -23, 9, 2.6f), new GolfOval(-24, 23, 9, 2.6f) },
                },
                // 17. Short and simple, and the gull is watching the ground short of the cup.
                new GolfHole
                {
                    Name = "Seagull", Par = 2, Hook = "Short and simple. Leave it short and the gull has it.",
                    Outline = new[] { P(-32, -10), P(32, -10), P(32, 10), P(-32, 10) },
                    Way = new[] { P(-23, 0), P(19, 0) },
                    Gull = new GolfOval(-1, 0, 8, 8),
                },
                // 18. The clown's mouth opens and shuts. The cup is behind his teeth.
                new GolfHole
                {
                    Name = "The Clown", Par = 3, Hook = "Into the mouth before it shuts.",
                    Outline = new[] { P(-55, -9), P(8, -9), P(20, -24), P(46, -24), P(55, -12), P(55, 12), P(46, 24), P(20, 24), P(8, 9), P(-55, 9) },
                    Way = new[] { P(-46, 0), P(10, 0), P(40, 0) },
                    Walls = new[] { S(26, -24, 26, -5), S(26, 5, 26, 24) },
                    Unseen = new[] { S(24, -5, 30, -5), S(24, 5, 30, 5) },
                    Gates = new[] { new GolfGate { Kind = GolfGateKind.Clown, At = P(26, 0), Line = S(23.4f, -5, 23.4f, 5), Period = 3f, Open = 0.55f } },
                },
            },
        };

        /// <summary>The holes a round plays, as indexes into the park: the front nine, the back nine, or all of them.</summary>
        public static int[] Order(GolfPark park, int round)
        {
            int half = park.Holes.Length / 2;
            int from = round == 1 ? half : 0, count = round == 2 ? park.Holes.Length : half;
            var order = new int[count];
            for (int i = 0; i < count; i++) order[i] = from + i;
            return order;
        }

        public static bool Inside(Vector2 p, Vector2[] outline)
        {
            bool inside = false;
            for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
            {
                Vector2 a = outline[i], b = outline[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        static bool Crosses(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float Side(Vector2 p, Vector2 q, Vector2 r) => (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x);
            return Side(a, b, c) * Side(a, b, d) < 0f && Side(c, d, a) * Side(c, d, b) < 0f;
        }

        /// <summary>The first leg of the route that a kerb or water lies across, or null. The route stops being walked
        /// at the first way in to a pipe: from there the ball is carried.</summary>
        static string Blocked(GolfHole h)
        {
            for (int i = 0; i < h.Way.Length - 1; i++)
            {
                Vector2 a = h.Way[i], b = h.Way[i + 1];
                float length = (b - a).magnitude;
                float upTo = length;
                foreach (GolfPipe pipe in h.Pipes)
                    for (float d = 0f; d <= length; d += 0.5f)
                        if ((Vector2.Lerp(a, b, d / length) - pipe.In).magnitude < pipe.InR) { upTo = Mathf.Min(upTo, d); break; }
                Vector2 end = Vector2.Lerp(a, b, upTo / length);
                string leg = "leg " + (i + 1) + " of the route ";
                foreach (GolfSeg wall in h.Walls) if (Crosses(a, end, wall.A, wall.B)) return leg + "crosses a kerb";
                foreach (GolfSeg wall in h.Unseen) if (Crosses(a, end, wall.A, wall.B)) return leg + "crosses a tunnel wall";
                for (int e = 0; e < h.Outline.Length; e++) if (Crosses(a, end, h.Outline[e], h.Outline[(e + 1) % h.Outline.Length])) return leg + "leaves the felt";
                for (float d = 0f; d <= upTo; d += 0.5f)
                {
                    Vector2 p = Vector2.Lerp(a, b, d / length);
                    foreach (GolfOval water in h.Water) if (water.Holds(p)) return leg + "goes through the water";
                    foreach (GolfRect sea in h.Sea) if (sea.Holds(p)) return leg + "goes through the sea";
                    foreach (GolfBumper bump in h.Bumpers) if (!bump.Solid && (p - new Vector2(bump.X, bump.Z)).magnitude < bump.R + 1.5f) return leg + "goes through a bumper";
                }
                if (upTo < length) return null;
            }
            return null;
        }

        /// <summary>What is wrong with a park's holes, one line each: a route off the felt, a hole outside the camera's
        /// frame, a piece that is not on its hole. Empty when all is well.</summary>
        public static List<string> Check(GolfPark park)
        {
            var wrong = new List<string>();
            for (int i = 0; i < park.Holes.Length; i++)
            {
                GolfHole h = park.Holes[i];
                string at = (i + 1) + " " + h.Name + ": ";
                if (h.Par < 2 || h.Par > 5) wrong.Add(at + "par " + h.Par);
                if (string.IsNullOrEmpty(h.Hook)) wrong.Add(at + "no hook");
                foreach (Vector2 p in h.Outline) if (Mathf.Abs(p.x) > 55.01f || Mathf.Abs(p.y) > 32.01f) wrong.Add(at + "outline point " + p + " is outside the frame");
                // A pipe's route goes into the tower, so only the tee and the cup must be on open felt.
                for (int w = 0; w < h.Way.Length; w++)
                    if (!Inside(h.Way[w], h.Outline)) wrong.Add(at + "route point " + h.Way[w] + " is off the felt");
                foreach (GolfBumper b in h.Bumpers) if (!Inside(new Vector2(b.X, b.Z), h.Outline)) wrong.Add(at + "a bumper is off the felt");
                foreach (GolfOval o in h.Water) if (o.Holds(h.Tee) || o.Holds(h.Cup)) wrong.Add(at + "the tee or the cup is in the water");
                foreach (GolfRect r in h.Sea) if (r.Holds(h.Tee) || r.Holds(h.Cup)) wrong.Add(at + "the tee or the cup is in the sea");
                foreach (GolfRect r in h.Gaps) if (r.Holds(h.Tee) || r.Holds(h.Cup)) wrong.Add(at + "the tee or the cup is in the gap");
                foreach (GolfHill hill in h.Hills) if (!Inside(new Vector2(hill.X, hill.Z), h.Outline)) wrong.Add(at + "a hill is off the felt");
                foreach (GolfPipe pipe in h.Pipes)
                {
                    if (pipe.Out.Length != pipe.Dir.Length || pipe.Out.Length != pipe.UpTo.Length || pipe.Out.Length != pipe.Speed.Length) wrong.Add(at + "the pipe's ways out do not line up");
                    if (pipe.Says != null && pipe.Says.Length != pipe.Out.Length) wrong.Add(at + "the pipe's words do not line up");
                    foreach (Vector2 o in pipe.Out) if (!Inside(o, h.Outline)) wrong.Add(at + "a pipe's way out is off the felt");
                    if (!Inside(pipe.In, h.Outline)) wrong.Add(at + "a pipe's way in is off the felt");
                }
                if (h.Gull is GolfOval gull && (gull.Holds(h.Tee) || gull.Holds(h.Cup))) wrong.Add(at + "the gull is on the tee or the cup");
                if (h.Trap is GolfOval trap && (trap.Holds(h.Tee) || trap.Holds(h.Cup))) wrong.Add(at + "the trap is on the tee or the cup");
                foreach (GolfTide tide in h.Tides) if (tide.Rect.Holds(h.Tee) || tide.Rect.Holds(h.Cup)) wrong.Add(at + "the tee or the cup is under the tide");
                foreach (GolfSpinner spin in h.Spinners) if ((h.Tee - new Vector2(spin.X, spin.Z)).magnitude < spin.R + 3f) wrong.Add(at + "the tee is under the spinner");
                foreach (GolfBumper b in h.Bumpers) if (!b.Solid && ((h.Tee - new Vector2(b.X, b.Z)).magnitude < b.R + 3f || (h.Cup - new Vector2(b.X, b.Z)).magnitude < b.R + 4f)) wrong.Add(at + "a bumper is on the tee or the cup");
                string leg = Blocked(h);
                if (leg != null) wrong.Add(at + leg);
            }
            return wrong;
        }
    }
}
