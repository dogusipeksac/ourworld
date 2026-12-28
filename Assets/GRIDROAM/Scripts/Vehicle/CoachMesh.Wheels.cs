using UnityEngine;
using static UnityEngine.Mathf;

namespace OurWorld.Vehicle
{
    internal sealed partial class CoachMesh
    {
        internal void Wheel(float radius, float width, int kind, int spokes, bool trail, int size = 0, int rimWidth = 0)
        {
            // kind 0 car, 1 motorbike, 2 cycle. Axle is local X.
            bool bike = kind == 2, car = kind == 0;
            int n = near ? 48 : lod == 1 ? 24 : 12;
            float rim = bike ? radius - width * .84f : car ? .2032f + .0127f * size : .216f;
            float half = width * .5f;
            float wall = (radius - rim) * .5f;
            float rounded(float x) => Sign(x) * Pow(Abs(x), car ? .42f : .84f);
            Patch(Rubber, n, near ? 16 : 8, (a, h) => Rad(a) * (rim + wall + wall * rounded(Cos(Tau * h))) + X * (half * rounded(Sin(Tau * h))),
                (a, h) => Rad(a) * Cos(Tau * h) * half + X * Sin(Tau * h) * wall);
            if (lod == 2)
            {
                if (!bike) Rod(Graphite, -X * half * .84f, X * half * .84f, rim, n);
                else Ring(Graphite, Vector3.zero, rim, .012f, .014f, n);
                return;
            }
            if (near)
            {
                int count = trail ? 36 : 56;
                for (int i = 0; i < count; i++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float a = (i + (s < 0 ? .45f : 0)) / count;
                        float h = trail ? .008f : .002f;
                        Vector3 Track(float t, float k) => X * (half * s * t) + Rad(a + k / count) * (radius + h - wall * (car ? .09f : .54f) * t * t);
                        if (trail)
                        {
                            var q = Quaternion.Euler(a * 360, 0, 0);
                            var c = Track(.45f, 0);
                            Patch(Black, 1, 1, (t, k) => Track(.04f + .83f * t, .62f * k + .2f * t), (_, __) => q * Y);
                            for (int j = 0; j < 2; j++)
                                Patch(Black, 1, 1, (t, k) => Track(.04f + .83f * t, .62f * j + .2f * t) - Rad(a) * k * .016f, (_, __) => q * Z * (2 * j - 1));
                        }
                        else Patch(Black, 3, 1, (t, k) => Track(.02f + .71f * t, .17f * k + .64f * t), (_, __) => Rad(a));
                    }
            }
            Rod(Graphite, -X * half, X * half, bike ? .022f : .063f, n / 2);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * half * (car ? .84f + .04f * rimWidth : .49f);
                if (car || s == 1) Ring(Rim, X * (car ? x : 0), rim, .012f, bike ? .013f : .016f, n);
                if (car)
                {
                    Patch(Graphite, n, 1, (a, h) => Rad(a) * rim + X * x * h, (a, h) => -Rad(a));
                    if (near) Ring(Black, X * s * half, (radius + rim) * .5f, .002f, .003f, n);
                }
                if (!car && s < 0) continue;
                if (car && radius > .43f)
                {
                    // Pressed steel bowl, flanged hub and exposed studs on commercial axles.
                    Rod(Rim, X * x * .38f, X * x * .89f, rim * .959f, n, rim * .82f);
                    Rod(Graphite, X * x * .84f, X * x * 1.11f, rim * .42f, n);
                    if (near) for (int j = 0; j < 10; j++)
                    {
                        var d = Rad(j * .1f);
                        Rod(Black, X * x * .89f + d * rim * .681f, X * x * .9f + d * rim * .681f, rim * .083f, 10);
                        Rod(Alloy, X * x * 1.1f + d * rim * .29f, X * x * 1.2f + d * rim * .29f, .017f, 6);
                    }
                    continue;
                }
                int count = near ? spokes : Min(spokes, 10);
                for (int j = 0; j < count; j++)
                {
                    float a = (float)j / count;
                    if (bike)
                    {
                        Rod(Alloy, Rad(a) * .021f + X * (j % 2 == 0 ? .03f : -.03f), Rad(a + .08f) * rim, near ? .0016f : .0023f, 4);
                        continue;
                    }
                    float w = spokes == 3 ? .052f : spokes > 10 ? .015f : car ? .033f : .022f;
                    Vector3 hub = X * x * .81f + Rad(a) * .04f;
                    Vector3 edge = X * x + Rad(a + .025f) * rim;
                    Rod(Rim, hub, edge, w, 6, w * .68f);
                    if (near && spokes <= 8) Rod(Rim, Vector3.Lerp(hub, edge, .46f), X * x + Rad(a - .026f) * rim, .011f, 6);
                }
                Rod(Rim, X * x * .7f, X * x * .94f, .052f, 16);
                Rod(Black, X * x * .94f, X * x * .97f, .021f, 12);
                if (near) for (int j = 0; j < 5; j++)
                {
                    Vector3 p = X * x * .94f + Rad(j * .2f) * .034f;
                    Rod(Steel, p, p + X * s * .008f, .007f, 6);
                }
            }
            if (!near) return;
            for (int s = -1; s <= 1; s += 2)
            {
                if (bike && s > 0) continue;
                float disc = bike ? .085f : car ? .153f : .142f;
                var hub = X * s * (car ? half * .5f : bike ? .038f : .054f);
                Rod(Steel, hub - X * .004f, hub + X * .004f, disc, 36);
                Rod(Graphite, hub - X * .006f, hub + X * .006f, disc * .55f, 20);
                Ring(Alloy, hub, disc * .87f, .0044f, .002f, 36);
                for (int j = 0; j < 18; j++)
                {
                    Vector3 p = hub + Rad(j / 18f) * disc * .78f;
                    Patch(Black, 5, 1, (a, h) => p + X * s * .0045f + Rad(a) * h * .004f, (a, h) => s * X);
                }
            }
        }
        internal void Caliper(Vector3 p, float x, bool cycle = false)
        {
            if (!near) return;
            Ball(cycle ? Graphite : Brake, p + P(x, cycle ? .05f : .073f, cycle ? -.063f : -.115f),
                cycle ? P(.026f, .054f, .036f) : P(.044f, .125f, .068f), -28, .53f);
        }
    }
}
