#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OurWorld.Core;
using OurWorld.Fishing;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator FishBoot()
        {
            _context = "boot";
            yield return 9f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 3f;
            yield return CloseEverything();
            foreach (Animator a in Mode.FootController.GetComponentsInChildren<Animator>()) a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            SaveManager.Instance.Data.fishingSim = new FishingSimSave();
            FishingProgress.EnsureChallenges();
        }

        /// <summary>Renders the live gameplay camera with the HUD on top, without disturbing the frame.</summary>
        private static void FishShot(string file, Vector3? eye = null, Vector3? look = null, int width = 1600, int height = 900)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            var overlays = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToList();
            Vector3 pos = cam.transform.position; Quaternion rot = cam.transform.rotation;
            var rt = new RenderTexture(width, height, 24);
            RenderTexture before = cam.targetTexture, active = RenderTexture.active;
            int mask = cam.cullingMask;
            if (eye.HasValue) { cam.transform.position = eye.Value; cam.transform.LookAt(look.Value); }
            cam.targetTexture = rt;
            if (!eye.HasValue)
            {
                foreach (Canvas c in overlays) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = cam.nearClipPlane + .05f + (400 - c.sortingOrder) * .00002f; }
                cam.cullingMask |= 1 << 5;
                foreach (Text t in Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) { t.FontTextureChanged(); t.SetAllDirty(); }
                Canvas.ForceUpdateCanvases();
            }
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            File.WriteAllBytes("Logs/" + file + ".png", tex.EncodeToPNG());
            Object.Destroy(tex);
            cam.targetTexture = before; RenderTexture.active = active; cam.cullingMask = mask;
            cam.transform.SetPositionAndRotation(pos, rot);
            foreach (Canvas c in overlays) if (c != null) c.renderMode = RenderMode.ScreenSpaceOverlay;
            rt.Release();
            Object.Destroy(rt);
        }

        private static Button FishButton(string name) => Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(b => b.name == name && b.interactable);

        private static bool FishPress(string name)
        {
            Button b = FishButton(name);
            if (b == null) { Note("BUG: button missing or disabled: " + name); return false; }
            b.onClick.Invoke();
            return true;
        }

        private static void Expect(bool ok, string what) => Note((ok ? "ok: " : "BUG: ") + what);

        private static IEnumerator FishUntil(System.Func<bool> done, float seconds)
        {
            for (float t = 0; t < seconds && !done(); t += .1f) yield return .1f;
        }

        /// <summary>Plays a fight the way a careful person would.</summary>
        private static IEnumerator FishFight(FishingSession s, float seconds)
        {
            for (float t = 0; t < seconds && s.State == FishingState.Fight; t += .05f)
            {
                FightModel f = s.Fight;
                FishingProgress.Save.drag = Mathf.Clamp01(f.MaxDragFor(FishingCatalog.Tuning) / Mathf.Max(1f, s.Rig.MaxDragN));
                s.ReelHeld = !f.DragSlipping && !f.Jumping && f.Tension01 < .7f;
                s.SideInput = f.Fish.Pos.x > 0f ? -1f : 1f;
                if (f.InNetRange(FishingCatalog.Tuning) && f.Beaten(FishingCatalog.Tuning)) s.TryNet();
                yield return .05f;
            }
            s.ReelHeld = false; s.SideInput = 0f;
        }

        /// <summary>One rod from interaction to catch, stand, walk away and release, with pictures of every stage.</summary>
        private static IEnumerator Play_fishing()
        {
            yield return FishBoot();
            FishingSession s = FishingSession.Instance;
            FishingSpot pier = FishingSpots.Instance.Find("lake_pier");
            FishingSimSave save = FishingProgress.Save;
            float oldScale = Time.timeScale;
            Random.InitState(7);
            DayNightCycle.Instance?.SetTimeOfDay(8.5f);
            try
            {
                _context = "begin";
                Mode.FootController.TeleportTo(pier.Stand + new Vector3(1.6f, .08f, 0f), Quaternion.Euler(0, 270, 0));
                yield return 3f;
                Expect(Mode.NearestInteractable == pier.Trigger, "pier prompt is the nearest interaction (" + (Mode.NearestInteractable != null ? Mode.NearestInteractable.InteractableId : "none") + ")");
                FishShot("Fish_0_arrive", new Vector3(-180.5f, 3.1f, 2.6f), new Vector3(-190f, -.6f, 0f));
                Hub.TriggerTouchInteract();
                yield return .8f;
                Expect(s.State == FishingState.Ready && s.InHand && Mode.IsModalLocked, "interaction starts fishing");
                FishShot("Fish_1_ready");
                _context = "cast";
                s.ChargeHeld = true;
                yield return 1.1f;
                Expect(s.State == FishingState.Charging && s.Charge > .3f, $"holding charges the cast ({s.Charge:0.00})");
                FishShot("Fish_2_charge");
                s.ChargeHeld = false;
                yield return .42f;
                FishShot("Fish_3_flight");
                yield return FishUntil(() => s.State == FishingState.Waiting, 5f);
                Expect(s.State == FishingState.Waiting && s.BaitLocal.z > 5f, $"float landed {s.BaitLocal.z:0.0} m out");
                yield return .25f;
                FishShot("Fish_4_landed");
                yield return 1.5f;
                FishShot("Fish_5_wait");
                FishShot("Fish_5b_water", pier.ToWorld(new Vector3(2f, 0, 4f)) + Vector3.up * 3.2f, pier.ToWorld(new Vector3(0f, 0f, 10f)));
                int inspected = 0, nibbles = 0, takes = 0;
                s.Water.Inspected += _ => inspected++; s.Water.Nibbled += (_, _) => nibbles++; s.Water.Took += _ => takes++;
                Note($"fish in water {s.Water.Fish.Count}: {string.Join(", ", s.Water.Fish.Select(f => f.Species.id + " " + f.Pos.y.ToString("0.0") + "m " + f.State))}");

                _context = "wait for bite";
                Time.timeScale = 4f;
                int landed = save.totalCaught, tries = 0;
                while (save.totalCaught == landed && tries++ < 7)
                {
                    if (s.State == FishingState.Ready) { s.Launch(.75f); yield return FishUntil(() => s.State == FishingState.Waiting, 4f); }
                    yield return FishUntil(() => s.Bite || !s.BaitOn, 45f);
                    if (!s.Bite) { Note("no bite this time: " + s.LastNotice); s.ReelHeld = true; yield return FishUntil(() => s.State == FishingState.Ready, 12f); s.ReelHeld = false; continue; }
                    Time.timeScale = 1f;
                    yield return .35f;
                    if (tries == 1) FishShot("Fish_6_bite");
                    s.Strike();
                    yield return .5f;
                    if (s.State != FishingState.Fight) { Note("missed: " + s.LastNotice); Time.timeScale = 4f; continue; }
                    Note($"hooked {s.Fight.Fish.Species.id} {s.Fight.Fish.Kg:0.00} kg");
                    yield return .7f;
                    FishShot("Fish_7_fight");
                    Vector3 me = Mode.FootController.transform.position;
                    FishShot("Fish_7b_side", me + new Vector3(-1.4f, 1.7f, 4.2f), me + new Vector3(-1.4f, 1.5f, 0f));
                    Time.timeScale = 2.5f;
                    yield return FishFight(s, 60f);
                    if (s.State != FishingState.Catch) { Note("fight lost: " + s.LastNotice); Time.timeScale = 4f; }
                }
                Time.timeScale = 1f;
                Note($"inspections {inspected}, nibbles {nibbles}, takes {takes}");
                Expect(s.State == FishingState.Catch, "a fish was landed by hand");
                if (s.State == FishingState.Catch)
                {
                    yield return 1.6f;
                    FishShot("Fish_8_catch");
                    CaughtFish f = s.Catch.Fish;
                    Expect(f.kg > 0f && f.cm > 0f && f.location == "lake_pier" && !string.IsNullOrEmpty(f.bait), $"catch record {f.species} {f.kg:0.00} kg {f.cm:0} cm {f.bait} day {f.day} {f.hour:0.0}h");
                    Expect(FishPress("Keep") && s.State == FishingState.Ready && FishingProgress.CarriedCount == 1, "Keep puts it in the bag");
                }

                _context = "rod on stand";
                FishingProgress.Save.relaxed = false;
                s.Launch(.8f);
                yield return FishUntil(() => s.State == FishingState.Waiting, 6f);
                yield return .6f;
                Expect(FishPress("Stand") && !s.InHand && !Mode.IsModalLocked && s.State == FishingState.Waiting, "rod on stand frees the player");
                Mode.FootController.TeleportTo(pier.Stand + new Vector3(3.2f, .08f, .6f), Quaternion.Euler(0, 250, 0));
                yield return 1f;
                FishShot("Fish_9_stand");
                Mode.FootController.TeleportTo(Ground(new Vector3(-150f, .2f, 6f)), Quaternion.identity);
                Time.timeScale = 4f;
                bool rang = false; s.BiteStarted += _ => rang = true;
                yield return FishUntil(() => rang, 60f);
                Time.timeScale = 1f;
                Expect(rang || !s.BaitOn, "water keeps living while the player is away (" + s.LastNotice + ")");
                Expect(!Mode.IsModalLocked, "the bite does not steal control");
                Mode.FootController.TeleportTo(pier.Stand + new Vector3(1.4f, .08f, 0f), Quaternion.Euler(0, 270, 0));
                yield return 1.2f;
                Hub.TriggerTouchInteract();
                yield return .8f;
                Expect(s.InHand, "rod picked up again, state " + s.State);

                _context = "relaxed";
                if (s.State == FishingState.Fight) { yield return FishFight(s, 40f); if (s.State == FishingState.Catch) s.Decide(FishingSession.CatchDecision.Release); }
                if (s.State == FishingState.Waiting) { s.ReelHeld = true; Time.timeScale = 4f; yield return FishUntil(() => s.State != FishingState.Waiting, 15f); s.ReelHeld = false; }
                if (!FishingProgress.Save.relaxed) FishPress("Relaxed");
                Expect(FishingProgress.Save.relaxed, "relaxed mode toggles");
                int before = save.totalCaught;
                Time.timeScale = 5f;
                for (int i = 0; i < 6 && save.totalCaught == before; i++)
                {
                    if (s.State == FishingState.Ready) s.Launch(.8f);
                    yield return FishUntil(() => s.State == FishingState.Catch || s.State == FishingState.Ready || (s.State == FishingState.Waiting && !s.BaitOn), 45f);
                    if (s.State == FishingState.Waiting) { s.ReelHeld = true; yield return FishUntil(() => s.State == FishingState.Ready, 12f); s.ReelHeld = false; }
                }
                Time.timeScale = 1f;
                Expect(s.State == FishingState.Catch, "relaxed mode lands a fish without input");
                if (s.State == FishingState.Catch)
                {
                    int rel = save.totalReleased;
                    yield return .4f;
                    FishPress("Release");
                    yield return .45f;
                    FishShot("Fish_A_release");
                    Expect(save.totalReleased == rel + 1, "release counted");
                }
                _context = "leave";
                FishPress("Leave");
                yield return .5f;
                Expect(!s.RodOut && !Mode.IsModalLocked && Mode.FootController.enabled, "packing up returns control");
                string json = JsonUtility.ToJson(SaveManager.Instance.Data);
                SaveData back = JsonUtility.FromJson<SaveData>(json);
                Expect(back.fishingSim.totalCaught == save.totalCaught && back.fishingSim.fish.Count == save.fish.Count, "save round trip");
            }
            finally { s.StopFishing(); Time.timeScale = oldScale; }
        }

        /// <summary>Every location, both boats: can you stand there, does the bait land in water, do fish live there.</summary>
        private static IEnumerator Play_fishspots()
        {
            yield return FishBoot();
            FishingSession s = FishingSession.Instance;
            Expect(FishingSpots.Instance.Spots.Count == 8, "land spots " + FishingSpots.Instance.Spots.Count);
            DayNightCycle.Instance?.SetTimeOfDay(10f);
            _context = "level gate";
            FishingSpot north = FishingSpots.Instance.Find("ocean_pier_north");
            SaveManager.Instance.Data.fishingXp = 0;
            Mode.FootController.TeleportTo(north.Stand + Vector3.up * .1f, Quaternion.identity);
            yield return .5f;
            s.BeginFishing(Mode, north);
            Expect(!s.RodOut, "level 4 water is closed to a beginner");
            for (int i = 0; i < 40 && FishingProgress.Level < 8; i++) FishingProgress.AddXp(400);
            foreach (FishingSpot spot in FishingSpots.Instance.Spots)
            {
                _context = spot.Loc.id;
                Vector3 back = spot.Stand - spot.Forward * 1.1f + Vector3.up * .1f;
                Mode.FootController.TeleportTo(back, Quaternion.Euler(0, spot.Yaw, 0));
                yield return .8f;
                Mode.FootController.TeleportTo(back, Quaternion.Euler(0, spot.Yaw, 0));   // distant zones switch on after arrival
                yield return 1.2f;
                Vector3 p = Mode.FootController.transform.position;
                Expect((p - back).magnitude < .8f && !Mode.FootController.IsSwimming, $"stands at {p:F2} (spot {spot.Stand:F2}, surface {spot.SurfaceY:0.00})");
                Expect(Mode.NearestInteractable == spot.Trigger, "prompt " + (Mode.NearestInteractable != null ? Mode.NearestInteractable.InteractableId : "none"));
                Hub.TriggerTouchInteract();
                yield return .5f;
                if (!s.RodOut) { Note("BUG: did not start"); continue; }
                s.Launch(.8f);
                yield return FishUntil(() => s.State == FishingState.Waiting, 6f);
                yield return 1.2f;
                Vector3 bait = s.LineEndWorld;
                bool wet = WaterZone.TrySampleWater(new Vector3(bait.x, spot.SurfaceY, bait.z), out float sy, out _) || spot.Loc.id == "stream";
                Expect(wet, $"bait {s.BaitLocal.z:0.0} m out lies in water at {bait:F1} (surface {sy:0.00})");
                Physics.Raycast(bait + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore);
                Note("below bait: " + (hit.collider != null ? hit.collider.name + " y " + hit.point.y.ToString("0.00") : "nothing"));
                foreach (float z in new[] { 3f, spot.Loc.reachM * .5f, spot.Loc.reachM })
                    foreach (float x in new[] { -spot.Loc.halfWidthM, spot.Loc.halfWidthM })
                    {
                        Vector3 w = spot.ToWorld(new Vector3(x, 0, z));
                        if (spot.Loc.id != "stream" && z > spot.EdgeM && !WaterZone.TrySampleWater(new Vector3(w.x, spot.SurfaceY, w.z), out _, out _)) Note($"WARN: corner x {x:0} z {z:0} is dry at {w:F1}");
                    }
                FishShot("Spot_" + spot.Loc.id);
                s.StopFishing();
                yield return .3f;
                Expect(!Mode.IsModalLocked, "control back");
            }
            _context = "stream walk";
            FishingSpot stream = FishingSpots.Instance.Find("stream");
            FishShot("Spot_stream_wide", stream.Stand + new Vector3(12f, 7f, 13f), stream.Stand + new Vector3(-10f, 0f, 0f));

            _context = "lake boat";
            var lake = LakeBoatingManager.Instance;
            SaveManager.Instance.AddMoney(5000);
            lake.BoardBoat(false);
            yield return 1.2f;
            Expect(lake.IsBoating, "lake boat boarded");
            if (lake.IsBoating)
            {
                s.BeginFishing(Mode);
                yield return .5f;
                Expect(s.IsFishing && s.Spot.Loc.id == "lake_boat", "fishing from the lake boat");
                if (s.RodOut) { s.Launch(.7f); yield return FishUntil(() => s.State == FishingState.Waiting, 5f); yield return .8f; FishShot("Spot_lake_boat"); Expect(WaterZone.TrySampleWater(new Vector3(s.LineEndWorld.x, .08f, s.LineEndWorld.z), out _, out _), "boat cast is wet"); s.StopFishing(); }
                InvokePrivate(lake, "ExitBoatToPier");
                yield return 1f;
            }
            _context = "skiff";
            FishingSkiff skiff = FishingSkiff.Instance;
            Vector2 c = IslandDesertedOceanBuilder.CoastPointAtAngle(0f, 10f);
            Mode.FootController.TeleportTo(new Vector3(c.x + 5.6f, .66f, c.y - .9f), Quaternion.Euler(0, 180, 0));
            yield return 1.5f;
            Expect(Mode.NearestInteractable != null && Mode.NearestInteractable.InteractableId == "fishing_skiff", "skiff prompt " + (Mode.NearestInteractable != null ? Mode.NearestInteractable.InteractableId : "none"));
            FishShot("Spot_skiff_moored", new Vector3(c.x + 15f, 4f, c.y - 13f), new Vector3(c.x + 5f, .4f, c.y - 3f));
            Hub.TriggerTouchInteract();
            yield return FishUntil(() => skiff.Aboard, 6f);
            yield return .5f;
            Expect(skiff.Aboard, "boarded the skiff");
            foreach (float off in new[] { 60f, 200f })
            {
                skiff.PlaceOffshore(off);
                yield return .8f;
                FishPress("SkiffFish");
                yield return .5f;
                Expect(s.IsFishing && s.Spot.Loc.id == (off < 130f ? "skiff_coast" : "skiff_deep"), "fishing offshore at " + off + " m");
                if (!s.RodOut) continue;
                s.Launch(.7f);
                yield return FishUntil(() => s.State == FishingState.Waiting, 5f);
                yield return .8f;
                FishShot("Spot_skiff_" + off);
                Expect(FishPress("Stand") && !s.InHand, "rod holder on the boat");
                yield return .3f;
                Expect(FishPress("Stand") && s.InHand, "rod back in hand on the boat");
                s.StopFishing();
                yield return .3f;
            }
            FishPress("SkiffReturn");
            yield return 1.2f;
            Expect(!skiff.Aboard && !Mode.IsModalLocked && !Mode.FootController.IsSwimming, "docked and back on the pier");
        }

        /// <summary>Presses every button in the fishing panel and the places the catch goes.</summary>
        private static IEnumerator Play_fishui()
        {
            yield return FishBoot();
            FishingSession s = FishingSession.Instance;
            FishingSimSave save = FishingProgress.Save;
            SaveManager.Instance.AddMoney(200000);
            for (int i = 0; i < 60 && FishingProgress.Level < 10; i++) FishingProgress.AddXp(400);
            _context = "tackle";
            FishingPanel.Open();
            yield return .3f;
            FishShot("Panel_tackle");
            foreach (GearDef g in FishingCatalog.Config.gear)
            {
                Button b = FishButton("Gear_" + g.id);
                if (b == null) { if (!FishingProgress.IsEquipped(g.id)) Note("BUG: cannot buy or use " + g.id); continue; }
                b.onClick.Invoke();
                yield return .06f;
                if (!FishingProgress.IsEquipped(g.id)) Note("BUG: " + g.id + " was not fitted");
            }
            Expect(save.owned.Count >= FishingCatalog.Config.gear.Length, $"owned gear {save.owned.Count}/{FishingCatalog.Config.gear.Length}");
            FishPress("Gear_rod_beginner");
            yield return .1f;
            Expect(FishingProgress.IsEquipped("rod_beginner"), "owned gear can be swapped back");
            save.lineWear = .5f; FishingPanel.Open(); yield return .1f;
            FishPress("RespoolBtn");
            Expect(save.lineWear == 0f, "respool");
            _context = "bait";
            FishPress("Tab_Bait"); yield return .1f;
            foreach (BaitDef b in FishingCatalog.Config.baits)
            {
                int have = FishingProgress.BaitCount(b.id);
                if (!FishPress("Buy_" + b.id)) continue;
                if (FishingProgress.BaitCount(b.id) != have + b.pack) Note($"BUG: {b.id} {have} -> {FishingProgress.BaitCount(b.id)}");
                yield return .06f;
            }
            foreach (BaitDef b in FishingCatalog.Config.baits) { if (save.bait == b.id) continue; FishPress("Use_" + b.id); if (save.bait != b.id) Note("BUG: bait not selected " + b.id); yield return .06f; }
            FishShot("Panel_bait");

            _context = "bag";
            FishingRig rig = FishingProgress.Rig;
            var pop = new FishPopulation(FishingCatalog.Location("strait_quay"), 5);
            pop.Populate(FishingEnvironment.Sample(FishingCatalog.Location("strait_quay")));
            string[] ids = { "mackerel", "bonito", "bluefish", "sea_bream", "red_mullet", "common_carp" };
            foreach (string id in ids)
            {
                FishSpeciesDef sp = FishingCatalog.Species(id);
                CatchReport r = FishingProgress.RegisterCatch(pop.Create(sp, sp.typicalKg * 1.4f), rig, FishingCatalog.Location("strait_quay"), pop.Conditions);
                Expect(FishingProgress.Keep(r.Fish, false, out string why), "kept " + id + " " + why);
            }
            FishPress("Tab_Bag"); yield return .15f;
            FishShot("Panel_bag");
            List<CaughtFish> f = save.fish.ToList();
            FishPress("Move_" + f[0].uid); yield return .1f;
            Expect(FishingProgress.StoredCount == 1, "freezer");
            FishPress("Move_" + f[0].uid); yield return .1f;
            Expect(FishingProgress.StoredCount == 0, "back from the freezer");
            FishPress("Release_" + f[1].uid); yield return .1f;
            Expect(!save.fish.Contains(f[1]), "release from bag");
            int cash = SaveManager.Instance.Data.money;
            FishPress("Sell_" + f[2].uid); yield return .1f;
            Expect(SaveManager.Instance.Data.money > cash, $"sell one +{SaveManager.Instance.Data.money - cash}");
            FishPress("Tab_Species"); yield return .15f; FishShot("Panel_species");
            FishPress("Tab_Goals"); yield return .15f;
            FishingTask t = save.daily[0]; t.progress = 9999f; FishPress("Tab_Goals"); yield return .15f; FishShot("Panel_goals");
            cash = SaveManager.Instance.Data.money;
            FishPress("Claim_" + t.id); Expect(t.claimed && SaveManager.Instance.Data.money > cash, "challenge reward");
            FishPress("Close"); yield return .3f;
            Expect(!FishingPanel.IsOpen && !Mode.IsModalLocked, "panel closed, control back");

            _context = "mangal and fishmonger";
            int bag = FishingProgress.CarriedCount;
            SaveManager.Instance.Data.invFishCount = 0;
            HomeDecorManager.Instance.InteractWithBackyardMangal(Mode);
            Expect(FishingProgress.CarriedCount == bag - 1, "barbecue eats one fish");
            yield return 2f;
            FishmongerShopSystem shop = FishmongerShopSystem.Instance;
            int worth = FishingProgress.CarriedValue();
            SaveManager.Instance.Data.invFishCount = 0;
            InvokePrivate(shop, "OpenUi"); yield return .3f;
            cash = SaveManager.Instance.Data.money;
            InvokePrivate(shop, "InstantSellWholesale"); yield return .2f;
            Expect(FishingProgress.CarriedCount == 0 && SaveManager.Instance.Data.money >= cash, $"fishmonger bought the bag ({worth} ₺ quoted, {SaveManager.Instance.Data.money - cash} ₺ paid)");
            InvokePrivate(shop, "CloseUi"); yield return .3f;
            _context = "market";
            FishMarketPanelController market = FishMarketPanelController.EnsureInstance();
            market.Open(1); yield return .3f;
            FishShot("Panel_market");
            foreach (string b in new[] { "OpenTackle", "FishingTab_Bait", "FishingTab_Bag", "FishingTab_Species", "FishingTab_Goals" })
            {
                market.Open(1); yield return .1f;
                FishPress(b); yield return .1f;
                Expect(FishingPanel.IsOpen && !market.IsOpen, b + " opens " + FishingPanel.Current);
                FishingPanel.Close();
            }
            yield return .3f;
            Expect(!Mode.IsModalLocked, "no lock left behind");

            _context = "hud controls";
            FishingSpot pier = FishingSpots.Instance.Find("lake_pier");
            foreach (string id in new[] { "float_waggler", "worm" }) { FishingProgress.Equip(id); FishingProgress.SelectBait(id); }
            Mode.FootController.TeleportTo(pier.Stand + Vector3.up * .1f, Quaternion.Euler(0, 270, 0));
            yield return .5f;
            s.BeginFishing(Mode, pier);
            yield return 2f;
            Expect((Mode.ActiveWorldPosition - pier.Stand).magnitude < .5f, "nothing pushes the angler off the pier");
            foreach (string row in new[] { "Drag", "Depth" })
            {
                Transform r = Object.FindObjectsByType<Image>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).First(i => i.name == row).transform;
                float v = row == "Drag" ? save.drag : save.baitDepth;
                r.Find("Plus").GetComponent<Button>().onClick.Invoke();
                float up = row == "Drag" ? save.drag : save.baitDepth;
                r.Find("Minus").GetComponent<Button>().onClick.Invoke();
                Expect(up > v && Mathf.Abs((row == "Drag" ? save.drag : save.baitDepth) - v) < .001f, row + " stepper");
            }
            FishPress("Bag"); yield return .2f; Expect(FishingPanel.IsOpen, "bag button"); FishingPanel.Close();
            Expect(s.InHand && Mode.IsModalLocked, "still fishing after closing the panel");
            yield return .4f;
            HoldButton main = Object.FindObjectsByType<HoldButton>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).First(h => h.name == "Main");
            yield return .3f;
            main.OnPointerDown(new UnityEngine.EventSystems.PointerEventData(null)); yield return .8f;
            Expect(s.State == FishingState.Charging, "hold button charges");
            main.OnPointerUp(new UnityEngine.EventSystems.PointerEventData(null)); yield return .3f; string cast = $"{s.State} {s.Charge:0.00} at {Mode.ActiveWorldPosition:0.0} stand {pier.Stand:0.0}";
            yield return FishUntil(() => s.State == FishingState.Waiting, 8f);
            Expect(s.State == FishingState.Waiting, $"releasing casts ({cast} > {s.State} at {Mode.ActiveWorldPosition:0.0} swim={Mode.FootController.IsSwimming} drive={Mode.IsDriving} {Mode.CurrentMode})");
            FishingPanel.Open(); yield return .2f;
            FishPress("Gear_rod_heavy"); yield return .1f;
            Expect(!FishingProgress.IsEquipped("rod_heavy"), "tackle is locked while the line is out");
            FishingPanel.Close(); yield return .2f;
            main.OnPointerDown(new UnityEngine.EventSystems.PointerEventData(null)); yield return 2f;
            Expect(s.ReelHeld, "hold button reels");
            main.OnPointerUp(new UnityEngine.EventSystems.PointerEventData(null));
            yield return FishUntil(() => s.Seated, 4f);
            Expect(s.Seated, "sits down on the chair while waiting");
            yield return .5f;
            Vector3 me = Mode.FootController.transform.position;
            FishShot("Fish_chair", me + new Vector3(-2.6f, 1.2f, 2.9f), me + new Vector3(-.5f, .5f, 0f));
            _context = "big fish";
            save.relaxed = true;
            FishAgent carp = s.Water.Create(FishingCatalog.Species("common_carp"), 9.5f);
            carp.Pos = new Vector3(0f, 1f, 7f);
            s.Water.Fish.Add(carp);
            typeof(FishingSession).GetMethod("HookFish", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(s, new object[] { carp, 1f });
            yield return 1.2f;
            me = Mode.FootController.transform.position;
            FishShot("Fish_bigfight", me + new Vector3(-1.4f, 1.7f, 4.2f), me + new Vector3(-1.4f, 1.3f, 0f));
            Time.timeScale = 4f;
            yield return FishUntil(() => s.State != FishingState.Fight, 30f);
            Time.timeScale = 1f;
            Expect(s.State == FishingState.Catch, "9.5 kg carp landed on proper gear " + s.LastNotice);
            yield return 1.8f;
            FishShot("Fish_bigcatch");
            save.relaxed = false;
            if (s.State == FishingState.Catch) FishPress("Freeze");
            Expect(FishingProgress.StoredCount == 1, "big carp frozen");
            InvokePrivate(MainMenuController.Instance, "HandleEscapePressed"); yield return .5f;
            Expect(!s.RodOut && !Mode.IsModalLocked && !MainMenuController.IsMenuActive, "escape packs up");
        }

        /// <summary>Spearfishing keeps the older species market.</summary>
        private static IEnumerator Play_fishmarket()
        {
            yield return FishBoot();
            var d = FishingSimulationEconomy.Data;
            _context = "catch rules and market";
            FishingSimulationEconomy.SellAllCoolerFish(Vector3.zero);
            d.fishingDay = -1;
            d.fishingKeepUndersized = false;
            d.fishingCoolerTier = 0;
            var carp = FishingSimulationEconomy.Catalog[0];
            int prior = d.fishingReleased;
            int small = FishingSimulationEconomy.RecordCatch(carp, .01f, false, out _);
            if (small != 0 || d.fishingReleased != prior + 1) Note("BUG: undersized fish not released");
            int xp = d.fishingXp;
            float pb = d.fishBestWeights[0];
            float weight = Mathf.Max(pb + .1f, carp.MinWeightKg);
            int expectedCatchValue = Mathf.RoundToInt(FishingSimulationEconomy.CalculateFishValue(weight, FishingSimulationEconomy.GetLiveUnitPrice(0)));
            int catchValue = FishingSimulationEconomy.RecordCatch(carp, weight, false, out bool record);
            if (catchValue != expectedCatchValue) Note("BUG: catch paid weight cap");
            for (int i = 0; i < 4; i++) FishingSimulationEconomy.RecordCatch(carp, 1f, false, out _);
            var trout = FishingSimulationEconomy.Catalog[2];
            FishingSimulationEconomy.RecordCatch(trout, 1f, false, out _);
            int full = FishingSimulationEconomy.GetCoolerFishCount();
            int refused = FishingSimulationEconomy.RecordCatch(trout, 1f, false, out _);
            if (full != FishingSimulationEconomy.CoolerCapacity || refused != 0) Note("BUG: cooler limit");
            int price = FishingSimulationEconomy.GetLiveUnitPrice(0);
            int cash = d.money;
            int sale1 = FishingSimulationEconomy.SellSingleSpecies(0, 1, Vector3.zero);
            int sale2 = FishingSimulationEconomy.SellSingleSpecies(0, 1, Vector3.zero);
            int newPrice = FishingSimulationEconomy.GetLiveUnitPrice(0);
            Note($"cooler {full}/{FishingSimulationEconomy.CoolerCapacity}; sales {sale1}/{sale2}; kg price {price}->{newPrice}; cash {cash}->{d.money}; XP {xp}->{d.fishingXp}; PB {pb:0.00}->{d.fishBestWeights[0]:0.00}");
            if (newPrice >= price || sale1 <= sale2 || d.money <= cash) Note("BUG: market supply or payout");
            if (!record || d.fishBestWeights[0] <= pb || d.fishingXp <= xp) Note("BUG: journal or progression");

            _context = "save from before the new fish";
            {   // 14 kinds, two trout of 3 kg in the box: nothing may be lost when the lists grow
                FishingSimulationEconomy.SellAllCoolerFish(Vector3.zero);
                d.fishingCoolerTier = 2;
                FishingSimulationEconomy.RecordCatch(FishingSimulationEconomy.Catalog[2], 3f, true, out _); FishingSimulationEconomy.RecordCatch(FishingSimulationEconomy.Catalog[2], 3f, true, out _);
                float best = d.fishBestWeights[2]; int quote = FishingSimulationEconomy.QuoteSpecies(2, 2);
                System.Array.Resize(ref d.fishSpeciesCounts, 14); System.Array.Resize(ref d.fishBestWeights, 14); System.Array.Resize(ref d.fishingStockKg, 14); System.Array.Resize(ref d.fishingStockHourSum, 14);
                System.Array.Resize(ref d.fishingTrackedCount, 14); System.Array.Resize(ref d.fishingUndersizedStock, 14); System.Array.Resize(ref d.fishingDailyKept, 14); System.Array.Resize(ref d.fishingDailySold, 14);
                Expect(FishingSimulationEconomy.QuoteSpecies(2, 2) == quote && quote > 0, $"old box keeps its value ({quote})");
                Expect(d.fishSpeciesCounts[2] == 2 && Mathf.Approximately(d.fishBestWeights[2], best) && Mathf.Approximately(d.fishingStockKg[2], 6f), "old box keeps fish, weight and record");
                for (int k = 14; k < FishingSimulationEconomy.SpeciesCount; k++)
                {
                    int got = FishingSimulationEconomy.RecordCatch(FishingSimulationEconomy.Catalog[k], FishingSimulationEconomy.Catalog[k].MaxWeightKg, true, out _);
                    int paid = FishingSimulationEconomy.SellSingleSpecies(k, 1, Vector3.zero);
                    Expect(got > 0 && paid > 0, $"{FishingSimulationEconomy.Catalog[k].NameTr}: caught and sold for {paid}");
                }
                bool surface = false;
                for (int k = 0; k < 600; k++) surface |= FishingSimulationEconomy.RollHabitatCatch((FishHabitat)(k % 3), 5, k % 4, true, false, out _).Index >= 14;
                Expect(!surface, "divers' fish are not offered to a rod");
                FishingSimulationEconomy.SellAllCoolerFish(Vector3.zero);
            }
            _context = "heavy catch valuation";
            FishingSimulationEconomy.SellAllCoolerFish(Vector3.zero);
            d.fishingDay = -1;
            var tuna = FishingSimulationEconomy.Catalog[13];
            float tunaWeight = Mathf.Max(60f, d.fishBestWeights[13] + .1f);
            int tunaPrice = FishingSimulationEconomy.GetLiveUnitPrice(13);
            int tunaValue = FishingSimulationEconomy.RecordCatch(tuna, tunaWeight, true, out bool tunaRecord);
            int tunaQuote = FishingSimulationEconomy.QuoteSpecies(13, 1);
            Note($"Tuna {tunaWeight:0.0} kg: catch value {tunaValue}, live quote {tunaQuote}, record {d.fishBestWeights[13]:0.0} kg");
            if (tunaValue != 3 * tunaPrice || tunaQuote != 3 * FishingSimulationEconomy.GetLiveUnitPrice(13))
                Note("BUG: heavy catch valuation exceeds paid weight cap");
            if (!tunaRecord || !Mathf.Approximately(d.fishBestWeights[13], tunaWeight) || !Mathf.Approximately(d.fishingStockKg[13], tunaWeight))
                Note("BUG: heavy catch record or stock weight changed");
        }
    }
}
#endif
