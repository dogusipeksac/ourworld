using System;
using System.Collections.Generic;
using System.IO;
using OurWorld.Player;
using OurWorld.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// Headless pose preview: builds a procedural humanoid in an empty scene, drives a pose/animation state,
    /// ticks it and renders side + front views to PNG.
    /// -executeMethod OurWorld.EditorTools.PoseLabCapture.CaptureBatch -poseLabSet prayer -poseLabOut /path
    /// </summary>
    public static class PoseLabCapture
    {
        private const float Dt = 1f / 60f;

        private struct Shot
        {
            public string Name;
            public Action<ProceduralHumanoid> Setup;
            public float Seconds;
        }

        public static void CaptureBatch()
        {
            int code = 0;
            try
            {
                string set = Arg("-poseLabSet") ?? "prayer";
                string outDir = Arg("-poseLabOut") ?? Path.Combine(Application.dataPath, "../Temp/PoseLab");
                Directory.CreateDirectory(outDir);
                Run(set, outDir);
            }
            catch (Exception e)
            {
                Debug.LogError("[PoseLab] " + e);
                code = 1;
            }
            finally
            {
                EditorApplication.Exit(code);
            }
        }

        private static string Arg(string name)
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
            {
                if (a[i] == name) return a[i + 1];
            }
            return null;
        }

        private static void Run(string set, string outDir)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material Mat(Color c)
            {
                Material m = new Material(lit);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                m.color = c;
                return m;
            }

            GameObject sun = new GameObject("Sun");
            Light l = sun.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.25f;
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 2f;
            ground.GetComponent<Renderer>().sharedMaterial = Mat(new Color(0.18f, 0.45f, 0.30f));
            for (int i = -4; i <= 4; i++)
            {
                GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                line.transform.position = new Vector3(0.6f, 0.002f, i * 0.25f);
                line.transform.localScale = new Vector3(0.02f, 0.004f, 0.02f);
                line.GetComponent<Renderer>().sharedMaterial = Mat(i == 0 ? Color.red : Color.white);
            }

            Material skin = Mat(new Color(0.86f, 0.66f, 0.52f));
            Material shirt = Mat(new Color(0.25f, 0.42f, 0.78f));
            Material pants = Mat(new Color(0.20f, 0.20f, 0.24f));
            Material shoes = Mat(new Color(0.75f, 0.2f, 0.15f));
            Material hair = Mat(new Color(0.12f, 0.08f, 0.05f));

            GameObject camGo = new GameObject("Cam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.78f, 0.84f, 0.9f);
            cam.fieldOfView = 34f;

            if (set == "grips") CheckGrips(cam, outDir);
            List<Shot> shots = BuildShots(set);
            foreach (Shot shot in shots)
            {
                ProceduralHumanoid hum = ProceduralHumanoid.Build(null, skin, shirt, pants, shoes, hair);
                hum.transform.position = Vector3.zero;
                hum.transform.rotation = Quaternion.identity;
                GameObject prop = null;
                if (set == "motorcycle" || set == "bicycle")
                {
                    prop = BuildRideable(set, hum, shot);
                }
                shot.Setup?.Invoke(hum);
                int frames = Mathf.Max(1, Mathf.RoundToInt(shot.Seconds / Dt));
                for (int f = 0; f < frames; f++)
                {
                    if (prop != null) DriveRideable(set, hum, prop, shot);
                    StepPending(Dt);
                    hum.TickPose(Dt);
                }
                RenderViews(cam, Path.Combine(outDir, set + "_" + shot.Name + ".png"));
                UnityEngine.Object.DestroyImmediate(hum.gameObject);
                if (prop != null) UnityEngine.Object.DestroyImmediate(prop);
            }
        }

        // Batch-only pose regression. Exercise the imported avatars, not just a synthetic two-link chain.
        private static void CheckGrips(Camera camera, string directory)
        {
            const string folder = "Assets/GRIDROAM/Art/Mixamo/";
            var paths = new List<string> { folder + "Remy.fbx" };
            foreach (string dir in Directory.GetDirectories(folder + "NPC"))
            {
                string path = dir + "/" + Path.GetFileName(dir) + ".fbx";
                if (File.Exists(path)) paths.Add(path);
            }
            int failed = 0;
            foreach (string path in paths)
            {
                var skin = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                var anim = skin.GetComponentInChildren<Animator>();
                if (!anim || !anim.isHuman) throw new InvalidOperationException(path);
                anim.Rebind();
                Transform Bone(HumanBodyBones bone) => anim.GetBoneTransform(bone);
                skin.transform.localScale *= 0.95f / Bone(HumanBodyBones.Hips).position.y;
                var hum = ProceduralHumanoid.Build(null, null, null, null, null, null);
                foreach (var mesh in hum.GetComponentsInChildren<Renderer>()) mesh.enabled = false;
                var retarget = skin.AddComponent<MixamoPoseRetargeter>();
                retarget.Initialize(hum, anim, skin.transform, false);
                Vector3 Palm(HumanBodyBones wrist, HumanBodyBones knuckle) =>
                    Vector3.Lerp(Bone(wrist).position, Bone(knuckle).position, 0.7f);
                float worst = 0;
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.localScale = new Vector3(0.42f, 0.18f, 0.18f);
                for (int i = 0; i < 90; i++)
                {
                    Vector3 center = new Vector3(0, 1.20f + 0.075f * Mathf.Sin(i * 0.12f), 0.32f);
                    box.transform.position = center;
                    Vector3 left = center - Vector3.right * 0.21f, right = center + Vector3.right * 0.21f;
                    hum.SetDualHandAction(true, left, right, 1f, 1f);
                    hum.TickPose(Dt);
                    retarget.PreviewPose(Dt);
                    if (i < 15) continue;
                    float l = Vector3.Distance(left, Palm(HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal));
                    float r = Vector3.Distance(right, Palm(HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal));
                    worst = Mathf.Max(worst, Mathf.Max(l, r));
                }
                Debug.Log($"[GripTest] {path} max gap {worst:F6} m");
                if (!(worst < 0.01f)) failed++;
                RenderViews(camera, Path.Combine(directory, Path.GetFileNameWithoutExtension(path) + ".png"));
                UnityEngine.Object.DestroyImmediate(box);
                UnityEngine.Object.DestroyImmediate(skin);
                UnityEngine.Object.DestroyImmediate(hum.gameObject);
            }
            if (failed != 0) throw new InvalidOperationException($"Palm contact failed on {failed} avatars");
        }

        private static GameObject BuildRideable(string set, ProceduralHumanoid hum, Shot shot)
        {
            GameObject root = new GameObject("Ride");
            Transform visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            GameObject fbx = OurWorldModelLibrary.InstantiateModel(set == "motorcycle" ? "OW_Motorcycle" : "OW_Bicycle", visual, Vector3.zero, Quaternion.identity);
            if (fbx == null) Debug.LogError("[PoseLab] model missing");
            Transform fork = OurWorldModelLibrary.FindPart(fbx.transform, "Fork");
            Transform crank = OurWorldModelLibrary.FindPart(fbx.transform, "Crank");
            root.AddComponent<RideRefs>().Set(visual, fork, crank);
            return root;
        }

        private sealed class RideRefs : MonoBehaviour
        {
            public Transform Visual, Fork, Crank;
            public void Set(Transform v, Transform f, Transform c) { Visual = v; Fork = f; Crank = c; }
        }

        private static void DriveRideable(string set, ProceduralHumanoid hum, GameObject prop, Shot shot)
        {
            RideRefs r = prop.GetComponent<RideRefs>();
            hum.transform.SetPositionAndRotation(r.Visual.position, r.Visual.rotation);
            float steer = shot.Name.Contains("steer") ? 0.8f : 0f;
            if (r.Fork != null) r.Fork.localRotation = Quaternion.Euler(0f, steer * 20f, 0f);
            if (set == "motorcycle")
            {
                hum.SetMotorcyclePose(
                    r.Visual.TransformPoint(new Vector3(-0.235f, 0.355f, -0.12f)),
                    r.Visual.TransformPoint(new Vector3(0.235f, 0.355f, -0.12f)),
                    r.Fork.TransformPoint(new Vector3(-0.35f, 0.695f, -0.345f)),
                    r.Fork.TransformPoint(new Vector3(0.35f, 0.695f, -0.345f)), 1f, 1f, steer, 0f);
            }
            else
            {
                Vector3 lp = r.Crank.TransformPoint(new Vector3(-0.16f, 0f, -0.15f));
                Vector3 rp = r.Crank.TransformPoint(new Vector3(0.16f, 0f, 0.15f));
                hum.SetCycling(true, lp, rp,
                    r.Fork.TransformPoint(new Vector3(-0.24f, 0.69f, -0.18f)),
                    r.Fork.TransformPoint(new Vector3(0.24f, 0.69f, -0.18f)), 1f, 1f, steer, 0f);
            }
        }

        private static List<Shot> BuildShots(string set)
        {
            List<Shot> s = new List<Shot>();
            switch (set)
            {
                case "grips":
                    foreach (float speed in new[] { 2.25f, 4.25f, 7f })
                        for (int i = 0; i < 4; i++)
                            s.Add(new Shot { Name = $"stride_{speed}_{i}", Seconds = 1f + i * 0.075f,
                                Setup = h => h.SetLocomotion(speed, true, 0f, Vector3.forward) });
                    break;
                case "prayer":
                    int[] stages = { 5, 1, 2, 6, 3, 4, 7, 8 };
                    string[] names = { "1_tekbir", "2_kiyam", "3_ruku", "4_kavme", "5_secde", "6_celse", "7_tahiyyat", "8_selam" };
                    for (int i = 0; i < stages.Length; i++)
                    {
                        int st = stages[i];
                        s.Add(new Shot
                        {
                            Name = names[i],
                            Seconds = 2.5f,
                            Setup = h =>
                            {
                                if (st == 8) h.SetPrayerPose(4, 64f);
                                else if (st == 7) h.SetPrayerPose(4, 0f);
                                else h.SetPrayerPose(st, 0f);
                            }
                        });
                    }
                    break;
                case "motorcycle":
                case "bicycle":
                    s.Add(new Shot { Name = "ride", Seconds = 1.5f });
                    s.Add(new Shot { Name = "ride_steer", Seconds = 1.5f });
                    break;
                default:
                    AddSport(s, set);
                    break;
            }
            return s;
        }

        private static void AddSport(List<Shot> s, string set)
        {
            SportAnimKind[] kinds;
            if (set == "football") kinds = new[] { SportAnimKind.SoccerKick, SportAnimKind.SoccerSteal, SportAnimKind.SoccerSlideTackle, SportAnimKind.SoccerFeint, SportAnimKind.GoalkeeperDive };
            else if (set == "basketball") kinds = new[] { SportAnimKind.BasketballJumpShot, SportAnimKind.BasketballPass };
            else if (set == "volleyball") kinds = new[] { SportAnimKind.VolleyballBump, SportAnimKind.VolleyballSpike, SportAnimKind.VolleyballBlock, SportAnimKind.VolleyballDiveSave, SportAnimKind.VolleyballTip };
            else if (set == "misc") kinds = new[] { SportAnimKind.VictoryJump, SportAnimKind.SwimDiveStart, SportAnimKind.SwimFlipTurn };
            else kinds = new SportAnimKind[0];

            float[] fractions = { 0.2f, 0.45f, 0.7f, 0.95f };
            foreach (SportAnimKind k in kinds)
            {
                const float dur = 0.6f;
                foreach (float f in fractions)
                {
                    SportAnimKind kind = k;
                    s.Add(new Shot
                    {
                        Name = kind + "_" + Mathf.RoundToInt(f * 100f),
                        Seconds = 0.5f,
                        Setup = h => h.SetLocomotion(0f, true, 0f)
                    });
                    int idx = s.Count - 1;
                    Shot sh = s[idx];
                    float settle = 0.5f;
                    sh.Seconds = settle + dur * f;
                    sh.Setup = h =>
                    {
                        h.SetLocomotion(0f, true, 0f);
                        PendingSport.Add(h, kind, dur, settle);
                    };
                    s[idx] = sh;
                }
            }

            if (set == "roll")
            {
                foreach (float f in fractions)
                {
                    float frac = f;
                    s.Add(new Shot
                    {
                        Name = "DodgeRoll_" + Mathf.RoundToInt(frac * 100f),
                        Seconds = 0.5f + 0.48f * frac,
                        Setup = h => { h.SetLocomotion(0f, true, 0f); PendingRoll.Add(h, 0.5f); }
                    });
                }
            }
        }

        // Starts one-shot animations after an idle settle period, from inside the tick loop.
        private sealed class PendingSport : MonoBehaviour
        {
            private SportAnimKind _kind;
            private float _dur, _delay;
            public static void Add(ProceduralHumanoid h, SportAnimKind k, float dur, float delay)
            {
                PendingSport p = h.gameObject.AddComponent<PendingSport>();
                p._kind = k; p._dur = dur; p._delay = delay;
                h.SetLocomotion(0f, true, 0f);
                EditorTick.Register(p);
            }
            public void Step(float dt)
            {
                if (_delay < 0f) return;
                _delay -= dt;
                if (_delay <= 0f) { GetComponent<ProceduralHumanoid>().PlaySportAnim(_kind, _dur); _delay = -1f; }
            }
        }

        private sealed class PendingRoll : MonoBehaviour
        {
            private float _delay;
            public static void Add(ProceduralHumanoid h, float delay)
            {
                PendingRoll p = h.gameObject.AddComponent<PendingRoll>();
                p._delay = delay;
                EditorTick.Register(p);
            }
            public void Step(float dt)
            {
                if (_delay < 0f) return;
                _delay -= dt;
                if (_delay <= 0f) { GetComponent<ProceduralHumanoid>().PlayDodgeRoll(0.48f); _delay = -1f; }
            }
        }

        private static class EditorTick
        {
            public static readonly List<MonoBehaviour> Items = new List<MonoBehaviour>();
            public static void Register(MonoBehaviour m) { Items.Add(m); }
        }

        private static void RenderViews(Camera cam, string path)
        {
            // Advance any pending one-shots is handled in TickAll; render: side (from +X), front (from +Z), 3/4.
            const int w = 560, h = 640;
            Texture2D outTex = new Texture2D(w * 3, h, TextureFormat.RGB24, false);
            Vector3 focus = new Vector3(0f, 0.75f, 0.15f);
            Vector3[] eyes = { new Vector3(3.6f, 0.95f, 0.15f), new Vector3(0f, 0.95f, 3.7f), new Vector3(-2.4f, 2.1f, -2.4f) };
            for (int v = 0; v < 3; v++)
            {
                cam.transform.position = eyes[v];
                cam.transform.LookAt(focus);
                RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                outTex.SetPixels(v * w, 0, w, h, tex.GetPixels());
                cam.targetTexture = null;
                RenderTexture.active = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }
            outTex.Apply();
            File.WriteAllBytes(path, outTex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(outTex);
            Debug.Log("[PoseLab] saved " + path);
        }

        internal static void StepPending(float dt)
        {
            for (int i = EditorTick.Items.Count - 1; i >= 0; i--)
            {
                MonoBehaviour m = EditorTick.Items[i];
                if (m == null) { EditorTick.Items.RemoveAt(i); continue; }
                if (m is PendingSport ps) ps.Step(dt);
                else if (m is PendingRoll pr) pr.Step(dt);
            }
        }
    }
}
