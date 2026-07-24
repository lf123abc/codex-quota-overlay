using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace CodexQuotaOverlay
{
    internal sealed class AccountInfo
    {
        public string Type { get; set; }
        public string Email { get; set; }
        public string PlanType { get; set; }

        public string MaskedEmail
        {
            get { return MaskEmail(Email); }
        }

        public static string MaskEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return "—";

            int at = email.IndexOf('@');
            if (at <= 0 || at == email.Length - 1)
                return "***";

            return email.Substring(0, 1) + "***" + email.Substring(at);
        }
    }

    internal static class AppServerProtocol
    {
        public const int MaxMessageCharacters = 1024 * 1024;
        private static readonly DateTimeOffset UnixEpoch =
            new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public static string CreateInitializeRequest(int id, string version)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"method\":\"initialize\",\"id\":{0},\"params\":{{\"clientInfo\":{{\"name\":\"codex_quota_overlay\",\"title\":\"Codex Quota Overlay\",\"version\":\"{1}\"}}}}}}",
                id,
                EscapeJson(version ?? "1.1.4"));
        }

        public static string CreateInitializedNotification()
        {
            return "{\"method\":\"initialized\",\"params\":{}}";
        }

        public static string CreateAccountReadRequest(int id)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"method\":\"account/read\",\"id\":{0},\"params\":{{\"refreshToken\":false}}}}",
                id);
        }

        public static string CreateRateLimitsReadRequest(int id)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"method\":\"account/rateLimits/read\",\"id\":{0},\"params\":{{}}}}",
                id);
        }

        public static bool TryParseAccountResponse(string line, out AccountInfo account)
        {
            account = null;
            IDictionary<string, object> root;
            if (!TryParseObject(line, out root))
                return false;

            IDictionary<string, object> result = GetDictionary(root, "result");
            object rawAccount;
            if (result == null || !result.TryGetValue("account", out rawAccount))
                return false;
            if (rawAccount == null)
                return true;

            IDictionary<string, object> value =
                rawAccount as IDictionary<string, object>;
            if (value == null)
                return false;
            string type = GetString(value, "type");
            if (string.IsNullOrEmpty(type))
                return false;

            account = new AccountInfo
            {
                Type = type,
                Email = GetString(value, "email"),
                PlanType = GetString(value, "planType")
            };
            return true;
        }

        public static bool TryParseRateLimitsResponse(
            string line,
            DateTimeOffset receivedAt,
            out QuotaSnapshot snapshot)
        {
            snapshot = null;
            IDictionary<string, object> root;
            if (!TryParseObject(line, out root))
                return false;

            IDictionary<string, object> container = GetDictionary(root, "result");
            if (container == null)
                container = GetDictionary(root, "params");
            IDictionary<string, object> limits = GetDictionary(container, "rateLimits");
            if (limits == null)
                return false;

            QuotaSnapshot parsed = new QuotaSnapshot
            {
                SourceTimestamp = receivedAt,
                RateLimitReachedType = GetString(limits, "rateLimitReachedType"),
                SpendControlReached = GetBoolean(limits, "spendControlReached")
            };

            IDictionary<string, object> resetCredits =
                GetDictionary(container, "rateLimitResetCredits");
            int availableResetCredits;
            if (TryGetNonNegativeInt(
                resetCredits,
                "availableCount",
                out availableResetCredits))
            {
                parsed.AvailableResetCredits = availableResetCredits;
            }

            AddWindow(parsed, limits, "primary");
            AddWindow(parsed, limits, "secondary");
            AddWindow(parsed, limits, "individualLimit");
            snapshot = parsed;
            return true;
        }

        public static bool IsAccountUpdatedNotification(string line)
        {
            return HasMethod(line, "account/updated");
        }

        public static bool IsRateLimitsUpdatedNotification(string line)
        {
            return HasMethod(line, "account/rateLimits/updated");
        }

        public static int GetResponseId(string line)
        {
            IDictionary<string, object> root;
            if (!TryParseObject(line, out root))
                return -1;

            object value;
            if (!root.TryGetValue("id", out value) || value == null)
                return -1;
            try
            {
                return Convert.ToInt32(value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private static bool HasMethod(string line, string expected)
        {
            IDictionary<string, object> root;
            return TryParseObject(line, out root) &&
                string.Equals(GetString(root, "method"), expected, StringComparison.Ordinal);
        }

        private static void AddWindow(
            QuotaSnapshot snapshot,
            IDictionary<string, object> limits,
            string name)
        {
            IDictionary<string, object> value = GetDictionary(limits, name);
            if (value == null)
                return;

            double usedPercent;
            if (!TryGetFiniteDouble(value, "usedPercent", out usedPercent))
                return;

            long resetSeconds = GetInt64(value, "resetsAt");
            int windowMinutes = (int)Math.Max(
                0,
                Math.Min(int.MaxValue, GetInt64(value, "windowDurationMins")));
            snapshot.Windows.Add(new QuotaWindow
            {
                Name = name,
                UsedPercent = Math.Max(0.0, Math.Min(100.0, usedPercent)),
                WindowMinutes = windowMinutes,
                ResetsAt = resetSeconds > 0
                    ? UnixEpoch.AddSeconds(resetSeconds)
                    : default(DateTimeOffset)
            });
        }

        private static bool TryParseObject(
            string line,
            out IDictionary<string, object> value)
        {
            value = null;
            if (string.IsNullOrWhiteSpace(line) || line.Length > MaxMessageCharacters)
                return false;

            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = MaxMessageCharacters;
                value = serializer.DeserializeObject(line) as IDictionary<string, object>;
                return value != null;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        private static IDictionary<string, object> GetDictionary(
            IDictionary<string, object> source,
            string key)
        {
            object value;
            return source != null && source.TryGetValue(key, out value)
                ? value as IDictionary<string, object>
                : null;
        }

        private static string GetString(
            IDictionary<string, object> source,
            string key)
        {
            object value;
            if (source == null || !source.TryGetValue(key, out value) || value == null)
                return string.Empty;
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        private static bool GetBoolean(
            IDictionary<string, object> source,
            string key)
        {
            object value;
            if (source == null || !source.TryGetValue(key, out value) || value == null)
                return false;
            if (value is bool)
                return (bool)value;
            bool parsed;
            return bool.TryParse(
                Convert.ToString(value, CultureInfo.InvariantCulture),
                out parsed) && parsed;
        }

        private static long GetInt64(
            IDictionary<string, object> source,
            string key)
        {
            object value;
            if (source == null || !source.TryGetValue(key, out value) || value == null)
                return 0L;
            try
            {
                return Convert.ToInt64(value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return 0L;
            }
        }

        private static bool TryGetFiniteDouble(
            IDictionary<string, object> source,
            string key,
            out double result)
        {
            result = 0.0;
            object value;
            if (source == null || !source.TryGetValue(key, out value) || value == null)
                return false;
            try
            {
                result = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                return !double.IsNaN(result) && !double.IsInfinity(result);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool TryGetNonNegativeInt(
            IDictionary<string, object> source,
            string key,
            out int result)
        {
            result = 0;
            object value;
            if (source == null ||
                !source.TryGetValue(key, out value) ||
                value == null ||
                value is bool)
            {
                return false;
            }

            try
            {
                decimal parsed = Convert.ToDecimal(
                    value,
                    CultureInfo.InvariantCulture);
                if (parsed < 0 ||
                    parsed > int.MaxValue ||
                    parsed != decimal.Truncate(parsed))
                {
                    return false;
                }

                result = (int)parsed;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string EscapeJson(string value)
        {
            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"");
        }
    }
}
