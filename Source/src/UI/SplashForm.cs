using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace kBot
{
    /// <summary>Animated boot splash (max ~5 s, same random duration as the AHK app).</summary>
    public class SplashForm : Form
    {
        private readonly Label phraseLabel;
        private readonly Panel bar;
        private readonly Panel fill;
        private readonly Timer timer = new Timer();
        private readonly Random rnd = new Random();
        private readonly Stopwatch sw = new Stopwatch();
        private readonly string[] phrases;
        private int bootDur;
        private long nextPhrase;
        private string lastPhrase = "";

        public SplashForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ClientSize = new Size(Theme.S(460), Theme.S(300));
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;

            string logo = Theme.FindAsset("transparentkbotlogo.png");
            if (logo != null)
            {
                PictureBox pic = new PictureBox();
                pic.Image = Image.FromFile(logo);
                pic.SizeMode = PictureBoxSizeMode.Zoom;
                pic.BackColor = Color.Transparent;
                pic.SetBounds(Theme.S(166), Theme.S(20), Theme.S(128), Theme.S(128));
                Controls.Add(pic);
            }

            phraseLabel = new Label();
            phraseLabel.SetBounds(Theme.S(20), Theme.S(172), Theme.S(420), Theme.S(40));
            phraseLabel.TextAlign = ContentAlignment.MiddleCenter;
            phraseLabel.ForeColor = Theme.Muted;
            phraseLabel.BackColor = Color.Transparent;
            phraseLabel.Font = Theme.Ui(9f);
            Controls.Add(phraseLabel);

            bar = new Panel();
            bar.SetBounds(0, Theme.S(290), Theme.S(460), Theme.S(6));
            bar.BackColor = Theme.Panel;
            Controls.Add(bar);

            fill = new Panel();
            fill.SetBounds(0, 0, 0, Theme.S(6));
            fill.BackColor = Theme.Red;
            bar.Controls.Add(fill);

            phrases = new string[]
            {
                "Waking up the hamsters...",
                "Convincing Windows to cooperate...",
                "Removing unnecessary user involvement...",
                "Pretending this is complicated...",
                "Counting pixels. One at a time.",
                "Asking the CPU nicely...",
                "Bribing the RAM...",
                "Checking if the developer knew what he was doing...",
                "Loading things nobody understands...",
                "Sacrificing a few bytes to the memory gods...",
                "Almost doing something productive...",
                "Turning coffee into code...",
                "Please hold. The computer is thinking.",
                "Initializing questionable life choices...",
                "Making automation look easy...",
                "Warming up the digital fingers...",
                "Teaching pixels how to behave...",
                "Negotiating with background processes...",
                "Injecting a little bit of intelligence...",
                "Compiling questionable decisions...",
                "Allocating some brain cells...",
                "Spawning background magic...",
                "Optimizing the unoptimized...",
                "Defragmenting the developer's brain...",
                "Establishing mouse-human relations...",
                "Calibrating artificial stupidity...",
                "Loading 100 percent organic mouse movements...",
                "Synchronizing pixels with reality...",
                "Bypassing common sense...",
                "Warming up the execution engine...",
                "Initializing the clickinator...",
                "Checking for rogue semicolons...",
                "Reticulating splines...",
                "Making computers do human things...",
                "Your mouse is about to get a promotion...",
                "Giving your mouse a caffeine injection...",
                "Preparing to click things you shouldn't...",
                "Making laziness a competitive advantage...",
                "Because clicking manually is overrated...",
                "Working hard so you don't have to...",
                "Your productivity is about to become questionable...",
                "Automating your questionable decisions...",
                "Letting the machine do the boring stuff...",
                "Click happens. We handle it.",
                "Your mouse called in sick. We're covering.",
                "Less clicking, more chilling.",
                "Turning repetitive tasks into someone else's problem...",
                "Loading magic...",
                "Waking the beast...",
                "Click happens...",
                "Almost human...",
                "Brewing automation...",
                "Pixels incoming...",
                "Mouse.exe awakening...",
                "Doing computer things...",
                "Summoning the click gods...",
                "Loading the good stuff...",
                "Making things happen...",
                "Just one more byte...",
                "Please don't panic...",
                "Everything is probably fine...",
                "Trusting the process...",
                "Calculating laziness...",
                "Hold my CPU...",
                "Clicking into existence..."
            };

            Opacity = 0;
            timer.Interval = 30;
            timer.Tick += TimerTick;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            bootDur = rnd.Next(2200, 4201);
            sw.Start();
            timer.Start();
        }

        private void TimerTick(object sender, EventArgs e)
        {
            long el = sw.ElapsedMilliseconds;
            if (el < 200)
            {
                double target = 230.0 / 255.0;
                Opacity = Math.Min(1.0, (el / 200.0) * target);
            }
            else if (el < bootDur)
            {
                double alpha = 230 + 25 * Math.Sin(el / 180.0);
                Opacity = Math.Min(1.0, alpha / 255.0);
            }
            else if (el < bootDur + 200)
            {
                Opacity = Math.Max(0.0, 1.0 - (el - bootDur) / 200.0);
            }
            else
            {
                timer.Stop();
                Close();
                return;
            }

            int pct = (int)Math.Round(Math.Min(100.0, el * 100.0 / bootDur));
            fill.Width = (int)(bar.Width * pct / 100.0);

            if (el >= nextPhrase)
            {
                string ph = lastPhrase;
                for (int i = 0; i < 5; i++)
                {
                    ph = phrases[rnd.Next(phrases.Length)];
                    if (ph != lastPhrase)
                        break;
                }
                phraseLabel.Text = ph;
                lastPhrase = ph;
                nextPhrase = el + 620;
            }
        }
    }
}
