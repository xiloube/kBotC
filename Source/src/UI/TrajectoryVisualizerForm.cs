using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace kBot
{
    public enum GraphMode
    {
        Velocity,
        Acceleration,
        Jerk,
        Timeline
    }

    /// <summary>Draws one or more generated trajectories fitted to the panel.</summary>
    public class TrajectoryCanvas : Panel
    {
        public Dictionary<string, Trajectory> Trajectories = new Dictionary<string, Trajectory>();
        public List<string> Order = new List<string>();
        public Dictionary<string, Color> Colors = new Dictionary<string, Color>();
        public string Primary = "";
        public double PlayTime = -1;
        public double TargetSize = 24;

        public TrajectoryCanvas()
        {
            DoubleBuffered = true;
            BackColor = Theme.Bg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            if (Order.Count == 0)
            {
                TextRenderer.DrawText(g, "Press Generate to create a movement.", Theme.Ui(9f), ClientRectangle, Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (string name in Order)
            {
                Trajectory tr = Trajectories[name];
                foreach (TrajectoryPoint p in tr.Points)
                {
                    minX = Math.Min(minX, p.Position.X);
                    minY = Math.Min(minY, p.Position.Y);
                    maxX = Math.Max(maxX, p.Position.X);
                    maxY = Math.Max(maxY, p.Position.Y);
                }
            }
            Trajectory first = Trajectories[Order[0]];
            double half = TargetSize / 2;
            minX = Math.Min(minX, first.Plan.Target.X - half);
            maxX = Math.Max(maxX, first.Plan.Target.X + half);
            minY = Math.Min(minY, first.Plan.Target.Y - half);
            maxY = Math.Max(maxY, first.Plan.Target.Y + half);

            double margin = Theme.S(30);
            double w = Math.Max(1, maxX - minX);
            double h = Math.Max(1, maxY - minY);
            double scale = Math.Min((ClientSize.Width - margin * 2) / w, (ClientSize.Height - margin * 2) / h);
            if (scale <= 0)
                scale = 1;
            double offX = (ClientSize.Width - w * scale) / 2 - minX * scale;
            double offY = (ClientSize.Height - h * scale) / 2 - minY * scale;

            // faint grid every 100 world px
            using (Pen grid = new Pen(Color.FromArgb(0x22, 0x22, 0x22)))
            {
                for (double gx = Math.Floor(minX / 100) * 100; gx <= maxX; gx += 100)
                {
                    float x = (float)(gx * scale + offX);
                    g.DrawLine(grid, x, 0, x, ClientSize.Height);
                }
                for (double gy = Math.Floor(minY / 100) * 100; gy <= maxY; gy += 100)
                {
                    float y = (float)(gy * scale + offY);
                    g.DrawLine(grid, 0, y, ClientSize.Width, y);
                }
            }

            // target box
            RectangleF target = new RectangleF(
                (float)((first.Plan.Target.X - half) * scale + offX),
                (float)((first.Plan.Target.Y - half) * scale + offY),
                (float)(TargetSize * scale),
                (float)(TargetSize * scale));
            using (Pen tp = new Pen(Color.FromArgb(0x66, 0xBB, 0x6A), 1.5f))
            {
                tp.DashStyle = DashStyle.Dash;
                g.DrawRectangle(tp, target.X, target.Y, target.Width, target.Height);
            }

            // trajectories
            foreach (string name in Order)
            {
                Trajectory tr = Trajectories[name];
                Color c;
                if (!Colors.TryGetValue(name, out c))
                    c = Theme.Text;
                using (Pen p = new Pen(c, name == Primary ? 2.0f : 1.2f))
                {
                    PointF prev = PointF.Empty;
                    foreach (TrajectoryPoint pt in tr.Points)
                    {
                        PointF cur = new PointF((float)(pt.Position.X * scale + offX), (float)(pt.Position.Y * scale + offY));
                        if (prev != PointF.Empty)
                            g.DrawLine(p, prev, cur);
                        prev = cur;
                    }
                }
            }

            // start + target markers
            PointF sp = new PointF((float)(first.Plan.Start.X * scale + offX), (float)(first.Plan.Start.Y * scale + offY));
            using (SolidBrush b = new SolidBrush(Theme.White))
                g.FillEllipse(b, sp.X - 4, sp.Y - 4, 8, 8);
            TextRenderer.DrawText(g, "start", Theme.Ui(8f), new Point((int)sp.X + 6, (int)sp.Y - 14), Theme.Muted);

            // legend
            int ly = Theme.S(8);
            foreach (string name in Order)
            {
                Color c;
                if (!Colors.TryGetValue(name, out c))
                    c = Theme.Text;
                using (SolidBrush b = new SolidBrush(c))
                    g.FillRectangle(b, Theme.S(8), ly + 3, Theme.S(10), Theme.S(10));
                TextRenderer.DrawText(g, name, Theme.Ui(8f), new Point(Theme.S(24), ly), Theme.Text);
                ly += Theme.S(18);
            }

            // playback dot
            if (PlayTime >= 0 && Primary != null && Trajectories.ContainsKey(Primary))
            {
                Vec2 pos;
                if (Trajectories[Primary].PositionAt(PlayTime, out pos))
                {
                    PointF pp = new PointF((float)(pos.X * scale + offX), (float)(pos.Y * scale + offY));
                    using (SolidBrush b = new SolidBrush(Theme.White))
                    using (Pen ring = new Pen(Theme.Red, 2))
                    {
                        g.FillEllipse(b, pp.X - 5, pp.Y - 5, 10, 10);
                        g.DrawEllipse(ring, pp.X - 8, pp.Y - 8, 16, 16);
                    }
                }
            }
        }
    }

    /// <summary>Velocity / acceleration / jerk graph or the submovement timeline.</summary>
    public class GraphPanel : Panel
    {
        public GraphMode Mode = GraphMode.Velocity;
        public Trajectory Trajectory;
        public double PlayTime = -1;

        public GraphPanel()
        {
            DoubleBuffered = true;
            BackColor = Theme.Bg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            if (Trajectory == null)
                return;

            Rectangle plot = new Rectangle(Theme.S(8), Theme.S(22), ClientSize.Width - Theme.S(16), ClientSize.Height - Theme.S(32));
            if (plot.Width < 10 || plot.Height < 10)
                return;

            if (Mode == GraphMode.Timeline)
            {
                DrawTimeline(g, plot);
                return;
            }

            string title;
            Color color;
            Func<TrajectoryPoint, double> value;
            if (Mode == GraphMode.Acceleration)
            {
                title = "ACCELERATION (px/ms2)";
                color = Color.FromArgb(0x4F, 0xC3, 0xF7);
                value = delegate(TrajectoryPoint p) { return p.AccelerationMagnitude; };
            }
            else if (Mode == GraphMode.Jerk)
            {
                title = "JERK (px/ms3)";
                color = Color.FromArgb(0xBA, 0x68, 0xC8);
                value = delegate(TrajectoryPoint p) { return p.JerkMagnitude; };
            }
            else
            {
                title = "VELOCITY (px/ms)";
                color = Color.FromArgb(0x81, 0xC7, 0x84);
                value = delegate(TrajectoryPoint p) { return p.Speed; };
            }

            double max = 0;
            foreach (TrajectoryPoint p in Trajectory.Points)
                max = Math.Max(max, value(p));
            if (max <= 0)
                max = 1;

            using (Pen axis = new Pen(Theme.Border))
                g.DrawRectangle(axis, plot);
            using (Pen pen = new Pen(color, 2))
            {
                PointF prev = PointF.Empty;
                foreach (TrajectoryPoint p in Trajectory.Points)
                {
                    float x = plot.Left + (float)(p.Time / Math.Max(1, Trajectory.DurationMs) * plot.Width);
                    float y = plot.Bottom - (float)(value(p) / max * plot.Height);
                    PointF cur = new PointF(x, y);
                    if (prev != PointF.Empty)
                        g.DrawLine(pen, prev, cur);
                    prev = cur;
                }
            }

            TextRenderer.DrawText(g, title, Theme.Ui(8f), new Point(plot.Left, Theme.S(4)), Theme.Muted);
            TextRenderer.DrawText(g, max.ToString("0.###"), Theme.Ui(8f), new Point(plot.Right - Theme.S(50), Theme.S(4)), color);

            if (PlayTime >= 0)
            {
                float x = plot.Left + (float)(PlayTime / Math.Max(1, Trajectory.DurationMs) * plot.Width);
                using (Pen marker = new Pen(Theme.White, 1))
                {
                    marker.DashStyle = DashStyle.Dot;
                    g.DrawLine(marker, x, plot.Top, x, plot.Bottom);
                }
            }
        }

        private void DrawTimeline(Graphics g, Rectangle plot)
        {
            TextRenderer.DrawText(g, "MOVEMENT TIMELINE", Theme.Ui(8f), new Point(plot.Left, Theme.S(4)), Theme.Muted);
            double dur = Math.Max(1, Trajectory.DurationMs);
            int rowH = Math.Max(10, plot.Height / 4);
            int y0 = plot.Top + Theme.S(2);

            // row 1: primary / overshoot, row 2: corrective submovements
            foreach (SubmovementInfo seg in Trajectory.Submovements)
            {
                int x = plot.Left + (int)(seg.StartMs / dur * plot.Width);
                int w = Math.Max(2, (int)(seg.Duration / dur * plot.Width));
                int y = seg.Kind == "corrective" ? y0 + rowH : y0;
                Color c = seg.Kind == "corrective"
                    ? Color.FromArgb(0xFF, 0x98, 0x33)
                    : (seg.Kind == "overshoot" ? Theme.Red : Color.FromArgb(0x66, 0xBB, 0x6A));
                using (SolidBrush b = new SolidBrush(c))
                    g.FillRectangle(b, x, y, w, rowH - 2);
            }

            // row 3: acceleration vs deceleration (split at peak speed)
            double peakT = 0;
            double peakV = -1;
            foreach (TrajectoryPoint p in Trajectory.Points)
            {
                if (p.Speed > peakV)
                {
                    peakV = p.Speed;
                    peakT = p.Time;
                }
            }
            int y3 = y0 + rowH * 2;
            using (SolidBrush accel = new SolidBrush(Color.FromArgb(0x4F, 0xC3, 0xF7)))
                g.FillRectangle(accel, plot.Left, y3, (int)(peakT / dur * plot.Width), rowH - 2);
            using (SolidBrush decel = new SolidBrush(Color.FromArgb(0x79, 0x86, 0xCB)))
                g.FillRectangle(decel, plot.Left + (int)(peakT / dur * plot.Width), y3, plot.Width - (int)(peakT / dur * plot.Width), rowH - 2);

            TextRenderer.DrawText(g, "initiation", Theme.Ui(7f), new Point(plot.Left, y3 + rowH), Theme.Muted);
            TextRenderer.DrawText(g, "accel", Theme.Ui(7f), new Point(plot.Left + plot.Width / 4, y3 + rowH), Color.FromArgb(0x4F, 0xC3, 0xF7));
            TextRenderer.DrawText(g, "decel", Theme.Ui(7f), new Point(plot.Left + plot.Width / 2, y3 + rowH), Color.FromArgb(0x79, 0x86, 0xCB));
            TextRenderer.DrawText(g, "completion  " + StepUtil.FormatMs((long)dur), Theme.Ui(7f), new Point(plot.Right - Theme.S(110), y3 + rowH), Theme.Muted);

            if (PlayTime >= 0)
            {
                float x = plot.Left + (float)(PlayTime / dur * plot.Width);
                using (Pen marker = new Pen(Theme.White, 1))
                {
                    marker.DashStyle = DashStyle.Dot;
                    g.DrawLine(marker, x, plot.Top, x, plot.Bottom);
                }
            }
        }
    }

    /// <summary>
    /// Motion Lab: generates the same movement with several models, shows the
    /// trajectory, the velocity / acceleration / jerk curves, the timeline,
    /// the validation metrics and can replay it in slow motion.
    /// </summary>
    public class TrajectoryVisualizerForm : Form
    {
        private TextBox startXBox, startYBox, targetXBox, targetYBox, sizeBox, seedBox;
        private CheckBox lockSeedCheck;
        private DarkComboBox profileCombo;
        private CheckBox mjCheck, bezCheck, stochCheck, combCheck;
        private Button generateBtn, playBtn, pauseBtn, restartBtn;
        private TrackBar scrub;
        private ListBox metricsList;
        private TrajectoryCanvas canvas;
        private GraphPanel velGraph, accGraph, jerkGraph, timeline;
        private Label titleLabel, startLabel, targetLabel, sizeLabel, seedLabel, profileLabel, modelsLabel, diagLabel;
        private Timer playTimer;
        private readonly Stopwatch playClock = new Stopwatch();
        private double lastTickMs;
        private double playTime;
        private bool playing;
        private bool suppressScrub;
        private readonly Dictionary<string, Trajectory> trajectories = new Dictionary<string, Trajectory>();
        private readonly List<string> order = new List<string>();
        private readonly Dictionary<string, Color> colors = new Dictionary<string, Color>();
        private string primary = "";
        private readonly MotorConfig config = new MotorConfig();

        public TrajectoryVisualizerForm()
        {
            Text = "kBot Motion Lab";
            Theme.StyleForm(this);
            Theme.ApplyAppIcon(this);
            ClientSize = new Size(Theme.S(1240), Theme.S(860));
            MinimumSize = new Size(Theme.S(1000), Theme.S(700));
            StartPosition = FormStartPosition.CenterParent;
            DoubleBuffered = true;

            colors["Combined"] = Theme.Red;
            colors["Minimum Jerk"] = Color.FromArgb(0x66, 0xBB, 0x6A);
            colors["Stochastic"] = Color.FromArgb(0xFF, 0x98, 0x33);
            colors["Bezier (legacy)"] = Color.FromArgb(0x42, 0xA5, 0xF5);

            titleLabel = Theme.MakeLabel("MOTION LAB");
            titleLabel.Font = Theme.Ui(12f, FontStyle.Bold);
            titleLabel.ForeColor = Theme.Red;
            Controls.Add(titleLabel);

            startLabel = Theme.MakeLabel("Start X / Y:");
            Controls.Add(startLabel);
            startXBox = Theme.MakeTextBox();
            startXBox.Text = "200";
            Controls.Add(startXBox);
            startYBox = Theme.MakeTextBox();
            startYBox.Text = "200";
            Controls.Add(startYBox);

            targetLabel = Theme.MakeLabel("Target X / Y:");
            Controls.Add(targetLabel);
            targetXBox = Theme.MakeTextBox();
            targetXBox.Text = "900";
            Controls.Add(targetXBox);
            targetYBox = Theme.MakeTextBox();
            targetYBox.Text = "600";
            Controls.Add(targetYBox);

            sizeLabel = Theme.MakeLabel("Target size:");
            Controls.Add(sizeLabel);
            sizeBox = Theme.MakeTextBox();
            sizeBox.Text = "24";
            Controls.Add(sizeBox);

            seedLabel = Theme.MakeLabel("Seed:");
            Controls.Add(seedLabel);
            seedBox = Theme.MakeTextBox();
            seedBox.Text = "12345";
            Controls.Add(seedBox);

            lockSeedCheck = new CheckBox();
            lockSeedCheck.Text = "Lock seed";
            lockSeedCheck.ForeColor = Theme.Text;
            lockSeedCheck.BackColor = Theme.Bg;
            lockSeedCheck.FlatStyle = FlatStyle.Flat;
            lockSeedCheck.Font = Theme.Ui(8.5f);
            Controls.Add(lockSeedCheck);

            profileLabel = Theme.MakeLabel("Profile:");
            Controls.Add(profileLabel);
            profileCombo = new DarkComboBox();
            profileCombo.Items.AddRange(new string[] { "Precise", "Relaxed", "Fast", "Careful" });
            profileCombo.SelectedIndex = 1;
            Controls.Add(profileCombo);

            modelsLabel = Theme.MakeLabel("MODELS TO COMPARE");
            modelsLabel.Font = Theme.Ui(8f, FontStyle.Bold);
            modelsLabel.ForeColor = Theme.Muted;
            Controls.Add(modelsLabel);

            combCheck = MakeModelCheck("Combined (min-jerk + noise + submovements)", true);
            stochCheck = MakeModelCheck("Stochastic (min-jerk + correlated noise)", true);
            mjCheck = MakeModelCheck("Minimum Jerk", true);
            bezCheck = MakeModelCheck("Bezier (legacy)", false);

            generateBtn = Theme.MakeButton("Generate", true);
            generateBtn.Click += delegate { Generate(); };
            Controls.Add(generateBtn);

            playBtn = Theme.MakeButton("Play", false);
            playBtn.Click += delegate { StartPlayback(); };
            Controls.Add(playBtn);

            pauseBtn = Theme.MakeButton("Pause", false);
            pauseBtn.Click += delegate { PausePlayback(); };
            Controls.Add(pauseBtn);

            restartBtn = Theme.MakeButton("Restart", false);
            restartBtn.Click += delegate { RestartPlayback(); };
            Controls.Add(restartBtn);

            scrub = new TrackBar();
            scrub.Minimum = 0;
            scrub.Maximum = 1000;
            scrub.TickStyle = TickStyle.None;
            scrub.BackColor = Theme.Bg;
            scrub.ValueChanged += ScrubChanged;
            Controls.Add(scrub);

            diagLabel = Theme.MakeLabel("DIAGNOSTICS");
            diagLabel.Font = Theme.Ui(8f, FontStyle.Bold);
            diagLabel.ForeColor = Theme.Muted;
            Controls.Add(diagLabel);

            metricsList = new ListBox();
            metricsList.Font = Theme.Mono(8f);
            metricsList.BackColor = Theme.Panel;
            metricsList.ForeColor = Theme.Text;
            metricsList.BorderStyle = BorderStyle.FixedSingle;
            metricsList.HorizontalScrollbar = true;
            metricsList.IntegralHeight = false;
            Controls.Add(metricsList);

            canvas = new TrajectoryCanvas();
            Controls.Add(canvas);

            velGraph = new GraphPanel();
            velGraph.Mode = GraphMode.Velocity;
            Controls.Add(velGraph);
            accGraph = new GraphPanel();
            accGraph.Mode = GraphMode.Acceleration;
            Controls.Add(accGraph);
            jerkGraph = new GraphPanel();
            jerkGraph.Mode = GraphMode.Jerk;
            Controls.Add(jerkGraph);
            timeline = new GraphPanel();
            timeline.Mode = GraphMode.Timeline;
            Controls.Add(timeline);

            playTimer = new Timer();
            playTimer.Interval = 15;
            playTimer.Tick += PlayTick;

            LayoutUi();
            Shown += delegate { Generate(); };
        }

        private CheckBox MakeModelCheck(string text, bool isChecked)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.Checked = isChecked;
            c.ForeColor = Theme.Text;
            c.BackColor = Theme.Bg;
            c.FlatStyle = FlatStyle.Flat;
            c.Font = Theme.Ui(8.5f);
            Controls.Add(c);
            return c;
        }

        private static int S(int v)
        {
            return Theme.S(v);
        }

        private void LayoutUi()
        {
            int leftW = S(300);
            titleLabel.SetBounds(S(14), S(10), S(220), S(24));

            startLabel.SetBounds(S(14), S(42), S(120), S(16));
            startXBox.SetBounds(S(14), S(60), S(62), S(22));
            startYBox.SetBounds(S(82), S(60), S(62), S(22));

            targetLabel.SetBounds(S(14), S(88), S(120), S(16));
            targetXBox.SetBounds(S(14), S(106), S(62), S(22));
            targetYBox.SetBounds(S(82), S(106), S(62), S(22));

            sizeLabel.SetBounds(S(14), S(134), S(70), S(16));
            sizeBox.SetBounds(S(14), S(152), S(62), S(22));
            seedLabel.SetBounds(S(82), S(134), S(40), S(16));
            seedBox.SetBounds(S(82), S(152), S(62), S(22));
            lockSeedCheck.SetBounds(S(150), S(153), S(110), S(20));

            profileLabel.SetBounds(S(14), S(180), S(60), S(16));
            profileCombo.SetBounds(S(14), S(198), S(160), S(22));

            modelsLabel.SetBounds(S(14), S(228), S(220), S(16));
            combCheck.SetBounds(S(14), S(248), S(270), S(20));
            stochCheck.SetBounds(S(14), S(268), S(270), S(20));
            mjCheck.SetBounds(S(14), S(288), S(270), S(20));
            bezCheck.SetBounds(S(14), S(308), S(270), S(20));

            generateBtn.SetBounds(S(14), S(338), S(130), S(30));
            playBtn.SetBounds(S(14), S(378), S(80), S(26));
            pauseBtn.SetBounds(S(100), S(378), S(80), S(26));
            restartBtn.SetBounds(S(186), S(378), S(98), S(26));

            scrub.SetBounds(S(14), S(412), S(270), S(32));

            diagLabel.SetBounds(S(14), S(450), S(200), S(16));
            int metricsH = Math.Max(S(120), ClientSize.Height - S(474));
            metricsList.SetBounds(S(14), S(468), S(270), metricsH - S(10));

            int rightX = leftW + S(20);
            int rightW = ClientSize.Width - rightX - S(10);
            int canvasH = Math.Max(S(180), (int)((ClientSize.Height - S(20)) * 0.45));
            canvas.SetBounds(rightX, S(10), rightW, canvasH);

            int graphTop = S(10) + canvasH + S(10);
            int graphH = Math.Max(S(110), (ClientSize.Height - graphTop - S(30)) / 2);
            int colW = (rightW - S(10)) / 2;
            velGraph.SetBounds(rightX, graphTop, colW, graphH);
            accGraph.SetBounds(rightX + colW + S(10), graphTop, colW, graphH);
            jerkGraph.SetBounds(rightX, graphTop + graphH + S(10), colW, graphH);
            timeline.SetBounds(rightX + colW + S(10), graphTop + graphH + S(10), colW, graphH);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (IsHandleCreated)
                LayoutUi();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitleBar(this);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            playTimer.Stop();
            base.OnFormClosing(e);
        }

        // ==========================================================
        //  Generation
        // ==========================================================
        private static double ParseDouble(string s, double def)
        {
            double v;
            return double.TryParse((s ?? "").Trim(), out v) ? v : def;
        }

        private void Generate()
        {
            double sx = ParseDouble(startXBox.Text, 200);
            double sy = ParseDouble(startYBox.Text, 200);
            double tx = ParseDouble(targetXBox.Text, 900);
            double ty = ParseDouble(targetYBox.Text, 600);
            double size = Math.Max(2, ParseDouble(sizeBox.Text, 24));
            int seed;
            if (lockSeedCheck.Checked)
            {
                seed = (int)ParseDouble(seedBox.Text, 12345);
            }
            else
            {
                // Every Generate gets a fresh seed; it is shown so a movement
                // can still be reproduced by locking it.
                seed = (int)(DateTime.Now.Ticks & 0x7FFFFFFF);
                if (seed == 0)
                    seed = 1;
                seedBox.Text = seed.ToString();
            }

            config.Profile = MotorConfig.ParseProfile(profileCombo.SelectedItem == null ? "relaxed" : profileCombo.SelectedItem.ToString());
            canvas.TargetSize = size;
            canvas.Colors = colors;
            trajectories.Clear();
            order.Clear();

            AddModel(MotorModel.Combined, combCheck.Checked, sx, sy, tx, ty, size, seed);
            AddModel(MotorModel.Stochastic, stochCheck.Checked, sx, sy, tx, ty, size, seed);
            AddModel(MotorModel.MinimumJerk, mjCheck.Checked, sx, sy, tx, ty, size, seed);
            AddModel(MotorModel.LegacyBezier, bezCheck.Checked, sx, sy, tx, ty, size, seed);

            primary = order.Count > 0 ? order[0] : "";
            canvas.Trajectories = trajectories;
            canvas.Order = order;
            canvas.Primary = primary;

            playTime = 0;
            playing = false;
            playTimer.Stop();
            Trajectory tr = PrimaryTrajectory();
            suppressScrub = true;
            scrub.Maximum = tr == null ? 1000 : Math.Max(1, (int)tr.DurationMs);
            scrub.Value = 0;
            suppressScrub = false;
            UpdatePlaybackUi();
            UpdateMetrics();
        }

        private void AddModel(MotorModel model, bool enabled, double sx, double sy, double tx, double ty, double size, int seed)
        {
            if (!enabled)
                return;
            MotorRandom rng = new MotorRandom(seed);
            MovementPlan plan = MovementPlanner.Plan(new Vec2(sx, sy), new Vec2(tx, ty), size, config, 1.0, rng);
            Trajectory tr = MotorModelFactory.Build(plan, model);
            string name = MotorModelFactory.ModelName(model);
            trajectories[name] = tr;
            order.Add(name);
        }

        private Trajectory PrimaryTrajectory()
        {
            if (primary == null || !trajectories.ContainsKey(primary))
                return null;
            return trajectories[primary];
        }

        private void UpdateMetrics()
        {
            metricsList.BeginUpdate();
            metricsList.Items.Clear();

            // side-by-side comparison table
            metricsList.Items.Add("COMPARISON");
            metricsList.Items.Add(string.Format("{0,-22}{1,7}{2,8}{3,8}{4,5}", "model", "dur", "len", "peakV", "corr"));
            foreach (string name in order)
            {
                Trajectory tr = trajectories[name];
                TrajectoryMetrics m = TrajectoryMetrics.Compute(tr);
                metricsList.Items.Add(string.Format("{0,-22}{1,7:0}{2,8:0}{3,8:0.0}{4,5}",
                    ShortName(name), m.DurationMs, m.PathLength, m.PeakVelocity, m.CorrectionCount));
            }
            metricsList.Items.Add("");

            foreach (string name in order)
            {
                TrajectoryMetrics m = TrajectoryMetrics.Compute(trajectories[name]);
                metricsList.Items.Add("[" + name + "]");
                foreach (string line in m.SummaryLines())
                    metricsList.Items.Add("  " + line);
                metricsList.Items.Add("");
            }
            metricsList.EndUpdate();

            velGraph.Trajectory = PrimaryTrajectory();
            accGraph.Trajectory = PrimaryTrajectory();
            jerkGraph.Trajectory = PrimaryTrajectory();
            timeline.Trajectory = PrimaryTrajectory();
            velGraph.Invalidate();
            accGraph.Invalidate();
            jerkGraph.Invalidate();
            timeline.Invalidate();
            canvas.Invalidate();
        }

        private static string ShortName(string name)
        {
            if (name.Length <= 22)
                return name;
            return name.Substring(0, 21) + ".";
        }

        // ==========================================================
        //  Playback
        // ==========================================================
        private void StartPlayback()
        {
            if (PrimaryTrajectory() == null)
                Generate();
            if (PrimaryTrajectory() == null)
                return;
            if (playTime >= PrimaryTrajectory().DurationMs)
                playTime = 0;
            playing = true;
            playClock.Restart();
            lastTickMs = 0;
            playTimer.Start();
        }

        private void PausePlayback()
        {
            playing = false;
            playTimer.Stop();
        }

        private void RestartPlayback()
        {
            playTime = 0;
            playClock.Restart();
            lastTickMs = 0;
            UpdatePlaybackUi();
            if (playing)
                playTimer.Start();
        }

        private void PlayTick(object sender, EventArgs e)
        {
            if (!playing)
                return;
            double now = playClock.Elapsed.TotalMilliseconds;
            double dt = now - lastTickMs;
            lastTickMs = now;
            playTime += dt;
            Trajectory tr = PrimaryTrajectory();
            if (tr != null && playTime >= tr.DurationMs)
            {
                playTime = tr.DurationMs;
                PausePlayback();
            }
            UpdatePlaybackUi();
        }

        private void ScrubChanged(object sender, EventArgs e)
        {
            if (suppressScrub)
                return;
            PausePlayback();
            playTime = scrub.Value;
            UpdatePlaybackUi();
        }

        private void UpdatePlaybackUi()
        {
            canvas.PlayTime = playTime;
            velGraph.PlayTime = playTime;
            accGraph.PlayTime = playTime;
            jerkGraph.PlayTime = playTime;
            timeline.PlayTime = playTime;
            canvas.Invalidate();
            velGraph.Invalidate();
            accGraph.Invalidate();
            jerkGraph.Invalidate();
            timeline.Invalidate();
            suppressScrub = true;
            scrub.Value = Math.Min(scrub.Maximum, Math.Max(scrub.Minimum, (int)playTime));
            suppressScrub = false;
        }
    }
}
