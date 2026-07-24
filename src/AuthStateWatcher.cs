using System;
using System.IO;
using System.Threading;

namespace CodexQuotaOverlay
{
    internal sealed class AuthStateWatcher : IDisposable
    {
        private readonly string _authPath;
        private readonly Action _onChanged;
        private readonly object _sync = new object();
        private FileSystemWatcher _watcher;
        private Timer _timer;
        private bool _disposed;

        public AuthStateWatcher(string authPath, Action onChanged)
        {
            if (string.IsNullOrEmpty(authPath))
                throw new ArgumentException("An auth path is required.", "authPath");
            if (onChanged == null)
                throw new ArgumentNullException("onChanged");

            _authPath = authPath;
            _onChanged = onChanged;
        }

        public void Start()
        {
            lock (_sync)
            {
                if (_disposed)
                    throw new ObjectDisposedException("AuthStateWatcher");
                if (_watcher != null)
                    return;

                string directory = Path.GetDirectoryName(_authPath);
                if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                    return;

                _timer = new Timer(
                    delegate { Notify(); },
                    null,
                    Timeout.Infinite,
                    Timeout.Infinite);
                _watcher = new FileSystemWatcher(directory, Path.GetFileName(_authPath));
                _watcher.IncludeSubdirectories = false;
                _watcher.NotifyFilter =
                    NotifyFilters.FileName |
                    NotifyFilters.LastWrite |
                    NotifyFilters.CreationTime |
                    NotifyFilters.Size;
                _watcher.Changed += Schedule;
                _watcher.Created += Schedule;
                _watcher.Deleted += Schedule;
                _watcher.Renamed += Schedule;
                _watcher.EnableRaisingEvents = true;
            }
        }

        private void Schedule(object sender, FileSystemEventArgs e)
        {
            lock (_sync)
            {
                if (!_disposed && _timer != null)
                    _timer.Change(250, Timeout.Infinite);
            }
        }

        private void Notify()
        {
            lock (_sync)
            {
                if (_disposed)
                    return;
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

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                    return;
                _disposed = true;
                if (_watcher != null)
                {
                    _watcher.EnableRaisingEvents = false;
                    _watcher.Dispose();
                    _watcher = null;
                }
                if (_timer != null)
                {
                    _timer.Dispose();
                    _timer = null;
                }
            }
        }
    }
}
