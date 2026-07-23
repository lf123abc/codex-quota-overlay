using System;
using System.IO;
using System.Threading;

namespace CodexQuotaOverlay
{
    internal sealed class SessionWatcher : IDisposable
    {
        private const int FastRefreshMilliseconds = 100;
        private const int SettledRefreshMilliseconds = 300;
        private readonly string _sessionsRoot;
        private readonly Action _onChanged;
        private readonly object _sync = new object();
        private FileSystemWatcher _watcher;
        private Timer _fastRefresh;
        private Timer _settledRefresh;
        private bool _fastRefreshScheduled;
        private bool _disposed;

        public SessionWatcher(string sessionsRoot, Action onChanged)
        {
            if (string.IsNullOrEmpty(sessionsRoot))
                throw new ArgumentException("A sessions root is required.", "sessionsRoot");
            if (onChanged == null)
                throw new ArgumentNullException("onChanged");

            _sessionsRoot = sessionsRoot;
            _onChanged = onChanged;
        }

        public bool IsRunning
        {
            get
            {
                lock (_sync)
                    return _watcher != null && _watcher.EnableRaisingEvents;
            }
        }

        public void Start()
        {
            lock (_sync)
            {
                if (_disposed)
                    throw new ObjectDisposedException("SessionWatcher");
                if (_watcher != null)
                    return;
                if (!Directory.Exists(_sessionsRoot))
                    return;

                _fastRefresh = new Timer(
                    delegate { RunRefresh(true); },
                    null,
                    Timeout.Infinite,
                    Timeout.Infinite);
                _settledRefresh = new Timer(
                    delegate { RunRefresh(false); },
                    null,
                    Timeout.Infinite,
                    Timeout.Infinite);

                _watcher = new FileSystemWatcher(_sessionsRoot, "rollout-*.jsonl");
                _watcher.IncludeSubdirectories = true;
                _watcher.NotifyFilter =
                    NotifyFilters.FileName |
                    NotifyFilters.LastWrite |
                    NotifyFilters.CreationTime;
                _watcher.Changed += Schedule;
                _watcher.Created += Schedule;
                _watcher.Renamed += Schedule;
                _watcher.Error += OnError;
                _watcher.EnableRaisingEvents = true;
            }
        }

        private void Schedule(object sender, FileSystemEventArgs e)
        {
            lock (_sync)
            {
                if (_disposed)
                    return;

                if (!_fastRefreshScheduled && _fastRefresh != null)
                {
                    _fastRefreshScheduled = true;
                    _fastRefresh.Change(FastRefreshMilliseconds, Timeout.Infinite);
                }

                if (_settledRefresh != null)
                    _settledRefresh.Change(SettledRefreshMilliseconds, Timeout.Infinite);
            }
        }

        private void RunRefresh(bool fastRefresh)
        {
            lock (_sync)
            {
                if (_disposed)
                    return;
                if (fastRefresh)
                    _fastRefreshScheduled = false;
            }

            try
            {
                _onChanged();
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void OnError(object sender, ErrorEventArgs e)
        {
            lock (_sync)
                StopWatcher();
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                    return;
                _disposed = true;
                StopWatcher();
                if (_fastRefresh != null)
                {
                    _fastRefresh.Dispose();
                    _fastRefresh = null;
                }
                if (_settledRefresh != null)
                {
                    _settledRefresh.Dispose();
                    _settledRefresh = null;
                }
            }
        }

        private void StopWatcher()
        {
            if (_watcher == null)
                return;
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
            _watcher = null;
        }
    }
}
