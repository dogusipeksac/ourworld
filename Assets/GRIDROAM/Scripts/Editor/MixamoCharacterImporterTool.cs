#if UNITY_EDITOR
using System;
using System.IO;
using OurWorld.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace OurWorld.Editor
{
    /// <summary>
    /// One-click Mixamo / Ready Player Me Humanoid Character & Animation Importer for GRIDROAM!
    /// Drop any commercial-safe Mixamo rigged character FBX (+ optional Idle/Walk/Run/Punch/Crouch/Roll/Jump FBX clips)
    /// into Assets/GRIDROAM/Art/Mixamo/ and click:
    ///   GRIDROAM -> Karakterler -> Mixamo Karakteri Otomatik Bağla (Deniz)
    /// Automatically configures Humanoid Rig, builds the AnimatorController wired to PlayerFootController,
    /// and mounts the character cleanly onto Player_GRIDROAM.prefab!
    /// </summary>
    public static class MixamoCharacterImporterTool
    {
        private const string MixamoFolder = "Assets/GRIDROAM/Art/Mixamo";
        private const string ControllerPath = "Assets/GRIDROAM/Art/Mixamo/Mixamo_Deniz_Controller.controller";
        private const string PlayerPrefabPath = "Assets/GRIDROAM/Prefabs/Player_GRIDROAM.prefab";

        [MenuItem("GRIDROAM/Karakterler/1. Mixamo Klasörünü Oluştur")]
        public static void CreateMixamoFolder()
        {
            if (!Directory.Exists(MixamoFolder))
            {
                Directory.CreateDirectory(MixamoFolder);
                AssetDatabase.Refresh();
            }
            UnityEngine.Object folderObj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(MixamoFolder);
            if (folderObj != null) EditorGUIUtility.PingObject(folderObj);
            EditorUtility.DisplayDialog(
                "Mixamo Klasörü Hazır",
                "Mixamo.com üzerinden ücretsiz indirdiğin Rigged Karakter (.fbx, T-Pose) ve animasyon dosyalarını " +
                "(Idle.fbx, Walk.fbx, Run.fbx, Punch.fbx, Crouch.fbx, Roll.fbx, Jump.fbx) şu klasöre bırak:\n\n" +
                MixamoFolder + "\n\nArdından 'GRIDROAM -> Karakterler -> 2. Mixamo Karakteri Otomatik Bağla (Deniz)' menüsüne tıkla!",
                "Tamam");
        }

        private static bool _silent;

        /// <summary>Batch-mode entry: Unity -batchmode -quit -executeMethod OurWorld.Editor.MixamoCharacterImporterTool.AutoWireBatch</summary>
        public static void AutoWireBatch()
        {
            _silent = true;
            try { AutoWireMixamoCharacterToPlayer(); }
            finally { _silent = false; }
        }

        private static void Notify(string title, string msg)
        {
            Debug.Log($"[MixamoImporter] {title}: {msg}");
            if (!_silent && !Application.isBatchMode) EditorUtility.DisplayDialog(title, msg, "Tamam");
        }

        [MenuItem("GRIDROAM/Karakterler/2. Mixamo Karakteri Otomatik Bağla (Deniz)")]
        public static void AutoWireMixamoCharacterToPlayer()
        {
            if (!Directory.Exists(MixamoFolder))
            {
                CreateMixamoFolder();
                return;
            }

            // Top-level files only: NPC/ subfolders hold the citizen rigs and their own clips
            string[] fbxGuids = Array.FindAll(AssetDatabase.FindAssets("t:Model", new[] { MixamoFolder }),
                g => Path.GetDirectoryName(AssetDatabase.GUIDToAssetPath(g)).Replace('\\', '/') == MixamoFolder);
            if (fbxGuids == null || fbxGuids.Length == 0)
            {
                Notify("Mixamo FBX Bulunamadı",
                    $"'{MixamoFolder}' klasöründe henüz .fbx dosyası yok.\n\nMixamo'dan en az 1 karakter (.fbx, With Skin) ve opsiyonel animasyon klipleri indirip bu klasöre kopyala.");
                return;
            }

            GameObject characterModel = null;
            AnimationClip idleClip = null, walkClip = null, runClip = null, punchClip = null, crouchClip = null, rollClip = null, jumpClip = null;

            // 1a. Skinned character first (Humanoid, own avatar) so animation-only files can share its avatar
            string characterPath = null;
            for (int i = 0; i < fbxGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(fbxGuids[i]);
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model != null && model.GetComponentInChildren<SkinnedMeshRenderer>(true) != null &&
                    !Path.GetFileNameWithoutExtension(path).Contains("@"))
                {
                    characterPath = path;
                    break;
                }
            }
            Avatar sharedAvatar = null;
            if (characterPath != null)
            {
                ModelImporter ci = AssetImporter.GetAtPath(characterPath) as ModelImporter;
                if (ci != null && (ci.animationType != ModelImporterAnimationType.Human || ci.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel || ci.meshCompression != ModelImporterMeshCompression.Medium))
                {
                    ci.animationType = ModelImporterAnimationType.Human;
                    ci.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    ci.importAnimation = false;
                    ci.meshCompression = ModelImporterMeshCompression.Medium;
                    ci.SaveAndReimport();
                }
                // Mixamo "FBX for Unity" embeds its textures: extract once so the URP material import can bind them
                string texFolder = MixamoFolder + "/Textures";
                if (ci != null && !Directory.Exists(texFolder))
                {
                    Directory.CreateDirectory(texFolder);
                    if (ci.ExtractTextures(texFolder))
                    {
                        AssetDatabase.Refresh();
                        FixExtractedTextureTypes(texFolder);
                        ci.SaveAndReimport();
                    }
                }
                if (ci != null && Mathf.Abs(ci.globalScale - 1f) > 0.001f) { ci.globalScale = 1f; ci.SaveAndReimport(); }
                sharedAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(characterPath);
            }

            // 1b. Configure every FBX in MixamoFolder as Humanoid Rig (shared avatar, looping locomotion, baked root) & extract clips
            for (int i = 0; i < fbxGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(fbxGuids[i]);
                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer != null && path != characterPath)
                {
                    ConfigureClipImporter(importer, path, sharedAvatar);
                }

                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (path == characterPath || (characterModel == null && characterPath == null && model != null && model.GetComponentInChildren<SkinnedMeshRenderer>(true) != null))
                {
                    characterModel = model;
                }

                string low = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                UnityEngine.Object[] subs = AssetDatabase.LoadAllAssetsAtPath(path);
                for (int s = 0; s < subs.Length; s++)
                {
                    AnimationClip clip = subs[s] as AnimationClip;
                    if (clip == null || clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) continue;
                    string cl = (low + "_" + clip.name).ToLowerInvariant();

                    if (idleClip == null && cl.Contains("idle")) idleClip = clip;
                    else if (cl.Contains("crouch")) { if (crouchClip == null) crouchClip = clip; }
                    else if (runClip == null && (cl.Contains("run") || cl.Contains("sprint"))) runClip = clip;
                    else if (walkClip == null && cl.Contains("walk")) walkClip = clip;
                    else if (punchClip == null && (cl.Contains("punch") || cl.Contains("hook") || cl.Contains("box"))) punchClip = clip;
                    else if (rollClip == null && (cl.Contains("roll") || cl.Contains("dodge"))) rollClip = clip;
                    else if (jumpClip == null && cl.Contains("jump")) jumpClip = clip;
                }
            }

            if (characterModel == null)
            {
                Notify("Skinned Karakter Bulunamadı", "Mixamo klasöründe 'With Skin' olarak indirilmiş bir karakter modeli bulunamadı.");
                return;
            }

            // 2. Build clean AnimatorController matching PlayerFootController's exact parameters!
            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsCrouching", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsSwimming", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Punch", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("DodgeRoll", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("HitReact", AnimatorControllerParameterType.Trigger);

            var layers = ctrl.layers;
            layers[0].iKPass = true;
            ctrl.layers = layers;
            AnimatorStateMachine sm = layers[0].stateMachine;
            AnimatorState locoState = sm.AddState("Locomotion");
            sm.defaultState = locoState;

            BlendTree locoTree = new BlendTree { name = "LocomotionBlend", blendParameter = "Speed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(locoTree, ctrl);
            if (idleClip != null) locoTree.AddChild(idleClip, 0.0f);
            if (walkClip != null) locoTree.AddChild(walkClip, 0.5f);
            if (runClip != null)  locoTree.AddChild(runClip, 1f);
            locoState.motion = locoTree;

            WireOptionalTriggerState(sm, locoState, "Punch", punchClip);
            WireOptionalTriggerState(sm, locoState, "DodgeRoll", rollClip);
            WireOptionalTriggerState(sm, locoState, "Jump", jumpClip);
            if (crouchClip != null)
            {
                AnimatorState crouchState = sm.AddState("Crouch");
                crouchState.motion = crouchClip;
                AnimatorStateTransition toCrouch = locoState.AddTransition(crouchState);
                toCrouch.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouching");
                toCrouch.hasExitTime = false;
                toCrouch.duration = 0.14f;
                AnimatorStateTransition toStand = crouchState.AddTransition(locoState);
                toStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouching");
                toStand.hasExitTime = false;
                toStand.duration = 0.14f;
            }

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();

            // 3. Mount Mixamo character cleanly onto Player_GRIDROAM.prefab
            if (!File.Exists(PlayerPrefabPath))
            {
                Notify("Player Prefab Bulunamadı", $"Prefab bulunamadı: {PlayerPrefabPath}");
                return;
            }

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                PlayerFootController foot = prefabRoot.GetComponent<PlayerFootController>();
                if (foot == null) throw new InvalidOperationException("PlayerFootController missing on Player_GRIDROAM.prefab!");

                Transform oldMixamo = prefabRoot.transform.Find("MixamoVisualRoot");
                if (oldMixamo != null) UnityEngine.Object.DestroyImmediate(oldMixamo.gameObject);

                GameObject mixRoot = new GameObject("MixamoVisualRoot");
                mixRoot.transform.SetParent(prefabRoot.transform, false);

                // Some Mixamo exports come out ~2x real size: scale the mount so Deniz stands ~1.78 m
                float rigH = MeasureRigHeight(characterModel);
                if (rigH > 0.5f && rigH < 8f && Mathf.Abs(rigH - 1.78f) > 0.08f)
                {
                    float k = 1.78f / rigH;
                    mixRoot.transform.localScale = Vector3.one * k;
                    Debug.Log($"[MixamoImporter] Rig height {rigH:0.00} m -> mount scale {k:0.000}");
                }

                GameObject charInst = (GameObject)PrefabUtility.InstantiatePrefab(characterModel, mixRoot.transform);
                charInst.name = "Mixamo_Deniz_Rig";
                charInst.transform.localPosition = Vector3.zero;
                charInst.transform.localRotation = Quaternion.identity;

                Animator anim = charInst.GetComponent<Animator>();
                if (anim == null) anim = charInst.AddComponent<Animator>();
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                // Keep ProceduralHumanoid hidden as fallback, switch visualRoot + characterAnimator to Mixamo!
                // The procedural rig stays active but invisible: it still drives footstep audio,
                // landing impact and combat timing events that PlayerFootController listens to.
                Transform oldVis = prefabRoot.transform.Find("VisualRoot");
                if (oldVis != null)
                {
                    oldVis.gameObject.SetActive(true);
                    Renderer[] oldRends = oldVis.GetComponentsInChildren<Renderer>(true);
                    for (int r = 0; r < oldRends.Length; r++) oldRends[r].enabled = false;
                }

                foot.ConfigureVisuals(mixRoot.transform, anim, foot.Humanoid);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            AssetDatabase.Refresh();
            Notify("Mixamo Karakter Bağlandı!",
                $"'{characterModel.name}' başarıyla Player_GRIDROAM prefab'ına bağlandı ve '{ControllerPath}' oluşturuldu! " +
                $"Klipler: idle={idleClip != null} walk={walkClip != null} run={runClip != null} crouch={crouchClip != null} punch={punchClip != null} roll={rollClip != null} jump={jumpClip != null}");
        }

        /// <summary>
        /// Humanoid + shared avatar, looping locomotion clips, and root motion baked into the pose
        /// (PlayerFootController moves the CharacterController itself, so clips must stay in place).
        /// </summary>
        private static void ConfigureClipImporter(ModelImporter importer, string path, Avatar sharedAvatar)
        {
            string low = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            bool loop = low.Contains("idle") || low.Contains("walk") || low.Contains("run") || low.Contains("crouch") || low.Contains("sprint");

            importer.animationType = ModelImporterAnimationType.Human;
            importer.globalScale = 1f;
            if (sharedAvatar != null)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = sharedAvatar;
            }
            importer.importAnimation = true;

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            for (int c = 0; c < clips.Length; c++)
            {
                ModelImporterClipAnimation ca = clips[c];
                string fileName = Path.GetFileNameWithoutExtension(path);
                int at = fileName.LastIndexOf('@');
                if (clips.Length == 1 && at >= 0 && at < fileName.Length - 1) ca.name = fileName.Substring(at + 1);
                ca.loopTime = loop;
                ca.loopPose = loop;
                ca.lockRootRotation = true;          // bake Y rotation into pose
                ca.keepOriginalOrientation = true;
                ca.lockRootHeightY = true;           // bake Y (jump/crouch height stays in the body pose)
                ca.keepOriginalPositionY = true;
                ca.lockRootPositionXZ = true;        // bake XZ (dive roll stays on the capsule)
                ca.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        /// <summary>Head-to-toe height of the rig in its bind pose (head bone + small crown allowance).</summary>
        private static float MeasureRigHeight(GameObject model)
        {
            GameObject tmp = UnityEngine.Object.Instantiate(model);
            try
            {
                Animator a = tmp.GetComponent<Animator>();
                if (a != null && a.isHuman)
                {
                    Transform head = a.GetBoneTransform(HumanBodyBones.Head);
                    Transform lf = a.GetBoneTransform(HumanBodyBones.LeftFoot);
                    if (head != null && lf != null)
                    {
                        float ground = Mathf.Min(0f, lf.position.y - 0.08f * a.humanScale);
                        return (head.position.y - ground) * 1.09f;
                    }
                }
                return 0f;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tmp);
            }
        }

        private static void FixExtractedTextureTypes(string texFolder)
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { texFolder });
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                TextureImporter ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                bool changed = false;
                if (n.Contains("normal") && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
                if ((n.Contains("gloss") || n.Contains("specular") || n.Contains("opacity")) && ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
                if (ti.maxTextureSize > 1024) { ti.maxTextureSize = 1024; changed = true; } // mobile budget
                if (changed) ti.SaveAndReimport();
            }
        }

        private static void WireOptionalTriggerState(AnimatorStateMachine sm, AnimatorState returnState, string triggerName, AnimationClip clip)
        {
            if (clip == null) return;
            AnimatorState st = sm.AddState(triggerName);
            st.motion = clip;
            AnimatorStateTransition enter = sm.AddAnyStateTransition(st);
            enter.AddCondition(AnimatorConditionMode.If, 0f, triggerName);
            enter.hasExitTime = false;
            enter.duration = 0.08f;

            AnimatorStateTransition exit = st.AddTransition(returnState);
            exit.hasExitTime = true;
            exit.exitTime = 0.85f;
            exit.duration = 0.14f;
        }
    }
}
#endif
