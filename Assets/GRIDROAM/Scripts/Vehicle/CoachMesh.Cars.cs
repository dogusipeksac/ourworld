using UnityEngine;
using static UnityEngine.Mathf;

namespace OurWorld.Vehicle
{
    public enum CoachStyle { Classic, Compact, Executive, Coupe, GT, Utility, Pickup, Van, Patrol }
    internal readonly struct Chassis
    {
        public readonly float length, width, height, belt, rear, front, roofRear, roofFront, track, backAxle, axle, radius, tyre;
        public Chassis(float l, float w, float h, float b, float rear, float front, float rr, float rf, float track, float back, float axle, float radius, float tyre)
        {
            length = l; width = w; height = h; belt = b; this.rear = rear; this.front = front; roofRear = rr; roofFront = rf;
            this.track = track; backAxle = back; this.axle = axle; this.radius = radius; this.tyre = tyre;
        }
        public static Chassis Of(CoachStyle style) => style switch
        {
            CoachStyle.Compact => new(3.90f, 1.79f, 1.51f, .94f, -1.87f, 1.14f, -1.48f, .40f, .80f, -1.22f, 1.22f, .32f, .192f),
            CoachStyle.Executive => new(4.91f, 1.93f, 1.45f, .95f, -1.94f, 1.09f, -1.12f, .23f, .85f, -1.46f, 1.47f, .35f, .235f),
            CoachStyle.Coupe => new(4.36f, 1.96f, 1.32f, .88f, -1.94f, .99f, -.89f, .06f, .87f, -1.30f, 1.34f, .34f, .24f),
            CoachStyle.GT => new(4.58f, 2.03f, 1.22f, .855f, -1.74f, 1.52f, -.72f, .44f, .89f, -1.39f, 1.42f, .34f, .27f),
            CoachStyle.Utility => new(4.62f, 1.98f, 1.79f, 1.09f, -2.22f, 1.23f, -1.85f, .54f, .88f, -1.38f, 1.42f, .38f, .248f),
            CoachStyle.Pickup => new(5, 1.98f, 1.82f, 1.14f, -.68f, 1.34f, -.53f, .63f, .87f, -1.56f, 1.56f, .37f, .256f),
            CoachStyle.Van => new(5.04f, 1.99f, 2.22f, 1.18f, -2.47f, 1.96f, -2.33f, 1.33f, .88f, -1.56f, 1.58f, .36f, .226f),
            _ => new(4.42f, 1.88f, 1.46f, .94f, -1.58f, .99f, -.99f, .31f, .84f, -1.32f, 1.38f, .34f, .21f)
        };
    }
    internal sealed partial class CoachMesh
    {
        internal void Car(CoachStyle style, int bumper = 0, int lamp = 0)
        {
            var c = Chassis.Of(style);
            bool gt = style == CoachStyle.GT, sport = gt || style == CoachStyle.Coupe, van = style == CoachStyle.Van,
                truck = style == CoachStyle.Pickup, tall = van || truck || style == CoachStyle.Utility,
                vintage = style == CoachStyle.Classic, patrol = style == CoachStyle.Patrol;
            float l = c.length / 2, w = c.width / 2, r = c.radius, floor = tall ? .235f : sport ? .12f : .17f;
            int n = near ? 60 : lod == 1 ? 34 : 20;
            float End(float z) => Pow(Abs(z / l), 6);
            float Width(float z) => w * (1 - (sport ? .135f : tall ? .047f : .083f) * End(z) - .024f * Exp(-z * z * 1.8f));
            float Belt(float z) => c.belt - (z > 0 ? (sport ? .255f : .116f) : .049f) * End(z) - .018f * z;
            Vector3 Side(float s, float z, float t)
            {
                float y = Lerp(floor, Deck(1, z).y, t);
                float h = t;
                return P(s * (Width(z) + (-.052f * (1 - h) + .026f * Sin(h * PI) + .013f * Exp(-Pow((h - .82f) * 14, 2))) * Sin(PI * t) * (1 - End(z)) * Clamp01(6 * (Min(Abs(z - c.axle), Abs(z - c.backAxle)) - r - (tall ? .106f : .076f)))), y, z);
            }
            Vector3 Deck(float x, float z)
            {
                float u = Abs(x);
                return P(x * Width(z), Belt(z) + .032f * (1 - u * u) - .048f * Pow(u, 12) +
                    (sport ? .063f : .026f) * Exp(-Pow((u - .79f) * 8, 2)), z);
            }
            float top = tall ? .855f : sport ? .704f : .785f;
            Vector3 Roof(float x, float t) => P(x * w * top * (1 - .045f * Pow(2 * t - 1, 2)),
                c.height - .052f * x * x - .031f * Pow(2 * t - 1, 2), Lerp(c.roofRear, c.roofFront, t));
            Vector3 Sill(float s, float t) => Deck(.934f * s, Lerp(c.rear, c.front, t));
            Vector3 Pane(float s, float t, float h) => Vector3.Lerp(Sill(s, t), Roof(s, t), h) + X * s * .027f * Sin(PI * h) * Sin(PI * t);
            int k = near ? 16 : lod == 1 ? 10 : 6;
            Skin(Paint, k, k, (a, t) => Roof(2 * a - 1, t), Y);
            Skin(Black, 1, 1, (a, t) => P(w * (a * 2 - 1) * .7f, floor, Lerp(-l, l, t)), -Y);
            if (lod < 2)
            {
                float seatY = Clamp(c.height - 1.01f, .266f, .68f);
                float seatZ = van ? .86f : truck ? .12f : gt ? -.086f : -.25f;
                Ball(Black, P(0, c.belt - .12f, c.front - .315f), P(w * 1.69f, .245f, .58f), 0, .45f);
                Ball(Black, P(0, seatY + .002f, seatZ), P(1.5f, .154f, .827f), 0, .41f);
                Ball(Black, P(0, c.belt - .056f, c.rear + .23f), P(1.51f, .134f, .462f), 0, .5f);
                if (!truck && !van && !sport)
                    Ball(Leather, P(0, c.belt - .22f, c.rear + .48f), P(1.47f, .502f, .224f), -12, .46f);
                for (int s = -1; s <= 1; s += 2)
                {
                    Ball(Leather, P(.383f * s, seatY + .222f, seatZ - .177f), P(.465f, .62f, .153f), -15, .49f);
                    Ball(Black, P(.383f * s, seatY + .612f, seatZ - .277f), P(.295f, .235f, .14f), -12, .55f);
                }
            }
            // Inner door cards and ceiling are also visible through the opposite glass.
            if (lod < 2)
            {
                Skin(Black, 6, 4, (a, t) => Roof(2 * a - 1, t) - Y * .012f, -Y);
                for (int s = -1; s <= 1; s += 2)
                {
                    Skin(Graphite, 10, 3, (a, h) => Sill(s, a) - X * s * .048f - Y * (h * .54f + .012f), -s * X);
                    Skin(Black, 8, 1, (a, h) => Sill(s, a) - X * s * h * .071f - Y * .015f, Y);
                }
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int s = sign;
                float end = s * l, baseZ = s < 0 ? c.rear : c.front, y = Belt(end);
                Skin(Paint, k, k / 2, (a, t) => Deck(a * 2 - 1, Lerp(baseZ, end, t)), Y);
                Skin(Paint, k, 8, (a, t) => Vector3.Lerp(P((2 * a - 1) * Width(end), floor, end), Deck(a * 2 - 1, end), t)
                    + Z * s * .025f * Sin(PI * t) * Sin(PI * a), Z * s);
                Vector3 Screen(float a, float h) => Vector3.Lerp(Deck(a * .934f, baseZ), Roof(a, s < 0 ? 0 : 1), h) + Z * s * .032f * Sin(PI * h) * (1 - a * a);
                Skin(van && s < 0 ? Paint : Glass, k, 5, (a, h) => Screen(a * 2 - 1, h), Z * s);
                if (lod < 2)
                {
                    for (int j = 0; j < 2; j++)
                        Skin(Black, k, 1, (a, h) => Screen(2 * a - 1, j == 0 ? h * .048f : 1 - h * .057f) + Z * s * .003f, Z * s);
                    Skin(Carbon, 10, 2, (a, h) => P((a * 2 - 1) * (Width(end) - .039f), floor + .064f * h, end + s * (.036f + .035f * bumper - .026f * h)), s * Z);
                }
                // Open wheel wells, rolled arch returns and the rocker between them.
                float arch = r + (tall ? .106f : .076f);
                float last = -l;
                foreach (float axle in new[] { c.backAxle, c.axle, l + arch })
                {
                    float a = last, b = axle - arch;
                    Skin(Paint, Max(3, RoundToInt((b - a) * n / l)), near ? 10 : 4, (t, h) => Side(s, Lerp(a, b, t), h), s * X);
                    if (axle > l) break;
                    Vector3 Arc(float t, float d)
                    {
                        float z = axle - (arch + d) * Cos(t * PI);
                        return P(s * Width(z), r + (arch + d) * Sin(t * PI), z);
                    }
                    Vector3 Arch(float t, float h)
                    {
                        var p = Arc(t, 0);
                        return Vector3.Lerp(p, Side(s, p.z, 1), h) + X * s * .014f * Sin(PI * h) * Sin(PI * t);
                    }
                    Skin(Paint, k, 8, Arch, X * s);
                    for (int j = -1; j <= 1; j += 2)
                    {
                        float z = axle + j * arch;
                        Skin(Black, 1, 1, (t, h) => P(s * (Width(z) - .30f * t), Lerp(floor, r, h), z), -j * Z);
                    }
                    Skin(Black, k, 2, (t, h) => Vector3.Lerp(Arc(t, 0), P(s * (Width(axle) - .29f), r, axle), h) - X * s * .29f * (1 - h), s * X);
                    Skin(Black, k, 1, (t, h) => Arc(t, 0) - X * s * h * .30f, -Y);
                    if (near)
                    {
                        // A dark inner lip under the rolled fender prevents daylight through the arch.
                        Skin(Graphite, k, 1, (t, h) => Arc(t, -.009f * h) - X * s * .005f, X * s);
                        for (int dir = -1; dir <= 1; dir += 2)
                        {
                            var point = Arc(dir < 0 ? 0 : 1, 0);
                            Rod(tall ? Graphite : Paint, point, point - Y * (r - floor), tall ? .024f : .009f, 6);
                        }
                    }
                    if (lod < 2)
                    {
                        Skin(tall ? Graphite : Paint, k, 3, (t, h) => Arc(t, h * (tall ? .045f : .022f)) + X * s * .014f * Sin(h * PI), X * s);
                        Rod(Graphite, P(s * .55f, .28f, axle), P(s * c.track, r, axle), .034f);
                        Rod(Steel, P(s * (c.track - .14f), r, axle), P(s * (c.track - .19f), r + .32f, axle), .036f);
                    }
                    last = axle + arch;
                }
                Skin(Paint, n, 6, (a, h) => Deck(s * Lerp(.934f, 1, h), Lerp(c.rear, c.front, a)), Y);
                float pillar = van ? .65f : gt ? .29f : sport ? .19f : .094f;
                Skin(Glass, k, 6, (a, h) => Pane(s, Lerp(pillar, .968f, a), h), X * s);
                void Strip(float start, float stop, int mat) => Skin(mat, 4, 5, (a, h) => Pane(s, Lerp(start, stop, a), h) + X * s * (mat == Paint ? 0 : .005f), X * s);
                Strip(0, pillar, Paint);
                Strip(.968f, 1, Paint);
                if (!sport && !van && !truck) Strip(.462f, .509f, Black);
                if (tall && !truck && !van) Strip(.217f, .245f, Black);
                if (lod < 2)
                {
                    for (int j = 0; j < 2; j++) Skin(j == 0 && !sport ? Alloy : Black, k, 1,
                        (a, h) => Pane(s, a, j == 0 ? .04f * h : 1 - .052f * h) + X * s * .007f, s * X);
                    int doors = truck || sport || van ? 1 : 2;
                    for (int d = 0; d <= doors; d++)
                    {
                        float z = d == doors ? c.axle - arch - .055f : d == 0 ? c.backAxle + arch + .095f : -.155f;
                        if (truck && d == 0) z = -.54f;
                        if (van && d == 0) z = .37f;
                        if (d < doors)
                        {
                            var handle = Side(s, z + .17f, .86f) + X * s * .013f;
                            Ball(Black, handle, P(.028f, .052f, .207f), 0, .56f);
                            Rod(vintage ? Alloy : Paint, handle - Z * .079f + X * s * .017f, handle + Z * .079f + X * s * .017f, .016f);
                        }
                        if (near) Skin(Black, 1, 12, (a, h) => Side(s, z + .009f * a + .042f * Sin(PI * h), h) + X * s * .002f, X * s);
                    }
                    Ball(Carbon, P(w * s - .028f * s, floor + .029f, 0), P(.096f, .093f, c.axle - c.backAxle - 2 * arch), 0, .43f);
                    Vector3 mirror = P((w + .073f) * s, c.belt + .141f, c.front - .314f);
                    Rod(Graphite, Sill(s, .92f), mirror, .032f);
                    Ball(sport ? Carbon : Paint, mirror, P(.232f, .135f, .154f), 0, .56f);
                    Ball(Alloy, mirror - Z * .066f, P(.177f, .094f, .022f), 0, .56f);
                    if (gt)
                    {
                        Skin(Carbon, 8, 5, (a, h) => Side(s, -.94f + .26f * a * h + .11f * a, .21f + .61f * h) + s * X * .01f, X * s);
                        for (int j = 0; j < 3; j++)
                            Line(Graphite, .01f, Side(s, -.92f, .42f + j * .12f) + s * X * .022f, Side(s, -.71f, .4f + j * .12f) + s * X * .022f);
                    }
                    // Painted returns at the base of the screen and an inset gasket.
                    for (int j = 0; j < 2; j++)
                    {
                        float z = j == 0 ? c.rear : c.front;
                        Skin(Paint, 5, 1, (a, h) => Vector3.Lerp(Deck(a * .934f * s, z), Deck(a * .934f * s, z + (j == 0 ? .046f : -.046f)), h), Y);
                    }
                    if (near)
                    {
                        var tip = Deck(s * .7f, c.front) + Y * .016f;
                        Line(Black, .008f, tip, tip - X * s * .204f + Y * .034f, tip - X * s * .576f + Y * .041f);
                    }
                    if (tall)
                    {
                        Ball(Graphite, P(s * (w - .025f), .415f, 0), P(.072f, .143f, c.axle - c.backAxle - .86f), 0, .36f);
                        if (van)
                        {
                            Skin(Graphite, 12, 1, (a, h) => Pane(s, .047f + .53f * a, .463f + .035f * h) + s * X * .013f, s * X);
                            Skin(Black, 1, 6, (a, h) => Pane(s, .396f + .004f * a, h) + s * X * .011f, s * X);
                        }
                    }
                    for (int j = 0; j < 2; j++)
                    {
                        float a = j == 0 ? c.front : c.rear, b = j == 0 ? l : -l;
                        if (truck && j == 1) continue;
                        Skin(Black, 1, k, (t, h) => Deck(s * (.63f + .008f * t + .045f * h), Lerp(a, b, h)) + Y * .003f, Y);
                    }
                }
                float fy = Belt(l) - (sport ? .09f : .135f), ry = Belt(-l) - .16f;
                float cx = Width(l) * .68f;
                if (vintage)
                {
                    Rod(Black, P(s * cx, fy, l), P(s * cx, fy, l + .047f), .117f, 2 * round);
                    Rod(Head, P(s * cx, fy, l + .05f), P(s * cx, fy, l + .063f), .089f, 2 * round);
                }
                else
                {
                    Vector3 Lamp(float a, float h)
                    {
                        float span = tall ? .149f : sport ? .096f : .123f;
                        float dip = sport ? .072f : style == CoachStyle.Compact ? .05f : .018f;
                        float x = cx - .187f + .38f * a + .014f * h;
                        return P(s * x, fy + dip * a + (h - .5f) * span * (.63f + .37f * Sin(PI * a)), l + .031f + .009f * Sin(PI * a));
                    }
                    Skin(Black, 6, 2, Lamp, Z);
                    Skin(Head, 6, 1, (a, h) => Lamp(a, .76f + .096f * h) + Z * .003f, Z);
                    if (lod < 2)
                    {
                        Skin(Steel, 6, 1, (a, h) => Lamp(a, .035f * h) + Z * .003f, Z);
                        Skin(Head, 1, 3, (a, h) => Lamp(.926f + .031f * a, .17f + .64f * h) + Z * .003f, Z);
                        Skin(Black, 6, 1, (a, h) => Lamp(a, 0) - Z * .045f * h, -Y);
                        Skin(Black, 6, 1, (a, h) => Lamp(a, 1) - Z * .045f * h, Y);
                    }
                    if (lod < 2) for (int j = 0; j < 2 + lamp; j++)
                    {
                        var p = Lamp(.18f + j * .22f, .37f);
                        float lens = sport ? .016f : .024f;
                        Rod(Alloy, p, p + Z * .008f, lens * 1.29f, round);
                        Rod(Head, p, p + Z * .012f, lens, round);
                    }
                }
                Vector3 tail = P(s * .615f, ry, -l - .032f);
                Ball(Black, tail, P(.464f, .152f, .064f), 0, .39f);
                for (int j = 0; j < (sport ? 2 : 1); j++)
                    Ball(Tail, tail + P(0, j * .045f, -.031f), P(.407f, sport ? .024f : .075f, .031f), 0, .42f);
                if (lod < 2)
                {
                    Ball(Reverse, tail + P(-s * .124f, -.05f, -.033f), P(.114f, .021f, .024f));
                    var tip = P(s * (gt ? .24f : .658f), floor + .081f, -l - .088f);
                    Rod(Alloy, tip + Z * .19f, tip, sport ? .065f : .045f);
                    Rod(Black, tip, tip - Z * .003f, sport ? .054f : .035f);
                    if (sport || bumper > 0) Ball(Carbon, P(s * .59f, floor + .162f, l + .024f), P(.29f, .184f, .063f), 0, .44f);
                    if (truck) Ball(Graphite, P(.87f * s, c.belt, -1.56f), P(.105f, .088f, 1.77f), 0, .34f);
                    if (patrol) Ball(TrimBlue, P(s * (w - .018f), .614f, 0), P(.047f, .186f, 1.76f), 0, .34f);
                }
            }
            // Continuous bumper skins, separate lower valance, diffuser and brightwork.
            for (int s = -1; s <= 1; s += 2)
            {
                float y = floor + (tall ? .26f : sport ? .205f : .21f);
                if (lod == 2) continue;
                if (vintage || tall)
                    Ball(vintage ? Alloy : Graphite, P(0, y - .051f, s * (l + .019f)), P(w * 1.96f, tall ? .144f : .074f, .118f), 0, .34f);
                if (s == -1)
                {
                    if (sport)
                    {
                        Ball(Black, P(0, c.belt - .208f, -l - .023f), P(1.705f, .177f, .059f), 0, .31f);
                        Ball(Tail, P(0, c.belt - .205f, -l - .058f), P(.895f, .019f, .017f));
                        for (int j = -3; j <= 3; j++)
                            Ball(Carbon, P(j * .123f, floor + .049f, -l - .034f), P(.021f, .113f, .235f), -10, .45f);
                    }
                    if (truck || van)
                    {
                        Ball(Black, P(0, c.belt - .157f, -l - .024f), P(.264f, .077f, .063f), 0, .4f);
                        if (van) Rod(Black, P(0, c.belt, -l), P(0, c.height - .08f, c.roofRear), .014f);
                    }
                    continue;
                }
                if (near)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float x = side * .597f;
                        if (sport || bumper > 0)
                        {
                            for (int j = -1; j <= 1; j++)
                                Rod(Graphite, P(x + .056f * j, floor + .091f, l + .052f), P(x + .056f * j + .021f * side, floor + .221f, l + .055f), .011f);
                        }
                        if (tall)
                        {
                            Rod(Black, P(x, y - .054f, l + .062f), P(x, y - .054f, l + .088f), .067f);
                            Rod(Head, P(x, y - .054f, l + .089f), P(x, y - .054f, l + .091f), .042f);
                        }
                    }
                }
            }
            float gy = sport ? floor + .174f : Belt(l) - .194f;
            Ball(Black, P(0, gy, l + .027f), P(sport ? .814f : .743f, sport ? .212f : .275f, .073f), 0, .32f);
            if (lod < 2)
            {
                if (style == CoachStyle.Executive || truck)
                {
                    for (int i = -10; i <= 10; i++)
                        Rod(Alloy, P(.031f * i, gy - .117f, l + .072f), P(.031f * i, gy + .117f, l + .072f), .006f, 5);
                }
                else for (int i = -3; i <= 3; i++)
                {
                    float y = gy + i * .027f;
                    Skin(vintage ? Alloy : Steel, 10, 1, (t, h) => P(.687f * (t - .5f), y + h * .008f, l + .073f), Z);
                }
                if (sport)
                {
                    Skin(Carbon, 20, 3, (t, h) => P((t - .5f) * 1.677f, floor + .027f * h, l + .09f + .039f * bumper - .041f * h), Z);
                    Skin(Carbon, 20, 2, (t, h) => P((t - .5f) * 1.677f, floor + .027f, l + .049f + .039f * bumper - .122f * h), Y);
                    for (int s = -1; s <= 1; s += 2)
                        Skin(Graphite, 12, 2, (t, h) => Side(s, Lerp(c.backAxle + archGap(), c.axle - archGap(), t), .067f + .056f * h) + s * X * .012f, X * s);
                    float archGap() => r + .083f;
                }
                Ball(Carbon, P(0, floor + .109f, -l - .028f), P(1.57f, .157f, .061f), 0, .42f);
                if (!sport) Ball(Black, P(0, floor + .117f, l + .026f), P(1.22f, .115f, .05f), 0, .4f);
                Ball(White, P(0, c.belt - .413f, -l - .034f), P(.472f, .114f, .034f), 0, .3f);
                if (truck) Ball(Rubber, P(0, c.belt + .028f, -1.57f), P(1.64f, .074f, 1.73f), 0, .25f);
            }
            // Round the nose and tail as one assembly so lenses and shut lines follow the sheet metal.
            foreach (var layer in layers.Values)
                for (int i = 0; i < layer.v.Count; i++)
                {
                    var p = layer.v[i];
                    float f = Clamp01((Abs(p.z) - l + .39f) / .39f);
                    if (f <= 0) continue;
                    float u = p.x / w;
                    float sweep = sport ? .176f : tall ? .091f : .127f;
                    float dz = sweep * u * u * f * f * (3 - 2 * f);
                    var normal = layer.normals[i];
                    normal.x += normal.z * Sign(p.z) * 2 * sweep * u * f * f * (3 - 2 * f) / w;
                    normal.y += normal.z * Sign(p.z) * .13f * (p.y - .515f);
                    layer.normals[i] = normal.normalized;
                    layer.v[i] = p - Z * Sign(p.z) * (dz + .056f * f * f * Pow(p.y - .515f, 2));
                }
            if (patrol)
            {
                Ball(Black, P(0, c.height + .034f, 0), P(1.24f, .066f, .26f));
                Ball(Red, P(-.32f, c.height + .104f, 0), P(.58f, .102f, .19f));
                Ball(Blue, P(.32f, c.height + .104f, 0), P(.58f, .102f, .19f));
            }
        }
    }
}
