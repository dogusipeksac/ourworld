#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OurWorld.Core;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace OurWorld.EditorTools
{
    /// <summary>-botMode storeshots: 1920x1080 pictures of the live game for the store pages, into Logs/StoreShots.
    /// -shotOnly "a,b" takes only the shots whose name contains one of these. release/store_screenshots uses the best ones.</summary>
    public static partial class GridroamBotPlaytest
    {
        private struct StoreShot { public string Name; public Vector3 Stand, Eye, Look; public float Fov, Hour; public bool ShowHud, Car; }

        private static StoreShot Vista(string n, Vector3 stand, Vector3 eye, Vector3 look, float fov = 52f, float hour = 16.2f, bool car = false) =>
            new StoreShot { Name = n, Stand = stand, Eye = eye, Look = look, Fov = fov, Hour = hour, Car = car };

        /// <summary>What the player sees while playing: follow camera and the real HUD.</summary>
        private static StoreShot Hud(string n, float x, float z, float yaw, float hour = 15f, bool car = false)
        {
            Vector3 p = V(x, .25f, z);
            return new StoreShot { Name = n, Stand = p, Look = p + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 10f, Hour = hour, ShowHud = true, Car = car };
        }

        private static readonly StoreShot[] StoreShots =
        {
            Vista("aerial_town", V(0,.2f,0), V(-58,27,-50), V(14,0,18), 52f, 14.6f),
            Vista("drive_street", V(-20,.2f,.2f), V(-13.2f,1.35f,-2.9f), V(-20.6f,.85f,.5f), 50f, 14.6f, true), Vista("drive_front", V(-20,.2f,.2f), V(-12.8f,1.1f,2.6f), V(-21f,.95f,-.3f), 48f, 10.2f, true),
            Vista("drive_night", V(-20,.2f,.2f), V(-27.5f,1.9f,-2.6f), V(-12f,1f,.8f), 52f, 21.3f, true),
            Vista("street_life", V(6,.2f,4), V(-8,2.2f,-3.2f), V(8,1.8f,3.4f), 56f, 14.6f), Vista("clock_square", V(-10,.2f,126), V(-14,3.4f,110), V(-5,5f,136), 58f, 14.6f),
            Vista("farm_yard", V(166,.2f,4), V(143,8,-13), V(182,1,15), 50f, 14.6f), Vista("farm_barn", V(180,.2f,2), V(174,2.8f,-6), V(188,2.6f,12), 56f, 11f),
            Vista("own_bay", V(138,.2f,26f), V(133,3.2f,16), V(140,1.8f,33), 52f, 14.6f), Vista("workshop", V(121,.2f,20), V(130,3.4f,13), V(119,1.8f,29), 56f, 14.6f), Vista("car_wash", V(328,.2f,318), V(336,3.6f,328), V(327,1.8f,311), 52f, 14.6f),
            Vista("lake", V(-178.5f,.4f,0), V(-169,3.8f,-9), V(-196,.4f,3), 52f, 14.6f), Vista("lighthouse", V(0,.2f,0), V(0,0,0), V(0,0,0), 54f, 14.6f),
            Vista("circuit", V(-210,.2f,385), V(-219,2.4f,381), V(-196,2.2f,390), 58f, 14.6f), Vista("fair", V(346,.2f,-340), V(338,5,-332), V(372,9,-368), 58f, 14.6f),
            Vista("football", V(-14,.2f,-34), V(-24.5f,4.6f,-36), V(-11,1,-46), 52f, 14.6f), Vista("basket", V(41,.2f,-34), V(32.5f,3.6f,-36.5f), V(43,1.6f,-45), 54f, 14.6f), Vista("tennis", V(-42,.2f,-34), V(-49.5f,3.8f,-36), V(-40,1,-46), 54f, 14.6f), Vista("pool", V(16,.4f,-50), V(17,5,-54), V(16,.8f,-36), 54f, 12.5f),
            Vista("bridge", V(-565,.2f,-45), V(-562,21.5f,-64), V(-665,13.5f,2), 50f, 14.6f), Vista("bridge_sunset", V(-565,.2f,-45), V(-562,21.5f,-64), V(-665,13.5f,2), 50f, 18.1f),
            Vista("galata", V(-835,.2f,165), V(-820,7,146), V(-855,15,195), 56f, 14.6f), Vista("sultanahmet", V(-840,.2f,-180), V(-812,15,-150), V(-862,11,-206), 50f, 14.6f), Vista("maiden", V(-558,.2f,-155), V(-572,5,-146), V(-625,6.5f,-170), 40f, 17.6f),
            Hud("hud_market", -.5f, 5f, 20f, 14.6f), Hud("hud_farm", 164f, 4f, 70f, 14.6f), Hud("hud_drive", -20f, .2f, 90f, 14.6f, true),
        };

        private static IEnumerator Play_storeshots()
        {
            _context = "storeshots";
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "StoreShots"); Directory.CreateDirectory(dir);
            yield return 14f;
            if (MainMenuController.IsMenuActive) { for (int i = 0; i < 4; i++) { yield return StorePicture(Path.Combine(dir, $"menu{i}.png"), true); yield return Arg("-shotOnly", "").Contains("menu") ? 7f : 0f; if (!Arg("-shotOnly", "").Contains("menu")) break; } MainMenuController.Instance.ResumeOrEnterWorld(); }
            yield return 4f;
            yield return CloseEverything();
            if (Mode == null || Mode.FootController == null) { Note("INCONCLUSIVE: player unavailable"); yield break; }
            NeighborhoodWeatherSystem.Instance?.SetWeather(NeighborhoodWeatherState.Clear);
            ArtOwnEverything(2);
            SetMoney(4200);
            SedanVehicleController sedan = Mode.PlayerSedan;
            Vector3 carHome = sedan != null ? sedan.transform.position : Vector3.zero;
            string[] only = Arg("-shotOnly", "").Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries);
            foreach (StoreShot s0 in StoreShots)
            {
                StoreShot s = s0;
                if (only.Length > 0 && !only.Any(s.Name.Contains)) continue;
                _context = s.Name;
                if (s.Name == "lighthouse")
                {
                    Transform tower = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name.StartsWith("Land_Lighthouse"));
                    if (tower == null) { Note("no lighthouse"); continue; }
                    Vector3 c = tower.position, land = Vector3.ProjectOnPlane(-c, Vector3.up).normalized, side = Vector3.Cross(Vector3.up, land);
                    s.Stand = Ground(c + land * 12f); s.Eye = c + land * 26f + side * 16f + Vector3.up * 7f; s.Look = c + Vector3.up * 8f;
                }
                Vector3 dir2 = Vector3.ProjectOnPlane(s.Look - s.Stand, Vector3.up);
                Quaternion face = Quaternion.LookRotation(dir2.sqrMagnitude < .01f ? Vector3.forward : dir2);
                DayNightCycle.Instance?.SetTimeOfDay(s.Hour);
                Mode.FootController.TeleportTo(s.Car ? s.Stand + V(0, 0, 5f) : s.Stand, face);
                if (s.Car && sedan != null)
                {
                    Rigidbody rb = sedan.GetComponent<Rigidbody>();
                    rb.linearVelocity = rb.angularVelocity = Vector3.zero;
                    rb.position = sedan.transform.position = s.Stand; rb.rotation = sedan.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                    Physics.SyncTransforms();
                }
                yield return 1.8f;
                yield return CloseEverything();
                if (s.ShowHud && s.Car) { Mode.TryEnterVehicle(); yield return 1.6f; }
                DayNightCycle.Instance?.SetTimeOfDay(s.Hour);
                yield return .5f;
                yield return StorePicture(Path.Combine(dir, s.Name + ".png"), s.ShowHud, s.ShowHud ? (StoreShot?)null : s);
                if (s.ShowHud && s.Car) { Mode.TryExitVehicle(); yield return 1f; }
            }
            if (sedan != null) sedan.transform.position = carHome;
            if (only.Length == 0 || only.Contains("signs")) yield return SignPictures(dir);
            if (only.Length == 0 || only.Contains("tractor")) yield return FarmPictures(dir);
            if (only.Length == 0 || only.Contains("dive")) yield return DivePictures(dir);
            Note("storeshots done");
        }

        /// <summary>Every street sign from the front: shows a sign that is covered or written twice.</summary>
        private static IEnumerator SignPictures(string dir)
        {
            _context = "signs"; DayNightCycle.Instance?.SetTimeOfDay(13f); int n = 0;
            foreach (TextMesh t in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.text.Length > 3 && t.text == t.text.ToUpper() && t.GetComponent<Renderer>().bounds.size.magnitude > 1.6f && t.transform.position.y > 1.8f)
                .Where(t => t.transform.position.x > float.Parse(Arg("-signFrom", "-9999"))).GroupBy(t => t.text + Mathf.Round(t.transform.position.x / 6f)).Select(g => g.First()).OrderBy(t => t.transform.position.x).Take(60))
            {
                Vector3 c = t.GetComponent<Renderer>().bounds.center, back = -t.transform.forward;
                Mode.FootController.TeleportTo(Ground(c + back * 9f + Vector3.down * 2f), Quaternion.LookRotation(Vector3.ProjectOnPlane(-back, Vector3.up) + Vector3.forward * .001f));
                yield return .7f;
                yield return StorePicture(Path.Combine(dir, $"sign_{n++:00}.png"), false, Vista("sign", c, c + back * 6f, c, 50f));
                Note($"sign_{n - 1:00} '{t.text.Replace("\n", " / ")}' {c:F0}");
            }
        }

        private static IEnumerator FarmPictures(string dir)
        {
            _context = "farm"; var a = OurWorld.Agro.AgroManager.Instance; var save = OurWorld.Agro.AgroManager.S; DayNightCycle.Instance?.SetTimeOfDay(14.6f);
            Mode.FootController.TeleportTo(V(190, .3f, 0), Quaternion.identity); SetMoney(400000); save.xp = 99999;
            foreach (string m in new[] { "tractor_m", "combine", "plow" }) if (!OurWorld.Agro.AgroFarm.BuyMachine(save, m, OurWorld.Agro.AgroManager.Now, a.Pay, out string why)) Note("buy " + m + why);
            foreach (var v in a.Fields)
            {
                var f = v.Data; if (f == null || f.Soil == null || v.Def.kind != "field") continue;
                f.owned = true; f.crop = v.Def.id == "f2" ? "corn" : "wheat"; if (OurWorld.Agro.AgroCatalog.Crop(f.crop) == null) f.crop = "wheat";
                for (int i = 0; i < f.Soil.Length; i++) { bool worked = v.Def.id == "f1" && i % v.Def.w > v.Def.w * .55f; f.Soil[i] = worked ? OurWorld.Agro.AgroSim.Plowed : OurWorld.Agro.AgroSim.Planted; f.Grow[i] = 235; f.Weed[i] = 0; f.Moist[i] = 120; }
                f.Version++;
            }
            yield return 3f;
            var field = a.Fields.Find(x => x.Def.id == "f1"); var tr = a.Fleet.Views.Find(x => x.Def.id == "tractor_m"); var co = a.Fleet.Views.Find(x => x.Def.id == "combine");
            Vector3 c = field.transform.position;
            if (tr != null) tr.Car.TeleportAndReset(c + V(field.Size.x * .2f, .3f, 0), Quaternion.Euler(0, 180, 0));
            yield return 1.6f;
            if (tr != null) { Vector3 q = tr.transform.position; yield return StorePicture(Path.Combine(dir, "farm_tractor.png"), false, Vista("t", q, q + V(5.4f, 2.4f, -6.2f), q + V(-1.2f, 1.1f, 1.5f), 52f)); yield return StorePicture(Path.Combine(dir, "farm_tractor2.png"), false, Vista("t", q, q + V(-6.5f, 3f, -7.5f), q + V(1f, 1.2f, 2f), 52f)); }
            if (co != null) { co.Car.TeleportAndReset(c + V(-field.Size.x * .2f, .3f, 3f), Quaternion.Euler(0, 180, 0)); yield return 1.6f; Vector3 q = co.transform.position; yield return StorePicture(Path.Combine(dir, "farm_combine.png"), false, Vista("t", q, q + V(-7f, 3.4f, -8.5f), q + V(1.5f, 1.4f, 0), 54f)); }
        }

        private static IEnumerator DivePictures(string dir)
        {
            _context = "dive"; DayNightCycle.Instance?.SetTimeOfDay(12.5f); int n = 0;
            foreach (Vector2 at in new[] { new Vector2(626f, 6f), new Vector2(655f, -20f), new Vector2(690f, -6f) })
            {
                yield return EnterDive(at.x, at.y);
                OurWorld.Diving.DiveSystem.Instance.SetAir01(1f); DiveTo(at.x, OurWorld.Diving.DiveReef.FloorAt(at.x, at.y) + 2.4f, at.y); DiveLook(90f, 14f); yield return 2.5f;
                yield return StorePicture(Path.Combine(dir, $"dive_{n++}.png"), true);
            }
        }

        private static IEnumerator StorePicture(string path, bool hud, StoreShot? place = null)
        {
            Camera cam = Camera.main;
            if (cam == null) { Note("no camera for " + path); yield break; }
            var changed = new List<(Canvas c, RenderMode mode, Camera cam, float dist)>();
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            Camera ui = null; RenderTexture uiRt = null;
            if (hud)
            {
                ui = new GameObject("StoreUiCamera").AddComponent<Camera>(); ui.transform.position = V(0, 6000, 0); ui.orthographic = false; ui.nearClipPlane = .1f; ui.farClipPlane = 20f; ui.cullingMask = ~0;
                UniversalAdditionalCameraData extra = ui.GetUniversalAdditionalCameraData(); extra.renderPostProcessing = false; ui.clearFlags = CameraClearFlags.SolidColor; ui.backgroundColor = Color.clear; ui.enabled = false;
                uiRt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32); ui.targetTexture = uiRt;
            }
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                changed.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                if (hud) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = ui; c.planeDistance = 10f - Mathf.Clamp(c.sortingOrder, 0, 9000) * .001f; }
                else c.enabled = false;
            }
            cam.targetTexture = rt;
            var follow = new List<MonoBehaviour>();
            Vector3 pos = cam.transform.position; Quaternion rot = cam.transform.rotation; float fov = cam.fieldOfView;
            if (place.HasValue)
            {
                foreach (MonoBehaviour m in cam.GetComponents<MonoBehaviour>()) if (m != null && m.enabled && !m.GetType().Name.Contains("AdditionalCameraData")) { m.enabled = false; follow.Add(m); }
                cam.transform.position = place.Value.Eye; cam.transform.LookAt(place.Value.Look); cam.fieldOfView = place.Value.Fov;
            }
            yield return .5f; // canvases scale to the picture, LODs settle
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
            if (ui != null)
            {
                ui.Render(); RenderTexture.active = uiRt;
                var top = new Texture2D(1920, 1080, TextureFormat.RGBA32, false); top.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); top.Apply();
                Color32[] w = tex.GetPixels32(), h = top.GetPixels32();
                for (int i = 0; i < w.Length; i++) { int k = 255 - h[i].a; w[i] = new Color32((byte)Mathf.Min(255, h[i].r + w[i].r * k / 255), (byte)Mathf.Min(255, h[i].g + w[i].g * k / 255), (byte)Mathf.Min(255, h[i].b + w[i].b * k / 255), 255); }
                tex.SetPixels32(w); tex.Apply(); Object.Destroy(top);
            }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
            foreach (MonoBehaviour m in follow) if (m != null) m.enabled = true;
            if (place.HasValue) { cam.transform.SetPositionAndRotation(pos, rot); cam.fieldOfView = fov; }
            foreach (var x in changed) if (x.c != null) { x.c.enabled = true; x.c.renderMode = x.mode; x.c.worldCamera = x.cam; x.c.planeDistance = x.dist; }
            if (ui != null) { ui.targetTexture = null; uiRt.Release(); Object.Destroy(uiRt); Object.Destroy(ui.gameObject); }
            Note("picture " + Path.GetFileName(path));
        }
    }
}
#endif
