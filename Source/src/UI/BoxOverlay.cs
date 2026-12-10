using System;
using System.Drawing;
using System.Windows.Forms;

namespace kBot
{
    /// <summary>
    /// Full-screen rubber-band selector for the Set Box feature.
    /// Drag a rectangle, or click / press SPACE at two opposite corners.
    /// Returns the rectangle in screen coordinates.
    /// </summary>
    public class BoxOverlay : Form
    {
        public Rectangle Box;
        public bool HasResult;

        /// <summary>When true, the selected region is also captured into Captured.</summary>
        public bool CaptureImage;
        public Bitmap Captured;

        private bool started;
        private Point first;
        private Point current;
        private bool dragging;
        private Point dragStart;
        private string hint = "Drag a box, or click / press SPACE at two opposite corners  -  Esc cancels";
        private readonly Timer escTimer = new Timer();
        private Bitmap background;

        public BoxOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = SystemInformation.VirtualScreen;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = Theme.Bg;
            Cursor = Cursors.Cross;
            DoubleBuffered = true;
            KeyPreview = true;
            Font = Theme.Ui(9f);
            Text = "Box select";

            // Esc cancels even when another window holds the focus (same as the AHK timer).
            escTimer.Interval = 100;
            escTimer.Tick += delegate
            {
                if ((Native.GetAsyncKeyState(0x1B) & 0x8000) != 0)
                    Cancel();
            };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // Snapshot the screen once and show it dimmed: the overlay stays a
            // normal opaque window, so every click is captured instead of
            // interacting with the screen below.
            try
            {
                background = ScreenSearch.Capture(SystemInformation.VirtualScreen);
                using (Graphics g = Graphics.FromImage(background))
                using (SolidBrush dim = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
                    g.FillRectangle(dim, 0, 0, background.Width, background.Height);
            }
            catch
            {
                background = null;
            }
            if (CaptureImage)
                hint = "Drag a box around the image to capture  -  Esc cancels";
            Activate();
            Focus();
            escTimer.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            escTimer.Stop();
            escTimer.Dispose();
            if (background != null)
            {
                background.Dispose();
                background = null;
            }
            base.OnFormClosed(e);
        }

        protected override void WndProc(ref Message m)
        {
            // A colour-keyed layered window is normally click-through over its
            // transparent pixels. Force HTCLIENT so the selection actually
            // receives the mouse instead of interacting with the screen below.
            const int WM_NCHITTEST = 0x0084;
            if (m.Msg == WM_NCHITTEST)
            {
                m.Result = (IntPtr)1; // HTCLIENT
                return;
            }
            base.WndProc(ref m);
        }

        private Rectangle CurrentRect()
        {
            Point a;
            Point b;
            if (dragging)
            {
                a = dragStart;
                b = current;
            }
            else if (started)
            {
                a = first;
                b = current;
            }
            else
            {
                return Rectangle.Empty;
            }
            int x1 = Math.Min(a.X, b.X);
            int y1 = Math.Min(a.Y, b.Y);
            int x2 = Math.Max(a.X, b.X);
            int y2 = Math.Max(a.Y, b.Y);
            return new Rectangle(x1, y1, x2 - x1, y2 - y1);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;

            if (background != null)
                g.DrawImageUnscaled(background, 0, 0);
            else
                g.Clear(Theme.Bg);

            Size sz = TextRenderer.MeasureText(hint, Font);
            Rectangle hintRect = new Rectangle((ClientSize.Width - sz.Width) / 2 - 10, Theme.S(20), sz.Width + 20, sz.Height + 12);
            using (SolidBrush b = new SolidBrush(Theme.Bg))
                g.FillRectangle(b, hintRect);
            using (Pen p = new Pen(Theme.Red))
                g.DrawRectangle(p, hintRect);
            TextRenderer.DrawText(g, hint, Font, hintRect, Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            Rectangle r = CurrentRect();
            if (r.Width > 0 && r.Height > 0)
            {
                using (Pen pen = new Pen(Theme.Red, Math.Max(2, Theme.S(2))))
                    g.DrawRectangle(pen, r);
                string dim = r.Width + " x " + r.Height + " px";
                Rectangle dimRect = new Rectangle(r.X, Math.Max(2, r.Y - Theme.S(22)), Math.Max(Theme.S(80), dim.Length * Theme.S(8)), Theme.S(18));
                using (SolidBrush b = new SolidBrush(Theme.Bg))
                    g.FillRectangle(b, dimRect);
                TextRenderer.DrawText(g, dim, Font, dimRect, Theme.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                dragging = true;
                dragStart = e.Location;
                current = e.Location;
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            current = e.Location;
            if (dragging || started)
                Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!dragging)
                return;
            dragging = false;
            Point up = e.Location;
            if (Math.Abs(up.X - dragStart.X) > 4 || Math.Abs(up.Y - dragStart.Y) > 4)
                Complete(dragStart, up);
            else
                CornerClick(up);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                Cancel();
                return;
            }
            if (e.KeyCode == Keys.Space)
            {
                CornerClick(PointToClient(Cursor.Position));
                e.Handled = true;
            }
        }

        private void CornerClick(Point p)
        {
            if (!started)
            {
                started = true;
                first = p;
                current = p;
                hint = "First corner set - click / SPACE the opposite corner  (Esc cancels)";
                Invalidate();
                return;
            }
            Complete(first, p);
        }

        private void Complete(Point a, Point b)
        {
            int x1 = Math.Min(a.X, b.X);
            int y1 = Math.Min(a.Y, b.Y);
            int x2 = Math.Max(a.X, b.X);
            int y2 = Math.Max(a.Y, b.Y);
            if (x2 - x1 < 2 || y2 - y1 < 2)
            {
                started = false;
                hint = "Box too small - start again (Esc cancels)";
                Invalidate();
                return;
            }
            Box = new Rectangle(x1 + Bounds.X, y1 + Bounds.Y, x2 - x1, y2 - y1);
            if (CaptureImage)
            {
                // Hide the overlay first so the red selection rectangle and the
                // hint text are not part of the captured template.
                Hide();
                Application.DoEvents();
                System.Threading.Thread.Sleep(60);
                try
                {
                    Captured = ScreenSearch.Capture(Box);
                }
                catch
                {
                    Captured = null;
                }
            }
            HasResult = true;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void Cancel()
        {
            HasResult = false;
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }
}
