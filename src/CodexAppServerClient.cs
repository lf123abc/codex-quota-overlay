using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace CodexQuotaOverlay
{
    internal sealed class AccountInfoEventArgs : EventArgs
    {
        public AccountInfoEventArgs(AccountInfo account)
        {
            Account = account;
        }

        public AccountInfo Account { get; private set; }
    }

    internal sealed class QuotaSnapshotEventArgs : EventArgs
    {
        public QuotaSnapshotEventArgs(QuotaSnapshot snapshot)
        {
            Snapshot = snapshot;
        }

        public QuotaSnapshot Snapshot { get; private set; }
    }

    internal sealed class AppServerFailureEventArgs : EventArgs
    {
        public AppServerFailureEventArgs(string message)
        {
            Message = message;
        }

        public string Message { get; private set; }
    }

    internal sealed class CodexAppServerClient : IDisposable
    {
        private readonly object _writeLock = new object();
        private readonly AppServerRefreshTransaction _refreshTransaction =
            new AppServerRefreshTransaction(TimeSpan.FromSeconds(15));
        private Process _process;
        private StreamWriter _writer;
        private Thread _readerThread;
        private Thread _errorThread;
        private int _nextRequestId = 1;
        private int _initializeId;
        private bool _initialized;
        private bool _stopping;

        public event EventHandler<AccountInfoEventArgs> AccountReceived;
        public event EventHandler<QuotaSnapshotEventArgs> SnapshotReceived;
        public event EventHandler AuthChanged;
        public event EventHandler<AppServerFailureEventArgs> Failed;

        public bool IsRunning
        {
            get
            {
                Process process = _process;
                if (process == null)
                    return false;
                try
                {
                    return !process.HasExited;
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            }
        }

        public DateTimeOffset LastResponseAt { get; private set; }

        public bool Start(string executablePath)
        {
            if (string.IsNullOrEmpty(executablePath) || !File.Exists(executablePath))
                return false;

            Stop();
            _stopping = false;
            _initialized = false;
            _nextRequestId = 1;
            _refreshTransaction.Complete();
            try
            {
                ProcessStartInfo start = new ProcessStartInfo
                {
                    FileName = executablePath,
                    Arguments = "app-server --listen stdio://",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = new UTF8Encoding(false, false),
                    StandardErrorEncoding = new UTF8Encoding(false, false)
                };

                _process = new Process { StartInfo = start, EnableRaisingEvents = true };
                _process.Exited += OnProcessExited;
                if (!_process.Start())
                {
                    Stop();
                    return false;
                }

                _writer = _process.StandardInput;
                _writer.AutoFlush = true;
                _readerThread = new Thread(ReadOutput)
                {
                    IsBackground = true,
                    Name = "CodexQuotaOverlay.AppServerOutput"
                };
                _errorThread = new Thread(DrainErrors)
                {
                    IsBackground = true,
                    Name = "CodexQuotaOverlay.AppServerErrors"
                };
                _readerThread.Start();
                _errorThread.Start();

                _initializeId = NextRequestId();
                return TryWrite(AppServerProtocol.CreateInitializeRequest(
                    _initializeId,
                    "1.1.4"));
            }
            catch (Exception ex)
            {
                if (ex is IOException ||
                    ex is InvalidOperationException ||
                    ex is System.ComponentModel.Win32Exception ||
                    ex is UnauthorizedAccessException)
                {
                    Stop();
                    return false;
                }
                throw;
            }
        }

        public bool RequestRefresh()
        {
            if (!_initialized || !IsRunning)
                return false;

            int accountRequestId = NextRequestId();
            if (!_refreshTransaction.TryBegin(
                DateTimeOffset.UtcNow,
                accountRequestId))
            {
                return true;
            }

            bool sent = TryWrite(
                AppServerProtocol.CreateAccountReadRequest(accountRequestId));
            if (!sent)
                _refreshTransaction.Complete();
            return sent;
        }

        public bool CheckRefreshTimeout(DateTimeOffset now)
        {
            if (!_refreshTransaction.TryExpire(now))
                return false;

            RaiseFailure("Codex 额度读取超时");
            return true;
        }

        private void ReadOutput()
        {
            try
            {
                while (!_stopping && _process != null)
                {
                    string line;
                    bool overflow;
                    if (!BoundedJsonLineReader.TryReadLine(
                        _process.StandardOutput,
                        AppServerProtocol.MaxMessageCharacters,
                        out line,
                        out overflow))
                    {
                        break;
                    }
                    if (overflow || string.IsNullOrEmpty(line))
                        continue;

                    LastResponseAt = DateTimeOffset.UtcNow;
                    HandleMessage(line);
                }
            }
            catch (IOException)
            {
                RaiseFailure("Codex 额度接口连接已中断");
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private void HandleMessage(string line)
        {
            int responseId = AppServerProtocol.GetResponseId(line);
            if (!_initialized && responseId == _initializeId)
            {
                _initialized = true;
                TryWrite(AppServerProtocol.CreateInitializedNotification());
                RequestRefresh();
                return;
            }

            if (AppServerProtocol.IsAccountUpdatedNotification(line))
            {
                EventHandler handler = AuthChanged;
                if (handler != null)
                    handler(this, EventArgs.Empty);
                return;
            }

            if (AppServerProtocol.IsRateLimitsUpdatedNotification(line))
            {
                RequestRefresh();
                return;
            }

            AccountInfo account;
            if (AppServerProtocol.TryParseAccountResponse(line, out account))
            {
                bool isChatGpt = account != null &&
                    string.Equals(
                        account.Type,
                        "chatgpt",
                        StringComparison.OrdinalIgnoreCase);
                int rateLimitsRequestId = isChatGpt ? NextRequestId() : -1;
                bool accepted = isChatGpt
                    ? _refreshTransaction.TryContinueWithRateLimits(
                        responseId,
                        rateLimitsRequestId)
                    : _refreshTransaction.TryCompleteWithoutRateLimits(responseId);
                if (!accepted)
                    return;

                EventHandler<AccountInfoEventArgs> handler = AccountReceived;
                if (handler != null)
                    handler(this, new AccountInfoEventArgs(account));

                if (isChatGpt && !TryWrite(
                    AppServerProtocol.CreateRateLimitsReadRequest(
                        rateLimitsRequestId)))
                {
                    _refreshTransaction.Complete();
                    RaiseFailure("无法向 Codex 额度接口发送请求");
                }
                return;
            }

            QuotaSnapshot snapshot;
            if (AppServerProtocol.TryParseRateLimitsResponse(
                line,
                DateTimeOffset.UtcNow,
                out snapshot))
            {
                if (!_refreshTransaction.TryAcceptRateLimits(responseId))
                    return;

                EventHandler<QuotaSnapshotEventArgs> handler = SnapshotReceived;
                if (handler != null)
                    handler(this, new QuotaSnapshotEventArgs(snapshot));
                return;
            }

        }

        private void DrainErrors()
        {
            try
            {
                string ignored;
                bool overflow;
                while (!_stopping && _process != null &&
                    BoundedJsonLineReader.TryReadLine(
                        _process.StandardError,
                        64 * 1024,
                        out ignored,
                        out overflow))
                {
                }
            }
            catch (IOException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private int NextRequestId()
        {
            return Interlocked.Increment(ref _nextRequestId);
        }

        private bool TryWrite(string line)
        {
            lock (_writeLock)
            {
                if (_writer == null || _stopping)
                    return false;
                try
                {
                    _writer.WriteLine(line);
                    return true;
                }
                catch (IOException)
                {
                    RaiseFailure("无法向 Codex 额度接口发送请求");
                    return false;
                }
                catch (ObjectDisposedException)
                {
                    return false;
                }
            }
        }

        private void OnProcessExited(object sender, EventArgs e)
        {
            if (!_stopping)
                RaiseFailure("Codex 额度接口已退出");
        }

        private void RaiseFailure(string message)
        {
            if (_stopping)
                return;
            EventHandler<AppServerFailureEventArgs> handler = Failed;
            if (handler != null)
                handler(this, new AppServerFailureEventArgs(message));
        }

        public void Stop()
        {
            _stopping = true;
            _refreshTransaction.Complete();
            StreamWriter writer = _writer;
            _writer = null;
            if (writer != null)
            {
                try
                {
                    writer.Close();
                }
                catch (IOException)
                {
                }
            }

            Process process = _process;
            _process = null;
            if (process != null)
            {
                process.Exited -= OnProcessExited;
                try
                {
                    if (!process.HasExited && !process.WaitForExit(750))
                        process.Kill();
                }
                catch (InvalidOperationException)
                {
                }
                catch (System.ComponentModel.Win32Exception)
                {
                }
                process.Dispose();
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
