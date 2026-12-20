using OurWorld.Core;
using UnityEngine;

namespace OurWorld.World
{
    public enum BuskingInstrument
    {
        Baglama = 0,
        Guitar = 1,
        Kemence = 2,
        Ney = 3
    }

    public struct BuskingSongDef
    {
        public int Index;
        public string NameTr;
        public string NameEn;
        public float Bpm;
        public float NoteSpeed;
        public float TipMultiplier;
        public bool NightSpecialty;
        public int[] Pattern;
    }

    public struct BuskingInstrumentDef
    {
        public BuskingInstrument Kind;
        public string NameTr;
        public string NameEn;
        public int UnlockCostTl;
        public int MinLevel;
        public float CrowdGainMult;
        public float TipMult;
        public float NightBonusMult;
        public float[] BaseFreqs; // 4 strings/notes
    }

    /// <summary>
    /// Realistic street busking simulation:
    /// - 4 instruments (Bağlama, Akustik Gitar, Kemençe, Ney) with distinct timbres & bonuses
    /// - 4 songs with structured musical patterns, BPM & difficulty
    /// - Crowd size scales with timing skill, career level, time of day, weather & location
    /// - Discrete realistic coin/bill tips (5, 10, 20, 50 ₺)
    /// - Repeated song fatigue (playing the same song back-to-back lowers tips & crowd enthusiasm)
    /// </summary>
    public static class GigsBuskingModel
    {
        public static readonly BuskingInstrumentDef[] Instruments =
        {
            new BuskingInstrumentDef
            {
                Kind = BuskingInstrument.Baglama, NameTr = "Bağlama", NameEn = "Bağlama",
                UnlockCostTl = 0, MinLevel = 1, CrowdGainMult = 1.00f, TipMult = 1.00f, NightBonusMult = 1.0f,
                BaseFreqs = new[] { 293.66f, 311.13f, 369.99f, 392.00f } // Hicaz D Eb F# G
            },
            new BuskingInstrumentDef
            {
                Kind = BuskingInstrument.Guitar, NameTr = "Akustik Gitar", NameEn = "Acoustic Guitar",
                UnlockCostTl = 160, MinLevel = 1, CrowdGainMult = 1.14f, TipMult = 1.08f, NightBonusMult = 1.05f,
                BaseFreqs = new[] { 220.00f, 261.63f, 329.63f, 392.00f } // Am7 warm folk
            },
            new BuskingInstrumentDef
            {
                Kind = BuskingInstrument.Kemence, NameTr = "Kemençe", NameEn = "Kemençe",
                UnlockCostTl = 280, MinLevel = 2, CrowdGainMult = 1.22f, TipMult = 1.20f, NightBonusMult = 1.0f,
                BaseFreqs = new[] { 392.00f, 440.00f, 523.25f, 587.33f } // Bright Black Sea register
            },
            new BuskingInstrumentDef
            {
                Kind = BuskingInstrument.Ney, NameTr = "Ney", NameEn = "Ney Flute",
                UnlockCostTl = 380, MinLevel = 3, CrowdGainMult = 1.16f, TipMult = 1.15f, NightBonusMult = 1.28f,
                BaseFreqs = new[] { 261.63f, 293.66f, 349.23f, 440.00f } // Soulful evening makam
            }
        };

        public static readonly BuskingSongDef[] Songs =
        {
            new BuskingSongDef
            {
                Index = 0, NameTr = "Hicaz Türkü", NameEn = "Hicaz Folk Tune",
                Bpm = 94f, NoteSpeed = 415f, TipMultiplier = 1.00f, NightSpecialty = false,
                Pattern = new[] { 0, 1, 2, 3, 2, 1, 2, 0, 1, 3, 2, 1 }
            },
            new BuskingSongDef
            {
                Index = 1, NameTr = "Üsküdar'a Gider İken", NameEn = "Katibim (Üsküdar)",
                Bpm = 112f, NoteSpeed = 465f, TipMultiplier = 1.15f, NightSpecialty = false,
                Pattern = new[] { 0, 2, 3, 2, 1, 2, 3, 1, 0, 1, 2, 3, 2, 0 }
            },
            new BuskingSongDef
            {
                Index = 2, NameTr = "Karadeniz Horonu", NameEn = "Black Sea Horon",
                Bpm = 132f, NoteSpeed = 535f, TipMultiplier = 1.32f, NightSpecialty = false,
                Pattern = new[] { 3, 2, 3, 1, 2, 3, 2, 0, 1, 2, 3, 2, 1, 0, 2, 3 }
            },
            new BuskingSongDef
            {
                Index = 3, NameTr = "Boğaz Gece Makamı", NameEn = "Bosphorus Night Makam",
                Bpm = 102f, NoteSpeed = 440f, TipMultiplier = 1.18f, NightSpecialty = true,
                Pattern = new[] { 1, 2, 3, 2, 0, 2, 1, 3, 2, 1, 0, 1 }
            }
        };

        private static bool En => LocalizationService.IsEnglish;

        public static bool IsInstrumentUnlocked(SaveData d, BuskingInstrument inst)
        {
            if (inst == BuskingInstrument.Baglama) return true;
            if (d == null) return false;
            int bit = 1 << (int)inst;
            return (d.buskingUnlockedInstrumentMask & bit) != 0;
        }

        public static bool TryUnlockInstrument(SaveData d, BuskingInstrument inst, out string feedback)
        {
            int idx = Mathf.Clamp((int)inst, 0, Instruments.Length - 1);
            BuskingInstrumentDef def = Instruments[idx];
            if (IsInstrumentUnlocked(d, inst))
            {
                feedback = En ? $"{def.NameEn} is already unlocked." : $"{def.NameTr} zaten açık.";
                return true;
            }
            int lv = CareerSystem.Level(CareerSystem.Busking);
            if (lv < def.MinLevel)
            {
                feedback = En
                    ? $"Reach Street Musician Lv {def.MinLevel} to unlock {def.NameEn}."
                    : $"{def.NameTr} için Sokak Müzisyeni Sv {def.MinLevel} olmalısın.";
                return false;
            }
            if (SaveManager.Instance == null || !SaveManager.Instance.TrySpend(def.UnlockCostTl))
            {
                feedback = En
                    ? $"Need {def.UnlockCostTl} ₺ to buy {def.NameEn}."
                    : $"{def.NameTr} almak için {def.UnlockCostTl} ₺ gerekli.";
                return false;
            }
            d.buskingUnlockedInstrumentMask |= (1 << idx);
            d.buskingSelectedInstrument = idx;
            SaveManager.Instance.Save();
            feedback = En
                ? $"Unlocked {def.NameEn}! (-{def.UnlockCostTl} ₺)"
                : $"{def.NameTr} alındı! (-{def.UnlockCostTl} ₺)";
            return true;
        }

        /// <summary>Returns fatigue multiplier (1.0 fresh, 0.75 first repeat, 0.50 second+ repeat) for playing songIndex next.</summary>
        public static float PreviewSongFatigueMultiplier(SaveData d, int songIndex)
        {
            if (d == null || d.buskingLastSongIndex != songIndex) return 1.0f;
            if (d.buskingSameSongStreak <= 0) return 0.75f;
            return 0.50f;
        }

        /// <summary>Records that songIndex was performed and returns the applied fatigue multiplier.</summary>
        public static float CommitSongPlayed(SaveData d, int songIndex)
        {
            if (d == null) return 1.0f;
            float mult = PreviewSongFatigueMultiplier(d, songIndex);
            if (d.buskingLastSongIndex == songIndex)
            {
                d.buskingSameSongStreak++;
            }
            else
            {
                d.buskingLastSongIndex = songIndex;
                d.buskingSameSongStreak = 0;
            }
            return mult;
        }

        public static float EvaluateCrowdEnvironmentMultiplier(float hour, NeighborhoodWeatherState weather, bool isPrimePlaza)
        {
            float timeMult;
            if (hour >= 18f && hour < 23.5f) timeMult = 1.35f;
            else if (hour >= 13f && hour < 18f) timeMult = 1.12f;
            else if (hour >= 9f && hour < 13f) timeMult = 0.95f;
            else timeMult = 0.65f;

            float weatherMult = weather == NeighborhoodWeatherState.SummerShower ? 0.55f
                : (weather == NeighborhoodWeatherState.BreezyOvercast ? 0.95f : 1.08f);

            float locMult = isPrimePlaza ? 1.22f : 1.0f;
            return timeMult * weatherMult * locMult;
        }

        /// <summary>
        /// Rolls a realistic Turkish coin/banknote tip (5, 10, 20, or 50 ₺) based on crowd size, combo, fatigue & multipliers.
        /// </summary>
        public static int RollCoinTipTl(float crowd01, int cleanStreak, float songTipMult, float instTipMult, float fatigueMult)
        {
            float score = (0.35f + crowd01 * 0.95f + Mathf.Min(cleanStreak, 15) * 0.03f) * songTipMult * instTipMult * fatigueMult;
            float roll = Random.value * score;
            if (roll >= 1.35f && crowd01 >= 0.65f) return 50;
            if (roll >= 0.85f && crowd01 >= 0.35f) return 20;
            if (roll >= 0.42f) return 10;
            return 5;
        }
    }
}
