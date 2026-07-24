using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexQuotaOverlay
{
    internal enum QuotaState
    {
        NoData,
        Fresh,
        Stale,
        AwaitingRefresh,
        Reached,
        Unlimited,
        SpendControlReached
    }

    internal sealed class QuotaWindow
    {
        public string Name { get; set; }
        public double UsedPercent { get; set; }
        public int WindowMinutes { get; set; }
        public DateTimeOffset ResetsAt { get; set; }

        public double RemainingPercent
        {
            get { return Math.Max(0.0, Math.Min(100.0, 100.0 - UsedPercent)); }
        }
    }

    internal sealed class QuotaSnapshot
    {
        public QuotaSnapshot()
        {
            Windows = new List<QuotaWindow>();
            CreditBalance = "0";
            Status = string.Empty;
            RateLimitReachedType = string.Empty;
            LimitId = "codex";
        }

        public List<QuotaWindow> Windows { get; private set; }
        public DateTimeOffset SourceTimestamp { get; set; }
        public bool HasCredits { get; set; }
        public bool Unlimited { get; set; }
        public string CreditBalance { get; set; }
        public bool SpendControlReached { get; set; }
        public string RateLimitReachedType { get; set; }
        public string PlanType { get; set; }
        public string LimitId { get; set; }
        public string Status { get; set; }
        public int? AvailableResetCredits { get; set; }

        public QuotaWindow EffectiveWindow
        {
            get
            {
                QuotaWindow weekly = WeeklyWindow;
                if (weekly != null)
                    return weekly;
                return Windows
                    .OrderByDescending(window => window.UsedPercent)
                    .ThenBy(window => window.ResetsAt)
                    .FirstOrDefault();
            }
        }

        public QuotaWindow WeeklyWindow
        {
            get
            {
                const int oneWeekMinutes = 7 * 24 * 60;
                const int toleranceMinutes = 24 * 60;
                return Windows
                    .Where(window =>
                        Math.Abs(window.WindowMinutes - oneWeekMinutes) <= toleranceMinutes)
                    .OrderBy(window =>
                        string.Equals(
                            window.Name,
                            "secondary",
                            StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                    .ThenBy(window => Math.Abs(window.WindowMinutes - oneWeekMinutes))
                    .FirstOrDefault();
            }
        }

        public double RemainingPercent
        {
            get
            {
                QuotaWindow window = EffectiveWindow;
                return window == null ? 0.0 : window.RemainingPercent;
            }
        }

        public QuotaState GetState(DateTimeOffset now)
        {
            if (SpendControlReached)
                return QuotaState.SpendControlReached;
            if (!string.IsNullOrEmpty(RateLimitReachedType) || RemainingPercent <= 0.0 && EffectiveWindow != null)
                return QuotaState.Reached;
            if (Unlimited)
                return QuotaState.Unlimited;
            if (EffectiveWindow == null)
                return QuotaState.NoData;
            if (EffectiveWindow.ResetsAt <= now)
                return QuotaState.AwaitingRefresh;
            if (SourceTimestamp != default(DateTimeOffset) && now - SourceTimestamp > TimeSpan.FromMinutes(10))
                return QuotaState.Stale;
            return QuotaState.Fresh;
        }
    }
}
