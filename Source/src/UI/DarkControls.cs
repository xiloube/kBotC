using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace kBot
{
    /// <summary>Dark themed combo box.</summary>
    public class DarkComboBox : ComboBox
    {
        public DarkComboBox()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            FlatStyle = FlatStyle.Flat;
            BackColor = Theme.Field;
            ForeColor = Theme.Text;
            DropDownStyle = ComboBoxStyle.DropDownList;
            ItemHeight = Theme.S(18);
            Font = Theme.Ui(9f);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0)
                return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            Color back = selected ? Theme.RedDark : Theme.Field;
            Color fore = selected ? Theme.White : Theme.Text;
            using (SolidBrush b = new SolidBrush(back))
                e.Graphics.FillRectangle(b, e.Bounds);
            string txt = Items[e.Index] == null ? "" : Items[e.Index].ToString();
            TextRenderer.DrawText(e.Graphics, txt, e.Font, e.Bounds, fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if ((e.State & DrawItemState.ComboBoxEdit) == 0)
                e.DrawFocusRectangle();
        }
    }

    /// <summary>Owner-drawn dark list box.</summary>
    public class DarkListBox : ListBox
    {
        public DarkListBox()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.FixedSingle;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            IntegralHeight = false;
            ItemHeight = Theme.S(17);
            Font = Theme.Ui(9f);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0)
            {
                using (SolidBrush b0 = new SolidBrush(Theme.Bg))
                    e.Graphics.FillRectangle(b0, e.Bounds);
                return;
            }
            bool selected = (e.State & DrawItemState.Selected) != 0;
            Color back = selected ? Theme.RedDark : Theme.Bg;
            Color fore = selected ? Theme.White : Theme.Text;
            using (SolidBrush b = new SolidBrush(back))
                e.Graphics.FillRectangle(b, e.Bounds);
            DrawItemText(e.Graphics, e.Bounds, e.Index, fore, back);
        }

        protected virtual void DrawItemText(Graphics g, Rectangle bounds, int index, Color fore, Color back)
        {
            string txt = Items[index] == null ? "" : Items[index].ToString();
            TextRenderer.DrawText(g, txt, Font, bounds, fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>The macro step list (# | delay | type | details) drawn as columns.</summary>
    public class StepListBox : DarkListBox
    {
        // Live pause counter for the running wait step (1-based index, -1 = none).
        public int PauseStepIndex = -1;
        public long PauseElapsed;
        public long PauseTotal;

        private static Bitmap mascot;
        private static bool mascotTried;

        private static Bitmap mascotScaled;
        private static int mascotScaledSize;

        public StepListBox()
        {
            ItemHeight = Theme.S(18);
            Font = Theme.Mono(9f);
        }

        /// <summary>
        /// The native list box paints its own background and rows, so the
        /// mascot watermark is drawn on top right after WM_PAINT finishes.
        /// </summary>
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x000F) // WM_PAINT
                PaintMascot();
        }

        private void PaintMascot()
        {
            Bitmap m = Mascot();
            if (m == null)
                return;
            Rectangle r = ClientRectangle;
            int size = (int)(Math.Min(r.Width, r.Height) * 0.85);
            if (size > Theme.S(170))
                size = Theme.S(170);
            if (size < Theme.S(24))
                return;

            if (mascotScaled == null || mascotScaledSize != size)
            {
                if (mascotScaled != null)
                    mascotScaled.Dispose();
                mascotScaled = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                using (Graphics sg = Graphics.FromImage(mascotScaled))
                {
                    sg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    sg.DrawImage(m, new Rectangle(0, 0, size, size));
                }
                mascotScaledSize = size;
            }

            using (Graphics g = Graphics.FromHwnd(Handle))
                g.DrawImage(mascotScaled,
                    new Rectangle(r.Right - size - Theme.S(8), r.Bottom - size - Theme.S(8), size, size));
        }

        /// <summary>
        /// Loads kbotlogo.png once, keys its black background out (flood fill
        /// from the edges so interior blacks like the visor stay) and fades it.
        /// </summary>
        private static Bitmap Mascot()
        {
            if (mascotTried)
                return mascot;
            mascotTried = true;
            string path = Theme.FindAsset("kbotlogo.png");
            if (path == null)
                return null;
            try
            {
                using (Bitmap src = new Bitmap(path))
                using (Bitmap scaled = new Bitmap(320, 320, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(scaled))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(src, new Rectangle(0, 0, 320, 320));
                    }
                    mascot = KeyOutBlack(scaled, 55);
                }
            }
            catch
            {
                mascot = null;
            }
            return mascot;
        }

        private static Bitmap KeyOutBlack(Bitmap src, int alpha)
        {
            int w = src.Width;
            int h = src.Height;
            Bitmap result = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            BitmapData sd = src.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            BitmapData rd = result.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                int stride = sd.Stride;
                byte[] data = new byte[Math.Abs(stride) * h];
                Marshal.Copy(sd.Scan0, data, 0, data.Length);

                bool[] outside = new bool[w * h];
                Queue<int> q = new Queue<int>();
                for (int x = 0; x < w; x++)
                {
                    SeedBackground(data, stride, outside, q, x, 0, w, h);
                    SeedBackground(data, stride, outside, q, x, h - 1, w, h);
                }
                for (int y = 0; y < h; y++)
                {
                    SeedBackground(data, stride, outside, q, 0, y, w, h);
                    SeedBackground(data, stride, outside, q, w - 1, y, w, h);
                }
                while (q.Count > 0)
                {
                    int idx = q.Dequeue();
                    int px = idx % w;
                    int py = idx / w;
                    SeedBackground(data, stride, outside, q, px - 1, py, w, h);
                    SeedBackground(data, stride, outside, q, px + 1, py, w, h);
                    SeedBackground(data, stride, outside, q, px, py - 1, w, h);
                    SeedBackground(data, stride, outside, q, px, py + 1, w, h);
                }

                byte[] outData = new byte[data.Length];
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        int o = y * stride + x * 4;
                        int i = y * w + x;
                        outData[o] = data[o];
                        outData[o + 1] = data[o + 1];
                        outData[o + 2] = data[o + 2];
                        outData[o + 3] = outside[i] ? (byte)0 : (byte)alpha;
                    }
                }
                Marshal.Copy(outData, 0, rd.Scan0, outData.Length);
            }
            finally
            {
                src.UnlockBits(sd);
                result.UnlockBits(rd);
            }
            return result;
        }

        private static void SeedBackground(byte[] data, int stride, bool[] outside, Queue<int> q, int x, int y, int w, int h)
        {
            if (x < 0 || y < 0 || x >= w || y >= h)
                return;
            int i = y * w + x;
            if (outside[i])
                return;
            int o = y * stride + x * 4;
            int b = data[o];
            int g = data[o + 1];
            int r = data[o + 2];
            if (r + g + b > 45)   // not background-dark
                return;
            outside[i] = true;
            q.Enqueue(i);
        }

        protected override void DrawItemText(Graphics g, Rectangle bounds, int index, Color fore, Color back)
        {
            Step s = Items[index] as Step;
            if (s == null)
                return;
            int x0 = bounds.X + Theme.S(4);
            int y = bounds.Y;
            int h = bounds.Height;

            TextRenderer.DrawText(g, (index + 1).ToString(), Font,
                new Rectangle(x0, y, Theme.S(36), h), fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            TextRenderer.DrawText(g, StepUtil.DelayDisplay(s.Delay) + " ms", Font,
                new Rectangle(x0 + Theme.S(40), y, Theme.S(70), h), fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            TextRenderer.DrawText(g, StepUtil.TypeLabel(s.Type), Font,
                new Rectangle(x0 + Theme.S(112), y, Theme.S(98), h), fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            int detailsX = x0 + Theme.S(212);
            int detailsW = Math.Max(10, bounds.Right - detailsX - Theme.S(4));
            string details = StepUtil.DetailsText(s);
            if (index + 1 == PauseStepIndex)
                details = "Pause ( " + PauseElapsed + " / " + PauseTotal + " )";
            TextRenderer.DrawText(g, details, Font,
                new Rectangle(detailsX, y, detailsW, h), fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}
