using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace CodexQuotaOverlay
{
    internal static class QuotaParser
    {
        private static readonly DateTimeOffset UnixEpoch =
            new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public static bool TryParseEventLine(string line, out QuotaSnapshot snapshot)
        {
            snapshot = null;
            if (string.IsNullOrWhiteSpace(line))
                return false;

            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = 4 * 1024 * 1024;
                IDictionary<string, object> root =
                    serializer.DeserializeObject(line) as IDictionary<string, object>;
                if (root == null)
                    return false;

                IDictionary<string, object> payload = GetDictionary(root, "payload");
                IDictionary<string, object> limits = GetDictionary(payload, "rate_limits");
                if (limits == null)
                    return false;

                QuotaSnapshot parsed = new QuotaSnapshot();
                parsed.SourceTimestamp = ParseTimestamp(GetValue(root, "timestamp"));
                parsed.LimitId = GetString(limits, "limit_id", "codex");
                parsed.PlanType = GetString(limits, "plan_type", string.Empty);
                parsed.Status = GetString(limits, "status", string.Empty);
                parsed.RateLimitReachedType =
                    GetString(limits, "rate_limit_reached_type", string.Empty);
                parsed.SpendControlReached =
                    GetBoolean(limits, "spend_control_reached", false);

                AddWindow(parsed, limits, "primary");
                AddWindow(parsed, limits, "secondary");
                AddWindow(parsed, limits, "individual_limit");

                IDictionary<string, object> credits = GetDictionary(limits, "credits");
                if (credits != null)
                {
                    parsed.HasCredits = GetBoolean(credits, "has_credits", false);
                    parsed.Unlimited = GetBoolean(credits, "unlimited", false);
                    parsed.CreditBalance = GetString(credits, "balance", "0");
                }

                if (parsed.Windows.Count == 0 && !parsed.Unlimited)
                    return false;

                snapshot = parsed;
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
            catch (FormatException)
            {
                return false;
            }
            catch (OverflowException)
            {
                return false;
            }
        }

        private static void AddWindow(
            QuotaSnapshot snapshot,
            IDictionary<string, object> limits,
            string name)
        {
            IDictionary<string, object> value = GetDictionary(limits, name);
            if (value == null || !value.ContainsKey("used_percent"))
                return;

            double usedPercent;
            if (!TryGetFiniteDouble(value, "used_percent", out usedPercent))
                return;
            usedPercent = Math.Max(0.0, Math.Min(100.0, usedPercent));
            long resetSeconds = GetInt64(value, "resets_at", 0L);

            snapshot.Windows.Add(new QuotaWindow
            {
                Name = name,
                UsedPercent = usedPercent,
                WindowMinutes = (int)Math.Max(0, Math.Min(int.MaxValue,
                    GetInt64(value, "window_minutes", 0L))),
                ResetsAt = UnixEpoch.AddSeconds(resetSeconds)
            });
        }

        private static object GetValue(IDictionary<string, object> source, string key)
        {
            object value;
            return source != null && source.TryGetValue(key, out value) ? value : null;
        }

        private static IDictionary<string, object> GetDictionary(
            IDictionary<string, object> source,
            string key)
        {
            return GetValue(source, key) as IDictionary<string, object>;
        }

        private static string GetString(
            IDictionary<string, object> source,
            string key,
            string fallback)
        {
            object value = GetValue(source, key);
            if (value == null)
                return fallback;
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? fallback;
        }

        private static bool GetBoolean(
            IDictionary<string, object> source,
            string key,
            bool fallback)
        {
            object value = GetValue(source, key);
            if (value == null)
                return fallback;
            if (value is bool)
                return (bool)value;

            bool result;
            return bool.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out result)
                ? result
                : fallback;
        }

        private static bool TryGetFiniteDouble(
            IDictionary<string, object> source,
            string key,
            out double result)
        {
            result = 0.0;
            object value = GetValue(source, key);
            if (value == null)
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

        private static long GetInt64(
            IDictionary<string, object> source,
            string key,
            long fallback)
        {
            object value = GetValue(source, key);
            if (value == null)
                return fallback;
            try
            {
                return Convert.ToInt64(value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        private static DateTimeOffset ParseTimestamp(object value)
        {
            string text = value as string;
            DateTimeOffset result;
            if (!string.IsNullOrEmpty(text) &&
                DateTimeOffset.TryParse(
                    text,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out result))
            {
                return result;
            }

            return DateTimeOffset.UtcNow;
        }
    }
}
