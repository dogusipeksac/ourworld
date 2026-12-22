using System.Collections.Generic;
using OurWorld.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Fishing
{
    /// <summary>
    /// A rod built from the equipped blank: grip at the origin, tip toward +Z. The blank bends toward the load with
    /// a tip-first curve, guides ride on it and the reel handle turns.
    /// </summary>
    public sealed class FishingRodRig : MonoBehaviour
    {
        private const int Rings = 22, Sides = 6;
        private const float GripBack = .32f;

        private Mesh _blank;
        private Vector3[] _verts, _normals;
        private readonly List<Transform> _guides = new List<Transform>();
        private Transform _handle, _tip;
        private float _length, _flex, _bend;
        private Vector2 _dir = Vector2.down;
        private readonly List<Object> _owned = new List<Object>();
        private string _builtFor;

        public Vector3 TipPosition => _tip != null ? _tip.position : transform.position;
        public Vector3 ReelPosition => transform.TransformPoint(new Vector3(0f, -.11f, .06f));
        public Vector3 HandlePosition => _handle != null ? _handle.TransformPoint(new Vector3(-.075f, .055f, 0f)) : ReelPosition;
        public float Length => _length;

        public static FishingRodRig Create(Transform parent)
        {
            var go = new GameObject("FishingRod");
            go.transform.SetParent(parent, false);
            return go.AddComponent<FishingRodRig>();
        }

        public void Build(GearDef rod, GearDef reel, bool gold)
        {
            string key = rod.id + reel.id + gold;
            if (_builtFor == key) return;
            _builtFor = key;
            Clear();
            _length = rod.lengthM;
            _flex = rod.flex;
            Color blank = gold ? new Color(.86f, .64f, .18f) : rod.id switch
            {
                "rod_beginner" => new Color(.62f, .45f, .22f), "rod_spinning" => new Color(.12f, .2f, .32f), "rod_feeder" => new Color(.16f, .28f, .2f),
                "rod_carp" => new Color(.13f, .13f, .15f), "rod_sea" => new Color(.2f, .3f, .42f), _ => new Color(.34f, .08f, .08f)
            };
            float thick = Mathf.Lerp(.009f, .017f, Mathf.InverseLerp(4f, 60f, rod.ratedKg));
            BuildBlank(blank, thick);

            var body = new SceneryMesh();
            Color cork = new Color(.76f, .6f, .4f), metal = gold ? new Color(.95f, .78f, .3f) : new Color(.55f, .58f, .62f), dark = new Color(.09f, .09f, .1f);
            body.Tube(new Vector3(0, 0, -GripBack), new Vector3(0, 0, -.06f), .0165f, cork, 9);
            body.Tube(new Vector3(0, 0, -.06f), new Vector3(0, 0, .15f), .0145f, dark, 9);
            body.Tube(new Vector3(0, 0, .15f), new Vector3(0, 0, .3f), .015f, cork, 9);
            body.Tube(new Vector3(0, 0, -GripBack - .02f), new Vector3(0, 0, -GripBack), .019f, dark, 9);
            float r = Mathf.Lerp(.032f, .058f, Mathf.InverseLerp(100f, 420f, reel.capacityM));
            body.Box(new Vector3(0, -.05f, .05f), new Vector3(.012f, .08f, .02f), metal);
            body.Tube(new Vector3(0, -.11f, .0f), new Vector3(0, -.11f, .1f), r, metal, 12);
            body.Tube(new Vector3(0, -.11f, .1f), new Vector3(0, -.11f, .125f), r * 1.12f, dark, 12);
            body.Box(new Vector3(-.02f, -.11f, .02f), new Vector3(.05f, .03f, .04f), metal);
            Part("RodBody", transform, body);

            _handle = new GameObject("ReelHandle").transform;
            _handle.SetParent(transform, false);
            _handle.localPosition = new Vector3(-.045f, -.11f, .02f);
            var crank = new SceneryMesh();
            crank.Tube(Vector3.zero, new Vector3(-.03f, 0, 0), .006f, metal, 6);
            crank.Box(new Vector3(-.03f, .028f, 0), new Vector3(.007f, .07f, .012f), metal);
            crank.Tube(new Vector3(-.03f, .055f, 0), new Vector3(-.075f, .055f, 0), .0105f, dark, 7);
            Part("Crank", _handle, crank);

            int guides = Mathf.RoundToInt(_length * 2f);
            for (int i = 0; i < guides; i++)
            {
                var g = new GameObject("Guide").transform;
                g.SetParent(transform, false);
                var ring = new SceneryMesh();
                float gr = Mathf.Lerp(.016f, .004f, i / (float)guides);
                Vector3 c = Vector3.down * (gr + .006f);
                for (int k = 0; k < 8; k++)
                {
                    float a = k / 8f * Mathf.PI * 2f, b = (k + 1) / 8f * Mathf.PI * 2f;
                    ring.Tube(c + new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0) * gr, c + new Vector3(Mathf.Sin(b), Mathf.Cos(b), 0) * gr, .0014f, metal, 4, false);
                }
                Part("Ring", g, ring);
                _guides.Add(g);
            }
            _tip = new GameObject("Tip").transform;
            _tip.SetParent(transform, false);
            _bend = -1f;
            SetLoad(0f, transform.position + transform.forward * 5f, 1f);
        }

        private void Part(string name, Transform parent, SceneryMesh geometry)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Mesh m = geometry.Finish(name);
            _owned.Add(m);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = TackleMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Material _tackle;
        /// <summary>Vertex-coloured lit material shared by all tackle props.</summary>
        public static Material TackleMaterial
        {
            get
            {
                if (_tackle == null) _tackle = new Material(Resources.Load<Shader>("LakeDetails") ?? Shader.Find("Universal Render Pipeline/Lit")) { name = "FishingTackle" };
                return _tackle;
            }
        }

        private void BuildBlank(Color color, float thick)
        {
            _verts = new Vector3[Rings * Sides];
            _normals = new Vector3[_verts.Length];
            var cols = new Color[_verts.Length];
            var tris = new List<int>();
            _radius = thick;
            for (int i = 0; i < Rings; i++)
            for (int j = 0; j < Sides; j++)
            {
                cols[i * Sides + j] = (i % 5 == 4 ? color * .55f : color).linear;
                if (i == 0) continue;
                int a = (i - 1) * Sides + j, b = (i - 1) * Sides + (j + 1) % Sides, c = i * Sides + j, d = i * Sides + (j + 1) % Sides;
                tris.Add(a); tris.Add(c); tris.Add(d); tris.Add(d); tris.Add(b); tris.Add(a);
            }
            _blank = new Mesh { name = "RodBlank" };
            _blank.MarkDynamic();
            _blank.vertices = _verts; _blank.normals = _normals; _blank.colors = cols; _blank.triangles = tris.ToArray();
            _owned.Add(_blank);
            var go = new GameObject("Blank");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _blank;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = TackleMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
        }

        private float _radius;

        /// <summary>Bends the blank. <paramref name="load"/> 1 = rated load.</summary>
        public void SetLoad(float load, Vector3 toward, float dt)
        {
            if (_tip == null) return;
            Vector3 local = transform.InverseTransformPoint(toward);
            Vector2 want = new Vector2(local.x, local.y);
            // Pulling straight along the rod cannot bend it.
            float leverage = Mathf.Clamp01(want.magnitude / Mathf.Max(.1f, new Vector3(local.x, local.y, local.z).magnitude) * 1.25f + .1f);
            if (want.sqrMagnitude > .0001f) _dir = Vector2.Lerp(_dir, want.normalized, 1f - Mathf.Exp(-9f * dt));
            float target = Mathf.Clamp(load, 0f, 1.35f) * leverage;
            float next = _bend < 0f ? target : Mathf.Lerp(_bend, target, 1f - Mathf.Exp(-14f * dt));
            _bend = next;
            float maxAngle = Mathf.Lerp(48f, 118f, _flex) * Mathf.Deg2Rad;
            Vector3 side = new Vector3(_dir.x, _dir.y, 0f).normalized;
            if (side.sqrMagnitude < .5f) side = Vector3.down;

            Vector3 p = new Vector3(0, 0, .28f);
            float step = (_length - .28f) / (Rings - 1);
            int guide = 0;
            for (int i = 0; i < Rings; i++)
            {
                float u = i / (Rings - 1f);
                float angle = _bend * maxAngle * Mathf.Pow(u, 1.7f);   // the tip gives first
                Vector3 fwd = Vector3.forward * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                Quaternion q = Quaternion.LookRotation(fwd, Vector3.up);
                float r = Mathf.Lerp(_radius, .0016f, Mathf.Pow(u, .8f));
                for (int j = 0; j < Sides; j++)
                {
                    float a = j / (float)Sides * Mathf.PI * 2f;
                    Vector3 n = q * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    _normals[i * Sides + j] = n;
                    _verts[i * Sides + j] = p + n * r;
                }
                if (guide < _guides.Count && u >= (guide + 1f) / _guides.Count - .001f) { _guides[guide].localPosition = p; _guides[guide].localRotation = q; guide++; }
                if (i == Rings - 1) { _tip.localPosition = p; _tip.localRotation = q; }
                p += fwd * step;
            }
            _blank.vertices = _verts;
            _blank.normals = _normals;
            _blank.bounds = new Bounds(new Vector3(0, 0, _length * .5f), Vector3.one * (_length * 2.2f));
        }

        public void Crank(float degrees) { if (_handle != null) _handle.Rotate(degrees, 0f, 0f, Space.Self); }

        private void Clear()
        {
            foreach (Transform c in transform) Destroy(c.gameObject);
            foreach (Object o in _owned) Destroy(o);
            _owned.Clear();
            _guides.Clear();
        }

        private void OnDestroy() { foreach (Object o in _owned) Destroy(o); }
    }
}
