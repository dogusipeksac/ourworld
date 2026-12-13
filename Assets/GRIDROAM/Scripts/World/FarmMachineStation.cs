using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// World object for a farm processing machine (Mandıra / Kazan) or the farm order board: keeps a floating
    /// status label and the interaction prompt live, glows when goods or deliverable orders are waiting, and
    /// handles the interaction (collect finished goods directly, otherwise open the farm workshop panel).
    /// </summary>
    public sealed class FarmMachineStation : MonoBehaviour
    {
        private bool _isOrderBoard;
        private FarmMachineKind _machine;
        private InteractableTrigger _trigger;
        private TextMesh _status;
        private GameObject _readyGlow;
        private float _refreshTimer;

        public bool IsOrderBoard => _isOrderBoard;
        public FarmMachineKind Machine => _machine;

        public void Initialize(bool isOrderBoard, FarmMachineKind machine, InteractableTrigger trigger, TextMesh status, GameObject readyGlow)
        {
            _isOrderBoard = isOrderBoard;
            _machine = machine;
            _trigger = trigger;
            _status = status;
            _readyGlow = readyGlow;
            Refresh();
        }

        private void OnEnable() => FarmEconomyManager.OnFarmDataChanged += Refresh;
        private void OnDisable() => FarmEconomyManager.OnFarmDataChanged -= Refresh;

        private void Update()
        {
            if (_readyGlow != null && _readyGlow.activeSelf)
            {
                float s = 0.30f + Mathf.Sin(Time.time * 3.2f) * 0.04f;
                _readyGlow.transform.localScale = new Vector3(s, s, s);
            }

            _refreshTimer -= Time.deltaTime;
            if (_refreshTimer > 0f) return;
            _refreshTimer = 1f;
            Refresh();
        }

        private void Refresh()
        {
            bool en = LocalizationService.IsEnglish;
            bool highlight;
            string label;
            string prompt;

            if (_isOrderBoard)
            {
                int active = FarmOrderManager.ActiveCount();
                int ready = FarmOrderManager.DeliverableCount();
                highlight = ready > 0;
                label = en
                    ? $"ORDER BOARD\n{active} orders" + (ready > 0 ? $" · {ready} ready" : string.Empty)
                    : $"SİPARİŞ PANOSU\n{active} sipariş" + (ready > 0 ? $" · {ready} hazır" : string.Empty);
                prompt = en ? "Farm Orders" : "Çiftlik Siparişleri";
            }
            else
            {
                string name = FarmProductionManager.MachineName(_machine, en);
                int ready = FarmProductionManager.ReadyCount(_machine);
                highlight = ready > 0;
                label = name.ToUpperInvariant() + "\n" + FarmProductionManager.StatusLine(_machine, en);
                prompt = ready > 0
                    ? (en ? $"Collect {ready} from {name}" : $"{name}: {ready} ürünü topla")
                    : (FarmProductionManager.IsOwned(_machine)
                        ? (en ? $"Use {name}" : $"{name} Kullan")
                        : (en ? $"Set up {name} ({FarmProductionManager.MachineCost(_machine)} ₺)" : $"{name} Kur ({FarmProductionManager.MachineCost(_machine)} ₺)"));
            }

            if (_status != null && _status.text != label) _status.text = label;
            if (_trigger != null) _trigger.SetCustomPrompt(prompt);
            if (_readyGlow != null && _readyGlow.activeSelf != highlight) _readyGlow.SetActive(highlight);
        }

        public void Interact(PlayerModeController mode)
        {
            if (!_isOrderBoard && FarmProductionManager.ReadyCount(_machine) > 0)
            {
                int n = FarmProductionManager.Collect(_machine, out string msg);
                if (n > 0)
                {
                    GameFeelAudio.SpawnBurst(transform.position + Vector3.up * 1.4f, new Color(0.98f, 0.86f, 0.40f), count: 14, spread: 0.6f);
                    mode?.RaiseStatusMessage(msg);
                    return;
                }
            }
            FarmWorkshopPanelController.EnsureInstance().Open(
                _isOrderBoard ? FarmWorkshopPanelController.Focus.Orders : FarmWorkshopPanelController.Focus.Production,
                _isOrderBoard ? (FarmMachineKind?)null : _machine);
        }
    }
}
