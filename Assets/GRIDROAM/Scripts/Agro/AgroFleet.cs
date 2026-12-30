using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OurWorld.Agro
{
    /// <summary>All machines of the farm: parking spots, hitching, the real work under the driven machine, loading, selling at the buyer, hired drivers.</summary>
    public sealed class AgroFleet : MonoBehaviour
    {
        public const int MaxVehicles = 8, MaxTools = 15; public readonly List<AgroMachineView> Views = new List<AgroMachineView>();
        public string Fertilizer = "npk"; public string Trouble { get; private set; } = ""; private float _trouble, _tick, _lastNow, _ask; private readonly Dictionary<AgroMachineView, List<Vector3>> _routes = new Dictionary<AgroMachineView, List<Vector3>>(); private readonly HashSet<int> _touched = new HashSet<int>();
        private static bool En => LocalizationService.IsEnglish; private static string T(string tr, string en) => En ? en : tr; private static AgroSave S => AgroManager.S; private static float Now => AgroManager.Now;

        private static readonly Dictionary<string, FieldWork> WorkLookup = new Dictionary<string, FieldWork>(System.StringComparer.OrdinalIgnoreCase)
        {
            { "plow", FieldWork.Plow }, { "cultivate", FieldWork.Cultivate }, { "seed", FieldWork.Seed },
            { "fertilize", FieldWork.Fertilize }, { "spray", FieldWork.Spray }, { "water", FieldWork.Water },
            { "mow", FieldWork.Mow }, { "bale", FieldWork.Bale }, { "harvest", FieldWork.Harvest }, { "weed", FieldWork.Weed }
        };

        public AgroMachineView View(int uid)
        {
            for (int i = 0; i < Views.Count; i++) if (Views[i] != null && Views[i].Data.uid == uid) return Views[i];
            return null;
        }
        /// <summary>The farm vehicle the player sits in, or null.</summary>
        public AgroMachineView Driven
        {
            get
            {
                PlayerModeController m = PlayerModeController.Instance;
                SedanVehicleController c = m != null && m.IsDriving ? m.CurrentVehicle : null;
                if (c == null) return null;
                for (int i = 0; i < Views.Count; i++) if (Views[i] != null && Views[i].Car == c) return Views[i];
                return null;
            }
        }

        /// <summary>Parking places: vehicles look at the track, implements turn their coupling to it so a tractor can back up from there.</summary>
        public static Vector3 Spot(int index, bool vehicle) => vehicle ? new Vector3(171f + index * 3.65f, 0f, -6f) : new Vector3(159.6f + index * 2.75f, -.05f, 4.4f);

        public void Rebuild() { PlayerModeController m = PlayerModeController.Instance; if (Driven != null) m.TryExitVehicle(); foreach (AgroMachineView v in Views) if (v != null) Destroy(v.gameObject); Views.Clear(); _routes.Clear(); }

        public void Remember() { foreach (AgroMachineView v in Views) { if (v == null || v.Auto) continue; Vector3 p = v.transform.position; v.Data.x = p.x; v.Data.z = p.z; v.Data.yaw = v.transform.eulerAngles.y; v.Data.placed = true; } }

        private bool HasMachineView(AgroMachine m)
        {
            for (int i = 0; i < Views.Count; i++) if (Views[i] != null && Views[i].Data == m) return true;
            return false;
        }

        private bool AnyViewNear(Vector3 at, float sqrDist, AgroMachineView ignore = null)
        {
            for (int i = 0; i < Views.Count; i++)
            {
                AgroMachineView v = Views[i];
                if (v != null && v != ignore && (v.transform.position - at).sqrMagnitude < sqrDist) return true;
            }
            return false;
        }

        private void Sync()
        {
            for (int i = Views.Count - 1; i >= 0; i--)
            {
                AgroMachineView v = Views[i];
                if (v == null || !S.machines.Contains(v.Data))
                {
                    if (v != null)
                    {
                        if (v == Driven) PlayerModeController.Instance.TryExitVehicle();
                        v.Puller?.Unhook();
                        v.Unhook();
                        Destroy(v.gameObject);
                    }
                    Views.RemoveAt(i);
                }
            }
            for (int mi = 0; mi < S.machines.Count; mi++)
            {
                AgroMachine m = S.machines[mi];
                if (HasMachineView(m)) continue;
                MachineDef d = AgroCatalog.Machine(m.def); Vector3 at; float yaw = m.yaw;
                // A new machine is delivered to the first free place in the yard.
                if (m.placed) at = new Vector3(m.x, d.Vehicle ? 0f : -.05f, m.z); else { int i = 0; at = Spot(0, d.Vehicle); while (i < 40 && AnyViewNear(at, 4f)) at = Spot(++i, d.Vehicle); yaw = d.Vehicle ? 0f : 180f; }
                AgroMachineView made = AgroMachineView.Create(m, transform, at, yaw); if (made == null) return; Views.Add(made);
            }
            for (int i = 0; i < Views.Count; i++)
            {
                AgroMachineView v = Views[i];
                if (v.Def.Vehicle && v.Tool == null && v.Data.attached != "" && int.TryParse(v.Data.attached, out int id)) { AgroMachineView t = View(id); if (t != null && t.Puller == null) v.Hook(t); else v.Data.attached = ""; }
            }
        }

        public void Board(int uid)
        {
            AgroMachineView v = View(uid); if (v == null) return; if (!v.Def.Vehicle) { AgroPanel.Open(4); return; } if (v.Auto) { AgroManager.Say(T("Şu an bir çalışan kullanıyor", "A worker is using it right now")); return; }
            if (v.Data.wear >= .95f) { AgroManager.Say(T("Arızalı: önce bakım yaptır", "Broken down: service it first")); return; } if (v.Data.fuel < .005f) { AgroManager.Say(T("Yakıtı yok: makineler sekmesinden doldur", "No fuel: fill it from the machines tab")); return; }
            PlayerModeController.Instance.TryEnterVehicle(v.Car);
        }

        // --- Driver's actions ---------------------------------------------------------------------------------------------

        public AgroMachineView InReach(AgroMachineView v)
        {
            if (v == null || v.Def.kind != "tractor") return null;
            AgroMachineView best = null;
            float bestDist = 4f;
            Vector3 hitch = v.Hitch;
            for (int i = 0; i < Views.Count; i++)
            {
                AgroMachineView t = Views[i];
                if (t == null || t.Def.Vehicle || t.Puller != null) continue;
                float d = Flat(t.transform.position - hitch);
                if (d < bestDist) { bestDist = d; best = t; }
            }
            return best;
        }
        private static float Flat(Vector3 d) { d.y = 0f; return d.magnitude; }

        public bool ToggleHitch(out string why)
        {
            why = ""; AgroMachineView v = Driven; if (v == null || v.Def.kind != "tractor") { why = T("Traktörde olmalısın", "You must be in a tractor"); return false; } if (v.Car.SpeedKmh > 3f) { why = T("Önce dur", "Stop first"); return false; }
            if (v.Tool != null) { AgroMachineView off = v.Unhook(); GameFeelAudio.PlayUiClick(); why = off.Def.Name + T(" ayrıldı", " unhooked"); return true; }
            AgroMachineView t = InReach(v); if (t == null) { why = T("Arkanda 4 m içinde ekipman yok: geri yanaş", "No implement within 4 m behind you: back up to one"); return false; } if (t.Def.power > v.Def.power) { why = T(t.Def.nameTr + " için daha güçlü traktör gerekiyor", t.Def.nameEn + " needs a stronger tractor"); return false; } v.Hook(t); GameFeelAudio.PlayUiClick(); why = t.Def.Name + T(" bağlandı", " hooked on"); return true;
        }

        public bool ToggleLower(out string why)
        {
            why = ""; AgroMachineView v = Driven, tool = Worker(v); if (tool == null || tool.Def.work == "haul") { why = T("Çalışacak ekipman bağlı değil", "No working implement attached"); return false; } if (!v.Lowered && tool.Data.wear >= .95f) { why = T(tool.Def.nameTr + " arızalı", tool.Def.nameEn + " is broken"); return false; }
            v.Lowered = !v.Lowered; if (tool != v) tool.Lowered = v.Lowered; _touched.Clear(); GameFeelAudio.PlayUiClick(); return true;
        }

        /// <summary>The part that does the field work: the vehicle itself or what it pulls.</summary>
        public static AgroMachineView Worker(AgroMachineView v) => v == null ? null : v.Def.work != "" ? v : v.Tool;
        /// <summary>What carries the load: hopper of the implement or of the vehicle.</summary>
        public static AgroMachineView Carrier(AgroMachineView v) => v == null ? null : v.Tool != null && v.Tool.Def.hopper > 0f ? v.Tool : v.Def.hopper > 0f ? v : null;

        public bool InYard(Vector3 p) => AgroYard.Loading.Contains(new Vector2(p.x, p.z));
        public static BuyerDef BuyerAt(Vector3 p) => System.Array.Find(AgroCatalog.Config.buyers, b => (b.x != 0f || b.z != 0f) && Flat(p - new Vector3(b.x, 0f, b.z)) < 16f);

        /// <summary>Empties the load: into the stores in the yard, onto a trailer next to it, or over the counter of a buyer.</summary>
        public bool Unload(out string why)
        {
            why = ""; AgroMachineView v = Driven, c = Carrier(v); if (c == null) { why = T("Yük taşıyan bir araç değil", "This carries no load"); return false; } if (v.Car.SpeedKmh > 4f) { why = T("Önce dur", "Stop first"); return false; } AgroMachine m = c.Data; bool water = c.Def.work == "water";
            if (water)
            {
                FarmBuildingDef w = AgroCatalog.Building("water_tank"); bool well = Flat(c.transform.position - AgroYard.Well) < 9f; if (!well && Flat(c.transform.position - new Vector3(w.x, 0f, w.z)) > 13f) { why = T("Su deposuna ya da kuyuya yanaş", "Pull up to the water tank or the well"); return false; } float want = c.Def.hopper - m.amount, got = well ? want : Mathf.Min(want, S.tank); if (got < .5f) { why = want < .5f ? T("Tanker dolu", "The tanker is full") : T("Su deposu boş", "The water tank is empty"); return false; } if (!well) S.tank -= got; m.load = "water"; m.amount += got; why = T($"{got:0} birim su alındı", $"Took {got:0} units of water"); return true;
            }
            if (m.amount < .05f) { why = T("Kasa boş", "The load is empty"); return false; } ItemDef d = AgroCatalog.Item(m.load); BuyerDef b = BuyerAt(v.transform.position);
            if (b != null) { float before = m.amount; if (!AgroSim.SellLoad(S, b, m, Now, out float net, out why)) return false; AgroManager.Instance.Pay(-net); why = T($"{before - m.amount:0} {d.nameTr} satıldı: {net:0} ₺", $"Sold {before - m.amount:0} {d.nameEn}: {net:0} ₺"); return true; }
            if (InYard(v.transform.position)) { float got = AgroSim.Add(S, m.load, m.amount, m.quality, Now); if (got < .01f) { why = T("Depoda yer yok: daha büyük depo kur ya da sat", "No storage room: build more or sell"); return false; } m.amount -= got; if (m.amount < .01f) { m.amount = 0f; m.load = ""; } why = T($"{got:0} {d.nameTr} depoya boşaltıldı", $"{got:0} {d.nameEn} put in store"); return true; }
            AgroMachineView t = Views.Where(x => x != null && x != c && x.Def.look == "trailer" && (x.Data.amount < .01f || x.Data.load == m.load) && Flat(x.transform.position - v.transform.position) < 9f && x.Data.amount < x.Def.hopper - .5f).FirstOrDefault();
            if (t == null) { why = T("Çiftlik avlusunda, bir römorkun yanında ya da alıcıda boşalt", "Unload in the yard, next to a trailer or at a buyer"); return false; } { float move = Mathf.Min(m.amount, t.Def.hopper - t.Data.amount); t.Data.quality = (t.Data.quality * t.Data.amount + m.quality * move) / (t.Data.amount + move); t.Data.load = m.load; t.Data.amount += move; m.amount -= move; if (m.amount < .01f) { m.amount = 0f; m.load = ""; } why = T("Römorka aktarıldı", "Moved to the trailer"); return true; }
        }

        /// <summary>Takes goods from the store onto a pickup or trailer standing in the yard.</summary>
        public bool LoadUp(AgroMachineView c, string item, float amount, out string why)
        {
            why = ""; if (c == null || c.Def.look != "trailer" && c.Def.look != "pickup") { why = T("Avluda bir römork ya da kamyonet gerekiyor", "You need a trailer or pickup in the yard"); return false; } AgroMachine m = c.Data; if (!InYard(c.transform.position)) { why = T("Araç avluda değil", "It is not in the yard"); return false; } if (m.amount > .01f && m.load != item) { why = T("Kasada başka ürün var", "Something else is loaded"); return false; }
            AgroStack s = S.store.Find(x => x.item == item); amount = Mathf.Min(amount, Mathf.Min(s?.amount ?? 0f, c.Def.hopper - m.amount)); if (amount < .05f) { why = T("Kasa dolu", "It is full"); return false; } m.quality = (m.quality * m.amount + s.quality * Mathf.Lerp(.6f, 1f, s.fresh) * amount) / (m.amount + amount); m.load = item; m.amount += amount; AgroSim.Take(S, item, amount); return true;
        }

        public void CycleSeed(AgroField f)
        {
            if (f == null) return; List<string> own = S.store.Where(x => x.item.StartsWith("seed_") && x.amount > .05f).Select(x => x.item.Substring(5)).ToList(); if (own.Count == 0) { AgroManager.Say(T("Tohum yok: pazardan al", "No seed: buy some in the store tab")); return; } int i = own.IndexOf(f.plan); f.plan = own[(i + 1) % own.Count];
        }
        public void CycleFertilizer() { string[] all = { "npk", "urea", "phosphate", "potash", "organic", "manure", "compost" }; int i = System.Array.IndexOf(all, Fertilizer); for (int k = 1; k <= all.Length; k++) { string n = all[(i + k) % all.Length]; if (AgroSim.Have(S, n) > .05f) { Fertilizer = n; return; } } AgroManager.Say(T("Gübre yok: pazardan al", "No fertilizer: buy some in the store tab")); }

        // --- Work ---------------------------------------------------------------------------------------------------------

        private void Update()
        {
            AgroSave s = S; if (s == null || !s.started) return; if ((_tick -= Time.deltaTime) <= 0f) { _tick = .6f; Sync(); Operators(); } DriveOperators(Time.deltaTime);
            float hours = Mathf.Clamp(Now - _lastNow, 0f, .1f); _lastNow = Now; AgroMachineView v = Driven; if (v == null) return; Keys();
            AgroMachineView tool = Worker(v); bool work = v.Lowered && tool != null && tool.IsWorking; AgroMachine m = v.Data; float effort = v.Car.SpeedKmh < 1f ? .3f : work ? 1.7f : 1f; m.fuel = Mathf.Max(0f, m.fuel - hours * v.Def.fuelPerHour / Mathf.Max(10f, v.Def.tank) * effort); m.wear = Mathf.Min(1f, m.wear + hours * .008f * effort); v.Car.SetFuel(m.fuel); v.Car.SpeedCapKmh = v.Def.speed * (v.Lowered ? .45f : v.Tool != null && v.Tool.Towed ? .8f : 1f) * (m.wear > .7f ? .6f : 1f);
            if (m.wear >= 1f || m.fuel <= 0f) Say(m.fuel <= 0f ? T("Yakıt bitti", "Out of fuel") : T("Makine arızalandı: bakım gerekiyor", "The machine broke down: service it"));
        }

        private void Keys() { Keyboard k = Keyboard.current; if (k == null || PlayerModeController.Instance.IsModalLocked) return; string why = ""; if (k.pKey.wasPressedThisFrame) ToggleHitch(out why); else if (k.kKey.wasPressedThisFrame) ToggleLower(out why); else if (k.uKey.wasPressedThisFrame) Unload(out why); if (why != "") AgroManager.Say(why); }

        private void Say(string s) { if (s == Trouble && Time.time < _trouble) return; Trouble = s; _trouble = Time.time + 4f; AgroManager.Say(s); }

        private void FixedUpdate()
        {
            AgroMachineView v = Driven; if (v == null || !v.Lowered || S == null) return; AgroMachineView tool = Worker(v); if (tool == null || tool.LiftNow < .8f || Mathf.Abs(v.Car.ForwardSpeedMs) < .25f || v.Data.fuel <= 0f) return;
            float back = tool == v ? v.Def.kind == "combine" ? 3.9f : -2.8f : tool.Towed ? tool.Def.look == "tanker" ? -4.6f : -1.4f : -1.2f, w = tool.Def.width; int n = Mathf.Max(2, Mathf.CeilToInt(w)); Transform t = tool.transform;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = t.TransformPoint(new Vector3((i / (n - 1f) - .5f) * (w - .3f), 0f, back));
                AgroFieldView f = AgroManager.Instance.FieldAt(p);
                if (f == null)
                {
                    List<AgroFieldView> fields = AgroManager.Instance.Fields;
                    bool onUnowned = false;
                    for (int fi = 0; fi < fields.Count; fi++) if (fields[fi].CellAt(p) >= 0) { onUnowned = true; break; }
                    if (onUnowned) Say(T("Bu tarla senin değil: levhadan kirala ya da satın al", "This field is not yours: rent or buy it at the sign"));
                    continue;
                }
                int cell = f.CellAt(p);
                if (cell >= 0) WorkCell(v, tool, f, cell);
            }
        }

        private void WorkCell(AgroMachineView v, AgroMachineView tool, AgroFieldView f, int cell)
        {
            if (string.IsNullOrEmpty(tool.Def.work) || !WorkLookup.TryGetValue(tool.Def.work, out FieldWork job)) return; int key = cell + f.Def.id.GetHashCode() * 397; bool once = job == FieldWork.Fertilize || job == FieldWork.Water || job == FieldWork.Spray; if (once && _touched.Contains(key)) { tool.Working(); return; } AgroMachine m = tool.Data; CropDef c = AgroCatalog.Crop(f.Data.crop); string material = job == FieldWork.Seed ? string.IsNullOrEmpty(f.Data.crop) ? f.Data.plan : f.Data.crop : job == FieldWork.Fertilize ? Fertilizer : "pesticide";
            if (job == FieldWork.Harvest)
            {
                if (c == null || f.Data.Soil[cell] != AgroSim.Planted) return; string need = v.Def.kind == "combine" ? "combine" : "harvester"; if (c.harvest != need) { Say(c.harvest == "hand" ? T(c.nameTr + " elle toplanır", c.nameEn + " is picked by hand") : c.harvest == "mow" ? T("Ot biçilir ve balyalanır", "Hay is mown and baled") : c.harvest == "combine" ? T("Bunun için biçerdöver gerekiyor", "This needs the combine") : T("Bunun için kök hasat makinesi gerekiyor", "This needs the root harvester")); return; }
                if (f.Data.Grow[cell] < 246) { if (Time.time > _ask) { _ask = Time.time + 4f; Say(T("Ürün henüz olgun değil", "The crop is not ripe yet")); } return; }
            }
            if (job == FieldWork.Harvest || job == FieldWork.Bale) { if (c == null) return; if (m.amount > .01f && m.load != c.item) { Say(T("Depoda başka ürün var: önce boşalt", "The hopper holds something else: unload first")); return; } if (m.amount >= m_Hopper(tool) - .01f) { Say(T("Depo doldu: avluda ya da römorka boşalt", "The hopper is full: unload in the yard or on a trailer")); return; } }
            if (job == FieldWork.Water) { if (m.amount < .06f) { Say(T("Tanker boş: su deposundan doldur", "The tanker is empty: fill it at the water tank")); return; } if (!AgroSim.Work(S, f.Data, cell, job, "", 1f, out _, out _, out _)) return; m.amount -= 12f / f.Data.Soil.Length; _touched.Add(key); tool.Working(); return; }
            if (!AgroManager.Instance.Work(f, cell, job, material, out string item, out float amount, out float quality, out string why)) { if (why != "") Say(why); return; }
            if (once) _touched.Add(key); tool.Working(); m.wear = Mathf.Min(1f, m.wear + .00022f); if (item != null) { m.quality = (m.quality * m.amount + quality * amount) / (m.amount + amount); m.load = item; m.amount = Mathf.Min(m_Hopper(tool), m.amount + amount); }
            if (m.wear >= .95f) { v.Lowered = tool.Lowered = false; Say(T(tool.Def.nameTr + " arızalandı: bakım gerekiyor", tool.Def.nameEn + " broke: service it")); }
        }
        private static float m_Hopper(AgroMachineView t) => t.Def.hopper;

        // --- Hired drivers ------------------------------------------------------------------------------------------------

        /// <summary>The staff's work is computed by the farm clock; here their machines are seen doing it.</summary>
        private void Operators()
        {
            AgroMachineView driven = Driven;
            List<AgroWorker> workers = S.workers;
            List<AgroFieldView> fields = AgroManager.Instance.Fields;
            for (int vi = 0; vi < Views.Count; vi++)
            {
                AgroMachineView v = Views[vi];
                if (!v.Def.Vehicle || v == driven) continue;
                AgroWorker w = null;
                for (int wi = 0; wi < workers.Count; wi++)
                {
                    AgroWorker cand = workers[wi];
                    if (cand.Mover == v.Data.uid && Now - cand.At < 1.6f && cand.Field != null) { w = cand; break; }
                }
                bool route = _routes.ContainsKey(v);
                if (w != null && !v.Auto)
                {
                    AgroFieldView f = null;
                    for (int fi = 0; fi < fields.Count; fi++) if (fields[fi].Def.id == w.Field) { f = fields[fi]; break; }
                    if (f == null) continue;
                    AgroMachineView t = View(w.Tool);
                    if (v.Tool != t) { v.Unhook(); if (t != null) { if (t.Puller != null) { if (t.Puller == driven || t.Puller.Auto) continue; t.Puller.Unhook(); } v.Hook(t); } }
                    v.SetAuto(true); _routes[v] = Lanes(v.transform.position, f, Mathf.Max(2f, Worker(v)?.Def.width ?? 2f));
                }
                else if (w == null && v.Auto && route && _routes[v].Count > 3)
                {
                    v.Lowered = false; if (v.Tool != null) v.Tool.Lowered = false;
                    int i = 0; Vector3 home = Spot(0, true);
                    while (i < 8 && AnyViewNearFlat(home, 2.5f * 2.5f, v)) home = Spot(++i, true);
                    Vector3 p = v.transform.position; _routes[v] = ToTrack(p); _routes[v].Add(new Vector3(home.x + 6f, 0f, 0f)); _routes[v].Add(new Vector3(home.x, 0f, -2f)); v.Data.x = home.x; v.Data.z = -2f; v.Data.yaw = 270f; v.Data.placed = true;
                }
            }
        }

        private bool AnyViewNearFlat(Vector3 home, float sqrDist, AgroMachineView ignore)
        {
            for (int i = 0; i < Views.Count; i++)
            {
                AgroMachineView x = Views[i];
                if (x == null || x == ignore) continue;
                Vector3 d = x.transform.position - home; d.y = 0f;
                if (d.sqrMagnitude < sqrDist) return true;
            }
            return false;
        }

        /// <summary>From anywhere on the farm to the track; the far fields are left over the lane between the field columns.</summary>
        private static List<Vector3> ToTrack(Vector3 p) => p.z > 31f ? new List<Vector3> { new Vector3(AgroYard.FieldLane, 0f, p.z), new Vector3(AgroYard.FieldLane, 0f, 0f) } : new List<Vector3> { new Vector3(p.x, 0f, 0f) };

        private static List<Vector3> Lanes(Vector3 from, AgroFieldView f, float width)
        {
            List<Vector3> r = ToTrack(from); Vector3 c = f.transform.position; Vector2 h = f.Size * .5f - Vector2.one * 1.2f; if (c.z > 35f) { r.Add(new Vector3(AgroYard.FieldLane, 0f, 0f)); r.Add(new Vector3(AgroYard.FieldLane, 0f, c.z - f.Size.y * .5f - 1.2f)); } else r.Add(new Vector3(c.x - h.x, 0f, 0f)); int n = Mathf.Max(2, Mathf.CeilToInt(h.x * 2f / width)); bool up = c.z > 3f; for (int i = 0; i < n; i++) { float x = c.x - h.x + (i + .5f) * h.x * 2f / n; r.Add(new Vector3(x, 0f, c.z + (up ? -h.y : h.y))); r.Add(new Vector3(x, 0f, c.z + (up ? h.y : -h.y))); up = !up; } return r;
        }

        private void DriveOperators(float dt)
        {
            PlayerModeController m = PlayerModeController.Instance;
            for (int i = 0; i < Views.Count; i++)
            {
                AgroMachineView v = Views[i];
                if (!v.Auto || !_routes.TryGetValue(v, out List<Vector3> r)) continue; if (r.Count == 0) { v.SetAuto(false); _routes.Remove(v); Vector3 q = v.transform.position; v.Car.TeleportAndReset(new Vector3(q.x, .25f, q.z), v.transform.rotation); continue; }
                Vector3 p = v.transform.position, d = r[0] - p; d.y = 0f; if (d.sqrMagnitude < 1.6f * 1.6f) { r.RemoveAt(0); continue; } AgroFieldView on = AgroManager.Instance.FieldAt(p); bool work = on != null && r.Count > 1; v.Lowered = work; if (v.Tool != null) v.Tool.Lowered = work; if (work) Worker(v)?.Working();
                Quaternion want = Quaternion.LookRotation(d); v.transform.rotation = Quaternion.RotateTowards(v.transform.rotation, want, 70f * dt); float align = Mathf.Clamp01(1f - Quaternion.Angle(v.transform.rotation, want) / 70f); Vector3 step = Vector3.Lerp(d.normalized, v.transform.forward, .75f) * ((work ? 2.4f : 5f) * Mathf.Lerp(.35f, 1f, align) * dt); if (m != null && Flat(m.ActiveWorldPosition - (p + v.transform.forward * 3.5f)) < 2.6f) continue; p += step; p.y = .02f; v.transform.position = p;
            }
        }
    }
}
