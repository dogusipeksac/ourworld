#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using Unity.Profiling;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode artaudit: world art inventory and repeatable before/after views.
    /// Writes Logs/ArtAudit/&lt;-artTag&gt;/ : meshes.csv (every unique mesh), groups.csv (every hierarchy branch),
    /// views.csv (render counters per fixed view) and one PNG per view.
    /// Optional: -artOnly name,name   -artInventory 0
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private struct ArtView
        {
            public string Name; public Vector3 Stand; public Vector3? Eye; public Vector3 Look; public float Fov;
            public ArtView(string n, Vector3 stand, Vector3? eye, Vector3 look, float fov = 56f) { Name = n; Stand = stand; Eye = eye; Look = look; Fov = fov; }
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Street-level third-person framing: eye 6 m behind the stand point at 2.6 m, as the follow camera sits.</summary>
        private static ArtView Walk(string n, float x, float z, float yaw, float fov = 58f)
        {
            Vector3 f = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, p = V(x, 0.2f, z);
            return new ArtView(n, p, p - f * 6f + Vector3.up * 2.6f, p + f * 12f + Vector3.up * 2.2f, fov);
        }

        private static readonly ArtView[] ArtViews =
        {
            Walk("01_selman_east", -30f, 1f, 90f), Walk("02_selman_west", 34f, 1f, 270f), Walk("03_selman_crossing", 0f, 0f, 0f),
            Walk("04_mursit_cd", 0f, 50f, 90f), Walk("05_ataturk_cd", 10f, 90f, 90f), Walk("06_clock_square", -10f, 122f, 0f),
            Walk("07_havadis", -20f, 176f, 90f), Walk("08_petrol_yolu", -30f, -74f, 90f), Walk("09_zubeyde", 0f, -146f, 90f),
            Walk("10_kadife", -14f, -184f, 270f), Walk("11_seyyid_kutup", -88f, 50f, 0f), Walk("12_battalgazi", -160f, -172f, 270f),
            Walk("13_dealership", -115f, 40f, 0f), Walk("14_mall", -100f, -70f, 330f), Walk("15_sports", 14f, -20f, 180f),
            Walk("16_gas_station", -84f, 0f, 0f), Walk("17_aydos_entry", 120f, 0f, 90f), Walk("18_carwash", 124f, 4f, 180f),
            Walk("19_service", 128f, 12f, 60f), Walk("20_farm_yard", 160f, 10f, 90f), Walk("21_farm_back", 190f, 30f, 225f),
            Walk("22_prison", 190f, -96f, 270f), Walk("23_lake", -160f, 0f, 270f), Walk("24_aydos_lookout", 335f, 320f, 45f),
            Walk("25_sanayi", -335f, 320f, 315f), Walk("26_pasakoy_marina", -330f, -320f, 225f), Walk("27_yavuz_fair", 330f, -320f, 135f),
            Walk("28_circuit", -210f, 385f, 0f), Walk("29_uskudar", -540f, -150f, 270f), Walk("30_kadikoy", -530f, 190f, 0f),
            Walk("31_besiktas", -805f, 80f, 0f), Walk("32_galata", -835f, 170f, 320f), Walk("33_sultanahmet", -830f, -165f, 225f),
            Walk("34_grand_bazaar", -915f, -195f, 270f), Walk("35_arena", 96f, -225f, 180f), Walk("36_shooting_range", 60f, 160f, 0f),
            new ArtView("50_aerial_town", V(0,.2f,0), V(-70,48,-75), V(15,0,25), 60f),
            new ArtView("51_aerial_north", V(0,.2f,90), V(-70,46,40), V(20,0,140), 60f),
            new ArtView("52_aerial_south", V(0,.2f,-110), V(70,46,-60), V(-20,0,-170), 60f),
            new ArtView("53_aerial_farm", V(150,.2f,10), V(110,42,-45), V(185,0,25), 60f),
            Walk("40_farm_house", 172f, -4f, 230f), Walk("41_farm_barn", 180f, 2f, 40f), Walk("42_farm_shed", 170f, 40f, 180f), Walk("43_farm_coop", 170f, 62f, 200f), Walk("44_greenhouse", 178f, -40f, 60f),
            Walk("45_own_bay", 141f, 18f, 0f), Walk("46_workshop", 125f, 14f, 0f), Walk("47_wash_site", 328f, 330f, 180f), Walk("48_prison_yard", 166f, -92f, 300f), Walk("49_hotel_lot", -108f, 6.0f, 0f),
            Walk("74_bakkal", -0.5f, 5f, 20f), Walk("62_civic", 180f, 186f, 0f), Walk("63_mosque", 194f, 198f, 90f), Walk("64_school", 24f, 296f, 0f), Walk("65_park", -185f, 186f, 0f), Walk("66_pazar", -172f, -196f, 340f), Walk("67_playground", -52f, -268f, 180f),
            Walk("68_fuel", 214f, -148f, 180f), Walk("69_castle", 226f, -112f, 90f), Walk("70_pit", -206f, 378f, 180f), Walk("71_arena_gate", 96f, -190f, 180f), Walk("72_garden", -55f, 1f, 0f), Walk("73_apts", 160f, 176f, 180f),
            new ArtView("54_aerial_sanayi", V(-350,.2f,320), V(-290,45,280), V(-365,0,355), 60f),
            new ArtView("55_aerial_marina", V(-350,.2f,-320), V(-290,45,-280), V(-365,0,-355), 60f),
            new ArtView("56_aerial_fair", V(350,.2f,-320), V(290,45,-280), V(365,0,-355), 60f),
            new ArtView("57_aerial_lookout", V(350,.2f,320), V(290,45,280), V(365,0,355), 60f),
            new ArtView("58_aerial_kadikoy", V(-530,.2f,200), V(-470,48,150), V(-545,0,235), 60f),
            new ArtView("59_aerial_galata", V(-840,.2f,170), V(-770,55,110), V(-860,5,200), 60f),
            new ArtView("60_aerial_sultanahmet", V(-840,.2f,-170), V(-770,55,-110), V(-870,5,-200), 60f),
            new ArtView("61_bridge", V(-565,.2f,-45), V(-562,21.5f,-64), V(-665,13.5f,2), 54f),
        };

        private static string ArtDir => Path.Combine(Directory.GetCurrentDirectory(), "Logs", "ArtAudit", Arg("-artTag", "run"));

        private static IEnumerator Play_artaudit()
        {
            _context = "artaudit";
            Directory.CreateDirectory(ArtDir);
            yield return 14f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            if (Mode == null || Mode.FootController == null) { Note("INCONCLUSIVE: player unavailable"); yield break; }
            var weatherState = (NeighborhoodWeatherState)Enum.Parse(typeof(NeighborhoodWeatherState), Arg("-artWeather", "Clear"));
            string wetArg = Arg("-artWet", "");
            if (wetArg.Length > 0)
                NeighborhoodWeatherSystem.Instance?.SetWeatherImmediate(weatherState, float.Parse(wetArg, CultureInfo.InvariantCulture));
            else
                NeighborhoodWeatherSystem.Instance?.SetWeather(weatherState);
            string tierArg = Arg("-artTier", Arg("-artLow", "0") == "1" ? "Low" : "");
            if (tierArg.Length > 0 && Enum.TryParse(tierArg, true, out OurWorld.Core.GraphicsTier parsedTier))
                UnityEngine.Object.FindAnyObjectByType<OurWorld.Core.GraphicsProfileManager>()?.ApplyTier(parsedTier, false);
            if (Arg("-artFarm", "0") is string fl && fl != "0") ArtOwnEverything(int.Parse(fl));
            if (Arg("-artDecor", "0") == "1" && OurWorld.Core.SaveManager.Instance?.Data is OurWorld.Core.SaveData home) // all bought furniture
            {
                home.decorLuxurySofa = home.decorMediaConsole = home.decorAquarium = home.decorBackyardMangal = home.decorFarmLounge = true;
                var decor = UnityEngine.Object.FindAnyObjectByType<OurWorld.World.HomeDecorManager>();
                typeof(OurWorld.World.HomeDecorManager).GetMethod("SyncAllUnlockedDecor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(decor, new object[] { false });
            }
            foreach (string part in Arg("-artShow", "").Split(',')) // wakes sleeping objects, such as the props of a mission that is not running
                if (part.Length > 0) foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name.StartsWith(part, StringComparison.Ordinal))) t.gameObject.SetActive(true);
            yield return 3f;
            if (Arg("-artInventory", "1") == "1") ArtInventory();
            if (Arg("-artQuality", "0") == "1") Note("quality: " + GlobalAssetQualityAudit.Write(GlobalAssetQualityAudit.AuditAssets().Concat(GlobalAssetQualityAudit.AuditScene()).ToList()));

            string only = Arg("-artOnly", "");
            string[] names = only.Length > 0 ? only.Split(',') : null;
            var csv = new StringBuilder("view,render_ms,batches,draw_calls,setpass,tris,verts,shadow_casters,visible_renderers,visible_tris,visible_materials,tex_mb,mesh_mb\n");
            float hour = float.Parse(Arg("-artHour", "14"), System.Globalization.CultureInfo.InvariantCulture);
            // -artNear "shot:ObjectName:yaw:distance:height;..." : extra shots that follow a named object
            var near = new Dictionary<string, (string obj, float yaw, float dist, float up)>();
            foreach (string part in Arg("-artNear", "").Split(';'))
            {
                string[] q = part.Split(':');
                if (q.Length == 5) near[q[0]] = (q[1], float.Parse(q[2]), float.Parse(q[3], System.Globalization.CultureInfo.InvariantCulture), float.Parse(q[4], System.Globalization.CultureInfo.InvariantCulture));
            }
            foreach (ArtView listed in ArtViews.Concat(near.Keys.Select(k => new ArtView(k, V(0, .2f, 0), null, V(0, 0, 9)))))
            {
                ArtView v = listed;
                if (near.TryGetValue(v.Name, out var nq))
                {
                    GameObject target = GameObject.Find(nq.obj);
                    if (target == null) target = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == nq.obj)?.gameObject;
                    if (target == null) { Note($"[NEAR] {nq.obj} not found"); continue; }
                    Vector3 c = target.transform.position, d = target.transform.rotation * Quaternion.Euler(0f, nq.yaw, 0f) * Vector3.forward;
                    v = new ArtView(v.Name, c + d * (nq.dist + 3f), c + d * nq.dist + Vector3.up * nq.up, c + Vector3.up * nq.up * .55f, 50f);
                }
                else if (names != null && !names.Any(n => v.Name.Contains(n))) continue;
                _context = v.Name;
                Mode.FootController.TeleportTo(v.Stand, Quaternion.LookRotation(Vector3.ProjectOnPlane(v.Look - v.Stand, Vector3.up).normalized + Vector3.forward * .001f));
                yield return 1.6f;
                yield return CloseEverything();
                DayNightCycle.Instance?.SetTimeOfDay(hour);
                Mode.FootController.TeleportTo(v.Stand, Mode.FootController.transform.rotation);
                UrpRealismLightingOverhaul.Instance?.ForceRefreshProbesNear(v.Stand, synchronous: true);
                yield return .5f;
                // -artLook "day:14:Clear:0;night:22:Clear:0;rain:14:SummerShower:1": the same camera under several lights
                string looks = Arg("-artLook", "");
                if (looks.Length == 0) yield return ArtShot(v, csv);
                else foreach (string look in looks.Split(';'))
                {
                    string[] l = look.Split(':');
                    NeighborhoodWeatherSystem.Instance?.SetWeatherImmediate((NeighborhoodWeatherState)Enum.Parse(typeof(NeighborhoodWeatherState), l[2]), float.Parse(l[3], CultureInfo.InvariantCulture));
                    DayNightCycle.Instance?.SetTimeOfDay(float.Parse(l[1], CultureInfo.InvariantCulture));
                    yield return 1.2f;
                    DayNightCycle.Instance?.SetTimeOfDay(float.Parse(l[1], CultureInfo.InvariantCulture));
                    UrpRealismLightingOverhaul.Instance?.ForceRefreshProbesNear(v.Stand, synchronous: true);
                    yield return .3f;
                    ArtView lit = v; lit.Name = v.Name + "_" + l[0];
                    yield return ArtShot(lit, csv);
                }
                if (Arg("-artPrims", "0") == "1")
                    foreach (var g in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)
                        .Where(m => m.sharedMesh != null && (m.sharedMesh.name == "Cube" || m.sharedMesh.name == "Cylinder" || m.sharedMesh.name == "Sphere" || m.sharedMesh.name == "Cube Instance") && m.TryGetComponent(out MeshRenderer mr) && mr.enabled && mr.isVisible && (m.transform.position - v.Stand).sqrMagnitude < 45f * 45f && mr.bounds.size.magnitude > .5f)
                        .GroupBy(m => m.transform.parent != null ? (m.transform.parent.parent != null ? m.transform.parent.parent.name + "/" : "") + m.transform.parent.name : m.name).OrderByDescending(g => g.Count()).Take(25))
                        Note($"[PRIM] {v.Name} x{g.Count()} {g.Key} :: {string.Join(",", g.Select(m => m.name).Distinct().Take(6))}");
                string rayArg = Arg("-artRay", ""); // "view:x,y;..." in viewport units: which renderers lie under that pixel
                foreach (string part in rayArg.Split(';'))
                {
                    string[] kv = part.Split(':');
                    if (kv.Length != 2 || !v.Name.StartsWith(kv[0]) || Camera.main == null) continue;
                    string[] xy = kv[1].Split(',');
                    Ray ray = Camera.main.ViewportPointToRay(new Vector3(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture), 0f));
                    foreach (var h in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.isVisible)
                        .Select(r => (r, hit: r.bounds.IntersectRay(ray, out float d), d)).Where(t => t.hit && t.d > 0f && t.d < 120f).OrderBy(t => t.d).Take(12))
                        Note($"[RAY] {part} {h.d:F1} m {(h.r.transform.parent != null ? h.r.transform.parent.name + "/" : "")}{h.r.name} size={h.r.bounds.size:F1} mat={(h.r.sharedMaterial != null ? h.r.sharedMaterial.name : "-")}");
                }
                string dbg = Arg("-artFind", "");
                if (dbg.Length > 0) foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.name.Contains(dbg)))
                    Note($"[FIND] {r.name} on={r.enabled} active={r.gameObject.activeInHierarchy} vis={r.isVisible} layer={r.gameObject.layer} b={r.bounds.min}/{r.bounds.max} mesh={(r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null ? mf.sharedMesh.vertexCount : -1)} parent={(r.transform.parent != null ? r.transform.parent.name : "-")}");
            }
            File.WriteAllText(Path.Combine(ArtDir, "views.csv"), csv.ToString());
            Note("art audit written to " + ArtDir);
        }

        /// <summary>-botMode artreach: stands next to every interactable and lists those that never offer a prompt (Logs/reach.txt), to compare two builds.</summary>
        private static IEnumerator Play_artreach()
        {
            _context = "artreach";
            yield return 14f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            var all = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.enabled && t.Kind != InteractableKind.FuelPump).OrderBy(t => Mathf.Round(t.transform.position.x / 40f)).ThenBy(t => t.transform.position.z).ToList();
            var bad = new List<string>(); int ok = 0, asleep = 0; Vector3 last = Vector3.one * 9999f;
            foreach (InteractableTrigger t in all)
            {
                if (t == null) continue;
                Vector3 tp = t.transform.position; float r = Mathf.Min(1.3f, t.InteractionRadius * .55f);
                if ((tp - last).sqrMagnitude > 900f) { Mode.FootController.TeleportTo(Ground(tp + Vector3.back * r), Quaternion.identity); yield return .5f; Mode.RefreshInteractablesCache(); }
                last = tp;
                if (!t.isActiveAndEnabled) { asleep++; continue; }
                bool found = false; string why = "";
                foreach (Vector3 side in new[] { Vector3.back, Vector3.right, Vector3.forward, Vector3.left })
                {
                    if (Mode.IsModalLocked) yield return CloseEverything();
                    Mode.FootController.TeleportTo(Ground(t.transform.position + side * r), Quaternion.LookRotation(-side));
                    yield return .12f;
                    if (Mode.NearestInteractable == t) { found = true; break; }
                    why = Mode.NearestInteractable != null ? Mode.NearestInteractable.InteractableId : "none";
                }
                if (found) ok++; else bad.Add($"{t.Kind} {t.InteractableId} {tp:F0} nearest={why}");
            }
            bad.Sort(StringComparer.Ordinal);
            File.WriteAllLines("Logs/reach.txt", bad);
            Note($"artreach done: {ok} offer a prompt, {bad.Count} do not, {asleep} asleep, of {all.Count}");
        }

        /// <summary>-botMode artbus: rides the bus as a passenger, then drives it, and gets off again both times.</summary>
        private static IEnumerator Play_artbus()
        {
            _context = "artbus";
            Directory.CreateDirectory(ArtDir);
            yield return 14f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            IslandBusSystem bus = IslandBusSystem.Instance;
            if (Mode == null || bus == null) { Note("INCONCLUSIVE: no player or no bus"); yield break; }
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            Transform root = (Transform)typeof(IslandBusSystem).GetField("_busRoot", flags).GetValue(bus);
            var gas = typeof(IslandBusSystem).GetField("_touchGas", flags);
            var csv = new StringBuilder();
            var toStop = typeof(IslandBusSystem).GetMethod("SnapBusToStop", flags);
            for (int stop = -1; stop < 4; stop += 2)
            foreach (var how in new[] { IslandBusSystem.BusPlayerMode.Passenger, IslandBusSystem.BusPlayerMode.Driver })
            {
                if (stop >= 0) toStop.Invoke(bus, new object[] { stop });
                Note($"bus at {root.position:F1} (stop {stop}), in front: " + string.Join(", ", Physics.OverlapBox(root.position + root.forward * 9f + Vector3.up * 1.25f, new Vector3(1.24f, .95f, 4.3f), root.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .Where(c => !c.transform.IsChildOf(root)).Select(c => (c.transform.parent != null ? c.transform.parent.name + "/" : "") + c.name).Distinct().Take(8)));
                SetMoney(500);
                Mode.FootController.TeleportTo(root.TransformPoint(new Vector3(2.6f, .3f, 1f)), root.rotation);
                yield return 1f;
                bus.BoardBus(how);
                yield return 1f;
                if (!bus.IsPlayerOnBus) { Note($"BUG: could not board as {how}"); continue; }
                Vector3 from = root.position; float t = 0f;
                yield return ArtShot(new ArtView("bus_" + how, from, null, from), csv);
                while (t < 14f) { if (how == IslandBusSystem.BusPlayerMode.Driver) gas.SetValue(bus, true); t += .2f; yield return .2f; }
                float moved = Vector3.Distance(from, root.position);
                Note($"bus {how}: moved {moved:F1} m, money {OurWorld.Core.SaveManager.Instance.Data.money}");
                if (moved < 4f) Note($"BUG: the bus did not move as {how}");
                bus.ExitBus();
                yield return 1.5f;
                Vector3 off = Mode.ActiveWorldPosition;
                Note($"bus {how}: off={!bus.IsPlayerOnBus} mode={Mode.CurrentMode} distance to bus {Vector3.Distance(off, root.position):F1} m height {off.y:F2}");
                if (bus.IsPlayerOnBus || Mode.CurrentMode != OurWorld.Player.ControlMode.OnFoot) Note($"BUG: could not get off as {how}");
            }
            // no ramp may stand on the bus route
            Vector3[] loop = IslandBusSystem.RouteLoop;
            foreach (Collider box in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(b => b.name == "RampDeck" && b.transform.parent.name.StartsWith("StuntRamp_")))
            {
                Vector3 r = box.transform.parent.position; r.y = 0f; float near = float.MaxValue;
                for (int i = 0; i < loop.Length; i++)
                {
                    Vector3 a = loop[i], b = loop[(i + 1) % loop.Length]; a.y = b.y = 0f;
                    near = Mathf.Min(near, Vector3.Distance(r, a + (b - a) * Mathf.Clamp01(Vector3.Dot(r - a, b - a) / (b - a).sqrMagnitude)));
                }
                if (near < 9f) Note($"BUG: {box.transform.parent.name} is {near:F1} m from the bus route");
                else if (near < 40f) Note($"{box.transform.parent.name}: {near:F1} m from the bus route");
            }

            // drive the player's car over the Fatih ramp
            yield return CloseEverything();
            yield return EnsureDriving();
            Transform ramp = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(x => x.name.StartsWith("StuntRamp_") && x.name.EndsWith("sj_fatih"));
            Note("around the ramp: " + string.Join(", ", Physics.OverlapBox(ramp.position + ramp.forward * 12f + Vector3.up * 1.6f, new Vector3(2.4f, 1.2f, 45f), ramp.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Where(c => !c.transform.IsChildOf(ramp)).Select(c => $"{(c.transform.parent != null ? c.transform.parent.name + "/" : "")}{c.name}@{c.bounds.center:F0}").Distinct().Take(12)));
            DayNightCycle.Instance?.SetTimeOfDay(13f); yield return .5f;
            yield return ArtShot(new ArtView("ramp_above", ramp.position, ramp.position - ramp.forward * 45f + Vector3.up * 38f, ramp.position + ramp.forward * 8f), csv);
            yield return ArtShot(new ArtView("ramp_fatih", ramp.position, ramp.position - ramp.forward * 16f + ramp.right * 4f + Vector3.up * 4f, ramp.position + Vector3.up), csv);
            if (Mode.IsDriving)
            {
                int was = GtaSandboxActivities.Instance.CompletedStuntCount;
                Rigidbody body = Mode.CurrentVehicle.GetComponent<Rigidbody>();
                body.position = ramp.position - ramp.forward * 26f + Vector3.up * .6f; body.rotation = ramp.rotation;
                body.linearVelocity = body.angularVelocity = Vector3.zero;
                yield return 1f;
                body.linearVelocity = ramp.forward * 20f;
                float top = 0f; string trace = "";
                Note("ramp solids: " + string.Join(", ", ramp.GetComponentsInChildren<Collider>().Select(c => $"{c.name} {c.bounds.size:F2}")) + " car solids: " + string.Join(", ", body.GetComponentsInChildren<Collider>().Select(c => $"{c.GetType().Name} {c.name} bottom {c.bounds.min.y:F2}")));
                for (float w = 0f; w < 9f; w += .1f) { Hub.SetTouchGas(w < 3f); top = Mathf.Max(top, Mode.ActiveWorldPosition.y); if (w < 2.6f) trace += $" {Vector3.Dot(body.position - ramp.position, ramp.forward):F1}/{body.position.y:F2}/{body.linearVelocity.magnitude:F0}"; yield return .1f; }
                Hub.SetTouchMove(Vector2.zero);
                Vector3 end = Mode.ActiveWorldPosition; Note("along/height/speed:" + trace);
                Note($"ramp jump: top {top:F1} m, landed {Vector3.Dot(end - ramp.position, ramp.forward):F0} m on at {end:F1}, jumps {was} -> {GtaSandboxActivities.Instance.CompletedStuntCount}");
                if (GtaSandboxActivities.Instance.CompletedStuntCount <= was) Note("BUG: the ramp jump did not count");
            }
            Note("artbus done");
        }

        /// <summary>-botMode mallsigns: a picture of every shop name of the mall, inside and outside.</summary>
        private static IEnumerator Play_mallsigns()
        {
            _context = "mallsigns";
            Directory.CreateDirectory(ArtDir);
            yield return 14f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            DayNightCycle.Instance?.SetTimeOfDay(13f);
            var csv = new StringBuilder(); int n = 0;
            var signs = GameObject.Find("OurWorld_HamidiyeAtlasAVM").GetComponentsInChildren<TextMesh>(true).Where(t => t.text.Length > 7)
                .GroupBy(t => t.text).Select(g => g.First()).OrderBy(t => t.transform.position.y).ToList();
            foreach (TextMesh t in signs)
            {
                Vector3 c = t.GetComponent<Renderer>().bounds.center, back = -t.transform.forward; bool big = t.GetComponent<Renderer>().bounds.size.magnitude > 6f;
                Mode.FootController.TeleportTo(c + back * 3f + Vector3.down * 2.2f, Quaternion.LookRotation(-back + Vector3.forward * .001f));
                yield return .35f;
                yield return ArtShot(new ArtView($"mall_{n++:00}", c, c + back * (big ? 14f : 4.5f) + Vector3.down * .4f, c), csv);
                Note($"mall_{n - 1:00} '{t.text}' {c:F0}");
            }
            Note("mallsigns done");
        }

        /// <summary>-botMode tablebus: the park table tennis prompt from every side, and the bus behind a car that never moves.</summary>
        private static IEnumerator Play_tablebus()
        {
            _context = "tablebus";
            Directory.CreateDirectory(ArtDir);
            yield return 14f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            DayNightCycle.Instance?.SetTimeOfDay(13f);
            Vector3 table = TableTennisMiniGame.TableCenter;
            Mode.FootController.TeleportTo(Ground(table + Vector3.back * 7f), Quaternion.identity);
            yield return 2f;
            Mode.RefreshInteractablesCache();
            string Names(Vector3 at, Vector3 half) => string.Join(", ", Physics.OverlapBox(at, half, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Where(c => c.GetComponentInParent<TableTennisMiniGame>() == null && c.GetComponentInParent<OurWorld.Player.PlayerFootController>() == null).Select(c => c.name).Distinct());
            Note("solids inside the table's play area: " + Names(table + Vector3.up * 1.3f, new Vector3(1.3f, 1f, 2.6f)));
            var free = new List<string>();
            for (float x = -32f; x <= -8f; x += 1f)
                for (float z = 56f; z <= 86f; z += 1f)
                    if (!Physics.CheckBox(new Vector3(x, 1.4f, z), new Vector3(2.1f, 1.1f, 3.2f), Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) free.Add($"({x:0},{z:0})");
            Note("free spots: " + string.Join(" ", free));
            var csv = new StringBuilder();
            yield return ArtShot(new ArtView("park_top", table, table + new Vector3(0f, 26f, -9f), table), csv);
            yield return ArtShot(new ArtView("park_table", table, table + new Vector3(-4.5f, 2.6f, -5f), table + Vector3.up * .7f), csv);
            InteractableTrigger trig = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsSortMode.None).First(t => t.InteractableId == "park_table_tennis");
            foreach (float far in new[] { 1.7f, 2.4f })
            for (int a = 0; a < 360; a += 45)
            {
                Vector3 side = Quaternion.Euler(0f, a, 0f) * Vector3.back;
                Mode.FootController.TeleportTo(Ground(trig.transform.position + side * far), Quaternion.LookRotation(-side));
                yield return .3f;
                bool ok = Mode.NearestInteractable == trig;
                Note($"{(ok ? "table prompt" : "BUG: no table prompt")} at {a} deg {far} m, got {(Mode.NearestInteractable != null ? Mode.NearestInteractable.InteractableId : "none")}");
            }
            TableTennisMiniGame game = TableTennisMiniGame.Instance;
            game.StartMatch(); yield return 2f;
            Note($"match started={game.IsPlaying} player at {Mode.FootController.transform.position:F1}");
            var cam = Camera.main; yield return ArtShot(new ArtView("park_match", table, cam.transform.position, cam.transform.position + cam.transform.forward * 4f, cam.fieldOfView), csv);
            game.ExitMatch(); yield return 1f;
            Note($"after the match: at {Mode.FootController.transform.position:F1} mode {Mode.CurrentMode}");

            IslandBusSystem bus = IslandBusSystem.Instance;
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            Transform root = (Transform)typeof(IslandBusSystem).GetField("_busRoot", flags).GetValue(bus);
            var toStop = typeof(IslandBusSystem).GetMethod("SnapBusToStop", flags);
            var car = UnityEngine.Object.FindObjectsByType<OurWorld.Vehicle.SedanVehicleController>(FindObjectsSortMode.None).First(c => !c.IsPlayerDriving);
            Vector3 carHome = car.transform.position; Quaternion carRot = car.transform.rotation;
            foreach (float yaw in new[] { 0f, 90f })
            {
                Mode.FootController.TeleportTo(Ground(new Vector3(-100f, 0f, -30f)), Quaternion.Euler(0f, 90f, 0f));
                toStop.Invoke(bus, new object[] { 3 });
                Vector3 block = new Vector3(-86.5f, .6f, -28f);
                car.TeleportAndReset(block, Quaternion.Euler(0f, yaw, 0f));
                float t = 0f, minX = 999f, maxX = -999f; Vector3 carAt = Vector3.zero;
                while (t < 60f && root.position.z < -10f)
                {
                    t += .25f; yield return .25f;
                    if (t > 1.9f && t < 2.2f) carAt = car.transform.position;
                    minX = Mathf.Min(minX, root.position.x); maxX = Mathf.Max(maxX, root.position.x);
                }
                Note($"{(root.position.z >= -10f ? "bus got past" : "BUG: bus still stuck behind")} the car (yaw {yaw}) after {t:F0} s, bus {root.position:F1}, side {minX:F1}..{maxX:F1}, car pushed {Vector3.Distance(carAt, car.transform.position):F2} m");
                float w = 0f; while (w < 14f && Mathf.Abs(root.position.x + 86.5f) > .6f) { w += .25f; yield return .25f; }
                Note($"back in lane: x {root.position.x:F1} after {w:F0} s more");
            }
            car.TeleportAndReset(carHome, carRot);
            Note("tablebus done");
        }

        /// <summary>Shows farm and service buildings that a new save does not have yet.</summary>
        private static void ArtOwnEverything(int level)
        {
            var a = OurWorld.Agro.AgroManager.S;
            if (a != null)
            {
                a.started = true; a.buildings.Clear();
                foreach (var d in OurWorld.Agro.AgroCatalog.Config.buildings) a.buildings.Add(new OurWorld.Core.AgroBuilding { def = d.id, level = level, feed = 20f, water = 20f });
            }
            foreach (bool wash in new[] { false, true }) { var b = OurWorld.Automotive.BusinessSite.Data(wash); b.owned = true; b.tier = Mathf.Min(level, 2); }
        }

        private static readonly string[] ArtCounters = { "Batches Count", "Draw Calls Count", "SetPass Calls Count", "Triangles Count", "Vertices Count", "Shadow Casters Count" };

        private static long ArtMax(ProfilerRecorder r)
        {
            long max = 0;
            for (int i = 0; i < r.Count; i++) max = Math.Max(max, r.GetSample(i).Value);
            return max;
        }

        private static IEnumerator ArtShot(ArtView v, StringBuilder csv)
        {
            Camera cam = Camera.main;
            if (cam == null) { Note("no camera for " + v.Name); yield break; }
            Canvas[] hud = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(c => c.enabled).ToArray();
            foreach (Canvas c in hud) c.enabled = false;
            Vector3 p = cam.transform.position; Quaternion q = cam.transform.rotation; float f = cam.fieldOfView;
            if (v.Eye.HasValue) { cam.transform.position = v.Eye.Value; cam.transform.LookAt(v.Look); cam.fieldOfView = v.Fov; }
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            var watch = new Stopwatch();
            double best = double.MaxValue;
            Behaviour[] follow = cam.GetComponents<MonoBehaviour>().Where(m => m.enabled && !m.GetType().Name.Contains("AdditionalCameraData")).ToArray<Behaviour>();
            foreach (Behaviour b in follow) b.enabled = false;
            ProfilerRecorder[] rec = ArtCounters.Select(n => ProfilerRecorder.StartNew(ProfilerCategory.Render, n, 32)).ToArray();
            for (int i = 0; i < 40 && (i < 12 || ArtMax(rec[2]) == 0); i++)
            {
                if (v.Eye.HasValue) { cam.transform.position = v.Eye.Value; cam.transform.LookAt(v.Look); }
                watch.Restart(); cam.Render(); watch.Stop();
                best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
                yield return null;
            }
            long[] c6 = rec.Select(ArtMax).ToArray();
            foreach (ProfilerRecorder r in rec) r.Dispose();
            long batches = c6[0], draws = c6[1], sp = c6[2], tris = c6[3], verts = c6[4], sc = c6[5];
            if (v.Eye.HasValue) { cam.transform.position = v.Eye.Value; cam.transform.LookAt(v.Look); }
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(ArtDir, v.Name + ".jpg"), tex.EncodeToJPG(88));
            UnityEngine.Object.Destroy(tex);

            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
            float[] cull = cam.layerCullDistances;
            int visible = 0; long visTris = 0; var mats = new HashSet<Material>();
            HashSet<Renderer> lodHidden = ArtHiddenByLod(cam);
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (lodHidden.Contains(r)) continue;
                if (!r.enabled || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                float limit = cull[r.gameObject.layer] > 0f ? cull[r.gameObject.layer] : cam.farClipPlane;
                if (Vector3.Distance(r.bounds.ClosestPoint(cam.transform.position), cam.transform.position) > limit) continue;
                visible++;
                foreach (Material m in r.sharedMaterials) if (m != null) mats.Add(m);
                Mesh mesh = ArtMeshOf(r);
                if (mesh != null) visTris += ArtTris(mesh);
            }
            csv.AppendLine(string.Join(",", v.Name, best.ToString("F2", CultureInfo.InvariantCulture), batches, draws, sp, tris, verts, sc, visible, visTris, mats.Count,
                (UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576f).ToString("F0", CultureInfo.InvariantCulture),
                (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576f).ToString("F0", CultureInfo.InvariantCulture)));
            if (Arg("-artProbe", "0") == "1") ArtProbe(v.Name, cam);
            foreach (Behaviour b in follow) if (b != null) b.enabled = true;
            cam.targetTexture = prev; RenderTexture.active = null; rt.Release(); UnityEngine.Object.Destroy(rt);
            cam.transform.SetPositionAndRotation(p, q); cam.fieldOfView = f;
            foreach (Canvas c in hud) if (c != null) c.enabled = true;
        }

        /// <summary>Renderers a LODGroup would not draw from this camera (same screen height rule as the engine).</summary>
        private static HashSet<Renderer> ArtHiddenByLod(Camera cam)
        {
            var hidden = new HashSet<Renderer>();
            float k = QualitySettings.lodBias / (2f * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f));
            foreach (LODGroup g in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                Vector3 s = g.transform.lossyScale;
                float size = g.size * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                float h = size * k / Mathf.Max(.01f, Vector3.Distance(cam.transform.position, g.transform.TransformPoint(g.localReferencePoint)));
                LOD[] lods = g.GetLODs(); int pick = -1;
                for (int i = 0; i < lods.Length; i++) if (h >= lods[i].screenRelativeTransitionHeight) { pick = i; break; }
                for (int i = 0; i < lods.Length; i++) if (i != pick) foreach (Renderer r in lods[i].renderers) if (r != null) hidden.Add(r);
                if (pick >= 0) foreach (Renderer r in lods[pick].renderers) hidden.Remove(r);
            }
            return hidden;
        }

        private static Mesh ArtMeshOf(Renderer r)
        {
            if (r is SkinnedMeshRenderer s) return s.sharedMesh;
            return r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
        }

        /// <summary>-artProbe 1: names the ground that lies under a grid of points of the view, with its material values.</summary>
        private static void ArtProbe(string view, Camera cam)
        {
            var seen = new HashSet<Material>();
            Renderer[] flat = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.sharedMaterial != null && r.sharedMaterial.shader.name == "GRIDROAM/Ground").ToArray();
            for (int i = 0; i < 24; i++)
            {
                Ray ray = cam.ViewportPointToRay(new Vector3(.05f + .9f * (i % 8) / 7f, .08f + .14f * (i / 8), 0f));
                foreach (Renderer r in flat.Where(r => r.bounds.IntersectRay(ray)))
                {
                    Material m = r.sharedMaterial;
                    if (!seen.Add(m)) continue;
                    var block = new MaterialPropertyBlock(); r.GetPropertyBlock(block);
                    Mesh mesh = ArtMeshOf(r); Vector3[] n = mesh != null && mesh.isReadable ? mesh.normals : null;
                    Note($"[GROUND] {view} {r.name} mat={m.name}#{m.GetEntityId()} tint={m.GetColor("_BaseColor")} second={m.GetColor("_SecondColor")} metres={m.GetFloat("_Metres")} asphalt={m.GetFloat("_Asphalt")} map={m.GetTexture("_BaseMap")?.name} map2={m.GetTexture("_SecondMap")?.name} noise={m.GetTexture("_NoiseMap")?.name} block={!block.isEmpty} normal={(n != null && n.Length > 0 ? n[0].ToString("F2") : "?")} top={r.bounds.max.y:F3} shadows={r.receiveShadows}");
                }
            }
        }

        private static long ArtTris(Mesh m)
        {
            long n = 0;
            for (int i = 0; i < m.subMeshCount; i++) if (m.GetTopology(i) == MeshTopology.Triangles) n += m.GetIndexCount(i) / 3;
            return n;
        }

        private static string ArtPath(Transform t, int depth)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Add(t.name.Replace(',', ';'));
            parts.Reverse();
            return string.Join("/", parts.Take(depth));
        }

        private sealed class ArtMesh
        {
            public Mesh Mesh; public int Count, Active, Casters; public string Path, Asset; public Vector3 Size;
            public readonly HashSet<string> Mats = new HashSet<string>(); public readonly HashSet<string> Shaders = new HashSet<string>(); public int Tex;
        }

        private static void ArtInventory()
        {
            var meshes = new Dictionary<string, ArtMesh>();
            var groups = new Dictionary<string, long[]>();
            Renderer[] all = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Renderer r in all)
            {
                Mesh mesh = ArtMeshOf(r);
                if (mesh == null) continue;
                long tris = ArtTris(mesh);
                string asset = UnityEditor.AssetDatabase.GetAssetPath(mesh);
                string key = asset + "|" + mesh.name + "|" + tris;
                if (!meshes.TryGetValue(key, out ArtMesh a)) meshes[key] = a = new ArtMesh { Mesh = mesh, Path = ArtPath(r.transform, 12), Asset = asset, Size = r.bounds.size };
                a.Count++; if (r.gameObject.activeInHierarchy && r.enabled) a.Active++;
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) a.Casters++;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null) { a.Mats.Add("NULL"); continue; }
                    a.Mats.Add(m.name); a.Shaders.Add(m.shader.name);
                    if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") is Texture t) a.Tex = Mathf.Max(a.Tex, t.width);
                }
                bool prim = asset.StartsWith("Library/unity default", StringComparison.Ordinal);
                for (int d = 1; d <= 4; d++)
                {
                    string g = d + "," + ArtPath(r.transform, d);
                    if (!groups.TryGetValue(g, out long[] c)) groups[g] = c = new long[4];
                    c[0]++; c[1] += tris; if (prim) c[2]++; if (r.gameObject.activeInHierarchy) c[3]++;
                }
            }
            var sb = new StringBuilder("mesh,asset,tris,verts,submeshes,count,active,casters,size_x,size_y,size_z,tex,materials,shaders,example\n");
            foreach (ArtMesh a in meshes.Values.OrderByDescending(m => m.Count * ArtTris(m.Mesh)))
                sb.AppendLine(string.Join(",", a.Mesh.name.Replace(',', ';'), a.Asset.Replace(',', ';'), ArtTris(a.Mesh), a.Mesh.vertexCount, a.Mesh.subMeshCount, a.Count, a.Active, a.Casters,
                    a.Size.x.ToString("F2", CultureInfo.InvariantCulture), a.Size.y.ToString("F2", CultureInfo.InvariantCulture), a.Size.z.ToString("F2", CultureInfo.InvariantCulture), a.Tex,
                    string.Join("|", a.Mats.Take(8)).Replace(',', ';'), string.Join("|", a.Shaders), a.Path));
            File.WriteAllText(Path.Combine(ArtDir, "meshes.csv"), sb.ToString());
            sb.Clear().AppendLine("depth,path,renderers,tris,primitives,active");
            foreach (var g in groups.OrderBy(k => k.Key)) sb.AppendLine($"{g.Key},{g.Value[0]},{g.Value[1]},{g.Value[2]},{g.Value[3]}");
            File.WriteAllText(Path.Combine(ArtDir, "groups.csv"), sb.ToString());
            Note($"inventory: {all.Length} renderers, {meshes.Count} unique meshes");
        }
    }
}
#endif
