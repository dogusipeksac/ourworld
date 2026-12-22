using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Agro
{
    /// <summary>The farmyard: ground, track, gate, every building at its present level, troughs, nests and pastures.</summary>
    public sealed class AgroYard : MonoBehaviour
    {
        public static readonly Vector3 Gate = new Vector3(119f, 0f, 246f), Office = new Vector3(126.5f, 0f, 238.5f);
        public static readonly Rect Loading = Rect.MinMaxRect(117f, 234f, 163f, 257f);
        private sealed class Site { public AgroBuilding Data; public FarmBuildingDef Def; public Transform Root, Feed, Water, Dirt, Eggs; public int Shown = -1; public bool Building; }
        private readonly Dictionary<string, Site> _sites = new Dictionary<string, Site>(); private float _tick; private bool _cleared; private Transform _base; private TextMesh _sign;
        private static bool En => LocalizationService.IsEnglish;
        private static Material M(float r, float g, float b, float smooth = .15f, float metal = 0f) => SimKit.Mat(new Color(r, g, b), smooth, metal);

        private void Start()
        {
            _base = SimKit.Group("Ground", transform); Material track = M(.34f, .27f, .19f, .05f), gravel = M(.42f, .4f, .36f, .05f), wood = M(.36f, .25f, .16f), board = M(.86f, .8f, .66f);
            SimKit.Box("Track", _base, new Vector3(170f, -.045f, 249f), new Vector3(108f, .05f, 4.6f), track); SimKit.Box("YardGround", _base, new Vector3(140f, -.044f, 246f), new Vector3(46f, .05f, 22f), gravel); SimKit.Box("BackLane", _base, new Vector3(163.5f, -.045f, 264f), new Vector3(4f, .05f, 34f), track);
            foreach (float z in new[] { 242.4f, 250.6f }) { SimKit.Box("GatePost", _base, new Vector3(117.5f, 1.4f, z), new Vector3(.3f, 2.8f, .3f), wood, true); }
            SimKit.Box("GateBeam", _base, new Vector3(117.5f, 3.3f, 246.5f), new Vector3(.24f, .3f, 9.4f), wood); foreach (float z in new[] { 242.4f, 250.6f }) SimKit.Box("GateRiser", _base, new Vector3(117.5f, 3f, z), new Vector3(.22f, .7f, .22f), wood); SimKit.Box("GateBoard", _base, new Vector3(117.5f, 3.85f, 246.5f), new Vector3(.08f, .8f, 4.6f), board);
            SimKit.Sign(En ? "LAKESIDE FARM" : "GÖLKENARI ÇİFTLİĞİ", _base, new Vector3(117.44f, 3.85f, 246.5f), 90f, .062f, new Color(.2f, .14f, .08f));
            Transform o = SimKit.Group("Office", _base, Office, 0f); SimKit.Box("Desk", o, new Vector3(0f, .5f, 0f), new Vector3(1.4f, 1f, .5f), wood, true); SimKit.Box("NoticeBoard", o, new Vector3(0f, 1.75f, .22f), new Vector3(2.1f, 1.2f, .06f), board); foreach (float x in new[] { -1f, 1f }) SimKit.Cyl("Leg", o, new Vector3(x, 1.2f, .25f), .05f, 2.4f, wood, true);
            _sign = SimKit.Sign("", o, new Vector3(0f, 1.75f, .18f), 0f, .036f, new Color(.2f, .14f, .08f)); SimKit.Prompt("agro_office", o, new Vector3(0f, 0f, -.8f), 2.6f, "Çiftlik Yönetimi", "Farm Management"); SimKit.NightLamp(o, new Vector3(0f, 3f, -.5f), 12f, 9f);
            Rebuild(); Invoke(nameof(ClearTrees), 4f);
        }

        private void ClearTrees() { if (_cleared) return; _cleared = true; SimKit.ClearPlants(new Bounds(new Vector3(140f, 0f, 280f), new Vector3(48f, 10f, 106f))); foreach (FieldDef f in AgroCatalog.Config.fields.Where(f => f.kind == "field")) SimKit.ClearPlants(new Bounds(new Vector3(f.x, 0f, f.z), new Vector3(f.w * 2f + 2f, 10f, f.l * 2f + 2f))); }

        public void Rebuild() { foreach (Site s in _sites.Values) if (s.Root != null) Destroy(s.Root.gameObject); _sites.Clear(); _tick = 0f; }

        public static Vector3 Door(FarmBuildingDef d) => new Vector3(d.x, 0f, d.z + (d.pastureL > 0f ? d.l * .5f + .8f : d.z < 240f ? d.l * .5f + 1f : d.id == "greenhouse" ? -d.l * .5f - 1f : -d.l * .5f - 1f));
        /// <summary>Fenced ground behind a shelter.</summary>
        public static Bounds Pasture(FarmBuildingDef d) => new Bounds(new Vector3(d.x, 0f, d.z + d.l * .5f + .4f + d.pastureL * .5f), new Vector3(d.pastureW, 4f, d.pastureL));
        public static Vector3 FeedSpot(FarmBuildingDef d) => new Vector3(d.x - d.w * .25f, 0f, d.z + d.l * .5f + 1.1f);
        public static Vector3 WaterSpot(FarmBuildingDef d) => new Vector3(d.x + d.w * .28f, 0f, d.z + d.l * .5f + 1.1f);

        private void Update()
        {
            if ((_tick -= Time.deltaTime) > 0f) return; _tick = .5f; AgroSave s = AgroManager.S; if (s == null) return; float now = AgroManager.Now;
            _sign.text = s.started ? (En ? "FARM OFFICE\nlevel " : "ÇİFTLİK OFİSİ\nseviye ") + AgroCatalog.Level(s) : En ? "FARMLAND FOR LEASE\nStart your own farm\n" + AgroFarm.StartCost + " ₺" : "KİRALIK TARIM ARAZİSİ\nKendi çiftliğini kur\n" + AgroFarm.StartCost + " ₺";
            foreach (AgroBuilding b in s.buildings)
            {
                if (!_sites.TryGetValue(b.def, out Site site)) _sites[b.def] = site = new Site { Data = b, Def = AgroCatalog.Building(b.def) }; site.Data = b; bool work = b.ready > now; if (site.Shown != b.level || site.Building != work) Make(site, work); Fill(s, site);
            }
        }

        private void Fill(AgroSave s, Site x)
        {
            float cap = AgroSim.TroughSize(s, x.Data); if (x.Feed != null) { float f = Mathf.Clamp01(x.Data.feed / cap); x.Feed.gameObject.SetActive(f > .01f); x.Feed.localScale = new Vector3(1f, Mathf.Max(.05f, f), 1f); } if (x.Water != null) { float f = Mathf.Clamp01(x.Data.water / cap); x.Water.gameObject.SetActive(f > .01f); x.Water.localPosition = new Vector3(0f, .16f + .26f * f, 0f); }
            if (x.Dirt != null) for (int i = 0; i < x.Dirt.childCount; i++) x.Dirt.GetChild(i).gameObject.SetActive(i < x.Data.dirt * x.Dirt.childCount); if (x.Eggs != null) { int n = s.animals.Count(a => AgroCatalog.Animal(a.kind).gives == "egg" && a.product > .8f); for (int i = 0; i < x.Eggs.childCount; i++) x.Eggs.GetChild(i).gameObject.SetActive(i < n); }
        }

        private void Make(Site x, bool work)
        {
            if (x.Root != null) Destroy(x.Root.gameObject); x.Shown = x.Data.level; x.Building = work; x.Feed = x.Water = x.Dirt = x.Eggs = null; FarmBuildingDef d = x.Def; Transform r = x.Root = SimKit.Group(d.id, transform, new Vector3(d.x, 0f, d.z), d.yaw); int level = x.Data.level; Material wood = M(.45f, .31f, .19f), steel = M(.62f, .65f, .68f, .5f, .6f);
            if (d.id == "fence") { if (!work) Fences(r); else Scaffold(r, 4f, 4f, 1.5f, wood); return; }
            float w = d.w, l = d.l, h = d.h * (1f + .06f * (level - 1)); if (work) Scaffold(r, w, l, h, wood);
            if (!work || level > 1) switch (d.look)
            {
                case "house": House(r, w, l, h, level); break;
                case "silo": for (int i = 0; i < level; i++) Silo(r, new Vector3(0f, 0f, 0f) + (i == 0 ? Vector3.zero : new Vector3(i == 1 ? -3.4f : 3.2f, 0f, i == 1 ? -1.6f : -1.8f)), i == 0 ? 1.9f : 1.35f, h * (i == 0 ? 1f : .8f)); break;
                case "tank": SimKit.Cyl("Pad", r, new Vector3(0f, .1f, 0f), 2.1f, .2f, M(.6f, .6f, .58f)); SimKit.Cyl("Tank", r, new Vector3(0f, .2f + h * .4f, 0f), 1.6f + .12f * level, h * .8f, M(.16f, .34f, .52f, .5f), true); SimKit.Cyl("Lid", r, new Vector3(0f, .3f + h * .8f, 0f), 1.7f + .12f * level, .14f, steel); SimKit.Cyl("Pipe", r, new Vector3(1.7f, .5f, -1f), .07f, 1f, steel); SimKit.Box("Tap", r, new Vector3(1.7f, .9f, -1.1f), new Vector3(.12f, .12f, .3f), M(.7f, .1f, .1f)); break;
                case "shed": case "coop": Shelter(x, r, w, l, h, d.look == "coop"); break;
                case "greenhouse": Greenhouse(r, w, l, h, level); break;
                default: Hall(r, d, w, l, h, level); break;
            }
            Vector3 door = Door(d) - new Vector3(d.x, 0f, d.z); SimKit.Prompt("agro_b_" + d.id, r, door, 2.8f, d.nameTr, d.nameEn); SimKit.Sign(d.Name.ToUpper(En ? System.Globalization.CultureInfo.InvariantCulture : new System.Globalization.CultureInfo("tr-TR")), SimKit.Group("NamePlate", r, new Vector3(0f, Mathf.Min(h, 3.2f), 0f)), new Vector3(0f, 0f, door.z > 0f && d.pastureL <= 0f ? l * .5f + .16f : -l * .5f - .16f), door.z > 0f && d.pastureL <= 0f ? 180f : 0f, .05f, new Color(.95f, .92f, .82f));
        }

        // --- Shapes -------------------------------------------------------------------------------------------------------

        private static void Mesh(string name, Transform p, Vector3[] v, int[] t, Material m, bool solid = false) { var flatV = new Vector3[t.Length]; var flatT = new int[t.Length]; for (int i = 0; i < t.Length; i++) { flatV[i] = v[t[i]]; flatT[i] = i; } var mesh = new Mesh { name = name, vertices = flatV, triangles = flatT }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); var g = new GameObject(name); g.transform.SetParent(p, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = m; if (solid) g.AddComponent<MeshCollider>().sharedMesh = mesh; }

        /// <summary>Gable roof with overhang; the ridge runs along z.</summary>
        private static void Roof(Transform r, float w, float l, float y, float rise, Material tile, Material gable)
        {
            float a = Mathf.Atan2(rise, w * .5f), s = w * .5f / Mathf.Cos(a) + .45f; foreach (float k in new[] { -1f, 1f }) SimKit.Box("RoofSide", r, new Vector3(k * (w * .25f + .16f), y + rise * .5f - .1f + .06f, 0f), new Vector3(s, .12f, l + .8f), tile, false, Quaternion.Euler(0f, 0f, -k * a * Mathf.Rad2Deg));
            foreach (float z in new[] { -l * .5f, l * .5f }) Mesh("Gable", r, new[] { new Vector3(-w * .5f, y, z), new Vector3(w * .5f, y, z), new Vector3(0f, y + rise, z) }, new[] { 0, 1, 2, 0, 2, 1 }, gable); SimKit.Box("Ridge", r, new Vector3(0f, y + rise + .06f, 0f), new Vector3(.3f, .12f, l + .9f), tile);
        }

        private static void House(Transform r, float w, float l, float h, int level)
        {
            Material wall = level > 1 ? M(.9f, .86f, .76f) : M(.78f, .72f, .6f), tile = M(.5f, .2f, .13f), trim = M(.32f, .2f, .12f), glass = SimKit.Mat(new Color(.16f, .24f, .3f), .85f, .2f), stone = M(.5f, .48f, .44f); SimKit.Box("Plinth", r, new Vector3(0f, .2f, 0f), new Vector3(w + .2f, .4f, l + .2f), stone, true); SimKit.Box("Walls", r, new Vector3(0f, h * .5f, 0f), new Vector3(w, h, l), wall, true); Roof(r, w, l, h, 2.2f, tile, wall); float f = l * .5f;
            SimKit.Box("Door", r, new Vector3(0f, 1.35f, f + .04f), new Vector3(1.2f, 2.3f, .1f), trim); SimKit.Box("Step", r, new Vector3(0f, .1f, f + .6f), new Vector3(2.2f, .2f, 1.1f), stone, true); foreach (float x in new[] { -w * .32f, w * .32f }) { SimKit.Box("Frame", r, new Vector3(x, 2f, f + .03f), new Vector3(1.6f, 1.5f, .08f), trim); SimKit.Box("Glass", r, new Vector3(x, 2f, f + .06f), new Vector3(1.4f, 1.3f, .08f), glass); SimKit.Box("FlowerBox", r, new Vector3(x, 1.1f, f + .22f), new Vector3(1.5f, .22f, .3f), trim); for (int i = 0; i < 5; i++) SimKit.Ball("Flower", r, new Vector3(x - .6f + i * .3f, 1.3f, f + .24f), Vector3.one * .2f, i % 2 == 0 ? M(.8f, .2f, .25f) : M(.95f, .75f, .2f)); }
            foreach (float x in new[] { -w * .5f - .04f, w * .5f + .04f }) SimKit.Box("SideGlass", r, new Vector3(x, 2f, 0f), new Vector3(.08f, 1.3f, 1.5f), glass); SimKit.Box("Chimney", r, new Vector3(w * .28f, h + 1.7f, -l * .2f), new Vector3(.7f, 2.2f, .7f), stone); if (level > 1) { SimKit.Box("Porch", r, new Vector3(0f, 2.9f, f + 1.2f), new Vector3(w * .7f, .12f, 2.4f), tile); foreach (float x in new[] { -w * .32f, w * .32f }) SimKit.Cyl("PorchPost", r, new Vector3(x, 1.45f, f + 2.2f), .09f, 2.9f, trim, true); } SimKit.NightLamp(r, new Vector3(0f, 2.7f, f + 1f), 10f, 8f);
        }

        private static void Silo(Transform r, Vector3 at, float rad, float h)
        {
            Material steel = M(.7f, .72f, .74f, .55f, .7f), band = M(.5f, .53f, .56f, .5f, .7f); Transform g = SimKit.Group("Silo", r, at); SimKit.Cyl("Pad", g, new Vector3(0f, .1f, 0f), rad + .35f, .2f, M(.6f, .6f, .58f)); SimKit.Cyl("Bin", g, new Vector3(0f, h * .5f, 0f), rad, h, steel, true); for (int i = 1; i < 7; i++) SimKit.Cyl("Band", g, new Vector3(0f, h * i / 7f, 0f), rad + .03f, .08f, band);
            const int n = 18; var v = new List<Vector3> { new Vector3(0f, h + rad * .7f, 0f) }; var t = new List<int>(); for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2f / n; v.Add(new Vector3(Mathf.Cos(a) * (rad + .12f), h, Mathf.Sin(a) * (rad + .12f))); if (i > 0) { t.Add(0); t.Add(i + 1); t.Add(i); } } Mesh("Cone", g, v.ToArray(), t.ToArray(), steel); for (int i = 0; i < Mathf.FloorToInt(h / .45f); i++) SimKit.Box("Rung", g, new Vector3(0f, .4f + i * .45f, rad + .1f), new Vector3(.45f, .04f, .04f), band); SimKit.Cyl("Chute", g, new Vector3(rad * .6f, 1.2f, rad + .3f), .14f, 1.6f, band, false, Quaternion.Euler(35f, 0f, 0f));
        }

        private static void Hall(Transform r, FarmBuildingDef d, float w, float l, float h, int level)
        {
            bool red = d.look == "barn", shop = d.look == "workshop", cold = d.id == "milk_store"; Material wall = red ? M(.5f, .13f, .1f) : cold ? M(.88f, .9f, .92f, .4f) : shop ? M(.42f, .47f, .52f, .35f, .2f) : M(.6f, .52f, .38f), tile = red ? M(.24f, .24f, .26f) : cold ? M(.2f, .4f, .58f, .4f) : M(.36f, .38f, .4f, .35f, .3f), trim = red ? M(.92f, .9f, .85f) : M(.25f, .26f, .28f), dark = M(.08f, .08f, .09f); float side = d.z < 240f ? 1f : -1f, f = side * l * .5f;
            SimKit.Box("WallBack", r, new Vector3(0f, h * .5f, -f), new Vector3(w, h, .2f), wall, true); foreach (float x in new[] { -w * .5f, w * .5f }) SimKit.Box("WallSide", r, new Vector3(x, h * .5f, 0f), new Vector3(.2f, h, l), wall, true); float gate = Mathf.Min(w * .5f, 4.2f), gh = Mathf.Min(h - .5f, 3.6f), part = (w - gate) * .5f; foreach (float x in new[] { -1f, 1f }) SimKit.Box("WallFront", r, new Vector3(x * (gate + part) * .5f, h * .5f, f), new Vector3(part, h, .2f), wall, true); SimKit.Box("Lintel", r, new Vector3(0f, (h + gh) * .5f, f), new Vector3(gate, h - gh, .2f), wall); Roof(r, w, l, h, Mathf.Min(2.4f, w * .24f), tile, wall);
            SimKit.Box("Floor", r, new Vector3(0f, .03f, 0f), new Vector3(w - .2f, .06f, l - .2f), M(.44f, .43f, .4f)); foreach (float x in new[] { -1f, 1f }) { SimKit.Box("GateLeaf", r, new Vector3(x * (gate * .75f + .1f), gh * .5f, f + side * .16f), new Vector3(gate * .5f, gh, .08f), red ? wall : tile); SimKit.Box("BraceA", r, new Vector3(x * (gate * .75f + .1f), gh * .5f, f + side * .22f), new Vector3(.14f, gh * 1.05f, .04f), trim, false, Quaternion.Euler(0f, 0f, 24f)); SimKit.Box("BraceB", r, new Vector3(x * (gate * .75f + .1f), gh - .1f, f + side * .22f), new Vector3(gate * .5f, .14f, .04f), trim); } SimKit.NightLamp(r, new Vector3(0f, gh + .2f, f + side * 1f), 12f, 9f);
            if (shop) { SimKit.Box("Bench", r, new Vector3(0f, .5f, -f + side * .6f), new Vector3(w * .7f, 1f, .8f), M(.36f, .25f, .16f), true); SimKit.Box("ToolBoard", r, new Vector3(0f, 1.9f, -f + side * .14f), new Vector3(w * .6f, 1.3f, .05f), M(.2f, .3f, .4f)); for (int i = 0; i < 9; i++) SimKit.Box("Tool", r, new Vector3(-w * .26f + i * w * .065f, 1.9f, -f + side * .2f), new Vector3(.07f, .5f + i % 3 * .14f, .04f), M(.7f, .7f, .72f, .7f, .8f)); SimKit.Cyl("OilDrum", r, new Vector3(w * .38f, .45f, 0f), .3f, .9f, M(.7f, .3f, .08f, .4f), true); for (int i = 0; i < 3; i++) SimKit.Cyl("Tyre", r, new Vector3(-w * .38f, .16f + i * .3f, 0f), .55f, .28f, dark); }
            else if (cold) for (int i = 0; i < 1 + level; i++) { SimKit.Cyl("MilkVat", r, new Vector3(-w * .25f + i * w * .25f, 1f, 0f), .65f, 1.8f, M(.85f, .87f, .9f, .85f, .9f), true); SimKit.Ball("VatTop", r, new Vector3(-w * .25f + i * w * .25f, 1.9f, 0f), new Vector3(1.3f, .5f, 1.3f), M(.85f, .87f, .9f, .85f, .9f)); }
            else if (d.store == "feed") for (int i = 0; i < 4 + level * 4; i++) SimKit.Box("Bale", r, new Vector3(-w * .3f + i % 4 * w * .2f, .3f + i / 4 * .5f, -f * .45f), new Vector3(w * .18f, .48f, .9f), M(.74f, .62f, .32f));
            else for (int i = 0; i < 6 + level * 3; i++) { Transform crate = SimKit.Group("Crate", r, new Vector3(-w * .34f + i % 5 * w * .17f, .06f + i / 5 * .5f, -f * .5f)); SimKit.Box("Box", crate, new Vector3(0f, .22f, 0f), new Vector3(1.1f, .44f, .8f), M(.6f, .43f, .25f)); }
        }

        private static void Shelter(Site x, Transform r, float w, float l, float h, bool coop)
        {
            Material wood = M(.45f, .31f, .19f), pale = M(.62f, .47f, .3f), straw = M(.76f, .64f, .34f), tile = M(.4f, .17f, .12f), steel = M(.62f, .65f, .68f, .5f, .6f); float f = l * .5f; SimKit.Box("Floor", r, new Vector3(0f, .02f, 0f), new Vector3(w, .04f, l), M(.4f, .36f, .3f)); SimKit.Box("Straw", r, new Vector3(0f, .07f, -.2f), new Vector3(w - .5f, .1f, l - .9f), straw); foreach (float s in new[] { -1f, 1f }) SimKit.Box("WallBack", r, new Vector3(s * (w * .25f + .32f), h * .5f, -f), new Vector3(w * .5f - .64f, h, .16f), wood, true); SimKit.Box("DoorLintel", r, new Vector3(0f, (h + 2.05f) * .5f, -f), new Vector3(1.4f, h - 2.05f, .16f), wood); foreach (float s in new[] { -1f, 1f }) { SimKit.Box("WallSide", r, new Vector3(s * w * .5f, h * .5f, 0f), new Vector3(.16f, h, l), wood, true); SimKit.Box("Post", r, new Vector3(s * w * .18f, h * .5f, f), new Vector3(.2f, h, .2f), pale, true); }
            for (int i = 0; i < 6; i++) SimKit.Box("Plank", r, new Vector3(-w * .5f + (i + .5f) * w / 6f, h * .5f, -f - .1f), new Vector3(.08f, h, .06f), pale); Roof(r, w, l, h, w * .16f, tile, wood); SimKit.NightLamp(r, new Vector3(0f, h - .3f, 0f), 8f, 6f);
            // Trough and water stand at the pasture side.
            Vector3 fs = new Vector3(-w * .25f, 0f, f + 1.1f), ws = new Vector3(w * .28f, 0f, f + 1.1f); float tw = coop ? 1.2f : 2.6f; Transform t = SimKit.Group("Trough", r, fs); foreach (float s in new[] { -1f, 1f }) { SimKit.Box("Side", t, new Vector3(0f, .3f, s * .3f), new Vector3(tw, .36f, .07f), pale, true); SimKit.Box("End", t, new Vector3(s * tw * .5f, .3f, 0f), new Vector3(.07f, .36f, .66f), pale); } SimKit.Box("Bottom", t, new Vector3(0f, .15f, 0f), new Vector3(tw, .06f, .6f), pale); x.Feed = SimKit.Group("FeedLevel", t, new Vector3(0f, .17f, 0f)); SimKit.Box("Feed", x.Feed, new Vector3(0f, .13f, 0f), new Vector3(tw - .1f, .26f, .52f), M(.7f, .55f, .26f));
            Transform wt = SimKit.Group("WaterTrough", r, ws); float ww = coop ? .9f : 1.8f; foreach (float s in new[] { -1f, 1f }) { SimKit.Box("Side", wt, new Vector3(0f, .28f, s * .32f), new Vector3(ww, .4f, .05f), steel, true); SimKit.Box("End", wt, new Vector3(s * ww * .5f, .28f, 0f), new Vector3(.05f, .4f, .66f), steel); } SimKit.Box("Bottom", wt, new Vector3(0f, .1f, 0f), new Vector3(ww, .05f, .64f), steel); x.Water = SimKit.Group("WaterLevel", wt, new Vector3(0f, .2f, 0f)); SimKit.Box("Water", x.Water, Vector3.zero, new Vector3(ww - .06f, .02f, .6f), SimKit.Mat(new Color(.18f, .4f, .5f), .95f, .1f));
            SimKit.Prompt("agro_care_feed_" + x.Def.id, r, fs + new Vector3(0f, 0f, .8f), 1.7f, "Yemliği Doldur", "Fill the Trough"); SimKit.Prompt("agro_care_water_" + x.Def.id, r, ws + new Vector3(0f, 0f, .8f), 1.7f, "Suluğu Doldur", "Fill the Water"); SimKit.Prompt("agro_care_clean_" + x.Def.id, r, new Vector3(0f, 0f, 0f), 2f, coop ? "Yumurta Topla / Temizle" : "Barınağı Temizle", coop ? "Collect Eggs / Clean" : "Clean the Shelter");
            x.Dirt = SimKit.Group("Dung", r); var rnd = new System.Random(x.Def.id.Length); for (int i = 0; i < 14; i++) { float a = (float)rnd.NextDouble(), b = (float)rnd.NextDouble(); SimKit.Ball("Pat", x.Dirt, new Vector3((a - .5f) * (w - 1.2f), coop ? .1f : .12f, (b - .5f) * (l - 1f)), coop ? new Vector3(.16f, .05f, .16f) : new Vector3(.45f, .12f, .4f), M(.2f, .14f, .08f, .3f)); }
            if (coop) { x.Eggs = SimKit.Group("Eggs", r); for (int i = 0; i < 4; i++) { SimKit.Box("Nest", r, new Vector3(Nest(i) * w, .5f, -f + .45f), new Vector3(w * .15f, .3f, .6f), pale); SimKit.Box("NestStraw", r, new Vector3(Nest(i) * w, .66f, -f + .45f), new Vector3(w * .13f, .06f, .52f), straw); } for (int i = 0; i < 16; i++) SimKit.Ball("Egg", x.Eggs, new Vector3(Nest(i % 4) * w + (i / 4 % 2 - .5f) * .2f, .74f, -f + .35f + i / 8 * .2f), new Vector3(.08f, .1f, .08f), M(.95f, .9f, .82f, .4f)); foreach (float y in new[] { 1f, 1.5f }) SimKit.Cyl("Perch", r, new Vector3(0f, y, .2f + y * .4f), .035f, w * .8f, pale, false, Quaternion.Euler(0f, 0f, 90f)); }
            else for (int i = 1; i < Mathf.Max(2, x.Def.capacity * .5f); i++) if (Mathf.Abs(-w * .5f + i * w / Mathf.Max(2f, x.Def.capacity * .5f)) > .9f) SimKit.Box("Stall", r, new Vector3(-w * .5f + i * w / Mathf.Max(2f, x.Def.capacity * .5f), .6f, -l * .22f), new Vector3(.08f, 1.1f, l * .5f), pale, true);
        }

        private static float Nest(int i) => new[] { -.38f, -.22f, .22f, .38f }[i];

        private static void Greenhouse(Transform r, float w, float l, float h, int level)
        {
            Material frame = M(.8f, .83f, .85f, .5f, .4f), glass = OurWorldModelLibrary.GetTransparentArchitecturalGlassMaterial(); if (glass == null) glass = SimKit.Mat(new Color(.7f, .85f, .85f, .25f), .9f); float wall = h * .55f; SimKit.Box("Kerb", r, new Vector3(0f, .12f, -l * .5f), new Vector3(w * .4f, .24f, .15f), M(.6f, .6f, .58f)); foreach (float z in new[] { -l * .5f, l * .5f }) { for (int i = 0; i < 2; i++) { float x = (i == 0 ? -1f : 1f) * (w * .25f + .5f); SimKit.Box("EndGlass", r, new Vector3(x, wall * .5f, z), new Vector3(w * .5f - 1f, wall, .04f), glass, true); } if (z > 0f) SimKit.Box("BackGlass", r, new Vector3(0f, wall * .5f, z), new Vector3(2f, wall, .04f), glass, true); }
            foreach (float x in new[] { -w * .5f, w * .5f }) SimKit.Box("SideGlass", r, new Vector3(x, wall * .5f, 0f), new Vector3(.04f, wall, l), glass, true); float a = Mathf.Atan2(h - wall, w * .5f), s = w * .5f / Mathf.Cos(a); foreach (float k in new[] { -1f, 1f }) SimKit.Box("RoofGlass", r, new Vector3(k * w * .25f, (h + wall) * .5f, 0f), new Vector3(s, .04f, l), glass, false, Quaternion.Euler(0f, 0f, -k * a * Mathf.Rad2Deg));
            for (int i = 0; i <= 5; i++) { float z = -l * .5f + i * l / 5f; foreach (float k in new[] { -1f, 1f }) { SimKit.Box("Rib", r, new Vector3(k * w * .5f, wall * .5f, z), new Vector3(.09f, wall, .09f), frame); SimKit.Box("Rafter", r, new Vector3(k * w * .25f, (h + wall) * .5f + .03f, z), new Vector3(s, .08f, .08f), frame, false, Quaternion.Euler(0f, 0f, -k * a * Mathf.Rad2Deg)); } } SimKit.Box("Ridge", r, new Vector3(0f, h + .04f, 0f), new Vector3(.16f, .1f, l + .1f), frame);
            Material lamp = SimKit.Mat(new Color(1f, .55f, .9f), .3f, 0f, 1.6f); for (int i = 0; i < 2 + level; i++) SimKit.Box("GrowLamp", r, new Vector3(0f, wall + .35f, -l * .4f + i * l * .8f / (1 + level)), new Vector3(w * .7f, .08f, .16f), lamp); SimKit.Box("Heater", r, new Vector3(-w * .5f + .5f, .5f, l * .5f - .6f), new Vector3(.7f, 1f, .5f), M(.7f, .3f, .1f, .4f)); SimKit.NightLamp(r, new Vector3(0f, wall, 0f), 11f, 8f, new Color(1f, .7f, .95f));
        }

        private static void Scaffold(Transform r, float w, float l, float h, Material wood)
        {
            Transform s = SimKit.Group("Scaffold", r); foreach (float x in new[] { -w * .5f - .5f, w * .5f + .5f }) foreach (float z in new[] { -l * .5f - .5f, 0f, l * .5f + .5f }) SimKit.Cyl("Pole", s, new Vector3(x, h * .5f, z), .05f, h, wood); for (float y = 1.2f; y < h; y += 1.4f) foreach (float x in new[] { -w * .5f - .5f, w * .5f + .5f }) SimKit.Box("Deck", s, new Vector3(x, y, 0f), new Vector3(.6f, .06f, l + 1f), wood); SimKit.Box("Bricks", s, new Vector3(0f, .3f, l * .5f + 1f), new Vector3(1.4f, .6f, .8f), M(.55f, .25f, .16f)); SimKit.Box("Slab", s, new Vector3(0f, .05f, 0f), new Vector3(w, .1f, l), M(.6f, .6f, .58f));
        }

        private static void Fences(Transform r)
        {
            Material wood = M(.5f, .37f, .24f); Transform g = SimKit.Group("Pastures", null); g.SetParent(r, true); g.position = Vector3.zero;
            foreach (FarmBuildingDef d in AgroCatalog.Config.buildings) { if (d.pastureL <= 0f) continue; Bounds b = Pasture(d); Rail(g, new Vector3(b.min.x, 0f, b.min.z), new Vector3(b.min.x, 0f, b.max.z), wood); Rail(g, new Vector3(b.max.x, 0f, b.min.z), new Vector3(b.max.x, 0f, b.max.z), wood); Rail(g, new Vector3(b.min.x, 0f, b.max.z), new Vector3(b.center.x - 1.2f, 0f, b.max.z), wood); Rail(g, new Vector3(b.center.x + 1.2f, 0f, b.max.z), new Vector3(b.max.x, 0f, b.max.z), wood); Transform gate = SimKit.Group("PastureGate", g, new Vector3(b.center.x - 1.2f, 0f, b.max.z), -62f); foreach (float y in new[] { .4f, .8f, 1.15f }) SimKit.Box("GateBar", gate, new Vector3(1.15f, y, 0f), new Vector3(2.3f, .09f, .05f), wood); SimKit.Box("GateBrace", gate, new Vector3(1.15f, .78f, .03f), new Vector3(2.35f, .08f, .04f), wood, false, Quaternion.Euler(0f, 0f, 18f)); }
        }

        private static void Rail(Transform g, Vector3 a, Vector3 b, Material m)
        {
            Vector3 d = b - a; float len = d.magnitude; int n = Mathf.Max(1, Mathf.RoundToInt(len / 2.4f)); Quaternion q = Quaternion.LookRotation(d); for (int i = 0; i <= n; i++) SimKit.Box("Post", g, a + d * (i / (float)n) + Vector3.up * .62f, new Vector3(.12f, 1.24f, .12f), m); foreach (float y in new[] { .45f, .95f }) SimKit.Box("Rail", g, (a + b) * .5f + Vector3.up * y, new Vector3(.05f, .12f, len), m, false, q); var c = new GameObject("RailCollider"); c.transform.SetParent(g, false); c.transform.SetPositionAndRotation((a + b) * .5f + Vector3.up * .6f, q); c.AddComponent<BoxCollider>().size = new Vector3(.12f, 1.2f, len);
        }
    }
}
