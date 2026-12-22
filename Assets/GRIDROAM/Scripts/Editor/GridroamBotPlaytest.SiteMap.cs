#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        /// <summary>
        /// Draws Logs/SiteMap.png: every renderer in the world (distance-culled ones too) from above, 1 px = 1 m, x -350..350, z -320..560,
        /// so a free plot for a new building can be found. Grey = flat ground / road, red = tall, dark = nothing.
        /// </summary>
        private static IEnumerator Play_sitemap()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 6f;
            _context = "map";
            const int w = 700, h = 880; const float x0 = -350f, z0 = -320f;
            float[] top = Enumerable.Repeat(-99f, w * h).ToArray();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                Bounds b = r.bounds;
                if (!r.gameObject.activeInHierarchy)
                {
                    Mesh m = r is MeshRenderer && r.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh : null;
                    if (m == null) continue;
                    b = new Bounds(r.transform.TransformPoint(m.bounds.center), Vector3.zero);
                    for (int i = 0; i < 8; i++) b.Encapsulate(r.transform.TransformPoint(m.bounds.center + Vector3.Scale(m.bounds.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
                }
                if (b.min.y > 6f || b.size.x > 260f || b.size.z > 260f) continue;
                bool tall = b.size.y > .5f && b.size.x < 90f && b.size.z < 90f;
                for (int z = Mathf.Max(0, Mathf.FloorToInt(b.min.z - z0)); z <= Mathf.Min(h - 1, Mathf.FloorToInt(b.max.z - z0)); z++)
                    for (int x = Mathf.Max(0, Mathf.FloorToInt(b.min.x - x0)); x <= Mathf.Min(w - 1, Mathf.FloorToInt(b.max.x - x0)); x++)
                    { float v = tall ? b.max.y : Mathf.Min(b.max.y, .3f); if (v > top[z * w + x]) top[z * w + x] = v; }
            }
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            for (int i = 0; i < top.Length; i++)
            {
                int x = i % w, z = i / w; float t = top[i];
                Color c = t < -50f ? new Color(.08f, .12f, .08f) : t <= .35f ? Color.Lerp(new Color(.2f, .2f, .35f), new Color(.6f, .6f, .6f), Mathf.InverseLerp(-.5f, .3f, t)) : Color.Lerp(new Color(.6f, .3f, .1f), new Color(1f, .1f, .1f), t / 10f);
                if ((x + (int)x0) % 50 == 0 || (z + (int)z0) % 50 == 0) c = Color.Lerp(c, (x + (int)x0) == 0 || (z + (int)z0) == 0 ? Color.white : Color.cyan, .55f);
                tex.SetPixel(x, z, c);
            }
            File.WriteAllBytes("Logs/SiteMap.png", tex.EncodeToPNG());
            Camera cam = new GameObject("MapCam").AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 180f; cam.nearClipPlane = 1f; cam.farClipPlane = 400f; cam.clearFlags = CameraClearFlags.SolidColor;
            foreach (Vector3 c in new[] { new Vector3(170f, 200f, 60f), new Vector3(-150f, 200f, 60f), new Vector3(170f, 200f, 330f), new Vector3(-150f, 200f, 200f), new Vector3(0f, 200f, -170f) })
            {
                cam.transform.SetPositionAndRotation(c, Quaternion.Euler(90f, 0f, 0f));
                var rt = new RenderTexture(1200, 1200, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var shot = new Texture2D(1200, 1200, TextureFormat.RGB24, false); shot.ReadPixels(new Rect(0, 0, 1200, 1200), 0, 0);
                File.WriteAllBytes($"Logs/SiteMap_{c.x:0}_{c.z:0}.png", shot.EncodeToPNG()); RenderTexture.active = null;
            }
            for (float x = -330f; x <= 330f; x += 30f)
                Note($"ground x={x:0}: " + string.Join(" ", Enumerable.Range(0, 29).Select(k => { bool f; float y = OurWorld.World.WorldPlacementValidator.SampleGround(new Vector3(x, 0, -300f + k * 30f), out f); return f ? y.ToString("0.0") : "--"; })));
            Note("done");
        }

        /// <summary>Lists what stands on every planned parking lot and the ground profile across the kerbside ones.</summary>
        private static IEnumerator Play_siteprobe()
        {
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 6f;
            _context = "probe";
            (string id, float x, float z, float w, float l)[] plots = { ("academy", 74, 111, 36, 17), ("homes", 20, 110.5f, 30, 16), ("office", 125, 110.5f, 34, 16), ("hotel", -108, 22, 32, 26), ("airport", 126, -41, 38, 28), ("beach", -165, -50, 22, 20), ("streetN", 22, 100, 44, 8), ("centreN", 66, 148, 44, 8), ("fields", 257, 274, 86, 112), ("yard", 136, 278, 50, 108) };
            foreach (var p in plots)
            {
                var names = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.bounds.size.y > .25f && r.bounds.size.x < 60f && r.bounds.size.z < 60f && Mathf.Abs(r.bounds.center.x - p.x) < p.w * .5f + r.bounds.extents.x && Mathf.Abs(r.bounds.center.z - p.z) < p.l * .5f + r.bounds.extents.z)
                    .GroupBy(r => r.transform.root.name + "/" + (r.transform.parent != null ? r.transform.parent.name : "") + "/" + r.name).Take(14).Select(g => $"{g.Key} x{g.Count()} @{g.First().bounds.center:0} s{g.First().bounds.size:0.0}");
                Note($"{p.id}: " + string.Join(" | ", names));
            }
            void Profile(string id, float x, float z0, float z1) { string s = ""; for (float z = z0; z <= z1; z += .5f) if (Physics.Raycast(new Vector3(x, 6f, z), Vector3.down, out RaycastHit h, 12f, ~0, QueryTriggerInteraction.Ignore)) s += $"{z:0.0}:{h.point.y:0.00}{(h.collider.name.Length > 14 ? h.collider.name.Substring(0, 14) : h.collider.name)} "; Note(id + " " + s); }
            Profile("street x20", 20f, 88f, 105f); Profile("centre x60", 60f, 128f, 155f); Profile("office gate x125", 125f, 98f, 104f);
            foreach (Vector3 a in new[] { new Vector3(-146f, 6f, 22f), new Vector3(100f, 6f, -41f), new Vector3(-154f, 6f, -50f) }) { string s = ""; for (int i = 0; i < 24; i++) if (Physics.Raycast(a + Vector3.right * i * .8f, Vector3.down, out RaycastHit h, 12f, ~0, QueryTriggerInteraction.Ignore)) s += $"{a.x + i * .8f:0.0}:{h.point.y:0.00}{h.collider.name} "; Note($"x-profile z{a.z} " + s); }
            Note("siteprobe complete");
        }
    }
}
#endif
