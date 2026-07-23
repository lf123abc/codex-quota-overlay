using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace CodexQuotaOverlay
{
    internal enum QuotaSeverity
    {
        Neutral,
        Healthy,
        Warning,
        Critical
    }

    internal sealed class QuotaDisplayModel
    {
        public string Headline { get; set; }
        public string CountdownText { get; set; }
        public string StatusText { get; set; }
        public string TooltipText { get; set; }
        public double Percent { get; set; }
        public QuotaSeverity Severity { get; set; }
    }

    internal static class QuotaPresentation
    {
        public static QuotaDisplayModel Create(QuotaSnapshot snapshot, DateTimeOffset now)
        {
            if (snapshot == null)
            {
                return new QuotaDisplayModel
                {
                    Headline = "等待额度数据",
                    CountdownText = "发送一次 Codex 请求后自动更新",
                    StatusText = "尚无本地额度事件",
                    TooltipText = "未在本地 Codex 会话中找到额度信息。",
                    Percent = 0,
                    Severity = QuotaSeverity.Neutral
                };
            }

            QuotaState state = snapshot.GetState(now);
            QuotaWindow window = snapshot.EffectiveWindow;
            if (state == QuotaState.Unlimited)
            {
                return new QuotaDisplayModel
                {
                    Headline = "额度无限",
                    CountdownText = "无需等待重置",
                    StatusText = FormatUpdateStatus(snapshot.SourceTimestamp, now),
                    TooltipText = BuildTooltip(snapshot),
                    Percent = 100,
                    Severity = QuotaSeverity.Healthy
                };
            }

            double remaining = snapshot.RemainingPercent;
            string headline = string.Format(
                CultureInfo.CurrentCulture,
                "剩余 {0}%",
                FormatPercent(remaining));

            string countdown;
            if (state == QuotaState.AwaitingRefresh)
            {
                countdown = "等待 Codex 刷新";
            }
            else if (window == null || window.ResetsAt == default(DateTimeOffset))
            {
                countdown = "重置时间未知";
            }
            else
            {
                countdown = "重置 " + FormatCountdown(window.ResetsAt - now);
            }

            string status;
            if (state == QuotaState.Stale)
                status = "上次数据 " + snapshot.SourceTimestamp.ToLocalTime().ToString("HH:mm");
            else if (state == QuotaState.SpendControlReached)
                status = "支出控制已阻止继续使用";
            else if (state == QuotaState.Reached)
                status = "额度已达上限";
            else
                status = FormatUpdateStatus(snapshot.SourceTimestamp, now);

            return new QuotaDisplayModel
            {
                Headline = headline,
                CountdownText = countdown,
                StatusText = status,
                TooltipText = BuildTooltip(snapshot),
                Percent = remaining,
                Severity = remaining < 10
                    ? QuotaSeverity.Critical
                    : remaining <= 20
                        ? QuotaSeverity.Warning
                        : QuotaSeverity.Healthy
            };
        }

        private static string FormatPercent(double value)
        {
            double rounded = Math.Round(value);
            return Math.Abs(value - rounded) < 0.05
                ? rounded.ToString("0", CultureInfo.CurrentCulture)
                : value.ToString("0.0", CultureInfo.CurrentCulture);
        }

        private static string FormatCountdown(TimeSpan remaining)
        {
            if (remaining <= TimeSpan.Zero)
                return "等待 Codex 刷新";
            if (remaining.TotalDays >= 1)
                return string.Format("{0}天 {1}小时", (int)remaining.TotalDays, remaining.Hours);
            if (remaining.TotalHours >= 1)
                return string.Format("{0}小时 {1}分", (int)remaining.TotalHours, remaining.Minutes);
            return string.Format("{0}分 {1}秒", Math.Max(0, remaining.Minutes), Math.Max(0, remaining.Seconds));
        }

        private static string FormatUpdateStatus(DateTimeOffset timestamp, DateTimeOffset now)
        {
            if (timestamp == default(DateTimeOffset))
                return "更新时间未知";

            TimeSpan age = now - timestamp;
            if (age >= TimeSpan.Zero && age < TimeSpan.FromMinutes(1))
                return "刚刚更新";
            return "更新于 " + timestamp.ToLocalTime().ToString("HH:mm");
        }

        private static string BuildTooltip(QuotaSnapshot snapshot)
        {
            StringBuilder text = new StringBuilder();
            foreach (QuotaWindow window in snapshot.Windows.OrderBy(item => item.WindowMinutes))
            {
                if (text.Length > 0)
                    text.AppendLine();
                text.AppendFormat(
                    CultureInfo.CurrentCulture,
                    "{0}: 剩余 {1}%，{2} 重置",
                    TranslateWindowName(window.Name),
                    FormatPercent(window.RemainingPercent),
                    window.ResetsAt.ToLocalTime().ToString("MM-dd HH:mm"));
            }

            if (snapshot.HasCredits)
            {
                if (text.Length > 0)
                    text.AppendLine();
                text.Append("Credits: ").Append(snapshot.CreditBalance);
            }

            return text.ToString();
        }

        private static string TranslateWindowName(string name)
        {
            if (string.Equals(name, "primary", StringComparison.OrdinalIgnoreCase))
                return "主要窗口";
            if (string.Equals(name, "secondary", StringComparison.OrdinalIgnoreCase))
                return "次要窗口";
            if (string.Equals(name, "individual_limit", StringComparison.OrdinalIgnoreCase))
                return "个人窗口";
            return name ?? "额度窗口";
        }
    }

    internal sealed class AlertTracker
    {
        private readonly int[] _thresholds;
        private readonly HashSet<int> _notified = new HashSet<int>();
        private DateTimeOffset _resetAt;

        public AlertTracker(IEnumerable<int> thresholds)
        {
            _thresholds = (thresholds ?? new int[0])
                .Where(value => value > 0 && value < 100)
                .Distinct()
                .OrderByDescending(value => value)
                .ToArray();
        }

        public int GetNewThreshold(double remainingPercent, DateTimeOffset resetAt)
        {
            if (_resetAt != resetAt)
            {
                _resetAt = resetAt;
                _notified.Clear();
            }

            int result = 0;
            foreach (int threshold in _thresholds)
            {
                if (remainingPercent <= threshold && !_notified.Contains(threshold))
                {
                    _notified.Add(threshold);
                    if (result == 0 || threshold < result)
                        result = threshold;
                }
            }

            return result;
        }
    }
}
