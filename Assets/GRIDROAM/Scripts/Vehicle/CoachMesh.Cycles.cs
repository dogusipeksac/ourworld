using UnityEngine;
using static UnityEngine.Mathf;

namespace OurWorld.Vehicle
{
    public enum CycleStyle { City, Mountain, BMX, Road, Electric, Sport, Naked, Touring, Cruiser, Dirt }

    internal readonly struct CycleFit
    {
        public readonly CycleStyle style;
        public readonly bool motor, trail;
        public readonly float radius, width;
        public readonly Vector3 front, rear, crank, crown, grip;
        public CycleFit(CycleStyle style, int bars)
        {
            this.style = style;
            motor = (int)style >= (int)CycleStyle.Sport;
            trail = style == CycleStyle.Mountain || style == CycleStyle.Dirt;
            bool bmx = style == CycleStyle.BMX, cruiser = style == CycleStyle.Cruiser;
            radius = bmx ? .263f : trail ? .367f : motor ? .324f : .344f;
            width = motor ? trail ? .112f : .147f : style == CycleStyle.Road ? .029f : trail || bmx ? .061f : .044f;
            front = new Vector3(0, radius, motor ? cruiser ? .86f : .727f : trail ? .649f : bmx ? .49f : .563f);
            rear = new Vector3(0, radius, motor ? cruiser ? -.815f : -.724f : bmx ? -.453f : -.525f);
            crank = new Vector3(0, motor ? .414f : bmx ? .291f : .317f, motor ? -.145f : -.084f);
            crown = new Vector3(0, motor ? .902f : bmx ? .697f : .858f, front.z - (cruiser ? .365f : motor ? .245f : .144f));
            grip = new Vector3((motor ? .35f : style == CycleStyle.Road ? .213f : trail ? .326f : .255f) + bars * .022f,
                (motor ? 1.019f : 1.034f) + (bars == 1 ? .065f : bars == 2 ? -.058f : 0) + (cruiser ? .09f : 0),
                front.z - (cruiser ? .49f : motor ? .345f : .18f));
        }
    }

    internal sealed partial class CoachMesh
    {
        internal void Fork(CycleFit c, int kit)
        {
            bool m = c.motor;
            float x = m ? .101f : .056f;
            Vector3 bridge = c.crown - Y * .117f;
            Rod(Graphite, bridge - X * x, bridge + X * x, m ? .046f : .022f);
            Rod(Steel, bridge, c.crown + Y * .06f, m ? .039f : .018f);
            for (int s = -1; s <= 1; s += 2)
            {
                var a = c.front + X * s * x;
                var b = bridge + X * s * x;
                var joint = Vector3.Lerp(a, b, .61f);
                Rod(c.trail ? Paint : Graphite, a, joint, m ? .034f : .018f);
                Rod(m ? Gold : Alloy, joint, b, m ? .026f : .014f);
                var g = c.grip; g.x *= s;
                var stem = c.crown + Y * .042f;
                Line(Graphite, m ? .014f : .011f, stem, stem + X * s * .117f, g);
                Rod(Rubber, g - X * s * .063f, g + X * s * .057f, m ? .023f : .018f);
                if (c.style == CycleStyle.Road)
                    Line(Carbon, .012f, g, g + Z * .104f, g + P(0, -.086f, .131f), g + P(0, -.136f, -.029f));
                if (lod == 2) continue;
                var lever = g + P(-s * .068f, -.012f, .021f);
                Line(Alloy, .007f, lever, lever + Z * .046f, g + P(s * .047f, -.028f, .06f));
                Line(Black, .004f, lever, c.crown + P(s * .149f, .021f, .137f), b + Z * .074f, a + Y * .098f);
                if (m && c.style != CycleStyle.Dirt)
                {
                    var mirror = g + P(s * .047f, .146f, .064f);
                    Rod(Black, lever, mirror, .01f);
                    Ball(Carbon, mirror, P(.142f, .086f, .053f), 0, .55f);
                    Ball(Alloy, mirror - Z * .022f, P(.12f, .067f, .02f));
                }
            }
            Caliper(c.front, m ? -.054f : -.038f, !m);
            if (c.style == CycleStyle.BMX)
                Rod(Alloy, P(-.21f, .868f, c.grip.z), P(.21f, .868f, c.grip.z), .009f);
            if (m || kit == 2)
            {
                float r = c.radius + (c.style == CycleStyle.Dirt ? .153f : .045f);
                Patch(m ? Paint : Black, round, 5, (a, h) => c.front + Rad((a - .42f) * .282f) * (r - .026f * Pow(h * 2 - 1, 2)) + X * (h - .5f) * c.width * 1.36f,
                    (a, h) => Rad((a - .42f) * .282f) + X * (h - .5f));
            }
            if (m && c.style != CycleStyle.Sport && c.style != CycleStyle.Touring || !m && kit == 2)
            {
                Vector3 lamp = c.crown + P(0, -.046f, .139f);
                Rod(Black, lamp - Z * .12f, lamp, m ? .108f : .041f);
                Rod(Head, lamp, lamp + Z * .021f, m ? .09f : .032f);
            }
        }

        internal void Cranks(CycleFit c, int kit)
        {
            var b = c.crank;
            Rod(Steel, b - X * .103f, b + X * .103f, .022f);
            for (int s = -1; s <= 1; s += 2)
            {
                var p = b + X * s * .106f;
                Rod(kit == 1 ? Gold : Graphite, p, p + Z * s * .15f, .016f);
                Rod(Black, p + Z * s * .15f, p + Z * s * .15f + X * s * .101f, .013f);
            }
            var hub = b + X * .085f;
            Ring(Steel, hub, .092f, .006f, .008f, round * 3);
            for (int j = 0; j < 5; j++) Rod(Graphite, hub, hub + Rad(j * .2f) * .093f, .012f, 5);
        }

        internal void Frame(CycleFit c, int kit, int seat, int extra)
        {
            bool m = c.motor, bmx = c.style == CycleStyle.BMX, road = c.style == CycleStyle.Road,
                cruiser = c.style == CycleStyle.Cruiser, tour = c.style == CycleStyle.Touring,
                electric = c.style == CycleStyle.Electric;
            var b = c.crank; var rear = c.rear;
            var saddle = P(0, m ? cruiser ? .748f : .803f : bmx ? .821f : .946f, m ? -.248f : -.224f);
            var post = saddle + P(0, bmx ? -.214f : -.146f, .043f);
            float tube = m ? .041f : road ? .017f : kit == 1 ? .032f : .024f;
            Rod(Paint, c.crown - Y * .128f, c.crown, .032f);
            Rod(Paint, b, c.crown - Y * .104f, electric ? .054f : tube * 1.32f, round, tube);
            Rod(Graphite, post, saddle, m ? .056f : .015f);
            Rod(Paint, b, post, tube);
            if (kit != 2 || m) Rod(Paint, post, c.crown - Y * (c.trail ? .044f : .024f), tube);
            else Line(Paint, tube, post - Y * .228f, b + Y * .127f, c.crown - Y * .064f);
            for (int s = -1; s <= 1; s += 2)
            {
                var axle = rear + X * s * (m ? .118f : .061f);
                Rod(m ? Graphite : Paint, axle, b + X * s * (m ? .123f : .057f), m ? .049f : .013f, round, m ? .072f : .013f);
                if (!m) Rod(Paint, axle, post + X * s * .017f, .011f);
                else
                {
                    Rod(Paint, b + X * s * .128f, c.crown + X * s * .078f, .046f);
                    Rod(Graphite, post + X * s * .144f, saddle + P(s * .09f, .066f, -.464f), .032f);
                    Rod(Steel, P(s * .104f, .355f, -.12f), P(s * .274f, .355f, -.12f), .018f);
                }
            }
            Ball(seat == 1 ? Leather : Black, saddle, P((m ? .333f : .163f) + seat * .023f, m ? .115f : .059f, m ? .427f : .264f), -4, .58f);
            if (!m) Ball(seat == 1 ? Leather : Black, saddle + Z * .116f, P(.068f, .055f, .184f));
            if (!m && lod < 2)
            {
                // Braided rear brake hose, seat clamp and reinforced head tube.
                Line(Black, .0038f, c.crown + X * .026f, post + X * .029f, rear + X * .047f + Y * .046f);
                Rod(Steel, post, post + Y * .022f, .025f);
                Rod(Graphite, c.crown - Y * .109f, c.crown - Y * .132f, .036f);
                Rod(Graphite, c.crown - Y * .018f, c.crown, .036f);
                if (c.trail)
                {
                    var lower = b + P(0, .116f, .129f);
                    var upper = post + P(0, -.114f, .031f);
                    Rod(Graphite, post, lower, .016f);
                    Rod(Alloy, upper, lower, .019f);
                    for (int i = 0; i < 8; i++)
                        Rod(Gold, Vector3.Lerp(upper, lower, i * .081f), Vector3.Lerp(upper, lower, i * .081f + .036f), .026f, 8);
                }
                if (near)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Rod(Graphite, rear + X * s * .041f, rear + X * s * (bmx ? .156f : .078f), bmx ? .019f : .011f);
                        Rod(Steel, b + X * s * .022f, b + X * s * .057f, .035f);
                    }
                }
            }
            if (electric) Ball(Carbon, P(0, .497f, .183f), P(.122f, .123f, .42f), -41, .43f);
            if (m)
            {
                Ball(Paint, P(0, .821f, .142f), c.trail ? P(.308f, .254f, .466f) : P(.498f, .338f, .569f), -7, .714f);
                Ball(Carbon, saddle + P(0, .02f, -.362f), P(.341f, .147f, .596f), cruiser ? -6 : 14, .48f);
                Ball(Paint, saddle + P(0, .05f, -.382f), P(.355f, .118f, .555f), cruiser ? -6 : 14, .62f);
                Ball(Black, saddle + P(0, .124f, -.319f), P(.313f, .086f, .312f), 12, .58f);
                if (lod < 2) Rod(Alloy, P(0, .973f, .103f), P(0, .996f, .103f), .06f);
                Ball(Graphite, P(0, .45f, .104f), P(.389f, .39f, .386f), 0, .459f);
                bool faired = kit == 1 || kit == 0 && (tour || c.style == CycleStyle.Sport);
                if (faired)
                {
                    Ball(Carbon, P(0, .879f, .584f), P(.491f, .242f, .423f), -12, .6f);
                    Ball(Paint, P(0, .953f, .561f), P(.508f, .181f, .433f), -14, .63f);
                    Ball(Black, P(0, .855f, .756f), P(.296f, .085f, .146f), -19, .38f);
                    Ball(Glass, P(0, tour ? 1.138f : 1.061f, .579f), P(.396f, .053f, tour ? .537f : .37f), tour ? 58 : 38, .55f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Ball(Carbon, P(s * .126f, .912f, .757f), P(.208f, .089f, .065f), 0, .47f);
                        Line(Head, .016f, P(s * .047f, .889f, .789f), P(s * .15f, .904f, .794f), P(s * .209f, .94f, .773f));
                        Vector3 Fairing(float a, float h)
                        {
                            float waist = .071f * Sin(2 * PI * h);
                            float breadth = .202f + .055f * Sin(PI * h) + .042f * Sin(PI * a) - .027f * Cos(3 * PI * h);
                            return P(s * breadth, .21f + .703f * h + .076f * a,
                                .46f * h - .208f + a * (.508f - .106f * h) + waist);
                        }
                        Skin(Paint, 10, 10, Fairing, s * X);
                        Skin(Black, 7, 8, (a, h) => Fairing(a, h) - X * s * .016f, -s * X);
                        Skin(Graphite, 8, 2, (a, h) => Fairing(a, 1) - X * s * h * .115f, Y);
                        Skin(Carbon, 2, 8, (a, h) => Fairing(0, h) - X * s * a * .078f, -Z);
                        Skin(Carbon, 2, 8, (a, h) => Fairing(1, h) - X * s * a * .094f, Z);
                        Skin(Carbon, 8, 4, (a, h) => Fairing(a, h * (.21f - .184f * a)) + X * s * .008f, X * s);
                        Skin(Black, 8, 4, (a, h) => Fairing(.08f + a * .787f, .453f + h * .275f * (1 - a) + .029f * a) + X * s * .011f, X * s);
                        for (int j = 0; j < 3; j++)
                            Skin(Graphite, 8, 1, (a, h) => Fairing(.09f + a * .702f, .475f + (.048f * j + .019f * h) * (1 - a)) + X * s * .016f, X * s);
                        Skin(White, 8, 1, (a, h) => Fairing(.096f + .724f * a, .376f - .217f * a + .039f * h) + X * s * .008f, X * s);
                        Ball(Carbon, P(s * .227f, .752f, .079f), P(.074f, .142f, .27f), -14, .65f);
                        Ball(Graphite, P(s * .155f, .707f, -.211f), P(.09f, .138f, .316f), 8, .62f);
                        Line(Carbon, .024f, Fairing(0, 0), Fairing(.94f, 0), Fairing(.99f, .29f));
                    }
                }
                else if (c.style == CycleStyle.Sport || tour) Ball(Head, c.crown + Z * .134f, P(.201f, .122f, .135f));
                if (cruiser || c.style == CycleStyle.Naked)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var casing = P(s * .164f, .567f, .016f);
                        Rod(Graphite, casing - Y * .103f, casing + P(0, .097f, -.083f), .094f);
                        for (int j = 0; j < 7; j++)
                        {
                            Vector3 a = casing + P(0, j * .018f - .032f, -.026f - j * .006f);
                            Rod(Steel, a, a + Y * .007f, .107f, 10);
                        }
                    }
                }
                if (tour || extra == 1)
                    for (int s = -1; s <= 1; s += 2) Ball(Carbon, P(s * .274f, .676f, -.627f), P(.206f, .369f, .502f), 0, .35f);
                if (lod < 2)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var cap = P(s * .218f, .416f, .031f);
                        Rod(Graphite, cap - X * s * .094f, cap, .125f, 24);
                        Rod(Steel, cap, cap + X * s * .014f, .086f, 24);
                        var pipe = P(s * .14f, .27f, .297f);
                        Line(Steel, .026f, P(s * .112f, .602f, .24f), P(s * .123f, .421f, .363f), pipe, P(s * .162f, .216f, -.254f));
                        var muffler = P(s * .236f, cruiser ? .247f : .49f, -.796f);
                        Rod(extra == 2 ? Carbon : Alloy, P(s * .161f, .218f, -.245f), muffler, .041f, round, .074f);
                        Rod(Black, muffler, muffler - Z * .014f, .052f);
                        var start = P(s * .161f, .218f, -.245f);
                        Rod(Carbon, Vector3.Lerp(start, muffler, .35f), Vector3.Lerp(start, muffler, .884f), .064f, round, .076f);
                        Rod(Alloy, Vector3.Lerp(start, muffler, .864f), Vector3.Lerp(start, muffler, .9f), .077f);
                        for (int j = 0; j < 7; j++)
                        {
                            var p = cap + Rad(j / 7f) * .102f;
                            Rod(Alloy, p, p + X * s * .012f, .0075f, 6);
                        }
                        if (near) for (int j = 0; j < 7; j++)
                            Rod(Steel, P(0, .521f + .022f * j, .139f), P(s * .201f, .521f + .022f * j, .139f), .082f - j * .003f, 8);
                    }
                    var shock = rear + P(0, 0, .216f);
                    Rod(Brake, shock, post, .044f);
                    if (near) for (int i = 0; i < 10; i++)
                    {
                        var p = Vector3.Lerp(shock, post, i * .078f);
                        Rod(Gold, p, p + (post - shock) * .034f, .057f);
                    }
                }
            }
            else if (c.style == CycleStyle.City || extra == 1)
            {
                var rack = rear + Y * .421f;
                for (int s = -1; s <= 1; s += 2)
                    Line(Graphite, .009f, rear + X * s * .07f, rack + X * s * .079f - Z * .152f, rack + X * s * .079f + Z * .161f);
                Ball(Leather, rack, P(.169f, .032f, .341f), 0, .34f);
            }
            if (lod == 2) return;
            Ball(Tail, m ? saddle + P(0, cruiser ? .027f : .117f, -.646f) : saddle - Z * .126f, P(m ? .201f : .054f, .04f, .047f));
            Caliper(rear, m ? -.054f : -.038f, !m);
            var cog = rear + X * (m ? .169f : .074f);
            var chain = b + X * (m ? .169f : .085f);
            float rr = m ? .115f : .051f, cr = m ? .061f : .092f;
            Rod(Steel, cog - X * .018f, cog, rr, round * 2);
            if (m)
            {
                Rod(Graphite, cog, cog + X * .01f, .092f, 22);
                Rod(Alloy, cog, cog + X * .018f, .032f, 12);
                if (near) for (int j = 0; j < 6; j++)
                {
                    var v = cog + Rad(j / 6f) * .066f;
                    Rod(Alloy, v, v + X * .013f, .009f, 6);
                }
            }
            if (near && !m && !bmx) for (int j = 1; j <= 5; j++)
                Rod(Graphite, cog - X * (.004f * j), cog - X * (.004f * j + .002f), rr + j * .006f, 24);
            Vector3 guide = cog + P(.01f, -.124f, .041f);
            if (m || bmx) guide = cog - Y * rr;
            else
            {
                Rod(Graphite, cog, guide, .014f);
                Rod(Steel, guide - X * .014f, guide + X * .014f, .025f);
            }
            Line(Black, .008f, chain + Y * cr, cog + Y * rr, cog - Z * rr, guide, chain - Y * cr);
            if (near) for (int i = 0; i < 28; i++)
            {
                var p = Vector3.Lerp(chain + Y * cr, cog + Y * rr, i / 28f);
                Rod(Alloy, p, p + X * .009f, .004f, 5);
            }
        }
    }
}
