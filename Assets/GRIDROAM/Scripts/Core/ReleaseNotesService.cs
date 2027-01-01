using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.Core
{
    [Serializable]
    public class ReleaseHighlightItem
    {
        public string id;
        public string version;
        public string category = "community";
        public string requestedBy;
        public string titleTr;
        public string titleEn;
        public string descriptionTr;
        public string descriptionEn;
        public string[] tagsTr;
        public string[] tagsEn;
        public bool fromLiveFirestore;

        public string GetTitle(bool isTr) =>
            isTr
                ? (!string.IsNullOrWhiteSpace(titleTr) ? titleTr : titleEn)
                : (!string.IsNullOrWhiteSpace(titleEn) ? titleEn : titleTr);

        public string GetDescription(bool isTr) =>
            isTr
                ? (!string.IsNullOrWhiteSpace(descriptionTr) ? descriptionTr : descriptionEn)
                : (!string.IsNullOrWhiteSpace(descriptionEn) ? descriptionEn : descriptionTr);

        public string[] GetTags(bool isTr)
        {
            string[] preferred = isTr ? tagsTr : tagsEn;
            if (preferred != null && preferred.Length > 0) return preferred;
            string[] fallback = isTr ? tagsEn : tagsTr;
            return fallback != null && fallback.Length > 0 ? fallback : Array.Empty<string>();
        }
    }

    [Serializable]
    public class ReleaseHighlightsCatalog
    {
        public string version = "1.0.0";
        public int buildCode = 1;
        public string headerTr = "YENİ SÜRÜMDE NELER EKLENDİ?";
        public string headerEn = "WHAT'S NEW IN THIS VERSION";
        public List<ReleaseHighlightItem> items = new List<ReleaseHighlightItem>();
    }

    /// <summary>
    /// Loads bundled `Resources/ReleaseHighlights.json` AND merges any live Firestore `feedback`
    /// items whose `status` was marked `"done"` by the developer, then automatically presents
    /// the swipeable <see cref="WhatsNewOverlay"/> once per new app version!
    /// Players can also re-open it anytime via <see cref="ShowNow(bool)"/>.
    /// </summary>
    public class ReleaseNotesService : MonoBehaviour
    {
        public static ReleaseNotesService Instance { get; private set; }

        private const string PrefSeenVersionKey = "gr_whats_new_seen_version";
        private const string ResourcePath = "ReleaseHighlights";

        private ReleaseHighlightsCatalog _catalog;
        private readonly List<ReleaseHighlightItem> _mergedItems = new List<ReleaseHighlightItem>();
        private bool _autoShowChecked;

        public string VersionKey =>
            $"{(_catalog != null && !string.IsNullOrWhiteSpace(_catalog.version) ? _catalog.version : Application.version)}_{AppVersionCode.Current}";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("ReleaseNotesService");
            DontDestroyOnLoad(go);
            go.AddComponent<ReleaseNotesService>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            LoadBundledCatalog();
        }

        private void Start()
        {
            StartCoroutine(AutoShowOnNewVersionRoutine());
        }

        private IEnumerator AutoShowOnNewVersionRoutine()
        {
            if (_autoShowChecked) yield break;
            _autoShowChecked = true;

            // Wait briefly for the initial Remote Config check (up to 3s) so Force/Soft Update always wins over What's New
            float rcWait = 0f;
            while (AppUpdateService.Instance != null && !AppUpdateService.Instance.HasCompletedInitialCheck && rcWait < 3.0f)
            {
                rcWait += 0.15f;
                yield return new WaitForSecondsRealtime(0.15f);
            }

            // Give startup & UI transitions a short head start so gates never overlap
            yield return new WaitForSecondsRealtime(0.5f);

            string seen = PlayerPrefs.GetString(PrefSeenVersionKey, string.Empty);
            if (seen == VersionKey)
            {
                yield break;
            }

            // Wait cleanly if a Force/Soft Update, Maintenance overlay, Main Menu, or active Sport Match is in progress
            while (AppUpdateOverlay.IsShowing ||
                   MainMenuController.IsMenuActive ||
                   (PlayerModeController.Instance != null &&
                    (PlayerModeController.Instance.CurrentMode == ControlMode.Tennis ||
                     PlayerModeController.Instance.CurrentMode == ControlMode.ArenaSport)))
            {
                yield return new WaitForSecondsRealtime(0.4f);
            }

            ShowNow(markSeen: true);
        }

        /// <summary>Opens the swipeable "What's New" community showcase carousel.</summary>
        public void ShowNow(bool markSeen = false)
        {
            if (_catalog == null) LoadBundledCatalog();
            if (_catalog == null || _catalog.items == null || _catalog.items.Count == 0)
            {
                return;
            }

            StartCoroutine(PrepareAndShowRoutine(markSeen));
        }

        private IEnumerator PrepareAndShowRoutine(bool markSeen)
        {
            _mergedItems.Clear();

            // Fetch live Firestore `feedback` items marked status == "done" (best-effort, 2.5s cap so launch stays snappy)
            List<CommunityMessage> completedCommunity = null;
            bool fetchDone = false;

            if (FeedbackService.Instance != null && FeedbackService.Instance.IsConfigured &&
                Application.internetReachability != NetworkReachability.NotReachable)
            {
                FeedbackService.Instance.FetchRecentMessages(30, (msgs, _) =>
                {
                    if (msgs != null)
                    {
                        completedCommunity = new List<CommunityMessage>();
                        for (int i = 0; i < msgs.Count; i++)
                        {
                            if (string.Equals(msgs[i].Status, "done", StringComparison.OrdinalIgnoreCase))
                            {
                                completedCommunity.Add(msgs[i]);
                            }
                        }
                    }
                    fetchDone = true;
                });

                float wait = 0f;
                while (!fetchDone && wait < 2.2f)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            // 1. Live Firestore completed community requests appear FIRST so credited players see their names right away!
            if (completedCommunity != null && completedCommunity.Count > 0)
            {
                int maxLive = Mathf.Min(completedCommunity.Count, 8);
                for (int i = 0; i < maxLive; i++)
                {
                    CommunityMessage m = completedCommunity[i];
                    string sender = string.IsNullOrWhiteSpace(m.SenderName) ? "Topluluk Oyuncusu" : m.SenderName.Trim();
                    string cat = m.Category == "bug" ? "mechanic" : "community";
                    _mergedItems.Add(new ReleaseHighlightItem
                    {
                        id = $"live_done_{i}",
                        category = cat,
                        requestedBy = sender,
                        titleTr = $"{sender} İstedi, Biz Ekledik!",
                        titleEn = $"Requested by {sender} — Now Live!",
                        descriptionTr = m.Text,
                        descriptionEn = m.Text,
                        fromLiveFirestore = true
                    });
                }
            }

            // 2. Append curated bundled release highlights for the current release version only
            List<ReleaseHighlightItem> currentVersionItems = FilterCurrentVersionItems(_catalog);
            for (int i = 0; i < currentVersionItems.Count; i++)
            {
                _mergedItems.Add(currentVersionItems[i]);
            }

            if (_mergedItems.Count == 0) yield break;

            // A first-time player sees the opening film without this card on top of it
            while (StoryIntroOverlay.IsShowing) yield return null;

            if (markSeen)
            {
                PlayerPrefs.SetString(PrefSeenVersionKey, VersionKey);
                PlayerPrefs.Save();
            }

            string lang = LocalizationService.Instance != null ? LocalizationService.Instance.CurrentLanguage : "tr";
            bool isTr = string.IsNullOrEmpty(lang) || lang.StartsWith("tr", StringComparison.OrdinalIgnoreCase);
            string header = isTr ? _catalog.headerTr : _catalog.headerEn;

            WhatsNewOverlay.Show(header, _mergedItems, isTr);
        }

        private void LoadBundledCatalog()
        {
            TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null || string.IsNullOrWhiteSpace(asset.text))
            {
                _catalog = new ReleaseHighlightsCatalog();
                return;
            }

            try
            {
                _catalog = JsonUtility.FromJson<ReleaseHighlightsCatalog>(asset.text) ?? new ReleaseHighlightsCatalog();
                if (_catalog.items == null) _catalog.items = new List<ReleaseHighlightItem>();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ReleaseNotes] ReleaseHighlights.json parse hatası: {e.Message}");
                _catalog = new ReleaseHighlightsCatalog();
            }
        }

        /// <summary>
        /// Returns only the highlights belonging to <paramref name="catalog"/>.version so older
        /// versions never leak into the in-game "What's New" carousel even if archived items remain in JSON.
        /// </summary>
        public static List<ReleaseHighlightItem> FilterCurrentVersionItems(ReleaseHighlightsCatalog catalog)
        {
            List<ReleaseHighlightItem> result = new List<ReleaseHighlightItem>();
            if (catalog == null || catalog.items == null || catalog.items.Count == 0)
            {
                return result;
            }

            string catalogVersion = NormalizeVersion(catalog.version);
            string catalogDigits = ExtractVersionDigits(catalogVersion);

            if (string.IsNullOrEmpty(catalogVersion))
            {
                for (int i = 0; i < catalog.items.Count; i++)
                {
                    if (catalog.items[i] != null) result.Add(catalog.items[i]);
                }
                return result;
            }

            for (int i = 0; i < catalog.items.Count; i++)
            {
                ReleaseHighlightItem item = catalog.items[i];
                if (item == null) continue;
                if (BelongsToVersion(item, catalogVersion, catalogDigits))
                {
                    result.Add(item);
                }
            }

            if (result.Count == 0)
            {
                for (int i = 0; i < catalog.items.Count; i++)
                {
                    if (catalog.items[i] != null) result.Add(catalog.items[i]);
                }
            }

            return result;
        }

        private static bool BelongsToVersion(ReleaseHighlightItem item, string catalogVersion, string catalogDigits)
        {
            if (!string.IsNullOrWhiteSpace(item.version))
            {
                return string.Equals(NormalizeVersion(item.version), catalogVersion, StringComparison.OrdinalIgnoreCase);
            }

            if (TryExtractIdVersionDigits(item.id, out string idDigits) && !string.IsNullOrEmpty(catalogDigits))
            {
                return string.Equals(idDigits, catalogDigits, StringComparison.Ordinal);
            }

            return true;
        }

        private static string NormalizeVersion(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string trimmed = raw.Trim();
            if (trimmed.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(1).Trim();
            }
            return trimmed;
        }

        private static string ExtractVersionDigits(string normalizedVersion)
        {
            if (string.IsNullOrEmpty(normalizedVersion)) return string.Empty;
            System.Text.StringBuilder sb = new System.Text.StringBuilder(normalizedVersion.Length);
            for (int i = 0; i < normalizedVersion.Length; i++)
            {
                if (char.IsDigit(normalizedVersion[i])) sb.Append(normalizedVersion[i]);
            }
            return sb.ToString();
        }

        private static bool TryExtractIdVersionDigits(string id, out string digits)
        {
            digits = string.Empty;
            if (string.IsNullOrWhiteSpace(id)) return false;

            int idx = id.LastIndexOf("_v", StringComparison.OrdinalIgnoreCase);
            if (idx < 0 || idx + 2 >= id.Length) return false;

            for (int i = idx + 2; i < id.Length; i++)
            {
                if (!char.IsDigit(id[i])) return false;
            }

            digits = id.Substring(idx + 2);
            return digits.Length > 0;
        }
    }
}
