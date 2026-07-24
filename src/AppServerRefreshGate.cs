using System;

namespace CodexQuotaOverlay
{
    internal sealed class AppServerRefreshTransaction
    {
        private enum RefreshStage
        {
            Idle,
            AwaitingAccount,
            AwaitingRateLimits
        }

        private readonly object _sync = new object();
        private readonly TimeSpan _timeout;
        private RefreshStage _stage;
        private DateTimeOffset _startedAt;
        private int _accountRequestId = -1;
        private int _rateLimitsRequestId = -1;
        private int _generation;

        public AppServerRefreshTransaction(TimeSpan timeout)
        {
            if (timeout <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException("timeout");
            _timeout = timeout;
        }

        public bool IsPending
        {
            get
            {
                lock (_sync)
                {
                    return _stage != RefreshStage.Idle;
                }
            }
        }

        public int Generation
        {
            get
            {
                lock (_sync)
                {
                    return _generation;
                }
            }
        }

        public bool TryBegin(DateTimeOffset now, int accountRequestId)
        {
            if (accountRequestId < 0)
                throw new ArgumentOutOfRangeException("accountRequestId");

            lock (_sync)
            {
                if (_stage != RefreshStage.Idle)
                    return false;

                _generation++;
                _stage = RefreshStage.AwaitingAccount;
                _startedAt = now;
                _accountRequestId = accountRequestId;
                _rateLimitsRequestId = -1;
                return true;
            }
        }

        public bool TryContinueWithRateLimits(
            int accountResponseId,
            int rateLimitsRequestId)
        {
            if (rateLimitsRequestId < 0)
                throw new ArgumentOutOfRangeException("rateLimitsRequestId");

            lock (_sync)
            {
                if (_stage != RefreshStage.AwaitingAccount ||
                    accountResponseId != _accountRequestId)
                {
                    return false;
                }

                _stage = RefreshStage.AwaitingRateLimits;
                _accountRequestId = -1;
                _rateLimitsRequestId = rateLimitsRequestId;
                return true;
            }
        }

        public bool TryCompleteWithoutRateLimits(int accountResponseId)
        {
            lock (_sync)
            {
                if (_stage != RefreshStage.AwaitingAccount ||
                    accountResponseId != _accountRequestId)
                {
                    return false;
                }

                Reset();
                return true;
            }
        }

        public bool TryAcceptRateLimits(int responseId)
        {
            lock (_sync)
            {
                if (_stage != RefreshStage.AwaitingRateLimits ||
                    responseId != _rateLimitsRequestId)
                {
                    return false;
                }

                Reset();
                return true;
            }
        }

        public bool TryExpire(DateTimeOffset now)
        {
            lock (_sync)
            {
                if (_stage == RefreshStage.Idle ||
                    now - _startedAt < _timeout)
                {
                    return false;
                }

                Reset();
                return true;
            }
        }

        public void Complete()
        {
            lock (_sync)
            {
                Reset();
            }
        }

        private void Reset()
        {
            _stage = RefreshStage.Idle;
            _startedAt = default(DateTimeOffset);
            _accountRequestId = -1;
            _rateLimitsRequestId = -1;
        }
    }
}
