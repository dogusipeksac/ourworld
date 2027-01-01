using System;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Parking
{
    /// <summary>Paints the bays, signs and kerbs of every lot, and fills the lot near the player with parked cars and walkers.</summary>
    public sealed class ParkingWorld : MonoBehaviour
    {
        public readonly List<ParkingBay> Bays = new List<ParkingBay>();
        public ParkingLotDef Live { get; private set; }
        public SimulationHostNpc AcademyInstructor { get; private set; }
        private readonly List<(GameObject go, ParkingBay bay)> _cars = new List<(GameObject, ParkingBay)>();
        private readonly List<ParkingWalker> _walkers = new List<ParkingWalker>();
        private GameObject _proto; private readonly Dictionary<Color, Material> _paint = new Dictionary<Color, Material>();
        private Material _paintBase;
        private readonly Dictionary<string, Transform> _roots = new Dictionary<string, Transform>();
        private static readonly Color[] Paints = { new Color(.75f, .76f, .78f), new Color(.12f, .13f, .15f), new Color(.86f, .86f, .84f), new Color(.45f, .1f, .1f), new Color(.12f, .22f, .42f), new Color(.33f, .35f, .37f), new Color(.2f, .32f, .25f), new Color(.62f, .55f, .42f) };
        private static bool En => LocalizationService.IsEnglish;

        public void Build()
        {
            foreach (ParkingLotDef lot in ParkingCatalog.Config.lots)
            {
                for (int r = 0; r < lot.rows.Length; r++)
                {
                    BayRow row = lot.rows[r];
                    for (int i = 0; i < row.count; i++)
                    {
                        float lift = row.slope > 0f ? Mathf.Tan(row.slope * Mathf.Deg2Rad) * (row.length * .5f + .8f) : 0f;
                        Bays.Add(new ParkingBay { Lot = lot, Row = r, Index = i, Kind = row.Kind, Centre = lot.World(row.x + row.dx * i, row.z + row.dz * i, row.y + lift), Yaw = lot.yaw + row.yaw, Width = row.width, Length = row.length, Slope = row.slope, Disabled = row.disabled.Contains(i), Reserved = row.reserved.Contains(i) });
                    }
                }
                Transform root = SimKit.Group("ParkingLot_" + lot.id, transform, lot.Origin, lot.yaw);
                _roots[lot.id] = root;
                Paint(lot, root);
                if (!lot.existing) WorldPlacementValidator.AuditBuilt("ParkingLot_" + lot.id, root);
            }
            Clear(); Invoke(nameof(Clear), 6f);
            PlayerModeController.Instance?.RefreshInteractablesCache();
        }

        private void Clear()
        {
            foreach (ParkingLotDef lot in ParkingCatalog.Config.lots) if (!lot.existing) SimKit.ClearPlants(new Bounds(lot.Origin, new Vector3(lot.w + 3f, 20f, (lot.street ? 7f : lot.l) + 3f)));
        }

        // --- Paint and furniture ------------------------------------------------------------------------------------------

        private sealed class Quads
        {
            public readonly List<Vector3> V = new List<Vector3>(); public readonly List<int> T = new List<int>();
            public void Add(Vector3 at, Quaternion q, float w, float l) { int n = V.Count; foreach ((float x, float z) in new[] { (-w, -l), (-w, l), (w, l), (w, -l) }) V.Add(at + q * new Vector3(x * .5f, 0f, z * .5f)); T.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 }); }
            public void Arrow(Vector3 at, Quaternion q) { Add(at - q * Vector3.forward * .45f, q, .16f, 1.3f); int n = V.Count; V.Add(at + q * new Vector3(-.4f, 0f, .15f)); V.Add(at + q * new Vector3(0f, 0f, 1f)); V.Add(at + q * new Vector3(.4f, 0f, .15f)); T.AddRange(new[] { n, n + 1, n + 2 }); }
        }

        private static void Commit(Quads q, Transform root, string name, Color c)
        {
            if (q.V.Count == 0) return;
            var go = new GameObject(name); go.transform.SetParent(root, false);
            var m = new Mesh { name = name }; m.SetVertices(q.V); m.SetTriangles(q.T, 0); m.RecalculateNormals(); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = SimKit.Mat(c, .15f); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Paint(ParkingLotDef lot, Transform root)
        {
            Material asphalt = SimKit.Mat(new Color(.17f, .175f, .19f), .12f), kerb = SimKit.Mat(new Color(.62f, .62f, .6f), .15f), steel = SimKit.Mat(new Color(.3f, .33f, .37f), .5f, .5f), yellow = SimKit.Mat(new Color(.95f, .74f, .12f), .3f), blue = SimKit.Mat(new Color(.08f, .3f, .68f), .4f), wall = SimKit.Mat(new Color(.8f, .76f, .68f), .15f);
            float top = -.02f + lot.lift;
            if (!lot.existing && !lot.street)
            {
                SimKit.Box("Asphalt", root, new Vector3(0f, top - .03f, 0f), new Vector3(lot.w, .06f, lot.l), asphalt);
                SimKit.Box("GateApron", root, new Vector3(0f, top - .035f, -lot.l * .5f - 1.4f), new Vector3(9f, .06f, 3.2f), asphalt);
            }
            var white = new Quads(); var gold = new Quads(); var bluePaint = new Quads();
            Quaternion inv = Quaternion.Inverse(root.rotation);
            foreach (ParkingBay b in Bays.Where(x => x.Lot == lot))
            {
                Vector3 c = inv * (b.Centre - lot.Origin); c.y += top + .014f; Quaternion q = inv * b.Rotation;
                if (!lot.existing)
                {
                    if (b.Slope > 0f) Ramp(root, b, c, q, asphalt);
                    Quads line = b.Reserved ? gold : white;
                    foreach (float s in new[] { -1f, 1f }) line.Add(c + q * new Vector3(s * b.Width * .5f, 0f, 0f), q, .1f, b.Length);
                    if (b.Kind == BayKind.Parallel) foreach (float s in new[] { -1f, 1f }) line.Add(c + q * new Vector3(0f, 0f, s * b.Length * .5f), q, b.Width, .1f);
                    else
                    {
                        line.Add(c + q * new Vector3(0f, 0f, b.Length * .5f), q, b.Width, .1f);
                        { WorldKit.Place("Prop_WheelStop", root, c + q * new Vector3(0f, 0f, b.Length * .5f - .42f), q); WorldKit.Solid("WheelStop", root, c + q * new Vector3(0f, .05f, b.Length * .5f - .42f), new Vector3(1.6f, .1f, .16f)).transform.localRotation = q; }
                    }
                    var num = SimKit.Sign(b.Label, root, c + q * new Vector3(0f, .008f, -b.Length * .5f + .45f), 0f, .055f, new Color(.9f, .9f, .9f)); num.transform.localRotation = q * Quaternion.Euler(90f, 0f, 0f);
                }
                if (b.Disabled) { bluePaint.Add(c + Vector3.up * (lot.existing ? .06f : .004f), q, b.Width - .3f, 2f); TextMesh t = SimKit.Sign("ENGELLİ\n P ", root, c + Vector3.up * (lot.existing ? .07f : .012f), 0f, .05f, Color.white); t.transform.localRotation = q * Quaternion.Euler(90f, 0f, 0f); }
                if (b.Reserved) { TextMesh t = SimKit.Sign(lot.id == "homes" ? "KİRALIK" : "MÜDÜR", root, c + Vector3.up * .012f, 0f, .05f, new Color(1f, .82f, .25f)); t.transform.localRotation = q * Quaternion.Euler(90f, 0f, 0f); }
            }
            foreach (LotLane l in lot.oneWay) for (float t = -.35f; t <= .36f; t += .35f) { Quaternion q = Quaternion.Euler(0f, l.yaw, 0f); white.Arrow(new Vector3(l.x, top + .014f, l.z) + q * Vector3.forward * (t * Mathf.Max(l.w, l.l)), q); }
            foreach (LotLane l in lot.keepClear) for (float x = -l.w * .5f + .5f; x < l.w * .5f; x += 1f) gold.Add(new Vector3(l.x + x, top + .013f, l.z), Quaternion.Euler(0f, 35f, 0f), .14f, l.l);
            Commit(white, root, "WhiteLines", new Color(.9f, .9f, .9f)); Commit(gold, root, "YellowLines", new Color(.95f, .72f, .12f)); Commit(bluePaint, root, "BluePaint", new Color(.1f, .32f, .72f));
            if (lot.street)
            {
                float z = lot.rows[0].z + lot.rows[0].width * .5f + .14f;
                SimKit.Box("Kerb", root, new Vector3(0f, .03f, z + .09f), new Vector3(lot.w, .16f, .18f), kerb, true);
            }
            else if (!lot.existing)
                foreach (float s in new[] { -1f, 1f }) SimKit.Box("Kerb", root, new Vector3(s * (lot.w * .5f - .1f), .02f, 0f), new Vector3(.2f, .14f, lot.l), kerb, true);

            // Pay sign with the prompt.
            float baseY = lot.existing && lot.y < -1f ? 0f : 0f;
            Transform sign = SimKit.Group("PaySign", root, new Vector3(lot.promptX, baseY, lot.promptZ), lot.street ? 0f : lot.promptX >= 0f ? 90f : -90f);
            WorldKit.Place("Prop_ParkSign", sign, Vector3.zero); WorldKit.Solid("Pole", sign, new Vector3(0f, 1.15f, -.08f), new Vector3(.34f, 2.3f, .3f));
            string fee = lot.feePerHour > 0f ? $"{lot.feePerHour:0} ₺/{(En ? "h" : "saat")}" : En ? "FREE" : "ÜCRETSİZ";
            foreach (float yaw in new[] { 0f, 180f }) { float d = yaw == 0f ? -.035f : .035f; SimKit.Sign("P", sign, new Vector3(0f, 2.68f, d), yaw, .1f, Color.white); SimKit.Sign(lot.Name.Length > 22 ? lot.Name.Replace(" oto", "\noto").Replace(" yol", "\nyol").Replace(" car", "\ncar").Replace(" street", "\nstreet") : lot.Name, sign, new Vector3(0f, 2.26f, d), yaw, .02f, Color.white); SimKit.Sign(fee, sign, new Vector3(0f, 2.03f, d), yaw, .032f, new Color(1f, .86f, .35f)); }
            // In front of the meter: at the pole itself the pole hid it from everyone further than half a metre.
            if (lot.id == "academy")
            {
                InteractableTrigger academyTrig = SimKit.Prompt("parking_" + lot.id, sign, new Vector3(0f, .1f, -.7f), 2.8f,
                    "💬 Haluk Hoca ile konuş · Park Sınavları",
                    "💬 Talk to Instructor Haluk · Parking Tests");
                academyTrig.Configure(InteractableKind.TownCitizen, "parking_" + lot.id, "ui.btn.talk", 2.8f);
            }
            else
            {
                SimKit.Prompt("parking_" + lot.id, sign, new Vector3(0f, .1f, -.7f), 2.4f, "Otopark: " + lot.nameTr, "Parking: " + lot.nameEn);
            }
            if (!lot.existing && !lot.street) for (int i = 0; i < (lot.dark ? 1 : 2); i++) { Vector3 at = new Vector3((i - (lot.dark ? 0f : .5f)) * lot.w * .55f, 0f, lot.l * .5f - (lot.id == "hotel" ? .9f : .2f)); Transform lp = SimKit.Group("LotLamp", root, at); WorldKit.Place("Prop_LotLamp", lp, Vector3.zero); WorldKit.Solid("LampPole", lp, Vector3.up * 2.4f, new Vector3(.16f, 4.8f, .16f)); SimKit.NightLamp(lp, new Vector3(0f, 4.6f, -.5f), 18f, lot.dark ? 8f : 22f); }
            Dress(lot, root, wall, steel, yellow, blue);
        }

        private static void Ramp(Transform root, ParkingBay b, Vector3 c, Quaternion q, Material m)
        {
            float len = b.Length + 3.4f;
            SimKit.Box("Ramp", root, c + q * new Vector3(0f, -.11f, .2f), new Vector3(b.Width + 1.4f, .2f, len), m, true, q);
        }

        private void Dress(ParkingLotDef lot, Transform root, Material wall, Material steel, Material yellow, Material blue)
        {
            switch (lot.id)
            {
                case "academy":
                    foreach (Vector3 p in new[] { new Vector3(-17.4f, 0f, 1.6f), new Vector3(3f, 0f, -7.6f), new Vector3(3f, 0f, -5f), new Vector3(.75f, 0f, 7.4f) }) {
                        // Light and loose, so a car that touches one pushes it over instead of stopping dead.
                        Transform cone = SimKit.Group("Cone", root, p); WorldKit.Place("Prop_Cone", cone, Vector3.zero);
                        var box = cone.gameObject.AddComponent<BoxCollider>(); box.center = Vector3.up * .3f; box.size = new Vector3(.3f, .6f, .3f); var rb = cone.gameObject.AddComponent<Rigidbody>(); rb.mass = 1.5f; rb.centerOfMass = Vector3.up * .08f; rb.Sleep(); Cones.Add((cone, cone.position));
                    }
                    Transform hut = SimKit.Group("Booth", root, new Vector3(-19.6f, 0f, 5f)); WorldKit.Place("Bld_Booth", hut, Vector3.zero); WorldKit.Solid("Hut", hut, new Vector3(0f, 1.2f, 0f), new Vector3(2.2f, 2.4f, 2.6f));
                    AcademyInstructor = SimulationHostNpc.Spawn(
                        root,
                        "ParkingAcademyInstructor_Haluk",
                        new Vector3(-17.85f, 0f, 0.95f),
                        125f,
                        "Haluk Hoca",
                        CharacterArchetype.ElderMale,
                        new Color(0.14f, 0.36f, 0.64f),
                        new Color(0.16f, 0.18f, 0.22f),
                        paletteSeed: 4,
                        ambientGreetingTr: "Selam Deniz! Direksiyon ve park sınavına girmek istersen yanıma gel!",
                        ambientGreetingEn: "Hello Deniz! Come over if you'd like to take a parking test!");
                    break;
                case "hotel":
                    Transform h = SimKit.Group("Hotel", root, new Vector3(0f, 0f, 10.4f));
                    WorldKit.Place("Bld_Hotel", h, Vector3.zero, 180f);
                    WorldKit.Solid("HotelBody", h, new Vector3(0f, 5.2f, 0f), new Vector3(20f, 10.4f, 5f));
                    foreach (float x in new[] { -3.2f, 3.2f }) WorldKit.Solid("CanopyPost", h, new Vector3(x, 1.5f, -6.8f), new Vector3(.2f, 3f, .2f));
                    SimKit.Sign(En ? "LAKE BOUTIQUE HOTEL" : "GÖL BUTİK OTEL", h, new Vector3(0f, 3.75f, -2.62f), 0f, .1f, new Color(.25f, .16f, .08f)); SimKit.NightLamp(h, new Vector3(0f, 2.7f, -5f), 10f, 12f);
                    break;
                case "airport":
                    Transform s = SimKit.Group("ShuttleStop", root, new Vector3(14.5f, 0f, 13f)); WorldKit.Place("Prop_BusShelter", s, Vector3.zero, 180f); WorldKit.Solid("ShelterBack", s, new Vector3(0f, 1.3f, .82f), new Vector3(5f, 2.4f, .08f));
                    SimKit.Sign(En ? "AIRPORT SHUTTLE · PARK & RIDE" : "HAVALİMANI SERVİSİ · PARK ET DEVAM ET", s, new Vector3(0f, 2.49f, -.985f), 0f, .02f, Color.white);
                    break;
                case "office":
                    SimKit.Sign(En ? "ONE WAY" : "TEK YÖN", root, new Vector3(0f, 1.9f, 7.9f), 0f, .07f, Color.white); SimKit.Box("OneWayBoard", root, new Vector3(0f, 1.9f, 7.95f), new Vector3(2.4f, .6f, .05f), blue);
                    break;
                case "beach":
                    foreach (float z in new[] { -6.4f, -1.4f, 3.6f }) { Transform u = SimKit.Group("Umbrella", root, new Vector3(z, 0f, -7.6f), z * 9f); WorldKit.Place("Prop_Umbrella", u, Vector3.zero, 0f, WorldKit.Accent(z > 0f ? 3 : 5)); WorldKit.Solid("Pole", u, new Vector3(0f, 1.1f, 0f), new Vector3(.1f, 2.2f, .1f)); }
                    break;
            }
        }

        // --- Parked cars --------------------------------------------------------------------------------------------------

        private static readonly List<(Transform cone, Vector3 at)> Cones = new List<(Transform, Vector3)>();
        private static void ResetCones() { foreach ((Transform cone, Vector3 at) in Cones) if (cone != null) { var rb = cone.GetComponent<Rigidbody>(); rb.linearVelocity = rb.angularVelocity = Vector3.zero; cone.SetPositionAndRotation(at, Quaternion.identity); rb.Sleep(); } }

        /// <summary>One merged copy of the town car, so a full lot stays cheap to draw.</summary>
        private GameObject Proto()
        {
            if (_proto != null) return _proto;
            GameObject src = ServiceTools.CreateCustomerCar(transform);
            if (src == null) return null;
            src.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            // Keep each distance tier separate when batching the parked fleet.
            var model = new GameObject("ParkedCarModel");
            model.transform.SetParent(transform, false);
            var group = model.AddComponent<LODGroup>();
            var levels = src.GetComponent<LODGroup>().GetLODs();
            for (int level = 0; level < levels.Length; level++)
            {
                var parts = new Dictionary<Material, List<CombineInstance>>();
                foreach (Renderer r in levels[level].renderers)
                {
                    var m = r.sharedMaterial;
                    if (OurWorld.Automotive.VehicleLookApplier.IsPaint(r, m)) _paintBase = m;
                    if (!parts.TryGetValue(m, out var batch)) parts.Add(m, batch = new List<CombineInstance>());
                    batch.Add(new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh,
                        transform = src.transform.worldToLocalMatrix * r.localToWorldMatrix });
                }
                var renderers = new List<Renderer>();
                foreach (var pair in parts)
                {
                    var child = new GameObject(pair.Key.name);
                    child.transform.SetParent(model.transform, false);
                    var mesh = new Mesh { name = "ParkedCar", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    mesh.CombineMeshes(pair.Value.ToArray());
                    child.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = child.AddComponent<MeshRenderer>();
                    r.sharedMaterial = pair.Key;
                    if (level == 2) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderers.Add(r);
                }
                levels[level] = new LOD(levels[level].screenRelativeTransitionHeight, renderers.ToArray());
            }
            group.SetLODs(levels);
            group.RecalculateBounds();
            src.SetActive(false);
            Destroy(src);
            src = model;
            BoxCollider box = src.AddComponent<BoxCollider>(); box.center = new Vector3(0f, .75f, 0f); box.size = new Vector3(1.91f, 1.2f, 4.83f);
            src.name = "ParkedCar"; src.SetActive(false);
            return _proto = src;
        }

        private void Spawn(ParkingBay b, float slideX, float slideZ, float twist)
        {
            GameObject proto = Proto(); if (proto == null) return;
            Quaternion q = b.Rotation; Vector3 at = b.Centre + q * new Vector3(slideX, -.05f, slideZ);
            bool flip = b.Kind != BayKind.Parallel && (b.Index * 7 + b.Row) % 3 == 0;
            q *= Quaternion.Euler(0f, twist + (flip ? 180f : 0f), 0f);
            foreach (Collider c in Physics.OverlapBox(at + Vector3.up * .8f, new Vector3(.9f, .4f, 2.2f), q, ~0, QueryTriggerInteraction.Ignore)) if (c.GetComponentInParent<SedanVehicleController>() != null) return;
            GameObject go = Instantiate(proto, at, q, transform); go.name = "ParkedCar_" + b.Label; go.SetActive(true);
            if (_paintBase != null)
            {
                Color paint = Paints[Mathf.Abs(b.Index * 5 + b.Row * 3 + b.Lot.id.Length) % Paints.Length];
                if (!_paint.TryGetValue(paint, out Material m)) { m = new Material(_paintBase); m.SetColor("_BaseColor", paint); _paint[paint] = m; }
                foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>())
                    if (r.sharedMaterial == _paintBase) r.sharedMaterial = m;
            }
            b.Occupied = true; _cars.Add((go, b));
        }

        /// <summary>Fills a lot. With a challenge the target stays empty and both neighbours are there, moved closer for a tight gap.</summary>
        public void Populate(ParkingLotDef lot, ParkingChallengeDef ch = null)
        {
            foreach ((GameObject go, ParkingBay bay) in _cars) { if (go != null) { go.SetActive(false); Destroy(go); } bay.Occupied = false; }
            _cars.Clear(); foreach (ParkingWalker w in _walkers) if (w != null) Destroy(w.gameObject); _walkers.Clear();
            Live = lot; ResetCones(); if (lot == null) return;
            int seed = Mathf.FloorToInt(OurWorld.Automotive.PartsStore.Now / 4f);
            foreach (ParkingBay b in Bays.Where(x => x.Lot == lot))
            {
                BayRow row = lot.rows[b.Row]; bool target = ch != null && ch.row == b.Row && ch.bay == b.Index;
                if (target || b.Slope > 0f) continue;
                int side = ch != null && ch.row == b.Row ? b.Index - ch.bay : 0; bool next = ch != null && ch.neighbours && Mathf.Abs(side) == 1;
                if (!next && (row.empty.Contains(b.Index) || b.Reserved || b.Disabled && b.Index % 2 == 1)) continue;
                float roll = Mathf.Repeat(Mathf.Sin((b.Index * 12.98f + b.Row * 78.23f + seed * 3.7f + lot.id.Length * 5.1f)) * 437.58f, 1f);
                if (!next && roll > lot.fill || _cars.Count >= 22) continue;
                // Free length around the target: neighbours of a parallel gap slide away (+) or closer (-).
                Vector2 slide = Vector2.zero;
                if (next)
                {
                    Vector3 away = Quaternion.Inverse(b.Rotation) * (b.Centre - Bays.Find(x => x.Lot == lot && x.Row == ch.row && x.Index == ch.bay).Centre);
                    if (b.Kind == BayKind.Parallel) slide.y = Mathf.Sign(away.z) * ch.tight * .5f; else slide.x = Mathf.Sign(away.x) * ch.tight * .5f;
                }
                Spawn(b, slide.x + (roll - .3f) * .12f * (next ? 0f : 1f), slide.y, (roll - .3f) * 3f * (next ? 0f : 1f));
            }
            if (!lot.crowd) return;
            for (int i = 0; i < 3; i++)
            {
                float x = Mathf.Lerp(-.32f, .32f, i / 2f) * lot.w, depth = lot.street ? 1.2f : lot.existing ? 0f : 0f;
                Vector3 a = lot.street ? lot.World(x, .9f) : lot.existing ? lot.World(x, 18.2f) : lot.World(lot.w * .36f, Mathf.Lerp(-.35f, .3f, i / 2f) * lot.l);
                Vector3 c = lot.street ? lot.World(x + 6f, .9f) : lot.existing ? lot.World(x + 2f, 22.4f) : lot.World(lot.w * .05f, Mathf.Lerp(-.3f, .35f, i / 2f) * lot.l);
                ParkingWalker w = ParkingWalker.Create(transform, a, c, i + 3); if (w != null) _walkers.Add(w);
            }
        }
    }

    /// <summary>Shopper crossing the lane. Waits when a car is close in front, so a driver who stops is always safe.</summary>
    public sealed class ParkingWalker : MonoBehaviour
    {
        private Vector3 _a, _b; private bool _back; private float _wait; private ProceduralHumanoid _body; private Rigidbody _rb;

        public static ParkingWalker Create(Transform parent, Vector3 a, Vector3 b, int seed)
        {
            ProceduralHumanoid h = SimKit.Person("ParkingWalker", parent, seed, new Color(.55f, .3f, .3f)); if (h == null) return null;
            GameObject go = h.gameObject; go.transform.position = a;
            var w = go.AddComponent<ParkingWalker>(); w._a = a; w._b = b; w._body = h; w._wait = seed % 4;
            CapsuleCollider c = go.AddComponent<CapsuleCollider>(); c.center = Vector3.up * .9f; c.height = 1.8f; c.radius = .28f;
            w._rb = go.AddComponent<Rigidbody>(); w._rb.isKinematic = true;
            return w;
        }

        private void Update()
        {
            Vector3 goal = _back ? _a : _b, d = goal - transform.position; d.y = 0f;
            float speed = 1.25f; bool clearWay = false;
            SedanVehicleController car = PlayerModeController.Instance != null ? PlayerModeController.Instance.CurrentVehicle : null;
            if (car != null)
            {
                Vector3 local = car.transform.InverseTransformPoint(transform.position); float reach = 3.2f + car.SpeedKmh * .15f;
                bool ahead = Mathf.Abs(local.x) < 2.2f && Mathf.Abs(local.z) < 2.2f + reach && car.SpeedKmh > .8f;
                if (ahead && Mathf.Abs(local.x) > 1.1f) speed = 0f;
                // In the way of a car that waits: step aside. Never walk into a car.
                if (car.SpeedKmh < 1.5f && Mathf.Abs(local.x) < 1.9f && Mathf.Abs(local.z) < 6f) { clearWay = true; d = car.transform.right * (local.x >= 0f ? 3f : -3f); d.y = 0f; }
                else if (speed > 0f && d.sqrMagnitude > .01f) { Vector3 next = car.transform.InverseTransformPoint(transform.position + d.normalized * .5f); if (Mathf.Abs(next.x) < 1.6f && Mathf.Abs(next.z) < 2.9f && next.sqrMagnitude < local.sqrMagnitude) { _back = !_back; speed = 0f; } }
            }
            if (clearWay) { } else if (_wait > 0f) { _wait -= Time.deltaTime; speed = 0f; }
            else if (d.magnitude < .2f) { _back = !_back; _wait = UnityEngine.Random.Range(2f, 6f); speed = 0f; }
            if (speed > 0f) { transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-8f * Time.deltaTime)); transform.position += d.normalized * speed * Time.deltaTime; }
            _body.SetLocomotion(speed, true, 0f);
        }
    }
}
