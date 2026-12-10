using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace kBot
{
    /// <summary>Sends mouse / keyboard input through SendInput.</summary>
    public static class InputSender
    {
        public static void MoveTo(int x, int y)
        {
            Native.SetCursorPos(x, y);
        }

        public static void MouseDown(string button)
        {
            uint flags;
            Native.MouseClickFlags(button, true, out flags);
            Native.mouse_event(flags, 0, 0, 0, UIntPtr.Zero);
        }

        public static void MouseUp(string button)
        {
            uint flags;
            Native.MouseClickFlags(button, false, out flags);
            Native.mouse_event(flags, 0, 0, 0, UIntPtr.Zero);
        }

        public static void Wheel(int delta)
        {
            Native.mouse_event(Native.MOUSEEVENTF_WHEEL, 0, 0, unchecked((uint)delta), UIntPtr.Zero);
        }

        public static void KeyDown(KeyDef d)
        {
            if (d != null)
                SendKey(d.Vk, d.Scan, false, d.Extended);
        }

        public static void KeyUp(KeyDef d)
        {
            if (d != null)
                SendKey(d.Vk, d.Scan, true, d.Extended);
        }

        public static void KeyPress(KeyDef d)
        {
            KeyDown(d);
            KeyUp(d);
        }

        public static void KeyPressByName(string name)
        {
            KeyPress(KeyMap.Get(name));
        }

        public static void KeyDownByName(string name)
        {
            KeyDown(KeyMap.Get(name));
        }

        public static void KeyUpByName(string name)
        {
            KeyUp(KeyMap.Get(name));
        }

        private static void SendKey(int vk, int scan, bool up, bool extended)
        {
            Native.INPUT input = new Native.INPUT();
            input.type = Native.INPUT_KEYBOARD;
            input.u.ki.wVk = (ushort)vk;
            input.u.ki.wScan = (ushort)scan;
            uint flags = 0;
            if (extended)
                flags |= Native.KEYEVENTF_EXTENDEDKEY;
            if (up)
                flags |= Native.KEYEVENTF_KEYUP;
            input.u.ki.dwFlags = flags;
            Native.SendInput(1, new Native.INPUT[] { input }, Marshal.SizeOf(typeof(Native.INPUT)));
        }

        /// <summary>Types a literal text (layout-aware, with modifiers for shifted characters).</summary>
        public static void TypeText(string text)
        {
            if (text == null)
                return;
            foreach (char ch in text)
            {
                if (ch == '\n')
                {
                    KeyPressByName("Enter");
                    continue;
                }
                if (ch == '\r')
                    continue;
                if (ch == '\t')
                {
                    KeyPressByName("Tab");
                    continue;
                }
                short vks = Native.VkKeyScan(ch);
                if (vks == -1)
                    continue;
                int vk = vks & 0xFF;
                int state = (vks >> 8) & 0xFF;
                bool shift = (state & 1) != 0;
                bool ctrl = (state & 2) != 0;
                bool alt = (state & 4) != 0;
                int scan = (int)Native.MapVirtualKey((uint)vk, Native.MAPVK_VK_TO_VSC);

                if (shift) SendKey(0xA0, 0x2A, false, false);
                if (ctrl) SendKey(0xA2, 0x1D, false, false);
                if (alt) SendKey(0xA4, 0x38, false, false);

                SendKey(vk, scan, false, false);
                SendKey(vk, scan, true, false);

                if (alt) SendKey(0xA4, 0x38, true, false);
                if (ctrl) SendKey(0xA2, 0x1D, true, false);
                if (shift) SendKey(0xA0, 0x2A, true, false);
            }
        }
    }
}
