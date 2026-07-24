using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace CodexQuotaOverlay
{
    internal static class CodexExecutableLocator
    {
        public static string FindRunnable(string chatGptExecutable)
        {
            string packaged = FromChatGptExecutable(chatGptExecutable);
            if (string.IsNullOrEmpty(packaged))
                return null;

            string localAppData = Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData);
            string cacheRoot = Path.Combine(
                localAppData,
                "OpenAI",
                "Codex",
                "bin");
            string cached = FindNewestCachedExecutable(
                cacheRoot,
                delegate(string candidate)
                {
                    return AuthenticodeVerifier.HasSameTrustedSigner(
                        candidate,
                        packaged);
                });
            return string.IsNullOrEmpty(cached) ? packaged : cached;
        }

        public static string FromChatGptExecutable(string chatGptExecutable)
        {
            if (string.IsNullOrEmpty(chatGptExecutable) ||
                !string.Equals(
                    Path.GetFileName(chatGptExecutable),
                    "ChatGPT.exe",
                    StringComparison.OrdinalIgnoreCase) ||
                chatGptExecutable.IndexOf(
                    "\\WindowsApps\\OpenAI.Codex_",
                    StringComparison.OrdinalIgnoreCase) < 0)
            {
                return null;
            }

            string appDirectory = Path.GetDirectoryName(chatGptExecutable);
            return string.IsNullOrEmpty(appDirectory)
                ? null
                : Path.Combine(appDirectory, "resources", "codex.exe");
        }

        internal static string FindNewestCachedExecutable(
            string cacheRoot,
            Func<string, bool> isTrusted)
        {
            if (string.IsNullOrEmpty(cacheRoot) ||
                isTrusted == null ||
                !Directory.Exists(cacheRoot))
            {
                return null;
            }

            string resolvedRoot;
            try
            {
                DirectoryInfo rootInfo = new DirectoryInfo(cacheRoot);
                if ((rootInfo.Attributes & FileAttributes.ReparsePoint) != 0)
                    return null;
                resolvedRoot = Path.GetFullPath(rootInfo.FullName)
                    .TrimEnd(Path.DirectorySeparatorChar) +
                    Path.DirectorySeparatorChar;
            }
            catch (Exception ex)
            {
                if (ex is IOException ||
                    ex is UnauthorizedAccessException ||
                    ex is ArgumentException ||
                    ex is NotSupportedException)
                {
                    return null;
                }
                throw;
            }

            List<FileInfo> candidates = new List<FileInfo>();
            string[] directories;
            try
            {
                directories = Directory.GetDirectories(
                    resolvedRoot,
                    "*",
                    SearchOption.TopDirectoryOnly);
            }
            catch (Exception ex)
            {
                if (ex is IOException || ex is UnauthorizedAccessException)
                    return null;
                throw;
            }

            foreach (string directory in directories)
            {
                try
                {
                    DirectoryInfo directoryInfo = new DirectoryInfo(directory);
                    if ((directoryInfo.Attributes & FileAttributes.ReparsePoint) != 0)
                        continue;

                    string candidate = Path.GetFullPath(
                        Path.Combine(directoryInfo.FullName, "codex.exe"));
                    if (!candidate.StartsWith(
                        resolvedRoot,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    FileInfo file = new FileInfo(candidate);
                    if (!file.Exists ||
                        (file.Attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }

                    candidates.Add(file);
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException) &&
                        !(ex is UnauthorizedAccessException) &&
                        !(ex is ArgumentException) &&
                        !(ex is NotSupportedException) &&
                        !(ex is System.Security.SecurityException) &&
                        !(ex is System.Security.Cryptography.CryptographicException))
                    {
                        throw;
                    }
                }
            }

            candidates.Sort(
                delegate(FileInfo left, FileInfo right)
                {
                    int byWriteTime = right.LastWriteTimeUtc.CompareTo(
                        left.LastWriteTimeUtc);
                    return byWriteTime != 0
                        ? byWriteTime
                        : string.Compare(
                            left.FullName,
                            right.FullName,
                            StringComparison.OrdinalIgnoreCase);
                });

            foreach (FileInfo candidate in candidates)
            {
                try
                {
                    if (isTrusted(candidate.FullName))
                        return candidate.FullName;
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException) &&
                        !(ex is UnauthorizedAccessException) &&
                        !(ex is System.Security.SecurityException) &&
                        !(ex is System.Security.Cryptography.CryptographicException))
                    {
                        throw;
                    }
                }
            }

            return null;
        }

        private static class AuthenticodeVerifier
        {
            private static readonly Guid ActionGenericVerifyV2 =
                new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

            public static bool HasSameTrustedSigner(
                string candidate,
                string packaged)
            {
                if (!VerifyEmbeddedSignature(candidate))
                    return false;

                string candidateSigner = GetSignerThumbprint(candidate);
                string packagedSigner = GetSignerThumbprint(packaged);
                return !string.IsNullOrEmpty(candidateSigner) &&
                    string.Equals(
                        candidateSigner,
                        packagedSigner,
                        StringComparison.OrdinalIgnoreCase);
            }

            private static string GetSignerThumbprint(string path)
            {
                try
                {
                    using (X509Certificate signed =
                        X509Certificate.CreateFromSignedFile(path))
                    using (X509Certificate2 certificate =
                        new X509Certificate2(signed))
                    {
                        return certificate.Thumbprint;
                    }
                }
                catch (Exception ex)
                {
                    if (ex is IOException ||
                        ex is UnauthorizedAccessException ||
                        ex is System.Security.Cryptography.CryptographicException)
                    {
                        return null;
                    }
                    throw;
                }
            }

            private static bool VerifyEmbeddedSignature(string path)
            {
                IntPtr pathPointer = IntPtr.Zero;
                IntPtr fileInfoPointer = IntPtr.Zero;
                IntPtr trustDataPointer = IntPtr.Zero;
                try
                {
                    pathPointer = Marshal.StringToCoTaskMemUni(path);
                    WinTrustFileInfo fileInfo = new WinTrustFileInfo
                    {
                        Size = (uint)Marshal.SizeOf(typeof(WinTrustFileInfo)),
                        FilePath = pathPointer,
                        FileHandle = IntPtr.Zero,
                        KnownSubject = IntPtr.Zero
                    };
                    fileInfoPointer = Marshal.AllocHGlobal(
                        Marshal.SizeOf(typeof(WinTrustFileInfo)));
                    Marshal.StructureToPtr(fileInfo, fileInfoPointer, false);

                    WinTrustData trustData = new WinTrustData
                    {
                        Size = (uint)Marshal.SizeOf(typeof(WinTrustData)),
                        PolicyCallbackData = IntPtr.Zero,
                        SipClientData = IntPtr.Zero,
                        UiChoice = 2,
                        RevocationChecks = 0,
                        UnionChoice = 1,
                        FileInfo = fileInfoPointer,
                        StateAction = 0,
                        StateData = IntPtr.Zero,
                        UrlReference = IntPtr.Zero,
                        ProviderFlags = 0x00001000,
                        UiContext = 0,
                        SignatureSettings = IntPtr.Zero
                    };
                    trustDataPointer = Marshal.AllocHGlobal(
                        Marshal.SizeOf(typeof(WinTrustData)));
                    Marshal.StructureToPtr(trustData, trustDataPointer, false);

                    return WinVerifyTrust(
                        IntPtr.Zero,
                        ActionGenericVerifyV2,
                        trustDataPointer) == 0;
                }
                catch (DllNotFoundException)
                {
                    return false;
                }
                catch (EntryPointNotFoundException)
                {
                    return false;
                }
                finally
                {
                    if (trustDataPointer != IntPtr.Zero)
                        Marshal.FreeHGlobal(trustDataPointer);
                    if (fileInfoPointer != IntPtr.Zero)
                        Marshal.FreeHGlobal(fileInfoPointer);
                    if (pathPointer != IntPtr.Zero)
                        Marshal.FreeCoTaskMem(pathPointer);
                }
            }

            [DllImport(
                "wintrust.dll",
                ExactSpelling = true,
                SetLastError = true,
                CharSet = CharSet.Unicode)]
            private static extern uint WinVerifyTrust(
                IntPtr windowHandle,
                [MarshalAs(UnmanagedType.LPStruct)] Guid actionId,
                IntPtr trustData);

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            private struct WinTrustFileInfo
            {
                public uint Size;
                public IntPtr FilePath;
                public IntPtr FileHandle;
                public IntPtr KnownSubject;
            }

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            private struct WinTrustData
            {
                public uint Size;
                public IntPtr PolicyCallbackData;
                public IntPtr SipClientData;
                public uint UiChoice;
                public uint RevocationChecks;
                public uint UnionChoice;
                public IntPtr FileInfo;
                public uint StateAction;
                public IntPtr StateData;
                public IntPtr UrlReference;
                public uint ProviderFlags;
                public uint UiContext;
                public IntPtr SignatureSettings;
            }
        }
    }
}
