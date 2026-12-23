using UnityEngine;

namespace OurWorld.Diving
{
    /// <summary>All dive numbers; loaded from Resources/Diving/DivingConfig.json. Arrays are per gear level.</summary>
    [System.Serializable]
    public sealed class DiveTuning
    {
        public float minDepthM = 1.55f, verticalSpeed = 1.5f, glide = 1.7f, idleAir = .6f, swimAir = 1f, sprintAir = 1.75f, airPerDepth = .045f, recoverPerSecond = .35f;
        public float lowAir = .3f, criticalAir = .12f, drownDamage = 7f, drownEvery = 1.35f, safeAscent = 1.75f, ascentGraceSeconds = 3f, bendsFromDepth = 9f, bendsDamage = 12f;
        public float spearDrag = .35f, reloadSeconds = 1.3f, aimAssistDegrees = 3.2f, reelSpeed = 2.6f, tearSeconds = 1.5f, fishNear = 9f, fishFar = 26f, fishForget = 40f, scareRadius = 5.5f, jellyDamage = 4f;
        public float sharkAttackChance = .02f, sharkDamage = 18f;
        public float clarityDensity = .034f, deepDensity = .05f, freshDensity = .075f;
        public float[] swimSpeed = { 1.7f, 2.2f, 2.3f, 2.6f }, sprintSpeed = { 2.7f, 3.7f, 3.4f, 4.1f }, spearSpeed = { 15f, 19f, 24f, 30f }, spearHoldKg = { 6f, 14f, 45f, 230f };
        public int[] pearlReward = { 115, 265 };
        public int firstTankLevel = 3, fishAround = 15, pearlXp = 24, wreckReward = 250, chestReward = 600, discoveryXp = 60; public int sizeRerolls = 2;

        private static DiveTuning _loaded;
        public static DiveTuning Get
        {
            get
            {
                if (_loaded != null) return _loaded;
                _loaded = new DiveTuning();
                TextAsset json = Resources.Load<TextAsset>("Diving/DivingConfig");
                if (json != null) JsonUtility.FromJsonOverwrite(json.text, _loaded); else Debug.LogError("Diving/DivingConfig missing; using defaults");
                return _loaded;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _loaded = null;

        public static float At(float[] perLevel, int level) => perLevel[Mathf.Clamp(level - 1, 0, perLevel.Length - 1)];
    }
}
