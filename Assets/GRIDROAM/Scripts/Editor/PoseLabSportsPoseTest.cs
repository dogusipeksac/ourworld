#if UNITY_EDITOR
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
    /// Renders every procedural SportAnimKind on a Mixamo-skinned NPC at 4 phases (side + front views) to PNG.
    /// -batchmode -executeMethod OurWorld.EditorTools.PoseLabSportsPoseTest.RunBatch -poseLabOut /path [-poseLabKinds 1,3,10]  (no -quit)
    /// </summary>
    [InitializeOnLoad]
    public static class PoseLabSportsPoseTest
    {
        private const string FlagKey = "PoseLab.SportsPose";
        private const string OutKey = "PoseLab.SportsOut";
        private const string KindsKey = "PoseLab.SportsKinds";
        private static readonly float[] Phases = { 0.14f, 0.28f, 0.42f, 0.58f, 0.80f };
        private static float Duration = 1.0f;
        private static float GameDuration(SportAnimKind k)
        {
            switch (k)
            {
                case SportAnimKind.SoccerKick: return 0.50f;
                case SportAnimKind.SoccerSteal: return 0.42f;
                case SportAnimKind.BasketballJumpShot: return 0.74f;
                case SportAnimKind.BasketballPass: return 0.42f;
                case SportAnimKind.VolleyballBump: return 0.48f;
                case SportAnimKind.VolleyballSpike: return 0.64f;
                case SportAnimKind.SoccerFeint: return 0.42f;
                case SportAnimKind.SoccerSlideTackle: return 0.54f;
                case SportAnimKind.GoalkeeperDive: return 0.95f;
                case SportAnimKind.VolleyballBlock: return 0.60f;
                case SportAnimKind.VolleyballDiveSave: return 0.52f;
                case SportAnimKind.SwimDiveStart: return 0.6f;
                case SportAnimKind.SwimFlipTurn: return 0.5f;
                default: return 0.66f;
            }
        }

        private static ProceduralHumanoid _hum;
        private static Camera _cam;
        private static readonly List<SportAnimKind> Kinds = new List<SportAnimKind>();
        private static int _kindIdx;
        private static int _phaseIdx;
        private static float _kindStart;
        private static int _frame;
        private static Texture2D _sheet;
        private static readonly List<string> Log = new List<string>();

        static PoseLabSportsPoseTest()
        {
            if (!SessionState.GetBool(FlagKey, false)) return;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        public static void RunBatch()
        {
            string outDir = Arg("-poseLabOut") ?? Path.Combine(Application.dataPath, "../Temp/PoseLab");
            Directory.CreateDirectory(outDir);
            SessionState.SetString(OutKey, outDir);
            SessionState.SetString(KindsKey, Arg("-poseLabKinds") ?? "");
            SessionState.SetBool(FlagKey, true);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(FlagKey, false)) return;
            SessionState.SetBool(FlagKey, false);
            Kinds.Clear();
            string ks = SessionState.GetString(KindsKey, "");
            if (string.IsNullOrEmpty(ks))
            {
                for (int i = 1; i <= 15; i++) Kinds.Add((SportAnimKind)i);
            }
            else
            {
                foreach (string p in ks.Split(',')) if (int.TryParse(p, out int k)) Kinds.Add((SportAnimKind)k);
            }
            _frame = 0;
            _kindIdx = -1;
            Time.captureFramerate = 120;
            EditorApplication.update += Drive;
        }

        private static void BuildStage()
        {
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

            GameObject camGo = new GameObject("Cam");
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.78f, 0.84f, 0.9f);
            _cam.fieldOfView = 40f;

            _hum = ProceduralHumanoid.Build(null, Mat(new Color(0.86f, 0.66f, 0.52f)), Mat(new Color(0.25f, 0.42f, 0.78f)),
                Mat(new Color(0.2f, 0.2f, 0.24f)), Mat(new Color(0.75f, 0.2f, 0.15f)), Mat(new Color(0.12f, 0.08f, 0.05f)));
            _hum.name = "PoseLab Sports Citizen";
            MixamoNpcSkin.TryAttach(_hum, CharacterArchetype.CasualMale, Color.white, leatherCoat: false);
            foreach (Animator a in _hum.GetComponentsInChildren<Animator>(true)) a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (SkinnedMeshRenderer smr in _hum.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
        }

        private static void Drive()
        {
            try
            {
                _frame++;
                if (_frame == 1) { BuildStage(); return; }
                if (_frame < 50) return; // settle idle
                string outDir = SessionState.GetString(OutKey, ".");

                if (_kindIdx < 0 || _phaseIdx >= Phases.Length)
                {
                    if (_kindIdx >= 0 && _sheet != null)
                    {
                        _sheet.Apply();
                        File.WriteAllBytes(Path.Combine(outDir, $"sport_{(int)Kinds[_kindIdx]:00}_{Kinds[_kindIdx]}.png"), _sheet.EncodeToPNG());
                        UnityEngine.Object.Destroy(_sheet);
                        _sheet = null;
                    }
                    // let it recover between kinds
                    if (_kindIdx >= 0 && Time.time - _kindStart < Duration + 0.6f) return;
                    _kindIdx++;
                    if (_kindIdx >= Kinds.Count) { Finish(0); return; }
                    _phaseIdx = 0;
                    _hum.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    Duration = GameDuration(Kinds[_kindIdx]);
                    _hum.PlaySportAnim(Kinds[_kindIdx], Duration, 1f);
                    _kindStart = Time.time;
                    _sheet = new Texture2D(W * Phases.Length, H * 2, TextureFormat.RGB24, false);
                    return;
                }

                float sn = (Time.time - _kindStart) / Duration;
                if (sn >= Phases[_phaseIdx])
                {
                    Shot(_phaseIdx);
                    Animator a = _hum.GetComponentInChildren<Animator>();
                    Transform hips = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.Hips) : null;
                    Log.Add($"{Kinds[_kindIdx]} sn={sn:F2} procLegs={_hum.NeedsLowerBodyProceduralRetarget(false)} hips={(hips != null ? hips.position.ToString("F2") : "-")}");
                    _phaseIdx++;
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[PoseLabSports] " + e);
                Finish(1);
            }
        }

        private const int W = 300, H = 380;

        private static void Shot(int col)
        {
            Vector3 focus = _hum.transform.position + new Vector3(0f, 1.0f, 0f);
            Vector3[] eyes = { new Vector3(4.3f, 0.2f, 0.7f), new Vector3(-1.8f, 0.3f, 4.0f) };
            for (int v = 0; v < 2; v++)
            {
                _cam.transform.position = focus + eyes[v];
                _cam.transform.LookAt(focus);
                RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                _cam.targetTexture = rt;
                _cam.Render();
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                _sheet.SetPixels(col * W, (1 - v) * H, W, H, tex.GetPixels());
                _cam.targetTexture = null;
                RenderTexture.active = null;
                UnityEngine.Object.Destroy(rt);
                UnityEngine.Object.Destroy(tex);
            }
        }

        private static void Finish(int code)
        {
            EditorApplication.update -= Drive;
            Time.captureFramerate = 0;
            Debug.Log("[PoseLabSports] RESULT\n" + string.Join("\n", Log));
            EditorApplication.Exit(code);
        }

        private static string Arg(string name)
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
#endif
