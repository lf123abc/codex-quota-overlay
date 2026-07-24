using System;

namespace CodexQuotaOverlay
{
    internal enum QuotaInterfaceState
    {
        Loading,
        Ready,
        SignedOut,
        WeeklyUnavailable,
        Unsupported,
        Unavailable
    }

    internal sealed class QuotaRuntimeState
    {
        public QuotaRuntimeState()
        {
            InterfaceState = QuotaInterfaceState.Loading;
            InterfaceMessage = string.Empty;
        }

        public AccountInfo Account { get; private set; }
        public QuotaSnapshot Snapshot { get; private set; }
        public QuotaInterfaceState InterfaceState { get; private set; }
        public string InterfaceMessage { get; private set; }

        public bool AcceptAccount(AccountInfo account)
        {
            string previousIdentity = Account == null
                ? string.Empty
                : (Account.Type ?? string.Empty) + "\n" + (Account.Email ?? string.Empty);
            string nextIdentity = account == null
                ? string.Empty
                : (account.Type ?? string.Empty) + "\n" + (account.Email ?? string.Empty);
            bool changed = Account != null &&
                !string.Equals(
                    previousIdentity,
                    nextIdentity,
                    StringComparison.OrdinalIgnoreCase);

            if (changed)
                Snapshot = null;
            Account = account;
            InterfaceMessage = string.Empty;
            InterfaceState = account == null ||
                !string.Equals(account.Type, "chatgpt", StringComparison.OrdinalIgnoreCase)
                ? QuotaInterfaceState.SignedOut
                : Snapshot == null
                    ? QuotaInterfaceState.Loading
                    : Snapshot.WeeklyWindow == null
                        ? QuotaInterfaceState.WeeklyUnavailable
                        : QuotaInterfaceState.Ready;
            return changed;
        }

        public void AcceptSnapshot(QuotaSnapshot snapshot)
        {
            Snapshot = snapshot;
            InterfaceMessage = string.Empty;
            InterfaceState = snapshot == null || snapshot.WeeklyWindow == null
                ? QuotaInterfaceState.WeeklyUnavailable
                : QuotaInterfaceState.Ready;
        }

        public void ClearForAccountChange()
        {
            Account = null;
            Snapshot = null;
            InterfaceState = QuotaInterfaceState.Loading;
            InterfaceMessage = "账号已切换，正在重新读取";
        }

        public void SetFailure(string message, bool unsupported)
        {
            InterfaceState = unsupported
                ? QuotaInterfaceState.Unsupported
                : QuotaInterfaceState.Unavailable;
            InterfaceMessage = message ?? string.Empty;
        }
    }
}
