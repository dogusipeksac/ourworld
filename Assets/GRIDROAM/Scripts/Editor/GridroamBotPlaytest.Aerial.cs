#if UNITY_EDITOR
using System.Collections;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        /// <summary>-botMode aerial: straight-down pictures of the map, -botTile metres each; everything that culls by distance is loaded around each tile first.</summary>
        private static IEnumerator Play_aerial()
        {
            yield return FishBoot();
            float tile = float.Parse(Arg("-botTile", "160"), System.Globalization.CultureInfo.InvariantCulture);
            string[] box = Arg("-botBox", "-1000,-440,450,440").Split(',');
            float F(int i) => float.Parse(box[i], System.Globalization.CultureInfo.InvariantCulture);
            var go = new GameObject("AerialCamera"); Camera cam = go.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = tile * .5f; cam.aspect = 1f; cam.nearClipPlane = 1f; cam.farClipPlane = 260f; cam.enabled = false;
            var rt = new RenderTexture(1024, 1024, 24); var tex = new Texture2D(1024, 1024, TextureFormat.RGB24, false); cam.targetTexture = rt;
            RenderSettings.fog = false;
            for (float x = F(0) + tile * .5f; x < F(2); x += tile)
                for (float z = F(1) + tile * .5f; z < F(3); z += tile)
                {
                    PlacePlayer(Ground(new Vector3(x, 0f, z)) + Vector3.up * .3f);
                    yield return 1.6f;
                    RenderSettings.fog = false;
                    go.transform.SetPositionAndRotation(new Vector3(x, 200f, z), Quaternion.Euler(90f, 0f, 0f));
                    cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0); tex.Apply(); RenderTexture.active = null;
                    System.IO.Directory.CreateDirectory("Logs/Aerial");
                    System.IO.File.WriteAllBytes($"Logs/Aerial/{x:0}_{z:0}.jpg", tex.EncodeToJPG(88));
                }
            Note("aerial complete");
        }
    }
}
#endif
