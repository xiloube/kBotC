using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace kBot
{
    /// <summary>One macro step.</summary>
    public class Step
    {
        public string Type = "";
        public int X;
        public int Y;
        public int X2;
        public int Y2;
        public string Key = "";
        public string Delay = "0";   // "300" or "300-800" (ms)
        public string Hold = "";     // "40-80" (ms) for click styles
        public int Repeat = 1;
        public int RepeatMax = 1;

        // Live playback info only - never saved and not copied by Clone().
        public int LiveRepeatCurrent;
        public int LiveRepeatTotal;

        public Step Clone()
        {
            Step s = new Step();
            s.Type = Type;
            s.X = X;
            s.Y = Y;
            s.X2 = X2;
            s.Y2 = Y2;
            s.Key = Key;
            s.Delay = Delay;
            s.Hold = Hold;
            s.Repeat = Repeat;
            s.RepeatMax = RepeatMax;
            return s;
        }
    }

    /// <summary>Step helpers shared by the UI and the playback engine.</summary>
    public static class StepUtil
    {
        public static readonly Dictionary<string, string> TypeLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "repeat_start", "REPEAT START" },
            { "repeat_end", "REPEAT END" },
            { "find", "FIND" },
            { "key", "KEY" },
            { "click", "CLICK" },
            { "move", "MOVE" },
            { "mdown", "MOUSE DOWN" },
            { "mup", "MOUSE UP" },
            { "wheelup", "WHEEL UP" },
            { "wheeldown", "WHEEL DOWN" },
            { "keydown", "KEY DOWN" },
            { "keyup", "KEY UP" },
            { "pixel", "PIXEL WAIT" },
            { "delay", "DELAY" },
            { "text", "TEXT" },
            { "findimg", "FIND IMAGE" },
            { "ifimg", "IF IMAGE" },
            { "else", "ELSE" },
            { "endif", "END IF" }
        };

        /// <summary>Types offered in the editor dropdowns (repeat markers excluded).</summary>
        public static readonly string[] EditorTypes = new string[]
        {
            "click", "move", "mdown", "mup", "wheelup", "wheeldown",
            "keydown", "keyup", "key", "pixel", "delay", "text", "find",
            "findimg", "ifimg"
        };

        public static readonly string[] ClickStyles = new string[]
        {
            "Extremely fast (40-80ms)",
            "Fast (80-120ms)",
            "Normal (100-180ms)",
            "Slow (180-300ms)"
        };

        public static readonly string[] ClickStyleRanges = new string[]
        {
            "40-80", "80-120", "100-180", "180-300"
        };

        private static readonly Regex DelayRx = new Regex(@"^\d+(-\d+)?$", RegexOptions.Compiled);
        private static readonly Regex HexRx = new Regex(@"^[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

        private static readonly Random rng = new Random();
        private static readonly object rngLock = new object();

        public static int Rand(int lo, int hi)
        {
            lock (rngLock)
            {
                if (hi <= lo)
                    return lo;
                return rng.Next(lo, hi + 1);
            }
        }

        public static bool IsValidDelay(string s)
        {
            return s != null && DelayRx.IsMatch(s.Trim());
        }

        public static bool IsHexColor(string s)
        {
            return s != null && HexRx.IsMatch(s.Trim());
        }

        public static string NormalizeColor(string s)
        {
            s = (s ?? "").Trim();
            s = Regex.Replace(s, @"^(#|0x)", "", RegexOptions.IgnoreCase);
            return s.ToUpperInvariant();
        }

        public static string TypeLabel(string type)
        {
            string label;
            return TypeLabels.TryGetValue(type ?? "", out label) ? label : (type ?? "");
        }

        public static int RandomDelayMs(string spec)
        {
            string s = (spec ?? "").Trim();
            if (s.Length == 0)
                return 0;
            int pos = s.IndexOf('-');
            if (pos > 0)
            {
                int lo, hi;
                if (int.TryParse(s.Substring(0, pos), out lo) && int.TryParse(s.Substring(pos + 1), out hi))
                {
                    if (hi < lo)
                    {
                        int t = lo;
                        lo = hi;
                        hi = t;
                    }
                    return Rand(lo, hi);
                }
                return 0;
            }
            int n;
            return int.TryParse(s, out n) ? n : 0;
        }

        public static double RandomFloatRange(string spec, double defVal)
        {
            string s = (spec ?? "").Trim();
            if (s.Length == 0)
                return defVal;
            int pos = s.IndexOf('-', 1);
            if (pos > 0)
            {
                double lo, hi;
                if (double.TryParse(s.Substring(0, pos), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out lo)
                    && double.TryParse(s.Substring(pos + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hi))
                {
                    if (hi < lo)
                    {
                        double t = lo;
                        lo = hi;
                        hi = t;
                    }
                    double r = Rand(0, 1000) / 1000.0;
                    return lo + (hi - lo) * r;
                }
                return defVal;
            }
            double v;
            if (double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
                return v;
            return defVal;
        }

        public static int StepRepeat(Step e)
        {
            int lo = e.Repeat;
            int hi = e.RepeatMax;
            if (lo < 1) lo = 1;
            if (hi < lo) hi = lo;
            if (hi > lo)
                return Rand(lo, hi);
            return lo;
        }

        public static string DetailsText(Step e)
        {
            switch (e.Type)
            {
                case "move":
                    return "(" + e.X + ", " + e.Y + ")";
                case "mdown":
                case "mup":
                    return e.Key + " (" + e.X + ", " + e.Y + ")";
                case "click":
                    {
                        string t;
                        if (e.X2 > e.X && e.Y2 > e.Y)
                            t = e.Key + " in box (" + e.X + ", " + e.Y + ")-(" + e.X2 + ", " + e.Y2 + ")";
                        else
                            t = e.Key + " (" + e.X + ", " + e.Y + ")";
                        if (!string.IsNullOrEmpty(e.Hold))
                            t += "  hold " + e.Hold + " ms";
                        return t;
                    }
                case "wheelup":
                case "wheeldown":
                    return "(" + e.X + ", " + e.Y + ")";
                case "keydown":
                case "keyup":
                case "key":
                    return e.Key;
                case "pixel":
                    return "#" + e.Key + " @ (" + e.X + ", " + e.Y + ")  wait up to " + e.Delay + " ms";
                case "find":
                    return "#" + e.Key + " in (" + e.X + ", " + e.Y + ")-(" + e.X2 + ", " + e.Y2 + ")";
                case "delay":
                    return "pause";
                case "repeat_start":
                    {
                        string t = e.RepeatMax > e.Repeat
                            ? e.Repeat + "-" + e.RepeatMax
                            : e.Repeat.ToString();
                        if (e.LiveRepeatTotal > 0)
                            t += " (Repeat " + e.LiveRepeatCurrent + " / " + e.LiveRepeatTotal + ")";
                        return t;
                    }
                case "repeat_end":
                    return "(loop back)";
                case "findimg":
                    return ImageStep.Describe(e.Key) + " in (" + e.X + ", " + e.Y + ")-(" + e.X2 + ", " + e.Y2 + ")";
                case "ifimg":
                    return ImageStep.Describe(e.Key) + (e.Delay != "0" ? "  wait " + e.Delay + " ms" : "");
                case "else":
                    return "(else branch)";
                case "endif":
                    return "(end if)";
                case "text":
                    {
                        string t = e.Key ?? "";
                        if (t.Length > 60)
                            t = t.Substring(0, 60) + "...";
                        return "\"" + t + "\"";
                    }
                default:
                    return "";
            }
        }

        public static string FormatMs(long ms)
        {
            if (ms < 0) ms = 0;
            long h = ms / 3600000;
            ms -= h * 3600000;
            long m = ms / 60000;
            ms -= m * 60000;
            long s = ms / 1000;
            ms -= s * 1000;
            return Pad(h, 2) + ":" + Pad(m, 2) + ":" + Pad(s, 2) + ":" + Pad(ms, 3);
        }

        private static string Pad(long n, int width)
        {
            string s = n.ToString();
            while (s.Length < width)
                s = "0" + s;
            return s;
        }

        public static int HexToInt(string s)
        {
            int n = 0;
            foreach (char c in s.ToUpperInvariant())
            {
                int d = "0123456789ABCDEF".IndexOf(c);
                if (d < 0) d = 0;
                n = n * 16 + d;
            }
            return n;
        }

        public static string DelayDisplay(string delay)
        {
            string d = delay ?? "";
            if (d.IndexOf('-') < 0)
                d = "+" + d;
            return d;
        }

        public static bool IsKnownType(string type)
        {
            return type != null && TypeLabels.ContainsKey(type);
        }
    }
}
