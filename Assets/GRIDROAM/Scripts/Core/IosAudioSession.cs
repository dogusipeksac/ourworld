#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
using UnityEngine;

namespace OurWorld.Core
{
    /// <summary>Keeps the game audible while the iPhone is in silent mode (see OurWorldAudioSession.mm).</summary>
    internal static class IosAudioSession
    {
        [DllImport("__Internal")] private static extern void OurWorld_EnableSoundInSilentMode();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init() => OurWorld_EnableSoundInSilentMode();
    }
}
#endif
