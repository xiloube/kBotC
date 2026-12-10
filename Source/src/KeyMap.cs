using System;
using System.Collections.Generic;

namespace kBot
{
    public class KeyDef
    {
        public string Name;
        public int Vk;
        public int Scan;
        public bool Extended;

        public KeyDef(string name, int vk, int scan, bool extended)
        {
            Name = name;
            Vk = vk;
            Scan = scan;
            Extended = extended;
        }
    }

    /// <summary>Maps AHK-style key names to virtual keys / scan codes and back.</summary>
    public static class KeyMap
    {
        // Keys captured while recording (F9/F10/F11 are reserved for the recorder).
        public static readonly List<string> RecordKeys = new List<string>();
        // Keys offered in the keyboard-input dialog.
        public static readonly List<string> SendKeys = new List<string>();

        private static readonly Dictionary<string, KeyDef> byName = new Dictionary<string, KeyDef>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, KeyDef> byVk = new Dictionary<int, KeyDef>();

        static KeyMap()
        {
            int scan;
            // letters
            for (char c = 'a'; c <= 'z'; c++)
            {
                int vk = (int)char.ToUpperInvariant(c);
                scan = (int)Native.MapVirtualKey((uint)vk, Native.MAPVK_VK_TO_VSC);
                Add(new KeyDef(c.ToString(), vk, scan, false), true);
            }
            // digits
            for (int d = 0; d <= 9; d++)
            {
                int vk = 0x30 + d;
                scan = (int)Native.MapVirtualKey((uint)vk, Native.MAPVK_VK_TO_VSC);
                Add(new KeyDef(d.ToString(), vk, scan, false), true);
            }
            // function keys
            for (int i = 1; i <= 24; i++)
            {
                int vk = 0x6F + i; // VK_F1 = 0x70
                scan = (int)Native.MapVirtualKey((uint)vk, Native.MAPVK_VK_TO_VSC);
                bool record = !(i == 9 || i == 10 || i == 11);
                Add(new KeyDef("F" + i, vk, scan, false), record);
            }
            // special keys
            AddSpecial("Enter", 0x0D, false, true);
            AddSpecial("Space", 0x20, false, true);
            AddSpecial("Tab", 0x09, false, true);
            AddSpecial("Escape", 0x1B, false, true);
            AddSpecial("Backspace", 0x08, false, true);
            AddSpecial("Delete", 0x2E, true, true);
            AddSpecial("Insert", 0x2D, true, true);
            AddSpecial("Home", 0x24, true, true);
            AddSpecial("End", 0x23, true, true);
            AddSpecial("PgUp", 0x21, true, true);
            AddSpecial("PgDn", 0x22, true, true);
            AddSpecial("Up", 0x26, true, true);
            AddSpecial("Down", 0x28, true, true);
            AddSpecial("Left", 0x25, true, true);
            AddSpecial("Right", 0x27, true, true);
            for (int i = 0; i <= 9; i++)
                AddSpecial("Numpad" + i, 0x60 + i, false, true);
            AddSpecial("NumpadDot", 0x6E, false, true);
            AddSpecial("NumpadEnter", 0x0D, true, true);
            AddSpecial("NumpadAdd", 0x6B, false, true);
            AddSpecial("NumpadSub", 0x6D, false, true);
            AddSpecial("NumpadMult", 0x6A, false, true);
            AddSpecial("NumpadDiv", 0x6F, false, true);
            AddSpecial("LShift", 0xA0, false, true);
            AddSpecial("RShift", 0xA1, false, true);
            AddSpecial("LControl", 0xA2, false, true);
            AddSpecial("RControl", 0xA3, true, true);
            AddSpecial("LAlt", 0xA4, false, true);
            AddSpecial("RAlt", 0xA5, true, true);
            AddSpecial("LWin", 0x5B, true, true);
            AddSpecial("RWin", 0x5C, true, true);
            AddSpecial("CapsLock", 0x14, false, true);
            AddSpecial("NumLock", 0x90, true, true);
            AddSpecial("ScrollLock", 0x91, false, true);
            AddSpecial("PrintScreen", 0x2C, true, true);
            AddSpecial("AppsKey", 0x5D, true, true);

            // punctuation (US layout)
            AddSpecial("-", 0xBD, false, true);
            AddSpecial("=", 0xBB, false, true);
            AddSpecial("[", 0xDB, false, true);
            AddSpecial("]", 0xDD, false, true);
            AddSpecial("\\", 0xDC, false, true);
            AddSpecial(";", 0xBA, false, true);
            AddSpecial("'", 0xDE, false, true);
            AddSpecial(",", 0xBC, false, true);
            AddSpecial(".", 0xBE, false, true);
            AddSpecial("/", 0xBF, false, true);

            // Send list = record list + the reserved keys
            SendKeys.AddRange(RecordKeys);
            SendKeys.Add("F9");
            SendKeys.Add("F10");
            SendKeys.Add("F11");
        }

        private static void Add(KeyDef def, bool recordable)
        {
            byName[def.Name] = def;
            if (!byVk.ContainsKey(def.Vk))
                byVk[def.Vk] = def;
            if (recordable)
                RecordKeys.Add(def.Name);
        }

        private static void AddSpecial(string name, int vk, bool extended, bool recordable)
        {
            int scan = (int)Native.MapVirtualKey((uint)vk, Native.MAPVK_VK_TO_VSC);
            Add(new KeyDef(name, vk, scan, extended), recordable);
        }

        public static KeyDef Get(string name)
        {
            if (name == null)
                return null;
            KeyDef def;
            return byName.TryGetValue(name, out def) ? def : null;
        }

        /// <summary>Resolves a low-level hook event to a key name (null when unknown).</summary>
        public static KeyDef Resolve(uint vk, uint scan, uint flags)
        {
            bool extended = (flags & Native.LLKHF_EXTENDED) != 0;

            // Numpad Enter shares VK_RETURN with Enter.
            if (vk == 0x0D && extended)
                return Get("NumpadEnter");

            // Shift / Ctrl / Alt may arrive as left/right specific already.
            if (vk == 0xA0 || (vk == 0x10 && scan == 0x2A))
                return Get("LShift");
            if (vk == 0xA1 || (vk == 0x10 && scan == 0x36))
                return Get("RShift");
            if (vk == 0xA2 || (vk == 0x11 && !extended))
                return Get("LControl");
            if (vk == 0xA3 || (vk == 0x11 && extended))
                return Get("RControl");
            if (vk == 0xA4 || (vk == 0x12 && !extended))
                return Get("LAlt");
            if (vk == 0xA5 || (vk == 0x12 && extended))
                return Get("RAlt");

            KeyDef def;
            if (byVk.TryGetValue((int)vk, out def))
                return def;
            return null;
        }
    }
}
