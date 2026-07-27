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
        Good,
        Moderate,
        Warning,
        Critical,
        Emergency
    }

    internal sealed class QuotaDisplayModel
    {
        public string Headline { get; set; }
        public string CountdownText { get; set; }
        public string StatusText { get; set; }
        public string TooltipText { get; set; }
        public double Percent { get; set; }
        public QuotaSeverity Severity { get; set; }
        public string AccountText { get; set; }
        public string PlanText { get; set; }
        public string ResetTimeText { get; set; }
        public string ResetCreditsText { get; set; }
    }

    internal static class QuotaPresentation
    {
        public static QuotaDisplayModel Create(QuotaSnapshot snapshot, DateTimeOffset now)
        {
            return Create(
                snapshot,
                now,
                null,
                snapshot == null
                    ? QuotaInterfaceState.Loading
                    : QuotaInterfaceState.Ready,
                null);
        }

        public static QuotaDisplayModel Create(
            QuotaSnapshot snapshot,
            DateTimeOffset now,
            AccountInfo account,
            QuotaInterfaceState interfaceState,
            string interfaceMessage)
        {
            if (snapshot == null && interfaceState != QuotaInterfaceState.Ready)
                return CreateInterfaceState(interfaceState, interfaceMessage, account);

            if (snapshot == null)
            {
                return new QuotaDisplayModel
                {
                    Headline = "等待额度数据",
                    CountdownText = "发送一次 Codex 请求后自动更新",
                    StatusText = "尚无本地额度事件",
                    TooltipText = "未在本地 Codex 会话中找到额度信息。",
                    Percent = 0,
                    Severity = QuotaSeverity.Neutral,
                    AccountText = FormatAccount(account),
                    PlanText = FormatPlan(account),
                    ResetTimeText = "—",
                    ResetCreditsText = "—"
                };
            }

            QuotaWindow weeklyWindow = snapshot.WeeklyWindow;
            if (weeklyWindow == null)
            {
                return new QuotaDisplayModel
                {
                    Headline = "周额度不可用",
                    CountdownText = "Codex 未返回一周窗口",
                    StatusText = FormatUpdateStatus(snapshot.SourceTimestamp, now),
                    TooltipText = "只显示一周额度；短周期额度不会作为替代值。",
                    Percent = 0,
                    Severity = QuotaSeverity.Neutral,
                    AccountText = FormatAccount(account),
                    PlanText = FormatPlan(account),
                    ResetTimeText = "—",
                    ResetCreditsText = FormatResetCredits(snapshot)
                };
            }

            QuotaState state = snapshot.GetState(now);
            QuotaWindow window = weeklyWindow;
            if (state == QuotaState.Unlimited)
            {
                return new QuotaDisplayModel
                {
                    Headline = "额度无限",
                    CountdownText = "无需等待重置",
                    StatusText = FormatUpdateStatus(snapshot.SourceTimestamp, now),
                    TooltipText = BuildTooltip(snapshot),
                    Percent = 100,
                    Severity = QuotaSeverity.Healthy,
                    AccountText = FormatAccount(account),
                    PlanText = FormatPlan(account),
                    ResetTimeText = "—",
                    ResetCreditsText = FormatResetCredits(snapshot)
                };
            }

            double remaining = snapshot.RemainingPercent;
            string headline = string.Format(
                CultureInfo.CurrentCulture,
                "本周剩余 {0}%",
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

            if (interfaceState == QuotaInterfaceState.Unavailable)
            {
                status = "上次数据";
                if (!string.IsNullOrEmpty(interfaceMessage))
                    status += " · " + interfaceMessage;
            }

            return new QuotaDisplayModel
            {
                Headline = headline,
                CountdownText = countdown,
                StatusText = status,
                TooltipText = BuildTooltip(snapshot),
                Percent = remaining,
                AccountText = FormatAccount(account),
                PlanText = FormatPlan(account),
                ResetTimeText = window.ResetsAt == default(DateTimeOffset)
                    ? "—"
                    : window.ResetsAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                ResetCreditsText = FormatResetCredits(snapshot),
                Severity = GetSeverity(remaining)
            };
        }

        private static QuotaSeverity GetSeverity(double remaining)
        {
            if (remaining <= 3)
                return QuotaSeverity.Emergency;
            if (remaining <= 10)
                return QuotaSeverity.Critical;
            if (remaining <= 20)
                return QuotaSeverity.Warning;
            if (remaining <= 50)
                return QuotaSeverity.Moderate;
            if (remaining <= 70)
                return QuotaSeverity.Good;
            return QuotaSeverity.Healthy;
        }

        private static QuotaDisplayModel CreateInterfaceState(
            QuotaInterfaceState state,
            string message,
            AccountInfo account)
        {
            string headline;
            string countdown;
            switch (state)
            {
                case QuotaInterfaceState.SignedOut:
                    headline = "尚未登录";
                    countdown = "请先登录 Chatgpt";
                    break;
                case QuotaInterfaceState.Unsupported:
                    headline = "接口不兼容";
                    countdown = "请更新 Codex";
                    break;
                case QuotaInterfaceState.Unavailable:
                    headline = "接口不可用";
                    countdown = "将在稍后重试";
                    break;
                default:
                    headline = "正在读取";
                    countdown = "正在连接 Codex";
                    break;
            }

            return new QuotaDisplayModel
            {
                Headline = headline,
                CountdownText = countdown,
                StatusText = string.IsNullOrEmpty(message) ? headline : message,
                TooltipText = string.IsNullOrEmpty(message) ? countdown : message,
                Percent = 0,
                Severity = QuotaSeverity.Neutral,
                AccountText = FormatAccount(account),
                PlanText = FormatPlan(account),
                ResetTimeText = "—",
                ResetCreditsText = "—"
            };
        }

        public static string FormatAccountForCopy(AccountInfo account)
        {
            return account == null ? "—" : account.MaskedEmail;
        }

        private static string FormatAccount(AccountInfo account)
        {
            return account == null || string.IsNullOrWhiteSpace(account.Email)
                ? "—"
                : account.Email.Trim();
        }

        private static string FormatPlan(AccountInfo account)
        {
            if (account == null || string.IsNullOrWhiteSpace(account.PlanType))
                return "—";

            string value = account.PlanType.Trim().ToLowerInvariant();
            return char.ToUpperInvariant(value[0]) + value.Substring(1);
        }

        private static string FormatResetCredits(QuotaSnapshot snapshot)
        {
            return snapshot == null || !snapshot.AvailableResetCredits.HasValue
                ? "—"
                : snapshot.AvailableResetCredits.Value.ToString(
                    CultureInfo.CurrentCulture) + " 次";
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
            QuotaWindow window = snapshot.WeeklyWindow;
            if (window != null)
            {
                text.AppendFormat(
                    CultureInfo.CurrentCulture,
                    "周额度: 剩余 {0}%，{1} 重置",
                    FormatPercent(window.RemainingPercent),
                    window.ResetsAt.ToLocalTime().ToString("MM-dd HH:mm"));
            }

            return text.ToString();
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
