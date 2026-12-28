using UnityEngine;
using static UnityEngine.Mathf;

namespace OurWorld.Vehicle
{
    internal sealed partial class CoachMesh
    {
        internal void TransitGlass()
        {
            // Raked panoramic screen. Side lights leave both sliding door paths clear.
            Vector3 Screen(float t, float h)
            {
                float x = 2 * t - 1;
                return P(1.19f * x, 1.56f + 1.29f * h, 5.04f - .20f * h - .105f * x * x);
            }
            Skin(Glass, round, 4, Screen, Z);
            Skin(Glass, 1, 1, (a, h) => P(2.26f * a - 1.13f, 2.14f + .64f * h, -5.06f), -Z);
            void Windows(int sign, float z, float end, int panes)
            {
                for (int i = 0; i < panes; i++)
                {
                    float a = Lerp(z, end, (float)i / panes), b = Lerp(z, end, (i + 1f) / panes);
                    Skin(Glass, 2, 3, (t, h) => P(sign * (1.26f + .026f * Sin(h * PI)), 1.62f + h * 1.2f, Lerp(a, b, t)), X * sign);
                    if (i > 0) Rod(Black, P(sign * 1.29f, 1.62f, a), P(sign * 1.29f, 2.82f, a), .027f, 6);
                }
            }
            Windows(-1, -4.94f, 4.76f, 7);
            Windows(1, -4.94f, -.99f, 3);
            Windows(1, .29f, 3.05f, 2);
            if (lod == 2) return;
            for (int s = -1; s <= 1; s += 2)
            {
                Line(Graphite, .023f, Screen(s < 0 ? 0 : 1, 0), Screen(s < 0 ? 0 : 1, 1));
                Ball(Graphite, P(1.026f * s, 1.226f, -5.129f), P(.302f, .752f, .091f), 0, .46f);
                for (int j = 0; j < 3; j++)
                    Ball(Tail, P(1.026f * s, 1.014f + .155f * j, -5.18f), P(.211f, .108f, .051f), 0, .53f);
                Ball(Amber, P(1.026f * s, 1.498f, -5.18f), P(.224f, .084f, .051f));
            }
            if (near) for (int j = 0; j < 7; j++)
                Rod(Graphite, P(-.74f, 1.02f + .067f * j, -5.141f), P(.74f, 1.02f + .067f * j, -5.141f), .021f, 6);
        }

        internal void Agricultural(bool combine)
        {
            float y = combine ? 1.61f : .98f, z = combine ? 1.98f : -.51f, x = combine ? .77f : .68f;
            float top = combine ? 3.23f : 2.64f;
            Vector3 Cab(float s, float t, float h) => P(s * (x - .067f * h), Lerp(y, top, h), z + (t - .5f) * (1.31f - .18f * h));
            Ball(Graphite, P(0, y, z), P(x * 2, .169f, 1.41f), 0, .32f);
            Ball(Paint, P(0, top, z), P(x * 2 + .21f, .189f, 1.59f), 0, .36f);
            for (int s = -1; s <= 1; s += 2)
            {
                Skin(Glass, 2, 2, (a, h) => Cab(s, a, h), s * X);
                Skin(Glass, 2, 2, (a, h) => Cab(a * 2 - 1, s < 0 ? 0 : 1, h), s * Z);
                for (int j = 0; j < 2; j++) Rod(Graphite, Cab(s, j, 0), Cab(s, j, 1), .044f, 6);
                var mirror = Cab(s, 1, .78f) + s * X * .263f;
                Rod(Black, Cab(s, 1, .88f), mirror, .026f);
                Ball(Black, mirror, P(.163f, .31f, .114f), 0, .46f);
                Ball(Head, P(s * .52f, top - .011f, z + .776f), P(.212f, .084f, .069f));
                Ball(Tail, P(s * .51f, y + .172f, z - .674f), P(.134f, .094f, .044f));
                if (lod < 2)
                {
                    var p = P(s * (x + .106f), y, z + .33f);
                    Rod(Graphite, p, p - Y * .67f, .021f);
                    for (int i = 0; i < 3; i++) Rod(Steel, p - Y * i * .226f, p - Y * i * .226f - Z * .357f, .031f, 6);
                }
            }
            if (combine)
            {
                Ball(Paint, P(0, 1.773f, -.52f), P(2.41f, 1.62f, 4.25f), 0, .36f);
                Ball(Graphite, P(0, 1.773f, -2.61f), P(1.89f, 1.047f, .124f), 0, .39f);
                if (lod < 2) for (int j = 0; j < 10; j++)
                    Rod(Steel, P(-.88f, 1.36f + j * .096f, -2.67f), P(.88f, 1.36f + j * .096f, -2.67f), .022f, 6);
                return;
            }
            Ball(Graphite, P(0, .658f, .15f), P(.883f, .57f, 3.23f), 0, .39f);
            Ball(Paint, P(0, 1.13f, .967f), P(1.052f, .81f, 1.827f), 6, .493f);
            Ball(Black, P(0, 1.037f, 1.84f), P(.864f, .573f, .157f), 6, .4f);
            Ball(Leather, P(0, 1.347f, -.553f), P(.516f, .185f, .519f), 0, .47f);
            Ball(Black, P(0, 1.616f, -.81f), P(.544f, .655f, .158f), -9, .52f);
            Rod(Graphite, P(.42f, 1.27f, .90f), P(.42f, 2.22f, .9f), .054f);
            Rod(Steel, P(.42f, 1.38f, .90f), P(.42f, 1.97f, .9f), .079f);
            for (int s = -1; s <= 1; s += 2)
            {
                Ball(Head, P(s * .361f, 1.236f, 1.889f), P(.177f, .097f, .067f), 0, .41f);
                Ball(Paint, P(s * .843f, 1.562f, -.851f), P(.59f, .115f, 1.381f), 0, .47f);
                Rod(Steel, P(0, .498f, 1.177f), P(.804f * s, .498f, 1.177f), .097f);
                Rod(Graphite, P(0, .724f, -.85f), P(.853f * s, .724f, -.85f), .134f);
                if (lod < 2) for (int i = 0; i < 6; i++)
                    Rod(Black, P(.52f * s, 1.102f, .53f + .07f * i), P(.52f * s, 1.368f, .58f + .07f * i), .017f, 6);
            }
            if (lod < 2) for (int j = -6; j <= 6; j++) Rod(Steel, P(.05f * j, .839f, 1.923f), P(.05f * j, 1.251f, 1.908f), .012f, 6);
        }
    }

    public sealed partial class VehicleRig
    {
        public static GameObject Commercial(Transform parent, string name, Color paint)
        {
            var root = Node(parent, name);
            var rig = root.gameObject.AddComponent<VehicleRig>();
            string commAsset = "Comm_" + name;
            rig.FleetPart(root, commAsset, lod => FleetLibrary.BuildComposite(commAsset, lod, commAsset + " Body", "Body"));
            if (name == "Tractor")
            {
                for (int i = 0; i < 4; i++)
                {
                    int side = i % 2 == 0 ? -1 : 1;
                    float r = i < 2 ? .498f : .724f;
                    float w = i < 2 ? .32f : .49f;
                    var pivot = Node(root, new[] { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" }[i],
                        new Vector3(side * .85f, r, i < 2 ? 1.177f : -.85f));
                    Vector3 sc = new(-side * (w / FleetLibrary.CarWheelRefWidth), r / FleetLibrary.CarWheelRefRadius, r / FleetLibrary.CarWheelRefRadius);
                    rig.FleetPart(pivot, $"FleetAgWheel {r:F3} {w:F3} {side}",
                        lod => FleetLibrary.BuildTransformed("Wheels_Fleet", "WheelTractor", lod, "Wheels_Fleet WheelTractor", sc, Vector3.zero));
                }
            }
            rig.Finish();
            World.OurWorldModelLibrary.TintMaterialByKeyword(root.gameObject, "BodyPaint", paint);
            return root.gameObject;
        }
    }
}
