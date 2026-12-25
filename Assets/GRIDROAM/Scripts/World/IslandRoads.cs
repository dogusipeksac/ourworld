using System.Collections.Generic;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// The one list of the island's roads that are not in the street layout file: the town grid of the scene, the ring road and
    /// its links, the district boulevards and the west shore. The street builder, the city map and the pedestrians all read it
    /// here, and scripts/world/tidy_streets.py reads this file too; keep one road per line.
    /// </summary>
    public static class IslandRoads
    {
        public readonly struct Road
        {
            public readonly float Ax, Az, Bx, Bz, Width; public readonly int Tier; public readonly string Name; public readonly int Type;
            public Road(float ax, float az, float bx, float bz, float width, int tier, string name = null, int type = 0)
            { Ax = ax; Az = az; Bx = bx; Bz = bz; Width = width; Tier = tier; Name = name; Type = type; }
        }

        /// <summary>East of the strait. Tier: 0 lane, 1 street, 2 boulevard (colour on the map).</summary>
        public static readonly Road[] Fixed =
        {
            new Road(-156f,  186f,  160f,  186f,  8.8f, 1), // Havadis
            new Road(-159f,  142f,  163f,  142f, 19.0f, 2), // Fatih Bulvarı
            new Road(-156f,   96f,  160f,   96f, 10.6f, 1), // Atatürk
            new Road(-154f,   46f,  158f,   46f,  8.6f, 1), // Mürşit
            new Road(-166f,    0f,  155f,    0f,  7.6f, 2), // Selman, from the lake to the farm
            new Road(-154f,  -78f,  158f,  -78f, 10.6f, 2), // Petrol Yolu
            new Road(-154f, -114f,  158f, -114f,  9.2f, 1), // Aziziye
            new Road(-154f, -146f,  158f, -146f,  8.8f, 1), // Zübeyde Hanım
            new Road(-156f, -186f,  160f, -186f,  8.8f, 1), // Kadife
            new Road(-148f, -192f, -148f,  192f,  9.2f, 1), // Eyyubi
            new Road( -85f, -192f,  -85f,  192f,  8.6f, 2), // Seyyid Kutup
            new Road(  99f, -192f,   99f,  192f,  9.0f, 2), // Abdülkadir Udeh
            new Road( 152f, -192f,  152f,  192f,  8.6f, 1), // east ring connector
            new Road(  59f,    3f,   59f,   47f,  7.0f, 0), // Nutuk
            new Road( 101f, -210f,  101f, -186f,  9.8f, 1), // arena gate
            new Road(  -6f,  186f,   -6f,  276f, 11.5f, 2), // Fatih north
            new Road( -60f,  276f,   48f,  276f, 11.0f, 1), // metro avenue
            new Road( 152f,  174f,  226f,  174f, 10.5f, 1), // Kent Meydanı
            new Road(-231f,  186f, -152f,  186f, 10.5f, 2), // Hasanpaşa
            new Road(-166f, -186f, -152f, -186f, 11.0f, 2), // to the Battalgazi market
            new Road(-231f, -170f, -148f, -170f, 11.0f, 1), // Bosna
            new Road( -52f, -262f,  -52f, -212f, 10.5f, 2), // Mimar Sinan north
            new Road( -40f, -204f,  -40f, -186f,  8.0f, 0), // past the house on Kadife
            new Road( -99f, -262f,   -5f, -262f, 10.5f, 1), // Mimar Sinan
            new Road( 214f, -148f,  214f,  -46f, 10.5f, 1), // Turgut Reis
            new Road( 152f, -148f,  280f, -148f, 10.5f, 2), // Demokrasi
            new Road(-350f,  340f,  350f,  340f, 12.0f, 2), // ring road
            new Road(-350f, -340f,  350f, -340f, 12.0f, 2),
            new Road( 350f, -340f,  350f,  340f, 12.0f, 2),
            new Road(-350f, -340f, -350f,  340f, 12.0f, 2),
            new Road(  -6f,  276f,   -6f,  340f, 10.0f, 2),
            new Road( -69f, -340f,  -69f, -262f,  9.0f, 1),
            new Road( 208f,    0f,  350f,    0f, 10.0f, 2),
            new Road(-350f,    0f, -220f,    0f, 10.0f, 2),
            new Road(-210f,  340f, -210f,  376f, 14.0f, 2), // race tracks
            new Road( -10f,  340f,  -10f,  376f, 14.0f, 2)
        };

        /// <summary>Plain asphalt of the west shore, drawn by WestShoreIslandExpansion.</summary>
        public static readonly Road[] West =
        {
            new Road(-350f,    0f, -785f,    0f, 14.0f, 2), // highway and bridge
            new Road(-530f, -236f, -530f,  190f, 12.0f, 2), // Anadolu Sahil Yolu, up to the bull square
            new Road(-530f,  248f, -530f,  306f, 12.0f, 2)
        };

        /// <summary>Streets of the west shore, built with pavements and houses like the ones of the layout file. Every end lies on another road or at a square.</summary>
        public static readonly Road[] WestStreets =
        {
            new Road(-484f,    0f, -484f,  306f, 11.5f, 1, "Söğütlüçeşme Cd.", 0),
            new Road(-508f,    0f, -508f,  146f,  9.5f, 0, "Bahariye Cd.", 2),
            new Road(-508f,  248f, -508f,  306f,  9.5f, 0, "Kumsal Cd.", 2),
            new Road(-484f, -236f, -484f,    0f, 11.0f, 1, "Doğancılar Cd.", 0),
            new Road(-508f, -236f, -508f,    0f,  9.5f, 0, "Hâkimiyeti Milliye Cd.", 2),
            new Road(-530f,   86f, -484f,   86f,  9.5f, 0, "General Asım Gündüz Cd.", 2),
            new Road(-530f,  146f, -484f,  146f,  7.5f, 0, "Caferağa Sk.", 3),
            new Road(-530f,  248f, -484f,  248f,  8.5f, 0, "Mühürdar Cd.", 2),
            new Road(-530f,  306f, -484f,  306f,  7.5f, 0, "Ferit Tek Sk.", 3),
            new Road(-530f,  -86f, -484f,  -86f,  9.0f, 0, "Salacak Sahil Yolu", 2),
            new Road(-530f, -154f, -484f, -154f,  8.5f, 0, "Ahmediye Cd.", 2),
            new Road(-530f, -236f, -484f, -236f,  7.5f, 0, "Aziz Mahmud Hüdayi Sk.", 3),
            new Road(-835f,   46f, -835f,  140f, 12.0f, 1, "Barbaros Blv.", 0),
            new Road(-890f,   46f, -890f,  140f,  9.5f, 0, "Ihlamurdere Cd.", 2),
            new Road(-915f,  140f, -915f,  258f, 10.5f, 1, "Meşrutiyet Cd.", 2),
            new Road(-965f,   46f, -965f,  258f, 12.0f, 1, "Tarlabaşı Blv.", 0),
            new Road(-815f, -118f, -815f,  -46f, 11.0f, 1, "Divanyolu Cd.", 0),
            new Road(-915f, -118f, -915f,  -46f, 10.0f, 1, "Beyazıt Meydanı Cd.", 2),
            new Road(-978f, -272f, -978f,  -46f, 10.5f, 1, "Nuruosmaniye Cd.", 2),
            new Road(-903.5f, -272f, -903.5f, -118f, 8.5f, 0, "Küçük Ayasofya Cd.", 2), // between the mosque square and the bazaar
            new Road(-785f, -272f, -785f,  258f, 14.0f, 2, "Avrupa Sahil Yolu", 2),
            new Road(-785f,  195f, -821f,  195f, 10.0f, 1, "Gözcü Meydanı Cd.", 2),
            new Road(-785f, -195f, -814f, -195f, 10.0f, 1, "Eski Meydan Cd.", 2),      // ends at the square: the mosque stands behind it
            new Road(-965f,   46f, -785f,   46f, 10.0f, 1, "Çırağan Cd.", 2),
            new Road(-965f,  140f, -785f,  140f,  8.5f, 0, "Sinanpaşa Sk.", 2),
            new Road(-965f,  258f, -785f,  258f,  9.0f, 0, "Galip Dede Cd.", 2),
            new Road(-978f,  -46f, -785f,  -46f, 10.0f, 1, "Karaköy Kemeraltı Cd.", 2),
            new Road(-978f, -118f, -785f, -118f,  9.5f, 0, "Alemdar Cd.", 2),
            new Road(-978f, -272f, -785f, -272f, 11.0f, 1, "Kennedy Sahil Yolu", 0)
        };
    }

    /// <summary>Where the asphalt of the roads lies, so that pavements, kerbs and markings of one end where another begins.</summary>
    public sealed class RoadCrossings
    {
        private struct Slab { public Vector2 A, D; public float L, Half, Pad; }
        private readonly List<Slab> _slabs = new List<Slab>(320);
        private readonly List<Vector2> _cut = new List<Vector2>(8);

        public int Add(float ax, float az, float bx, float bz, float width, float pad = 0f)
        {
            Vector2 a = new Vector2(ax, az), b = new Vector2(bx, bz);
            float l = Vector2.Distance(a, b);
            _slabs.Add(new Slab { A = a, D = l > .01f ? (b - a) / l : Vector2.up, L = l, Half = width * .5f, Pad = pad });
            return _slabs.Count - 1;
        }

        /// <summary>The free stretches of a strip along road <paramref name="self"/>, from..to in metres along it, x0..x1 across it.</summary>
        public void Free(int self, float from, float to, float x0, float x1, float gap, List<Vector2> result)
        {
            result.Clear(); _cut.Clear();
            Slab s = _slabs[self];
            Vector2 side = new Vector2(-s.D.y, s.D.x), mid = s.A + s.D * ((from + to) * .5f);
            float reach = (to - from) * .5f + Mathf.Max(Mathf.Abs(x0), Mathf.Abs(x1));
            for (int i = 0; i < _slabs.Count; i++)
            {
                if (i == self) continue;
                Slab o = _slabs[i];
                Vector2 c = o.A + o.D * (o.L * .5f);
                float far = reach + o.L * .5f + o.Half + 2f;
                if ((c - mid).sqrMagnitude > far * far) continue;
                float lo = float.MaxValue, hi = float.MinValue;
                for (int k = 0; k < 3; k++)
                {
                    Vector2 p = s.A + side * Mathf.Lerp(x0, x1, k * .5f) - o.A;
                    float a = from, b = to;
                    if (!Clip(Vector2.Dot(p, o.D), Vector2.Dot(s.D, o.D), -o.Pad, o.L + o.Pad, ref a, ref b)) continue;
                    if (!Clip(p.x * -o.D.y + p.y * o.D.x, s.D.x * -o.D.y + s.D.y * o.D.x, -o.Half, o.Half, ref a, ref b)) continue;
                    lo = Mathf.Min(lo, a); hi = Mathf.Max(hi, b);
                }
                if (hi > lo) _cut.Add(new Vector2(lo - gap, hi + gap));
            }
            _cut.Sort((p, q) => p.x.CompareTo(q.x));
            float at = from;
            foreach (Vector2 c in _cut)
            {
                if (c.x > at) result.Add(new Vector2(at, Mathf.Min(c.x, to)));
                at = Mathf.Max(at, c.y);
                if (at >= to) break;
            }
            if (at < to) result.Add(new Vector2(at, to));
        }

        private static bool Clip(float p, float d, float min, float max, ref float a, ref float b)
        {
            if (Mathf.Abs(d) < 1e-5f) return p >= min && p <= max;
            float t0 = (min - p) / d, t1 = (max - p) / d;
            if (t0 > t1) (t0, t1) = (t1, t0);
            a = Mathf.Max(a, t0); b = Mathf.Min(b, t1);
            return a < b;
        }

        public bool OnRoad(Vector3 at, float margin)
        {
            foreach (Slab s in _slabs)
            {
                Vector2 p = new Vector2(at.x, at.z) - s.A;
                float t = Vector2.Dot(p, s.D);
                if (t > -s.Pad - margin && t < s.L + s.Pad + margin && Mathf.Abs(p.x * -s.D.y + p.y * s.D.x) < s.Half + margin) return true;
            }
            return false;
        }

        /// <summary>Two roads that end in the same place at a right angle: half the width of the other one, and which side of this road is the outer one
        /// (1 is the side of (-D.y, D.x)). 0 where a road goes on past the corner.</summary>
        public float Corner(int self, bool atEnd, out int outer)
        {
            outer = 0;
            Slab s = _slabs[self];
            Vector2 end = atEnd ? s.A + s.D * s.L : s.A;
            float half = 0f;
            for (int i = 0; i < _slabs.Count; i++)
            {
                if (i == self) continue;
                Slab o = _slabs[i];
                bool a = (o.A - end).sqrMagnitude < 1.2f, b = (o.A + o.D * o.L - end).sqrMagnitude < 1.2f;
                if (!a && !b)
                {
                    Vector2 p = end - o.A;
                    float t = Vector2.Dot(p, o.D);
                    if (t > 0f && t < o.L && Mathf.Abs(p.x * -o.D.y + p.y * o.D.x) < o.Half) return 0f;
                    continue;
                }
                Vector2 away = a ? o.D : -o.D;
                if (half > 0f || Mathf.Abs(Vector2.Dot(away, s.D)) > .2f) return 0f;
                half = o.Half;
                outer = Vector2.Dot(away, new Vector2(-s.D.y, s.D.x)) > 0f ? -1 : 1;
            }
            return half;
        }

        /// <summary>How far the outer edge of a road must reach past its end to meet the next piece of a bent street (tangent of half the bend).</summary>
        public float Bend(int self, bool atEnd)
        {
            Slab s = _slabs[self];
            Vector2 end = atEnd ? s.A + s.D * s.L : s.A;
            float best = 0f;
            for (int i = 0; i < _slabs.Count; i++)
            {
                if (i == self) continue;
                Slab o = _slabs[i];
                bool a = (o.A - end).sqrMagnitude < 1.2f, b = (o.A + o.D * o.L - end).sqrMagnitude < 1.2f;
                if (!a && !b) continue;
                float turn = Vector2.Angle(atEnd ? s.D : -s.D, a ? o.D : -o.D);
                if (turn < 75f) best = Mathf.Max(best, Mathf.Tan(turn * .5f * Mathf.Deg2Rad));
            }
            return best;
        }
    }
}
