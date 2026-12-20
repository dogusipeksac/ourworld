#if UNITY_EDITOR
using System.Collections;
using OurWorld.Core;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode autoservice: plays the Kuzeyyaka auto service like a mechanic — diagnosis (OBD + lift inspection),
    /// staged repairs with OEM/aftermarket parts and the torque wrench, tuning mods, delivery rules, the comeback
    /// penalty, and the realistic hand wash (foam dwell, mitt, rinse, dry, wax, package extras).
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator PlayAutoService()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            SaveData d = SaveManager.Instance.Data;
            d.money = 5000;
            var svc = KuzeyyakaAutoServiceComplex.Instance;
            if (svc == null) { Note("BUG: KuzeyyakaAutoServiceComplex missing"); yield break; }

            // --- Decline: the customer leaves, nobody gets paid ---
            {
                _context = "decline";
                float waitD = 0f;
                while (!svc.HasParkedJob(0) && waitD < 40f) { yield return 0.5f; waitD += 0.5f; }
                if (svc.HasParkedJob(0))
                {
                    int m0 = d.money;
                    if (!svc.DeclineJob(0, out string fbDec)) Note("BUG: decline refused: " + fbDec);
                    else Note("declined: " + fbDec);
                    if (svc.HasParkedJob(0)) Note("BUG: declined car still parked");
                    if (d.money != m0) Note("BUG: money changed on decline");
                    if (svc.TryDeliverCompletedCar(0, out _, out _)) Note("BUG: delivered a declined job");
                    yield return 2f;
                }
            }

            for (int round = 0; round < 3; round++)
            {
                _context = $"mechanic#{round}";
                float waitT = 0f;
                while (!svc.HasParkedJob(0) && waitT < 60f) { yield return 0.5f; waitT += 0.5f; }
                if (!svc.HasParkedJob(0)) { Note("BUG: no mechanic car parked after 60s, state=" + svc.GetBayState(0)); break; }
                CustomerServiceJob job = svc.GetJob(0);
                Note($"car {job.CarModel}, complaint '{job.ComplaintTr}' ({job.ComplaintFaultId}), faults: " + string.Join(", ", job.Faults.ConvertAll(f => $"{f.Id}(elec={f.Electronic},lift={f.NeedsLift},disc={f.Discovered})")));
                MechanicPartFault cause = job.Faults.Find(f => f.Id == job.ComplaintFaultId);
                if (string.IsNullOrEmpty(cause.Id) || cause.SymptomTr != job.ComplaintTr || cause.IsTuningMod)
                    Note("BUG: complaint sentence is not tied to a real fault of this car");

                if (round == 0) yield return WorldPromptSmoke(svc, job);
                if (!job.Accepted && !svc.AcceptJob(0)) Note("BUG: accept failed");
                if (svc.DeclineJob(0, out _)) Note("BUG: declined an accepted job");

                // UI refresh smoke test
                AutoServiceSimPanel.EnsureInstance().Open(0);
                yield return 0.6f;

                if (svc.TryDeliverCompletedCar(0, out _, out string fb0)) Note("BUG: delivered before any diagnosis");
                else Note("deliver-before-scan refused: " + fb0);
                if (!job.Faults[0].IsTuningMod && svc.TryAdvanceStage(0, 0, 0, 0.5f, out _))
                    Note("BUG: repaired a fault before diagnosing it");
                svc.RunObdScan(0);

                if (round == 0)
                {
                    // Save / load mid-job: diagnosis and acceptance must survive.
                    var tmp = new SaveData();
                    svc.CaptureJobs(tmp);
                    int discovered = job.Faults.FindAll(f => f.Discovered).Count;
                    if (string.IsNullOrEmpty(tmp.autoServiceMechanicJobJson)) Note("BUG: mechanic job not written to save");
                    svc.ReloadSavedJob(0, tmp.autoServiceMechanicJobJson);
                    float wr = 0f;
                    while (!svc.HasParkedJob(0) && wr < 5f) { yield return 0.25f; wr += 0.25f; }
                    CustomerServiceJob again = svc.GetJob(0);
                    if (again == null || again == job) Note("BUG: job not reloaded");
                    else
                    {
                        if (!again.Accepted || !again.IsObdScanned || again.Faults.FindAll(f => f.Discovered).Count != discovered ||
                            again.ComplaintFaultId != job.ComplaintFaultId || again.CustomerName != job.CustomerName)
                            Note("BUG: reloaded job lost progress");
                        else Note("save/load mid-repair ✓");
                        job = again;
                    }
                }

                bool skipInspection = round == 1;
                if (!skipInspection)
                {
                    if (svc.RunUnderInspection(0, out string fbI)) Note("BUG: inspection worked with lift down");
                    svc.ToggleLift(0, out _);
                    yield return 2.0f;
                    if (!svc.IsLiftUp(0)) Note("BUG: lift not up after 2s");
                    svc.RunUnderInspection(0, out fbI);
                    Note("inspection: " + fbI);
                }

                int moneyBefore = d.money;
                yield return FixDiscovered(svc, job, d);

                if (svc.IsLiftUp(0))
                {
                    if (svc.TryDeliverCompletedCar(0, out _, out string fbL)) Note("BUG: delivered with lift up");
                    else Note("lift-up delivery refused: " + fbL);
                    svc.ToggleLift(0, out _);
                    yield return 2.0f;
                }
                if (svc.TryDeliverCompletedCar(0, out _, out string fbV)) Note("BUG: delivered before the final check");
                else Note("pre-check delivery refused: " + fbV);

                if (!svc.RunFinalCheck(0, out string fbC))
                {
                    Note("final check: " + fbC);
                    if (KuzeyyakaAutoServiceComplex.IsComplaintFixed(job)) Note("BUG: final check failed although complaint fixed");
                    // complaint was a hidden wear part: inspect, fix, check again
                    svc.ToggleLift(0, out _); yield return 2.0f;
                    svc.RunUnderInspection(0, out _);
                    yield return FixDiscovered(svc, job, d);
                    if (svc.IsLiftUp(0)) { svc.ToggleLift(0, out _); yield return 2.0f; }
                    if (!svc.RunFinalCheck(0, out fbC)) Note("BUG: final check still failing: " + fbC);
                }
                else if (!KuzeyyakaAutoServiceComplex.IsComplaintFixed(job)) Note("BUG: final check passed with complaint unfixed");
                Note("final check: " + fbC);

                int labor = 0, hidden = 0;
                foreach (var fault in job.Faults)
                {
                    if (fault.IsFixed) labor += fault.LaborPayTl;
                    else if (!fault.Discovered) hidden++;
                }
                KuzeyyakaAutoServiceComplex.GetMechanicLevel(out int payLevel, out _, out _);
                float satisfaction = Mathf.Clamp(job.Satisfaction - 25f * hidden, 0f, 100f);
                int expectedPay = KuzeyyakaAutoServiceComplex.CalculateRepairPay(labor, 1f + (payLevel - 1) * .06f,
                    d.hasProObdScanner ? 1.15f : 1f, satisfaction, Mathf.Max(.4f, 1f - .25f * hidden),
                    NeighborhoodReputation.GetJobRewardMultiplier());
                if (satisfaction >= 90f && hidden == 0) expectedPay += KuzeyyakaAutoServiceComplex.CalculateRepairTip(expectedPay);
                if (!svc.TryDeliverCompletedCar(0, out int earned, out string fbD)) Note("BUG: delivery failed: " + fbD);
                else
                {
                    Note($"delivered +{earned} ₺ (spent on parts {moneyBefore - (d.money - earned)}): {fbD}");
                    if (skipInspection && job.Faults.Exists(f => !f.Discovered) && !fbD.Contains("geri döndü")) Note("BUG: hidden faults but no comeback penalty");
                    if (earned <= 0 || earned < expectedPay * 0.95f || earned > expectedPay * 1.5f) Note($"BUG: repair payout {earned}, expected {expectedPay} (x1..1.45 garage career bonus)");
                    int m1 = d.money;
                    if (svc.TryDeliverCompletedCar(0, out _, out _)) Note("BUG: paid twice");
                    if (d.money != m1) Note("BUG: money changed on second delivery");
                    if (!job.Paid) Note("BUG: job not marked paid");
                }
                yield return 1f;
            }

            for (int round = 0; round < 2; round++)
            {
                _context = $"wash#{round}";
                float waitT = 0f;
                while (!svc.HasParkedJob(1) && waitT < 40f) { yield return 0.5f; waitT += 0.5f; }
                if (!svc.HasParkedJob(1)) { Note("BUG: no wash car parked, state=" + svc.GetBayState(1)); break; }
                CustomerServiceJob job = svc.GetJob(1);
                AutoServiceSimPanel.EnsureInstance().Open(1);
                svc.AcceptJob(1);
                Note($"wash package {job.WashPackage} base {job.BaseWashReward}, heavy={string.Join("", System.Array.ConvertAll(job.HeavyMud, h => h ? "1" : "0"))}");
                if (KuzeyyakaAutoServiceComplex.GetWashProgressPct(job) != 0) Note("BUG: progress not 0 on a dirty car");

                if (svc.TryWashZone(1, 0, 2, out string r0)) Note("BUG: rinsed dirty panel"); else Note("dry-rinse refused: " + r0);
                svc.TryWashZone(1, -1, 0, out _);
                if (svc.TryWashZone(1, 0, 2, out string r1)) Note("BUG: rinsed without scrubbing"); else Note("rinse-before-scrub refused: " + r1);
                svc.TryWashZone(1, 0, 1, out _);
                if (KuzeyyakaAutoServiceComplex.GetWashPanelStage(job, 0) != WashPanelStage.Scrubbed) Note("BUG: panel 0 not Scrubbed");
                svc.TryWashZone(1, 0, 2, out string early);
                if (!job.Streaked[0]) Note("BUG: early rinse left no streak"); else Note("early rinse → streak ✓");
                if (svc.TryWashZone(1, 0, 3, out _)) Note("BUG: dried a streaked panel");
                svc.TryWashZone(1, -1, 0, out _); // re-foam the streaked panel
                if (job.WashZones[0] != WashZoneState.Foamed) Note("BUG: streaked panel not re-foamed");
                for (int z = 0; z < 8; z++) svc.TryWashZone(1, z, 1, out _);

                if (round == 0)
                {
                    var tmp = new SaveData();
                    svc.CaptureJobs(tmp);
                    svc.ReloadSavedJob(1, tmp.autoServiceWashJobJson);
                    float wr = 0f;
                    while (!svc.HasParkedJob(1) && wr < 5f) { yield return 0.25f; wr += 0.25f; }
                    CustomerServiceJob again = svc.GetJob(1);
                    bool same = again != null && again != job;
                    for (int z = 0; same && z < 8; z++)
                        same = KuzeyyakaAutoServiceComplex.GetWashPanelStage(again, z) == KuzeyyakaAutoServiceComplex.GetWashPanelStage(job, z);
                    if (!same) Note("BUG: wash progress lost on reload"); else Note("save/load mid-wash ✓");
                    if (again != null) job = again;
                }
                yield return 3.4f;
                for (int z = 0; z < 8; z++) svc.TryWashZone(1, z, 2, out _);
                int streaks = 0; for (int z = 0; z < 8; z++) if (job.Streaked[z]) streaks++;
                Note($"after rinse cleanliness {job.GetCleanlinessPct()}%, progress {KuzeyyakaAutoServiceComplex.GetWashProgressPct(job)}%, streaks {streaks}");
                if (streaks > 0) Note("BUG: streaks despite dwell + scrub");
                if (svc.TryDeliverCompletedCar(1, out _, out string wetD)) Note("BUG: delivered wet car"); else Note("wet delivery refused: " + wetD);
                if (svc.TryWashZone(1, 1, 4, out string wx)) Note("BUG: waxed wet paint"); else Note("wet wax refused: " + wx);
                for (int z = 0; z < 8; z++) svc.TryWashZone(1, z, 3, out _);
                if (KuzeyyakaAutoServiceComplex.GetWashProgressPct(job) != 100) Note("BUG: all panels dried but progress != 100");
                if (job.PackageNeedsInterior && svc.TryDeliverCompletedCar(1, out _, out _)) Note("BUG: delivered without package extras");
                for (int z = 0; z < 8; z++) if (job.PackageNeedsDetail || z < 4) svc.TryWashZone(1, z, 4, out _);
                if (job.PackageNeedsInterior) { svc.TryWashExtra(1, 0, out _); svc.TryWashExtra(1, 1, out _); }
                if (job.PackageNeedsDetail) svc.TryWashExtra(1, 2, out _);
                yield return 0.5f;
                if (!svc.TryDeliverCompletedCar(1, out int earned, out string fbW)) Note("BUG: wash delivery failed: " + fbW);
                else
                {
                    Note($"wash delivered +{earned} ₺ clean {job.GetCleanlinessPct()}%: {fbW}");
                    if (svc.TryDeliverCompletedCar(1, out _, out _)) Note("BUG: wash paid twice");
                }
                yield return 1f;
            }
            AutoServiceSimPanel.Instance?.Close();
            _context = "done";
            Note("autoservice run finished");
        }

        private static string WorkCaptions(out int count)
        {
            count = 0;
            var card = GameObject.Find("Workshop interaction");
            if (card == null || !card.activeInHierarchy) return null;
            var parts = new System.Collections.Generic.List<string>();
            foreach (var btn in card.GetComponentsInChildren<UnityEngine.UI.Button>(false))
            {
                count++;
                parts.Add(btn.GetComponentInChildren<UnityEngine.UI.Text>().text);
            }
            return string.Join(" | ", parts);
        }

        private static void ClickWork(int slot)
        {
            var card = GameObject.Find("Workshop interaction");
            var buttons = card != null ? card.GetComponentsInChildren<UnityEngine.UI.Button>(false) : null;
            if (buttons != null && slot < buttons.Length) buttons[slot].onClick.Invoke();
            else Note("BUG: no work button " + slot);
        }

        /// <summary>World prompts: talk → symptom sentence → accept, location-based hood action, card hides when Deniz walks away.</summary>
        private static IEnumerator WorldPromptSmoke(KuzeyyakaAutoServiceComplex svc, CustomerServiceJob job)
        {
            _context = "world-ui";
            var guest = GameObject.Find("Work_MechanicGuest");
            var hood = GameObject.Find("Work_Hood");
            if (guest == null || hood == null) { Note("BUG: work points missing"); yield break; }
            Vector3 g = guest.transform.position;
            Mode.FootController.TeleportTo(g + new Vector3(-1.1f, .3f, 0f), Quaternion.LookRotation(Vector3.right));
            yield return 0.8f;
            string caps = WorkCaptions(out int n);
            if (caps == null) { Note("BUG: no customer prompt next to the customer, nearest=" + (Mode.NearestInteractable ? Mode.NearestInteractable.name : "none")); yield break; }
            Note($"customer prompt [{n}]: {caps}");
            ClickWork(0); // Talk
            yield return 0.4f;
            caps = WorkCaptions(out n);
            var detail = GameObject.Find("Request");
            string said = detail ? detail.GetComponent<UnityEngine.UI.Text>().text : "";
            Note($"talk [{n}]: \"{said}\" → {caps}");
            if (!said.Contains(job.ComplaintTr) && !said.Contains(job.ComplaintEn)) Note("BUG: customer did not say the complaint sentence");
            if (n != 3) Note("BUG: expected accept / decline / later");
            ClickWork(0); // Accept
            yield return 0.4f;
            if (!job.Accepted) Note("BUG: world accept did not accept the job");

            Mode.FootController.TeleportTo(hood.transform.position + new Vector3(0f, .3f, .4f), Quaternion.LookRotation(Vector3.back));
            yield return 0.8f;
            caps = WorkCaptions(out n);
            Note($"hood prompt [{n}]: {caps}");
            if (caps == null || n != 1) Note("BUG: hood should offer exactly one first step (inspect)");

            Mode.FootController.TeleportTo(g + new Vector3(-14f, .3f, -10f), Quaternion.identity);
            yield return 0.8f;
            if (WorkCaptions(out _) != null) Note("BUG: work card still visible far from the car");
            else Note("card hidden when far ✓");
            _context = "mechanic#0";
        }

        private static IEnumerator FixDiscovered(KuzeyyakaAutoServiceComplex svc, CustomerServiceJob job, SaveData d)
        {
            for (int i = 0; i < job.Faults.Count; i++)
            {
                MechanicPartFault f = job.Faults[i];
                if (!f.Discovered || f.IsFixed) continue;
                if (f.NeedsLift && !svc.IsLiftUp(0)) { svc.ToggleLift(0, out _); yield return 2.0f; }
                if (!f.NeedsLift && !svc.IsLiftDown(0)) { svc.ToggleLift(0, out _); yield return 2.0f; }
                int guard = 0;
                while (!job.Faults[i].IsFixed && guard++ < 12)
                {
                    f = job.Faults[i];
                    if (KuzeyyakaAutoServiceComplex.StageIsTorque(f) && guard == 3 && i == 0)
                    {
                        if (svc.TryAdvanceStage(0, i, 0, 0.05f, out string fl)) Note("BUG: loose torque accepted");
                        else Note("loose torque refused: " + fl);
                        int m0 = d.money;
                        if (svc.TryAdvanceStage(0, i, 0, 0.95f, out string fs)) Note("BUG: stripping torque accepted");
                        else Note($"strip refused ({m0 - d.money} ₺): " + fs);
                    }
                    int opt = KuzeyyakaAutoServiceComplex.StageIsPart(f) && i % 2 == 1 ? 1 : 0;
                    if (!svc.TryAdvanceStage(0, i, opt, 0.5f, out string fa)) { Note($"BUG: stage refused {f.Id} st{f.Stage}: {fa}"); break; }
                    yield return 0.15f;
                }
                Note($"{f.Id}: fixed={job.Faults[i].IsFixed} perfect={job.Faults[i].IsPerfectFix} aftermarket={job.Faults[i].Aftermarket}");
            }
        }
    }
}
#endif
