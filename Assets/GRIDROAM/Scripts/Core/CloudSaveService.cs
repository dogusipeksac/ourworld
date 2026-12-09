using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace OurWorld.Core
{
    /// <summary>
    /// Best-effort cloud backup of <see cref="SaveData"/> to Cloud Firestore over REST, reusing the
    /// Firebase Anonymous Auth session of <see cref="FeedbackService"/> (no native SDK).
    ///
    /// Documents (same payload, written atomically with one :commit):
    ///   saves/{anonymousUid}          – owner-only copy
    ///   recovery/{sha256(code)}       – copy reachable with the player's recovery code (device transfer)
    ///
    /// Uploads are debounced (at most once per <see cref="MinUploadIntervalSeconds"/>) and also fire when the
    /// app goes to the background. Uploads stay blocked until the startup check confirmed the cloud copy is
    /// not newer than what this device last synced, so another device's progress is never silently overwritten.
    /// Every failure (offline, unconfigured, rules) is swallowed: the game keeps running on the local save.
    /// </summary>
    public class CloudSaveService : MonoBehaviour
    {
        public const float MinUploadIntervalSeconds = 60f;
        private const float StartupCheckDelaySeconds = 5f;
        private const float StartupRetrySeconds = 45f;
        private const int MaxCodeLookupsPerWindow = 5;
        private const float CodeLookupWindowSeconds = 600f;

        private const string PrefCode = "gr_cs_code";
        private const string PrefSyncedTicks = "gr_cs_synced_ticks";
        private const string PrefLastOkTicks = "gr_cs_last_ok_ticks";
        private const string PrefDeviceId = "gr_cs_device";
        private const string PrefLastPlaySec = "gr_cs_last_play";
        private const string PrefCodeSeen = "gr_cs_code_seen";
        private const string PreRestoreFileName = "ourworld_save.pre_restore.json";
        private const double UndoWindowHours = 48.0;
        private const float CodeReminderPlaySeconds = 1800f;

        public enum State { Idle, Offline, Unconfigured, Checking, AwaitingDecision, Uploading, Synced, Error, ProgressRegressed }

        public static CloudSaveService Instance { get; private set; }

        public event Action OnStatusChanged;

        public State CurrentState { get; private set; } = State.Idle;
        public string LastError { get; private set; } = string.Empty;
        public bool StartupCheckDone => _startupChecked;
        public bool HasPendingChanges => _dirty;

        private SaveManager _boundManager;
        private bool _dirty;
        private int _dirtyVersion;
        private bool _uploading;
        private bool _checking;
        private bool _startupChecked;
        private float _lastUploadAttempt = -999f;
        private float _nextStartupCheckAt;
        private float _lookupWindowStart = -999f;
        private int _lookupsInWindow;
        private int _consecutiveFailures;

        // ------------------------------------------------------------------ public API

        public bool IsConfigured => FeedbackService.Instance != null && FeedbackService.Instance.IsConfigured;

        public static bool IsOnline => Application.internetReachability != NetworkReachability.NotReachable;

        /// <summary>
        /// True when the local save has far less play time than the last copy this device put in the cloud
        /// (typically "Yeni Oyun" / reset). Auto-uploads pause so the further-along cloud copy is not overwritten.
        /// </summary>
        public bool IsProgressRegressed
        {
            get
            {
                SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
                if (d == null) return false;
                return CloudSaveCodec.LooksLikeProgressReset(PlayerPrefs.GetInt(PrefLastPlaySec, 0), CurrentPlaySeconds(d));
            }
        }

        /// <summary>The player has real progress but has never opened the backup screen to see the recovery code.</summary>
        public bool CodeNeedsAttention
        {
            get
            {
                if (PlayerPrefs.GetInt(PrefCodeSeen, 0) != 0) return false;
                SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
                return d != null && d.totalPlayTimeSeconds >= CodeReminderPlaySeconds;
            }
        }

        public void MarkCodeSeen()
        {
            if (PlayerPrefs.GetInt(PrefCodeSeen, 0) != 0) return;
            PlayerPrefs.SetInt(PrefCodeSeen, 1);
            PlayerPrefs.Save();
        }

        /// <summary>A restore happened recently and the overwritten local save can still be brought back.</summary>
        public bool CanUndoLastRestore
        {
            get
            {
                try
                {
                    string path = PreRestorePath;
                    return File.Exists(path) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalHours <= UndoWindowHours;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>This device's recovery code (normalised, generated on first use).</summary>
        public string RecoveryCode
        {
            get
            {
                string code = CloudSaveCodec.NormalizeCode(PlayerPrefs.GetString(PrefCode, string.Empty));
                if (code == null)
                {
                    code = CloudSaveCodec.GenerateCode();
                    PlayerPrefs.SetString(PrefCode, code);
                    PlayerPrefs.Save();
                }
                return code;
            }
        }

        public string RecoveryCodeFormatted => CloudSaveCodec.FormatCode(RecoveryCode);

        public DateTime LastBackupUtc
        {
            get
            {
                long t = ReadLong(PrefLastOkTicks);
                return t > 0 ? new DateTime(t, DateTimeKind.Utc) : DateTime.MinValue;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("CloudSaveService");
            DontDestroyOnLoad(go);
            go.AddComponent<CloudSaveService>();
        }

        /// <summary>Uploads right away (ignores the debounce). Callback: (success, error message or null).</summary>
        public void BackupNow(Action<bool, string> onDone = null, bool overrideRegressionGuard = false)
        {
            if (!CanTalkToCloud(out string why))
            {
                onDone?.Invoke(false, why);
                return;
            }
            if (!_startupChecked)
            {
                onDone?.Invoke(false, LocalizationService.Bi("Buluttaki kayıt henüz kontrol edilmedi, biraz sonra tekrar dene.", "Cloud save not checked yet, try again shortly."));
                return;
            }
            if (SaveManager.Instance != null) SaveManager.Instance.Save();
            StartCoroutine(UploadRoutine(onDone, overrideRegressionGuard));
        }

        /// <summary>Re-downloads this device's own cloud copy and restores it (e.g. after an accidental "Yeni Oyun").</summary>
        public void RestoreOwnCloudCopy(Action<bool, string> onDone)
        {
            if (!CanTalkToCloud(out string why))
            {
                onDone?.Invoke(false, why);
                return;
            }
            StartCoroutine(FetchRoutine(CloudSaveCodec.CodeToDocId(RecoveryCode), (snap, err, notFound) =>
            {
                if (snap == null)
                {
                    onDone?.Invoke(false, notFound ? LocalizationService.Bi("Bulutta bu cihaza ait yedek yok.", "No cloud backup for this device.") : err);
                    return;
                }
                bool ok = ApplyRestore(snap, null, "regression_undo");
                onDone?.Invoke(ok, ok ? null : LastError);
            }));
        }

        /// <summary>Puts back the local save that the most recent restore replaced and applies it in place.</summary>
        public bool UndoLastRestore()
        {
            if (!CanUndoLastRestore || SaveManager.Instance == null) return false;
            string json;
            try { json = File.ReadAllText(PreRestorePath); }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CloudSave] Could not read pre-restore backup: {ex.Message}");
                return false;
            }
            if (!SaveManager.Instance.ReplaceWithExternalJson(json)) return false;

            try { File.Delete(PreRestorePath); }
            catch (Exception) { /* harmless */ }

            // The player explicitly wants this older state: let it become the cloud copy too.
            PlayerPrefs.SetInt(PrefLastPlaySec, CurrentPlaySeconds(SaveManager.Instance.Data));
            PlayerPrefs.Save();
            _startupChecked = true;
            _dirty = true;
            _lastUploadAttempt = -999f;
            AnalyticsService.LogEvent("cloud_restore_undo");
            ApplyRestoredSaveInPlace();
            return true;
        }

        /// <summary>Looks up the cloud save stored under a recovery code (typed on another device).</summary>
        public void FetchByCode(string rawCode, Action<CloudSaveSnapshot, string> onDone)
        {
            if (onDone == null) return;
            string code = CloudSaveCodec.NormalizeCode(rawCode);
            if (code == null)
            {
                onDone(null, LocalizationService.Bi("Kod geçersiz. 20 karakterlik kodu kontrol et.", "Invalid code. Check the 20-character code."));
                return;
            }
            if (!CanTalkToCloud(out string why))
            {
                onDone(null, why);
                return;
            }
            if (Time.unscaledTime - _lookupWindowStart > CodeLookupWindowSeconds)
            {
                _lookupWindowStart = Time.unscaledTime;
                _lookupsInWindow = 0;
            }
            if (++_lookupsInWindow > MaxCodeLookupsPerWindow)
            {
                onDone(null, LocalizationService.Bi("Çok fazla deneme yaptın. Birkaç dakika sonra tekrar dene.", "Too many attempts. Try again in a few minutes."));
                return;
            }

            StartCoroutine(FetchRoutine(CloudSaveCodec.CodeToDocId(code), (snap, err, notFound) =>
            {
                if (notFound) onDone(null, LocalizationService.Bi("Bu koda ait bulut yedeği bulunamadı.", "No cloud backup found for this code."));
                else onDone(snap, err);
            }));
        }

        /// <summary>
        /// Replaces the local save with a cloud snapshot and applies it to the running world in place. When <paramref name="adoptCode"/>
        /// is given (restore on a new device) that code becomes this device's code, so the backup keeps living under it.
        /// </summary>
        public bool ApplyRestore(CloudSaveSnapshot snap, string adoptCode, string source)
        {
            if (snap == null || SaveManager.Instance == null) return false;

            BackupLocalFileBeforeRestore();
            if (!SaveManager.Instance.ReplaceWithExternalJson(snap.SaveJson))
            {
                LastError = LocalizationService.Bi("Buluttaki kayıt okunamadı.", "The cloud save could not be read.");
                SetState(State.Error);
                return false;
            }

            string code = CloudSaveCodec.NormalizeCode(adoptCode);
            if (code != null) PlayerPrefs.SetString(PrefCode, code);
            WriteLong(PrefSyncedTicks, snap.SavedAtTicks);
            PlayerPrefs.SetInt(PrefLastPlaySec, Math.Max(0, snap.PlaySeconds));
            PlayerPrefs.Save();

            _startupChecked = true;
            _consecutiveFailures = 0;
            _dirty = false; // the restored data is identical to the cloud copy
            AnalyticsService.LogEvent("cloud_restore", ("source", source ?? "unknown"), ("value", snap.Missions));
            SetState(State.Synced);
            ApplyRestoredSaveInPlace();
            return true;
        }

        /// <summary>The player chose to keep this device's progress over a newer cloud copy: allow uploading again.</summary>
        public void KeepLocalOverCloud(CloudSaveSnapshot snap)
        {
            if (snap != null) WriteLong(PrefSyncedTicks, snap.SavedAtTicks);
            // Explicit choice: the local save wins, so the regression guard must not block it.
            PlayerPrefs.SetInt(PrefLastPlaySec, SaveManager.Instance != null ? CurrentPlaySeconds(SaveManager.Instance.Data) : 0);
            PlayerPrefs.Save();
            _startupChecked = true;
            _dirty = true;
            _lastUploadAttempt = -999f;
            AnalyticsService.LogEvent("cloud_keep_local");
            SetState(State.Idle);
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (string.IsNullOrEmpty(PlayerPrefs.GetString(PrefDeviceId, string.Empty)))
            {
                PlayerPrefs.SetString(PrefDeviceId, Guid.NewGuid().ToString("N"));
                PlayerPrefs.Save();
            }
            _nextStartupCheckAt = Time.unscaledTime + StartupCheckDelaySeconds;
        }

        private void OnDestroy()
        {
            Unbind();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_boundManager != SaveManager.Instance) Bind(SaveManager.Instance);

            if (!_startupChecked)
            {
                if (!_checking && CurrentState != State.AwaitingDecision && Time.unscaledTime >= _nextStartupCheckAt)
                {
                    _nextStartupCheckAt = Time.unscaledTime + StartupRetrySeconds;
                    if (CanTalkToCloud(out _) && SaveManager.Instance != null) StartCoroutine(StartupCheckRoutine());
                }
                return;
            }

            if (_dirty && !_uploading
                && Time.unscaledTime - _lastUploadAttempt >= CloudSaveCodec.RetryDelaySeconds(_consecutiveFailures, MinUploadIntervalSeconds)
                && CanTalkToCloud(out _))
            {
                if (IsProgressRegressed)
                {
                    if (CurrentState != State.ProgressRegressed) SetState(State.ProgressRegressed);
                    return;
                }
                StartCoroutine(UploadRoutine(null, false));
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused || !_startupChecked || _uploading || !CanTalkToCloud(out _)) return;
            if (SaveManager.Instance != null) SaveManager.Instance.Save(); // capture the very latest state first
            if (_dirty && !IsProgressRegressed) StartCoroutine(UploadRoutine(null, false));
        }

        private void Bind(SaveManager mgr)
        {
            Unbind();
            _boundManager = mgr;
            if (_boundManager != null) _boundManager.OnSaveUpdated += HandleSaveUpdated;
        }

        private void Unbind()
        {
            if (_boundManager != null) _boundManager.OnSaveUpdated -= HandleSaveUpdated;
            _boundManager = null;
        }

        private void HandleSaveUpdated(SaveData _)
        {
            _dirty = true;
            _dirtyVersion++;
        }

        // ------------------------------------------------------------------ routines

        private IEnumerator StartupCheckRoutine()
        {
            _checking = true;
            SetState(State.Checking);
            CloudSaveSnapshot snap = null;
            string err = null;
            bool notFound = false;
            yield return FetchRoutine(CloudSaveCodec.CodeToDocId(RecoveryCode), (s, e, nf) => { snap = s; err = e; notFound = nf; });
            _checking = false;

            if (notFound)
            {
                _startupChecked = true; // nothing in the cloud yet -> first upload will create it
                _dirty = true;
                SetState(State.Idle);
                yield break;
            }
            if (snap == null)
            {
                LastError = err ?? string.Empty;
                SetState(IsOnline ? State.Error : State.Offline); // retried later
                yield break;
            }

            long synced = ReadLong(PrefSyncedTicks);
            string myDevice = PlayerPrefs.GetString(PrefDeviceId, string.Empty);
            bool ownWrite = !string.IsNullOrEmpty(snap.DeviceId) && snap.DeviceId == myDevice;
            if (ownWrite || snap.SavedAtTicks <= synced + TimeSpan.TicksPerSecond)
            {
                if (snap.SavedAtTicks > synced) WriteLong(PrefSyncedTicks, snap.SavedAtTicks);
                _startupChecked = true;
                SetState(State.Synced);
                yield break;
            }

            // Another device wrote a newer save under this code: ask the player.
            SetState(State.AwaitingDecision);
            AnalyticsService.LogEvent("cloud_newer_found", ("value", snap.Missions));
            OurWorld.UI.CloudBackupOverlay.ShowStartupRestorePrompt(snap);
        }

        private IEnumerator UploadRoutine(Action<bool, string> onDone, bool overrideRegressionGuard)
        {
            if (_uploading)
            {
                onDone?.Invoke(false, LocalizationService.Bi("Yedekleme zaten sürüyor.", "A backup is already running."));
                yield break;
            }
            SaveManager mgr = SaveManager.Instance;
            FeedbackService fb = FeedbackService.Instance;
            if (mgr == null || mgr.Data == null || fb == null)
            {
                onDone?.Invoke(false, null);
                yield break;
            }

            if (!overrideRegressionGuard && IsProgressRegressed)
            {
                SetState(State.ProgressRegressed);
                onDone?.Invoke(false, LocalizationService.Bi("Buluttaki kayıt daha ileride; üzerine yazmak için onay gerekli.",
                    "The cloud save is further along; confirm to overwrite it."));
                yield break;
            }

            _uploading = true;
            _lastUploadAttempt = Time.unscaledTime;
            int versionAtStart = _dirtyVersion;
            SetState(State.Uploading);

            string saveJson = null;
            try { saveJson = JsonUtility.ToJson(mgr.Data, false); }
            catch (Exception ex) { Debug.LogWarning($"[CloudSave] Serialize failed: {ex.Message}"); }

            if (string.IsNullOrEmpty(saveJson) || saveJson.Length > CloudSaveCodec.MaxSaveJsonChars)
            {
                _uploading = false;
                Fail(LocalizationService.Bi("Kayıt buluta yüklenemeyecek kadar büyük.", "Save is too large to upload."), onDone);
                yield break;
            }

            yield return fb.EnsureAuthRoutine();
            string token = fb.CurrentIdToken;
            string uid = fb.CurrentUid;
            if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(uid))
            {
                _uploading = false;
                Fail(LocalizationService.Bi("Bulut bağlantısı doğrulanamadı.", "Could not authenticate with the cloud."), onDone);
                yield break;
            }

            long ticks = Math.Max(DateTime.UtcNow.Ticks, ReadLong(PrefSyncedTicks) + 1);
            SaveData d = mgr.Data;
            string appVer = string.IsNullOrWhiteSpace(Application.version) ? "1.0.0" : Application.version.Trim();
            string fields = CloudSaveCodec.BuildFieldsJson(saveJson, ticks, d.schemaVersion,
                Mathf.Clamp(Mathf.RoundToInt(d.totalPlayTimeSeconds), 0, int.MaxValue), d.money,
                d.completedMissionIds != null ? d.completedMissionIds.Count : 0,
                appVer, Application.platform.ToString(), PlayerPrefs.GetString(PrefDeviceId, string.Empty), uid);
            string projectId = fb.FirebaseProjectId;
            string body = CloudSaveCodec.BuildCommitJson(projectId, fields,
                "saves/" + uid, "recovery/" + CloudSaveCodec.CodeToDocId(RecoveryCode));
            string url = $"https://firestore.googleapis.com/v1/projects/{projectId}/databases/(default)/documents:commit";

            using (UnityWebRequest req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.timeout = 20;
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("Authorization", "Bearer " + token);
                yield return req.SendWebRequest();

                _uploading = false;
                if (req.result != UnityWebRequest.Result.Success)
                {
                    if (req.responseCode == 401) fb.InvalidateIdToken();
                    Debug.LogWarning($"[CloudSave] Upload failed: {req.responseCode} {req.error}");
                    string msg = req.responseCode == 403
                        ? LocalizationService.Bi("Bulut yedeğine izin verilmedi.", "Cloud backup permission denied.")
                        : (IsOnline ? string.Format(LocalizationService.Bi("Yedek yüklenemedi ({0}).", "Backup upload failed ({0})."), req.responseCode)
                                    : LocalizationService.Bi("İnternet bağlantısı yok.", "No internet connection."));
                    Fail(msg, onDone);
                    yield break;
                }
            }

            WriteLong(PrefSyncedTicks, ticks);
            WriteLong(PrefLastOkTicks, DateTime.UtcNow.Ticks);
            PlayerPrefs.SetInt(PrefLastPlaySec, CurrentPlaySeconds(d));
            PlayerPrefs.Save();
            _consecutiveFailures = 0;
            if (_dirtyVersion == versionAtStart) _dirty = false;
            LastError = string.Empty;
            SetState(State.Synced);
            AnalyticsService.LogEvent("cloud_backup_upload", ("value", saveJson.Length));
            onDone?.Invoke(true, null);
        }

        private IEnumerator FetchRoutine(string docId, Action<CloudSaveSnapshot, string, bool> onDone)
        {
            FeedbackService fb = FeedbackService.Instance;
            if (fb == null)
            {
                onDone(null, null, false);
                yield break;
            }
            yield return fb.EnsureAuthRoutine();
            string token = fb.CurrentIdToken;
            if (string.IsNullOrEmpty(token))
            {
                onDone(null, LocalizationService.Bi("Bulut bağlantısı doğrulanamadı.", "Could not authenticate with the cloud."), false);
                yield break;
            }

            string url = $"https://firestore.googleapis.com/v1/projects/{fb.FirebaseProjectId}/databases/(default)/documents/recovery/{docId}";
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = 20;
                req.SetRequestHeader("Authorization", "Bearer " + token);
                yield return req.SendWebRequest();

                if (req.responseCode == 404)
                {
                    onDone(null, null, true);
                    yield break;
                }
                if (req.result != UnityWebRequest.Result.Success)
                {
                    if (req.responseCode == 401) fb.InvalidateIdToken();
                    Debug.LogWarning($"[CloudSave] Fetch failed: {req.responseCode} {req.error}");
                    string msg = req.responseCode == 403
                        ? LocalizationService.Bi("Bulut yedeğine izin verilmedi.", "Cloud backup permission denied.")
                        : (IsOnline ? string.Format(LocalizationService.Bi("Bulut yedeği alınamadı ({0}).", "Could not fetch cloud backup ({0})."), req.responseCode)
                                    : LocalizationService.Bi("İnternet bağlantısı yok.", "No internet connection."));
                    onDone(null, msg, false);
                    yield break;
                }

                CloudSaveSnapshot snap = null;
                try { snap = CloudSaveCodec.ParseDocument(req.downloadHandler.text); }
                catch (Exception ex) { Debug.LogWarning($"[CloudSave] Parse failed: {ex.Message}"); }
                if (snap == null) onDone(null, LocalizationService.Bi("Buluttaki kayıt okunamadı.", "The cloud save could not be read."), false);
                else onDone(snap, null, false);
            }
        }

        // ------------------------------------------------------------------ helpers

        private bool CanTalkToCloud(out string why)
        {
            if (SaveManager.SuppressPersistence)
            {
                why = "persistence suppressed (bot playtest)";
                return false;
            }
            if (!IsConfigured)
            {
                why = LocalizationService.Bi("Bulut yedeği bu sürümde ayarlı değil.", "Cloud backup is not configured in this build.");
                if (CurrentState != State.Unconfigured) SetState(State.Unconfigured);
                return false;
            }
            if (!IsOnline)
            {
                why = LocalizationService.Bi("İnternet bağlantısı yok.", "No internet connection.");
                if (CurrentState != State.Offline && CurrentState != State.AwaitingDecision) SetState(State.Offline);
                return false;
            }
            why = null;
            return true;
        }

        private void Fail(string message, Action<bool, string> onDone)
        {
            _consecutiveFailures = Math.Min(_consecutiveFailures + 1, 16);
            LastError = message ?? string.Empty;
            SetState(IsOnline ? State.Error : State.Offline);
            onDone?.Invoke(false, message);
        }

        private void SetState(State s)
        {
            CurrentState = s;
            try { OnStatusChanged?.Invoke(); }
            catch (Exception ex) { Debug.LogWarning($"[CloudSave] Status listener threw: {ex.Message}"); }
        }

        private static string PreRestorePath => Path.Combine(Application.persistentDataPath, PreRestoreFileName);

        private static int CurrentPlaySeconds(SaveData d)
        {
            return d == null ? 0 : Mathf.Clamp(Mathf.RoundToInt(d.totalPlayTimeSeconds), 0, int.MaxValue);
        }

        /// <summary>
        /// Pushes a freshly replaced save into the running world, mirroring the main menu's in-place
        /// "reset progress" flow (the game never reloads its scene, and several DontDestroyOnLoad systems
        /// build world content only once, so a scene reload is not safe). Systems that read
        /// SaveManager.Data on demand pick the new values up automatically; OnSaveLoaded listeners
        /// (time of day, needs, backpack, stunt jumps) were notified by ReplaceWithExternalJson.
        /// The player stays where they are; the next save records that position.
        /// </summary>
        private static void ApplyRestoredSaveInPlace()
        {
            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            try
            {
                if (OurWorld.Jobs.JobManager.Instance != null && OurWorld.Jobs.JobManager.Instance.HasActiveJob)
                {
                    OurWorld.Jobs.JobManager.Instance.CancelActiveJob(silent: true);
                }

                OurWorld.Player.PlayerModeController mode = OurWorld.Player.PlayerModeController.Instance;
                if (mode != null)
                {
                    mode.FootController?.ApplySavedAppearance();
                    if (mode.PlayerSedan != null && data != null) mode.PlayerSedan.ApplyTuningFromSave(data);
                }

                OurWorld.Missions.MissionManager.Instance?.StartFromSavedProgress();
            }
            catch (Exception ex)
            {
                // Never break the game: the save on disk is already correct and a restart applies it fully.
                Debug.LogWarning($"[CloudSave] In-place apply partially failed: {ex.Message}");
            }
        }

        private static void BackupLocalFileBeforeRestore()
        {
            try
            {
                if (SaveManager.Instance == null || SaveManager.Instance.Data == null) return;
                File.WriteAllText(PreRestorePath, JsonUtility.ToJson(SaveManager.Instance.Data, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CloudSave] Could not write pre-restore backup: {ex.Message}");
            }
        }

        private static long ReadLong(string key)
        {
            return long.TryParse(PlayerPrefs.GetString(key, "0"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : 0L;
        }

        private static void WriteLong(string key, long value)
        {
            PlayerPrefs.SetString(key, value.ToString(CultureInfo.InvariantCulture));
        }
    }
}
