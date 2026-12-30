#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEditor;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// Omni playtest bot (-botMode omni):
    ///   -botPart walk|use|all
    ///   -botHalf 0|1           (checkerboard 100 m tiles: ((tx + tz) &amp; 1) == half)
    ///   -botBox "x0,z0,x1,z1"  (optional world-space bounding box)
    ///   -botResume [1]         (resume from Logs/Omni/&lt;part&gt;_&lt;half&gt;_progress.json)
    ///   -botOnly &lt;id&gt;          (reproduce a single finding id, cell "cx,cz", or trigger key)
    /// Outputs: Logs/Omni/&lt;part&gt;_&lt;half&gt;_{findings.json,coverage.tsv,coverage.png,report.md,progress.json}
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private const string OmniDirRel = "Logs/Omni";
        private const string OmniShotsSubdir = "Omni/shots";
        private const float OmniTileSize = 100f;
        private const float OmniCellSize = 8f;
        private const int OmniMaxShotsPerRun = 80;
        private const double OmniDeadlineSafetySeconds = 20.0;
        private const double OmniProgressIntervalSeconds = 60.0;

        private struct OmniBoundsBox
        {
            public bool Active;
            public float MinX, MaxX, MinZ, MaxZ;

            public bool Contains(float x, float z)
            {
                return !Active || (x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ);
            }

            public bool IntersectsTile(float tx0, float tz0, float tx1, float tz1)
            {
                return !Active || !(tx1 < MinX || tx0 > MaxX || tz1 < MinZ || tz0 > MaxZ);
            }
        }

        [Serializable]
        private sealed class OmniFinding
        {
            public string id = string.Empty;
            public string severity = "P2";
            public string type = string.Empty;
            public string part = string.Empty;
            public string objectName = string.Empty;
            public string rootKey = string.Empty;
            public float x;
            public float y;
            public float z;
            public string context = string.Empty;
            public string expected = string.Empty;
            public string actual = string.Empty;
            public string screenshot = string.Empty;
            public string reproCommand = string.Empty;
            public int count = 1;
            public string triggerKey = string.Empty;
            public int cellX = -999999;
            public int cellZ = -999999;
        }

        [Serializable]
        private sealed class OmniFindingsDoc
        {
            public string part = string.Empty;
            public string half = string.Empty;
            public string box = string.Empty;
            public string generatedUtc = string.Empty;
            public float elapsedSeconds;
            public bool stoppedForDeadline;
            public int p0Count;
            public int p1Count;
            public int p2Count;
            public int editorSearchNoiseCount;
            public int shotsTaken;
            public int totalTeleports;
            public List<OmniFinding> findings = new List<OmniFinding>();
        }

        [Serializable]
        private sealed class OmniWalkCellRecord
        {
            public int cx;
            public int cz;
            public float wx;
            public float wz;
            public string status = "unvisited"; // stepped | failed | water | building | unreachable | unvisited
            public string reason = string.Empty;
        }

        [Serializable]
        private sealed class OmniUseRecord
        {
            public string key = string.Empty;
            public string kind = string.Empty;
            public string id = string.Empty;
            public float x;
            public float y;
            public float z;
            public string status = "unvisited"; // passed | no_prompt | dead | stuck_after | skipped
            public string detail = string.Empty;
        }

        [Serializable]
        private sealed class OmniProgressDoc
        {
            public string part = string.Empty;
            public string half = string.Empty;
            public string box = string.Empty;
            public bool completed;
            public float elapsedSeconds;
            public int shotsTaken;
            public int totalTeleports;
            public int editorSearchNoiseCount;
            public List<string> doneTiles = new List<string>();
            public List<OmniWalkCellRecord> walkCells = new List<OmniWalkCellRecord>();
            public List<string> doneUseKeys = new List<string>();
            public List<string> plannedUseKeys = new List<string>();
            public List<OmniUseRecord> useRecords = new List<OmniUseRecord>();
            public List<OmniFinding> findings = new List<OmniFinding>();
        }

        private static string _omniPart = "walk";
        private static string _omniActivePart = "walk";
        private static int _omniHalf = -1;
        private static string _omniBoxRaw = string.Empty;
        private static OmniBoundsBox _omniBox;
        private static bool _omniResume;
        private static string _omniOnlyRaw = string.Empty;
        private static OmniFinding _omniOnlyTarget;

        private static double _omniRunStart;
        private static double _omniLastProgressFlush;
        private static bool _omniStoppedForDeadline;
        private static int _omniShotsTaken;
        private static int _omniEditorSearchNoiseCount;
        private static int _omniTotalTeleports;
        private static readonly Dictionary<string, int> _omniTeleportReasons = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly List<string> _omniStatusMessages = new List<string>();

        private static readonly Dictionary<string, OmniFinding> _omniFindingsByRoot = new Dictionary<string, OmniFinding>(StringComparer.Ordinal);
        private static readonly List<OmniFinding> _omniFindings = new List<OmniFinding>();
        private static readonly HashSet<string> _omniDoneTiles = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<long, OmniWalkCellRecord> _omniWalkCells = new Dictionary<long, OmniWalkCellRecord>();
        private static readonly HashSet<string> _omniDoneUseKeys = new HashSet<string>(StringComparer.Ordinal);
        private static readonly List<string> _omniPlannedUseKeys = new List<string>();
        private static readonly Dictionary<string, OmniUseRecord> _omniUseRecords = new Dictionary<string, OmniUseRecord>(StringComparer.Ordinal);

        private static GameHUDController _omniHud;
        private static bool _omniHooksActive;

        // ------------------------------------------------------------------ entrypoint
        private static IEnumerator Play_omni()
        {
            _omniPart = (Arg("-botPart", "walk") ?? "walk").Trim().ToLowerInvariant();
            if (_omniPart != "walk" && _omniPart != "use" && _omniPart != "all") _omniPart = "walk";
            _omniHalf = OmniArgInt("-botHalf", -1);
            if (_omniHalf != 0 && _omniHalf != 1) _omniHalf = -1;
            _omniBoxRaw = (Arg("-botBox", "") ?? string.Empty).Trim();
            _omniBox = OmniParseBox(_omniBoxRaw);
            _omniResume = OmniArgBool("-botResume");
            _omniOnlyRaw = (Arg("-botOnly", "") ?? string.Empty).Trim();
            _omniOnlyTarget = null;

            OmniResetState();
            Directory.CreateDirectory(OmniDirRel);
            Directory.CreateDirectory(Path.Combine("Logs", OmniShotsSubdir));

            if (!string.IsNullOrEmpty(_omniOnlyRaw))
            {
                _omniOnlyTarget = OmniFindSavedFinding(_omniOnlyRaw);
                if (_omniOnlyTarget != null && !string.IsNullOrEmpty(_omniOnlyTarget.part))
                {
                    _omniPart = _omniOnlyTarget.part;
                    Note($"omni -botOnly resolved '{_omniOnlyRaw}' -> part={_omniPart} type={_omniOnlyTarget.type} pos=({_omniOnlyTarget.x:F1},{_omniOnlyTarget.y:F1},{_omniOnlyTarget.z:F1})");
                }
            }

            yield return FishBoot();
            if (Mode == null || Hub == null || Mode.FootController == null)
            {
                Note("FATAL: omni boot failed — PlayerModeController/InputHub/FootController missing");
                yield break;
            }

            SaveManager.SuppressPersistence = true;
            _omniHud = UnityEngine.Object.FindAnyObjectByType<GameHUDController>();
            _omniRunStart = EditorApplication.timeSinceStartup;
            _omniLastProgressFlush = _omniRunStart;

            OmniAttachHooks();
            try
            {
                if (_omniPart == "all")
                {
                    _omniActivePart = "walk";
                    if (_omniResume) OmniLoadProgress("walk");
                    yield return OmniRunWalk();
                    OmniWriteReports("walk", completed: !_omniStoppedForDeadline);

                    if (!OmniTimeUp())
                    {
                        OmniResetPartResults();
                        _omniActivePart = "use";
                        if (_omniResume) OmniLoadProgress("use");
                        yield return OmniRunUse();
                    }
                }
                else if (_omniPart == "walk")
                {
                    _omniActivePart = "walk";
                    if (_omniResume) OmniLoadProgress("walk");
                    yield return OmniRunWalk();
                }
                else if (_omniPart == "use")
                {
                    _omniActivePart = "use";
                    if (_omniResume) OmniLoadProgress("use");
                    yield return OmniRunUse();
                }
            }
            finally
            {
                if (Hub != null)
                {
                    Hub.SetTouchMove(Vector2.zero);
                    Hub.SetTouchSprint(false);
                }
                OmniDetachHooks();
                OmniWriteReports(_omniActivePart, completed: !_omniStoppedForDeadline);
            }
        }

        // ------------------------------------------------------------------ hooks & state
        private static void OmniResetState()
        {
            _omniStoppedForDeadline = false;
            _omniShotsTaken = 0;
            _omniEditorSearchNoiseCount = 0;
            _omniTotalTeleports = 0;
            _omniTeleportReasons.Clear();
            _omniStatusMessages.Clear();
            OmniResetPartResults();
        }

        private static void OmniResetPartResults()
        {
            _omniFindingsByRoot.Clear();
            _omniFindings.Clear();
            _omniDoneTiles.Clear();
            _omniWalkCells.Clear();
            _omniDoneUseKeys.Clear();
            _omniPlannedUseKeys.Clear();
            _omniUseRecords.Clear();
            _omniShotsTaken = 0;
            _omniEditorSearchNoiseCount = 0;
            _omniTotalTeleports = 0;
            _omniTeleportReasons.Clear();
        }

        private static void OmniAttachHooks()
        {
            if (_omniHooksActive) return;
            _omniHooksActive = true;
            Application.logMessageReceived -= OmniOnLog;
            Application.logMessageReceived += OmniOnLog;
            if (Mode != null)
            {
                Mode.OnStatusMessage -= OmniOnStatusMessage;
                Mode.OnStatusMessage += OmniOnStatusMessage;
            }
        }

        private static void OmniDetachHooks()
        {
            if (!_omniHooksActive) return;
            _omniHooksActive = false;
            Application.logMessageReceived -= OmniOnLog;
            if (Mode != null) Mode.OnStatusMessage -= OmniOnStatusMessage;
        }

        private static void OmniOnStatusMessage(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            string clean = msg.Replace('\n', ' ').Replace('\r', ' ');
            _omniStatusMessages.Add(clean);
            if (_omniStatusMessages.Count > 500) _omniStatusMessages.RemoveRange(0, 100);
        }

        private static void OmniOnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (string.IsNullOrEmpty(msg) || msg.StartsWith("[Bot]", StringComparison.Ordinal)) return;

            if (OmniIsPureEditorSearchStack(stack))
            {
                _omniEditorSearchNoiseCount++;
                return;
            }

            string firstLine = msg.Split('\n')[0];
            string firstFrame = (stack ?? string.Empty)
                .Split('\n')
                .FirstOrDefault(l => l.Contains("OurWorld") || l.Contains("Assets/")) ?? string.Empty;
            string objKey = string.IsNullOrEmpty(firstFrame) ? firstLine : firstFrame.Trim();
            if (objKey.Length > 72) objKey = objKey.Substring(0, 72);

            Vector3 pos = Mode != null ? Mode.ActiveWorldPosition : Vector3.zero;
            string sev = type == LogType.Exception || type == LogType.Assert ? "P0" : "P1";
            string ftype = type == LogType.Exception ? "game_exception" : "game_error";
            string detail = firstLine + (string.IsNullOrEmpty(firstFrame) ? string.Empty : " @ " + firstFrame.Trim());
            OmniRecordFinding(
                severity: sev,
                type: ftype,
                part: _omniActivePart,
                objectName: objKey,
                pos: pos,
                expected: "Zero runtime errors or exceptions from game code.",
                actual: detail,
                captureShot: false);
        }

        private static bool OmniIsPureEditorSearchStack(string stack)
        {
            if (string.IsNullOrEmpty(stack)) return false;
            string[] lines = stack.Split('\n');
            bool sawSearch = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                if (l.Length == 0) continue;
                if (l.Contains("OurWorld") || l.Contains("Assets/")) return false;
                if (l.Contains("UnityEditor.Search")) { sawSearch = true; continue; }
                // Unity internal dispatch frames above/below Search (e.g. UnityEngine.UIElements / EditorApplication)
                if (l.StartsWith("UnityEngine.", StringComparison.Ordinal) ||
                    l.StartsWith("UnityEditor.", StringComparison.Ordinal) ||
                    l.StartsWith("System.", StringComparison.Ordinal))
                    continue;
                return false;
            }
            return sawSearch;
        }

        // ------------------------------------------------------------------ time & CLI helpers
        private static bool OmniTimeUp()
        {
            if (EditorApplication.timeSinceStartup >= _deadline - OmniDeadlineSafetySeconds)
            {
                _omniStoppedForDeadline = true;
                return true;
            }
            return false;
        }

        private static IEnumerator OmniNextFrame()
        {
            int f = Time.frameCount;
            while (Time.frameCount == f) yield return null;
        }

        private static string OmniHalfTag() => _omniHalf < 0 ? "all" : _omniHalf.ToString(CultureInfo.InvariantCulture);

        private static string OmniFilePrefix(string part) => Path.Combine(OmniDirRel, $"{part}_{OmniHalfTag()}");

        private static int OmniArgInt(string name, int def)
        {
            string s = Arg(name, "");
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : def;
        }

        private static bool OmniArgBool(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], name, StringComparison.Ordinal)) continue;
                if (i + 1 < args.Length && !args[i + 1].StartsWith("-", StringComparison.Ordinal))
                {
                    string v = args[i + 1].Trim().ToLowerInvariant();
                    return v == "1" || v == "true" || v == "yes";
                }
                return true;
            }
            return false;
        }

        private static OmniBoundsBox OmniParseBox(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return default;
            string[] p = raw.Split(',');
            if (p.Length != 4) return default;
            if (!float.TryParse(p[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float x0) ||
                !float.TryParse(p[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float z0) ||
                !float.TryParse(p[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float x1) ||
                !float.TryParse(p[3].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float z1))
                return default;
            return new OmniBoundsBox
            {
                Active = true,
                MinX = Mathf.Min(x0, x1),
                MaxX = Mathf.Max(x0, x1),
                MinZ = Mathf.Min(z0, z1),
                MaxZ = Mathf.Max(z0, z1)
            };
        }

        private static (int tx, int tz) OmniTileCoords(float x, float z)
        {
            int tx = Mathf.FloorToInt((x - OurWorldCartographicMap.WorldMinX) / OmniTileSize);
            int tz = Mathf.FloorToInt((z - OurWorldCartographicMap.WorldMinZ) / OmniTileSize);
            return (tx, tz);
        }

        private static bool OmniInSelectedHalf(int tx, int tz)
        {
            return _omniHalf < 0 || (((tx + tz) & 1) == _omniHalf);
        }

        private static bool OmniInSelectedHalfWorld(float x, float z)
        {
            var (tx, tz) = OmniTileCoords(x, z);
            return OmniInSelectedHalf(tx, tz);
        }

        private static long OmniCellKey(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        private static void OmniRecordTeleport(string reason)
        {
            _omniTotalTeleports++;
            _omniTeleportReasons.TryGetValue(reason, out int c);
            _omniTeleportReasons[reason] = c + 1;
        }

        private static string OmniGetHierarchyPath(Transform t, int maxDepth = 4)
        {
            if (t == null) return "(null)";
            string s = t.name;
            Transform cur = t.parent;
            for (int i = 0; i < maxDepth && cur != null; i++, cur = cur.parent)
                s = cur.name + "/" + s;
            return s;
        }

        private static string OmniSanitizeObjectName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "none";
            string s = raw.Replace("(Clone)", string.Empty).Trim();
            if (s.Length > 64) s = s.Substring(0, 64);
            return s;
        }

        private static string OmniStableHashHex(string text)
        {
            unchecked
            {
                uint h = 2166136261u;
                for (int i = 0; i < text.Length; i++)
                {
                    h ^= text[i];
                    h *= 16777619u;
                }
                return h.ToString("x8", CultureInfo.InvariantCulture);
            }
        }

        private static void OmniSafeCloseExternalPanels()
        {
            // Never click any purchase, ad, or cloud upload/restore button — close overlays directly.
            if (PremiumStorePanel.Instance != null && PremiumStorePanel.Instance.IsOpen)
                PremiumStorePanel.Instance.Close();
            if (CloudBackupOverlay.Instance != null && CloudBackupOverlay.Instance.IsOpen)
                CloudBackupOverlay.Instance.Close();
        }

        // ------------------------------------------------------------------ findings & screenshots
        private static OmniFinding OmniRecordFinding(
            string severity,
            string type,
            string part,
            string objectName,
            Vector3 pos,
            string expected,
            string actual,
            bool captureShot = true,
            string triggerKey = "",
            int cellX = -999999,
            int cellZ = -999999,
            Vector3? shotEye = null,
            Vector3? shotLook = null)
        {
            string cleanObj = OmniSanitizeObjectName(objectName);
            int bx = Mathf.FloorToInt(pos.x / 10f);
            int bz = Mathf.FloorToInt(pos.z / 10f);
            string rootKey = $"{type}|{cleanObj}|{bx}_{bz}";

            if (_omniFindingsByRoot.TryGetValue(rootKey, out OmniFinding existing))
            {
                existing.count++;
                return existing;
            }

            string id = $"omni_{part}_{type}_{OmniStableHashHex(rootKey)}";
            string shotRel = string.Empty;
            if (captureShot && _omniShotsTaken < OmniMaxShotsPerRun)
            {
                shotRel = OmniCaptureShot(id, shotEye, shotLook);
            }

            string repro = $"-botMode omni -botPart {part} -botOnly {id}";
            var f = new OmniFinding
            {
                id = id,
                severity = severity,
                type = type,
                part = part,
                objectName = cleanObj,
                rootKey = rootKey,
                x = pos.x,
                y = pos.y,
                z = pos.z,
                context = _context ?? part,
                expected = expected ?? string.Empty,
                actual = actual ?? string.Empty,
                screenshot = shotRel,
                reproCommand = repro,
                count = 1,
                triggerKey = triggerKey ?? string.Empty,
                cellX = cellX,
                cellZ = cellZ
            };
            _omniFindingsByRoot[rootKey] = f;
            _omniFindings.Add(f);
            Note($"[OMNI {severity}] {type} ({cleanObj}) @ ({pos.x:F1},{pos.y:F1},{pos.z:F1}): {actual}");
            return f;
        }

        private static string OmniCaptureShot(string findingId, Vector3? eye, Vector3? look)
        {
            if (_omniShotsTaken >= OmniMaxShotsPerRun || Camera.main == null) return string.Empty;
            try
            {
                Directory.CreateDirectory(Path.Combine("Logs", OmniShotsSubdir));
                string relNoExt = OmniShotsSubdir + "/" + findingId;
                FishShot(relNoExt, eye, look, 1280, 720);
                _omniShotsTaken++;
                return "Logs/" + relNoExt + ".png";
            }
            catch (Exception e)
            {
                Note($"omni shot failed for {findingId}: {e.Message}");
                return string.Empty;
            }
        }

        private static OmniFinding OmniFindSavedFinding(string id)
        {
            if (!Directory.Exists(OmniDirRel)) return null;
            foreach (string path in Directory.GetFiles(OmniDirRel, "*_findings.json"))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    OmniFindingsDoc doc = JsonUtility.FromJson<OmniFindingsDoc>(json);
                    if (doc?.findings == null) continue;
                    OmniFinding match = doc.findings.FirstOrDefault(f => string.Equals(f.id, id, StringComparison.OrdinalIgnoreCase));
                    if (match != null) return match;
                }
                catch { /* ignore malformed historical file */ }
            }
            return null;
        }

        // ------------------------------------------------------------------ progress & resume
        private static void OmniMaybeFlushProgress(bool force = false)
        {
            double now = EditorApplication.timeSinceStartup;
            if (!force && now - _omniLastProgressFlush < OmniProgressIntervalSeconds) return;
            _omniLastProgressFlush = now;
            OmniSaveProgress(_omniActivePart, completed: false);
        }

        private static void OmniSaveProgress(string part, bool completed)
        {
            try
            {
                Directory.CreateDirectory(OmniDirRel);
                var doc = new OmniProgressDoc
                {
                    part = part,
                    half = OmniHalfTag(),
                    box = _omniBoxRaw,
                    completed = completed,
                    elapsedSeconds = (float)(EditorApplication.timeSinceStartup - _omniRunStart),
                    shotsTaken = _omniShotsTaken,
                    totalTeleports = _omniTotalTeleports,
                    editorSearchNoiseCount = _omniEditorSearchNoiseCount,
                    doneTiles = _omniDoneTiles.ToList(),
                    walkCells = _omniWalkCells.Values.ToList(),
                    doneUseKeys = _omniDoneUseKeys.ToList(),
                    plannedUseKeys = _omniPlannedUseKeys.ToList(),
                    useRecords = _omniUseRecords.Values.ToList(),
                    findings = _omniFindings
                };
                string path = OmniFilePrefix(part) + "_progress.json";
                File.WriteAllText(path, JsonUtility.ToJson(doc, true), Encoding.UTF8);
            }
            catch (Exception e)
            {
                Note("omni progress save failed: " + e.Message);
            }
        }

        private static void OmniLoadProgress(string part)
        {
            string path = OmniFilePrefix(part) + "_progress.json";
            if (!File.Exists(path)) return;
            try
            {
                OmniProgressDoc doc = JsonUtility.FromJson<OmniProgressDoc>(File.ReadAllText(path, Encoding.UTF8));
                if (doc == null) return;
                _omniShotsTaken = doc.shotsTaken;
                _omniTotalTeleports = doc.totalTeleports;
                _omniEditorSearchNoiseCount = doc.editorSearchNoiseCount;
                if (doc.doneTiles != null)
                    foreach (string t in doc.doneTiles) _omniDoneTiles.Add(t);
                if (doc.walkCells != null)
                    foreach (OmniWalkCellRecord c in doc.walkCells) _omniWalkCells[OmniCellKey(c.cx, c.cz)] = c;
                if (doc.doneUseKeys != null)
                    foreach (string k in doc.doneUseKeys) _omniDoneUseKeys.Add(k);
                if (doc.plannedUseKeys != null)
                {
                    _omniPlannedUseKeys.Clear();
                    foreach (string k in doc.plannedUseKeys)
                        if (!string.IsNullOrEmpty(k)) _omniPlannedUseKeys.Add(k);
                }
                if (doc.useRecords != null)
                    foreach (OmniUseRecord r in doc.useRecords) _omniUseRecords[r.key] = r;
                if (doc.findings != null)
                {
                    foreach (OmniFinding f in doc.findings)
                    {
                        if (string.IsNullOrEmpty(f.rootKey) || _omniFindingsByRoot.ContainsKey(f.rootKey)) continue;
                        _omniFindingsByRoot[f.rootKey] = f;
                        _omniFindings.Add(f);
                    }
                }
                Note($"omni resume loaded from {path}: tiles={_omniDoneTiles.Count}, walkCells={_omniWalkCells.Count}, useDone={_omniDoneUseKeys.Count}, usePlanned={_omniPlannedUseKeys.Count}, findings={_omniFindings.Count}");
            }
            catch (Exception e)
            {
                Note($"omni resume failed for {path}: {e.Message}");
            }
        }

        // ------------------------------------------------------------------ report writers
        private static void OmniWriteReports(string part, bool completed)
        {
            Directory.CreateDirectory(OmniDirRel);
            string prefix = OmniFilePrefix(part);
            float elapsed = (float)(EditorApplication.timeSinceStartup - _omniRunStart);

            int p0 = _omniFindings.Count(f => f.severity == "P0");
            int p1 = _omniFindings.Count(f => f.severity == "P1");
            int p2 = _omniFindings.Count(f => f.severity == "P2");

            // 1. findings.json
            var fdoc = new OmniFindingsDoc
            {
                part = part,
                half = OmniHalfTag(),
                box = _omniBoxRaw,
                generatedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                elapsedSeconds = elapsed,
                stoppedForDeadline = _omniStoppedForDeadline,
                p0Count = p0,
                p1Count = p1,
                p2Count = p2,
                editorSearchNoiseCount = _omniEditorSearchNoiseCount,
                shotsTaken = _omniShotsTaken,
                totalTeleports = _omniTotalTeleports,
                findings = _omniFindings
                    .OrderBy(f => f.severity == "P0" ? 0 : f.severity == "P1" ? 1 : 2)
                    .ThenByDescending(f => f.count)
                    .ToList()
            };
            File.WriteAllText(prefix + "_findings.json", JsonUtility.ToJson(fdoc, true), Encoding.UTF8);

            // 2. coverage.tsv + coverage.png
            if (part == "walk")
            {
                OmniWriteWalkCoverageTsv(prefix + "_coverage.tsv");
                OmniWriteWalkCoveragePng(prefix + "_coverage.png");
            }
            else if (part == "use")
            {
                OmniWriteUseCoverageTsv(prefix + "_coverage.tsv");
                OmniWriteUseCoveragePng(prefix + "_coverage.png");
            }

            // 3. report.md
            OmniWriteMarkdownReport(prefix + "_report.md", part, elapsed, completed, p0, p1, p2);

            // 4. progress.json
            OmniSaveProgress(part, completed);

            Note($"omni reports written: {prefix}_{{findings.json,coverage.tsv,coverage.png,report.md,progress.json}} (P0={p0} P1={p1} P2={p2}, searchNoise={_omniEditorSearchNoiseCount}, shots={_omniShotsTaken})");
        }

        private static void OmniWriteMarkdownReport(string path, string part, float elapsed, bool completed, int p0, int p1, int p2)
        {
            var sb = new StringBuilder(8192);
            sb.AppendLine($"# Omni Bot Raporu — `{part}` (half=`{OmniHalfTag()}`)");
            sb.AppendLine();
            sb.AppendLine($"- **Tarih (UTC):** {DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}");
            sb.AppendLine($"- **Süre:** {elapsed:F1} sn | **Durum:** {(completed ? "Tamamlandı" : (_omniStoppedForDeadline ? "Süre sınırında güvenli bitiş" : "Yarıda kesildi"))}");
            if (!string.IsNullOrEmpty(_omniBoxRaw)) sb.AppendLine($"- **Kutu (`-botBox`):** `{_omniBoxRaw}`");
            if (!string.IsNullOrEmpty(_omniOnlyRaw)) sb.AppendLine($"- **Tekil hedef (`-botOnly`):** `{_omniOnlyRaw}`");
            sb.AppendLine($"- **Bulgular:** **P0:** {p0} | **P1:** {p1} | **P2:** {p2} | **Toplam tekil:** {_omniFindings.Count}");
            sb.AppendLine($"- **Ekran görüntüleri:** {_omniShotsTaken} / {OmniMaxShotsPerRun}");
            sb.AppendLine($"- **Işınlanma sayısı:** {_omniTotalTeleports}" +
                (_omniTeleportReasons.Count > 0
                    ? " (" + string.Join(", ", _omniTeleportReasons.Select(kv => $"{kv.Key}:{kv.Value}")) + ")"
                    : string.Empty));
            sb.AppendLine($"- **`UnityEditor.Search` editör gürültüsü (ayrı sayıldı):** {_omniEditorSearchNoiseCount}");
            sb.AppendLine();

            sb.AppendLine("## Kapsama Tablosu");
            sb.AppendLine();
            if (part == "walk")
            {
                int total = _omniWalkCells.Count;
                int stepped = _omniWalkCells.Values.Count(c => c.status == "stepped");
                int failed = _omniWalkCells.Values.Count(c => c.status == "failed");
                int water = _omniWalkCells.Values.Count(c => c.status == "water");
                int building = _omniWalkCells.Values.Count(c => c.status == "building");
                int unreachable = _omniWalkCells.Values.Count(c => c.status == "unreachable");
                int unvisited = _omniWalkCells.Values.Count(c => c.status == "unvisited");
                int reachableTotal = stepped + failed;
                float pct = reachableTotal > 0 ? 100f * stepped / reachableTotal : 0f;

                sb.AppendLine("| Alan | Toplam | Denenen (Ulaşılabilir) | Basılan (Geçen) | Basılamayan | Su | Yapı İçi | Ulaşılamaz | Atlanan / Kalan |");
                sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|");
                sb.AppendLine($"| 8×8 m Hücreler | {total} | {reachableTotal} | {stepped} ({pct:F1}%) | {failed} | {water} | {building} | {unreachable} | {unvisited} |");
                sb.AppendLine();
                sb.AppendLine($"- Tamamlanan 100 m karo sayısı: {_omniDoneTiles.Count}");
                if (_omniStoppedForDeadline) sb.AppendLine("- Atlanma nedeni: süre sınırı (`_deadline - 20s`)");
                sb.AppendLine();
            }
            else if (part == "use")
            {
                int total = _omniUseRecords.Count;
                int passed = _omniUseRecords.Values.Count(r => r.status == "passed");
                int noPrompt = _omniUseRecords.Values.Count(r => r.status == "no_prompt");
                int dead = _omniUseRecords.Values.Count(r => r.status == "dead");
                int stuck = _omniUseRecords.Values.Count(r => r.status == "stuck_after");
                int sampledOut = _omniUseRecords.Values.Count(r => r.status == "skipped" && r.detail != null && r.detail.StartsWith("sampled_out", StringComparison.Ordinal));
                int skipped = _omniUseRecords.Values.Count(r => r.status == "skipped" || r.status == "unvisited");
                int attempted = passed + noPrompt + dead + stuck;
                int sampledTotal = total - sampledOut;

                sb.AppendLine("| Alan | Toplam | Örneklenen | Denenen | Geçen | İpucu Yok | Ölü Etkileşim | Sonrası Takılma | Atlanan / Kalan |");
                sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|");
                sb.AppendLine($"| InteractableTrigger | {total} | {sampledTotal} | {attempted} | {passed} | {noPrompt} | {dead} | {stuck} | {skipped} |");
                sb.AppendLine();

                sb.AppendLine("### `InteractableKind` Dağılımı (`tür: toplam/denenen/geçen`)");
                sb.AppendLine();
                sb.AppendLine("| InteractableKind | Toplam | Örneklenen | Denenen | Geçen | İpucu Yok | Ölü | Takılma | Atlanan | Özet (toplam/denenen/geçen) |");
                sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---|");
                var missingKinds = new List<string>();
                foreach (InteractableKind k in Enum.GetValues(typeof(InteractableKind)))
                {
                    string ks = k.ToString();
                    var rows = _omniUseRecords.Values.Where(r => r.kind == ks).ToList();
                    if (rows.Count == 0)
                    {
                        missingKinds.Add(ks);
                        continue;
                    }
                    int kp = rows.Count(r => r.status == "passed");
                    int kn = rows.Count(r => r.status == "no_prompt");
                    int kd = rows.Count(r => r.status == "dead");
                    int ks2 = rows.Count(r => r.status == "stuck_after");
                    int kso = rows.Count(r => r.status == "skipped" && r.detail != null && r.detail.StartsWith("sampled_out", StringComparison.Ordinal));
                    int ksk = rows.Count(r => r.status == "skipped" || r.status == "unvisited");
                    int ka = kp + kn + kd + ks2;
                    int ksamp = rows.Count - kso;
                    sb.AppendLine($"| `{ks}` | {rows.Count} | {ksamp} | {ka} | {kp} | {kn} | {kd} | {ks2} | {ksk} | `{ks}: {rows.Count}/{ka}/{kp}` |");
                }
                sb.AppendLine();
                if (missingKinds.Count > 0)
                {
                    sb.AppendLine("**Hiç örneği bulunmayan `InteractableKind` türleri:** " + string.Join(", ", missingKinds.Select(m => $"`{m}`")));
                    sb.AppendLine();
                }
            }

            sb.AppendLine("## Bulgular");
            sb.AppendLine();
            if (_omniFindings.Count == 0)
            {
                sb.AppendLine("Bulgu yok.");
            }
            else
            {
                foreach (string sev in new[] { "P0", "P1", "P2" })
                {
                    var group = _omniFindings.Where(f => f.severity == sev).OrderByDescending(f => f.count).ToList();
                    if (group.Count == 0) continue;
                    sb.AppendLine($"### {sev} ({group.Count})");
                    sb.AppendLine();
                    foreach (OmniFinding f in group)
                    {
                        sb.AppendLine($"#### `{f.id}` — `{f.type}` ×{f.count}");
                        sb.AppendLine($"- **Nesne:** `{f.objectName}` | **Konum:** `({f.x:F1}, {f.y:F1}, {f.z:F1})` | **Bağlam:** `{f.context}`");
                        sb.AppendLine($"- **Beklenen:** {f.expected}");
                        sb.AppendLine($"- **Olan:** {f.actual}");
                        if (!string.IsNullOrEmpty(f.screenshot)) sb.AppendLine($"- **Görüntü:** `{f.screenshot}`");
                        sb.AppendLine($"- **Tekrar:** `{f.reproCommand}`");
                        sb.AppendLine();
                    }
                }
            }

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }
    }
}
#endif
