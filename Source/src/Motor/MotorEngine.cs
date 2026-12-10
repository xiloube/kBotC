using System;
using System.Diagnostics;
using System.Threading;

namespace kBot
{
    /// <summary>
    /// Runtime motor engine: plans a movement, generates the trajectory and
    /// dispatches it to the real cursor using elapsed-time scheduling.
    /// The simulation is fully separated from the event dispatching.
    /// </summary>
    public class MotorEngine
    {
        public MotorConfig Config = new MotorConfig();

        private readonly MotorRandom rng;
        private Trajectory lastTrajectory;

        public MotorEngine()
        {
            rng = new MotorRandom(Config.Seed);
        }

        public MotorEngine(int seed)
        {
            Config.Seed = seed;
            rng = new MotorRandom(seed);
        }

        public Trajectory LastTrajectory
        {
            get { return lastTrajectory; }
        }

        public bool UsesLegacyOrganic
        {
            get { return Config.Model == MotorModel.LegacyOrganic; }
        }

        /// <summary>
        /// Moves the real cursor to (tx, ty). Honours abort() between samples.
        /// durationScale stretches the movement (used for slower drags).
        /// </summary>
        public void MoveTo(int tx, int ty, double targetWidth, string moveSpeedSpec, Func<bool> abort, double durationScale)
        {
            Native.POINT pt;
            Native.GetCursorPos(out pt);
            Vec2 start = new Vec2(pt.X, pt.Y);
            Vec2 target = new Vec2(tx, ty);
            if ((target - start).Length < 2.5)
            {
                Native.SetCursorPos(tx, ty);
                return;
            }

            double speed = StepUtil.RandomFloatRange(moveSpeedSpec, 1.0);
            if (speed <= 0)
                speed = 1;
            if (durationScale <= 0)
                durationScale = 1;
            speed *= durationScale;

            MovementPlan plan = MovementPlanner.Plan(start, target, targetWidth, Config, speed, rng);
            MotionPath path = MotorModelFactory.Create(plan, Config.Model);
            Trajectory traj = Trajectory.Sample(plan, path, MotorModelFactory.ModelName(Config.Model), Config.SampleMs);
            lastTrajectory = traj;
            Dispatch(traj, abort);
        }

        public void MoveTo(int tx, int ty, double targetWidth, string moveSpeedSpec, Func<bool> abort)
        {
            MoveTo(tx, ty, targetWidth, moveSpeedSpec, abort, 1.0);
        }

        /// <summary>
        /// Sends the samples to the cursor in real time. Uses the elapsed time
        /// (not the assumption of a fixed interval): if a frame is late, stale
        /// samples are skipped instead of replayed in a burst.
        /// </summary>
        public static void Dispatch(Trajectory traj, Func<bool> abort)
        {
            Stopwatch sw = Stopwatch.StartNew();
            int i = 0;
            int n = traj.Points.Count;
            while (i < n)
            {
                if (abort != null && abort())
                    return;

                double elapsed = sw.Elapsed.TotalMilliseconds;
                TrajectoryPoint pt = traj.Points[i];
                if (pt.Time > elapsed)
                {
                    double wait = pt.Time - elapsed;
                    if (wait > 1)
                        Thread.Sleep(wait > 8 ? 8 : Math.Max(1, (int)wait));
                    continue;
                }

                // Skip everything that is already in the past.
                while (i + 1 < n && traj.Points[i + 1].Time <= elapsed)
                    i++;
                pt = traj.Points[i];
                Native.SetCursorPos((int)Math.Round(pt.Position.X), (int)Math.Round(pt.Position.Y));
                i++;
            }
            Native.SetCursorPos((int)Math.Round(traj.Plan.Target.X), (int)Math.Round(traj.Plan.Target.Y));
        }
    }
}
