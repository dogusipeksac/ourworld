using OurWorld.Core;
using UnityEngine;

namespace OurWorld.Player
{
    public enum InteractableKind
    {
        Npc,
        PlayerVehicle,
        InspectObject,
        PickupPackage,
        Door,
        Seat,
        PaintableHouse,
        TownVehicle,
        JobBoard,
        ShopCounter,
        Bed,
        FuelPump,
        VendingMachine,
        TownCitizen,
        HomeAppliance,
        MosquePrayer,
        StreetCat,
        Football,
        CarryableProp,
        AtmTerminal,
        Bicycle,
        Tennis,
        Motorcycle,
        ShopItem,
        SportsArena,
        FarmPlot,
        FarmAnimal,
        FarmMarket,
        FarmBoard,
        GarageRepairBay,
        GarageModBoard,
        FishingPier,
        CarWashStation,
        HomeDecorBoard,
        HomeMangal,
        FarmMachine,
        FarmOrderBoard,
        HouseLoot,
        StreetGig,
        ServicePoint
    }

    /// <summary>
    /// Marks any world object the player can interact with
    /// (NPC, Vehicle, Clue, Package, Door, Seat, PaintableHouse, TownVehicle,
    /// JobBoard, ShopCounter, ShopItem, Bed, FuelPump, VendingMachine).
    /// </summary>
    public class InteractableTrigger : MonoBehaviour
    {
        /// <summary>Every active trigger in the scene, maintained without FindObjectsByType allocations.</summary>
        public static readonly System.Collections.Generic.List<InteractableTrigger> AllActive =
            new System.Collections.Generic.List<InteractableTrigger>(256);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetActiveRegistry()
        {
            AllActive.Clear();
            TriggerActivated = null;
            TriggerConfigured = null;
        }

        internal static event System.Action<InteractableTrigger> TriggerActivated;
        internal static event System.Action<InteractableTrigger> TriggerConfigured;

        private void OnEnable()
        {
            AllActive.Add(this);
            TriggerActivated?.Invoke(this);
        }

        private void OnDisable() => AllActive.Remove(this);

        [SerializeField] private InteractableKind kind = InteractableKind.Npc;
        [SerializeField] private string interactableId = "npc_mechanic";
        [SerializeField] private string promptLocalizationKey = "ui.btn.talk";
        [SerializeField] private float interactionRadius = 3.2f;
        [SerializeField] private string customPromptText = string.Empty;
        private string _customPromptEn = string.Empty;

        public InteractableKind Kind => kind;
        public string InteractableId => interactableId;
        public string PromptLocalizationKey => promptLocalizationKey;
        public float InteractionRadius => interactionRadius;

        /// <summary>
        /// Active job objective (e.g. a courier drop): treated like the current mission target when picking the
        /// interact prompt — never hidden by line of sight and preferred over props standing on the same spot.
        /// </summary>
        public bool IsPriorityTarget { get; set; }

        private bool _movesAtRuntime;

        /// <summary>
        /// True when this trigger's transform (or a parent) is repositioned at runtime so the spatial index
        /// keeps it in the dynamic list instead of freezing it in its initial static grid cell.
        /// </summary>
        public bool MovesAtRuntime
        {
            get => _movesAtRuntime;
            set
            {
                if (_movesAtRuntime == value) return;
                _movesAtRuntime = value;
                if (value) TriggerConfigured?.Invoke(this);
            }
        }

        public void Configure(InteractableKind newKind, string id, string promptKey, float radius)
        {
            kind = newKind;
            interactableId = id;
            promptLocalizationKey = promptKey;
            interactionRadius = radius;
            TriggerConfigured?.Invoke(this);
        }

        public void SetCustomPrompt(string text) => SetCustomPrompt(text, string.Empty);

        public void SetCustomPrompt(string textTr, string textEn)
        {
            textTr ??= string.Empty;
            textEn ??= string.Empty;
            if (customPromptText == textTr && _customPromptEn == textEn) return;
            customPromptText = textTr;
            _customPromptEn = textEn;
            // The pill on screen was only refreshed when the player walked to another trigger.
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null && mode.NearestInteractable == this) mode.RefreshCurrentInteractPrompt();
        }

        public string GetLocalizedPrompt()
        {
            bool isEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
            if (kind == InteractableKind.ShopCounter && PlayerShoppingCart.HasActiveItems)
            {
                string prefix = isEn ? "Pay at Checkout" : "Kasada Öde";
                return $"{prefix} · {PlayerShoppingCart.ActiveSummary}";
            }
            if (!string.IsNullOrEmpty(customPromptText))
            {
                return (isEn && !string.IsNullOrEmpty(_customPromptEn)) ? _customPromptEn : customPromptText;
            }
            return LocalizationService.Tr(promptLocalizationKey, isEn ? "Interact" : "Etkileş");
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.31f, 0.70f, 0.66f, 0.65f);
            Gizmos.DrawWireSphere(transform.position, interactionRadius);
        }
#endif
    }
}
