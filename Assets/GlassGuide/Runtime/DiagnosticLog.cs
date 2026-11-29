using System;
using System.Collections.Generic;
using System.Text;

namespace GlassGuide
{
    /// <summary>
    /// Small in-memory log buffer shown in the in-app Diagnostics panel.
    /// Nothing here is written to disk or sent anywhere.
    /// </summary>
    public static class DiagnosticLog
    {
        public const int MaxLines = 120;

        private static readonly object Gate = new object();
        private static readonly List<string> Lines = new List<string>();

        public static void Add(string source, string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            string safeSource = string.IsNullOrWhiteSpace(source) ? "App" : source.Trim();
            string line = DateTime.UtcNow.ToString("HH:mm:ss") + "Z [" + safeSource + "] " + message.Trim();

            lock (Gate)
            {
                Lines.Add(line);
                while (Lines.Count > MaxLines)
                {
                    Lines.RemoveAt(0);
                }
            }
        }

        public static string GetReport(int lineCount = 80)
        {
            lock (Gate)
            {
                int count = MathfClamp(lineCount, 1, Lines.Count);
                if (count <= 0)
                {
                    return "No diagnostic events yet.";
                }

                StringBuilder builder = new StringBuilder();
                int start = Lines.Count - count;
                for (int i = start; i < Lines.Count; i++)
                {
                    builder.AppendLine(Lines[i]);
                }

                return builder.ToString();
            }
        }

        public static void Clear()
        {
            lock (Gate)
            {
                Lines.Clear();
            }
        }

        private static int MathfClamp(int value, int min, int max)
        {
            if (max <= 0)
            {
                return 0;
            }

            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }
    }
}
