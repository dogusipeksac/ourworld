using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace OurWorld.Core
{
    /// <summary>Snapshot of a cloud save document as read from Firestore.</summary>
    public sealed class CloudSaveSnapshot
    {
        public string SaveJson;
        public long SavedAtTicks;
        public string DeviceId;
        public int Money;
        public int Missions;
        public int PlaySeconds;
        public string AppVersion;

        public DateTime SavedAtUtc =>
            SavedAtTicks > 0 && SavedAtTicks < DateTime.MaxValue.Ticks ? new DateTime(SavedAtTicks, DateTimeKind.Utc) : DateTime.MinValue;
    }

    /// <summary>
    /// Pure, Unity-free helpers for the cloud save backup: recovery code generation/normalisation,
    /// Firestore document id hashing, Firestore REST payload building and parsing.
    /// Kept separate from <see cref="CloudSaveService"/> so it can be unit-tested in EditMode.
    /// </summary>
    public static class CloudSaveCodec
    {
        /// <summary>Crockford base32 (no I, L, O, U) — easy to read aloud and type.</summary>
        public const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        public const int CodeLength = 20; // 20 x 5 bit = 100 bit of entropy
        public const int PayloadVersion = 1;
        public const int MaxSaveJsonChars = 900000; // Firestore document limit is ~1 MiB
        private const string HashSalt = "gridroam-recovery-v1:";

        /// <summary>Generates a new unguessable recovery code using a CSPRNG (normalised form, no dashes).</summary>
        public static string GenerateCode()
        {
            byte[] bytes = new byte[CodeLength];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }
            char[] chars = new char[CodeLength];
            for (int i = 0; i < CodeLength; i++)
            {
                chars[i] = Alphabet[bytes[i] & 31]; // 256 % 32 == 0 -> unbiased
            }
            return new string(chars);
        }

        /// <summary>
        /// Upper-cases, strips separators/whitespace and maps look-alike characters (O->0, I/L->1).
        /// Returns null when the input is not a valid code.
        /// </summary>
        public static string NormalizeCode(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            StringBuilder sb = new StringBuilder(CodeLength);
            foreach (char raw in input)
            {
                char c = char.ToUpperInvariant(raw);
                if (c == '-' || c == ' ' || c == '_' || char.IsWhiteSpace(c)) continue;
                if (c == 'O') c = '0';
                else if (c == 'I' || c == 'L') c = '1';
                if (Alphabet.IndexOf(c) < 0) return null;
                sb.Append(c);
                if (sb.Length > CodeLength) return null;
            }
            return sb.Length == CodeLength ? sb.ToString() : null;
        }

        /// <summary>Formats a normalised code as XXXX-XXXX-XXXX-XXXX-XXXX for display.</summary>
        public static string FormatCode(string normalized)
        {
            if (string.IsNullOrEmpty(normalized)) return string.Empty;
            StringBuilder sb = new StringBuilder(normalized.Length + 5);
            for (int i = 0; i < normalized.Length; i++)
            {
                if (i > 0 && i % 4 == 0) sb.Append('-');
                sb.Append(normalized[i]);
            }
            return sb.ToString();
        }

        /// <summary>
        /// Heuristic for "the player started over": the local play time fell well below what was last uploaded.
        /// Play time only ever grows during normal play, so a big drop means a reset / new game.
        /// </summary>
        public static bool LooksLikeProgressReset(int lastUploadedPlaySeconds, int currentPlaySeconds)
        {
            if (lastUploadedPlaySeconds < 600) return false; // too little at stake to block anything
            return currentPlaySeconds + 300 < lastUploadedPlaySeconds && currentPlaySeconds * 2L < lastUploadedPlaySeconds;
        }

        /// <summary>Exponential back-off for repeated upload failures: base, 2x, 4x … capped at 15 minutes.</summary>
        public static float RetryDelaySeconds(int consecutiveFailures, float baseSeconds)
        {
            if (consecutiveFailures <= 0) return baseSeconds;
            double delay = baseSeconds * Math.Pow(2.0, Math.Min(consecutiveFailures, 10));
            return (float)Math.Min(delay, 900.0);
        }

        /// <summary>Firestore document id for a code: lowercase hex SHA-256 (64 chars). The raw code never leaves the device.</summary>
        public static string CodeToDocId(string normalized)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(HashSalt + normalized));
                StringBuilder sb = new StringBuilder(64);
                foreach (byte b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        /// <summary>Builds the Firestore "fields" object (REST typed-value JSON) for one save document.</summary>
        public static string BuildFieldsJson(string saveJson, long savedAtTicks, int schemaVersion, int playSeconds,
            int money, int missions, string appVersion, string platform, string deviceId, string ownerUid)
        {
            StringBuilder sb = new StringBuilder((saveJson?.Length ?? 0) + 512);
            sb.Append('{');
            AppendInt(sb, "payloadVersion", PayloadVersion); sb.Append(',');
            AppendString(sb, "saveJson", saveJson); sb.Append(',');
            AppendInt(sb, "schemaVersion", schemaVersion); sb.Append(',');
            AppendInt(sb, "savedAtTicks", savedAtTicks); sb.Append(',');
            string iso = new DateTime(savedAtTicks, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
            sb.Append("\"savedAt\":{\"timestampValue\":\"").Append(iso).Append("\"},");
            AppendInt(sb, "playSeconds", Math.Max(0, playSeconds)); sb.Append(',');
            AppendInt(sb, "money", Math.Max(0, money)); sb.Append(',');
            AppendInt(sb, "missions", Math.Max(0, missions)); sb.Append(',');
            AppendString(sb, "appVersion", appVersion); sb.Append(',');
            AppendString(sb, "platform", platform); sb.Append(',');
            AppendString(sb, "deviceId", deviceId); sb.Append(',');
            AppendString(sb, "ownerUid", ownerUid);
            sb.Append('}');
            return sb.ToString();
        }

        /// <summary>Builds a Firestore :commit body that upserts the same fields into several documents atomically.</summary>
        public static string BuildCommitJson(string projectId, string fieldsJson, params string[] documentPaths)
        {
            StringBuilder sb = new StringBuilder(fieldsJson.Length * Math.Max(1, documentPaths.Length) + 256);
            sb.Append("{\"writes\":[");
            for (int i = 0; i < documentPaths.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append("{\"update\":{\"name\":\"projects/").Append(projectId)
                  .Append("/databases/(default)/documents/").Append(documentPaths[i])
                  .Append("\",\"fields\":").Append(fieldsJson).Append("}}");
            }
            sb.Append("]}");
            return sb.ToString();
        }

        /// <summary>Parses a Firestore REST "get document" response. Returns null if it has no usable save.</summary>
        public static CloudSaveSnapshot ParseDocument(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            string saveJson = ExtractTypedField(json, "saveJson", "stringValue");
            if (string.IsNullOrWhiteSpace(saveJson) || !saveJson.TrimStart().StartsWith("{", StringComparison.Ordinal)) return null;

            return new CloudSaveSnapshot
            {
                SaveJson = saveJson,
                SavedAtTicks = ParseLong(ExtractTypedField(json, "savedAtTicks", "integerValue")),
                DeviceId = ExtractTypedField(json, "deviceId", "stringValue") ?? string.Empty,
                Money = (int)ParseLong(ExtractTypedField(json, "money", "integerValue")),
                Missions = (int)ParseLong(ExtractTypedField(json, "missions", "integerValue")),
                PlaySeconds = (int)ParseLong(ExtractTypedField(json, "playSeconds", "integerValue")),
                AppVersion = ExtractTypedField(json, "appVersion", "stringValue") ?? string.Empty
            };
        }

        private static long ParseLong(string s)
        {
            return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : 0L;
        }

        private static void AppendInt(StringBuilder sb, string field, long value)
        {
            sb.Append('"').Append(field).Append("\":{\"integerValue\":\"").Append(value.ToString(CultureInfo.InvariantCulture)).Append("\"}");
        }

        private static void AppendString(StringBuilder sb, string field, string value)
        {
            sb.Append('"').Append(field).Append("\":{\"stringValue\":\"");
            foreach (char c in value ?? string.Empty)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append("\"}");
        }

        /// <summary>
        /// Finds <c>"field": { "valueKey": "..." }</c> at the top level of the "fields" object and returns the
        /// unescaped string. Field names that also appear inside the (escaped) saveJson string never match,
        /// because there the quotes are escaped.
        /// </summary>
        internal static string ExtractTypedField(string json, string fieldName, string valueKey)
        {
            string token = "\"" + fieldName + "\"";
            int search = 0;
            while (true)
            {
                int idx = json.IndexOf(token, search, StringComparison.Ordinal);
                if (idx < 0) return null;
                search = idx + token.Length;

                int p = SkipWs(json, search);
                if (p >= json.Length || json[p] != ':') continue;
                p = SkipWs(json, p + 1);
                if (p >= json.Length || json[p] != '{') continue;
                p = SkipWs(json, p + 1);
                string keyToken = "\"" + valueKey + "\"";
                if (string.CompareOrdinal(json, p, keyToken, 0, keyToken.Length) != 0) continue;
                p = SkipWs(json, p + keyToken.Length);
                if (p >= json.Length || json[p] != ':') continue;
                p = SkipWs(json, p + 1);
                if (p >= json.Length || json[p] != '"') continue;
                return ReadJsonString(json, p);
            }
        }

        private static int SkipWs(string s, int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            return i;
        }

        private static string ReadJsonString(string s, int openQuote)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = openQuote + 1; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '"') return sb.ToString();
                if (c != '\\' || i + 1 >= s.Length)
                {
                    sb.Append(c);
                    continue;
                }
                char n = s[++i];
                switch (n)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 < s.Length && int.TryParse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                        {
                            sb.Append((char)code);
                            i += 4;
                        }
                        break;
                    default: sb.Append(n); break;
                }
            }
            return null; // unterminated
        }
    }
}
