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
        private static float _minHip, _maxHip, _maxReach;
        private static bool _failed, _finished;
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
            _worker = null;
            _frame = 0;
            _kindIdx = -1;
            Time.captureFramerate = 120;
            _finished = _failed = false;
            Log.Clear();
            new GameObject("PoseLab Capture").AddComponent<CaptureDriver>();
        }

        [DefaultExecutionOrder(1000)]
        private sealed class CaptureDriver : MonoBehaviour
        {
            private void LateUpdate() => Drive();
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
            _cam.fieldOfView = 45f;

            _hum = ProceduralHumanoid.Build(null, Mat(new Color(0.86f, 0.66f, 0.52f)), Mat(new Color(0.25f, 0.42f, 0.78f)),
                Mat(new Color(0.2f, 0.2f, 0.24f)), Mat(new Color(0.75f, 0.2f, 0.15f)), Mat(new Color(0.12f, 0.08f, 0.05f)));
            _hum.name = "PoseLab Sports Citizen";
            MixamoNpcSkin.TryAttach(_hum, CharacterArchetype.CasualMale, Color.white, leatherCoat: false);
            foreach (SkinnedMeshRenderer smr in _hum.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
        }

        // Optional Play Mode fixture. Let the real daily activity timers handle entry and release.
        private static readonly CitizenWorkPose[] Jobs = {
            CitizenWorkPose.Sweep, CitizenWorkPose.Hammer, CitizenWorkPose.Carry, CitizenWorkPose.Phone
        };
        private static TownPedestrian _worker;
        private static float _maxGap;

        private static void DriveJobs(string directory)
        {
            if (_worker == null)
            {
                _worker = new GameObject("PoseLab Worker").AddComponent<TownPedestrian>();
                _hum.transform.SetParent(_worker.transform, true);
                _worker.ConfigureSchedule(null, null, _hum);
                // The world road index also exists in an empty fixture. Work must start on a sidewalk.
                for (int i = 0; i < 100; i++)
                {
                    var point = new Vector3(i % 10, 0f, i / 10);
                    if (NpcSmartNavigation.IsOnVehicleRoadway(point, out _, out _, 0.8f)) continue;
                    _worker.transform.position = point;
                    break;
                }
            }
            if (_kindIdx < 0 || Time.time - _kindStart > 1.7f)
            {
                if (_kindIdx >= 0)
                {
                    var current = Jobs[_kindIdx];
                    var old = _worker.transform.Find("Work_" + current);
                    if (!old || old.gameObject.activeSelf || _phaseIdx != Phases.Length)
                        throw new InvalidOperationException("Missing or unreleased prop for " + current);
                    Log.Add($"[JobTest] {current} max gap {_maxGap:F4} m");
                    if (!(_maxGap < 0.025f)) _failed = true;
                    _sheet.Apply();
                    File.WriteAllBytes(Path.Combine(directory, current + ".png"), _sheet.EncodeToPNG());
                    UnityEngine.Object.Destroy(_sheet);
                }
                if (++_kindIdx >= Jobs.Length) { Finish(_failed ? 1 : 0); return; }
                _phaseIdx = 0;
                _maxGap = 0f;
                _kindStart = Time.time;
                _sheet = new Texture2D(W * Phases.Length, H * 2, TextureFormat.RGB24, false);
                if (!_worker.BeginWorkActivity(_worker.transform.position + Vector3.forward * 2f, 1.5f, Jobs[_kindIdx], null))
                    throw new InvalidOperationException("Could not begin " + Jobs[_kindIdx]);
                return;
            }

            float phase = (Time.time - _kindStart) / 1.5f;
            if (phase < 0.12f || phase >= 0.95f) return;
            var job = Jobs[_kindIdx];
            Transform prop = _worker.transform.Find("Work_" + job);
            if (!prop || !prop.gameObject.activeInHierarchy) throw new InvalidOperationException("Missing " + job);
            var anim = _hum.GetComponentInChildren<Animator>();
            Vector3 Palm(HumanBodyBones hand, HumanBodyBones finger) =>
                Vector3.Lerp(anim.GetBoneTransform(hand).position, anim.GetBoneTransform(finger).position, 0.7f);
            var right = Palm(HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal);
            Vector3 target = job == CitizenWorkPose.Sweep ? Vector3.up * 1.07f :
                job == CitizenWorkPose.Carry ? Vector3.right * 0.18f : Vector3.zero;
            _maxGap = Mathf.Max(_maxGap, Vector3.Distance(right, prop.TransformPoint(target)));
            if (job == CitizenWorkPose.Carry || job == CitizenWorkPose.Sweep)
            {
                var left = Palm(HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal);
                target = job == CitizenWorkPose.Sweep ? Vector3.up * 1.33f : Vector3.left * 0.18f;
                _maxGap = Mathf.Max(_maxGap, Vector3.Distance(left, prop.TransformPoint(target)));
            }
            if (_phaseIdx < Phases.Length && phase >= Phases[_phaseIdx]) Shot(_phaseIdx++);
        }

        private static void Drive()
        {
            try
            {
                if (_finished) return;
                _frame++;
                if (_frame == 1) { BuildStage(); return; }
                if (_frame < 50) return; // settle idle
                string outDir = SessionState.GetString(OutKey, ".");

                if (SessionState.GetString(KindsKey, "") == "jobs") { DriveJobs(outDir); return; }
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
                    if (_kindIdx >= Kinds.Count) { Finish(_failed ? 1 : 0); return; }
                    _phaseIdx = 0;
                    _minHip = float.PositiveInfinity;
                    _maxHip = _maxReach = float.NegativeInfinity;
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

                    Animator a = _hum.GetComponentInChildren<Animator>();
                    Transform hips = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.Hips) : null;
                    var bridge = _hum.GetComponentInChildren<MixamoPoseRetargeter>(true);
                    if (!hips || !bridge || !bridge.isActiveAndEnabled || !bridge.MixamoRightHand)
                        throw new InvalidOperationException($"Missing visible skeleton or retargeter for {Kinds[_kindIdx]}");
                    float height = hips.position.y;
                    float reach = bridge.MixamoRightHand.position.y - height;
                    _minHip = Mathf.Min(_minHip, height);
                    _maxHip = Mathf.Max(_maxHip, height);
                    _maxReach = Mathf.Max(_maxReach, reach);
                    Log.Add($"{Kinds[_kindIdx]} sn={sn:F2} proc={_hum.HipsPivot.position.y:F3} hips={height:F3} reach={reach:F3} blend={bridge.PreviewBlend:F2} arm={_hum.RightElbowPivot.position}");
                    if (Kinds[_kindIdx] == SportAnimKind.BasketballJumpShot && _phaseIdx == Phases.Length - 1 &&
                        (_maxHip - _minHip < 0.10f || _maxReach < 0.50f))
                    {
                        _failed = true;
                        Log.Add("FAIL: jump shot did not raise hips and shooting hand");
                    }
                    Shot(_phaseIdx);
                    if (Mathf.Abs(hips.position.y - height) > 0.005f)
                    {
                        _failed = true;
                        Log.Add($"FAIL: render overwrote hips, after={hips.position.y:F3}");
                    }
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
            if (_finished) return;
            _finished = true;
            Time.captureFramerate = 0;
            Debug.Log("[PoseLabSports] RESULT\n" + string.Join("\n", Log));
            EditorApplication.delayCall += () => EditorApplication.Exit(code);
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
