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
        private readonly List<(GameObject go, ParkingBay bay)> _cars = new List<(GameObject, ParkingBay)>();
        private readonly List<ParkingWalker> _walkers = new List<ParkingWalker>();
        private GameObject _proto; private readonly Dictionary<Color, Material> _paint = new Dictionary<Color, Material>();
        private Material _paintBase; private readonly List<int> _paintSlots = new List<int>(); private readonly HashSet<Material> _paintMats = new HashSet<Material>();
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
                        SimKit.Box("WheelStop", root, c + q * new Vector3(0f, .05f, b.Length * .5f - .42f), new Vector3(1.6f, .1f, .16f), yellow, true, q);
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
            SimKit.Cyl("Pole", sign, new Vector3(0f, 1.15f, 0f), .045f, 2.3f, steel, true);
            SimKit.Box("Board", sign, new Vector3(0f, 2.45f, 0f), new Vector3(1.05f, 1.15f, .06f), blue);
            string fee = lot.feePerHour > 0f ? $"{lot.feePerHour:0} ₺/{(En ? "h" : "saat")}" : En ? "FREE" : "ÜCRETSİZ";
            foreach (float yaw in new[] { 0f, 180f }) { float d = yaw == 0f ? -.035f : .035f; SimKit.Sign("P", sign, new Vector3(0f, 2.68f, d), yaw, .1f, Color.white); SimKit.Sign(lot.Name.Length > 22 ? lot.Name.Replace(" oto", "\noto").Replace(" yol", "\nyol").Replace(" car", "\ncar").Replace(" street", "\nstreet") : lot.Name, sign, new Vector3(0f, 2.26f, d), yaw, .02f, Color.white); SimKit.Sign(fee, sign, new Vector3(0f, 2.03f, d), yaw, .032f, new Color(1f, .86f, .35f)); }
            SimKit.Box("Meter", sign, new Vector3(0f, 1.05f, -.12f), new Vector3(.3f, .42f, .18f), steel);
            // In front of the meter: at the pole itself the pole hid it from everyone further than half a metre.
            SimKit.Prompt("parking_" + lot.id, sign, new Vector3(0f, .1f, -.7f), 2.4f, "Otopark: " + lot.nameTr, "Parking: " + lot.nameEn);
            if (!lot.existing && !lot.street) for (int i = 0; i < (lot.dark ? 1 : 2); i++) { Vector3 at = new Vector3((i - (lot.dark ? 0f : .5f)) * lot.w * .55f, 0f, lot.l * .5f - .2f); SimKit.Cyl("LampPole", root, at + Vector3.up * 2.4f, .06f, 4.8f, steel, true); SimKit.Box("LampHead", root, at + new Vector3(0f, 4.8f, -.35f), new Vector3(.3f, .08f, .8f), steel); SimKit.NightLamp(root, at + new Vector3(0f, 4.6f, -.5f), 18f, lot.dark ? 8f : 22f); }
            Dress(lot, root, wall, steel, yellow, blue);
        }

        private static void Ramp(Transform root, ParkingBay b, Vector3 c, Quaternion q, Material m)
        {
            float len = b.Length + 3.4f;
            SimKit.Box("Ramp", root, c + q * new Vector3(0f, -.11f, .2f), new Vector3(b.Width + 1.4f, .2f, len), m, true, q);
        }

        private static void Dress(ParkingLotDef lot, Transform root, Material wall, Material steel, Material yellow, Material blue)
        {
            Material glass = SimKit.Mat(new Color(.14f, .22f, .28f), .85f, .2f), roof = SimKit.Mat(new Color(.35f, .16f, .12f), .2f), orange = SimKit.Mat(new Color(.95f, .42f, .1f), .3f), glow = SimKit.Mat(new Color(1f, .88f, .62f), .3f, 0f, .9f);
            switch (lot.id)
            {
                case "academy":
                    foreach (Vector3 p in new[] { new Vector3(-17.4f, 0f, 1.6f), new Vector3(3f, 0f, -7.6f), new Vector3(3f, 0f, -5f), new Vector3(.75f, 0f, 7.4f) }) {
                        // Light and loose, so a car that touches one pushes it over instead of stopping dead.
                        Transform cone = SimKit.Group("Cone", root, p); SimKit.Box("ConeBase", cone, Vector3.up * .02f, new Vector3(.34f, .04f, .34f), orange); SimKit.Cyl("ConeBody", cone, Vector3.up * .3f, .11f, .56f, orange); SimKit.Cyl("ConeBand", cone, Vector3.up * .36f, .115f, .12f, SimKit.Mat(Color.white, .3f));
                        var box = cone.gameObject.AddComponent<BoxCollider>(); box.center = Vector3.up * .3f; box.size = new Vector3(.3f, .6f, .3f); var rb = cone.gameObject.AddComponent<Rigidbody>(); rb.mass = 1.5f; rb.centerOfMass = Vector3.up * .08f; rb.Sleep(); Cones.Add((cone, cone.position));
                    }
                    Transform hut = SimKit.Group("Booth", root, new Vector3(-19.6f, 0f, 5f)); SimKit.Box("Hut", hut, new Vector3(0f, 1.2f, 0f), new Vector3(2.2f, 2.4f, 2.6f), wall, true); SimKit.Box("HutRoof", hut, new Vector3(0f, 2.46f, 0f), new Vector3(2.7f, .12f, 3.1f), roof); SimKit.Box("HutWindow", hut, new Vector3(1.11f, 1.5f, 0f), new Vector3(.03f, .8f, 1.5f), glass);
                    break;
                case "hotel":
                    Transform h = SimKit.Group("Hotel", root, new Vector3(0f, 0f, 10.4f));
                    SimKit.Box("HotelBody", h, new Vector3(0f, 5.2f, 0f), new Vector3(20f, 10.4f, 5f), wall, true); SimKit.Box("HotelRoof", h, new Vector3(0f, 10.55f, 0f), new Vector3(20.8f, .3f, 5.8f), roof);
                    for (int f = 0; f < 3; f++) for (int i = 0; i < 8; i++) { if (f == 0 && (i == 3 || i == 4)) continue; Vector3 p = new Vector3(-8.4f + i * 2.4f, 1.9f + f * 3.2f, -2.52f); SimKit.Box("Window", h, p, new Vector3(1.3f, 1.6f, .06f), (i * 3 + f) % 4 == 0 ? glow : glass); SimKit.Box("Sill", h, p + new Vector3(0f, -.86f, -.06f), new Vector3(1.5f, .08f, .16f), steel); }
                    SimKit.Box("Door", h, new Vector3(0f, 1.3f, -2.53f), new Vector3(3.4f, 2.6f, .06f), glass); SimKit.Box("Canopy", h, new Vector3(0f, 3f, -4.8f), new Vector3(7f, .2f, 4.6f), blue);
                    foreach (float x in new[] { -3.2f, 3.2f }) SimKit.Cyl("CanopyPost", h, new Vector3(x, 1.5f, -6.8f), .09f, 3f, steel, true);
                    SimKit.Sign(En ? "LAKE BOUTIQUE HOTEL" : "GÖL BUTİK OTEL", h, new Vector3(0f, 3.75f, -2.62f), 0f, .1f, new Color(.25f, .16f, .08f)); SimKit.NightLamp(h, new Vector3(0f, 2.7f, -5f), 10f, 12f);
                    break;
                case "airport":
                    Transform s = SimKit.Group("ShuttleStop", root, new Vector3(14.5f, 0f, 13f)); SimKit.Box("ShelterRoof", s, new Vector3(0f, 2.6f, 0f), new Vector3(5f, .12f, 1.8f), blue); SimKit.Box("ShelterBack", s, new Vector3(0f, 1.3f, .8f), new Vector3(5f, 2.4f, .06f), glass, true); SimKit.Box("Bench", s, new Vector3(0f, .45f, .4f), new Vector3(3f, .08f, .45f), steel);
                    SimKit.Sign(En ? "AIRPORT SHUTTLE · PARK & RIDE" : "HAVALİMANI SERVİSİ · PARK ET DEVAM ET", s, new Vector3(0f, 2.85f, -.9f), 0f, .05f, Color.white);
                    break;
                case "office":
                    SimKit.Sign(En ? "ONE WAY" : "TEK YÖN", root, new Vector3(0f, 1.9f, 7.9f), 0f, .07f, Color.white); SimKit.Box("OneWayBoard", root, new Vector3(0f, 1.9f, 7.95f), new Vector3(2.4f, .6f, .05f), blue);
                    break;
                case "beach":
                    foreach (float z in new[] { -6.4f, -1.4f, 3.6f }) { SimKit.Cyl("Pole", root, new Vector3(z, 1.1f, -7.6f), .04f, 2.2f, steel, true); SimKit.Ball("Umbrella", root, new Vector3(z, 2.2f, -7.6f), new Vector3(2.2f, .6f, 2.2f), z > 0f ? yellow : orange); }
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
            GameObject src = KuzeyyakaAutoServiceComplex.CreateCustomerCar(transform);
            if (src == null) return null;
            src.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var parts = new Dictionary<Material, List<CombineInstance>>(); bool readable = true;
            foreach (MeshFilter f in src.GetComponentsInChildren<MeshFilter>())
            {
                MeshRenderer r = f.GetComponent<MeshRenderer>();
                if (f.sharedMesh == null || r == null || !r.enabled) continue;
                if (!f.sharedMesh.isReadable) { readable = false; break; }
                for (int i = 0; i < f.sharedMesh.subMeshCount; i++)
                {
                    Material m = r.sharedMaterials[Mathf.Min(i, r.sharedMaterials.Length - 1)]; if (m == null) continue;
                    if (OurWorld.Automotive.VehicleLookApplier.IsPaint(r, m)) { _paintBase = m; _paintMats.Add(m); }
                    if (!parts.TryGetValue(m, out List<CombineInstance> l)) parts[m] = l = new List<CombineInstance>();
                    l.Add(new CombineInstance { mesh = f.sharedMesh, subMeshIndex = i, transform = f.transform.localToWorldMatrix });
                }
            }
            if (readable)
            {
                var go = new GameObject("ParkedCarModel"); go.transform.SetParent(transform, false);
                var subs = new List<CombineInstance>(); var mats = new List<Material>();
                foreach (var p in parts) { var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.CombineMeshes(p.Value.ToArray(), true, true); subs.Add(new CombineInstance { mesh = m }); if (_paintMats.Contains(p.Key)) _paintSlots.Add(mats.Count); mats.Add(p.Key); }
                var all = new Mesh { name = "ParkedCar", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; all.CombineMeshes(subs.ToArray(), false, false);
                foreach (CombineInstance c in subs) Destroy(c.mesh);
                go.AddComponent<MeshFilter>().sharedMesh = all; go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
                Destroy(src); src = go;
            }
            BoxCollider box = src.AddComponent<BoxCollider>(); box.center = new Vector3(0f, .75f, 0f); box.size = new Vector3(1.74f, 1.2f, 4.2f);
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
                if (_paintSlots.Count > 0) { MeshRenderer r = go.GetComponent<MeshRenderer>(); Material[] mats = r.sharedMaterials; foreach (int k in _paintSlots) mats[k] = m; r.sharedMaterials = mats; }
                else foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>())
                {
                    Material[] mats = r.sharedMaterials; bool hit = false;
                    for (int i = 0; i < mats.Length; i++) if (OurWorld.Automotive.VehicleLookApplier.IsPaint(r, mats[i])) { mats[i] = m; hit = true; }
                    if (hit) r.sharedMaterials = mats;
                }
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
