using System;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace kBot
{
    /// <summary>
    /// 1280x720 host window: drag another app's window into it and the window
    /// is hooked inside, borderless and forced to exactly 1280x720 pixels.
    /// Closing the host releases it back to the desktop.
    /// </summary>
    public class WindowedInstanceForm : Form
    {
        public const int EmbedWidth = 1280;
        public const int EmbedHeight = 720;

        private const int GWL_STYLE = -16;
        private const int GWL_HWNDPARENT = -8;
        private const uint GA_ROOT = 2;
        private const int WS_CAPTION = 0x00C00000;
        private const int WS_THICKFRAME = 0x00040000;
        private const int WS_MINIMIZEBOX = 0x00020000;
        private const int WS_MAXIMIZEBOX = 0x00010000;
        private const int WS_SYSMENU = 0x00080000;
        private const int WS_POPUP = unchecked((int)0x80000000);
        private const int WS_VISIBLE = 0x10000000;
        private const int SW_HIDE = 0;
        private const int SW_SHOW = 5;
        private const int SW_RESTORE = 9;
        private const int VK_LBUTTON = 0x01;

        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;
        private const uint SWP_SHOWWINDOW = 0x0040;

        private readonly Label statusLabel;
        private readonly Button pickBtn;
        private readonly Button detachBtn;
        private readonly Timer watchTimer;
        private readonly int stripHeight;

        private IntPtr attached = IntPtr.Zero;
        private int originalStyle;
        private IntPtr originalOwner = IntPtr.Zero;
        private Rectangle originalRect;
        private bool picking;
        private bool leftWasDown;
        private bool hookHidden;
        private int pinMisses;
        private int pinFailures;
        private bool pinGaveUp;

        public WindowedInstanceForm()
        {
            Text = "kBot Windowed Instance";
            Theme.StyleForm(this);
            Theme.ApplyAppIcon(this);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = true;
            // Owned forms normally have no taskbar button - force one so the
            // box can be minimized and restored like a normal window.
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            DoubleBuffered = true;

            stripHeight = Theme.S(28);
            ClientSize = new Size(EmbedWidth, stripHeight + EmbedHeight);

            int btnHeight = stripHeight - Theme.S(4);

            statusLabel = Theme.MakeLabel("Drag an app window into this box (or use Pick window).");
            statusLabel.SetBounds(Theme.S(6), Theme.S(2), EmbedWidth - Theme.S(222), btnHeight);
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            statusLabel.AutoEllipsis = true;
            Controls.Add(statusLabel);

            pickBtn = Theme.MakeButton("Pick window", false);
            pickBtn.SetBounds(EmbedWidth - Theme.S(214), Theme.S(2), Theme.S(100), btnHeight);
            pickBtn.Font = Theme.Ui(8.5f);
            pickBtn.Click += delegate { TogglePick(); };
            Controls.Add(pickBtn);

            detachBtn = Theme.MakeButton("Detach", false);
            detachBtn.SetBounds(EmbedWidth - Theme.S(108), Theme.S(2), Theme.S(100), btnHeight);
            detachBtn.Font = Theme.Ui(8.5f);
            detachBtn.Enabled = false;
            detachBtn.Click += delegate { DetachWindow(); };
            Controls.Add(detachBtn);

            watchTimer = new Timer();
            watchTimer.Interval = 120;
            watchTimer.Tick += delegate { WatchTick(); };
            watchTimer.Start();
        }

        // ---------------------------------------------------------------
        //  Lifecycle
        // ---------------------------------------------------------------
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            watchTimer.Stop();
            DetachWindow();
            base.OnFormClosing(e);
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            PinToBox(true);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            SyncHookVisibility();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            SyncHookVisibility();
        }

        /// <summary>Hides the hooked window while the box is minimized or hidden.</summary>
        private void SyncHookVisibility()
        {
            if (attached == IntPtr.Zero || !Native.IsWindow(attached))
                return;
            bool shouldShow = Visible && WindowState != FormWindowState.Minimized;
            if (shouldShow == !hookHidden)
                return;
            if (shouldShow)
            {
                hookHidden = false;
                Native.ShowWindow(attached, SW_SHOW);
                PinToBox(true);
            }
            else
            {
                hookHidden = true;
                Native.ShowWindow(attached, SW_HIDE);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape && picking)
            {
                StopPick();
                e.Handled = true;
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!picking)
                return;
            if (e.Button == MouseButtons.Right)
            {
                StopPick();
                return;
            }
            if (e.Button != MouseButtons.Left)
                return;
            Point screen = PointToScreen(e.Location);
            StopPick();
            AttachWindow(Native.WindowFromPoint(new Native.POINT(screen.X, screen.Y)));
        }

        // ---------------------------------------------------------------
        //  Picking / drag & drop
        // ---------------------------------------------------------------
        private void TogglePick()
        {
            if (picking)
            {
                StopPick();
                return;
            }
            if (attached != IntPtr.Zero)
                return;
            picking = true;
            pickBtn.Text = "Cancel pick";
            Cursor = Cursors.Cross;
            Capture = true;
            UpdateStatus();
        }

        private void StopPick()
        {
            picking = false;
            Capture = false;
            Cursor = Cursors.Default;
            pickBtn.Text = "Pick window";
            UpdateStatus();
        }

        private void WatchTick()
        {
            bool down = (Native.GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
            if (leftWasDown && !down && !picking && attached == IntPtr.Zero)
                TryAttachDroppedWindow();
            leftWasDown = down;

            if (attached == IntPtr.Zero)
                return;

            // The hosted app may have been closed behind our back.
            if (!Native.IsWindow(attached))
            {
                attached = IntPtr.Zero;
                UpdateStatus();
                return;
            }
            PinToBox(false);
        }

        private void TryAttachDroppedWindow()
        {
            Point p = Cursor.Position;
            Rectangle embedArea = RectangleToScreen(new Rectangle(0, stripHeight, EmbedWidth, EmbedHeight));
            if (!embedArea.Contains(p))
                return;
            AttachWindow(Native.WindowFromPoint(new Native.POINT(p.X, p.Y)));
        }

        // ---------------------------------------------------------------
        //  Hooking
        // ---------------------------------------------------------------
        // The hosted window intentionally stays a top-level window: Java/AWT
        // apps (RuneLite) spiral into a layout loop when re-parented with
        // SetParent, because AWT keeps adding the host offset to its child
        // canvas coordinates. Instead we strip its frame, make it *owned* by
        // this box (so it stays right above it and minimizes with it) and pin
        // it to the embed area.
        private void AttachWindow(IntPtr hwnd)
        {
            if (attached != IntPtr.Zero || hwnd == IntPtr.Zero)
                return;

            IntPtr root = Native.GetAncestor(hwnd, GA_ROOT);
            if (root != IntPtr.Zero)
                hwnd = root;
            if (hwnd == IntPtr.Zero || hwnd == Handle)
                return;

            uint pid;
            Native.GetWindowThreadProcessId(hwnd, out pid);
            if (pid == 0 || pid == (uint)Process.GetCurrentProcess().Id)
                return;

            string cls = ClassNameOf(hwnd);
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "DV2ControlHost")
                return;

            Native.RECT rect;
            Native.GetWindowRect(hwnd, out rect);
            originalStyle = Native.GetWindowLong(hwnd, GWL_STYLE);
            originalOwner = Native.SetWindowLongPtr(hwnd, GWL_HWNDPARENT, IntPtr.Zero);
            originalRect = new Rectangle(rect.Left, rect.Top,
                Math.Max(0, rect.Right - rect.Left), Math.Max(0, rect.Bottom - rect.Top));

            Native.ShowWindow(hwnd, SW_RESTORE);

            int style = originalStyle;
            style &= ~(WS_CAPTION | WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_SYSMENU | WS_POPUP);
            style |= WS_VISIBLE;
            Native.SetWindowLong(hwnd, GWL_STYLE, style);
            Native.SetWindowLongPtr(hwnd, GWL_HWNDPARENT, Handle);
            Native.SetWindowPos(hwnd, Native.HWND_NOTOPMOST, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_FRAMECHANGED);

            attached = hwnd;
            hookHidden = false;
            pinMisses = 0;
            pinFailures = 0;
            pinGaveUp = false;
            PinToBox(true);
            UpdateStatus();
        }

        private void DetachWindow()
        {
            if (attached == IntPtr.Zero)
                return;
            IntPtr hwnd = attached;
            attached = IntPtr.Zero;

            if (Native.IsWindow(hwnd))
            {
                Native.SetWindowLongPtr(hwnd, GWL_HWNDPARENT, originalOwner);
                Native.SetWindowLong(hwnd, GWL_STYLE, originalStyle);
                Native.SetWindowPos(hwnd, IntPtr.Zero, originalRect.X, originalRect.Y,
                    Math.Max(1, originalRect.Width), Math.Max(1, originalRect.Height),
                    SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED | SWP_SHOWWINDOW);
                Native.ShowWindow(hwnd, SW_SHOW);
            }

            UpdateStatus();
        }

        /// <summary>
        /// Keeps the hosted window exactly filling the embed area. The periodic
        /// path needs three consecutive misses before it moves the window, so a
        /// target that resizes itself once in a while can never start a resize war.
        /// If the target refuses the size (e.g. it has a larger minimum size) we
        /// stop trying instead of fighting it forever.
        /// </summary>
        private void PinToBox(bool force)
        {
            if (attached == IntPtr.Zero || !Native.IsWindow(attached))
                return;
            if (hookHidden || WindowState == FormWindowState.Minimized || !Visible)
                return;

            Point origin = PointToScreen(new Point(0, stripHeight));
            Native.RECT r;
            if (!Native.GetWindowRect(attached, out r))
                return;
            bool mismatch = r.Left != origin.X || r.Top != origin.Y ||
                r.Right - r.Left != EmbedWidth || r.Bottom - r.Top != EmbedHeight;
            if (!mismatch)
            {
                pinMisses = 0;
                pinFailures = 0;
                pinGaveUp = false;
                return;
            }
            if (!force)
            {
                if (pinGaveUp || ++pinMisses < 3)
                    return;
            }
            pinMisses = 0;

            Native.RECT before = r;
            Native.MoveWindow(attached, origin.X, origin.Y, EmbedWidth, EmbedHeight, true);
            if (!Native.GetWindowRect(attached, out r))
                return;
            if (r.Left == before.Left && r.Top == before.Top &&
                r.Right == before.Right && r.Bottom == before.Bottom)
            {
                if (++pinFailures >= 3)
                    pinGaveUp = true;
                return;
            }
            pinFailures = 0;
        }

        private void UpdateStatus()
        {
            bool has = attached != IntPtr.Zero;
            detachBtn.Enabled = has;
            pickBtn.Enabled = !has;

            if (!has)
            {
                Text = "kBot Windowed Instance";
                statusLabel.Text = picking
                    ? "Click the app window you want to hook..."
                    : "Drag an app window into this box (or use Pick window).";
                return;
            }

            string name = "app";
            try
            {
                uint pid;
                Native.GetWindowThreadProcessId(attached, out pid);
                using (Process p = Process.GetProcessById((int)pid))
                    name = p.ProcessName;
            }
            catch
            {
                // keep the fallback name
            }
            Text = "kBot Windowed Instance - " + name;
            statusLabel.Text = "Hooked: " + name + " - forced to 1280x720.";
        }

        private static string ClassNameOf(IntPtr hwnd)
        {
            StringBuilder sb = new StringBuilder(256);
            Native.GetClassName(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }
    }
}
