#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using OurWorld.Player;
using UnityEditor;
using UnityEngine;

namespace OurWorld.Editor
{
    /// <summary>
    /// Imports Mixamo mocap action clips (football, goalkeeper, volleyball, basketball, dodge roll) dropped into
    /// Art/Mixamo/Actions and registers them in Resources/OurWorldCharacters/Mixamo/MixamoActionClipLibrary.asset.
    /// At runtime <see cref="MixamoActionClipPlayer"/> plays them on the player and every Mixamo-skinned NPC;
    /// actions without a clip keep the procedural animation.
    ///
    /// File naming: "Action@SoccerKick.fbx" (key = SportAnimKind name or "DodgeRoll"), or Mixamo's own download
    /// name ("Soccer Kick.fbx", "Goalkeeper Diving Save.fbx", "Sprinting Forward Roll.fbx"...) matched by keywords.
    /// </summary>
    public static class MixamoActionClipImporterTool
    {
        public const string ActionsFolder = "Assets/GRIDROAM/Art/Mixamo/Actions";
        private const string LibraryAssetPath = "Assets/GRIDROAM/Resources/" + MixamoActionClipLibrary.ResourcePath + ".asset";
        private const string MirrorSuffix = "_Mirror";

        // Actions whose gameplay call passes a side (sideSign): a mirrored copy is generated for the other side.
        private static readonly HashSet<string> SidedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "GoalkeeperDive", "VolleyballDiveSave", "SoccerSlideTackle", "SoccerFeint"
        };

        // Keyword -> key, checked in order (more specific phrases first).
        private static readonly string[][] Aliases =
        {
            new[] { "goalkeeper", "GoalkeeperDive" },
            new[] { "goalie", "GoalkeeperDive" },
            new[] { "diving save", "GoalkeeperDive" },
            new[] { "slide tackle", "SoccerSlideTackle" },
            new[] { "sliding tackle", "SoccerSlideTackle" },
            new[] { "slide", "SoccerSlideTackle" },
            new[] { "tackle", "SoccerSteal" },
            new[] { "steal", "SoccerSteal" },
            new[] { "feint", "SoccerFeint" },
            new[] { "dribble", "SoccerFeint" },
            new[] { "step over", "SoccerFeint" },
            new[] { "kick", "SoccerKick" },
            new[] { "jump shot", "BasketballJumpShot" },
            new[] { "shooting", "BasketballJumpShot" },
            new[] { "chest pass", "BasketballPass" },
            new[] { "bump", "VolleyballBump" },
            new[] { "spike", "VolleyballSpike" },
            new[] { "block", "VolleyballBlock" },
            new[] { "dive", "VolleyballDiveSave" },
            new[] { "victory", "VictoryJump" },
            new[] { "celebrat", "VictoryJump" },
            new[] { "cheer", "VictoryJump" },
            new[] { "roll", MixamoActionClipLibrary.RollKey },
        };

        [MenuItem("GRIDROAM/Karakterler/3a. Mixamo Aksiyon Klasörünü Aç")]
        public static void CreateActionsFolder()
        {
            if (!Directory.Exists(ActionsFolder))
            {
                Directory.CreateDirectory(ActionsFolder);
                AssetDatabase.Refresh();
            }
            UnityEngine.Object folderObj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(ActionsFolder);
            if (folderObj != null) EditorGUIUtility.PingObject(folderObj);
        }

        /// <summary>Batch-mode entry: Unity -batchmode -quit -executeMethod OurWorld.Editor.MixamoActionClipImporterTool.BuildBatch</summary>
        public static void BuildBatch()
        {
            ImportAndBuildLibrary(interactive: false);
        }

        [MenuItem("GRIDROAM/Karakterler/3b. Mixamo Aksiyon Kliplerini Bağla (Futbol, Takla...)")]
        public static void ImportAndBuildLibraryMenu()
        {
            ImportAndBuildLibrary(interactive: true);
        }

        private static void ImportAndBuildLibrary(bool interactive)
        {
            if (!Directory.Exists(ActionsFolder)) CreateActionsFolder();

            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { ActionsFolder });
            var report = new List<string>();
            var entries = new Dictionary<string, MixamoActionClipLibrary.Entry>(StringComparer.OrdinalIgnoreCase);
            var skipped = new List<string>();

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                string key = KeyForFile(Path.GetFileNameWithoutExtension(path));
                if (key == null) { skipped.Add(Path.GetFileName(path)); continue; }
                if (entries.ContainsKey(key)) { skipped.Add(Path.GetFileName(path) + " (" + key + " zaten var)"); continue; }

                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;
                ConfigureImporter(importer, key);

                AnimationClip clip = null, mirrored = null;
                UnityEngine.Object[] subs = AssetDatabase.LoadAllAssetsAtPath(path);
                for (int s = 0; s < subs.Length; s++)
                {
                    AnimationClip c = subs[s] as AnimationClip;
                    if (c == null || c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) continue;
                    if (c.name.EndsWith(MirrorSuffix, StringComparison.Ordinal)) mirrored = c;
                    else clip = c;
                }
                if (clip == null) { skipped.Add(Path.GetFileName(path) + " (klip yok)"); continue; }

                // Sided clips: the base clip must travel/fall to the character's RIGHT (sideSign = +1).
                // Root XZ is not baked, so averageSpeed.x tells the source direction; swap if it went left.
                bool swapped = false;
                if (mirrored != null && clip.averageSpeed.x < -0.05f)
                {
                    AnimationClip t = clip; clip = mirrored; mirrored = t;
                    swapped = true;
                }

                var e = new MixamoActionClipLibrary.Entry { key = key, clip = clip, mirrored = mirrored };
                ApplyDefaults(e);
                entries[key] = e;
                report.Add($"{key} <- {Path.GetFileName(path)} ({clip.length:0.00} sn{(mirrored != null ? ", aynalı" : "")}{(swapped ? ", sol->sağ çevrildi" : "")})");
            }

            MixamoActionClipLibrary lib = AssetDatabase.LoadAssetAtPath<MixamoActionClipLibrary>(LibraryAssetPath);
            if (lib == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LibraryAssetPath));
                lib = ScriptableObject.CreateInstance<MixamoActionClipLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryAssetPath);
            }
            lib.entries = new List<MixamoActionClipLibrary.Entry>(entries.Values);
            lib.entries.Sort((a, b) => string.CompareOrdinal(a.key, b.key));
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();

            string msg = entries.Count == 0
                ? $"'{ActionsFolder}' klasöründe tanınan aksiyon klibi yok."
                : "Bağlanan klipler:\n" + string.Join("\n", report);
            if (skipped.Count > 0) msg += "\n\nTanınmayan / atlanan:\n" + string.Join("\n", skipped);
            Debug.Log("[MixamoActions] " + msg.Replace("\n", " | "));
            if (interactive && !Application.isBatchMode) EditorUtility.DisplayDialog("Mixamo Aksiyon Klipleri", msg, "Tamam");
        }

        /// <summary>"Action@SoccerKick" / "SoccerKick" -> exact key; otherwise Mixamo download names by keyword.</summary>
        public static string KeyForFile(string fileName)
        {
            string name = fileName;
            int at = name.LastIndexOf('@');
            if (at >= 0 && at < name.Length - 1) name = name.Substring(at + 1);

            string compact = name.Replace(" ", "").Replace("_", "").Replace("-", "");
            if (string.Equals(compact, MixamoActionClipLibrary.RollKey, StringComparison.OrdinalIgnoreCase)) return MixamoActionClipLibrary.RollKey;
            foreach (SportAnimKind k in Enum.GetValues(typeof(SportAnimKind)))
            {
                if (k == SportAnimKind.None) continue;
                if (string.Equals(compact, k.ToString(), StringComparison.OrdinalIgnoreCase)) return k.ToString();
            }

            string low = name.ToLowerInvariant().Replace('_', ' ').Replace('-', ' ');
            for (int i = 0; i < Aliases.Length; i++)
            {
                if (low.Contains(Aliases[i][0])) return Aliases[i][1];
            }
            return null;
        }

        private static void ConfigureImporter(ModelImporter importer, string key)
        {
            bool sided = SidedKeys.Contains(key);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.globalScale = 1f;
            importer.importAnimation = true;
            importer.importBlendShapes = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;

            ModelImporterClipAnimation[] defaults = importer.defaultClipAnimations;
            if (defaults == null || defaults.Length == 0) { importer.SaveAndReimport(); return; }

            ModelImporterClipAnimation src = defaults[0];
            ModelImporterClipAnimation baseClip = MakeClip(src, key, mirror: false);
            importer.clipAnimations = sided
                ? new[] { baseClip, MakeClip(src, key + MirrorSuffix, mirror: true) }
                : new[] { baseClip };
            importer.SaveAndReimport();
        }

        private static ModelImporterClipAnimation MakeClip(ModelImporterClipAnimation src, string name, bool mirror)
        {
            return new ModelImporterClipAnimation
            {
                name = name,
                takeName = src.takeName,
                firstFrame = src.firstFrame,
                lastFrame = src.lastFrame,
                loopTime = false,
                loopPose = false,
                mirror = mirror,
                // Body rotation & height stay in the pose (dives fall, rolls tumble); horizontal travel goes to root
                // motion, which Animators here never apply, so the clip plays in place on the gameplay-moved character.
                lockRootRotation = true,
                keepOriginalOrientation = true,
                lockRootHeightY = true,
                keepOriginalPositionY = true,
                lockRootPositionXZ = false,
                keepOriginalPositionXZ = true,
            };
        }

        private static void ApplyDefaults(MixamoActionClipLibrary.Entry e)
        {
            switch (e.key)
            {
                case MixamoActionClipLibrary.RollKey:
                    // Gameplay roll is ~0.5 s; Mixamo rolls are ~1.0-1.4 s, so allow a fast playback
                    e.minSpeed = 0.9f; e.maxSpeed = 2.6f; e.fadeIn = 0.05f; e.fadeOut = 0.14f;
                    break;
                case "SoccerKick":
                case "SoccerSteal":
                case "BasketballPass":
                case "VolleyballBump":
                case "VolleyballTip":
                    e.minSpeed = 0.85f; e.maxSpeed = 1.9f; e.fadeIn = 0.07f; e.fadeOut = 0.18f;
                    break;
                case "GoalkeeperDive":
                case "VolleyballDiveSave":
                case "SoccerSlideTackle":
                    e.minSpeed = 0.75f; e.maxSpeed = 1.7f; e.fadeIn = 0.06f; e.fadeOut = 0.22f;
                    break;
                default:
                    e.minSpeed = 0.8f; e.maxSpeed = 1.6f; e.fadeIn = 0.08f; e.fadeOut = 0.18f;
                    break;
            }
        }
    }
}
#endif
