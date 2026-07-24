using System;

namespace CodexQuotaOverlay
{
    internal sealed class ChatGptExitPolicy
    {
        private readonly TimeSpan _gracePeriod;
        private bool _hasSeenRunning;
        private DateTimeOffset? _stoppedAt;

        public ChatGptExitPolicy(TimeSpan gracePeriod)
        {
            if (gracePeriod < TimeSpan.Zero)
                throw new ArgumentOutOfRangeException("gracePeriod");
            _gracePeriod = gracePeriod;
        }

        public bool Observe(bool isRunning, DateTimeOffset now)
        {
            if (isRunning)
            {
                _hasSeenRunning = true;
                _stoppedAt = null;
                return false;
            }

            if (!_hasSeenRunning)
                return false;

            if (!_stoppedAt.HasValue)
            {
                _stoppedAt = now;
                return false;
            }

            return now - _stoppedAt.Value >= _gracePeriod;
        }
    }
}
