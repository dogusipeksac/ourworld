using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Agro
{
    /// <summary>Shows one field: worked soil, plants per cell, weeds, the watering system and the sign.</summary>
    public sealed class AgroFieldView : MonoBehaviour
    {
        public FieldDef Def { get; private set; }
        private AgroSave _cachedSave;
        private AgroField _cachedField;
        private static Camera _cachedMainCam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetFieldViewStatics() => _cachedMainCam = null;

        private static Camera MainCam()
        {
            if (_cachedMainCam == null || !_cachedMainCam.isActiveAndEnabled) _cachedMainCam = Camera.main;
            return _cachedMainCam;
        }

        public AgroField Data
        {
            get
            {
                AgroSave s = AgroManager.S;
                if (s == null) return null;
                if (_cachedSave == s && _cachedField != null && _cachedField.id == Def.id) return _cachedField;
                _cachedSave = s;
                _cachedField = null;
                List<AgroField> fields = s.fields;
                for (int i = 0; i < fields.Count; i++)
                {
                    if (fields[i].id == Def.id) { _cachedField = fields[i]; break; }
                }
                return _cachedField;
            }
        }
        private Texture2D _cells; private Material _soil, _plants, _weeds; private int _version = -1, _irrigation = -1; private float _tick; private bool _owned; private MeshRenderer _ground; private TextMesh _sign; private Transform _pipes;
        private readonly List<ParticleSystem> _sprays = new List<ParticleSystem>(); private readonly List<Transform> _heads = new List<Transform>();
        private readonly Matrix4x4[] _plant = new Matrix4x4[400], _weed = new Matrix4x4[400], _swath = new Matrix4x4[400]; private int _plantCount, _weedCount, _swathCount; private Color32[] _px; private Bounds _bounds; private string _look = "grain";
        private static bool En => LocalizationService.IsEnglish;

        public static AgroFieldView Create(FieldDef def, Transform parent)
        {
            var go = new GameObject("Field_" + def.id); go.transform.SetParent(parent, false); go.transform.position = new Vector3(def.x, def.kind == "greenhouse" ? .02f : -.03f, def.z); var v = go.AddComponent<AgroFieldView>(); v.Def = def; v.Build(); return v;
        }

        public Vector3 CellCentre(int i) { float s = AgroCatalog.Config.cellSize; return transform.position + new Vector3((i % Def.w - Def.w * .5f + .5f) * s, 0f, (i / Def.w - Def.l * .5f + .5f) * s); }
        public int CellAt(Vector3 p) { float s = AgroCatalog.Config.cellSize; Vector3 d = p - transform.position; int x = Mathf.FloorToInt(d.x / s + Def.w * .5f), z = Mathf.FloorToInt(d.z / s + Def.l * .5f); return x < 0 || z < 0 || x >= Def.w || z >= Def.l ? -1 : z * Def.w + x; }
        public Vector2 Size => new Vector2(Def.w, Def.l) * AgroCatalog.Config.cellSize;

        private void Build()
        {
            _phase = transform.GetSiblingIndex() * 4; Vector2 half = Size * .5f; var m = new Mesh { name = "FieldGround" }; m.vertices = new[] { new Vector3(-half.x, 0f, -half.y), new Vector3(-half.x, 0f, half.y), new Vector3(half.x, 0f, half.y), new Vector3(half.x, 0f, -half.y) }; m.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }; m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }; m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            _cells = new Texture2D(Def.w, Def.l, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; _px = new Color32[Def.w * Def.l];
            _soil = new Material(Resources.Load<Shader>("Agro/AgroSoil")); _soil.SetTexture("_Cells", _cells); _soil.SetVector("_Size", new Vector4(Def.w, Def.l)); Shader plant = Resources.Load<Shader>("Agro/AgroCrop"); _plants = new Material(plant) { enableInstancing = true }; _weeds = new Material(plant) { enableInstancing = true }; _weeds.SetColor("_Leaf", new Color(.2f, .34f, .1f)); _weeds.SetColor("_Ripe", new Color(.2f, .34f, .1f));
            gameObject.AddComponent<MeshFilter>().sharedMesh = m; _ground = gameObject.AddComponent<MeshRenderer>(); _ground.sharedMaterial = _soil; _ground.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _bounds = new Bounds(transform.position + Vector3.up * 1.6f, new Vector3(Size.x + 2f, 4f, Size.y + 2f));
            if (Def.kind == "greenhouse") return;
            Material wood = SimKit.Mat(new Color(.36f, .25f, .16f), .15f), board = SimKit.Mat(new Color(.86f, .8f, .66f), .15f);
            foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f }) SimKit.Cyl("FieldPost", transform, new Vector3(x * (half.x + .5f), .45f, z * (half.y + .5f)), .05f, .95f, wood, true);
            // The sign faces the track between the fields.
            float side = Def.z < 3f ? 1f : -1f, along = Def.z > 35f && Def.x < AgroYard.FieldLane ? half.x - 2.5f : 2.5f - half.x; Transform s = SimKit.Group("FieldSign", transform, new Vector3(along, 0f, side * (half.y + .9f)), side > 0f ? 180f : 0f); SimKit.Cyl("Pole", s, new Vector3(0f, .7f, 0f), .05f, 1.4f, wood, true); SimKit.Box("Board", s, new Vector3(0f, 1.5f, 0f), new Vector3(1.9f, .85f, .06f), board); _sign = SimKit.Sign("", s, new Vector3(0f, 1.5f, -.045f), 0f, .042f, new Color(.2f, .14f, .08f));
            SimKit.Prompt("agro_field_" + Def.id, s, Vector3.zero, 2.6f, Def.nameTr, Def.nameEn);
        }

        private void Update()
        {
            AgroField f = Data; if (f == null || f.Soil == null) return; AgroManager man = AgroManager.Instance; Camera cam = MainCam(); if (cam == null) return;
            float distSq = _bounds.SqrDistance(cam.transform.position); bool usable = AgroSim.Usable(AgroManager.S, f, AgroManager.Now); _ground.enabled = usable || Def.kind != "greenhouse"; if (distSq > 230f * 230f) { for (int i = 0; i < _sprays.Count; i++) if (_sprays[i].isPlaying) _sprays[i].Stop(); return; }
            float dist = Mathf.Sqrt(distSq);
            _tick -= Time.deltaTime; if (_version != f.Version && _tick <= 0f) { _tick = .12f; _version = f.Version; Refresh(f); }
            if (_irrigation != f.irrigation) Pipes(f);
            if ((Time.frameCount + _phase) % 31 == 0) { if (_sign != null && dist < 80f) Label(f, usable); _soil.SetFloat("_Snow", Def.kind == "field" && man.Weather.Sky == Sky.Snowy ? 1f : 0f); float wind = Def.kind == "greenhouse" ? .05f : .25f + man.Weather.Wind; _plants.SetFloat("_Wind", wind); _weeds.SetFloat("_Wind", wind); }
            bool rain = f.watering && dist < 90f; for (int i = 0; i < _sprays.Count; i++) { if (rain && !_sprays[i].isPlaying) _sprays[i].Play(); else if (!rain && _sprays[i].isPlaying) _sprays[i].Stop(); if (rain) _heads[i].Rotate(0f, 70f * Time.deltaTime, 0f, Space.World); }
            bool far = dist > 38f; bool tree = _look == "tree"; Draw(_plants, AgroMeshes.Get(_look, far), _plant, _plantCount, tree || !far && _look != "grain"); if (_swathCount > 0) Draw(_plants, AgroMeshes.Get("swath", false), _swath, _swathCount, false); if (dist < 70f) Draw(_weeds, AgroMeshes.Get("low", true), _weed, _weedCount, false);
        }

        private void Draw(Material m, Mesh mesh, Matrix4x4[] at, int count, bool shadow)
        {
            if (count == 0) return; var rp = new RenderParams(m) { worldBounds = _bounds, receiveShadows = true, shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off }; Graphics.RenderMeshInstanced(rp, mesh, 0, at, count);
        }

        private void Refresh(AgroField f)
        {
            CropDef c = AgroCatalog.Crop(f.crop); _plantCount = _weedCount = _swathCount = 0; _look = c != null ? c.look : "grain"; bool tree = _look == "tree"; float cell = AgroCatalog.Config.cellSize, k = cell * .5f /* meshes are modelled for 2 m cells */, mean = AgroSim.Growth(f);
            for (int i = 0; i < f.Soil.Length; i++)
            {
                bool planted = f.Soil[i] == AgroSim.Planted && c != null; float g = f.Grow[i] / 250f; _px[i] = new Color32((byte)Mathf.RoundToInt(f.Soil[i] * 63.75f), f.Moist[i], f.Weed[i], (byte)(planted ? 200f * Mathf.Clamp01(g * 1.4f) : 0f));
                Vector3 at = CellCentre(i); Quaternion q = Quaternion.Euler(0f, (i * 7 % 4) * 90f, 0f);
                if (f.Soil[i] == AgroSim.Swath) _swath[_swathCount++] = Matrix4x4.TRS(at, Quaternion.Euler(0f, i * 53 % 14 - 7, 0f), new Vector3(k, 1f, k));
                else if (planted && g > .045f && (!tree || i % Def.w % 2 == 0 && i / Def.w % 2 == 0))
                {
                    // Seedlings are thin, then height follows growth; the last quarter only ripens.
                    float h = Mathf.Clamp01(g / .78f); h = Mathf.Lerp(.05f, 1f, h * h * (3f - 2f * h) * .6f + h * .4f) * (.92f + (i * 31 % 17) * .01f) * Mathf.Lerp(.7f, 1f, f.health); if (tree) h = Mathf.Lerp(.35f, 1f, Mathf.Clamp01(g / .5f)); float w = tree ? h : Mathf.Lerp(.45f, 1f, Mathf.Clamp01(g * 1.8f)); _plant[_plantCount++] = Matrix4x4.TRS(at + (tree ? new Vector3(k, 0f, k) : Vector3.zero), q, tree ? Vector3.one * (h * .8f) : new Vector3(w * k, h, w * k));
                }
                if (f.Weed[i] > 70) { float s = f.Weed[i] / 255f; _weed[_weedCount++] = Matrix4x4.TRS(at + new Vector3((i * 13 % 7 - 3) * .1f, 0f, (i * 29 % 7 - 3) * .1f), q, new Vector3(.8f * k, .35f + s * .9f, .8f * k)); }
            }
            _cells.SetPixels32(_px); _cells.Apply(false);
            if (c != null) { float sick = 1f - f.health; Color leaf = Color.Lerp(new Color(c.leaf[0], c.leaf[1], c.leaf[2]), new Color(.55f, .48f, .2f), sick * .7f); _plants.SetColor("_Leaf", leaf); _plants.SetColor("_Ripe", new Color(c.ripe[0], c.ripe[1], c.ripe[2])); _plants.SetColor("_Fruit", c.fruit.Length == 3 ? new Color(c.fruit[0], c.fruit[1], c.fruit[2]) : leaf); _plants.SetFloat("_Ripen", mean); _plants.SetFloat("_Bark", tree ? 1f : 0f); }
        }

        private (string, int, bool, bool, int, bool) _shown = ("?", 0, false, false, 0, false); private int _phase;
        private void Label(AgroField f, bool usable)
        {
            int days = f.owned || !usable ? 0 : Mathf.RoundToInt((f.rentUntil - AgroManager.Now) / 24f), stage = (int)AgroSim.Stage(f); var now = (f.crop, stage, f.owned, usable, days, En); if (now.Equals(_shown)) return; _shown = now;
            CropDef c = AgroCatalog.Crop(f.crop); string own = f.owned ? "" : usable ? En ? $"\nleased · {(f.rentUntil - AgroManager.Now) / 24f:0} d" : $"\nkiralık · {(f.rentUntil - AgroManager.Now) / 24f:0} gün" : En ? $"\nFOR SALE {Def.price} ₺\nRENT {Def.rent:0} ₺/day" : $"\nSATILIK {Def.price} ₺\nKİRALIK {Def.rent:0} ₺/gün";
            _sign.text = Def.Name + (c != null ? "\n" + c.Name + " · " + AgroSim.StageName(AgroSim.Stage(f)) : usable ? "\n" + AgroSim.StageName(AgroSim.Stage(f)) : "") + own;
        }

        private void Pipes(AgroField f)
        {
            _irrigation = f.irrigation; if (_pipes != null) Destroy(_pipes.gameObject); _sprays.Clear(); _heads.Clear(); _pipes = null; if (f.irrigation == 0) return;
            _pipes = SimKit.Group("Irrigation", transform); Vector2 half = Size * .5f; Material pipe = SimKit.Mat(new Color(.12f, .13f, .14f), .4f), metal = SimKit.Mat(new Color(.6f, .63f, .66f), .6f, .7f), green = SimKit.Mat(new Color(.12f, .4f, .2f), .5f);
            if (f.irrigation == 1) { SimKit.Cyl("Reel", _pipes, new Vector3(-half.x - .9f, .6f, 0f), .5f, .35f, green, false, Quaternion.Euler(0f, 0f, 90f)); SimKit.Box("ReelStand", _pipes, new Vector3(-half.x - .9f, .3f, 0f), new Vector3(.5f, .6f, .1f), metal); SimKit.Cyl("Hose", _pipes, new Vector3(-half.x * .5f, .05f, 0f), .035f, half.x, green, false, Quaternion.Euler(0f, 0f, 90f)); Head(new Vector3(0f, .5f, 0f), metal, half.x * .85f); return; }
            if (f.irrigation == 3) { for (int x = 0; x < Def.w; x += 2) SimKit.Cyl("DripLine", _pipes, new Vector3((x - Def.w * .5f + .5f) * AgroCatalog.Config.cellSize, .035f, 0f), .018f, Size.y, pipe, false, Quaternion.Euler(90f, 0f, 0f)); SimKit.Cyl("Main", _pipes, new Vector3(0f, .05f, -half.y), .04f, Size.x, pipe, false, Quaternion.Euler(0f, 0f, 90f)); return; }
            bool small = Def.kind == "greenhouse"; int nx = small ? 2 : 3, nz = 2; for (int i = 0; i < nx * nz; i++) { var at = new Vector3(((i % nx + .5f) / nx - .5f) * Size.x, small ? .9f : 1.5f, ((i / nx + .5f) / nz - .5f) * Size.y); SimKit.Cyl("Riser", _pipes, new Vector3(at.x, at.y * .5f, at.z), .03f, at.y, metal, !small); Head(at, metal, small ? 2.6f : 6.4f); }
            if (f.irrigation == 4) { Transform box = SimKit.Group("Controller", _pipes, new Vector3(half.x + .7f, 0f, half.y - 1f)); SimKit.Cyl("Post", box, new Vector3(0f, .6f, 0f), .04f, 1.2f, metal, true); SimKit.Box("Case", box, new Vector3(0f, 1.25f, 0f), new Vector3(.4f, .5f, .18f), green); SimKit.Box("Solar", box, new Vector3(0f, 1.62f, 0f), new Vector3(.6f, .03f, .4f), SimKit.Mat(new Color(.05f, .08f, .2f), .9f, .3f), false, Quaternion.Euler(28f, 0f, 0f)); }
        }

        private void Head(Vector3 at, Material m, float reach)
        {
            Transform h = SimKit.Group("Head", _pipes, at); SimKit.Box("Nozzle", h, new Vector3(0f, .05f, .08f), new Vector3(.05f, .05f, .22f), m); ParticleSystem p = SimSpray.Create("Water", h, new Color(.8f, .9f, 1f, .45f), Mathf.Sqrt(reach * 9.81f) * .95f, .16f, 9f, 1.5f, 1f); p.transform.localRotation = Quaternion.Euler(-38f, 0f, 0f); p.transform.localPosition = new Vector3(0f, .06f, .2f); var e = p.emission; e.rateOverTime = 90f; _sprays.Add(p); _heads.Add(h);
        }

        private void OnDestroy() { Destroy(_cells); Destroy(_soil); Destroy(_plants); Destroy(_weeds); }
    }
}
