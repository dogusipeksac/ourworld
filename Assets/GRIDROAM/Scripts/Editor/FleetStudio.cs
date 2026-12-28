using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using OurWorld.Vehicle;
using System.IO;
using System.Linq;

namespace OurWorld.Editor
{
    public static class FleetStudio
    {
        public static void Capture()
        {
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            string path = Path.GetFullPath("Logs/Fleet");
            Directory.CreateDirectory(path);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.32f, .37f, .43f);
            camera.fieldOfView = 29;
            camera.farClipPlane = 450f;
            var rt = new RenderTexture(880, 540, 24); camera.targetTexture = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.white * .69f;
            void Light(Vector3 angle, float power)
            {
                var light = new GameObject("Studio").AddComponent<Light>();
                light.type = LightType.Directional; light.intensity = power;
                light.transform.rotation = Quaternion.Euler(angle); light.shadows = LightShadows.Soft;
            }
            Light(new Vector3(53, 221, 0), 2.1f); Light(new Vector3(24, 54, 0), 1.35f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 45;
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(.34f, .36f, .4f) };
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            void Check(GameObject car, string label, float scale, float? lookY = null)
            {
                var lod = car.GetComponent<LODGroup>();
                int last = int.MaxValue;
                foreach (var level in lod.GetLODs())
                {
                    int count = level.renderers.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3);
                    Debug.Log($"Fleet {label} {count} triangles, {level.renderers.Length} renderers");
                    if (count >= last || count <= 0) throw new System.Exception(label + " LOD order");
                    last = count;
                }
                float targetY = lookY ?? (scale < 1 ? .636f : .78f);
                foreach (var pos in new[] { new Vector3(5.1f, 2.48f, 5.13f), new Vector3(-6.46f, 1.76f, -4.38f) })
                {
                    camera.transform.position = pos * scale;
                    camera.transform.LookAt(new Vector3(0, targetY, 0));
                    camera.Render(); RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    File.WriteAllBytes(Path.Combine(path, label + (pos.x > 0 ? "Front" : "Rear") + ".png"), tex.EncodeToPNG());
                    RenderTexture.active = null;
                }
                Object.DestroyImmediate(car);
            }
            foreach (CoachStyle style in System.Enum.GetValues(typeof(CoachStyle)))
                Check(VehicleRig.Display(null, style, Vector3.zero, Quaternion.identity), style.ToString(), 1);
            foreach (CycleStyle style in System.Enum.GetValues(typeof(CycleStyle)))
                Check(VehicleRig.TwoWheeler(null, style, 0, new Color(.75f, .077f, .031f)).gameObject, style.ToString(), .59f);
            Check(VehicleRig.Commercial(null, "Tractor", new Color(.74f, .076f, .036f)), "Tractor", 1.17f);

            // Studio waterline surface for all 8 Blender 5.3 Marine ships & boats
            floorMat.color = new Color(.14f, .25f, .35f);
            Color[] marinePaints =
            {
                new Color(.68f, .14f, .10f), // Speedboat (Riva mahogany/crimson)
                new Color(.16f, .42f, .62f), // Skiff (coastal Aegean blue)
                new Color(.11f, .30f, .54f), // Sailboat (deep marina navy-blue)
                new Color(.16f, .38f, .34f), // Trawler (Marmara sea-green)
                new Color(.90f, .92f, .95f), // Yacht (Italian pearl white)
                new Color(.42f, .20f, .11f), // Gulet (Bodrum mahogany)
                new Color(.10f, .17f, .29f), // Ferry (Şehir Hatları navy/white/yellow)
                new Color(.14f, .24f, .36f), // Cargo (Bosphorus merchant slate-navy)
            };
            foreach (MarineStyle mStyle in System.Enum.GetValues(typeof(MarineStyle)))
            {
                var spec = MarineSpec.Of(mStyle);
                var shipGo = VehicleRig.Marine(null, mStyle, marinePaints[(int)mStyle % marinePaints.Length]).gameObject;
                float mScale = Mathf.Max(1.05f, spec.length * 0.175f, spec.airDraft * 0.32f);
                float mLookY = Mathf.Clamp(spec.airDraft * 0.42f, 0.45f, 5.8f);
                Check(shipGo, "Marine_" + mStyle, mScale, mLookY);
            }
            foreach (var e in ShaderUtil.GetShaderMessages(Resources.Load<Shader>("Automotive/Coachwork")))
                Debug.Log("Coach shader " + e.message);
            Debug.Log("Fleet complete");
        }
    }
}
