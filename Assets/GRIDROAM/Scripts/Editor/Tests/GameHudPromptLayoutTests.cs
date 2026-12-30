using System;
using System.Collections.Generic;
using NUnit.Framework;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.Editor.Tests
{
    public sealed class GameHudPromptLayoutTests
    {
        // Top 10+ longest real Turkish and English interactable prompts scanned across the game codebase
        // (plus the exact 2400x1080 regression string from ekran_1.png).
        private static readonly string[] LongestRealPromptsTrAndEn =
        {
            "Senin Bölgen (Sultanahmet Meydanı) · Haraç Topla (+250 ₺/sa)",
            "Your Turf (Sultanahmet Square) · Collect Tribute (+250 ₺/h)",
            "Start Kuzeyyaka Island Dolmuş Shift (6 Stops · Give Change)",
            "Ada Raylı Hattı'na Bin (25 ₺) · Kuzeyyaka Merkez İstasyonu",
            "Sürat Teknesi / Sandal Kirala (30 ₺ · Gizli Ada & Parkur)",
            "Enter Fitting Room · Try On in Mirror (Kuzey Moda Butik)",
            "Sipariş Ver: Seyir Teras Kafe (Tepsini Al & Masada Ye)",
            "Rent Speedboat / Rowboat (30 ₺ · Hidden Island & Race)",
            "Kuzeyyaka Fishmonger · Deliver Fish & Collect Earnings",
            "Drive Yellow Taxi & Start Taxi Shift (34 TKS 131)",
            "Sarı Taksiye Bin & Taksicilik Yap (34 TKS 131)",
            "Masa Tenisi Maçı Başlat (11 Sayı · Falso & Smash)"
        };

        private static readonly string[] LongestMissionObjectivesTrAndEn =
        {
            "(5/6) BÜYÜK KARAR: Fonu Avukat Tarık'a (Spor Akademisi) VEYA Elif Abla'ya (Kültür Parkı) teslim et!",
            "7 mahalleyi keşfet, ★ sokak görevlerini al, esnaf işlerinde çalış veya Fener Kalesi'ne çık!",
            "(2/4) 1. Etap: Gürsu Sokağı Tenis Kortu'nda 1 Tenis maçı kazan! (Menü → Spor ile de girebilirsin)",
            "Explore all 7 districts, take ★ street missions, work realistic local jobs, or climb Fener Castle!",
            "(5/6) FINAL CHOICE: Grant the fund to Lawyer Tarık (Youth Academy) OR Elif (Culture Park)!",
            "★ Görev 1: Esnafın Acil Sevkiyatı (+350 ₺) · Dokun & Başla"
        };

        [Serializable]
        private sealed class LocEntry { public string key; public string value; }

        [Serializable]
        private sealed class LocTable { public LocEntry[] entries; }

        private static Font ResolveTestFont()
        {
            return OurWorldUiKit.BodyBoldFont ?? OurWorldUiKit.BodyFont ?? OurWorldUiKit.LegacyFont;
        }

        [Test]
        public void InteractPrompt_LongestTenTrAndEn_FitWithinTwoLinesAtMin22PxWithoutTouchOverlap()
        {
            Font font = ResolveTestFont();
            var profiles = new (string name, float safeW, bool tablet, float baseY, float leftTouch, float rightTouch)[]
            {
                ("Phone_2400x1080", 1775.8f, false, 92f, 336f, 378f),
                ("Phone_1920x1080", 1459.2f, false, 92f, 336f, 378f),
                ("Phone_Notched_Tight", 1225.0f, false, 92f, 336f, 378f),
                ("Tablet_4x3", 1480.0f, true, 84f, 318f, 358f)
            };

            foreach (var p in profiles)
            {
                foreach (string prompt in LongestRealPromptsTrAndEn)
                {
                    GameHUDController.InteractPillLayout layout = GameHUDController.ComputeInteractPillLayout(
                        prompt,
                        font,
                        FontStyle.Bold,
                        1.0f,
                        p.safeW,
                        p.tablet,
                        driving: false,
                        leftTouchReserve: p.leftTouch,
                        rightTouchReserve: p.rightTouch,
                        horizontalChrome: 62f);

                    Assert.That(layout.FontSize, Is.GreaterThanOrEqualTo(GameHUDController.InteractMinFontSize),
                        $"{p.name} font shrank below 22px for '{prompt}'");
                    Assert.That(layout.LineCount, Is.LessThanOrEqualTo(GameHUDController.InteractMaxLines),
                        $"{p.name} exceeded 2 lines ({layout.LineCount}) for '{prompt}' (w={layout.Width}, fs={layout.FontSize})");
                    Assert.That(layout.FitsWithinTwoLines, Is.True,
                        $"{p.name} did not fit within 2 lines for '{prompt}'");
                    Assert.That(layout.Width, Is.LessThanOrEqualTo(layout.MaxAllowedWidth + 0.01f),
                        $"{p.name} exceeded max safe width for '{prompt}'");

                    // Centered pill must never overlap left joystick or right attack/sprint buttons
                    float leftEdge = (p.safeW * 0.5f) - (layout.Width * 0.5f);
                    float rightEdge = (p.safeW * 0.5f) + (layout.Width * 0.5f);
                    Assert.That(leftEdge, Is.GreaterThanOrEqualTo(p.leftTouch - 0.5f),
                        $"{p.name} overlaps left touch controls for '{prompt}' (left={leftEdge:F1} < {p.leftTouch:F1})");
                    Assert.That(rightEdge, Is.LessThanOrEqualTo(p.safeW - p.rightTouch + 0.5f),
                        $"{p.name} overlaps right touch controls for '{prompt}' (right={rightEdge:F1} > {p.safeW - p.rightTouch:F1})");

                    // Vertical clearance: above OnFootTacticalBar (top y=80) and below StatusToast (bottom y=174)
                    Assert.That(p.baseY, Is.GreaterThanOrEqualTo(80f),
                        $"{p.name} overlaps tactical bar below");
                    Assert.That(p.baseY + layout.Height, Is.LessThanOrEqualTo(174f),
                        $"{p.name} overlaps status toast above for '{prompt}' (top={p.baseY + layout.Height:F1} > 174)");
                }
            }
        }

        [Test]
        public void InteractPrompt_ShortDefaultLabel_StaysCompactAndStripsKeyboardPrefix()
        {
            Font font = ResolveTestFont();
            Assert.That(GameHUDController.StripKeyboardPrefix("E · Etkileş"), Is.EqualTo("Etkileş"));
            Assert.That(GameHUDController.StripKeyboardPrefix("[E] Interact"), Is.EqualTo("Interact"));

            GameHUDController.InteractPillLayout layout = GameHUDController.ComputeInteractPillLayout(
                "E · Etkileş",
                font,
                FontStyle.Bold,
                1.0f,
                1775.8f,
                tablet: false,
                driving: false);

            Assert.That(layout.LineCount, Is.EqualTo(1));
            Assert.That(layout.Width, Is.LessThanOrEqualTo(344f));
            Assert.That(layout.Height, Is.LessThanOrEqualTo(76f));
            Assert.That(layout.FontSize, Is.GreaterThanOrEqualTo(24));
        }

        [Test]
        public void InteractPrompt_AllLocalizationButtonPromptsTrAndEn_FitWithinTwoLines()
        {
            Font font = ResolveTestFont();
            foreach (string lang in new[] { "tr", "en" })
            {
                TextAsset asset = Resources.Load<TextAsset>("Localization/" + lang);
                Assert.IsNotNull(asset, "Missing Localization/" + lang + ".json");
                LocTable table = JsonUtility.FromJson<LocTable>(asset.text);
                Assert.IsNotNull(table?.entries);

                int checkedCount = 0;
                foreach (LocEntry e in table.entries)
                {
                    if (e == null || string.IsNullOrEmpty(e.key) || !e.key.StartsWith("ui.btn.", StringComparison.Ordinal))
                        continue;
                    checkedCount++;
                    GameHUDController.InteractPillLayout layout = GameHUDController.ComputeInteractPillLayout(
                        e.value,
                        font,
                        FontStyle.Bold,
                        1.0f,
                        1775.8f,
                        tablet: false,
                        driving: false);

                    Assert.That(layout.FitsWithinTwoLines, Is.True,
                        $"[{lang}] {e.key} ('{e.value}') overflowed 2 lines");
                    Assert.That(layout.FontSize, Is.GreaterThanOrEqualTo(GameHUDController.InteractMinFontSize),
                        $"[{lang}] {e.key} font size dropped below 22px");
                }
                Assert.That(checkedCount, Is.GreaterThan(0), $"No ui.btn.* entries found in {lang}.json");
            }
        }

        [Test]
        public void MissionBox_LongObjectivesAndJobs_GrowWithoutOverflowOrWaypointOverlap()
        {
            Font font = ResolveTestFont();
            float[] safeWidths = { 1775.8f, 1459.2f, 1225.0f };

            foreach (float safeW in safeWidths)
            {
                foreach (string obj in LongestMissionObjectivesTrAndEn)
                {
                    // Case 1: Free roam / no cancel button -> body reclaims full width
                    GameHUDController.MissionBoxLayout freeLayout = GameHUDController.ComputeMissionBoxLayout(
                        "Serbest Dolaşım · Görevler",
                        obj,
                        objectiveActive: true,
                        jobText: string.Empty,
                        jobActive: false,
                        cancelButtonVisible: false,
                        bodyFont: font,
                        bodyFontStyle: FontStyle.Normal,
                        safeAreaWidth: safeW,
                        tablet: false);

                    Assert.That(freeLayout.FitsWithoutOverflow, Is.True,
                        $"Free-roam MissionBox overflowed at safeW={safeW} for '{obj}'");
                    Assert.That(182f + freeLayout.Width, Is.LessThanOrEqualTo((safeW * 0.5f) - 108f + 0.5f),
                        $"MissionBox overlaps WaypointIndicator at safeW={safeW}");
                    Assert.That(freeLayout.BodyWidth, Is.GreaterThan(freeLayout.Width - 40f),
                        "MissionBox should reclaim cancel-button width when cancel button is hidden");
                    Assert.That(freeLayout.Height, Is.LessThanOrEqualTo(160f));

                    // Case 2: Active mission with Cancel button visible
                    GameHUDController.MissionBoxLayout activeLayout = GameHUDController.ComputeMissionBoxLayout(
                        "20/38 · Büyük Karar",
                        obj,
                        objectiveActive: true,
                        jobText: string.Empty,
                        jobActive: false,
                        cancelButtonVisible: true,
                        bodyFont: font,
                        bodyFontStyle: FontStyle.Normal,
                        safeAreaWidth: safeW,
                        tablet: false);

                    Assert.That(activeLayout.FitsWithoutOverflow, Is.True,
                        $"Active MissionBox overflowed at safeW={safeW} for '{obj}'");
                    Assert.That(activeLayout.Height, Is.LessThanOrEqualTo(160f));
                }

                // Case 3: Active side job line alone
                GameHUDController.MissionBoxLayout jobLayout = GameHUDController.ComputeMissionBoxLayout(
                    "Serbest Dolaşım · Görevler",
                    string.Empty,
                    objectiveActive: false,
                    jobText: "JOB: Taxi — Enter any car and pick up passenger",
                    jobActive: true,
                    cancelButtonVisible: true,
                    bodyFont: font,
                    bodyFontStyle: FontStyle.Bold,
                    safeAreaWidth: safeW,
                    tablet: false);

                Assert.That(jobLayout.FitsWithoutOverflow, Is.True,
                    $"Job MissionBox overflowed at safeW={safeW}");
            }
        }
    }
}
