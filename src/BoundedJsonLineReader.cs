using System;
using System.IO;
using System.Text;

namespace CodexQuotaOverlay
{
    internal static class BoundedJsonLineReader
    {
        public static bool TryReadLine(
            TextReader reader,
            int maxCharacters,
            out string line,
            out bool overflow)
        {
            line = null;
            overflow = false;
            if (reader == null || maxCharacters < 1)
                return false;

            StringBuilder value = new StringBuilder(Math.Min(maxCharacters, 4096));
            bool readAny = false;
            while (true)
            {
                int next = reader.Read();
                if (next < 0)
                {
                    if (!readAny)
                        return false;
                    break;
                }

                readAny = true;
                char character = (char)next;
                if (character == '\n')
                    break;
                if (character == '\r')
                    continue;
                if (value.Length < maxCharacters)
                    value.Append(character);
                else
                    overflow = true;
            }

            if (!overflow)
                line = value.ToString();
            return true;
        }
    }
}
