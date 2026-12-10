using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace kBot
{
    /// <summary>Colours, fonts, DPI helpers and small factory methods for the dark theme.</summary>
    public static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(0x1A, 0x1A, 0x1A);
        public static readonly Color Panel = Color.FromArgb(0x26, 0x26, 0x26);
        public static readonly Color PanelDark = Color.FromArgb(0x1D, 0x1D, 0x1D);
        public static readonly Color Field = Color.FromArgb(0x2E, 0x2E, 0x2E);
        public static readonly Color Text = Color.FromArgb(0xD6, 0xD6, 0xD6);
        public static readonly Color Muted = Color.FromArgb(0x8C, 0x8C, 0x8C);
        public static readonly Color Red = Color.FromArgb(0xE5, 0x39, 0x35);
        public static readonly Color RedDark = Color.FromArgb(0x8E, 0x1F, 0x1D);
        public static readonly Color RedHover = Color.FromArgb(0xF04B47);
        public static readonly Color Green = Color.FromArgb(0x4C, 0xAF, 0x50);
        public static readonly Color GreenDark = Color.FromArgb(0x1E, 0x5A, 0x24);
        public static readonly Color White = Color.White;
        public static readonly Color Border = Color.FromArgb(0x3A, 0x3A, 0x3A);

        /// <summary>DPI scale factor (1.0 at 96 DPI), set once at startup.</summary>
        public static float ScaleFactor = 1f;

        public static int S(int v)
        {
            return (int)Math.Round(v * ScaleFactor);
        }

        // ---------------------------------------------------------------
        //  Fonts
        // ---------------------------------------------------------------
        public static Font Ui(float size)
        {
            return new Font("Segoe UI", size);
        }

        public static Font Ui(float size, FontStyle style)
        {
            return new Font("Segoe UI", size, style);
        }

        public static Font Mono(float size)
        {
            return new Font("Consolas", size);
        }

        public static Font Mono(float size, FontStyle style)
        {
            return new Font("Consolas", size, style);
        }

        public static Font CodeFont(float size)
        {
            return new Font("Cascadia Code", size);
        }

        // ---------------------------------------------------------------
        //  Controls
        // ---------------------------------------------------------------
        public static Button MakeButton(string text, bool accent)
        {
            Button b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.UseVisualStyleBackColor = false;
            b.Font = Ui(9f);
            b.ForeColor = accent ? White : Text;
            b.BackColor = accent ? Red : Panel;
            b.FlatAppearance.BorderColor = accent ? Red : Border;
            b.FlatAppearance.MouseOverBackColor = accent ? RedHover : Color.FromArgb(0x33, 0x33, 0x33);
            b.FlatAppearance.MouseDownBackColor = accent ? RedDark : PanelDark;
            b.Cursor = Cursors.Hand;
            return b;
        }

        public static TextBox MakeTextBox()
        {
            TextBox t = new TextBox();
            t.BackColor = Field;
            t.ForeColor = Text;
            t.BorderStyle = BorderStyle.FixedSingle;
            t.Font = Ui(9f);
            return t;
        }

        public static Label MakeLabel(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.ForeColor = Text;
            l.BackColor = Color.Transparent;
            l.Font = Ui(9f);
            l.AutoSize = false;
            return l;
        }

        public static void DarkTitleBar(Form f)
        {
            if (f != null && f.IsHandleCreated)
                Native.SetDarkTitleBar(f.Handle);
        }

        public static void StyleForm(Form f)
        {
            f.BackColor = Bg;
            f.ForeColor = Text;
            f.Font = Ui(9f);
        }

        public static void SetCue(TextBox box, string cue)
        {
            if (box == null || box.IsDisposed)
                return;
            Native.SetCueBanner(box.Handle, cue);
        }

        // ---------------------------------------------------------------
        //  Assets
        // ---------------------------------------------------------------
        private static Icon cachedAppIcon;

        public static string FindAsset(string name)
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                for (int i = 0; i < 4 && dir != null; i++)
                {
                    string p = Path.Combine(dir, name);
                    if (File.Exists(p))
                        return p;
                    DirectoryInfo parent = Directory.GetParent(dir);
                    dir = parent == null ? null : parent.FullName;
                }
            }
            catch
            {
                // ignore
            }
            return null;
        }

        public static Icon LoadAppIcon()
        {
            if (cachedAppIcon != null)
                return cachedAppIcon;
            string ico = FindAsset("kBot.ico");
            if (ico != null)
            {
                try
                {
                    cachedAppIcon = new Icon(ico);
                    return cachedAppIcon;
                }
                catch
                {
                    // ICO with PNG entries may not load on old frameworks; fall back to the PNG.
                }
            }
            string png = FindAsset("transparentkbotlogo.png");
            if (png != null)
            {
                try
                {
                    using (Bitmap bmp = new Bitmap(png))
                    {
                        IntPtr h = bmp.GetHicon();
                        cachedAppIcon = Icon.FromHandle(h);
                        return cachedAppIcon;
                    }
                }
                catch
                {
                    // ignore
                }
            }
            return null;
        }

        /// <summary>Gives a window the kBot icon (all secondary windows share the cached one).</summary>
        public static void ApplyAppIcon(Form f)
        {
            if (f == null)
                return;
            try
            {
                Icon ico = LoadAppIcon();
                if (ico != null)
                    f.Icon = ico;
            }
            catch
            {
                // ignore
            }
        }
    }
}
