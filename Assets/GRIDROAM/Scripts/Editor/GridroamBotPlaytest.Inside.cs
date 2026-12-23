#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>"inside" mode: pictures from inside every enterable building (game camera, then four directions). Logs/Inside_*.png.</summary>
    public static partial class GridroamBotPlaytest
    {
        private static Texture2D InsideTile(Vector3? eye, float yaw)
        {
            Camera cam = Camera.main; Vector3 p = cam.transform.position; Quaternion q = cam.transform.rotation; float fov = cam.fieldOfView;
            if (eye.HasValue) { cam.transform.SetPositionAndRotation(eye.Value, Quaternion.Euler(4f, yaw, 0f)); cam.fieldOfView = 75f; }
            var rt = RenderTexture.GetTemporary(400, 225, 24); RenderTexture was = cam.targetTexture, act = RenderTexture.active; cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var t = new Texture2D(400, 225, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 400, 225), 0, 0); t.Apply();
            cam.targetTexture = was; RenderTexture.active = act; RenderTexture.ReleaseTemporary(rt); cam.transform.SetPositionAndRotation(p, q); cam.fieldOfView = fov; return t;
        }

        private static IEnumerator Play_inside()
        {
            yield return FishBoot();
            yield return 14f;
            bool low = System.Environment.GetEnvironmentVariable("INSIDE_LOW") == "1";
            GraphicsProfileManager.Instance.ApplyTier(low ? GraphicsTier.Low : GraphicsTier.Medium, false);
            Object.FindAnyObjectByType<DayNightCycle>().SetTimeOfDay(13f);
            var zones = Object.FindObjectsByType<InteriorZone>(FindObjectsInactive.Include).OrderBy(z => z.transform.position.x).ThenBy(z => z.transform.position.z).ToList();
            Note("zones " + zones.Count);
            var tiles = new List<Texture2D>(); int sheet = 0;
            void Flush()
            {
                if (tiles.Count == 0) return;
                int rows = Mathf.CeilToInt(tiles.Count / 5f); var s = new Texture2D(2000, rows * 225, TextureFormat.RGB24, false);
                for (int i = 0; i < tiles.Count; i++) s.SetPixels(i % 5 * 400, (rows - 1 - i / 5) * 225, 400, 225, tiles[i].GetPixels());
                File.WriteAllBytes($"Logs/Inside_{(low ? "low" : "med")}_{sheet++:00}.png", s.EncodeToPNG()); tiles.Clear();
            }
            int n = 0;
            var foreign = new List<string>();
            foreach (InteriorZone z in zones)
            {
                BoxCollider b = z.GetComponent<BoxCollider>(); Vector3 c = z.transform.TransformPoint(b.center); float floor = c.y - b.size.y * z.transform.lossyScale.y * .5f;
                Vector3 at = new Vector3(c.x, floor + .3f, c.z);
                Mode.FootController.TeleportTo(at, z.transform.rotation);
                yield return z.gameObject.activeInHierarchy ? .7f : 1.6f;
                Vector3 p = Mode.FootController.transform.position;
                Note($"zone sheet {sheet} row {n % 7} : {z.transform.parent?.name}/{z.name} at {c:0.0} size {b.size:0.0} player {p:0.0} inside {z.IsPlayerInside}"); n++;
                // Street furniture standing inside a room.
                Bounds room = new Bounds(c, Vector3.Scale(b.size, z.transform.lossyScale) - new Vector3(1.2f, .4f, 1.2f));
                foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                    if (r.enabled && z.transform.parent && !r.transform.IsChildOf(z.transform.parent) && room.Contains(r.bounds.center) && r.bounds.size.y > .5f && !r.transform.IsChildOf(Mode.FootController.transform))
                        foreign.Add($"{z.transform.parent.name}: {r.transform.parent?.parent?.name}/{r.transform.parent?.name}/{r.name} at {r.bounds.center:0.0} size {r.bounds.size:0.0}");
                tiles.Add(InsideTile(null, 0));
                for (int k = 0; k < 4; k++) tiles.Add(InsideTile(p + Vector3.up * 1.6f, 45f + k * 90f));
                if (tiles.Count >= 35) Flush();
            }
            Flush();
            foreach (string f in foreign.Distinct()) Note("in room " + f);
        }
    }
}
#endif
