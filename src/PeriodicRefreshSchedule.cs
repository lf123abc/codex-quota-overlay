using System;

namespace CodexQuotaOverlay
{
    internal sealed class PeriodicRefreshSchedule
    {
        private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
        private DateTimeOffset _nextRefresh;

        public PeriodicRefreshSchedule(DateTimeOffset now)
        {
            _nextRefresh = now + Interval;
        }

        public bool IsDue(DateTimeOffset now)
        {
            if (now < _nextRefresh)
                return false;

            _nextRefresh = now + Interval;
            return true;
        }
    }
}
