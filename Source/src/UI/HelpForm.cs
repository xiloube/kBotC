using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace kBot
{
    /// <summary>
    /// The kBot Guide: a section navigator on the left, the selected section
    /// formatted on the right.
    /// </summary>
    public class HelpForm : Form
    {
        private sealed class GuideSection
        {
            public readonly string Title;
            public readonly string Body;
            public GuideSection(string title, string body) { Title = title; Body = body; }
        }

        /// <summary>Section list with a red accent bar on the selected entry.</summary>
        private sealed class GuideNav : ListBox
        {
            public GuideNav()
            {
                DrawMode = DrawMode.OwnerDrawFixed;
                BorderStyle = BorderStyle.None;
                BackColor = Theme.Bg;
                ForeColor = Theme.Text;
                IntegralHeight = false;
                ItemHeight = Theme.S(30);
                Font = Theme.Ui(9.5f);
                SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            }

            protected override void OnDrawItem(DrawItemEventArgs e)
            {
                using (SolidBrush back = new SolidBrush(Theme.Bg))
                    e.Graphics.FillRectangle(back, e.Bounds);
                if (e.Index < 0 || e.Index >= Items.Count)
                    return;
                bool selected = (e.State & DrawItemState.Selected) != 0;
                Rectangle r = e.Bounds;
                if (selected)
                {
                    using (SolidBrush b = new SolidBrush(Theme.Panel))
                        e.Graphics.FillRectangle(b, r);
                    using (SolidBrush b = new SolidBrush(Theme.Red))
                        e.Graphics.FillRectangle(b, new Rectangle(r.X, r.Y + Theme.S(7), Theme.S(3), r.Height - Theme.S(14)));
                }
                TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font,
                    new Rectangle(r.X + Theme.S(16), r.Y, r.Width - Theme.S(20), r.Height),
                    selected ? Theme.White : Theme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        private readonly List<GuideSection> sections = new List<GuideSection>();
        private readonly List<string> art = new List<string>();
        private readonly GuideNav nav;
        private readonly RichTextBox content;

        private readonly Font titleFont = Theme.Ui(15f, FontStyle.Bold);
        private readonly Font subFont = Theme.Ui(10.5f, FontStyle.Bold);
        private readonly Font bodyFont = Theme.Ui(9.5f);
        private readonly Font keyFont = Theme.Mono(9.5f, FontStyle.Bold);

        public HelpForm()
        {
            Text = "kBot Guide";
            Theme.StyleForm(this);
            Theme.ApplyAppIcon(this);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Theme.S(880), Theme.S(600));
            KeyPreview = true;

            BuildSections();
            LoadArt();

            int w = ClientSize.Width;
            int h = ClientSize.Height;

            // ---------------- header ----------------
            PictureBox logo = null;
            string logoPath = Theme.FindAsset("transparentkbotlogo.png");
            int titleX = Theme.S(18);
            if (logoPath != null)
            {
                logo = new PictureBox();
                logo.Image = Image.FromFile(logoPath);
                logo.SizeMode = PictureBoxSizeMode.Zoom;
                logo.BackColor = Theme.Bg;
                logo.SetBounds(Theme.S(18), Theme.S(10), Theme.S(64), Theme.S(64));
                Controls.Add(logo);
                titleX = Theme.S(94);
            }

            Label title = Theme.MakeLabel("kBot Guide");
            title.Font = titleFont;
            title.ForeColor = Theme.White;
            title.SetBounds(titleX, Theme.S(14), Theme.S(400), Theme.S(30));
            Controls.Add(title);

            Label tagline = Theme.MakeLabel("Everything kBot can do - one section at a time.");
            tagline.Font = Theme.CodeFont(9f);
            tagline.ForeColor = Theme.Muted;
            tagline.SetBounds(titleX, Theme.S(46), Theme.S(600), Theme.S(20));
            Controls.Add(tagline);

            Panel headerLine = new Panel();
            headerLine.BackColor = Theme.Border;
            headerLine.SetBounds(0, Theme.S(83), w, 1);
            Controls.Add(headerLine);

            // ---------------- nav + content ----------------
            int top = Theme.S(100);
            int bottom = h - Theme.S(64);

            nav = new GuideNav();
            nav.SetBounds(Theme.S(16), top, Theme.S(200), bottom - top);
            nav.SelectedIndexChanged += delegate { ShowSection(nav.SelectedIndex); };
            Controls.Add(nav);

            Panel navLine = new Panel();
            navLine.BackColor = Theme.Border;
            navLine.SetBounds(Theme.S(224), top, 1, bottom - top);
            Controls.Add(navLine);

            content = new RichTextBox();
            content.ReadOnly = true;
            content.BorderStyle = BorderStyle.None;
            content.BackColor = Theme.Bg;
            content.ForeColor = Theme.Text;
            content.Font = bodyFont;
            content.ScrollBars = RichTextBoxScrollBars.Vertical;
            content.DetectUrls = false;
            content.SetBounds(Theme.S(240), top, w - Theme.S(256), bottom - top);
            Controls.Add(content);

            foreach (GuideSection s in sections)
                nav.Items.Add(s.Title);

            // ---------------- footer ----------------
            Panel footerLine = new Panel();
            footerLine.BackColor = Theme.Border;
            footerLine.SetBounds(0, h - Theme.S(53), w, 1);
            Controls.Add(footerLine);

            Label hint = Theme.MakeLabel("F1 or Esc closes this window.");
            hint.ForeColor = Theme.Muted;
            hint.Font = Theme.Ui(8.5f);
            hint.SetBounds(Theme.S(18), h - Theme.S(40), Theme.S(400), Theme.S(22));
            hint.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(hint);

            Button close = Theme.MakeButton("Close", false);
            close.SetBounds(w - Theme.S(96), h - Theme.S(42), Theme.S(80), Theme.S(28));
            close.Click += delegate { Close(); };
            Controls.Add(close);
            CancelButton = close;

            nav.SelectedIndex = 0;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.F1)
            {
                Close();
                e.Handled = true;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitleBar(this);
        }

        // ---------------------------------------------------------------
        //  Rendering
        // ---------------------------------------------------------------
        private void ShowSection(int index)
        {
            if (index < 0 || index >= sections.Count)
                return;
            GuideSection s = sections[index];

            content.SuspendLayout();
            content.Clear();
            Append(s.Title, titleFont, Theme.White);
            Append("\n\n", bodyFont, Theme.Text);

            if (art.Count > 0)
            {
                AppendImage(art[index % art.Count]);
                Append("\n\n", bodyFont, Theme.Text);
            }

            foreach (string raw in s.Body.Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.Length == 0)
                {
                    Append("\n", bodyFont, Theme.Text);
                    continue;
                }
                if (line.StartsWith("# "))
                {
                    Append("\n", bodyFont, Theme.Text);
                    Append(line.Substring(2), subFont, Theme.Red);
                    Append("\n", bodyFont, Theme.Text);
                }
                else if (line.StartsWith("* "))
                {
                    AppendBullet(line.Substring(2));
                }
                else if (line.StartsWith("> "))
                {
                    Append("     " + line.Substring(2), bodyFont, Theme.Muted);
                    Append("\n", bodyFont, Theme.Text);
                }
                else if (line.StartsWith("@"))
                {
                    int bar = line.IndexOf('|');
                    string key = bar > 0 ? line.Substring(1, bar - 1) : line.Substring(1);
                    string desc = bar > 0 ? line.Substring(bar + 1) : "";
                    Append(key.PadRight(9), keyFont, Theme.Green);
                    Append(desc, bodyFont, Theme.Text);
                    Append("\n", bodyFont, Theme.Text);
                }
                else
                {
                    Append(line, bodyFont, Theme.Text);
                    Append("\n", bodyFont, Theme.Text);
                }
            }

            content.SelectionStart = 0;
            content.SelectionLength = 0;
            content.ResumeLayout();
        }

        private void AppendBullet(string text)
        {
            int start = content.TextLength;
            Append("\u2022  ", bodyFont, Theme.Red);
            Append(text, bodyFont, Theme.Text);
            Append("\n", bodyFont, Theme.Text);

            // hanging indent so wrapped lines align after the bullet
            content.Select(start, content.TextLength - start);
            content.SelectionIndent = Theme.S(16);
            content.SelectionHangingIndent = -Theme.S(12);
            content.SelectionLength = 0;
            content.SelectionStart = content.TextLength;
        }

        private void Append(string text, Font font, Color color)
        {
            content.SelectionStart = content.TextLength;
            content.SelectionLength = 0;
            content.SelectionFont = font;
            content.SelectionColor = color;
            content.AppendText(text);
        }

        // ---------------------------------------------------------------
        //  Section art
        // ---------------------------------------------------------------
        private void LoadArt()
        {
            string folder = FindArtFolder();
            if (folder == null)
                return;
            try
            {
                string[] files = Directory.GetFiles(folder);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (string f in files)
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif")
                        art.Add(f);
                }
            }
            catch
            {
                // no art - the guide still works
            }
        }

        /// <summary>Looks for the kbot artzz folder next to or above the exe.</summary>
        private static string FindArtFolder()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 5 && dir != null; i++)
            {
                string direct = Path.Combine(dir, "kbot artzz");
                if (Directory.Exists(direct))
                    return direct;
                string inSource = Path.Combine(Path.Combine(dir, "kBotSharp"), "kbot artzz");
                if (Directory.Exists(inSource))
                    return inSource;
                DirectoryInfo parent = Directory.GetParent(dir);
                dir = parent == null ? null : parent.FullName;
            }
            return null;
        }

        /// <summary>Inserts one image at the caret, scaled to fit the guide pane.</summary>
        private void AppendImage(string path)
        {
            try
            {
                using (Bitmap src = new Bitmap(path))
                {
                    int maxW = content.ClientSize.Width - Theme.S(28);
                    if (maxW < Theme.S(80))
                        maxW = Theme.S(80);
                    int maxH = Theme.S(240);
                    double scale = Math.Min(1.0, Math.Min((double)maxW / src.Width, (double)maxH / src.Height));
                    int w = Math.Max(1, (int)Math.Round(src.Width * scale));
                    int h = Math.Max(1, (int)Math.Round(src.Height * scale));

                    using (Bitmap scaled = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                    {
                        using (Graphics g = Graphics.FromImage(scaled))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.DrawImage(src, new Rectangle(0, 0, w, h));
                        }
                        using (MemoryStream ms = new MemoryStream())
                        {
                            scaled.Save(ms, ImageFormat.Png);
                            byte[] data = ms.ToArray();
                            StringBuilder hex = new StringBuilder(data.Length * 2);
                            foreach (byte b in data)
                                hex.Append(b.ToString("x2"));

                            int dpi = (int)Math.Round(96.0 * Theme.ScaleFactor);
                            if (dpi <= 0)
                                dpi = 96;
                            long goalW = (long)w * 1440 / dpi;
                            long goalH = (long)h * 1440 / dpi;
                            string rtf = "{\\rtf1{\\pict\\pngblip\\picw" + src.Width + "\\pich" + src.Height +
                                "\\picwgoal" + goalW + "\\pichgoal" + goalH + " " + hex.ToString() + "}}";
                            content.SelectedRtf = rtf;
                        }
                    }
                }
            }
            catch
            {
                // a broken image never breaks the guide
            }
        }

        // ---------------------------------------------------------------
        //  Content
        // ---------------------------------------------------------------
        private void BuildSections()
        {
            sections.Add(new GuideSection("Overview",
@"kBot records mouse and keyboard input and replays it as a macro you can edit step by step. Macros can also be scripted by hand, combined with waits, colour checks and repeat blocks, and played back with humanlike cursor movement.

# The main window
* The step list in the middle shows the macro, one step per line.
* The editor below it loads the step you click.
* The sidebar on the right lists recent and saved macros.
* The header holds Motion Lab, Windowed Instance and this Guide.
* The bottom bar shows status messages and the loop timer."));

            sections.Add(new GuideSection("Hotkeys",
@"@F2|capture the mouse position into X/Y (or the step dialog)
@F3|lock the colour under the cursor into the key field
@F9|start / stop recording
@F10|play the macro
@F11|stop playback
@Ctrl+Z|undo the last step change
@Esc|cancel picking / box selection, stop playback, or close kBot

> F2 and F3 also work while the step dialog is open."));

            sections.Add(new GuideSection("Recording & playing",
@"# Recording
* Press F9, do your thing, press F9 again.
* Every event keeps its own timing, so playback follows your rhythm.
* Mouse input over the kBot window itself is ignored on purpose.
* Held keys and buttons are released when you stop - nothing stays stuck.
> If nothing is captured, run the game and kBot at the same privilege level (both normal or both as administrator).

# Playing
* F10 plays after a 1 second countdown, F11 stops.
* Loops repeats the macro; tick the infinity box to loop forever.
* The running step is highlighted and the editor follows it.
* A wait step shows its live countdown: Pause ( elapsed / total ) in ms.
* The bottom timer shows the current / last loop as HH:MM:SS:MS; every finished loop is appended to LOOP TIMES in the sidebar."));

            sections.Add(new GuideSection("Editing steps",
@"* Click a step to load it, change type / delay / X / Y / box / key / text or click style, then press Save.
* Add, Delete, Up, Down and Duplicate manage the list.
* Ctrl+Z undoes the last change (add, edit, delete, move, duplicate, clear or load) - up to 50 steps back.
* Clear asks for confirmation before removing everything.

# Quick add
* + Click adds a click at X/Y (or inside the box); with no X/Y it uses the current mouse position.
* + Wait adds a plain wait, or a colour wait when the key field holds a colour.
* + Key opens the keyboard picker and adds a key press.
* + Find searches the box for the colour and clicks the first match."));

            sections.Add(new GuideSection("Step types",
@"* click - full click at X/Y (or a random point inside the box)
* move - move the cursor
* mdown / mup - separate mouse press / release (drags move humanlike)
* wheelup / wheeldown - scroll
* keydown / keyup - separate key press / release
* key - full key press
* pixel - wait until a colour appears (inside the box if one is set)
* delay - plain wait
* text - type a literal text
* find - search the box for a colour, then click it
* findimg - search the box for an image, then click it
* ifimg - run the steps below only when an image is found
* else - start of the not-found branch of an if image
* endif - end of an if image block
* repeat_start / repeat_end - begin / end of a loop block"));

            sections.Add(new GuideSection("Step dialog & repeats",
@"# Step dialog
Right-click or double-click a step to open it:
* change the step TYPE - the fields adapt to it.
* edit coordinates and the click box.
* edit the wait time, optionally plus a random extra (base 1000 ms + up to 1666 ms).
* set Repeat N to M - the step runs N times, or a random N..M times.

# Start / End repeat
Start repeat inserts a loop marker (a number like 3 or a range like 2-5); End repeat closes it. Everything between them is replayed, then the macro continues after it. Blocks can be nested. While it plays, the step list shows the chosen count and the current pass, e.g. 2-5 (Repeat 3 / 5)."));

            sections.Add(new GuideSection("Coordinates, colours & images",
@"# Coordinates and the box
* Set X/Y by hand, with F2, or capture a box with Set Box: drag a rectangle, or click / press SPACE at two opposite corners (Esc cancels).
* Click steps with a box click a random point inside it.
* + Find and colour waits search inside the box.

# Colours
* Pick Pixel shows position and colour live; click to add a pixel step, Esc cancels.
* F3 locks the colour under the cursor into the key field (and its position into X/Y) - also while picking.
* Colours are 6 hex digits, e.g. E53935.

# Image search
* Capture (next to Set Box) grabs a piece of the screen: drag a box around the image to recognise.
* X/Y/X2/Y2 are the search area - a smaller area is much faster.
* In the step dialog set the Match % and the click offset: centre, top-left or a custom dx/dy.
* The found position is available as {found.x} / {found.y} in text steps.
* If image can wait: its delay is the timeout, 0 looks once."));

            sections.Add(new GuideSection("Randomness & movement",
@"# Randomness
* Any delay accepts a range: 300-800 waits a random 300-800 ms.
* Random value = +/- px on click positions.
* Timing +/- adds a random offset to every delay.
* Move speed scales the movement duration: 1 is normal, a range like 0.6-1.8 randomises it per move.

# Movement
Clicks and drags follow a humanlike path - never a straight teleport - with varying speed, drift and tremor, and a small settle before the target. Drags travel the same kind of path while the button is held.

# Model / profile
* Model picks the engine: Combined (recommended), Min-jerk, Stochastic, Bezier or Organic.
* AI Neural Engine is listed but not implemented yet - it will need a CPU with an NPU.
* Profile shapes it: Precise, Relaxed, Fast or Careful.
Every mouse action travels to its target with the selected model - move steps replay raw positions."));

            sections.Add(new GuideSection("Pixel scan",
@"The Pixel scan field sets how often pixel waits look at the screen, in milliseconds (default 50).

* Lower reacts faster but strains the CPU more - especially when searching a whole box.
* The field turns red with a warning below 25 ms.
* Values are clamped to 5-2000 ms at playback."));

            sections.Add(new GuideSection("Windows & tools",
@"# kBot Windowed Instance
The green button in the header opens a 1280x720 box.
* Drag any app window into it, or use Pick window.
* The app is hooked inside, borderless, and forced to exactly 1280x720 - handy to keep a game at a fixed resolution.
* Detach (or closing the box) releases it back to the desktop.
> The hooked window stays a normal window owned by the box, so Java / AWT apps like RuneLite stay stable instead of flickering.

# Cursor trail
Tick Cursor trail under the header to draw a rainbow-cycling dot at the cursor with a long rainbow tail.
* Click-through and always on top - it also works in remote desktop sessions, recordings and fullscreen games where the real cursor is invisible.
* It hides itself automatically while picking, image capture and pixel / colour / image steps run, so it never corrupts a screen read.

# kBot Motion Lab
Opens the trajectory visualizer:
* set start, target, target size, seed and profile.
* generate the same movement with several models and overlay them.
* see the trajectory, velocity / acceleration / jerk graphs and the movement timeline.
* read the validation metrics per model, Play / Pause / Restart and scrub.
The same seed always reproduces the same movement."));

            sections.Add(new GuideSection("Files & click styles",
@"# Files
* Save / Load store macros as .kbot text files (one step per line, human readable); old .kmr files still open.
* The sidebar lists recently used macros [R] plus every .kbot / .kmr / .ahk under the kBot folder - double-click to load a macro or launch a script.
* Clear empties the recent list, Refresh rescans.

# Click styles
Tick Adjust click and pick a duration to control how long the button is held - from an extremely fast click (40-80 ms) to a slow one (180-300 ms). It applies to click and find steps."));
        }
    }
}
