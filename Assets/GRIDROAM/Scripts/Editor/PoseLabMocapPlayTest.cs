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
    /// Play-mode smoke test for <see cref="MixamoActionClipPlayer"/>: a Mixamo-skinned NPC plays a mocap action clip
    /// (or the procedural fallback when no clip exists) and side/front/3-4 views are rendered to PNG.
    /// When no MixamoActionClipLibrary exists yet, a temporary one maps Remy@Punching -> SoccerKick and
    /// Remy@DiveRoll -> DodgeRoll and is deleted afterwards.
    /// -batchmode -executeMethod OurWorld.EditorTools.PoseLabMocapPlayTest.RunBatch -poseLabOut /path   (no -quit)
    /// </summary>
    [InitializeOnLoad]
    public static class PoseLabMocapPlayTest
    {
        private const string FlagKey = "PoseLab.MocapPlay";
        private const string OutKey = "PoseLab.MocapOut";
        private const string TempKey = "PoseLab.MocapTempLib";
        private const string LibPath = "Assets/GRIDROAM/Resources/" + MixamoActionClipLibrary.ResourcePath + ".asset";

        private static float _t0;
        private static ProceduralHumanoid _hum;
        private static Camera _cam;
        private static int _step;
        private static readonly List<string> Log = new List<string>();

        static PoseLabMocapPlayTest()
        {
            if (!SessionState.GetBool(FlagKey, false)) return;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        public static void RunBatch()
        {
            string outDir = Arg("-poseLabOut") ?? Path.Combine(Application.dataPath, "../Temp/PoseLab");
            Directory.CreateDirectory(outDir);
            SessionState.SetString(OutKey, outDir);

            bool temp = false;
            if (AssetDatabase.LoadAssetAtPath<MixamoActionClipLibrary>(LibPath) == null)
            {
                var lib = ScriptableObject.CreateInstance<MixamoActionClipLibrary>();
                lib.entries.Add(new MixamoActionClipLibrary.Entry { key = "SoccerKick", clip = LoadClip("Assets/GRIDROAM/Art/Mixamo/Remy@Punching.fbx"), maxSpeed = 1.9f });
                lib.entries.Add(new MixamoActionClipLibrary.Entry { key = MixamoActionClipLibrary.RollKey, clip = LoadClip("Assets/GRIDROAM/Art/Mixamo/Remy@DiveRoll.fbx"), minSpeed = 0.9f, maxSpeed = 2.6f, fadeIn = 0.05f, fadeOut = 0.14f });
                Directory.CreateDirectory(Path.GetDirectoryName(LibPath));
                AssetDatabase.CreateAsset(lib, LibPath);
                AssetDatabase.SaveAssets();
                temp = true;
            }
            SessionState.SetBool(TempKey, temp);
            SessionState.SetBool(FlagKey, true);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.EnterPlaymode();
        }

        private static AnimationClip LoadClip(string path)
        {
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (o is AnimationClip c && !c.name.StartsWith("__preview__", StringComparison.Ordinal)) return c;
            }
            return null;
        }

        private static void OnPlayModeChanged(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(FlagKey, false)) return;
            SessionState.SetBool(FlagKey, false);
            _step = 0;
            _t0 = -1f;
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
            _cam.fieldOfView = 34f;
            _cam.transform.position = new Vector3(0f, 1.0f, 3.7f);
            _cam.transform.LookAt(new Vector3(0f, 0.8f, 0f));

            _hum = ProceduralHumanoid.Build(null, Mat(new Color(0.86f, 0.66f, 0.52f)), Mat(new Color(0.25f, 0.42f, 0.78f)),
                Mat(new Color(0.2f, 0.2f, 0.24f)), Mat(new Color(0.75f, 0.2f, 0.15f)), Mat(new Color(0.12f, 0.08f, 0.05f)));
            _hum.name = "PoseLab Test Citizen";
            MixamoNpcSkin.TryAttach(_hum, CharacterArchetype.CasualMale, Color.white, leatherCoat: false);
            // Headless batchmode has no visible game view: never cull the test character's animation/skinning
            foreach (Animator a in _hum.GetComponentsInChildren<Animator>(true)) a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (SkinnedMeshRenderer smr in _hum.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
        }

        private static void Drive()
        {
            try
            {
                if (_t0 < 0f)
                {
                    BuildStage();
                    _t0 = Time.time;
                    Log.Add("skin=" + (_hum.GetComponent<MixamoNpcSkin>() != null) + " actionPlayer=" + (_hum.ActionClips != null));
                    return;
                }
                float t = Time.time - _t0;
                string outDir = SessionState.GetString(OutKey, ".");

                switch (_step)
                {
                    case 0 when t > 1.0f: Shot(outDir, "idle"); _step++; break;
                    case 1 when t > 1.2f: _hum.PlaySportAnim(SportAnimKind.SoccerKick, 0.8f); Probe("kick_start"); _step++; break;
                    case 2 when t > 1.55f: Probe("kick_mid"); Shot(outDir, "kick_mid"); _step++; break;
                    case 3 when t > 3.0f: Probe("after_kick"); Shot(outDir, "after_kick"); _step++; break;
                    case 4 when t > 3.2f: _hum.PlayDodgeRoll(0.48f); Probe("roll_start"); _step++; break;
                    case 5 when t > 3.42f: Probe("roll_mid"); Shot(outDir, "roll_mid"); _step++; break;
                    case 6 when t > 4.4f: _hum.PlaySportAnim(SportAnimKind.GoalkeeperDive, 0.95f, -1f); Probe("gk_start"); _step++; break;
                    case 7 when t > 4.85f: Probe("gk_mid (procedural fallback)"); Shot(outDir, "gk_mid"); _step++; break;
                    case 8 when t > 6.0f: Finish(0); break;
                }
                if (t > 20f) Finish(2);
            }
            catch (Exception e)
            {
                Debug.LogError("[PoseLabMocap] " + e);
                Finish(1);
            }
        }

        private static void Probe(string label)
        {
            Animator a = _hum.GetComponentInChildren<Animator>();
            Transform rh = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.RightHand) : null;
            Transform hips = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.Hips) : null;
            Log.Add($"{label}: mocap={_hum.MocapActionPlaying} procLegs={_hum.NeedsLowerBodyProceduralRetarget(false)} " +
                    $"rHand={(rh != null ? rh.position.ToString("F2") : "-")} hips={(hips != null ? hips.position.ToString("F2") : "-")} " +
                    $"hipsRot={(hips != null ? hips.rotation.eulerAngles.ToString("F0") : "-")}");
        }

        private static void Shot(string outDir, string name)
        {
            const int w = 480, h = 560;
            Texture2D outTex = new Texture2D(w * 3, h, TextureFormat.RGB24, false);
            Vector3 focus = _hum.transform.position + new Vector3(0f, 0.8f, 0f);
            Vector3[] eyes = { new Vector3(3.6f, 1.0f, 0f), new Vector3(0f, 1.0f, 3.7f), new Vector3(-2.4f, 2.1f, -2.4f) };
            for (int v = 0; v < 3; v++)
            {
                _cam.transform.position = focus + eyes[v] - new Vector3(0f, 0.8f, 0f);
                _cam.transform.LookAt(focus);
                RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                _cam.targetTexture = rt;
                _cam.Render();
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                outTex.SetPixels(v * w, 0, w, h, tex.GetPixels());
                _cam.targetTexture = null;
                RenderTexture.active = null;
                UnityEngine.Object.Destroy(rt);
                UnityEngine.Object.Destroy(tex);
            }
            outTex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, "mocap_" + name + ".png"), outTex.EncodeToPNG());
            UnityEngine.Object.Destroy(outTex);
        }

        private static void Finish(int code)
        {
            EditorApplication.update -= Drive;
            Debug.Log("[PoseLabMocap] RESULT\n" + string.Join("\n", Log));
            if (SessionState.GetBool(TempKey, false))
            {
                AssetDatabase.DeleteAsset(LibPath);
                SessionState.SetBool(TempKey, false);
            }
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
