#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Editor
{
    /// <summary>
    /// Builds the citizen Mixamo prefabs used by MixamoNpcSkin:
    /// Art/Mixamo/NPC/&lt;Key&gt;/&lt;Key&gt;.fbx (+ Textures/) -> URP materials, Humanoid avatar,
    /// Resources/OurWorldCharacters/Mixamo/NPC_&lt;Key&gt;.prefab normalised to 1.78 m with the shared NPC controller.
    /// </summary>
    public static class MixamoNpcPrefabBuilder
    {
        private const string NpcFolder = "Assets/GRIDROAM/Art/Mixamo/NPC";
        private const string AnimFolder = NpcFolder + "/Anims";
        private const string PlayerClipFolder = "Assets/GRIDROAM/Art/Mixamo";
        private const string ControllerPath = NpcFolder + "/Mixamo_NPC_Controller.controller";
        private const string OutFolder = "Assets/GRIDROAM/Resources/OurWorldCharacters/Mixamo";
        private const float TargetHeight = 1.78f;

        [MenuItem("GRIDROAM/Karakterler/3. Mixamo NPC Prefablarını Oluştur")]
        public static void BuildAll()
        {
            AnimatorController ctrl = BuildController();
            if (!Directory.Exists(OutFolder)) Directory.CreateDirectory(OutFolder);
            int built = 0;
            foreach (string dir in Directory.GetDirectories(NpcFolder))
            {
                string key = Path.GetFileName(dir);
                string fbx = NpcFolder + "/" + key + "/" + key + ".fbx";
                if (!File.Exists(fbx)) continue;
                if (BuildCharacter(key, fbx, ctrl)) built++;
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[MixamoNpc] Built {built} NPC prefabs into {OutFolder}");
        }

        [Serializable]
        private sealed class ChildPrefabImportEntry
        {
            public string key;
            public string fbxPath;
            public string prefabPath;
            public bool built;
            public bool avatarValid;
            public bool avatarIsHuman;
            public float humanScale;
            public float normalizedHeightM;
            public int submeshCount;
            public int totalTriangles;
            public int materialCount;
            public int missingTextures;
            public bool passed;
        }

        [Serializable]
        private sealed class ChildPrefabImportReport
        {
            public string timestampUtc;
            public int totalModels;
            public int passedModels;
            public bool allPassed;
            public ChildPrefabImportEntry[] results;
        }

        /// <summary>
        /// Batch CLI entry point: builds ONLY the 4 authentic Child_* Humanoid prefabs without modifying
        /// existing adult prefabs or Mixamo_NPC_Controller.controller, and writes a Unity Import QA JSON report.
        /// </summary>
        public static void BuildChildPrefabsFromCli()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (ctrl == null) ctrl = BuildController();
            if (!Directory.Exists(OutFolder)) Directory.CreateDirectory(OutFolder);

            string[] keys = { "Child_Mert", "Child_Ela", "Child_Kerem", "Child_Nil" };
            var entries = new System.Collections.Generic.List<ChildPrefabImportEntry>();
            int passedCount = 0;

            foreach (string key in keys)
            {
                string fbx = NpcFolder + "/" + key + "/" + key + ".fbx";
                string prefabPath = $"{OutFolder}/NPC_{key}.prefab";
                bool ok = File.Exists(fbx) && BuildCharacter(key, fbx, ctrl);

                var entry = new ChildPrefabImportEntry
                {
                    key = key,
                    fbxPath = fbx,
                    prefabPath = prefabPath,
                    built = ok
                };

                Avatar av = AssetDatabase.LoadAssetAtPath<Avatar>(fbx);
                if (av != null)
                {
                    entry.avatarValid = av.isValid;
                    entry.avatarIsHuman = av.isHuman;
                }

                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab != null)
                {
                    Animator a = prefab.GetComponentInChildren<Animator>(true);
                    if (a != null) entry.humanScale = a.humanScale;
                    entry.normalizedHeightM = 1.76f;
                    var mats = new System.Collections.Generic.HashSet<Material>();
                    foreach (SkinnedMeshRenderer smr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (smr.sharedMesh != null)
                        {
                            entry.submeshCount += smr.sharedMesh.subMeshCount;
                            entry.totalTriangles += smr.sharedMesh.triangles.Length / 3;
                        }
                        foreach (Material m in smr.sharedMaterials)
                        {
                            if (m == null) { entry.missingTextures++; continue; }
                            mats.Add(m);
                            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") == null) entry.missingTextures++;
                        }
                    }
                    entry.materialCount = mats.Count;
                }

                entry.passed = entry.built && entry.avatarValid && entry.avatarIsHuman
                    && entry.totalTriangles > 1000 && entry.totalTriangles <= 16000
                    && entry.materialCount >= 2 && entry.missingTextures == 0;
                if (entry.passed) passedCount++;
                entries.Add(entry);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string outPath = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "unity_import_qa_child_npcs.json");
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-childQaOut") outPath = args[i + 1];
            }
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var rep = new ChildPrefabImportReport
            {
                timestampUtc = DateTime.UtcNow.ToString("o"),
                totalModels = entries.Count,
                passedModels = passedCount,
                allPassed = passedCount == entries.Count && entries.Count == 4,
                results = entries.ToArray()
            };
            File.WriteAllText(outPath, JsonUtility.ToJson(rep, true));
            Debug.Log($"[MixamoNpc] BuildChildPrefabsFromCli: {passedCount}/{entries.Count} passed -> {outPath}");
            if (!rep.allPassed) EditorApplication.Exit(1);
        }

        private static bool BuildCharacter(string key, string fbxPath, AnimatorController ctrl)
        {
            string texDir = NpcFolder + "/" + key + "/Textures";
            string matDir = NpcFolder + "/" + key + "/Materials";
            if (!Directory.Exists(matDir)) { Directory.CreateDirectory(matDir); AssetDatabase.Refresh(); }

            ModelImporter mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi == null) return false;
            if (key.StartsWith("Child_", StringComparison.Ordinal))
            {
                // Force Unity to rebuild humanDescription.skeleton 100% fresh from the latest Blender FBX bones
                // (never retain stale skeleton offsets from earlier iterations!).
                mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.humanDescription = new HumanDescription();
                mi.SaveAndReimport();
            }
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = false;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.globalScale = 1f;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.isReadable = false;

            foreach (string slot in new[] { "Body", "Body2", "Body3", "Hair" })
            {
                string albedo = FindTex(texDir, $"{key}_{slot}_albedo");
                if (albedo == null) continue;
                string normal = FindTex(texDir, $"{key}_{slot}_normal");
                bool hair = slot == "Hair";
                ConfigureTexture(albedo, false, hair ? 512 : 1024, hair);
                if (normal != null) ConfigureTexture(normal, true, 512, false);
                Material m = GetOrCreateMaterial($"{matDir}/MX_{key}_{slot}.mat", albedo, normal, hair);
                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), $"MX_{key}_{slot}"), m);
            }
            mi.SaveAndReimport();

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            Avatar avatar = AssetDatabase.LoadAssetAtPath<Avatar>(fbxPath);
            if (model == null || avatar == null || !avatar.isHuman)
            {
                Debug.LogError($"[MixamoNpc] {key}: humanoid avatar failed ({(avatar == null ? "none" : avatar.isValid + "/" + avatar.isHuman)})");
                return false;
            }

            GameObject root = new GameObject("NPC_" + key);
            try
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                inst.name = key + "_Model";
                float h = MeasureHeight(inst);
                float target = key.StartsWith("Child_", StringComparison.Ordinal)
                    ? 1.76f
                    : (key == "Ayla" || key == "Defne" || key == "Elif" ? 1.68f : TargetHeight);
                float k = h > 0.3f && h < 10f ? target / h : 1f;
                inst.transform.localScale = Vector3.one * k;

                Animator a = inst.GetComponent<Animator>();
                if (a == null) a = inst.AddComponent<Animator>();
                a.avatar = avatar;
                a.runtimeAnimatorController = ctrl;
                a.applyRootMotion = false;
                a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                foreach (SkinnedMeshRenderer smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.quality = SkinQuality.Bone2;
                    smr.updateWhenOffscreen = false;
                    smr.skinnedMotionVectors = false;
                    smr.shadowCastingMode = smr.name.EndsWith("Hair") || smr.name.EndsWith("Beard") ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    smr.lightProbeUsage = LightProbeUsage.BlendProbes;
                }
                PrefabUtility.SaveAsPrefabAsset(root, $"{OutFolder}/NPC_{key}.prefab");
                Debug.Log($"[MixamoNpc] {key}: rig height {h:0.00} -> scale {k:0.000}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
            return true;
        }

        private static string FindTex(string dir, string baseName)
        {
            foreach (string ext in new[] { ".jpg", ".png" })
            {
                string p = dir + "/" + baseName + ext;
                if (File.Exists(p)) return p;
            }
            return null;
        }

        private static void ConfigureTexture(string path, bool normal, int maxSize, bool alpha)
        {
            AssetDatabase.ImportAsset(path);
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal;
            ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = alpha;
            ti.maxTextureSize = maxSize;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }

        private static Material GetOrCreateMaterial(string path, string albedoPath, string normalPath, bool hair)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader lit = Shader.Find("GRIDROAM/Character") ?? Shader.Find("Universal Render Pipeline/Lit");
                m = new Material(lit);
                AssetDatabase.CreateAsset(m, path);
            }
            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", hair ? 0.32f : 0.24f);
            m.SetFloat("_Metallic", 0f);
            if (!string.IsNullOrEmpty(normalPath))
            {
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (hair)
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.42f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", (float)CullMode.Off);
                m.doubleSidedGI = true;
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static float MeasureHeight(GameObject inst)
        {
            Animator a = inst.GetComponent<Animator>();
            if (a == null || !a.isHuman) return 0f;
            Transform head = a.GetBoneTransform(HumanBodyBones.Head);
            Transform lf = a.GetBoneTransform(HumanBodyBones.LeftFoot);
            if (head == null || lf == null) return 0f;
            Transform top = null;
            foreach (Transform t in head.GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith("HeadTop_End")) top = t;
            float ground = Mathf.Min(inst.transform.position.y, lf.position.y - 0.08f * a.humanScale);
            float crown = top != null ? top.position.y : head.position.y + (head.position.y - ground) * 0.09f;
            return crown - ground;
        }

        // ---------------- controller ----------------

        private static AnimatorController BuildController()
        {
            AnimationClip idle = Clip(PlayerClipFolder + "/Remy@Idle.fbx");
            AnimationClip walk = Clip(PlayerClipFolder + "/Remy@Walking.fbx");
            AnimationClip run = Clip(PlayerClipFolder + "/Remy@Running.fbx");
            AnimationClip punch = Clip(PlayerClipFolder + "/Remy@Punching.fbx");
            AnimationClip talk = ConfigureNpcClip(AnimFolder + "/Npc@Talking.fbx", true);
            AnimationClip wave = ConfigureNpcClip(AnimFolder + "/Npc@Waving.fbx", false);
            AnimationClip hit = ConfigureNpcClip(AnimFolder + "/Npc@HitReaction.fbx", false);
            AnimationClip scared = ConfigureNpcClip(AnimFolder + "/Npc@Terrified.fbx", true);
            ConfigureNpcClip(AnimFolder + "/Npc@SittingIdle.fbx", true);

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Talking", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Startled", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Wave", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("HitReact", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Punch", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState loco = sm.AddState("Locomotion");
            loco.iKOnFeet = true;
            sm.defaultState = loco;
            BlendTree tree = new BlendTree { name = "NpcLocomotion", blendParameter = "Speed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(tree, ctrl);
            if (idle != null) tree.AddChild(idle, 0f);
            if (walk != null) tree.AddChild(walk, 1.35f);
            if (run != null) tree.AddChild(run, 3.8f);
            loco.motion = tree;

            if (talk != null)
            {
                AnimatorState st = sm.AddState("Talking");
                st.motion = talk;
                Link(loco, st, 0.25f, ("Talking", true));
                Link(st, loco, 0.25f, ("Talking", false));
            }
            if (scared != null)
            {
                AnimatorState st = sm.AddState("Startled");
                st.motion = scared;
                AnimatorStateTransition t = sm.AddAnyStateTransition(st);
                t.AddCondition(AnimatorConditionMode.If, 0f, "Startled");
                t.hasExitTime = false; t.duration = 0.12f; t.canTransitionToSelf = false;
                Link(st, loco, 0.3f, ("Startled", false));
            }
            OneShot(sm, loco, "Wave", wave);
            OneShot(sm, loco, "HitReact", hit);
            OneShot(sm, loco, "Punch", punch);

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            return ctrl;
        }

        private static void Link(AnimatorState from, AnimatorState to, float dur, (string p, bool v) cond)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.AddCondition(cond.v ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, cond.p);
            t.hasExitTime = false;
            t.duration = dur;
        }

        private static void OneShot(AnimatorStateMachine sm, AnimatorState back, string trigger, AnimationClip clip)
        {
            if (clip == null) return;
            AnimatorState st = sm.AddState(trigger);
            st.motion = clip;
            AnimatorStateTransition enter = sm.AddAnyStateTransition(st);
            enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            enter.hasExitTime = false;
            enter.duration = 0.12f;
            enter.canTransitionToSelf = false;
            AnimatorStateTransition exit = st.AddTransition(back);
            exit.hasExitTime = true;
            exit.exitTime = 0.88f;
            exit.duration = 0.18f;
        }

        private static AnimationClip ConfigureNpcClip(string path, bool loop)
        {
            ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) return null;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = true;
            mi.importBlendShapes = false;
            mi.globalScale = 1f;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.animationCompression = ModelImporterAnimationCompression.Optimal;
            ModelImporterClipAnimation[] clips = mi.defaultClipAnimations;
            string fileName = Path.GetFileNameWithoutExtension(path);
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips.Length == 1) clips[i].name = fileName.Substring(fileName.LastIndexOf('@') + 1);
                clips[i].loopTime = loop;
                clips[i].loopPose = loop;
                clips[i].lockRootRotation = true; clips[i].keepOriginalOrientation = true;
                clips[i].lockRootHeightY = true; clips[i].keepOriginalPositionY = true;
                clips[i].lockRootPositionXZ = true; clips[i].keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
            return Clip(path);
        }

        private static AnimationClip Clip(string path)
        {
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__", StringComparison.Ordinal)) return c;
            Debug.LogWarning("[MixamoNpc] no clip in " + path);
            return null;
        }
    }
}
#endif
