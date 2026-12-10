using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace kBot
{
    /// <summary>
    /// Click-through full-screen overlay that draws a rainbow-cycling dot at
    /// the mouse cursor with a short rainbow tail behind it. Useful when the
    /// real cursor is invisible - remote desktop, recordings, games.
    /// </summary>
    public class CursorTrailOverlay : Form
    {
        /// <summary>The overlay currently on screen, if any (used to keep it out of captures).</summary>
        public static CursorTrailOverlay Active;

        private const int TickMs = 4;             // sample at ~250 Hz
        private const int PaintEveryTicks = 2;    // repaint at ~125 Hz
        private const int TrailLifeMs = 365;
        private const int MaxTrail = 400;
        private const int MaxDrawnSegments = 80;
        private const double HueStep = 1.6;       // degrees per repaint
        private const double TailHueSpan = 120.0; // rainbow spread across the tail
        private const int HueEveryPaints = 4;     // colour cycle at ~36 Hz

        private sealed class TrailPoint
        {
            public Point Pos;
            public int Time;
            public TrailPoint(Point p, int t) { Pos = p; Time = t; }
        }

        private readonly Color transparentKey = Color.Black;
        private readonly Timer timer;
        private readonly List<TrailPoint> trail = new List<TrailPoint>();
        private readonly int dotRadius;
        private double hue;
        private int tick;
        private int paintCount;
        private Point lastPoint;
        private Rectangle lastBounds = Rectangle.Empty;
        private bool hasLast;
        private bool periodActive;
        private static int suppressCount;

        public CursorTrailOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = SystemInformation.VirtualScreen;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = transparentKey;
            TransparencyKey = transparentKey;
            DoubleBuffered = true;
            Text = "kBot cursor trail";

            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);

            dotRadius = Math.Max(3, Theme.S(5));
            lastPoint = Cursor.Position;

            timer = new Timer();
            timer.Interval = TickMs;
            timer.Tick += delegate { Tick(); };
            timer.Start();

            Active = this;
        }

        // ---------------------------------------------------------------
        //  Window behaviour
        // ---------------------------------------------------------------
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000020; // WS_EX_TRANSPARENT  (click-through)
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW   (no alt-tab)
                cp.ExStyle |= 0x00080000; // WS_EX_LAYERED
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // 1 ms scheduler resolution so the ~144 Hz timer is accurate.
            if (!periodActive)
            {
                Native.timeBeginPeriod(1);
                periodActive = true;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            timer.Dispose();
            if (periodActive)
            {
                Native.timeEndPeriod(1);
                periodActive = false;
            }
            if (Active == this)
                Active = null;
            base.OnFormClosed(e);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (timer != null)
                timer.Enabled = Visible;
        }

        // ---------------------------------------------------------------
        //  Capture suppression (used while kBot reads the screen)
        // ---------------------------------------------------------------
        public static void Suppress()
        {
            suppressCount++;
            SetShown(false);
        }

        public static void Unsuppress()
        {
            if (suppressCount > 0)
                suppressCount--;
            if (suppressCount == 0)
                SetShown(true);
        }

        private static void SetShown(bool shown)
        {
            CursorTrailOverlay o = Active;
            if (o == null || o.IsDisposed)
                return;
            try
            {
                o.Invoke((MethodInvoker)delegate
                {
                    if (o.IsDisposed)
                        return;
                    if (shown)
                        o.Show();
                    else
                        o.Hide();
                });
            }
            catch
            {
                // ignore - the overlay is cosmetic
            }
        }

        // ---------------------------------------------------------------
        //  Animation
        // ---------------------------------------------------------------
        private void Tick()
        {
            tick++;

            // Sample the cursor at ~1000 Hz so fast movements are captured
            // densely, but only repaint at ~143 Hz - painting is the expensive
            // part and this already exceeds any display refresh rate.
            Point pos = Cursor.Position;
            Point local = new Point(pos.X - Bounds.X, pos.Y - Bounds.Y);
            bool moved = trail.Count == 0 || local != lastPoint;
            if (moved)
            {
                int nowTick = Environment.TickCount;
                TrailPoint head = trail.Count > 0 ? trail[trail.Count - 1] : null;
                int dx = head == null ? 99 : local.X - head.Pos.X;
                int dy = head == null ? 99 : local.Y - head.Pos.Y;
                if (head != null && dx * dx + dy * dy < 4)
                {
                    // Less than 2 px from the last sample: keep the head glued
                    // to the cursor instead of piling up near-identical points.
                    head.Pos = local;
                    head.Time = nowTick;
                }
                else
                {
                    trail.Add(new TrailPoint(local, nowTick));
                }
                lastPoint = local;
            }

            // Old tail points fade away, but the head (the dot at the cursor)
            // always stays so the cursor remains visible even when idle.
            int nowMs = Environment.TickCount;
            int before = trail.Count;
            while (trail.Count > 1 && nowMs - trail[0].Time > TrailLifeMs)
                trail.RemoveAt(0);
            while (trail.Count > MaxTrail)
                trail.RemoveAt(0);
            bool expired = trail.Count != before;

            bool paintDue = tick % PaintEveryTicks == 0;
            if (!paintDue)
                return;
            paintCount++;
            bool hueChanged = paintCount % HueEveryPaints == 0;
            if (hueChanged)
                hue = (hue + HueStep) % 360.0;

            // Nothing moved, nothing expired and the colour did not change:
            // the frame would be identical, so skip the repaint entirely.
            if (!moved && !hueChanged && !expired)
                return;

            Rectangle now = ContentBounds();
            Rectangle dirty = now;
            if (hasLast)
                dirty = Rectangle.Union(dirty, lastBounds);
            dirty.Inflate(Theme.S(6), Theme.S(6));
            lastBounds = now;
            hasLast = true;
            if (dirty.Width > 0 && dirty.Height > 0)
                Invalidate(dirty);
        }

        private Rectangle ContentBounds()
        {
            if (trail.Count == 0)
                return Rectangle.Empty;
            int minX = int.MaxValue, minY = int.MaxValue;
            int maxX = int.MinValue, maxY = int.MinValue;
            foreach (TrailPoint p in trail)
            {
                if (p.Pos.X < minX) minX = p.Pos.X;
                if (p.Pos.Y < minY) minY = p.Pos.Y;
                if (p.Pos.X > maxX) maxX = p.Pos.X;
                if (p.Pos.Y > maxY) maxY = p.Pos.Y;
            }
            int pad = dotRadius + Theme.S(6);
            return new Rectangle(minX - pad, minY - pad,
                maxX - minX + pad * 2, maxY - minY + pad * 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int n = trail.Count;
            if (n == 0)
                return;

            // Tail: oldest first, newest last. Thin and faint at the back,
            // thicker and brighter towards the dot; hue shifts along the tail.
            // It is stroked as a few continuous bands (one connected path per
            // band) instead of per-segment pens - individual round caps at every
            // vertex were what made the tail look beaded.
            int step = Math.Max(1, n / MaxDrawnSegments);
            Point[] pts = new Point[((n - 1) / step) + 2];
            int count = 0;
            for (int i = 0; i < n; i += step)
                pts[count++] = trail[i].Pos;
            if (count == 0 || pts[count - 1] != trail[n - 1].Pos)
                pts[count++] = trail[n - 1].Pos;

            const int bands = 24;
            for (int band = 0; band < bands && count > 1; band++)
            {
                int from = band * (count - 1) / bands;
                int to = (band + 1) * (count - 1) / bands;
                if (to <= from)
                    continue;
                double t = (double)(from + to) / 2.0 / (count - 1);   // 0 oldest .. ~1 newest
                int alpha = (int)Math.Round(30 + 180 * t);
                float width = (float)(1.0 + 3.5 * t);
                double h = hue - (1.0 - t) * TailHueSpan;

                // one extra point on each side so neighbouring bands overlap
                int start = Math.Max(0, from);
                int end = Math.Min(count - 1, to + 1);
                Point[] seg = new Point[end - start + 1];
                for (int k = start; k <= end; k++)
                    seg[k - start] = pts[k];

                using (GraphicsPath path = new GraphicsPath())
                {
                    path.AddLines(seg);
                    using (Pen pen = new Pen(Rainbow(h, alpha), width))
                    {
                        pen.StartCap = LineCap.Round;
                        pen.EndCap = LineCap.Round;
                        pen.LineJoin = LineJoin.Round;
                        g.DrawPath(pen, path);
                    }
                }
            }

            // Dot at the cursor, with a soft halo.
            Point head = trail[n - 1].Pos;
            int glowR = dotRadius + Theme.S(5);
            using (SolidBrush glow = new SolidBrush(Rainbow(hue, 55)))
                g.FillEllipse(glow, head.X - glowR, head.Y - glowR, glowR * 2, glowR * 2);
            using (SolidBrush dot = new SolidBrush(Rainbow(hue, 255)))
                g.FillEllipse(dot, head.X - dotRadius, head.Y - dotRadius, dotRadius * 2, dotRadius * 2);
            int coreR = Math.Max(2, Theme.S(2));
            using (SolidBrush core = new SolidBrush(Color.FromArgb(230, Color.White)))
                g.FillEllipse(core, head.X - coreR, head.Y - coreR, coreR * 2, coreR * 2);
        }

        /// <summary>Fully saturated rainbow colour for a hue (degrees) and alpha.</summary>
        private static Color Rainbow(double hueDeg, int alpha)
        {
            double h = hueDeg % 360.0;
            if (h < 0)
                h += 360.0;
            double c = 1.0;
            double x = 1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0);
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; }
            else if (h < 120) { r = x; g = c; }
            else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; }
            else if (h < 300) { r = x; b = c; }
            else { r = c; b = x; }
            if (alpha < 0) alpha = 0;
            if (alpha > 255) alpha = 255;
            return Color.FromArgb(alpha,
                (int)Math.Round(r * 255.0),
                (int)Math.Round(g * 255.0),
                (int)Math.Round(b * 255.0));
        }
    }
}
