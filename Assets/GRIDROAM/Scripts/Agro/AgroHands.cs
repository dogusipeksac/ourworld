using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OurWorld.Agro
{
    public enum HandTool { None, Hoe, Seed, Fertilizer, Can, Weeder, Basket, Scythe, Fork }

    /// <summary>Work on foot: hand tools on a field, and the animal chores that take time next to the animal.</summary>
    public sealed class AgroHands : MonoBehaviour
    {
        public HandTool Tool { get; private set; } public bool Busy { get; private set; } public float Progress { get; private set; } public string Job { get; private set; } = ""; public float CanWater { get; private set; } = 10f; public bool Held; private float _stroke, _swing; private Transform _prop; private HandTool _shown; private ParticleSystem _drops, _bits; private AudioSource _sound; private Vector3 _aim; private bool _posed; private readonly HashSet<int> _done = new HashSet<int>(); private string _doneField = "";
        public string LastHarvest { get; private set; } = ""; private float _sum;
        private static bool En => LocalizationService.IsEnglish; private static string T(string tr, string en) => En ? en : tr; private static AgroSave S => AgroManager.S; private static PlayerModeController Mode => PlayerModeController.Instance; private ProceduralHumanoid Body => Mode?.FootController != null ? Mode.FootController.Humanoid : null;
        private static Material M(float r, float g, float b, float s = .2f, float m = 0f) => SimKit.Mat(new Color(r, g, b), s, m);

        public static string Name(HandTool t) => (En ? new[] { "None", "Hoe", "Seed bag", "Fertilizer", "Watering can", "Weed hook", "Basket", "Scythe", "Hay fork" } : new[] { "Yok", "Çapa", "Tohum torbası", "Gübre kovası", "Sulama kabı", "Ot çengeli", "Hasat sepeti", "Tırpan", "Yaba" })[(int)t];
        public static HandTool For(FieldWork w) => w switch { FieldWork.Plow => HandTool.Hoe, FieldWork.Cultivate => HandTool.Hoe, FieldWork.Seed => HandTool.Seed, FieldWork.Fertilize => HandTool.Fertilizer, FieldWork.Water => HandTool.Can, FieldWork.Spray => HandTool.Weeder, FieldWork.Weed => HandTool.Weeder, FieldWork.Harvest => HandTool.Basket, FieldWork.Mow => HandTool.Scythe, FieldWork.Bale => HandTool.Fork, _ => HandTool.None };

        public void Equip(HandTool t) { Tool = t; _done.Clear(); _sum = 0f; LastHarvest = ""; if (t == HandTool.None) Drop(); else if (t == HandTool.Can) CanWater = Mathf.Max(CanWater, 0f); GameFeelAudio.PlayUiClick(); }

        private void Start() { _sound = SimAudio.Source(gameObject, false, .6f); _drops = SimSpray.Create("CanWater", transform, new Color(.8f, .9f, 1f, .6f), 1.4f, .05f, 14f, .6f, 1f); _bits = SimSpray.Create("Bits", transform, new Color(.36f, .27f, .17f, .8f), 1.6f, .07f, 40f, .5f, 1f); }

        private void Update()
        {
            if (Busy) return; bool foot = Mode != null && Mode.CurrentMode == ControlMode.OnFoot; if (Tool == HandTool.None || S == null || !S.started || !foot) { if (_posed) Release(); if (_prop != null && !foot) Drop(); return; } if (Mode.IsModalLocked) { if (_posed) Release(); return; }
            AgroFieldView f = AgroManager.Instance.FieldAt(Mode.ActiveWorldPosition, 1.5f); Keyboard k = Keyboard.current; bool want = f != null && (Held || k != null && k.xKey.isPressed); if (k != null && k.zKey.wasPressedThisFrame) { Equip(HandTool.None); return; } Show(); if (!want) { if (_posed) Release(); _stroke = 0f; return; }
            float beat = Tool == HandTool.Hoe || Tool == HandTool.Scythe || Tool == HandTool.Fork ? .5f : .4f; _swing += Time.deltaTime / beat; Pose(); if ((_stroke += Time.deltaTime) >= beat) { _stroke = 0f; Stroke(f); }
        }

        /// <summary>One movement works the nearest cell in front that needs it.</summary>
        public bool Stroke(AgroFieldView f)
        {
            AgroField d = f.Data; Vector3 p = Mode.FootController.transform.position + Mode.FootController.transform.forward * .7f; int n = d.Soil.Length; FieldWork job = FieldWork.None; int best = -1; float near = 2.7f * 2.7f; if (_doneField != f.Def.id) { _done.Clear(); _doneField = f.Def.id; } CropDef crop = AgroCatalog.Crop(d.crop);
            for (int i = 0; i < n; i++) { Vector3 c = f.CellCentre(i) - p; float q = c.x * c.x + c.z * c.z; if (q >= near) continue; FieldWork w = Needs(d, crop, i); if (w == FieldWork.None) continue; near = q; best = i; job = w; }
            if (best < 0) return false; _aim = f.CellCentre(best); if (job == FieldWork.Water && CanWater < .05f) { AgroManager.Say(T("Sulama kabı boş: su deposu, kuyu ya da yalak yanında doldur", "The can is empty: fill it at the water tank or the well")); Refill(); return false; }
            string material = job == FieldWork.Seed ? string.IsNullOrEmpty(d.crop) ? d.plan : d.crop : job == FieldWork.Fertilize ? AgroManager.Instance.Fleet.Fertilizer : "";
            if (job == FieldWork.Water) { if (!AgroSim.Work(S, d, best, job, "", 1f, out _, out _, out _)) return false; CanWater -= 12f / n; _done.Add(best); }
            else { if (!AgroManager.Instance.Work(f, best, job, material, out string item, out float amount, out float quality, out string why)) { if (why != "") AgroManager.Say(why); return false; } if (job == FieldWork.Fertilize) _done.Add(best); if (item != null) { float kept = AgroSim.Add(S, item, amount, quality, AgroManager.Now); _sum += kept; LastHarvest = $"{_sum:0.#} {AgroCatalog.Item(item).Name}"; if (kept < amount * .5f) AgroManager.Say(T("Depoda yer yok", "No storage room")); } }
            _bits.transform.position = _aim + Vector3.up * .08f; _bits.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); if (job != FieldWork.Water) _bits.Emit(job == FieldWork.Plow || job == FieldWork.Cultivate ? 14 : 5); _sound.PlayOneShot(SimAudio.Noise(job == FieldWork.Water ? "agro_can" : "agro_dig", job == FieldWork.Water ? .15f : .7f), .12f); return true;
        }

        private FieldWork Needs(AgroField d, CropDef crop, int i)
        {
            byte soil = d.Soil[i]; switch (Tool)
            {
                case HandTool.Hoe: return soil == AgroSim.Stubble ? FieldWork.Plow : soil == AgroSim.Plowed ? FieldWork.Cultivate : FieldWork.None; case HandTool.Seed: return soil == AgroSim.Fine ? FieldWork.Seed : FieldWork.None; case HandTool.Fertilizer: return _done.Contains(i) ? FieldWork.None : FieldWork.Fertilize; case HandTool.Can: return d.Moist[i] < 215 && !_done.Contains(i) && soil != AgroSim.Stubble ? FieldWork.Water : FieldWork.None; case HandTool.Weeder: return d.Weed[i] >= 8 && soil != AgroSim.Stubble ? FieldWork.Weed : FieldWork.None;
                case HandTool.Basket: return soil == AgroSim.Planted && crop != null && crop.harvest != "mow" && crop.harvest != "combine" && d.Grow[i] >= 246 ? FieldWork.Harvest : FieldWork.None; case HandTool.Scythe: return soil == AgroSim.Planted && crop != null && d.Grow[i] >= 246 && crop.harvest == "combine" ? FieldWork.Harvest : soil == AgroSim.Planted && crop != null && crop.harvest == "mow" && d.Grow[i] >= 200 ? FieldWork.Mow : FieldWork.None; case HandTool.Fork: return soil == AgroSim.Swath ? FieldWork.Bale : FieldWork.None; default: return FieldWork.None;
            }
        }

        public bool Refill()
        {
            Vector3 p = Mode.ActiveWorldPosition; FarmBuildingDef w = AgroCatalog.Building("water_tank"); bool tank = AgroSim.Level(S, "water_tank", AgroManager.Now) > 0 && Vector2.Distance(new Vector2(p.x, p.z), new Vector2(w.x, w.z)) < 6f, well = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(AgroYard.Well.x, AgroYard.Well.z)) < 4f, tap = AgroManager.Instance.FieldAt(p, 3f)?.Data.irrigation > 0;
            if (!tank && !well && !tap && S.tank < 1f) return false; float want = 10f - CanWater; if (!well) { want = Mathf.Min(want, S.tank); S.tank -= want; } if (want < .1f) return false; CanWater += want; AgroManager.Say(T("Sulama kabı dolduruldu", "Watering can filled")); return true;
        }

        // --- Body and props -----------------------------------------------------------------------------------------------

        private void Pose()
        {
            ProceduralHumanoid h = Body; if (h == null) return; _posed = true; Transform t = Mode.FootController.transform; Vector3 f = t.forward; bool low = Tool == HandTool.Weeder || Tool == HandTool.Basket; Reach(t, Tool, _swing, out Vector3 a, out Vector3 b, out float lean, out float drop);
            h.SetKneel(low ? 1f : 0f); h.SetDualHandAction(true, a, b, 1f, 1f, lean, 16f, drop); Hold(a, b, f); SimSpray.Rate(_drops, Tool == HandTool.Can ? 120f : 0f); if (Tool == HandTool.Can && _prop != null) { _drops.transform.position = _prop.TransformPoint(new Vector3(0f, .16f, .42f)); _drops.transform.rotation = Quaternion.LookRotation(f + Vector3.down * .4f); }
        }

        /// <summary>Hand positions of one tool stroke; left hand first.</summary>
        public static void Reach(Transform t, HandTool tool, float swing, out Vector3 a, out Vector3 b, out float lean, out float drop)
        {
            Vector3 f = t.forward, r = t.right, o = t.position; float s = Mathf.Sin(swing * Mathf.PI * 2f), lift = Mathf.Max(0f, s); lean = 14f; drop = .02f;
            switch (tool)
            {
                // Long tools: the right hand leads the butt of the shaft, the angle puts the working end exactly on the soil at the bottom of the stroke.
                case HandTool.Hoe: b = o + f * (.12f + lift * .09f) + r * .15f + Vector3.up * (1.02f + lift * .16f); a = b + Shaft(f, 57f - lift * 66f, -14f) * .34f; lean = 27f - lift * 22f; break;
                case HandTool.Scythe: b = o + f * .14f + r * (.17f + s * .06f) + Vector3.up * 1f; a = b + Shaft(f, 52f, -10f + s * 30f) * .36f; lean = 20f; break;
                case HandTool.Fork: b = o + f * (.08f + s * .05f) + r * .17f + Vector3.up * (1f + lift * .12f); a = b + Shaft(f, 47f - lift * 37f, -12f) * .38f; lean = 26f - lift * 16f; break;
                case HandTool.Seed: case HandTool.Fertilizer: a = o + f * .24f + r * -.2f + Vector3.up * .98f; b = o + f * (.35f + lift * .3f) + r * (.3f - s * .35f) + Vector3.up * (1f + lift * .1f); lean = 8f; break;
                case HandTool.Can: b = o + f * .43f + r * .11f + Vector3.up * 1.06f; a = b - r * .125f - Vector3.up * .20f - f * .12f; lean = 9f; break;
                default: a = o + f * .46f + r * -.18f + Vector3.up * .42f; b = o + f * (.5f + s * .1f) + r * .12f + Vector3.up * (.3f + lift * .22f); lean = 38f; drop = .08f; break;
            }
        }

        private static Vector3 Shaft(Vector3 f, float down, float yaw) => Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.LookRotation(f) * Quaternion.Euler(down, 0f, 0f) * Vector3.forward;

        private void Hold(Vector3 a, Vector3 b, Vector3 f)
        {
            if (_prop == null) return; Place(_shown, _prop, a, b, f, _posed); if (_posed) Grasp(Body?.Grip, _shown, _prop, a, b);
        }

        public static void Place(HandTool tool, Transform prop, Vector3 a, Vector3 b, Vector3 f, bool posed)
        {
            Vector3 dir = (a - b).normalized; switch (tool) { case HandTool.Hoe: case HandTool.Scythe: case HandTool.Fork: prop.SetPositionAndRotation(b, Quaternion.LookRotation(dir.sqrMagnitude > .1f ? dir : f, Vector3.up)); break; case HandTool.Can: { Quaternion q = Quaternion.LookRotation(f) * Quaternion.Euler(posed ? 32f : 0f, 0f, 0f); prop.SetPositionAndRotation(b - q * new Vector3(0f, .285f, 0f), q); break; } case HandTool.Weeder: prop.SetPositionAndRotation(b, Quaternion.LookRotation(f + Vector3.down)); break; case HandTool.Basket: prop.SetPositionAndRotation(a + f * .1f + Vector3.down * .3f, Quaternion.LookRotation(f)); break; default: prop.SetPositionAndRotation(a + Vector3.down * (tool == HandTool.Fertilizer ? .235f : .17f), Quaternion.LookRotation(f)); break; }
        }

        /// <summary>Which hand really holds the tool; the free one keeps its own relaxed or picking shape.</summary>
        public static void Grasp(HandGripLayer grip, HandTool tool, Transform prop, Vector3 a, Vector3 b)
        {
            if (grip == null) return;
            switch (tool)
            {
                case HandTool.Hoe: case HandTool.Scythe: case HandTool.Fork: grip.HoldProp(true, prop, a); grip.HoldProp(false, prop, b); break;
                case HandTool.Can: grip.Hold(true, HandHold.Face(prop, new Vector3(-.12f, .05f, 0f), Vector3.left)); grip.Hold(false, HandHold.Rod(prop, new Vector3(0f, .285f, 0f), Vector3.forward, .013f, .04f, 1).Carried()); break;
                case HandTool.Weeder: grip.HoldProp(false, prop, b); break;
                case HandTool.Seed: case HandTool.Fertilizer: grip.HoldProp(true, prop, a); grip.Hold(false, HandHold.Fingers(.03f)); break;
                case HandTool.Basket: grip.Hold(true, HandHold.Fingers(.02f)); grip.Hold(false, HandHold.Fingers(.035f)); break;
            }
        }

        private void Show() { if (_shown != Tool || _prop == null) { Drop(); _shown = Tool; _prop = Prop(Tool, transform); } if (!_posed) { Transform t = Mode.FootController.transform; Vector3 b = t.position + t.right * .34f + Vector3.up * .82f; Hold(b + (Tool == HandTool.Hoe || Tool == HandTool.Scythe || Tool == HandTool.Fork ? Vector3.up * .4f + t.forward * .06f : Vector3.zero), b, t.forward); } }
        private void Drop() { if (_prop != null) Destroy(_prop.gameObject); _prop = null; _shown = HandTool.None; }
        private void Release() { _posed = false; ProceduralHumanoid h = Body; if (h != null) { h.SetDualHandAction(false, default, default, 0f, 0f); h.SetKneel(0f); } if (_drops != null) SimSpray.Rate(_drops, 0f); }

        public static Transform Prop(HandTool t, Transform parent)
        {
            Transform p = SimKit.Group("HandTool", parent); Material wood = M(.5f, .35f, .2f), steel = M(.6f, .62f, .65f, .6f, .8f), tin = M(.55f, .6f, .62f, .5f, .5f), sack = M(.72f, .6f, .4f), green = M(.1f, .38f, .2f, .5f); void Handle(float len) => SimKit.Cyl("Handle", p, new Vector3(0f, 0f, len * .5f - .35f), .016f, len, wood, false, Quaternion.Euler(90f, 0f, 0f));
            switch (t)
            {
                case HandTool.Hoe: Handle(1.5f); SimKit.Box("Blade", p, new Vector3(0f, -.08f, 1.13f), new Vector3(.18f, .16f, .015f), steel); break; case HandTool.Scythe: Handle(1.6f); SimKit.Box("Blade", p, new Vector3(-.34f, -.03f, 1.22f), new Vector3(.72f, .05f, .012f), steel, false, Quaternion.Euler(0f, -14f, 0f)); break; case HandTool.Fork: Handle(1.4f); SimKit.Box("Yoke", p, new Vector3(0f, 0f, 1.05f), new Vector3(.24f, .02f, .03f), steel); for (int i = 0; i < 4; i++) SimKit.Box("Tine", p, new Vector3((i - 1.5f) * .075f, 0f, 1.2f), new Vector3(.012f, .012f, .3f), steel); break;
                case HandTool.Seed: SimKit.Ball("Sack", p, Vector3.zero, new Vector3(.3f, .3f, .2f), sack); SimKit.Cyl("Neck", p, new Vector3(0f, .17f, 0f), .034f, .1f, sack); break; case HandTool.Fertilizer: Bucket(p, tin, M(.8f, .78f, .7f)); break; case HandTool.Can: SimKit.Cyl("Body", p, new Vector3(0f, .05f, 0f), .12f, .24f, green); SimKit.Cyl("Spout", p, new Vector3(0f, .1f, .24f), .018f, .36f, green, false, Quaternion.Euler(62f, 0f, 0f)); SimKit.Cyl("Rose", p, new Vector3(0f, .18f, .4f), .045f, .03f, tin, false, Quaternion.Euler(62f, 0f, 0f)); SimKit.Cyl("Grip", p, new Vector3(0f, .285f, 0f), .012f, .2f, green, false, Quaternion.Euler(90f, 0f, 0f)); foreach (float z in new[] { -.1f, .1f }) SimKit.Cyl("GripPost", p, new Vector3(0f, .225f, z), .011f, .125f, green); break; case HandTool.Weeder: SimKit.Cyl("Handle", p, Vector3.zero, .016f, .2f, wood, false, Quaternion.Euler(90f, 0f, 0f)); SimKit.Box("Hook", p, new Vector3(0f, -.03f, .16f), new Vector3(.06f, .08f, .012f), steel); break; default: Basket(p); break;
            }
            return p;
        }
        private static void Bucket(Transform p, Material m, Material fill) { SimKit.Cyl("Bucket", p, Vector3.zero, .14f, .26f, m); SimKit.Cyl("Content", p, new Vector3(0f, .12f, 0f), .125f, .03f, fill); SimKit.Cyl("Bail", p, new Vector3(0f, .235f, 0f), .011f, .13f, m, false, Quaternion.Euler(0f, 0f, 90f)); foreach (float s in new[] { -1f, 1f }) SimKit.Cyl("BailArm", p, new Vector3(s * .1f, .18f, 0f), .004f, .135f, m, false, Quaternion.Euler(0f, 0f, s * 33f)); }
        private static void Basket(Transform p) { Material w = M(.6f, .44f, .24f); SimKit.Cyl("Floor", p, new Vector3(0f, -.08f, 0f), .16f, .03f, w); for (int i = 0; i < 10; i++) { Quaternion q = Quaternion.Euler(0f, i * 36f, 0f); SimKit.Box("Wall", p, q * new Vector3(0f, 0f, .17f), new Vector3(.115f, .17f, .012f), w, false, q); } }

        // --- Chores with animals ------------------------------------------------------------------------------------------

        /// <summary>Feed, water or clean one building. Takes a few seconds beside it.</summary>
        public void Care(string kind, string building)
        {
            AgroBuilding b = AgroSim.Building(S, building); FarmBuildingDef d = AgroCatalog.Building(building); if (Busy || b == null || AgroSim.Level(S, building, AgroManager.Now) == 0) return; Vector3 face, at;
            if (kind == "feed" || kind == "water") { face = kind == "feed" ? AgroYard.FeedSpot(d) : AgroYard.WaterSpot(d); at = face + Vector3.forward * .85f; } else { at = new Vector3(d.x, 0f, d.z + d.l * .12f); face = new Vector3(d.x - 1f, 0f, d.z - d.l * .2f); }
            int eggs = kind == "clean" && d.look == "coop" ? S.animals.Count(a => AgroCatalog.Animal(a.kind).building == building && a.product >= .5f && AgroCatalog.Animal(a.kind).product != "" && !a.sick) : 0;
            StartCoroutine(Chore(eggs > 0 ? "collect" : kind, at, face, eggs > 0 ? 3.2f : kind == "clean" ? 4.2f : 3f, () =>
            {
                string why; bool ok; if (eggs > 0) { float sum = 0f; foreach (AgroAnimal a in S.animals.Where(a => AgroCatalog.Animal(a.kind).building == building).ToArray()) sum += AgroSim.Collect(S, a, AgroManager.Now, 1f, out _); ok = sum > 0f; why = ok ? T($"{sum:0.#} birim toplandı", $"Collected {sum:0.#} units") : T("Depoda yer yok", "No storage room"); }
                else { ok = kind == "feed" ? AgroFarm.Feed(S, b, out why) : kind == "water" ? AgroFarm.Water(S, b, out why) : AgroFarm.Clean(S, b, AgroManager.Now, out why); if (ok) why = kind == "feed" ? T("Yemlik dolduruldu", "Trough filled") : kind == "water" ? T("Suluk dolduruldu", "Water filled") : T("Barınak temizlendi, gübre depoda", "Shelter cleaned, manure stored"); } AgroManager.Say(why); if (ok) GameFeelAudio.PlayUiClick();
            }));
        }

        /// <summary>Milk, shear, check, brush or call the vet to one animal. The animal is held still meanwhile.</summary>
        public void Tend(string kind, AgroAnimal a)
        {
            AgroAnimalActor x = AgroManager.Instance.Herd.Actor(a.uid); if (Busy || x == null) { if (x == null) AgroManager.Say(T("Önce hayvanın yanına, çiftliğe git", "Go to the animal on the farm first")); return; } x.Hold = true; Vector3 face = x.transform.position; Vector3 side = Mode.ActiveWorldPosition - face; side.y = 0f; if (side.sqrMagnitude < .01f) side = Vector3.right; float r = Mathf.Lerp(.45f, .95f, Mathf.Clamp01(a.weight / 300f)); Vector3 at = face + side.normalized * r;
            StartCoroutine(Chore(kind, at, face, kind == "collect" ? 4.5f : 2.6f, () =>
            {
                string why = ""; bool ok = true; if (kind == "collect") { float got = AgroSim.Collect(S, a, AgroManager.Now, 1f, out string item); ok = got > 0f; why = ok ? T($"{got:0.#} {AgroCatalog.Item(item).nameTr} alındı, kalite {a.milkQuality * 100:0}", $"Got {got:0.#} {AgroCatalog.Item(item).nameEn}, quality {a.milkQuality * 100:0}") : a.sick ? T("Hasta hayvandan ürün alınmaz", "No produce from a sick animal") : a.product < .5f ? T("Henüz hazır değil", "Not ready yet") : T("Depoda yer yok", "No storage room"); }
                else if (kind == "treat") { ok = AgroFarm.Treat(S, a, AgroManager.Now, AgroManager.Instance.Pay, out why); if (ok) why = T(a.name + " tedavi edildi", a.name + " was treated"); }
                else if (kind == "brush") { a.clean = 1f; a.happy = Mathf.Min(1f, a.happy + .12f); S.animalXp++; why = T(a.name + " tarandı ve sakinleşti", a.name + " was brushed and is calm"); } else { S.animalXp++; why = $"{a.name}: {AgroPanel.Condition(a)}, " + T($"sağlık {a.health * 100:0}, açlık {a.hunger * 100:0}, susuzluk {a.thirst * 100:0}, ağırlık {a.weight:0.#} kg", $"health {a.health * 100:0}, hunger {a.hunger * 100:0}, thirst {a.thirst * 100:0}, weight {a.weight:0.#} kg"); } AgroManager.Say(why); if (ok) x.Call();
            }, x));
        }

        private IEnumerator Chore(string kind, Vector3 at, Vector3 face, float seconds, Action done, AgroAnimalActor hold = null)
        {
            Busy = true; Progress = 0f; Job = kind switch { "feed" => T("Yem veriliyor", "Feeding"), "water" => T("Su veriliyor", "Watering"), "clean" => T("Temizleniyor", "Cleaning"), "collect" => hold != null ? hold.Def.gives == "milk" ? T("Sağılıyor", "Milking") : hold.Def.gives == "wool" ? T("Kırkılıyor", "Shearing") : T("Toplanıyor", "Collecting") : T("Yumurta toplanıyor", "Collecting eggs"), "treat" => T("Tedavi ediliyor", "Treating"), "brush" => T("Taranıyor", "Brushing"), _ => T("Kontrol ediliyor", "Checking") };
            Mode.SetModalLock(this, true); Drop(); PlayerFootController foot = Mode.FootController; Vector3 d = face - at; d.y = 0f; at.y = .02f; foot.TeleportTo(at, Quaternion.LookRotation(d)); yield return null; bool milk = kind == "collect" && hold != null && hold.Def.gives == "milk", shear = kind == "collect" && hold != null && hold.Def.gives == "wool", small = hold != null && hold.Data.weight < 25f; Transform prop = SimKit.Group("ChoreProp", transform); Material tin = M(.62f, .66f, .68f, .6f, .6f), steel = M(.6f, .62f, .65f, .6f, .8f), wood = M(.5f, .35f, .2f);
            if (kind == "clean") { SimKit.Cyl("Handle", prop, new Vector3(0f, 0f, .35f), .016f, 1.4f, wood, false, Quaternion.Euler(90f, 0f, 0f)); SimKit.Box("Fork", prop, new Vector3(0f, 0f, 1.12f), new Vector3(.24f, .02f, .24f), steel); } else if (milk || kind == "feed" || kind == "water") Bucket(prop, tin, milk ? M(.97f, .96f, .92f) : kind == "water" ? SimKit.Mat(new Color(.3f, .55f, .7f), .9f) : M(.7f, .55f, .26f)); else if (shear) foreach (float s in new[] { -1f, 1f }) SimKit.Box("Shear", prop, new Vector3(s * .02f, 0f, .1f), new Vector3(.02f, .05f, .26f), steel, false, Quaternion.Euler(0f, s * 6f, 0f)); else if (kind == "treat") { SimKit.Cyl("Syringe", prop, new Vector3(0f, 0f, .08f), .014f, .14f, M(.9f, .95f, 1f, .8f), false, Quaternion.Euler(90f, 0f, 0f)); } else if (kind == "brush") SimKit.Box("Brush", prop, Vector3.zero, new Vector3(.09f, .05f, .16f), wood); else if (kind == "collect") Basket(prop);
            ParticleSystem bits = kind == "clean" || shear || kind == "feed" ? SimSpray.Create("ChoreBits", prop, shear ? new Color(.95f, .93f, .88f, .9f) : new Color(.7f, .58f, .3f, .8f), .8f, .07f, 45f, .8f, .8f) : milk || kind == "water" ? SimSpray.Create("ChoreStream", prop, milk ? new Color(1f, 1f, .97f, .9f) : new Color(.75f, .88f, 1f, .7f), 1.6f, .03f, 2f, .3f, 1f) : null; if (bits != null) SimSpray.Rate(bits, 40f); _sound.clip = SimAudio.Noise("agro_chore_" + kind, kind == "clean" || kind == "feed" ? .5f : .15f); _sound.loop = true; _sound.volume = .12f; _sound.Play();
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Progress = t / seconds; ProceduralHumanoid h = Body; Vector3 f = foot.transform.forward, r = foot.transform.right, o = foot.transform.position; float s = Mathf.Sin(t * (milk ? 9f : 5f)), up = Mathf.Max(0f, s); Vector3 a, b; float lean = 14f, knee = 0f;
                if (milk) { knee = 1f; a = o + f * .5f + r * -.08f + Vector3.up * (.5f + s * .05f); b = o + f * .5f + r * .08f + Vector3.up * (.5f - s * .05f); lean = 24f; prop.SetPositionAndRotation(o + f * .5f + Vector3.up * .13f, Quaternion.identity); bits.transform.position = (s > 0f ? a : b) + Vector3.down * .04f; bits.transform.rotation = Quaternion.LookRotation(Vector3.down); }
                else if (kind == "clean") { Reach(foot.transform, HandTool.Fork, t * 5f / (Mathf.PI * 2f), out a, out b, out lean, out _); prop.SetPositionAndRotation(b, Quaternion.LookRotation(a - b)); bits.transform.localPosition = new Vector3(0f, 0f, 1.1f); }
                else if (kind == "feed" || kind == "water") { a = o + f * .42f + r * -.14f + Vector3.up * .92f; b = o + f * .36f + r * .14f + Vector3.up * 1.05f; lean = 20f; prop.SetPositionAndRotation((a + b) * .5f + f * .05f, Quaternion.LookRotation(f) * Quaternion.Euler(Mathf.Lerp(20f, 105f, t / seconds), 0f, 0f)); bits.transform.localPosition = new Vector3(0f, .14f, .06f); bits.transform.rotation = Quaternion.LookRotation(Vector3.down + f * .3f); }
                else { knee = small || shear ? 1f : 0f; float y = small ? .28f : shear ? .55f : Mathf.Clamp(hold != null ? hold.Data.weight / 420f : .6f, .55f, 1.25f); a = o + f * .5f + r * (-.2f + s * .05f) + Vector3.up * y; b = o + f * (.55f + up * .06f) + r * (.12f + s * .16f) + Vector3.up * (y + s * .06f); lean = small ? 30f : 14f; prop.SetPositionAndRotation(b, Quaternion.LookRotation(f)); }
                if (h != null) { h.SetKneel(knee); h.SetDualHandAction(true, a, b, 1f, 1f, lean, 16f, knee > 0f ? .08f : .02f);
                    if (h.Grip != null)
                    {
                        if (milk) { h.Grip.Hold(true, HandHold.Fingers(.014f)); h.Grip.Hold(false, HandHold.Fingers(.014f)); }
                        else if (kind == "clean" || kind == "feed" || kind == "water") { h.Grip.HoldProp(true, prop, a); h.Grip.HoldProp(false, prop, b); }
                        else if (shear || kind == "treat" || kind == "brush") h.Grip.HoldProp(false, prop, b);
                    } } yield return null;
            }
            _sound.Stop(); _sound.loop = false; _sound.volume = 1f; Destroy(prop.gameObject); Release(); if (hold != null) hold.Hold = false; Mode.SetModalLock(this, false); Busy = false; Progress = 0f; done();
        }

        private void OnDisable() { StopAllCoroutines(); Busy = false; Mode?.SetModalLock(this, false); Drop(); if (_posed) Release(); }
    }
}
