using OurWorld.Core;
using UnityEngine;

namespace OurWorld.Fishing
{
    /// <summary>The assembled tackle, reduced to the numbers the simulation needs.</summary>
    public sealed class FishingRig
    {
        public const float G = 9.81f;
        public GearDef Rod, Reel, Line, Hook, Float, Sinker, Swivel, Net, Chair, BaitBox, Bag;
        public BaitDef Bait;
        public float LineWear;   // 0 fresh .. 1 ruined

        public bool BottomRig => Float.drift <= 0f && !Bait.IsLure;
        public bool UsesFloat => Float.drift > 0f && !Bait.IsLure;
        /// <summary>Weakest link of the terminal tackle, in newtons.</summary>
        public float LineStrengthN => Mathf.Min(Line.strengthKg, Swivel.ratedKg) * G * (1f - .75f * Mathf.Clamp01(LineWear));
        public float HookHoldN => Hook.holdKg * G;
        public float RodRatedN => Rod.ratedKg * G;
        public float MaxDragN => Reel.dragKg * G;
        public float CastWeightG => (Bait.IsLure ? 0f : Sinker.weightG + Float.weightG) + Bait.weightG;
        public float LineVisibility => Line.visibility;
        /// <summary>Rod tip or float: how clearly small bites show.</summary>
        public float BiteSensitivity => (UsesFloat ? Float.sensitivity : Rod.sensitivity) * Mathf.Lerp(1.1f, .8f, Line.stretch * 4f);

        public float MaxCastM(FishingTuning t)
        {
            float weight = Mathf.Lerp(.5f, 1.2f, Mathf.Sqrt(Mathf.InverseLerp(3f, 90f, CastWeightG)));
            float line = Mathf.Lerp(1.06f, .86f, Mathf.InverseLerp(4f, 50f, Line.strengthKg));
            return t.castBaseM * Rod.cast * weight * line;
        }

        public static FishingRig From(FishingSimSave save)
        {
            GearDef Get(string slot)
            {
                foreach (string id in save.equipped)
                {
                    GearDef g = FishingCatalog.Gear(id);
                    if (g != null && g.slot == slot) return g;
                }
                return FishingCatalog.DefaultGear(slot);
            }
            return new FishingRig
            {
                Rod = Get("rod"), Reel = Get("reel"), Line = Get("line"), Hook = Get("hook"), Float = Get("float"), Sinker = Get("sinker"),
                Swivel = Get("swivel"), Net = Get("net"), Chair = Get("chair"), BaitBox = Get("baitbox"), Bag = Get("bag"),
                Bait = FishingCatalog.Bait(save.bait) ?? FishingCatalog.Config.baits[0], LineWear = save.lineWear
            };
        }

        /// <summary>How well this hook suits a fish: 1 ideal, falling when far too big or too small.</summary>
        public float HookFit(FishSpeciesDef s)
        {
            int size = Hook.size;
            // Larger number = smaller hook.
            float off = size < s.hookMin ? s.hookMin - size : size > s.hookMax ? size - s.hookMax : 0f;
            return Mathf.Exp(-off * .16f);
        }
    }
}
