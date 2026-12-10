using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace kBot
{
    public class SideEntry
    {
        public string Label;
        public string Path;
        public string Kind; // "macro" or "script"

        public SideEntry(string label, string path, string kind)
        {
            Label = label;
            Path = path;
            Kind = kind;
        }
    }

    /// <summary>Save / load of .kbot macro files, the recent list and the sidebar scan.</summary>
    public static class MacroIO
    {
        public const string MacroExt = "kbot";

        private static readonly Regex LineRx = new Regex(
            @"^([a-z_]+)\|(-?\d+)\|(-?\d+)\|([^|]*)\|(\d+(?:-\d+)?)(?:\|(-?\d+)\|(-?\d+))?(?:\|([^|]*))?(?:\|(\d+))?(?:\|(\d+))?$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static void Save(string path, List<Step> steps)
        {
            StringBuilder sb = new StringBuilder();
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            sb.AppendLine("; kBot macro");
            sb.AppendLine("; format: type|x|y|key|delay|x2|y2 (delay may be min-max)");
            sb.AppendLine("; saved " + stamp);
            foreach (Step e in steps)
            {
                sb.Append(e.Type).Append('|')
                  .Append(e.X).Append('|')
                  .Append(e.Y).Append('|')
                  .Append(e.Key).Append('|')
                  .Append(e.Delay).Append('|')
                  .Append(e.X2).Append('|')
                  .Append(e.Y2).Append('|')
                  .Append(e.Hold).Append('|')
                  .Append(e.Repeat).Append('|')
                  .Append(e.RepeatMax).AppendLine();
            }
            if (File.Exists(path))
                File.Delete(path);
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        /// <summary>Loads a macro file; returns the number of skipped bad lines.</summary>
        public static int Load(string path, List<Step> steps)
        {
            steps.Clear();
            int skipped = 0;
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';')
                    continue;
                Match m = LineRx.Match(line);
                if (!m.Success)
                {
                    skipped++;
                    continue;
                }
                string typ = m.Groups[1].Value.ToLowerInvariant();
                if (!StepUtil.IsKnownType(typ))
                {
                    skipped++;
                    continue;
                }
                Step e = new Step();
                e.Type = typ;
                e.X = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                e.Y = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                e.Key = m.Groups[4].Value;
                e.Delay = m.Groups[5].Value;
                e.X2 = m.Groups[6].Success ? int.Parse(m.Groups[6].Value, CultureInfo.InvariantCulture) : 0;
                e.Y2 = m.Groups[7].Success ? int.Parse(m.Groups[7].Value, CultureInfo.InvariantCulture) : 0;
                e.Hold = m.Groups[8].Success ? m.Groups[8].Value : "";
                e.Repeat = m.Groups[9].Success ? int.Parse(m.Groups[9].Value, CultureInfo.InvariantCulture) : 1;
                e.RepeatMax = m.Groups[10].Success ? int.Parse(m.Groups[10].Value, CultureInfo.InvariantCulture) : Math.Max(1, e.Repeat);
                if (e.Repeat < 1) e.Repeat = 1;
                if (e.RepeatMax < e.Repeat) e.RepeatMax = e.Repeat;
                steps.Add(e);
            }
            return skipped;
        }

        // ---------------------------------------------------------------
        //  Recent files
        // ---------------------------------------------------------------
        public static List<string> LoadRecent(string recentFile)
        {
            List<string> recent = new List<string>();
            try
            {
                if (File.Exists(recentFile))
                {
                    foreach (string raw in File.ReadAllLines(recentFile))
                    {
                        string line = raw.Trim();
                        if (line.Length > 0)
                            recent.Add(line);
                    }
                }
            }
            catch
            {
                // ignore
            }
            return recent;
        }

        public static void SaveRecent(string recentFile, List<string> list)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                foreach (string s in list)
                    sb.AppendLine(s);
                if (File.Exists(recentFile))
                    File.Delete(recentFile);
                File.WriteAllText(recentFile, sb.ToString(), new UTF8Encoding(true));
            }
            catch
            {
                // ignore
            }
        }

        public static void AddRecent(string recentFile, string path)
        {
            List<string> recent = LoadRecent(recentFile);
            List<string> newList = new List<string>();
            newList.Add(path);
            foreach (string r in recent)
            {
                if (string.Equals(r, path, StringComparison.OrdinalIgnoreCase))
                    continue;
                newList.Add(r);
                if (newList.Count >= 10)
                    break;
            }
            SaveRecent(recentFile, newList);
        }

        // ---------------------------------------------------------------
        //  Sidebar
        // ---------------------------------------------------------------
        public static List<SideEntry> ScanSidebar(string appDir, string recentFile, string selfPath)
        {
            List<SideEntry> entries = new List<SideEntry>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // recently used first (only files that still exist)
            List<string> recent = LoadRecent(recentFile);
            List<string> kept = new List<string>();
            foreach (string p in recent)
            {
                if (!File.Exists(p))
                    continue;
                kept.Add(p);
                if (seen.Contains(p))
                    continue;
                seen.Add(p);
                entries.Add(new SideEntry("[R] " + Path.GetFileName(p), p, "macro"));
            }
            SaveRecent(recentFile, kept);

            // everything under the app folder
            string[] exts = new string[] { "kbot", "kmr", "ahk" };
            try
            {
                foreach (string file in Directory.GetFiles(appDir, "*.*", SearchOption.AllDirectories))
                {
                    string ext = Path.GetExtension(file).TrimStart('.').ToLowerInvariant();
                    if (Array.IndexOf(exts, ext) < 0)
                        continue;
                    if (selfPath != null && string.Equals(file, selfPath, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (seen.Contains(file))
                        continue;
                    seen.Add(file);
                    string rel = file;
                    if (file.StartsWith(appDir, StringComparison.OrdinalIgnoreCase))
                        rel = file.Substring(appDir.Length).TrimStart('\\');
                    entries.Add(new SideEntry(rel, file, ext == "ahk" ? "script" : "macro"));
                }
            }
            catch
            {
                // ignore scan errors
            }
            return entries;
        }
    }
}
