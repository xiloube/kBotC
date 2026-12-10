using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using kBot;
using System.Windows.Forms;
using System.Runtime.InteropServices;

internal static class TestHarness
{
    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    private static int failures;

    private static void Check(bool cond, string what)
    {
        Console.WriteLine((cond ? "PASS " : "FAIL ") + what);
        if (!cond)
            failures++;
    }

    [STAThread]
    private static int Main()
    {
        try { SetProcessDPIAware(); } catch { }

        // ---------- MacroIO round trip ----------
        string tmp = Path.Combine(Path.GetTempPath(), "kbot-test-" + Guid.NewGuid().ToString("N") + ".kbot");
        List<Step> steps = new List<Step>();
        Step a = new Step();
        a.Type = "click"; a.X = 100; a.Y = 200; a.X2 = 150; a.Y2 = 250;
        a.Key = "left"; a.Delay = "300-800"; a.Hold = "40-80"; a.Repeat = 2; a.RepeatMax = 5;
        steps.Add(a);
        Step b = new Step();
        b.Type = "delay"; b.Delay = "500";
        steps.Add(b);
        MacroIO.Save(tmp, steps);
        List<Step> loaded = new List<Step>();
        int skipped = MacroIO.Load(tmp, loaded);
        Check(skipped == 0 && loaded.Count == 2, "save/load count");
        Check(loaded[0].Type == "click" && loaded[0].X == 100 && loaded[0].Y == 200
              && loaded[0].Delay == "300-800" && loaded[0].Repeat == 2 && loaded[0].RepeatMax == 5
              && loaded[0].Hold == "40-80" && loaded[0].X2 == 150 && loaded[0].Y2 == 250,
              "save/load fields");
        File.Delete(tmp);

        // ---------- bad lines skipped ----------
        string tmp2 = Path.Combine(Path.GetTempPath(), "kbot-test-" + Guid.NewGuid().ToString("N") + ".kbot");
        File.WriteAllText(tmp2, "click|1|2|left|100\nnot a line\nnope|1\n");
        int sk = MacroIO.Load(tmp2, loaded);
        Check(loaded.Count == 1 && sk == 2, "bad lines skipped (got " + sk + ")");
        File.Delete(tmp2);

        // ---------- StepUtil ----------
        Check(StepUtil.IsValidDelay("300-800") && !StepUtil.IsValidDelay("abc") && StepUtil.IsValidDelay("0"), "delay validation");
        Check(StepUtil.NormalizeColor("#e53935") == "E53935", "color normalize");
        Check(StepUtil.RandomDelayMs("100-100") == 100, "fixed range delay");
        bool boundsOk = true;
        for (int i = 0; i < 200; i++)
        {
            int v = StepUtil.RandomDelayMs("10-20");
            if (v < 10 || v > 20) boundsOk = false;
        }
        Check(boundsOk, "random delay bounds");
        Check(StepUtil.FormatMs(3723004) == "01:02:03:004", "FormatMs (" + StepUtil.FormatMs(3723004) + ")");
        Check(StepUtil.HexToInt("E53935") == 0xE53935, "HexToInt");

        // ---------- KeyMap ----------
        KeyDef enter = KeyMap.Get("Enter");
        Check(enter != null && enter.Vk == 0x0D, "KeyMap Enter");
        KeyDef numpadEnter = KeyMap.Resolve(0x0D, 0x1C, 1);
        Check(numpadEnter != null && numpadEnter.Name == "NumpadEnter", "Resolve numpad enter");
        KeyDef letterA = KeyMap.Resolve(0x41, 0x1E, 0);
        Check(letterA != null && letterA.Name == "a", "Resolve letter a");
        Check(KeyMap.RecordKeys.Contains("a") && !KeyMap.RecordKeys.Contains("F9") && KeyMap.SendKeys.Contains("F9"), "key lists");

        // ---------- ScreenSearch ----------
        Color c1 = ScreenSearch.GetPixelAt(10, 10);
        using (Bitmap bmp = ScreenSearch.Capture(new Rectangle(10, 10, 1, 1)))
        {
            Color c2 = bmp.GetPixel(0, 0);
            Check(c1 == c2, "GetPixelAt == Capture pixel (" + c1 + " vs " + c2 + ")");
        }
        Point found;
        bool foundOk = ScreenSearch.FindColor(new Rectangle(10, 10, 1, 1), ScreenSearch.Hex(c1), 16, out found);
        Check(foundOk && found == new Point(10, 10), "FindColor exact match");

        // ---------- Player: repeat block, timing, final position ----------
        Point original = Cursor.Position;
        List<Step> macro = new List<Step>();
        Step rs = new Step(); rs.Type = "repeat_start"; rs.Repeat = 2; rs.RepeatMax = 2; macro.Add(rs);
        Step m1 = new Step(); m1.Type = "move"; m1.X = 400; m1.Y = 400; m1.Delay = "100"; macro.Add(m1);
        Step m2 = new Step(); m2.Type = "move"; m2.X = 500; m2.Y = 400; m2.Delay = "100"; macro.Add(m2);
        Step re = new Step(); re.Type = "repeat_end"; macro.Add(re);
        Step m3 = new Step(); m3.Type = "move"; m3.X = 600; m3.Y = 400; m3.Delay = "100"; macro.Add(m3);

        Player player = new Player();
        ManualResetEvent done = new ManualResetEvent(false);
        bool abortedFlag = true;
        int startedCount = 0;
        player.StepStarted += delegate(int idx) { Interlocked.Increment(ref startedCount); };
        player.Finished += delegate(bool aborted) { abortedFlag = aborted; done.Set(); };
        PlayOptions opts = new PlayOptions();
        opts.Loops = 1;
        long t0 = Environment.TickCount;
        player.Start(macro, opts);
        bool finished = done.WaitOne(10000);
        long elapsed = Environment.TickCount - t0;
        Point end = Cursor.Position;
        Check(finished && !abortedFlag, "player finished normally");
        Check(StepDot(end, 600, 400), "repeat block final position (" + end.X + "," + end.Y + ")");
        Check(startedCount == 8, "step visit count with repeat block (" + startedCount + ")");
        Check(elapsed >= 400, "repeat block timing >= 400ms (" + elapsed + "ms)");

        // ---------- Player: abort ----------
        List<Step> longMacro = new List<Step>();
        Step first = new Step(); first.Type = "move"; first.X = Cursor.Position.X; first.Y = Cursor.Position.Y; first.Delay = "0"; longMacro.Add(first);
        Step wait = new Step(); wait.Type = "delay"; wait.Delay = "5000"; longMacro.Add(wait);
        Player p2 = new Player();
        ManualResetEvent done2 = new ManualResetEvent(false);
        bool aborted2 = false;
        p2.Finished += delegate(bool aborted) { aborted2 = aborted; done2.Set(); };
        PlayOptions o2 = new PlayOptions();
        o2.Loops = 1;
        p2.Start(longMacro, o2);
        Thread.Sleep(250);
        long t1 = Environment.TickCount;
        p2.Stop();
        bool stoppedFast = done2.WaitOne(2000);
        long stopTime = Environment.TickCount - t1;
        Check(stoppedFast && aborted2 && stopTime < 1500, "abort stops quickly (" + stopTime + "ms)");

        // restore cursor
        InputSender.MoveTo(original.X, original.Y);

        // ---------- Motor engine ----------
        TestMotor();

        // ---------- Image search / conditional blocks ----------
        TestImages();

        Console.WriteLine();
        Console.WriteLine(failures == 0 ? "ALL TESTS PASSED" : failures + " TEST(S) FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void TestMotor()
    {
        MotorConfig cfg = new MotorConfig();
        cfg.Profile = MotorProfileKind.Relaxed;
        cfg.SampleMs = 8;

        Vec2[] deltas = new Vec2[]
        {
            new Vec2(10, 0),      // very short
            new Vec2(900, 0),     // long
            new Vec2(400, 0),     // horizontal
            new Vec2(0, 400),     // vertical
            new Vec2(300, 300),   // diagonal
            new Vec2(-350, 120)   // negative direction
        };
        MotorModel[] models = new MotorModel[]
        {
            MotorModel.Combined, MotorModel.MinimumJerk, MotorModel.Stochastic, MotorModel.LegacyBezier
        };

        Vec2 start = new Vec2(120, 120);
        foreach (MotorModel model in models)
        {
            foreach (Vec2 d in deltas)
            {
                MotorRandom rng = new MotorRandom(777);
                MovementPlan plan = MovementPlanner.Plan(start, start + d, 24, cfg, 1.0, rng);
                Trajectory tr = MotorModelFactory.Build(plan, model);
                TrajectoryMetrics m = TrajectoryMetrics.Compute(tr);
                string tag = MotorModelFactory.ModelName(model) + " " + d;
                Check(m.Valid && m.Warnings.Count == 0, tag + " valid (" + string.Join("; ", m.Warnings.ToArray()) + ")");
                Check(m.StartError < 1.5 && m.EndError < 1.5, tag + " endpoints (start " + m.StartError.ToString("0.00") + ", end " + m.EndError.ToString("0.00") + ")");
                Check(tr.DurationMs > 20, tag + " duration " + tr.DurationMs.ToString("0"));
                Check(m.PathLength >= m.DirectDistance - 1 && m.PathLength <= m.DirectDistance * 2.2 + 5, tag + " path length " + m.PathLength.ToString("0.0"));
            }
        }

        // Small target must take longer than a large one (Fitts).
        double small = 0, large = 0;
        for (int i = 0; i < 20; i++)
        {
            small += MovementPlanner.Plan(Vec2.Zero, new Vec2(500, 0), 4, cfg, 1, new MotorRandom(1000 + i)).DurationMs;
            large += MovementPlanner.Plan(Vec2.Zero, new Vec2(500, 0), 120, cfg, 1, new MotorRandom(1000 + i)).DurationMs;
        }
        Check(small > large * 1.2, "Fitts: small target slower (" + (small / 20).ToString("0") + "ms vs " + (large / 20).ToString("0") + "ms)");

        // Minimum-jerk peak velocity is 1.875 * D / T.
        MinJerkPath mjp = new MinJerkPath(new Vec2(500, 0), 400, 0);
        double peak = 0;
        Vec2 p, v, a, j;
        for (int t = 0; t <= 400; t++)
        {
            mjp.Evaluate(t, out p, out v, out a, out j);
            peak = Math.Max(peak, v.Length);
        }
        double expected = 1.875 * 500.0 / 400.0;
        Check(Math.Abs(peak - expected) < expected * 0.05, "min-jerk peak velocity " + peak.ToString("0.000") + " ~ " + expected.ToString("0.000"));

        // Determinism with a fixed seed.
        Trajectory t1 = MotorModelFactory.Build(MovementPlanner.Plan(new Vec2(0, 0), new Vec2(400, 300), 24, cfg, 1, new MotorRandom(123)), MotorModel.Combined);
        Trajectory t2 = MotorModelFactory.Build(MovementPlanner.Plan(new Vec2(0, 0), new Vec2(400, 300), 24, cfg, 1, new MotorRandom(123)), MotorModel.Combined);
        bool same = t1.Points.Count == t2.Points.Count;
        if (same)
        {
            for (int i = 0; i < t1.Points.Count; i++)
            {
                if ((t1.Points[i].Position - t2.Points[i].Position).Length > 1e-9)
                {
                    same = false;
                    break;
                }
            }
        }
        Check(same, "deterministic with a fixed seed");

        // Zero-distance movement must not produce NaN.
        MovementPlan zeroPlan = MovementPlanner.Plan(new Vec2(300, 300), new Vec2(300, 300), 24, cfg, 1, new MotorRandom(5));
        Trajectory zeroTraj = MotorModelFactory.Build(zeroPlan, MotorModel.Combined);
        Check(zeroTraj.Points.Count > 1 && TrajectoryMetrics.Compute(zeroTraj).Valid, "zero-distance movement is valid");

        // Extreme durations are clamped by the profile.
        MotorProfile prof = MotorProfile.Preset(MotorProfileKind.Relaxed);
        double dMin = MovementPlanner.Plan(Vec2.Zero, new Vec2(5, 0), 500, cfg, 1, new MotorRandom(2)).DurationMs;
        double dMax = MovementPlanner.Plan(Vec2.Zero, new Vec2(1000, 0), 1, cfg, 1, new MotorRandom(2)).DurationMs;
        Check(dMin >= prof.MinDurationMs * 0.9 && dMax <= prof.MaxDurationMs * 1.1, "duration clamped (" + dMin.ToString("0") + "ms, " + dMax.ToString("0") + "ms)");

        // Interruption: a long careful move aborted after ~120 ms must return quickly.
        Point before = Cursor.Position;
        MotorEngine engine = new MotorEngine(42);
        engine.Config.Profile = MotorProfileKind.Careful;
        long t0 = Environment.TickCount;
        Func<bool> abort = delegate { return (Environment.TickCount - t0) > 120; };
        engine.MoveTo(1400, 900, 8, "1", abort, 1.0);
        long elapsed = Environment.TickCount - t0;
        Check(elapsed < 800, "interruption stops quickly (" + elapsed + "ms)");

        // Consecutive movements end at the second target.
        MotorEngine eng2 = new MotorEngine(99);
        eng2.Config.Profile = MotorProfileKind.Fast;
        eng2.MoveTo(600, 400, 24, "1", null, 1.0);
        eng2.MoveTo(650, 450, 24, "1", null, 1.0);
        Point end = Cursor.Position;
        Check(StepDot(end, 650, 450), "consecutive movements end at second target (" + end.X + "," + end.Y + ")");
        InputSender.MoveTo(before.X, before.Y);

        // Model comparison on a 500 px movement.
        Console.WriteLine();
        Console.WriteLine("MODEL COMPARISON (500 px, 24 px target, seed 777)");
        Console.WriteLine(string.Format("{0,-16}{1,8}{2,9}{3,10}{4,6}", "model", "dur(ms)", "len(px)", "peakV", "corr"));
        foreach (MotorModel model in models)
        {
            MotorRandom rng = new MotorRandom(777);
            MovementPlan plan = MovementPlanner.Plan(new Vec2(100, 100), new Vec2(600, 400), 24, cfg, 1.0, rng);
            Trajectory tr = MotorModelFactory.Build(plan, model);
            TrajectoryMetrics m = TrajectoryMetrics.Compute(tr);
            Console.WriteLine(string.Format("{0,-16}{1,8:0}{2,9:0}{3,10:0.00}{4,6}",
                MotorModelFactory.ModelName(model), m.DurationMs, m.PathLength, m.PeakVelocity, m.CorrectionCount));
        }
        Console.WriteLine();

        // Performance: 100 combined trajectories.
        Stopwatch sw = Stopwatch.StartNew();
        for (int i = 0; i < 100; i++)
        {
            MotorRandom rng = new MotorRandom(i + 1);
            MovementPlan plan = MovementPlanner.Plan(new Vec2(50, 50), new Vec2(550, 400), 24, cfg, 1, rng);
            Trajectory tr = MotorModelFactory.Build(plan, MotorModel.Combined);
            if (tr.Points.Count == 0)
                Check(false, "empty perf trajectory");
        }
        sw.Stop();
        Check(sw.ElapsedMilliseconds < 3000, "100 combined trajectories in " + sw.ElapsedMilliseconds + "ms");

        // Pixel scan interval is honoured by pixel waits.
        string actualHex = ScreenSearch.GetHexAt(10, 10);
        string missing = actualHex == "000000" ? "FFFFFF" : "000000";
        List<Step> scanMacro = new List<Step>();
        Step px = new Step();
        px.Type = "pixel";
        px.X = 10;
        px.Y = 10;
        px.Key = missing;
        px.Delay = "150";
        scanMacro.Add(px);

        Player pScan = new Player();
        ManualResetEvent scanDone = new ManualResetEvent(false);
        pScan.Finished += delegate(bool ab) { scanDone.Set(); };
        PlayOptions scanOpts = new PlayOptions();
        scanOpts.Loops = 1;
        scanOpts.PixelScanMs = 400;
        long s0 = Environment.TickCount;
        pScan.Start(scanMacro, scanOpts);
        scanDone.WaitOne(5000);
        long slowElapsed = Environment.TickCount - s0;
        Check(slowElapsed >= 350, "pixel scan interval honoured (" + slowElapsed + "ms with a 400ms scan)");

        Player pScan2 = new Player();
        ManualResetEvent scanDone2 = new ManualResetEvent(false);
        pScan2.Finished += delegate(bool ab) { scanDone2.Set(); };
        PlayOptions scanOpts2 = new PlayOptions();
        scanOpts2.Loops = 1;
        scanOpts2.PixelScanMs = 20;
        long s1 = Environment.TickCount;
        pScan2.Start(scanMacro, scanOpts2);
        scanDone2.WaitOne(5000);
        long fastElapsed = Environment.TickCount - s1;
        Check(fastElapsed < slowElapsed, "faster scan reacts sooner (" + fastElapsed + "ms vs " + slowElapsed + "ms)");

        // Live pause progress is published while a wait step runs.
        List<Step> pauseMacro = new List<Step>();
        Step lead = new Step();
        lead.Type = "move";
        lead.X = Cursor.Position.X;
        lead.Y = Cursor.Position.Y;
        lead.Delay = "0";
        pauseMacro.Add(lead);
        Step pause = new Step();
        pause.Type = "delay";
        pause.Delay = "400";
        pauseMacro.Add(pause);
        Player pPause = new Player();
        ManualResetEvent pauseDone = new ManualResetEvent(false);
        pPause.Finished += delegate(bool ab) { pauseDone.Set(); };
        PlayOptions pauseOpts = new PlayOptions();
        pauseOpts.Loops = 1;
        long ppStart = Environment.TickCount;
        pPause.Start(pauseMacro, pauseOpts);
        bool sawStep = false;
        int maxElapsed = 0;
        while (!pauseDone.WaitOne(5))
        {
            if (pPause.ProgressStep == 2)
            {
                sawStep = true;
                maxElapsed = Math.Max(maxElapsed, pPause.ProgressElapsed);
            }
            if (Environment.TickCount - ppStart > 3000)
                break;
        }
        Check(sawStep && maxElapsed >= 300, "pause progress is reported (step seen " + sawStep + ", max " + maxElapsed + "ms)");

        // Step dialog packs its rows by type instead of leaving holes.
        Step sDelay = new Step();
        sDelay.Type = "delay";
        sDelay.Delay = "100";
        Step sMove = new Step();
        sMove.Type = "move";
        sMove.Delay = "0";
        int hDelay, hMove;
        using (StepDialog d1 = new StepDialog(sDelay, 1))
            hDelay = d1.ClientSize.Height;
        using (StepDialog d2 = new StepDialog(sMove, 1))
            hMove = d2.ClientSize.Height;
        Check(hMove > hDelay + 40, "step dialog reflows by type (" + hDelay + "px delay vs " + hMove + "px move)");

        // Image step dialog: wide layout with a template preview.
        Step sImg = new Step();
        sImg.Type = "findimg";
        sImg.Delay = "0";
        using (Bitmap tb = new Bitmap(16, 12))
            sImg.Key = ImageStep.Encode(tb, 90);
        int imgWidth;
        bool hasPreview = false;
        using (StepDialog d3 = new StepDialog(sImg, 1))
        {
            imgWidth = d3.ClientSize.Width;
            foreach (Control c in d3.Controls)
            {
                PictureBox pb = c as PictureBox;
                if (pb != null && pb.Image != null)
                    hasPreview = true;
            }
        }
        Check(imgWidth > 400, "image step dialog uses the wide layout (" + imgWidth + "px)");
        Check(hasPreview, "image step dialog shows the template preview");

        // Sanity: DrawToBitmap really invokes OnPaint for our forms.
        using (PaintProbe probe = new PaintProbe())
        {
            IntPtr ph = probe.Handle;
            using (Bitmap pb = new Bitmap(120, 120))
                probe.DrawToBitmap(pb, new Rectangle(0, 0, 120, 120));
            Check(probe.Painted, "drawtobitmap invokes OnPaint");
        }

        // Motion Lab button: pulsing glow renders around the button.
        using (MainFormProbe mf = new MainFormProbe())
        {
            IntPtr handle = mf.Handle;
            Button lab = null;
            foreach (Control c in mf.Controls)
            {
                Button bn = c as Button;
                if (bn != null && bn.Text == "kBot Motion Lab")
                {
                    lab = bn;
                    break;
                }
            }
            Check(lab != null, "motion lab button exists");
            if (lab != null)
            {
                using (Bitmap bmp = new Bitmap(mf.ClientSize.Width, mf.ClientSize.Height))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Theme.Bg);
                    mf.PaintTo(g);
                    Check(mf.PaintCount > 0, "main form OnPaint invoked (" + mf.PaintCount + "x)");
                    // The halo extends ~10 design px around the button; sample just outside it.
                    int y = lab.Top + lab.Height / 2;
                    StringBuilder row = new StringBuilder();
                    for (int x = lab.Left - Theme.S(12); x <= lab.Left + Theme.S(10); x += Theme.S(2))
                        row.Append(x + ":" + bmp.GetPixel(x, y).R + " ");
                    Console.WriteLine("  button " + lab.Bounds + " row R values -> " + row);
                    Color near = bmp.GetPixel(lab.Left - Theme.S(6), y);
                    Color inner = bmp.GetPixel(lab.Left - Theme.S(2), y);
                    Check(near.R > 30 && inner.R > near.R,
                        "glow renders around the motion lab button (R " + near.R + " .. " + inner.R + ")");
                }
            }
            mf.Close();
        }
    }

    private class MainFormProbe : MainForm
    {
        public int PaintCount;

        public void PaintTo(Graphics g)
        {
            OnPaint(new PaintEventArgs(g, ClientRectangle));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            PaintCount++;
            base.OnPaint(e);
        }
    }

    private static bool StepDot(Point p, int x, int y)
    {
        return Math.Abs(p.X - x) <= 2 && Math.Abs(p.Y - y) <= 2;
    }

    private class PaintProbe : Form
    {
        public bool Painted;

        protected override void OnPaint(PaintEventArgs e)
        {
            Painted = true;
            base.OnPaint(e);
        }
    }

    private static void TestImages()
    {
        // ---- template matching ----
        using (Bitmap hay = new Bitmap(200, 150))
        {
            using (Graphics g = Graphics.FromImage(hay))
                g.Clear(Color.FromArgb(20, 30, 40));
            for (int yy = 0; yy < 18; yy++)
                for (int xx = 0; xx < 20; xx++)
                    hay.SetPixel(37 + xx, 55 + yy, Color.FromArgb((xx * 13) % 256, (yy * 17) % 256, (xx * yy * 7) % 256));

            using (Bitmap needle = hay.Clone(new Rectangle(37, 55, 20, 18), System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                int fx, fy;
                bool found = ImageSearch.Find(hay, needle, 90, out fx, out fy);
                Check(found && fx == 37 && fy == 55, "image search finds the template at " + fx + "," + fy);
            }

            using (Bitmap missing = new Bitmap(20, 18))
            {
                using (Graphics g = Graphics.FromImage(missing))
                    g.Clear(Color.Magenta);
                int fx, fy;
                Check(!ImageSearch.Find(hay, missing, 90, out fx, out fy), "image search rejects a missing template");
            }
        }

        // ---- encode / decode round trip ----
        using (Bitmap bmp = new Bitmap(12, 9))
        {
            using (Graphics g = Graphics.FromImage(bmp))
                g.Clear(Color.Orange);
            string key = ImageStep.Encode(bmp, 85);
            Bitmap dec;
            int thr;
            bool ok = ImageStep.TryDecode(key, out dec, out thr);
            Check(ok && thr == 85 && dec.Width == 12 && dec.Height == 9, "image step encode/decode");
            if (dec != null)
                dec.Dispose();
            Check(ImageStep.Describe(key).Contains("12x9"), "image step describe (" + ImageStep.Describe(key) + ")");
        }

        // ---- conditional image blocks ----
        Bitmap screenTemplate = ScreenSearch.Capture(new Rectangle(0, 0, 40, 30));
        string foundKey = ImageStep.Encode(screenTemplate, 90);
        screenTemplate.Dispose();
        Bitmap impossible = new Bitmap(30, 30);
        using (Graphics g = Graphics.FromImage(impossible))
            g.Clear(Color.FromArgb(255, 0, 255));
        string missingKey = ImageStep.Encode(impossible, 95);
        impossible.Dispose();

        long tFound = PlayMacroTimed(BuildIfMacro(foundKey, 400, 60, 0));
        Check(tFound >= 350, "if image: found branch runs (" + tFound + "ms)");

        long tElse = PlayMacroTimed(BuildIfMacro(missingKey, 400, 60, 0));
        Check(tElse >= 40 && tElse < 350, "if image: else branch runs (" + tElse + "ms)");

        long tWait = PlayMacroTimed(BuildIfMacro(missingKey, 400, 60, 300));
        Check(tWait >= 320, "if image: wait mode honours the timeout (" + tWait + "ms)");
    }

    private static List<Step> BuildIfMacro(string imageKey, int trueDelay, int elseDelay, int waitTimeout)
    {
        List<Step> m = new List<Step>();
        Step s = new Step();
        s.Type = "ifimg";
        s.X = 0;
        s.Y = 0;
        s.X2 = 60;
        s.Y2 = 40;
        s.Key = imageKey;
        s.Delay = waitTimeout.ToString();
        m.Add(s);
        Step t = new Step();
        t.Type = "delay";
        t.Delay = trueDelay.ToString();
        m.Add(t);
        Step el = new Step();
        el.Type = "else";
        m.Add(el);
        Step f = new Step();
        f.Type = "delay";
        f.Delay = elseDelay.ToString();
        m.Add(f);
        Step en = new Step();
        en.Type = "endif";
        m.Add(en);
        return m;
    }

    private static long PlayMacroTimed(List<Step> macro)
    {
        Player p = new Player();
        ManualResetEvent done = new ManualResetEvent(false);
        p.Finished += delegate(bool aborted) { done.Set(); };
        PlayOptions o = new PlayOptions();
        o.Loops = 1;
        o.PixelScanMs = 20;
        long t0 = Environment.TickCount;
        p.Start(macro, o);
        done.WaitOne(10000);
        return Environment.TickCount - t0;
    }
}

