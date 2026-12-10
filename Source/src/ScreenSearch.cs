using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace kBot
{
    /// <summary>Screen colour lookup / region search.</summary>
    public static class ScreenSearch
    {
        public static Color GetPixelAt(int x, int y)
        {
            IntPtr dc = Native.GetDC(IntPtr.Zero);
            if (dc == IntPtr.Zero)
                return Color.Black;
            try
            {
                uint c = Native.GetPixel(dc, x, y);
                int r = (int)(c & 0xFF);
                int g = (int)((c >> 8) & 0xFF);
                int b = (int)((c >> 16) & 0xFF);
                return Color.FromArgb(r, g, b);
            }
            finally
            {
                Native.ReleaseDC(IntPtr.Zero, dc);
            }
        }

        public static string GetHexAt(int x, int y)
        {
            return Hex(GetPixelAt(x, y));
        }

        public static string Hex(Color c)
        {
            return c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        public static Bitmap Capture(Rectangle r)
        {
            if (r.Width < 1) r.Width = 1;
            if (r.Height < 1) r.Height = 1;
            Bitmap bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(r.X, r.Y, 0, 0, new Size(r.Width, r.Height), CopyPixelOperation.SourceCopy);
            }
            return bmp;
        }

        /// <summary>Finds the first occurrence of a colour (16-shade tolerance) inside the rectangle.</summary>
        public static bool FindColor(Rectangle r, string hex, int tolerance, out Point found)
        {
            found = Point.Empty;
            if (r.Width < 1 || r.Height < 1)
                return false;
            int target = StepUtil.HexToInt(hex);
            int tr = (target >> 16) & 0xFF;
            int tg = (target >> 8) & 0xFF;
            int tb = target & 0xFF;

            using (Bitmap bmp = Capture(r))
            {
                Rectangle rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
                BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    int stride = data.Stride;
                    int h = bmp.Height;
                    int w = bmp.Width;
                    byte[] row = new byte[Math.Abs(stride)];
                    for (int y = 0; y < h; y++)
                    {
                        IntPtr rowPtr = new IntPtr(data.Scan0.ToInt64() + (long)y * stride);
                        Marshal.Copy(rowPtr, row, 0, row.Length);
                        for (int x = 0; x < w; x++)
                        {
                            int b = row[x * 4];
                            int g = row[x * 4 + 1];
                            int rr = row[x * 4 + 2];
                            if (Math.Abs(rr - tr) <= tolerance && Math.Abs(g - tg) <= tolerance && Math.Abs(b - tb) <= tolerance)
                            {
                                found = new Point(r.X + x, r.Y + y);
                                return true;
                            }
                        }
                    }
                }
                finally
                {
                    bmp.UnlockBits(data);
                }
            }
            return false;
        }
    }
}
