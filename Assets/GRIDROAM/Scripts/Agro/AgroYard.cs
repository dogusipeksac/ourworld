using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Agro
{
    /// <summary>The farmyard: ground, track, gate, every building at its present level, troughs, nests and pastures.</summary>
    public sealed class AgroYard : MonoBehaviour
    {
        public static readonly Vector3 Gate = new Vector3(157.5f, 0f, 0f), Office = new Vector3(166.5f, 0f, -7.5f), Well = new Vector3(159.6f, 0f, -7.2f);
        /// <summary>x of the lane between the two field columns.</summary>
        public const float FieldLane = 219.35f;
        public static readonly Rect Loading = Rect.MinMaxRect(157f, -12f, 197f, 11f);
        private sealed class Site { public AgroBuilding Data; public FarmBuildingDef Def; public Transform Root, Feed, Water, Dirt, Eggs; public int Shown = -1; public bool Building; }
        public AgroConstructionCrew Crew { get; private set; }
        public SimulationHostNpc ForemanNpc { get; private set; }
        private readonly Dictionary<string, Site> _sites = new Dictionary<string, Site>(); private float _tick; private bool _cleared; private Transform _base; private TextMesh _sign;
        private static bool En => LocalizationService.IsEnglish;
        private static Material M(float r, float g, float b, float smooth = .15f, float metal = 0f) => SimKit.Mat(new Color(r, g, b), smooth, metal);

        private static Material GroundMat(string albedoName, string normalName, Color primary, Color worn, float metres, float bumpScale, float smoothness)
        {
            Shader groundShader = Shader.Find("GRIDROAM/Ground");
            if (groundShader == null) return SimKit.Mat(primary, smoothness, 0f);
            Material m = new Material(groundShader) { enableInstancing = true };
            Texture2D alb = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + albedoName);
            Texture2D nrm = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + normalName);
            Texture2D noise = Resources.Load<Texture2D>("WorldKit/WK_Detail");
            if (alb != null) { m.SetTexture("_BaseMap", alb); m.SetTexture("_SecondMap", alb); }
            if (nrm != null) m.SetTexture("_BumpMap", nrm);
            if (noise != null) m.SetTexture("_NoiseMap", noise);
            m.SetColor("_BaseColor", primary);
            m.SetColor("_SecondColor", worn);
            m.SetFloat("_Metres", metres);
            m.SetFloat("_BumpScale", bumpScale);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Asphalt", 0f);
            return m;
        }

        private void Start()
        {
            _base = SimKit.Group("Ground", transform);
            Material track = GroundMat("ph_sand_albedo", "ph_sand_normal", new Color(.78f, .66f, .51f), new Color(.62f, .51f, .38f), 2.8f, .75f, .09f);
            Material gravel = GroundMat("ph_cobblestone_albedo", "ph_cobblestone_normal", new Color(.88f, .86f, .82f), new Color(.74f, .72f, .68f), 3.2f, .70f, .14f);
            SimKit.Box("Track", _base, new Vector3(182.5f, -.043f, 0f), new Vector3(53f, .05f, 4.6f), track); SimKit.Box("YardGround", _base, new Vector3(177f, -.045f, -.5f), new Vector3(40f, .05f, 23f), gravel);
            SimKit.Box("FieldLane", _base, new Vector3(FieldLane, -.045f, 31f), new Vector3(3.6f, .05f, 52f), track); SimKit.Box("BarnLane", _base, new Vector3(196.9f, -.044f, 29f), new Vector3(1.5f, .05f, 38f), track); SimKit.Box("CoopLane", _base, new Vector3(177.4f, -.045f, 47.4f), new Vector3(40.4f, .05f, 2.2f), track); SimKit.Box("ShelterLane", _base, new Vector3(177.4f, -.045f, 22f), new Vector3(40.4f, .05f, 1.8f), track); SimKit.Box("SouthLane", _base, new Vector3(169f, -.044f, -17.5f), new Vector3(2.4f, .05f, 12f), track); SimKit.Box("StableLane", _base, new Vector3(176f, -.045f, -23.4f), new Vector3(34f, .05f, 2.6f), track); SimKit.Box("GreenhouseLane", _base, new Vector3(178f, -.044f, -35f), new Vector3(2.4f, .05f, 22f), track);
            WorldKit.Place("Farm_Gate", _base, new Vector3(157.5f, 0f, 0f), 90f);
            foreach (float z in new[] { -4.1f, 4.1f }) WorldKit.Solid("GatePost", _base, new Vector3(157.5f, 1.6f, z), new Vector3(.8f, 3.2f, .8f));
            SimKit.Sign(En ? "AYDOS FARM" : "AYDOS ÇİFTLİĞİ", _base, new Vector3(157.43f, 3.86f, 0f), 90f, .062f, new Color(.2f, .14f, .08f));
            Transform o = SimKit.Group("Office", _base, Office, 0f);
            WorldKit.Place("Farm_Office", o, Vector3.zero);
            WorldKit.Solid("Desk", o, new Vector3(0f, .5f, 0f), new Vector3(1.4f, 1f, .5f)); WorldKit.Solid("Board", o, new Vector3(0f, 1.3f, .25f), new Vector3(2.4f, 2.6f, .14f));
            _sign = SimKit.Sign("", o, new Vector3(0f, 1.75f, .17f), 0f, .036f, new Color(.2f, .14f, .08f));
            InteractableTrigger officeTrig = SimKit.Prompt("agro_office", o, new Vector3(0f, 0f, -.8f), 2.6f,
                "💬 İlyas Dayı ile konuş · Aydos Çiftliği",
                "💬 Talk to Uncle İlyas · Aydos Farm");
            officeTrig.Configure(InteractableKind.TownCitizen, "agro_office", "ui.btn.talk", 2.6f);
            ForemanNpc = SimulationHostNpc.Spawn(
                o,
                "AgroForemanNpc_Ilyas",
                new Vector3(-1.18f, 0f, -0.35f),
                145f,
                "İlyas Dayı",
                CharacterArchetype.ElderMale,
                new Color(0.36f, 0.48f, 0.24f),
                new Color(0.22f, 0.18f, 0.14f),
                paletteSeed: 6,
                ambientGreetingTr: "Bereketli günler Deniz! Çiftlik işleri için yanıma gel!",
                ambientGreetingEn: "Good day, Deniz! Come talk to me about the farm!");
            SimKit.NightLamp(o, new Vector3(0f, 3f, -.5f), 12f, 9f);
            Transform well = SimKit.Group("Well", _base, Well);
            WorldKit.Place("Farm_Well", well, Vector3.zero);
            var ring = well.gameObject.AddComponent<CapsuleCollider>(); ring.radius = 1f; ring.height = 3f; ring.center = new Vector3(0f, 1f, 0f);
            Crew = gameObject.GetComponent<AgroConstructionCrew>() ?? gameObject.AddComponent<AgroConstructionCrew>();
            Rebuild(); Invoke(nameof(ClearTrees), 4f);
        }

        private void ClearTrees() { if (_cleared) return; _cleared = true; SimKit.ClearPlants(new Bounds(new Vector3(177f, 0f, 9.5f), new Vector3(41f, 10f, 112f))); foreach (FieldDef f in AgroCatalog.Config.fields.Where(f => f.kind == "field")) SimKit.ClearPlants(new Bounds(new Vector3(f.x, 0f, f.z), new Vector3(f.w * AgroCatalog.Config.cellSize + 2f, 10f, f.l * AgroCatalog.Config.cellSize + 2f))); }

        public void Rebuild() { Crew?.ClearAll(); foreach (Site s in _sites.Values) if (s.Root != null) Destroy(s.Root.gameObject); _sites.Clear(); _tick = 0f; }

        /// <summary>Immediately synchronizes all farm buildings and active construction crews (e.g. after ad speedup completion).</summary>
        public void RefreshNow() { _tick = 0f; SyncSites(); }

        public static Vector3 Door(FarmBuildingDef d) => new Vector3(d.x, 0f, d.z + (d.pastureL > 0f ? d.l * .5f + .8f : d.z < 0f && d.id != "greenhouse" ? d.l * .5f + 1f : -d.l * .5f - 1f));
        /// <summary>Fenced ground behind a shelter.</summary>
        public static Bounds Pasture(FarmBuildingDef d) => new Bounds(new Vector3(d.x, 0f, d.z + d.l * .5f + .4f + d.pastureL * .5f), new Vector3(d.pastureW, 4f, d.pastureL));
        public static Vector3 FeedSpot(FarmBuildingDef d) => new Vector3(d.x - d.w * .25f, 0f, d.z + d.l * .5f + 1.1f);
        public static Vector3 WaterSpot(FarmBuildingDef d) => new Vector3(d.x + d.w * .28f, 0f, d.z + d.l * .5f + 1.1f);

        private void Update()
        {
            if ((_tick -= Time.deltaTime) > 0f) return; _tick = .5f;
            SyncSites();
        }

        private void SyncSites()
        {
            AgroSave s = AgroManager.S; if (s == null) return; float now = AgroManager.Now;
            if (_sign != null) _sign.text = s.started ? (En ? "FARM OFFICE\nlevel " : "ÇİFTLİK OFİSİ\nseviye ") + AgroCatalog.Level(s) : En ? "FARMLAND FOR LEASE\nStart your own farm\n" + AgroFarm.StartCost + " ₺" : "KİRALIK TARIM ARAZİSİ\nKendi çiftliğini kur\n" + AgroFarm.StartCost + " ₺";
            if (_sites.Count > 0)
            {
                List<string> stale = null;
                foreach (KeyValuePair<string, Site> kv in _sites)
                {
                    if (!s.buildings.Exists(b => b.def == kv.Key)) (stale ??= new List<string>()).Add(kv.Key);
                }
                if (stale != null)
                {
                    for (int i = 0; i < stale.Count; i++)
                    {
                        Site old = _sites[stale[i]];
                        if (old.Root != null) Destroy(old.Root.gameObject);
                        Crew?.SetSiteActive(old.Def, false);
                        _sites.Remove(stale[i]);
                    }
                }
            }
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
            bool wasBuilding = x.Building && x.Shown > 0;
            if (x.Root != null) Destroy(x.Root.gameObject); x.Shown = x.Data.level; x.Building = work; x.Feed = x.Water = x.Dirt = x.Eggs = null; FarmBuildingDef d = x.Def; Transform r = x.Root = SimKit.Group(d.id, transform, new Vector3(d.x, 0f, d.z), d.yaw); int level = x.Data.level;
            Crew?.SetSiteActive(d, work, emitCompletionBurst: wasBuilding && !work);
            if (d.id == "fence") { if (!work) Fences(r); else Scaffold(r, 4f, 4f, 1.5f); return; }
            float w = d.w, l = d.l, h = d.h * (1f + .06f * (level - 1)); if (work) Scaffold(r, w, l, h);
            if (!work || level > 1) switch (d.look)
            {
                case "house": House(r, d, w, l, h, level); break;
                case "silo": for (int i = 0; i < level; i++) Silo(r, new Vector3(0f, 0f, 0f) + (i == 0 ? Vector3.zero : new Vector3(i == 1 ? -3.4f : 3.2f, 0f, i == 1 ? -1.6f : -1.8f)), i == 0 ? 1.9f : 1.35f, h * (i == 0 ? 1f : .8f)); break;
                case "tank":
                    float fat = (1.6f + .12f * level) / 1.72f;
                    WorldKit.Place("Farm_Tank", r, Vector3.zero, Quaternion.identity, new Vector3(fat, h / 5f, fat));
                    SolidRound("Tank", r, new Vector3(0f, h * .5f, 0f), 1.72f * fat, h);
                    break;
                case "shed": case "coop": Shelter(x, d, r, w, l, h, d.look == "coop"); break;
                case "greenhouse": Greenhouse(r, d, w, l, h, level); break;
                default: Hall(r, d, w, l, h, level); break;
            }
            Vector3 door = Door(d) - new Vector3(d.x, 0f, d.z); SimKit.Prompt("agro_b_" + d.id, r, door, 2.8f, d.nameTr, d.nameEn); 
            bool front = door.z > 0f && d.pastureL <= 0f;
            float gateTop = Mathf.Min(h - .5f, 3.6f), plateY = d.look == "house" ? level > 1 ? 3.95f : 3.3f : d.look == "greenhouse" ? h * .55f + .3f : d.pastureL > 0f ? Mathf.Min(h - .3f, 2.75f) : d.look == "silo" || d.look == "tank" ? 2.2f : (gateTop + .18f + h) * .5f;
            string title = d.Name.ToUpper(En ? System.Globalization.CultureInfo.InvariantCulture : new System.Globalization.CultureInfo("tr-TR"));
            float plateZ = (d.look == "silo" ? 1.98f : d.look == "tank" ? 1.72f * (1.6f + .12f * level) / 1.72f + .06f : l * .5f + .1f) * (front ? 1f : -1f);
            Transform plate = SimKit.Group("NamePlate", r, new Vector3(0f, plateY, plateZ), front ? 0f : 180f);
            WorldKit.Place("Farm_Plate", plate, Vector3.zero, Quaternion.identity, new Vector3(title.Length * .2f + .4f, 1f, 1f));
            SimKit.Sign(title, plate, new Vector3(0f, 0f, .04f), 180f, .045f, new Color(.95f, .92f, .82f));
        }

        // --- Shapes -------------------------------------------------------------------------------------------------------

        private static void Mesh(string name, Transform p, Vector3[] v, int[] t, Material m, bool solid = false) { var flatV = new Vector3[t.Length]; var flatT = new int[t.Length]; for (int i = 0; i < t.Length; i++) { flatV[i] = v[t[i]]; flatT[i] = i; } var mesh = new Mesh { name = name, vertices = flatV, triangles = flatT }; mesh.RecalculateNormals(); mesh.RecalculateBounds(); var g = new GameObject(name); g.transform.SetParent(p, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = m; if (solid) g.AddComponent<MeshCollider>().sharedMesh = mesh; }

        private static void House(Transform r, FarmBuildingDef d, float w, float l, float h, int level)
        {
            float f = l * .5f;
            WorldKit.Place(level > 1 ? "Farm_House2" : "Farm_House", r, Vector3.zero, Quaternion.identity, new Vector3(1f, h / (d.h * (level > 1 ? 1.06f : 1f)), 1f));
            WorldKit.Solid("Walls", r, new Vector3(0f, h * .5f, 0f), new Vector3(w + .2f, h, l + .2f));
            WorldKit.Solid("Step", r, new Vector3(0f, .1f, f + .6f), new Vector3(2.2f, .2f, 1.1f));
            if (level > 1)
            {
                WorldKit.Solid("Porch", r, new Vector3(0f, .09f, f + 1.2f), new Vector3(6.4f, .18f, 2.4f));
                foreach (float x in new[] { -2.95f, -1f, 1f, 2.95f }) WorldKit.Solid("PorchPost", r, new Vector3(x, 1.45f, f + 2.2f), new Vector3(.18f, 2.9f, .18f));
            }
            SimKit.NightLamp(r, new Vector3(0f, 2.7f, f + 1f), 10f, 8f);
        }

        private static void Silo(Transform r, Vector3 at, float rad, float h)
        {
            Transform g = SimKit.Group("Silo", r, at);
            WorldKit.Place("Farm_Silo", g, Vector3.zero, Quaternion.identity, new Vector3(rad / 1.9f, h / 8f, rad / 1.9f));
            SolidRound("Bin", g, new Vector3(0f, h * .5f, 0f), rad, h);
        }

        private static void SolidRound(string name, Transform p, Vector3 at, float radius, float h)
        {
            var c = new GameObject(name).AddComponent<CapsuleCollider>(); c.transform.SetParent(p, false); c.transform.localPosition = at; c.radius = radius; c.height = h + radius * 2f;
        }

        private static void Hall(Transform r, FarmBuildingDef d, float w, float l, float h, int level)
        {
            bool shop = d.look == "workshop", cold = d.id == "milk_store"; float side = d.z < 0f ? 1f : -1f, f = side * l * .5f;
            string model = d.look == "barn" ? "Farm_Barn" : shop ? "Farm_Workshop" : cold ? "Farm_MilkStore" : d.store == "feed" ? "Farm_FeedStore" : "Farm_Warehouse";
            WorldKit.Place(model, r, Vector3.zero, Quaternion.Euler(0f, side > 0f ? 0f : 180f, 0f), new Vector3(1f, h / d.h, 1f));
            WorldKit.Solid("WallBack", r, new Vector3(0f, h * .5f, -f), new Vector3(w, h, .2f)); foreach (float x in new[] { -w * .5f, w * .5f }) WorldKit.Solid("WallSide", r, new Vector3(x, h * .5f, 0f), new Vector3(.2f, h, l));
            float gate = Mathf.Min(w * .5f, 4.2f), gh = Mathf.Min(h - .5f, 3.6f), part = (w - gate) * .5f; foreach (float x in new[] { -1f, 1f }) WorldKit.Solid("WallFront", r, new Vector3(x * (gate + part) * .5f, h * .5f, f), new Vector3(part, h, .2f));
            SimKit.NightLamp(r, new Vector3(0f, gh + .2f, f + side * 1f), 12f, 9f);
            if (shop)
            {
                WorldKit.Solid("Bench", r, new Vector3(0f, .5f, -f + side * .6f), new Vector3(w * .7f, 1f, .8f));
                WorldKit.Place("Service_Drum", r, new Vector3(w * .38f, .05f, 0f)); WorldKit.Solid("OilDrum", r, new Vector3(w * .38f, .45f, 0f), new Vector3(.6f, .9f, .6f));
                WorldKit.Place("Service_TyreStack", r, new Vector3(-w * .38f, .05f, 0f), Quaternion.identity, new Vector3(1.5f, 1.2f, 1.5f));
                if (level > 1) { WorldKit.Place("Service_ToolChest", r, new Vector3(-w * .36f, .05f, -f + side * 2.2f), 90f); WorldKit.Place("Service_Compressor", r, new Vector3(w * .38f, .05f, -f + side * 2.2f)); }
            }
            else if (cold) for (int i = 0; i < 1 + level; i++) { Vector3 v = new Vector3(-w * .25f + i * w * .25f, .05f, 0f); WorldKit.Place("Farm_Vat", r, v, side > 0f ? 0f : 180f); WorldKit.Solid("MilkVat", r, v + Vector3.up, new Vector3(1.2f, 2f, 1.2f)); }
            else if (d.store == "feed") for (int i = 0; i < 4 + level * 4; i++) WorldKit.Place("Farm_Bale", r, new Vector3(-w * .3f + i % 4 * w * .2f, .06f + i / 4 * .48f, -f * .45f), Quaternion.Euler(0f, i * 37 % 7 - 3f, 0f), new Vector3(w * .19f, 1f, 1f));
            else for (int i = 0; i < 6 + level * 3; i++) WorldKit.Place("Farm_Crate", r, new Vector3(-w * .34f + i % 5 * w * .17f, .06f + i / 5 * .47f, -f * .5f), i * 41 % 9 - 4f);
        }

        private static void Shelter(Site x, FarmBuildingDef d, Transform r, float w, float l, float h, bool coop)
        {
            float f = l * .5f;
            WorldKit.Place("Farm_" + d.id, r, Vector3.zero, Quaternion.identity, new Vector3(1f, h / d.h, 1f));
            if (h > 2.4f) foreach (float s in new[] { -1f, 1f }) WorldKit.Solid("WallBack", r, new Vector3(s * (w * .25f + .32f), h * .5f, -f), new Vector3(w * .5f - .64f, h, .16f));
            else WorldKit.Solid("WallBack", r, new Vector3(0f, h * .5f, -f), new Vector3(w, h, .16f));
            foreach (float s in new[] { -1f, 1f }) { WorldKit.Solid("WallSide", r, new Vector3(s * w * .5f, h * .5f, 0f), new Vector3(.16f, h, l)); WorldKit.Solid("Post", r, new Vector3(s * w * .18f, h * .5f, f), new Vector3(.2f, h, .2f)); }
            SimKit.NightLamp(r, new Vector3(0f, h - .3f, 0f), 8f, 6f);
            // Trough and water stand at the pasture side.
            Vector3 fs = new Vector3(-w * .25f, 0f, f + 1.1f), ws = new Vector3(w * .28f, 0f, f + 1.1f); float tw = coop ? 1.2f : 2.6f, ww = coop ? .9f : 1.8f;
            Transform t = SimKit.Group("Trough", r, fs); WorldKit.Place("Farm_Trough", t, Vector3.zero, Quaternion.identity, new Vector3(tw / 2.6f, 1f, 1f)); WorldKit.Solid("Side", t, new Vector3(0f, .27f, 0f), new Vector3(tw, .54f, .7f));
            x.Feed = SimKit.Group("FeedLevel", t, new Vector3(0f, .16f, 0f)); SimKit.Box("Feed", x.Feed, new Vector3(0f, .13f, 0f), new Vector3(tw - .1f, .26f, .44f), M(.7f, .55f, .26f));
            Transform wt = SimKit.Group("WaterTrough", r, ws); WorldKit.Place("Farm_WaterTrough", wt, Vector3.zero, Quaternion.identity, new Vector3(ww / 1.8f, 1f, 1f)); WorldKit.Solid("Side", wt, new Vector3(0f, .26f, 0f), new Vector3(ww, .52f, .7f));
            x.Water = SimKit.Group("WaterLevel", wt, new Vector3(0f, .2f, 0f)); SimKit.Box("Water", x.Water, Vector3.zero, new Vector3(ww - .1f, .02f, .54f), SimKit.Mat(new Color(.18f, .4f, .5f), .95f, .1f));
            SimKit.Prompt("agro_care_feed_" + x.Def.id, r, fs + new Vector3(0f, 0f, .8f), 1.7f, "Yemliği Doldur", "Fill the Trough"); SimKit.Prompt("agro_care_water_" + x.Def.id, r, ws + new Vector3(0f, 0f, .8f), 1.7f, "Suluğu Doldur", "Fill the Water"); SimKit.Prompt("agro_care_clean_" + x.Def.id, r, new Vector3(0f, 0f, 0f), 2f, coop ? "Yumurta Topla / Temizle" : "Barınağı Temizle", coop ? "Collect Eggs / Clean" : "Clean the Shelter");
            x.Dirt = SimKit.Group("Dung", r); var rnd = new System.Random(x.Def.id.Length); for (int i = 0; i < 14; i++) { float a = (float)rnd.NextDouble(), b = (float)rnd.NextDouble(); SimKit.Ball("Pat", x.Dirt, new Vector3((a - .5f) * (w - 1.2f), coop ? .1f : .12f, (b - .5f) * (l - 1f)), coop ? new Vector3(.16f, .05f, .16f) : new Vector3(.45f, .12f, .4f), M(.2f, .14f, .08f, .3f)); }
            if (coop)
            {
                x.Eggs = SimKit.Group("Eggs", r);
                for (int i = 0; i < 4; i++) WorldKit.Place("Farm_Nest", r, new Vector3(Nest(i) * w, .04f, -f + .45f), Quaternion.identity, new Vector3(w * .15f, 1f, 1f));
                for (int i = 0; i < 16; i++) SimKit.Ball("Egg", x.Eggs, new Vector3(Nest(i % 4) * w + (i / 4 % 2 - .5f) * .2f, .74f, -f + .35f + i / 8 * .2f), new Vector3(.08f, .1f, .08f), M(.95f, .9f, .82f, .4f));
                WorldKit.Place("Farm_Perch", r, Vector3.zero, Quaternion.identity, new Vector3(w * .6f, Mathf.Min(1f, h / 2.6f), 1f));
            }
            else for (int i = 1; i < Mathf.Max(2, d.capacity * .5f); i++)
            {
                float sx = -w * .5f + i * w / Mathf.Max(2f, d.capacity * .5f); if (Mathf.Abs(sx) <= .9f) continue;
                WorldKit.Place("Farm_Stall", r, new Vector3(sx, .04f, -l * .22f), Quaternion.identity, new Vector3(1f, 1f, l * .5f / 4f)); WorldKit.Solid("Stall", r, new Vector3(sx, .6f, -l * .22f), new Vector3(.08f, 1.1f, l * .5f));
            }
        }

        private static float Nest(int i) => new[] { -.38f, -.22f, .22f, .38f }[i];

        private static void Greenhouse(Transform r, FarmBuildingDef d, float w, float l, float h, int level)
        {
            Material glass = OurWorldModelLibrary.GetTransparentArchitecturalGlassMaterial(); if (glass == null) glass = SimKit.Mat(new Color(.7f, .85f, .85f, .25f), .9f); float wall = h * .55f;
            WorldKit.Place("Farm_GreenhouseFrame", r, Vector3.zero, Quaternion.identity, new Vector3(1f, h / d.h, 1f));
            // One glass mesh for walls, gables and roof; the door side stays open between x -1 and 1.
            float x = w * .5f, z = l * .5f; var v = new List<Vector3>(); var t = new List<int>();
            void Pane(params Vector3[] q) { int n = v.Count; v.AddRange(q); for (int i = 2; i < q.Length; i++) { t.Add(n); t.Add(n + i - 1); t.Add(n + i); t.Add(n); t.Add(n + i); t.Add(n + i - 1); } }
            foreach (float s in new[] { -1f, 1f })
            {
                Pane(new Vector3(s * x, .5f, -z), new Vector3(s * x, .5f, z), new Vector3(s * x, wall, z), new Vector3(s * x, wall, -z)); Pane(new Vector3(s * x, wall, -z), new Vector3(s * x, wall, z), new Vector3(0f, h, z), new Vector3(0f, h, -z));
                Pane(new Vector3(-x, wall, s * z), new Vector3(x, wall, s * z), new Vector3(0f, h, s * z)); Pane(new Vector3(s * x, .5f, -z), new Vector3(s, .5f, -z), new Vector3(s, wall, -z), new Vector3(s * x, wall, -z));
                WorldKit.Solid("EndGlass", r, new Vector3(s * (w * .25f + .5f), wall * .5f, -z), new Vector3(w * .5f - 1f, wall, .12f)); WorldKit.Solid("SideGlass", r, new Vector3(s * x, wall * .5f, 0f), new Vector3(.12f, wall, l));
            }
            Pane(new Vector3(-x, .5f, z), new Vector3(x, .5f, z), new Vector3(x, wall, z), new Vector3(-x, wall, z)); WorldKit.Solid("BackGlass", r, new Vector3(0f, wall * .5f, z), new Vector3(w, wall, .12f));
            Mesh("Glass", r, v.ToArray(), t.ToArray(), glass);
            for (int i = 0; i < 2 + level; i++) WorldKit.Place("Farm_GrowLamp", r, new Vector3(0f, wall + .15f, -l * .4f + i * l * .8f / (1 + level)), Quaternion.identity, new Vector3(w * .7f, 1f, 1f));
            WorldKit.Place("Farm_Heater", r, new Vector3(-w * .5f + 1.05f, 0f, l * .5f - .4f), 180f); SimKit.NightLamp(r, new Vector3(0f, wall, 0f), 11f, 8f, new Color(1f, .7f, .95f));
        }

        private static void Scaffold(Transform r, float w, float l, float h)
        {
            Transform s = SimKit.Group("Scaffold", r); int n = Mathf.CeilToInt((l + 1f) / 2f), up = Mathf.Max(1, Mathf.CeilToInt((h - .6f) / 2f));
            for (int i = 0; i < n; i++) for (int k = 0; k < up; k++) foreach (float x in new[] { -1f, 1f }) WorldKit.Place("Site_Scaffold", s, new Vector3(x * (w * .5f + .75f), k * 1.98f, (i - (n - 1) * .5f) * 2f), x > 0f ? 0f : 180f);
            WorldKit.Place("Site_Bricks", s, new Vector3(0f, 0f, l * .5f + 1.2f), 12f); WorldKit.Place("Site_Bricks", s, new Vector3(-w * .3f, .1f, 0f), 95f);
            foreach (float cx in new[] { -(w * .5f + 1.35f), w * .5f + 1.35f })
                foreach (float cz in new[] { -(l * .5f + 1.35f), l * .5f + 1.35f })
                    WorldKit.Place("Prop_Cone", s, new Vector3(cx, 0f, cz), 0f);
            SimKit.Box("Slab", s, new Vector3(0f, .05f, 0f), new Vector3(w, .1f, l), M(.6f, .6f, .58f));
        }

        private static void Fences(Transform r)
        {
            Transform g = SimKit.Group("Pastures", null); g.SetParent(r, true); g.position = Vector3.zero;
            foreach (FarmBuildingDef d in AgroCatalog.Config.buildings) { if (d.pastureL <= 0f) continue; Bounds b = Pasture(d); Rail(g, new Vector3(b.min.x, 0f, b.min.z), new Vector3(b.min.x, 0f, b.max.z)); Rail(g, new Vector3(b.max.x, 0f, b.min.z), new Vector3(b.max.x, 0f, b.max.z)); Rail(g, new Vector3(b.min.x, 0f, b.max.z), new Vector3(b.center.x - 1.2f, 0f, b.max.z)); Rail(g, new Vector3(b.center.x + 1.2f, 0f, b.max.z), new Vector3(b.max.x, 0f, b.max.z)); Transform gate = SimKit.Group("PastureGate", g, new Vector3(b.center.x - 1.2f, 0f, b.max.z), -62f); WorldKit.Place("Farm_PastureGate", gate, Vector3.zero); }
        }

        private static void Rail(Transform g, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; float len = d.magnitude; int n = Mathf.Max(1, Mathf.RoundToInt(len / 2.4f)); Quaternion q = Quaternion.LookRotation(d);
            for (int i = 0; i < n; i++) WorldKit.Place("Farm_Rail", g, a + d * ((i + .5f) / n), q, new Vector3(1f, 1f, len / n / 2.4f));
            WorldKit.Place("Farm_Post", g, b, q);
            Transform c = WorldKit.Solid("RailCollider", g, (a + b) * .5f + Vector3.up * .6f, new Vector3(.12f, 1.2f, len)).transform; c.localRotation = q;
        }
    }
}
