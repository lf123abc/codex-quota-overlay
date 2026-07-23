using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CodexQuotaOverlay
{
    internal static class SessionScanner
    {
        private const int DefaultFileLimit = 30;
        private const int DefaultTailBytes = 512 * 1024;

        public static QuotaSnapshot FindLatestSnapshot(string sessionsRoot)
        {
            return FindLatestSnapshot(sessionsRoot, DefaultFileLimit, DefaultTailBytes);
        }

        internal static QuotaSnapshot FindLatestSnapshot(
            string sessionsRoot,
            int fileLimit,
            int tailBytes)
        {
            if (string.IsNullOrEmpty(sessionsRoot) || !Directory.Exists(sessionsRoot))
                return null;

            IEnumerable<string> files;
            try
            {
                files = Directory
                    .EnumerateFiles(sessionsRoot, "rollout-*.jsonl", SearchOption.AllDirectories)
                    .OrderByDescending(GetLastWriteTimeSafe)
                    .Take(Math.Max(1, fileLimit))
                    .ToArray();
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }

            QuotaSnapshot latest = null;
            foreach (string file in files)
            {
                foreach (string line in ReadTailLines(file, tailBytes))
                {
                    QuotaSnapshot candidate;
                    if (!QuotaParser.TryParseEventLine(line, out candidate))
                        continue;

                    if (latest == null || candidate.SourceTimestamp > latest.SourceTimestamp)
                        latest = candidate;
                }
            }

            return latest;
        }

        private static DateTime GetLastWriteTimeSafe(string path)
        {
            try
            {
                return File.GetLastWriteTimeUtc(path);
            }
            catch (Exception)
            {
                return DateTime.MinValue;
            }
        }

        private static IEnumerable<string> ReadTailLines(string path, int maxBytes)
        {
            List<string> lines = new List<string>();
            try
            {
                using (FileStream stream = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                {
                    long start = Math.Max(0L, stream.Length - Math.Max(4096, maxBytes));
                    stream.Seek(start, SeekOrigin.Begin);
                    using (StreamReader reader = new StreamReader(
                        stream,
                        new UTF8Encoding(false, false),
                        true,
                        4096))
                    {
                        if (start > 0)
                            reader.ReadLine();

                        string line;
                        while ((line = reader.ReadLine()) != null)
                            lines.Add(line);
                    }
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            return lines;
        }
    }
}
