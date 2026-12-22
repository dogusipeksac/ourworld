using System;
using OurWorld.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Fishing
{
    /// <summary>Small procedural tackle props: floats, sinkers, baits, lures, net, chair, rod stand, bag.</summary>
    internal static class FishingProps
    {
        public static GameObject Make(string name, Transform parent, SceneryMesh geometry)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = geometry.Finish(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = FishingRodRig.TackleMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Lathe around Y. Points are (radius, height).</summary>
        private static void Lathe(SceneryMesh m, Vector3 at, Vector2[] profile, Func<int, Color> color, int sides = 12)
        {
            for (int i = 0; i + 1 < profile.Length; i++)
            for (int j = 0; j < sides; j++)
            {
                float a = j / (float)sides * Mathf.PI * 2f, b = (j + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 P(Vector2 p, float t) => at + new Vector3(Mathf.Cos(t) * p.x, p.y, Mathf.Sin(t) * p.x);
                m.Quad(m.Point(P(profile[i], a), color(i)), m.Point(P(profile[i + 1], a), color(i)), m.Point(P(profile[i + 1], b), color(i)), m.Point(P(profile[i], b), color(i)));
            }
        }

        public static GameObject Float(Transform parent, GearDef def)
        {
            var m = new SceneryMesh();
            // Drawn larger than life so it reads across the water.
            float s = def.id == "float_sea" ? 1.5f : def.id == "float_waggler" ? .8f : 1.1f;
            Color red = new Color(.92f, .14f, .1f), white = new Color(.95f, .95f, .92f), yellow = new Color(.98f, .8f, .12f);
            Lathe(m, Vector3.zero, new[] { new Vector2(.001f, -.16f * s), new Vector2(.04f * s, -.1f * s), new Vector2(.062f * s, -.02f * s), new Vector2(.055f * s, .03f * s), new Vector2(.02f * s, .08f * s), new Vector2(.001f, .1f * s) },
                i => i < 2 ? white : def.id == "float_sea" ? yellow : red);
            m.Tube(new Vector3(0, .07f * s, 0), new Vector3(0, .26f * s, 0), .009f, red, 6);
            m.Tube(new Vector3(0, .2f * s, 0), new Vector3(0, .3f * s, 0), .013f, yellow, 6);
            return Make("Float", parent, m);
        }

        public static GameObject Bait(Transform parent, BaitDef bait)
        {
            var m = new SceneryMesh();
            Color c = FishingCatalog.ParseColor(bait.color), steel = new Color(.62f, .64f, .68f);
            float s = Mathf.Lerp(.03f, .1f, bait.size);
            m.Tube(Vector3.up * .02f, Vector3.down * .03f, .003f, steel, 5);
            m.Tube(Vector3.down * .03f, new Vector3(.018f, -.04f, 0), .003f, steel, 5);
            if (bait.IsLure || bait.id == "small_fish")
                Lathe(m, Vector3.down * s, new[] { new Vector2(.001f, -s), new Vector2(s * .32f, -s * .3f), new Vector2(s * .36f, s * .2f), new Vector2(.001f, s) }, i => i == 0 ? c * .7f : c, 8);
            else m.Tube(Vector3.up * .005f, Vector3.down * s, s * .3f, c, 7);
            return Make("Bait", parent, m);
        }

        public static GameObject Sinker(Transform parent)
        {
            var m = new SceneryMesh();
            Color lead = new Color(.33f, .34f, .37f);
            Lathe(m, Vector3.zero, new[] { new Vector2(.001f, -.05f), new Vector2(.022f, -.03f), new Vector2(.016f, .0f), new Vector2(.001f, .04f) }, _ => lead, 9);
            return Make("Sinker", parent, m);
        }

        public static GameObject Net(Transform parent, GearDef net)
        {
            var m = new SceneryMesh();
            bool large = net.ratedKg > 10f;
            float r = large ? .34f : .2f, len = Mathf.Min(2.2f, net.reachM);
            Color pole = new Color(.2f, .24f, .28f), mesh = new Color(.2f, .34f, .24f);
            m.Tube(Vector3.zero, Vector3.forward * len, .013f, pole, 7);
            Vector3 c = Vector3.forward * (len + r);
            const int n = 14;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f, b = (i + 1f) / n * Mathf.PI * 2f;
                Vector3 pa = c + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * r, pb = c + new Vector3(Mathf.Sin(b), 0, Mathf.Cos(b)) * r;
                m.Tube(pa, pb, .009f, pole, 5, false);
                Vector3 la = c + new Vector3(Mathf.Sin(a) * r * .6f, -r * 1.1f, Mathf.Cos(a) * r * .6f), lb = c + new Vector3(Mathf.Sin(b) * r * .6f, -r * 1.1f, Mathf.Cos(b) * r * .6f);
                m.Tube(pa, la, .0035f, mesh, 3, false); m.Tube(pa, lb, .0025f, mesh, 3, false); m.Tube(la, lb, .0035f, mesh, 3, false);
                m.Tube(la, c + Vector3.down * r * 1.4f, .003f, mesh, 3, false);
            }
            return Make("LandingNet", parent, m);
        }

        /// <summary>Folding or specimen chair facing +Z, seat top at .44 m.</summary>
        public static GameObject Chair(Transform parent, GearDef chair)
        {
            var m = new SceneryMesh();
            bool deluxe = chair.comfort > .8f;
            Color cloth = deluxe ? new Color(.2f, .26f, .16f) : new Color(.13f, .28f, .4f), frame = new Color(.3f, .32f, .34f);
            float w = deluxe ? .3f : .25f;
            m.Box(new Vector3(0, .42f, 0), new Vector3(w * 2f, .04f, .44f), cloth);
            m.Box(new Vector3(0, .72f, -.25f), new Vector3(w * 2f, .5f, .035f), cloth);
            foreach (float x in new[] { -w, w })
            {
                m.Tube(new Vector3(x, 0, .22f), new Vector3(x, .42f, -.2f), .014f, frame, 6);
                m.Tube(new Vector3(x, 0, -.22f), new Vector3(x, .42f, .2f), .014f, frame, 6);
                m.Tube(new Vector3(x, .4f, -.22f), new Vector3(x, .98f, -.27f), .014f, frame, 6);
                if (deluxe) m.Box(new Vector3(x, .62f, -.02f), new Vector3(.05f, .035f, .4f), cloth * .7f);
            }
            return Make("FishingChair", parent, m);
        }

        /// <summary>Two bank sticks with a bite alarm on the front one. The rod rests along +Z.</summary>
        public static GameObject Stand(Transform parent, out Transform lamp)
        {
            var m = new SceneryMesh();
            Color steel = new Color(.4f, .42f, .45f), dark = new Color(.08f, .09f, .1f);
            void Stick(float z, float h)
            {
                m.Tube(new Vector3(0, 0, z), new Vector3(0, h - .05f, z), .011f, steel, 7);
                m.Tube(new Vector3(0, h - .05f, z), new Vector3(-.05f, h + .04f, z), .008f, dark, 6);
                m.Tube(new Vector3(0, h - .05f, z), new Vector3(.05f, h + .04f, z), .008f, dark, 6);
            }
            Stick(-.2f, .62f); Stick(.62f, .86f);
            m.Box(new Vector3(0, .77f, .62f), new Vector3(.05f, .09f, .04f), dark);
            GameObject go = Make("RodStand", parent, m);
            var led = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.Destroy(led.GetComponent<Collider>());
            led.name = "AlarmLamp";
            led.transform.SetParent(go.transform, false);
            led.transform.localPosition = new Vector3(0, .79f, .595f);
            led.transform.localScale = Vector3.one * .028f;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default")) { name = "AlarmLamp" };
            led.GetComponent<Renderer>().sharedMaterial = mat;
            led.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            lamp = led.transform;
            return go;
        }

        /// <summary>Tackle box, bait tub and bucket marking a fishing spot.</summary>
        public static GameObject Tackle(Transform parent)
        {
            var m = new SceneryMesh();
            Color green = new Color(.16f, .32f, .26f), lid = new Color(.12f, .24f, .2f), tan = new Color(.72f, .58f, .36f), blue = new Color(.2f, .42f, .6f);
            m.Box(new Vector3(0, .13f, 0), new Vector3(.42f, .24f, .24f), green);
            m.Box(new Vector3(0, .27f, 0), new Vector3(.44f, .05f, .26f), lid);
            m.Box(new Vector3(0, .32f, 0), new Vector3(.16f, .03f, .03f), tan);
            m.Tube(new Vector3(.42f, .0f, .05f), new Vector3(.42f, .3f, .05f), .14f, blue, 12);
            m.Tube(new Vector3(.42f, .3f, .05f), new Vector3(.42f, .32f, .05f), .15f, blue * .7f, 12);
            return Make("TackleBox", parent, m);
        }
    }
}
