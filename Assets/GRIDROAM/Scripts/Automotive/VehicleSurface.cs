using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.Automotive
{
    /// <summary>
    /// Dirt, foam and water on the panels of a car, held in 640 cells of car space (five sides, 16x8). Everything that
    /// cleans or soils the car changes cells, so what is washed is exactly what was touched.
    /// </summary>
    public sealed class DirtMask
    {
        public const int W = 16, H = 8, Tiles = 5, Cells = W * H * Tiles;
        public readonly float[] Mud = new float[Cells], Dust = new float[Cells], Stain = new float[Cells], Wax = new float[Cells], Foam = new float[Cells], Wet = new float[Cells];
        /// <summary>Front-left, front-right, rear-left, rear-right.</summary>
        public readonly float[] Wheels = new float[4];
        public Vector3 Center = new Vector3(0f, .8f, 0f), Half = new Vector3(.95f, .7f, 2.2f);
        public bool Dirty = true;

        public static int Index(int tile, int x, int y) => (tile * H + y) * W + x;

        public static int TileOf(Vector3 n) => n.y > .55f ? 0 : Mathf.Abs(n.x) * 1.15f >= Mathf.Abs(n.z) ? (n.x < 0f ? 1 : 2) : n.z > 0f ? 3 : 4;

        /// <summary>Car-space centre of a cell, on the bounding box of the body.</summary>
        public Vector3 CellPosition(int index)
        {
            int tile = index / (W * H), y = index / W % H, x = index % W;
            float u = (x + .5f) / W * 2f - 1f, v = (y + .5f) / H * 2f - 1f;
            Vector3 q = tile == 0 ? new Vector3(v, 1f, u) : tile == 1 ? new Vector3(-1f, v, u) : tile == 2 ? new Vector3(1f, v, u) : tile == 3 ? new Vector3(u, v, 1f) : new Vector3(u, v, -1f);
            return Center + Vector3.Scale(q, Half);
        }

        /// <summary>Visits the cells of the touched side within a radius; weight falls off to the edge.</summary>
        public void Around(Vector3 carPoint, Vector3 carNormal, float radius, Action<int, float> visit)
        {
            int tile = TileOf(carNormal);
            for (int i = tile * W * H; i < (tile + 1) * W * H; i++)
            {
                Vector3 d = CellPosition(i) - carPoint;
                if (tile == 0) d.y = 0f; else if (tile <= 2) d.x = 0f; else d.z = 0f;
                float m = d.magnitude;
                if (m < radius) visit(i, 1f - .6f * m / radius);
            }
            Dirty = true;
        }

        public float Dirt(int i) => Mathf.Clamp01(Mud[i] + .6f * Dust[i] + .35f * Stain[i]);

        public float Dirtiness
        {
            get
            {
                float s = 0f;
                for (int i = 0; i < Cells; i++) s += Dirt(i);
                float w = (Wheels[0] + Wheels[1] + Wheels[2] + Wheels[3]) * .25f;
                return Mathf.Clamp01(s / Cells * .85f + w * .15f);
            }
        }

        public float Average(float[] a) { float s = 0f; foreach (float v in a) s += v; return s / a.Length; }

        /// <summary>Water jet. Loose dust goes at once, mud needs power, foam loosens both. Returns the dirt removed.</summary>
        public float Rinse(int i, float power)
        {
            float before = Dirt(i), soap = 1f + 1.3f * Foam[i];
            Mud[i] = Mathf.Max(0f, Mud[i] - power * soap * .55f);
            Dust[i] = Mathf.Max(0f, Dust[i] - power * soap * 1.3f);
            Stain[i] = Mathf.Max(0f, Stain[i] - power * soap * .25f);
            Foam[i] = Mathf.Max(0f, Foam[i] - power * 1.1f);
            Wet[i] = 1f;
            return before - Dirt(i);
        }

        public void AddFoam(int i, float amount) { Foam[i] = Mathf.Min(1f, Foam[i] + amount); Wet[i] = Mathf.Max(Wet[i], .7f); }

        /// <summary>Sponge or brush. On a dry dirty panel it grinds the dirt into the paint: the return value is scratching.</summary>
        public float Scrub(int i, float amount)
        {
            float lubricated = Mathf.Max(Foam[i], Wet[i] * .45f);
            float scratch = lubricated < .2f ? Mud[i] * amount : 0f;
            float k = amount * (.25f + 1.5f * lubricated);
            Mud[i] = Mathf.Max(0f, Mud[i] - k * .8f); Dust[i] = Mathf.Max(0f, Dust[i] - k * 1.4f); Stain[i] = Mathf.Max(0f, Stain[i] - k * .8f);
            return scratch;
        }

        /// <summary>Towel or blower: takes the water off before it can leave marks.</summary>
        public void Dry(int i, float amount) { Wet[i] = Mathf.Max(0f, Wet[i] - amount); }
        public bool Polish(int i, float amount) { if (Dirt(i) > .12f || Wet[i] > .3f) return false; Wax[i] = Mathf.Min(1f, Wax[i] + amount); Stain[i] = Mathf.Max(0f, Stain[i] - amount); return true; }

        /// <summary>Standing water dries by itself and leaves spots; foam collapses.</summary>
        public void Tick(float dt, bool raining)
        {
            for (int i = 0; i < Cells; i++)
            {
                if (raining) { Wet[i] = Mathf.Min(1f, Wet[i] + dt * .25f); Foam[i] = Mathf.Max(0f, Foam[i] - dt * .2f); }
                else if (Wet[i] > 0f && Foam[i] < .05f)
                {
                    float was = Wet[i];
                    Wet[i] = Mathf.Max(0f, was - dt / 75f);
                    Stain[i] = Mathf.Min(1f, Stain[i] + (was - Wet[i]) * .22f * (1f - .7f * Wax[i]));
                }
                if (Foam[i] > 0f) Foam[i] = Mathf.Max(0f, Foam[i] - dt / 90f);
            }
            Dirty = true;
        }

        /// <summary>Dirt thrown up while driving: low panels and the tail get the mud, flat panels the dust.</summary>
        public void Drive(float metres, float speedKmh, bool mudGround, bool dustGround, bool wetRoad, bool raining)
        {
            float km = metres / 1000f, spray = Mathf.Clamp01(speedKmh / 60f);
            for (int i = 0; i < Cells; i++)
            {
                int tile = i / (W * H); float low = tile == 0 ? 0f : 1f - (i / W % H + .5f) / H;
                float hold = 1f - .55f * Wax[i];
                float n = .5f + Mathf.PerlinNoise(i % W * .7f + tile * 9f, i / W * .9f);
                if (mudGround && wetRoad) Mud[i] = Mathf.Min(1f, Mud[i] + km * 3.2f * n * hold * spray * (low * low + (tile == 4 ? .5f : .12f)));
                else if (dustGround || mudGround) { Dust[i] = Mathf.Min(1f, Dust[i] + km * 2.2f * n * hold * (.35f + low * .6f + (tile == 4 ? .5f : 0f))); if (mudGround) Mud[i] = Mathf.Min(1f, Mud[i] + km * .7f * low * low * n * hold); }
                else if (wetRoad) Dust[i] = Mathf.Min(1f, Dust[i] + km * .55f * n * hold * (low + (tile == 4 ? .5f : 0f)));
                else Dust[i] = Mathf.Min(.6f, Dust[i] + km * .07f * n * hold);
                if (raining && tile == 0) Dust[i] = Mathf.Max(0f, Dust[i] - km * .8f);
                Wax[i] = Mathf.Max(0f, Wax[i] - km / 60f);
            }
            float wheel = km * (mudGround ? (wetRoad ? 4f : 1.6f) : wetRoad ? .6f : .12f);
            for (int i = 0; i < 4; i++) Wheels[i] = Mathf.Min(1f, Wheels[i] + wheel);
            Dirty = true;
        }

        public void Clean()
        {
            foreach (float[] a in new[] { Mud, Dust, Stain, Foam, Wet, Wheels }) Array.Clear(a, 0, a.Length);
            Dirty = true;
        }

        public string Encode()
        {
            var b = new byte[Cells * 4 + 4];
            byte B(float v) => (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);
            for (int i = 0; i < Cells; i++) { b[i * 4] = B(Mud[i]); b[i * 4 + 1] = B(Dust[i]); b[i * 4 + 2] = B(Stain[i]); b[i * 4 + 3] = B(Wax[i]); }
            for (int i = 0; i < 4; i++) b[Cells * 4 + i] = B(Wheels[i]);
            return Convert.ToBase64String(b);
        }

        public bool Decode(string text)
        {
            Clean(); Array.Clear(Wax, 0, Cells);
            if (string.IsNullOrEmpty(text)) return false;
            byte[] b;
            try { b = Convert.FromBase64String(text); } catch (FormatException) { return false; }
            if (b.Length != Cells * 4 + 4) return false;
            for (int i = 0; i < Cells; i++) { Mud[i] = b[i * 4] / 255f; Dust[i] = b[i * 4 + 1] / 255f; Stain[i] = b[i * 4 + 2] / 255f; Wax[i] = b[i * 4 + 3] / 255f; }
            for (int i = 0; i < 4; i++) Wheels[i] = b[Cells * 4 + i] / 255f;
            return true;
        }
    }

    /// <summary>Draws a <see cref="DirtMask"/> and the vinyl on a car.</summary>
    public sealed class VehicleSurface : MonoBehaviour
    {
        public readonly DirtMask Mask = new DirtMask();
        private readonly List<Renderer> _skins = new List<Renderer>();
        private readonly List<Material> _skinMats = new List<Material>();
        private readonly List<Material> _bodySkinMats = new List<Material>();
        private Material _body, _glass;
        private Texture2D _dirt, _wash;
        private readonly Color32[] _a = new Color32[DirtMask.Cells], _b = new Color32[DirtMask.Cells];
        private Transform _root;
        private float _decal; private float _upload;
        private readonly TextMesh[] _numbers = new TextMesh[3];
        private static readonly int ToCar = Shader.PropertyToID("_ToCar"), Base = Shader.PropertyToID("_BaseColor");

        public static VehicleSurface For(SedanVehicleController car)
        {
            if (car == null || car.BodyVisualRoot == null) return null;
            if (!car.TryGetComponent(out VehicleSurface s)) { s = car.gameObject.AddComponent<VehicleSurface>(); s.Build(car); }
            return s;
        }

        private void Build(SedanVehicleController car)
        {
            Shader sh = Resources.Load<Shader>("Automotive/VehicleSurface");
            _root = car.transform;
            _body = new Material(sh) { name = "VehicleSurface" };
            _dirt = Tex(); _wash = Tex();
            var b = new Bounds(); bool any = false;
            var found = new List<MeshRenderer>();
            foreach (MeshRenderer r in car.BodyVisualRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.gameObject.name;
                if (!r.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) continue;
                if (Has(n, "Driver") || Has(n, "Seat") || Has(n, "Steering") || Has(n, "Neon") || Has(n, "Beam") || Has(n, "Plate") || Has(n, "Interior") || Has(n, "Passenger") || Has(n, "Cargo") || Has(n, "Trim") || Has(n, "Headlight") || Has(n, "Taillight") || Has(n, "ReverseLight") || Has(n, "Strobe") || r.GetComponentInParent<OurWorld.Player.ProceduralHumanoid>(true) != null) continue;
                var group = r.GetComponentInParent<LODGroup>();
                if (group && mf.sharedMesh.name.Contains(" L") && !mf.sharedMesh.name.Contains(" L0 ")) continue;
                found.Add(r);
                Matrix4x4 m = _root.worldToLocalMatrix * r.localToWorldMatrix; Bounds mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            if (any) { Mask.Center = b.center; Mask.Half = Vector3.Max(b.extents, Vector3.one * .3f); }
            _body.SetTexture("_Dirt", _dirt); _body.SetTexture("_Wash", _wash);
            _body.SetVector("_Half", Mask.Half); _body.SetVector("_Center", Mask.Center);
            _glass = new Material(_body) { name = "VehicleSurfaceGlass" }; _glass.SetFloat("_Glass", 1f);
            foreach (MeshRenderer r in found)
            {
                var go = new GameObject("DirtSkin") { layer = r.gameObject.layer };
                go.transform.SetParent(r.transform, false);
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var skin = go.AddComponent<MeshRenderer>();
                Material use = Has(r.gameObject.name, "Glass") || Has(r.gameObject.name, "Window") || Has(r.gameObject.name, "Windshield") ? _glass : _body;
                Matrix4x4 toCar = _root.worldToLocalMatrix * r.localToWorldMatrix;
                Material partMat = new Material(use) { name = use.name + "_Part" };
                partMat.SetMatrix(ToCar, toCar);
                _skinMats.Add(partMat);
                if (use == _body) _bodySkinMats.Add(partMat);
                var mats = new Material[mesh.subMeshCount]; for (int i = 0; i < mats.Length; i++) mats[i] = partMat;
                skin.sharedMaterials = mats;
                skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _skins.Add(skin);
            }
            _car = car;
        }

        private SedanVehicleController _car;
        private MaterialPropertyBlock _wheelBlock;
        private readonly float[] _shownWheels = { -1f, -1f, -1f, -1f };

        /// <summary>Browns and dulls rims and tyres without touching their materials, so new rims get dirty too.</summary>
        private void PaintWheels()
        {
            if (_car == null) return;
            if (_wheelBlock == null) _wheelBlock = new MaterialPropertyBlock();
            int w = -1;
            foreach (Transform t in _car.WheelVisuals)
            {
                w++;
                if (t == null || w > 3) continue;
                float k = Mask.Wheels[w];
                if (Mathf.Abs(k - _shownWheels[w]) < .015f && k > 0f) continue;
                _shownWheels[w] = k;
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null || !mats[i].HasProperty(Base)) continue;
                        if (k < .015f) { r.SetPropertyBlock(null, i); continue; }
                        _wheelBlock.Clear();
                        _wheelBlock.SetColor(Base, Color.Lerp(mats[i].GetColor(Base), new Color(.23f, .16f, .10f), k * .92f));
                        if (mats[i].HasProperty(Metal)) _wheelBlock.SetFloat(Metal, mats[i].GetFloat(Metal) * (1f - k));
                        if (mats[i].HasProperty(Gloss)) _wheelBlock.SetFloat(Gloss, Mathf.Lerp(mats[i].GetFloat(Gloss), .08f, k));
                        r.SetPropertyBlock(_wheelBlock, i);
                    }
                }
            }
        }

        /// <summary>Call after the wheels were rebuilt or recoloured.</summary>
        public void WheelsChanged() { for (int i = 0; i < 4; i++) _shownWheels[i] = -1f; Mask.Dirty = true; }
        private static readonly int Metal = Shader.PropertyToID("_Metallic"), Gloss = Shader.PropertyToID("_Smoothness");

        private static bool Has(string s, string part) => s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
        private static Texture2D Tex() => new Texture2D(DirtMask.W, DirtMask.H * DirtMask.Tiles, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        public Vector3 CellWorld(int i) => _root.TransformPoint(Mask.CellPosition(i));

        /// <summary>Applies a tool at a world point of the body.</summary>
        public void Touch(Vector3 point, Vector3 normal, float radius, Action<int, float> tool) => Mask.Around(_root.InverseTransformPoint(point), _root.InverseTransformDirection(normal), radius, tool);

        public void CleanAll() { Mask.Clean(); Refresh(); }

        public void SetDecal(VehicleLook l)
        {
            _decal = l.decal;
            var c = new Color(l.decalR, l.decalG, l.decalB);
            _body.SetFloat("_Decal", l.decal); _body.SetColor("_DecalColor", c);
            for (int m = 0; m < _bodySkinMats.Count; m++)
            {
                if (_bodySkinMats[m] != null)
                {
                    _bodySkinMats[m].SetFloat("_Decal", l.decal);
                    _bodySkinMats[m].SetColor("_DecalColor", c);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                if (_numbers[i] == null)
                {
                    if (string.IsNullOrEmpty(l.number)) continue;
                    var go = new GameObject("DecalNumber" + i);
                    go.transform.SetParent(_root, false);
                    TextMesh t = _numbers[i] = go.AddComponent<TextMesh>();
                    t.anchor = TextAnchor.MiddleCenter; t.fontStyle = FontStyle.Bold; t.fontSize = 90; t.characterSize = .042f;
                    Shader depthText = Resources.Load<Shader>("StreetSignText");
                    if (depthText != null) { var r = go.GetComponent<MeshRenderer>(); r.material = new Material(depthText) { mainTexture = t.font != null ? t.font.material.mainTexture : r.sharedMaterial.mainTexture }; }
                    PlaceNumber(i, go.transform);
                }
                _numbers[i].text = l.number; _numbers[i].color = c;
            }
            Mask.Dirty = true;
        }

        private void PlaceNumber(int i, Transform t)
        {
            // Doors and bonnet: the real panel is found with a ray, so the number lies on it whatever the body shape.
            Vector3 c = Mask.Center;
            Vector3 from = i == 2 ? new Vector3(0f, c.y + 1.6f, Mask.Half.z * .62f) : new Vector3(i == 0 ? -2f : 2f, c.y - .12f, -.15f);
            Vector3 dir = i == 2 ? Vector3.down : i == 0 ? Vector3.right : Vector3.left;
            Vector3 at = from + dir * (i == 2 ? 1.6f : 2f - Mask.Half.x);
            if (VehicleRay.Hit(_root, _root.TransformPoint(from), _root.TransformDirection(dir), 3f, out Vector3 p, out _)) at = _root.InverseTransformPoint(p);
            t.localPosition = at - dir * .012f;
            t.localRotation = i == 2 ? Quaternion.Euler(80f, 180f, 0f) : Quaternion.LookRotation(dir, Vector3.up);
        }

        private void LateUpdate()
        {
            _upload -= Time.deltaTime;
            if (Mask.Dirty && _upload <= 0f) { _upload = .05f; Refresh(); }
        }

        public void Refresh()
        {
            Mask.Dirty = false;
            bool show = _decal > 0f;
            byte B(float v) => (byte)(Mathf.Clamp01(v) * 255f);
            for (int i = 0; i < DirtMask.Cells; i++)
            {
                _a[i] = new Color32(B(Mask.Mud[i]), B(Mask.Dust[i]), B(Mask.Stain[i]), B(Mask.Wax[i]));
                _b[i] = new Color32(B(Mask.Foam[i]), B(Mask.Wet[i]), 0, 255);
                if (!show && (_a[i].r | _a[i].g | _a[i].b | _a[i].a | _b[i].r | _b[i].g) > 5) show = true;
            }
            _dirt.SetPixels32(_a); _dirt.Apply(false); _wash.SetPixels32(_b); _wash.Apply(false);
            foreach (Renderer r in _skins) if (r != null && r.enabled != show) r.enabled = show;
            PaintWheels();
        }

        private void OnDestroy()
        {
            foreach (UnityEngine.Object o in new UnityEngine.Object[] { _body, _glass, _dirt, _wash }) if (o != null) Destroy(o);
            for (int i = 0; i < _skinMats.Count; i++) if (_skinMats[i] != null) Destroy(_skinMats[i]);
            _skinMats.Clear();
            _bodySkinMats.Clear();
        }
    }

    /// <summary>Ray against the visible body meshes: the chassis collider is a plain box, tools must reach the real panels.</summary>
    public static class VehicleRay
    {
        private static readonly Dictionary<Mesh, (Vector3[] v, int[] t)> Cache = new Dictionary<Mesh, (Vector3[], int[])>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Cache.Clear();

        public static bool Hit(Transform car, Vector3 origin, Vector3 dir, float max, out Vector3 point, out Vector3 normal)
        {
            point = normal = Vector3.zero;
            float best = max; bool hit = false;
            dir.Normalize();
            foreach (MeshRenderer r in car.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name == "DirtSkin" || !r.bounds.IntersectRay(new Ray(origin, dir), out float enter) || enter > best) continue;
                if (!r.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                if (r.GetComponentInParent<OurWorld.Player.ProceduralHumanoid>() != null) continue;
                if (!Cache.TryGetValue(mf.sharedMesh, out var m)) Cache[mf.sharedMesh] = m = (mf.sharedMesh.vertices, mf.sharedMesh.triangles);
                Matrix4x4 inv = r.worldToLocalMatrix;
                Vector3 o = inv.MultiplyPoint3x4(origin), d = inv.MultiplyVector(dir);
                for (int i = 0; i < m.t.Length; i += 3)
                {
                    Vector3 a = m.v[m.t[i]], e1 = m.v[m.t[i + 1]] - a, e2 = m.v[m.t[i + 2]] - a, p = Vector3.Cross(d, e2);
                    float det = Vector3.Dot(e1, p);
                    if (det > -1e-9f && det < 1e-9f) continue;
                    Vector3 s = o - a; float u = Vector3.Dot(s, p) / det;
                    if (u < 0f || u > 1f) continue;
                    Vector3 q = Vector3.Cross(s, e1); float v = Vector3.Dot(d, q) / det;
                    if (v < 0f || u + v > 1f) continue;
                    float t = Vector3.Dot(e2, q) / det;
                    if (t <= .01f || t >= best) continue;
                    best = t; hit = true;
                    normal = r.localToWorldMatrix.inverse.transpose.MultiplyVector(Vector3.Cross(e1, e2)).normalized;
                    if (Vector3.Dot(normal, dir) > 0f) normal = -normal;
                }
            }
            if (hit) { point = origin + dir * best; return true; }
            // Unreadable meshes in a build: fall back to the chassis box.
            var ray = new Ray(origin, dir);
            foreach (Collider c in car.GetComponentsInChildren<Collider>())
                if (!(c is WheelCollider) && !c.isTrigger && c.Raycast(ray, out RaycastHit h, best)) { best = h.distance; point = h.point; normal = h.normal; hit = true; }
            return hit;
        }
    }
}
