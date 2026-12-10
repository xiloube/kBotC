using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace kBot
{
    public class PlayOptions
    {
        public int Loops = 1;
        public bool Infinite;
        public int JitterPx;
        public int TimeJitter;
        public string MoveSpeed = "1";
        public int WarmupMs;

        // Motor-control engine selection (strings keep PlayOptions serialisable).
        public string MotorModel = "combined";
        public string MotorProfile = "relaxed";
        public double TargetWidth = 24;

        /// <summary>How often pixel waits look at the screen, in milliseconds.</summary>
        public int PixelScanMs = 50;
    }

    /// <summary>Runs a macro on a background thread (AHK's PlayMacro loop).</summary>
    public class Player
    {
        public volatile bool Abort;

        private Thread thread;
        private List<Step> steps;
        private List<Step> origin;
        private PlayOptions opts;
        private long loopStartMs;
        private volatile bool running;
        private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        private int downJX;
        private int downJY;
        private MotorEngine motor;
        private readonly Dictionary<string, int> variables = new Dictionary<string, int>();

        public event Action<int> StepStarted;

        private int repeatVersion;

        /// <summary>Increments whenever a live repeat counter changes (for UI repaints).</summary>
        public int RepeatVersion
        {
            get { return repeatVersion; }
        }
        public event Action<int, string> LoopFinished;
        public event Action<bool> Finished;

        // Live progress of the wait step that is currently pausing (1-based index).
        public volatile int ProgressStep = -1;
        public volatile int ProgressElapsed;
        public volatile int ProgressTotal;

        public bool Running
        {
            get { return running; }
        }

        public long ElapsedLoopMs
        {
            get { return clock.ElapsedMilliseconds - Interlocked.Read(ref loopStartMs); }
        }

        public void Start(List<Step> macro, PlayOptions options)
        {
            if (running)
                return;
            // deep copy so edits during playback cannot break the run
            steps = new List<Step>();
            foreach (Step s in macro)
                steps.Add(s.Clone());
            origin = macro;   // kept only to mirror live counters back into the UI
            opts = options;
            Abort = false;
            running = true;
            Interlocked.Exchange(ref loopStartMs, clock.ElapsedMilliseconds);
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.Name = "kBot player";
            thread.Start();
        }

        public void Stop()
        {
            Abort = true;
        }

        private bool Aborted()
        {
            return Abort;
        }

        /// <summary>
        /// Humanlike cursor transport. Uses the motor-control engine when
        /// selected, and falls back to the original organic mover (or when the
        /// engine throws for any reason).
        /// </summary>
        private void MoveHuman(int x, int y, double slowFactor, double targetWidth)
        {
            if (motor == null || motor.UsesLegacyOrganic)
            {
                HumanMouse.Move(x, y, slowFactor, opts.MoveSpeed, Aborted);
                return;
            }
            try
            {
                motor.MoveTo(x, y, targetWidth, opts.MoveSpeed, Aborted, slowFactor);
            }
            catch
            {
                HumanMouse.Move(x, y, slowFactor, opts.MoveSpeed, Aborted);
            }
        }

        private void Run()
        {
            Native.timeBeginPeriod(1); // 1ms timer resolution for the live pause counter
            try
            {
                int n = steps.Count;
                int loopIndex = 0;
                variables.Clear();
                motor = new MotorEngine();
                motor.Config.Model = MotorConfig.ParseModel(opts.MotorModel);
                motor.Config.Profile = MotorConfig.ParseProfile(opts.MotorProfile);
                if (opts.WarmupMs > 0)
                    SleepAbort(opts.WarmupMs);
                Interlocked.Exchange(ref loopStartMs, clock.ElapsedMilliseconds);
                while ((opts.Infinite || loopIndex < opts.Loops) && !Abort)
                {
                    loopIndex++;
                    int idx = 1;
                    List<int[]> repStack = new List<int[]>();
                    while (idx <= n && !Abort)
                    {
                        Step e = steps[idx - 1];
                        if (StepStarted != null)
                            StepStarted(idx);

                        int d = StepUtil.RandomDelayMs(e.Delay);
                        if (opts.TimeJitter > 0)
                        {
                            d += StepUtil.Rand(-opts.TimeJitter, opts.TimeJitter);
                            if (d < 0)
                                d = 0;
                        }
                        if (e.Type == "pixel" || e.Type == "ifimg" || e.Type == "findimg")
                            d = 0;
                        if (idx == 1 && loopIndex == 1)
                            d = 0;
                        bool isDelay = e.Type == "delay";
                        if (d > 0 && !isDelay)
                            SleepAbort(d);
                        if (Abort)
                            break;

                        int reps = StepUtil.StepRepeat(e);
                        if (isDelay)
                        {
                            // Counted pause: the step list shows Pause (elapsed / total).
                            long total = d;
                            int extra = reps - 1;
                            if (extra > 0)
                                total += (long)Math.Round((double)extra * StepUtil.RandomDelayMs(e.Delay));
                            if (total > 0)
                                SleepProgress((int)total, idx);
                        }
                        else
                        {
                            bool countReps = reps > 1 && e.Type != "repeat_start" && e.Type != "repeat_end";
                            for (int r = 0; r < reps && !Abort; r++)
                            {
                                if (countReps)
                                    SetLiveRepeat(idx, r + 1, reps);
                                PlayEvent(e);
                            }
                        }

                        // repeat blocks
                        if (e.Type == "repeat_start")
                        {
                            // reps is this pass's random loop count - reuse it so
                            // the shown total is exactly what the block will run.
                            SetLiveRepeat(idx, 1, reps);
                            repStack.Add(new int[] { idx, reps - 1, reps });
                        }
                        else if (e.Type == "repeat_end")
                        {
                            if (repStack.Count > 0)
                            {
                                int top = repStack.Count - 1;
                                if (repStack[top][1] > 0)
                                {
                                    repStack[top][1]--;
                                    SetLiveRepeat(repStack[top][0],
                                        repStack[top][2] - repStack[top][1], repStack[top][2]);
                                    idx = repStack[top][0] + 1;
                                    continue;
                                }
                                repStack.RemoveAt(top);
                            }
                        }

                        // conditional image blocks
                        if (e.Type == "ifimg")
                        {
                            Point hit;
                            Size tplSize;
                            if (WaitForImage(e, out hit, out tplSize))
                            {
                                variables["found.x"] = hit.X;
                                variables["found.y"] = hit.Y;
                                variables["found.w"] = tplSize.Width;
                                variables["found.h"] = tplSize.Height;
                            }
                            else
                            {
                                int alt = FindBlockBoundary(idx, true);
                                idx = alt > 0 ? alt + 1 : n + 1;
                                continue;
                            }
                        }
                        else if (e.Type == "else")
                        {
                            int end = FindBlockBoundary(idx, false);
                            idx = end > 0 ? end + 1 : n + 1;
                            continue;
                        }
                        idx++;
                    }

                    string text = StepUtil.FormatMs(ElapsedLoopMs);
                    if (LoopFinished != null)
                        LoopFinished(loopIndex, text);
                    Interlocked.Exchange(ref loopStartMs, clock.ElapsedMilliseconds);
                }
            }
            finally
            {
                running = false;
                ProgressStep = -1;
                Native.timeEndPeriod(1);
                if (Finished != null)
                    Finished(Abort);
            }
        }

        private void PlayEvent(Step e)
        {
            switch (e.Type)
            {
                case "move":
                    InputSender.MoveTo(e.X, e.Y);
                    break;

                case "mdown":
                    {
                        downJX = 0;
                        downJY = 0;
                        if (opts.JitterPx > 0)
                        {
                            downJX = StepUtil.Rand(-opts.JitterPx, opts.JitterPx);
                            downJY = StepUtil.Rand(-opts.JitterPx, opts.JitterPx);
                        }
                        int mx = e.X + downJX;
                        int my = e.Y + downJY;
                        MoveHuman(mx, my, 1.0, opts.TargetWidth);
                        InputSender.MouseDown(e.Key);
                        break;
                    }

                case "mup":
                    {
                        int mx = e.X + downJX;
                        int my = e.Y + downJY;
                        Native.POINT p;
                        Native.GetCursorPos(out p);
                        int ddx = mx - p.X;
                        int ddy = my - p.Y;
                        if (Math.Sqrt((double)ddx * ddx + (double)ddy * ddy) > 3)
                            MoveHuman(mx, my, 1.6, opts.TargetWidth); // drag: slower path while held
                        InputSender.MouseUp(e.Key);
                        downJX = 0;
                        downJY = 0;
                        break;
                    }

                case "wheelup":
                    MoveHuman(e.X, e.Y, 1.0, opts.TargetWidth);
                    InputSender.Wheel(120);
                    break;

                case "wheeldown":
                    MoveHuman(e.X, e.Y, 1.0, opts.TargetWidth);
                    InputSender.Wheel(-120);
                    break;

                case "findimg":
                    FindImageAndClick(e);
                    break;

                case "keydown":
                    InputSender.KeyDownByName(e.Key);
                    break;

                case "keyup":
                    InputSender.KeyUpByName(e.Key);
                    break;

                case "key":
                    InputSender.KeyPressByName(e.Key);
                    break;

                case "text":
                    InputSender.TypeText(ExpandVariables(e.Key));
                    break;

                case "click":
                    {
                        int tx = e.X;
                        int ty = e.Y;
                        if (e.X2 > e.X && e.Y2 > e.Y)
                        {
                            tx = StepUtil.Rand(e.X, e.X2);
                            ty = StepUtil.Rand(e.Y, e.Y2);
                        }
                        else if (opts.JitterPx > 0)
                        {
                            tx += StepUtil.Rand(-opts.JitterPx, opts.JitterPx);
                            ty += StepUtil.Rand(-opts.JitterPx, opts.JitterPx);
                        }
                        string btn = string.IsNullOrEmpty(e.Key) ? "left" : e.Key;
                        double clickWidth = (e.X2 > e.X && e.Y2 > e.Y)
                            ? Math.Min(e.X2 - e.X, e.Y2 - e.Y)
                            : opts.TargetWidth;
                        MoveHuman(tx, ty, 1.0, clickWidth);
                        InputSender.MouseDown(btn);
                        if (!string.IsNullOrEmpty(e.Hold))
                        {
                            int hold = StepUtil.RandomDelayMs(e.Hold);
                            if (hold > 0)
                                SleepAbort(hold);
                        }
                        InputSender.MouseUp(btn);
                        break;
                    }

                case "pixel":
                    CursorTrailOverlay.Suppress();
                    try
                    {
                        WaitForPixel(e);
                    }
                    finally
                    {
                        CursorTrailOverlay.Unsuppress();
                    }
                    break;

                case "find":
                    CursorTrailOverlay.Suppress();
                    try
                    {
                        FindAndClick(e);
                    }
                    finally
                    {
                        CursorTrailOverlay.Unsuppress();
                    }
                    break;
            }
        }

        private void WaitForPixel(Step e)
        {
            string target = StepUtil.NormalizeColor(e.Key);
            int timeout = StepUtil.RandomDelayMs(e.Delay);
            if (timeout <= 0)
                timeout = 5000;
            int scan = opts.PixelScanMs;
            if (scan < 5)
                scan = 5;
            if (scan > 2000)
                scan = 2000;
            long start = clock.ElapsedMilliseconds;

            if (e.X2 > e.X && e.Y2 > e.Y)
            {
                Rectangle r = new Rectangle(e.X, e.Y, e.X2 - e.X, e.Y2 - e.Y);
                while (!Abort)
                {
                    Point found;
                    if (ScreenSearch.FindColor(r, target, 16, out found))
                        return;
                    if (clock.ElapsedMilliseconds - start >= timeout)
                        return;
                    SleepAbort(scan);
                }
                return;
            }

            while (!Abort)
            {
                if (ScreenSearch.GetHexAt(e.X, e.Y) == target)
                    return;
                if (clock.ElapsedMilliseconds - start >= timeout)
                    return;
                SleepAbort(scan);
            }
        }

        private void FindAndClick(Step e)
        {
            string target = StepUtil.NormalizeColor(e.Key);
            if (!StepUtil.IsHexColor(target))
                return;
            int timeout = StepUtil.RandomDelayMs(e.Delay);
            if (timeout <= 0)
                timeout = 3000;
            if (e.X2 <= e.X || e.Y2 <= e.Y)
                return;
            Rectangle r = new Rectangle(e.X, e.Y, e.X2 - e.X, e.Y2 - e.Y);
            long start = clock.ElapsedMilliseconds;
            while (!Abort && clock.ElapsedMilliseconds - start <= timeout)
            {
                Point found;
                if (ScreenSearch.FindColor(r, target, 16, out found))
                {
                    MoveHuman(found.X, found.Y, 1.0, Math.Min(e.X2 - e.X, e.Y2 - e.Y));
                    InputSender.MouseDown("left");
                    if (!string.IsNullOrEmpty(e.Hold))
                    {
                        int hold = StepUtil.RandomDelayMs(e.Hold);
                        if (hold > 0)
                            SleepAbort(hold);
                    }
                    InputSender.MouseUp("left");
                    return;
                }
                SleepAbort(100);
            }
        }

        // ==========================================================
        //  Image steps and conditional blocks
        // ==========================================================
        private static Rectangle ImageRoi(Step e)
        {
            if (e.X2 > e.X && e.Y2 > e.Y)
                return new Rectangle(e.X, e.Y, e.X2 - e.X, e.Y2 - e.Y);
            return SystemInformation.VirtualScreen;
        }

        /// <summary>
        /// Searches the ROI for the step's template. delay is the timeout in ms
        /// (0 = a single look). Returns the top-left corner of the match.
        /// </summary>
        private bool WaitForImage(Step e, out Point hit, out Size tplSize)
        {
            hit = Point.Empty;
            tplSize = Size.Empty;
            Bitmap tpl;
            int threshold;
            if (!ImageStep.TryDecode(e.Key, out tpl, out threshold))
                return false;
            CursorTrailOverlay.Suppress();
            try
            {
                tplSize = tpl.Size;
                Rectangle roi = ImageRoi(e);
                int timeout = StepUtil.RandomDelayMs(e.Delay);
                int scan = opts.PixelScanMs;
                if (scan < 5) scan = 5;
                if (scan > 2000) scan = 2000;
                long start = clock.ElapsedMilliseconds;
                while (!Abort)
                {
                    using (Bitmap hay = ScreenSearch.Capture(roi))
                    {
                        int fx, fy;
                        if (ImageSearch.Find(hay, tpl, threshold, out fx, out fy))
                        {
                            hit = new Point(roi.X + fx, roi.Y + fy);
                            return true;
                        }
                    }
                    if (timeout <= 0)
                        return false;
                    if (clock.ElapsedMilliseconds - start >= timeout)
                        return false;
                    SleepAbort(scan);
                }
                return false;
            }
            finally
            {
                CursorTrailOverlay.Unsuppress();
                tpl.Dispose();
            }
        }

        private Point OffsetPoint(Point topLeft, Size size, string spec)
        {
            spec = (spec ?? "").Trim().ToLowerInvariant();
            if (spec == "tl")
                return topLeft;
            int comma = spec.IndexOf(',');
            if (comma > 0)
            {
                int dx, dy;
                if (int.TryParse(spec.Substring(0, comma), out dx) && int.TryParse(spec.Substring(comma + 1), out dy))
                    return new Point(topLeft.X + dx, topLeft.Y + dy);
            }
            // default: centre of the found image
            return new Point(topLeft.X + size.Width / 2, topLeft.Y + size.Height / 2);
        }

        private void FindImageAndClick(Step e)
        {
            Point hit;
            Size tplSize;
            if (!WaitForImage(e, out hit, out tplSize))
                return;
            variables["found.x"] = hit.X;
            variables["found.y"] = hit.Y;
            variables["found.w"] = tplSize.Width;
            variables["found.h"] = tplSize.Height;
            Point click = OffsetPoint(hit, tplSize, e.Hold);
            MoveHuman(click.X, click.Y, 1.0, opts.TargetWidth);
            InputSender.MouseDown("left");
            InputSender.MouseUp("left");
        }

        /// <summary>Index of the matching else / endif for the block starting at fromIdx (1-based, -1 if none).</summary>
        private int FindBlockBoundary(int fromIdx, bool wantElse)
        {
            int depth = 1;
            for (int i = fromIdx + 1; i <= steps.Count; i++)
            {
                string tp = steps[i - 1].Type;
                if (tp == "ifimg")
                {
                    depth++;
                }
                else if (tp == "endif")
                {
                    depth--;
                    if (depth == 0)
                        return i;
                }
                else if (tp == "else" && depth == 1 && wantElse)
                {
                    return i;
                }
            }
            return -1;
        }

        private string ExpandVariables(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0)
                return text;
            foreach (KeyValuePair<string, int> kv in variables)
                text = text.Replace("{" + kv.Key + "}", kv.Value.ToString());
            return text;
        }

        /// <summary>
        /// Publishes a live repeat counter on the working copy and on the
        /// matching UI step (the run uses clones, the list shows the originals).
        /// </summary>
        private void SetLiveRepeat(int oneBasedIndex, int current, int total)
        {
            int i = oneBasedIndex - 1;
            if (i >= 0 && i < steps.Count)
            {
                steps[i].LiveRepeatCurrent = current;
                steps[i].LiveRepeatTotal = total;
            }
            List<Step> o = origin;
            if (o != null && i >= 0 && i < o.Count)
            {
                o[i].LiveRepeatCurrent = current;
                o[i].LiveRepeatTotal = total;
            }
            Interlocked.Increment(ref repeatVersion);
        }

        private void SleepAbort(int ms)
        {
            long end = clock.ElapsedMilliseconds + ms;
            while (!Abort)
            {
                long remaining = end - clock.ElapsedMilliseconds;
                if (remaining <= 0)
                    return;
                Thread.Sleep((int)Math.Min(15, remaining));
            }
        }

        /// <summary>Abortable wait that publishes its progress for the live pause counter.</summary>
        private void SleepProgress(int ms, int stepIndex)
        {
            long start = clock.ElapsedMilliseconds;
            long end = start + ms;
            ProgressStep = stepIndex;
            ProgressTotal = ms;
            ProgressElapsed = 0;
            int last = -1;
            while (!Abort)
            {
                long elapsed = clock.ElapsedMilliseconds - start;
                if (elapsed > ms)
                    elapsed = ms;
                if (elapsed != last)
                {
                    last = (int)elapsed;
                    ProgressElapsed = (int)elapsed;
                }
                if (elapsed >= ms)
                    break;
                Thread.Sleep(1);
            }
            ProgressElapsed = ms;
            ProgressStep = -1;
        }
    }
}
