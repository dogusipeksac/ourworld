using System;
using System.Collections.Generic;
using UnityEngine;

namespace OurWorld.Player
{
    /// <summary>
    /// Mocap action clips (Mixamo) keyed by <see cref="SportAnimKind"/> name or "DodgeRoll".
    /// Built by the editor tool "GRIDROAM -> Karakterler -> 3. Mixamo Aksiyon Kliplerini Bağla" from
    /// Art/Mixamo/Actions/Action@&lt;Key&gt;.fbx files and loaded from Resources at runtime.
    /// A key without a clip keeps the procedural animation.
    /// </summary>
    [CreateAssetMenu(menuName = "GRIDROAM/Mixamo Action Clip Library")]
    public sealed class MixamoActionClipLibrary : ScriptableObject
    {
        public const string ResourcePath = "OurWorldCharacters/Mixamo/MixamoActionClipLibrary";
        public const string RollKey = "DodgeRoll";

        [Serializable]
        public sealed class Entry
        {
            public string key;
            public AnimationClip clip;
            [Tooltip("Mirrored copy, used when the gameplay asks for the other side (sideSign < 0).")]
            public AnimationClip mirrored;
            [Tooltip("Playback speed limits used to fit the clip into the gameplay duration.")]
            public float minSpeed = 0.8f;
            public float maxSpeed = 1.6f;
            public float fadeIn = 0.08f;
            public float fadeOut = 0.16f;
        }

        public List<Entry> entries = new List<Entry>();

        private Dictionary<string, Entry> _lookup;
        private static MixamoActionClipLibrary _instance;
        private static bool _loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _loaded = false;
        }

        public static MixamoActionClipLibrary Instance
        {
            get
            {
                if (!_loaded)
                {
                    _loaded = true;
                    _instance = Resources.Load<MixamoActionClipLibrary>(ResourcePath);
                }
                return _instance;
            }
        }

        public Entry Find(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (_lookup == null)
            {
                _lookup = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < entries.Count; i++)
                {
                    Entry e = entries[i];
                    if (e != null && e.clip != null && !string.IsNullOrEmpty(e.key)) _lookup[e.key] = e;
                }
            }
            _lookup.TryGetValue(key, out Entry found);
            return found;
        }

        private void OnValidate()
        {
            _lookup = null;
        }
    }
}
