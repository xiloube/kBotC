using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace kBot
{
    /// <summary>
    /// Fast template matching (pure managed pixel comparison with tolerance and
    /// a confidence threshold) plus the encoding of template images inside a
    /// macro step's key field.
    /// </summary>
    public static class ImageSearch
    {
        /// <summary>
        /// Searches haystack for needle. threshold is a confidence percentage
        /// (0-100): the fraction of template pixels that must match within the
        /// colour tolerance, which rises with the threshold.
        /// </summary>
        public static bool Find(Bitmap haystack, Bitmap needle, int threshold, out int foundX, out int foundY)
        {
            foundX = 0;
            foundY = 0;
            if (haystack == null || needle == null)
                return false;
            int hw = haystack.Width;
            int hh = haystack.Height;
            int nw = needle.Width;
            int nh = needle.Height;
            if (nw < 1 || nh < 1 || nw > hw || nh > hh)
                return false;
            if (threshold < 0) threshold = 0;
            if (threshold > 100) threshold = 100;

            int[] hay = ToArgb(haystack);
            int[] pat = ToArgb(needle);

            // Collect the opaque template pixels.
            int total = 0;
            for (int i = 0; i < pat.Length; i++)
                if (((pat[i] >> 24) & 0xFF) >= 128)
                    total++;
            if (total == 0)
                return false;
            int[] tx = new int[total];
            int[] ty = new int[total];
            int[] tc = new int[total];
            int k = 0;
            for (int yy = 0; yy < nh; yy++)
            {
                for (int xx = 0; xx < nw; xx++)
                {
                    int c = pat[yy * nw + xx];
                    if (((c >> 24) & 0xFF) < 128)
                        continue;
                    tx[k] = xx;
                    ty[k] = yy;
                    tc[k] = c;
                    k++;
                }
            }

            int tol = 8 + (int)(threshold * 0.32);          // per channel
            int required = (int)Math.Ceiling(total * threshold / 100.0);
            int allowedMiss = total - required;

            // A few spread-out anchor pixels reject most positions immediately.
            int anchors = Math.Min(12, total);
            int[] anchor = new int[anchors];
            for (int a = 0; a < anchors; a++)
                anchor[a] = (int)((long)a * total / Math.Max(1, anchors));

            int maxX = hw - nw;
            int maxY = hh - nh;
            for (int y = 0; y <= maxY; y++)
            {
                int rowBase = y * hw;
                for (int x = 0; x <= maxX; x++)
                {
                    bool ok = true;
                    for (int a = 0; a < anchors; a++)
                    {
                        int si = anchor[a];
                        if (!Close(hay[rowBase + ty[si] * hw + x + tx[si]], tc[si], tol))
                        {
                            ok = false;
                            break;
                        }
                    }
                    if (!ok)
                        continue;

                    int miss = 0;
                    for (int s = 0; s < total; s++)
                    {
                        if (!Close(hay[(y + ty[s]) * hw + x + tx[s]], tc[s], tol))
                        {
                            miss++;
                            if (miss > allowedMiss)
                                break;
                        }
                    }
                    if (miss <= allowedMiss)
                    {
                        foundX = x;
                        foundY = y;
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool Close(int a, int b, int tol)
        {
            int dr = ((a >> 16) & 0xFF) - ((b >> 16) & 0xFF);
            int dg = ((a >> 8) & 0xFF) - ((b >> 8) & 0xFF);
            int db = (a & 0xFF) - (b & 0xFF);
            if (dr < 0) dr = -dr;
            if (dg < 0) dg = -dg;
            if (db < 0) db = -db;
            return dr <= tol && dg <= tol && db <= tol;
        }

        /// <summary>Copies a bitmap into a 32bpp ARGB int array (row-major).</summary>
        public static int[] ToArgb(Bitmap bmp)
        {
            int w = bmp.Width;
            int h = bmp.Height;
            int[] result = new int[w * h];
            using (Bitmap copy = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(copy))
                    g.DrawImageUnscaled(bmp, 0, 0);
                BitmapData data = copy.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    for (int y = 0; y < h; y++)
                        Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), result, y * w, w);
                }
                finally
                {
                    copy.UnlockBits(data);
                }
            }
            return result;
        }
    }

    /// <summary>
    /// Encodes a template bitmap into a step key string:
    /// img:&lt;threshold&gt;:&lt;width&gt;x&lt;height&gt;:&lt;base64 png&gt;
    /// </summary>
    public static class ImageStep
    {
        public const string Prefix = "img:";

        public static string Encode(Bitmap bmp, int threshold)
        {
            if (bmp == null)
                return "";
            if (threshold < 0) threshold = 0;
            if (threshold > 100) threshold = 100;
            using (MemoryStream ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                string b64 = Convert.ToBase64String(ms.ToArray());
                return Prefix + threshold + ":" + bmp.Width + "x" + bmp.Height + ":" + b64;
            }
        }

        public static bool TryDecode(string key, out Bitmap bmp, out int threshold)
        {
            bmp = null;
            threshold = 90;
            if (key == null || !key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
                return false;
            int c1 = key.IndexOf(':', Prefix.Length);
            if (c1 < 0)
                return false;
            int c2 = key.IndexOf(':', c1 + 1);
            if (c2 < 0)
                return false;
            int thr;
            if (!int.TryParse(key.Substring(Prefix.Length, c1 - Prefix.Length), out thr))
                return false;
            threshold = Math.Max(0, Math.Min(100, thr));
            try
            {
                byte[] bytes = Convert.FromBase64String(key.Substring(c2 + 1));
                using (MemoryStream ms = new MemoryStream(bytes))
                    bmp = new Bitmap(ms);
                return true;
            }
            catch
            {
                bmp = null;
                return false;
            }
        }

        /// <summary>Short description for the step list (does not decode the PNG).</summary>
        public static string Describe(string key)
        {
            if (key == null || !key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
                return "";
            int c1 = key.IndexOf(':', Prefix.Length);
            if (c1 < 0)
                return "";
            int c2 = key.IndexOf(':', c1 + 1);
            if (c2 < 0)
                return "";
            string size = key.Substring(c1 + 1, c2 - c1 - 1);
            string thr = key.Substring(Prefix.Length, c1 - Prefix.Length);
            return "[image " + size + " @ " + thr + "%]";
        }

        public static int ThresholdOf(string key)
        {
            if (key == null || !key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
                return 90;
            int c1 = key.IndexOf(':', Prefix.Length);
            if (c1 < 0)
                return 90;
            int thr;
            return int.TryParse(key.Substring(Prefix.Length, c1 - Prefix.Length), out thr) ? Math.Max(0, Math.Min(100, thr)) : 90;
        }
    }
}
