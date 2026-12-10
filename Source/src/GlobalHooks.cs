using System;
using System.Runtime.InteropServices;

namespace kBot
{
    /// <summary>
    /// Low-level mouse / keyboard hooks used while recording, picking pixels or
    /// capturing a click position. Events are raised on the thread that created
    /// the instance (the UI thread).
    /// </summary>
    public class GlobalHooks : IDisposable
    {
        private Native.HookProc mouseProc;
        private Native.HookProc keyProc;
        private IntPtr hMouse = IntPtr.Zero;
        private IntPtr hKey = IntPtr.Zero;

        public event Action<string, int, int> MouseDown;
        public event Action<string, int, int> MouseUp;
        public event Action<int, int, int> MouseWheel; // delta, x, y
        public event Action<KeyDef, bool> KeyChanged;

        public bool Running
        {
            get { return hMouse != IntPtr.Zero || hKey != IntPtr.Zero; }
        }

        public void Start()
        {
            if (Running)
                return;
            mouseProc = MouseCallback;
            keyProc = KeyCallback;
            hMouse = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, mouseProc, IntPtr.Zero, 0);
            hKey = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, keyProc, IntPtr.Zero, 0);
        }

        public void Stop()
        {
            if (hMouse != IntPtr.Zero)
            {
                Native.UnhookWindowsHookEx(hMouse);
                hMouse = IntPtr.Zero;
            }
            if (hKey != IntPtr.Zero)
            {
                Native.UnhookWindowsHookEx(hKey);
                hKey = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            Stop();
        }

        private IntPtr MouseCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                Native.MSLLHOOKSTRUCT data = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                int msg = wParam.ToInt32();
                int x = data.pt.X;
                int y = data.pt.Y;
                switch (msg)
                {
                    case Native.WM_LBUTTONDOWN:
                        if (MouseDown != null) MouseDown("left", x, y);
                        break;
                    case Native.WM_LBUTTONUP:
                        if (MouseUp != null) MouseUp("left", x, y);
                        break;
                    case Native.WM_RBUTTONDOWN:
                        if (MouseDown != null) MouseDown("right", x, y);
                        break;
                    case Native.WM_RBUTTONUP:
                        if (MouseUp != null) MouseUp("right", x, y);
                        break;
                    case Native.WM_MBUTTONDOWN:
                        if (MouseDown != null) MouseDown("middle", x, y);
                        break;
                    case Native.WM_MBUTTONUP:
                        if (MouseUp != null) MouseUp("middle", x, y);
                        break;
                    case Native.WM_MOUSEWHEEL:
                        {
                            int delta = (short)((data.mouseData >> 16) & 0xFFFF);
                            if (MouseWheel != null) MouseWheel(delta > 0 ? 120 : -120, x, y);
                            break;
                        }
                }
            }
            return Native.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
        }

        private IntPtr KeyCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && KeyChanged != null)
            {
                int msg = wParam.ToInt32();
                bool down = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
                bool up = msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP;
                if (down || up)
                {
                    Native.KBDLLHOOKSTRUCT data = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                    KeyDef def = KeyMap.Resolve(data.vkCode, data.scanCode, data.flags);
                    if (def != null)
                        KeyChanged(def, down);
                }
            }
            return Native.CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
        }
    }
}
