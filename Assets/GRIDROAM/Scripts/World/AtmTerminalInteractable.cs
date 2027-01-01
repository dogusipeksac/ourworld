using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Interactive Sultanbeyli neighborhood ATM kiosk:
    /// - Claims persistent neighborhood income (+75 ₺ every 90 s of play time, saved in SaveData).
    /// - Paid services require explicit two-step confirmation (press E to preview vehicle & cost,
    ///   press E again within 6 s to confirm) so a player never spends money accidentally:
    ///   (1) Sokak Kedilerine Mama Bağışı (25 ₺ -> +35 Enerji)
    ///   (2) En Yakın / Son Kullanılan Araç Bakım & Yakıt Çeki (45 ₺ -> %100 tamir & depo)
    /// </summary>
    public class AtmTerminalInteractable : MonoBehaviour
    {
        private const float IncomeCooldownSeconds = 90f;

        [SerializeField] private string bankName = "Kuzeyyaka Mahalle ATM";

        public void Configure(string displayName)
        {
            bankName = displayName;
        }

        private void Start()
        {
            OrientScreenTowardNearestRoad();
        }

        /// <summary>
        /// Ensures street ATMs always face their screen (-local Z on Istanbul_ATM.fbx) toward the adjacent asphalt road,
        /// never backward into the grass!
        /// </summary>
        private void OrientScreenTowardNearestRoad()
        {
            if (name.IndexOf("Mall", System.StringComparison.OrdinalIgnoreCase) >= 0) return;

            Vector3 origin = transform.position + Vector3.up * 1.5f;
            Vector3[] dirs = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
            for (int i = 0; i < dirs.Length; i++)
            {
                Vector3 probe = origin + dirs[i] * 3.8f;
                if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore) && hit.collider != null)
                {
                    string cn = hit.collider.name.ToLowerInvariant();
                    if (cn.Contains("asphalt") || cn.Contains("road") || cn.Contains("street") || cn.Contains("avenue"))
                    {
                        // WorldKit.Place("Prop_ATM") faces +local Z; legacy Istanbul_ATM.fbx faces -local Z.
                        bool screenFacesForward = transform.Find("Prop_ATM") != null;
                        transform.rotation = Quaternion.LookRotation(screenFacesForward ? dirs[i] : -dirs[i], Vector3.up);
                        return;
                    }
                }
            }
        }

        private float _quickRepairPreviewUntil = -10f;

        public void Use(PlayerModeController mode)
        {
            if (mode == null || SaveManager.Instance == null || SaveManager.Instance.Data == null) return;
            if (PlayerActionAnimator.IsBusyOn(mode)) return;

            // 1. Drive-up roadside ATM service: immediately repair & refuel the driven vehicle (45 ₺)
            if (mode.IsDriving && mode.CurrentVehicle != null)
            {
                ExecutePaidService(mode, SaveManager.Instance.Data, 1, mode.CurrentVehicle);
                return;
            }

            // 2. Two-step roadside confirm on foot when the player parked a damaged / low-fuel car next to the ATM
            SedanVehicleController nearbyCar = ResolveServiceVehicle(mode);
            if (nearbyCar != null && (nearbyCar.transform.position - transform.position).sqrMagnitude <= 15f * 15f)
            {
                VehicleDamageSystem dmg = nearbyCar.GetComponent<VehicleDamageSystem>();
                bool needsQuickService = (dmg != null && dmg.HealthNormalized < 0.85f) || nearbyCar.Fuel < 0.25f;
                if (needsQuickService)
                {
                    if (Time.unscaledTime <= _quickRepairPreviewUntil)
                    {
                        _quickRepairPreviewUntil = -10f;
                        ExecutePaidService(mode, SaveManager.Instance.Data, 1, nearbyCar);
                        return;
                    }
                    _quickRepairPreviewUntil = Time.unscaledTime + 6.5f;
                    bool en = LocalizationService.IsEnglish;
                    GameFeelAudio.PlayUiClick();
                    mode.RaiseStatusMessage(en
                        ? $"🔧 {bankName}: Quick Vehicle Repair & 100% Fuel (45 ₺) — Press Interact again within 6s to confirm!"
                        : $"🔧 {bankName}: Hızlı Araç Tamir & %100 Yakıt (45 ₺) — Onaylamak için 6 sn içinde tekrar bas!");
                    return;
                }
            }

            // 3. Otherwise open the full interactive Bank & ATM panel (Savings +3%/day, Loans, Credit Score, Bills & Services)
            BankAtmPanelController.EnsureInstance().Open(bankName, this, mode);
        }

        public int GetStipendRemainingSeconds()
        {
            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (data == null) return 0;
            if (data.lastAtmClaimPlayTimeSeconds < 0f) return 0;
            float elapsed = data.totalPlayTimeSeconds - data.lastAtmClaimPlayTimeSeconds;
            return Mathf.Max(0, Mathf.CeilToInt(IncomeCooldownSeconds - elapsed));
        }

        public bool ClaimStipendFromUi(PlayerModeController mode, out string feedback)
        {
            feedback = string.Empty;
            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (data == null) return false;
            bool isEn = LocalizationService.IsEnglish;
            int remain = GetStipendRemainingSeconds();
            if (remain > 0)
            {
                feedback = isEn
                    ? $"Daily stipend will be ready in {remain}s."
                    : $"Günlük mahalle geliri {remain} sn sonra tekrar alınabilir.";
                return false;
            }
            data.lastAtmClaimPlayTimeSeconds = data.totalPlayTimeSeconds;
            SaveManager.Instance.AddMoney(75);
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            GameFeelAudio.SpawnBurst(transform.position + Vector3.up * 1.4f, new Color(0.28f, 0.92f, 0.56f), count: 12, spread: 0.5f);
            feedback = isEn
                ? $"{bankName}: Daily neighborhood stipend withdrawn! (+75 ₺ · Balance: {data.money} ₺)"
                : $"{bankName}: Günlük mahalle geliri çekildi! (+75 ₺ · Bakiye: {data.money} ₺)";
            mode?.RaiseStatusMessage(feedback);
            return true;
        }

        public void ExecuteServiceFromUi(PlayerModeController mode, int serviceIdx, out string feedback)
        {
            feedback = string.Empty;
            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (data == null || mode == null) return;
            SedanVehicleController targetCar = serviceIdx == 1 ? ResolveServiceVehicle(mode) : null;
            int beforeMoney = data.money;
            ExecutePaidService(mode, data, serviceIdx, targetCar);
            bool isEn = LocalizationService.IsEnglish;
            if (data.money != beforeMoney)
            {
                feedback = serviceIdx == 0
                    ? (isEn ? "Street cat food donation confirmed! (-25 ₺ · +35 Energy)" : "Sokak kedilerine mama bağışı yapıldı! (-25 ₺ · +35 Enerji)")
                    : (isEn ? "Vehicle repaired & refueled 100%! (-45 ₺)" : "Aracın tamir edildi ve yakıt %100 doldu! (-45 ₺)");
            }
            else
            {
                feedback = isEn ? "Could not complete service (check wallet or nearby car)." : "İşlem yapılamadı (bakiyeni veya yakınındaki aracı kontrol et).";
            }
        }

        private void ExecutePaidService(PlayerModeController mode, SaveData data, int serviceIdx, SedanVehicleController targetCar)
        {
            bool isEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
            if (serviceIdx == 0)
            {
                if (!SaveManager.Instance.TrySpend(25))
                {
                    mode.RaiseStatusMessage(isEn ? $"{bankName}: Insufficient balance (25 ₺ needed · Balance: {data.money} ₺)." : $"{bankName}: Yetersiz bakiye (25 ₺ gerekli · Bakiye: {data.money} ₺).");
                    return;
                }
                if (PlayerNeedsController.Instance != null)
                {
                    PlayerNeedsController.Instance.RestoreEnergy(35f);
                }
                GameFeelAudio.PlayCatMeow();
                GameFeelAudio.SpawnBurst(transform.position + Vector3.up * 1.35f, new Color(1.0f, 0.78f, 0.30f), count: 12, spread: 0.5f);
                mode.RaiseStatusMessage(isEn ? $"{bankName}: Street cat food donation confirmed! (-25 ₺ · +35 Energy)" : $"{bankName}: Selman Sokağı kedilerine mama bağışı onaylandı! (-25 ₺ · +35 Enerji)");
                return;
            }

            if (targetCar == null)
            {
                targetCar = ResolveServiceVehicle(mode);
            }
            if (targetCar == null)
            {
                mode.RaiseStatusMessage(isEn ? $"{bankName}: No nearby vehicle found to service (no charge)." : $"{bankName}: Bakım uygulanacak uygun araç bulunamadı (ücret alınmadı).");
                return;
            }
            if (!SaveManager.Instance.TrySpend(45))
            {
                mode.RaiseStatusMessage(isEn ? $"{bankName}: Insufficient balance (45 ₺ needed · Balance: {data.money} ₺)." : $"{bankName}: Yetersiz bakiye (45 ₺ gerekli · Bakiye: {data.money} ₺).");
                return;
            }

            targetCar.SetFuel(1f);
            VehicleDamageSystem dmg = targetCar.GetComponent<VehicleDamageSystem>();
            if (dmg != null) dmg.RepairFull();
            if (targetCar == mode.PlayerSedan && data != null)
            {
                data.vehicleCareBodyDamage = 0f;
                data.vehicleCareEngineDamage = 0f;
                targetCar.RepairVehicleCareVisuals();
                SaveManager.Instance.Save();
            }
            GameFeelAudio.PlayMilestoneFanfare();
            GameFeelAudio.SpawnBurst(targetCar.transform.position + Vector3.up * 1.2f, new Color(0.32f, 0.88f, 1.0f), count: 12, spread: 0.7f);
            mode.RaiseStatusMessage(isEn ? $"{bankName}: {(targetCar == mode.PlayerSedan ? "Your car" : "Car")} fully repaired & 100% fuel! (-45 ₺)" : $"{bankName}: {(targetCar == mode.PlayerSedan ? "Aracın" : "Araç")} tamamen onarıldı & yakıt %100! (-45 ₺)");
        }

        private SedanVehicleController ResolveServiceVehicle(PlayerModeController mode)
        {
            if (mode.CurrentVehicle != null) return mode.CurrentVehicle;
            // The player's own car first: "nearest car" used to pick a parked stranger's car next to the ATM, charging
            // 45 ₺ to repair it while the player's broken car stayed broken.
            if (mode.PlayerSedan != null && (mode.PlayerSedan.transform.position - transform.position).sqrMagnitude < 40f * 40f)
                return mode.PlayerSedan;

            SedanVehicleController[] allCars = FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude);
            SedanVehicleController nearest = null;
            float bestDistSq = 28f * 28f;
            Vector3 p = transform.position;
            for (int i = 0; i < allCars.Length; i++)
            {
                SedanVehicleController c = allCars[i];
                if (c == null) continue;
                float dSq = (c.transform.position - p).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    nearest = c;
                }
            }

            return nearest != null ? nearest : mode.PlayerSedan;
        }
    }
}
