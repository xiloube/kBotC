using System;
using System.Collections.Generic;

namespace kBot
{
    /// <summary>One sampled state of the movement: the four dimensions at a point in time.</summary>
    public class TrajectoryPoint
    {
        public double Time;          // ms
        public Vec2 Position;        // screen px
        public Vec2 Velocity;        // px/ms
        public Vec2 Acceleration;    // px/ms^2
        public Vec2 Jerk;            // px/ms^3

        public double Speed
        {
            get { return Velocity.Length; }
        }

        public double AccelerationMagnitude
        {
            get { return Acceleration.Length; }
        }

        public double JerkMagnitude
        {
            get { return Jerk.Length; }
        }
    }

    /// <summary>A sampled movement ready for validation, drawing or dispatch.</summary>
    public class Trajectory
    {
        public List<TrajectoryPoint> Points = new List<TrajectoryPoint>();
        public List<SubmovementInfo> Submovements = new List<SubmovementInfo>();
        public MovementPlan Plan;
        public string ModelName = "";
        public double DurationMs;

        public int CorrectionCount
        {
            get
            {
                int n = 0;
                foreach (SubmovementInfo s in Submovements)
                    if (s.Kind == "corrective")
                        n++;
                return n;
            }
        }

        /// <summary>Samples a continuous path into a time series at a fixed interval.</summary>
        public static Trajectory Sample(MovementPlan plan, MotionPath path, string modelName, double sampleMs)
        {
            Trajectory tr = new Trajectory();
            tr.Plan = plan;
            tr.ModelName = modelName;
            tr.DurationMs = path.Duration;

            double dt = Math.Max(2.0, sampleMs);
            int n = (int)Math.Ceiling(path.Duration / dt);
            Vec2 p, v, a, j;
            for (int i = 0; i <= n; i++)
            {
                double t = Math.Min(i * dt, path.Duration);
                path.Evaluate(t, out p, out v, out a, out j);
                TrajectoryPoint tp = new TrajectoryPoint();
                tp.Time = t;
                tp.Position = plan.Start + p;
                tp.Velocity = v;
                tp.Acceleration = a;
                tp.Jerk = j;
                tr.Points.Add(tp);
            }

            if (path.Segments != null)
                tr.Submovements.AddRange(path.Segments);
            return tr;
        }

        /// <summary>Interpolates the position at an arbitrary time (for playback drawing).</summary>
        public bool PositionAt(double timeMs, out Vec2 position)
        {
            position = Vec2.Zero;
            if (Points.Count == 0)
                return false;
            if (timeMs <= Points[0].Time)
            {
                position = Points[0].Position;
                return true;
            }
            for (int i = 1; i < Points.Count; i++)
            {
                if (Points[i].Time >= timeMs)
                {
                    double span = Points[i].Time - Points[i - 1].Time;
                    double f = span <= 0 ? 0 : (timeMs - Points[i - 1].Time) / span;
                    position = Points[i - 1].Position + (Points[i].Position - Points[i - 1].Position) * f;
                    return true;
                }
            }
            position = Points[Points.Count - 1].Position;
            return true;
        }
    }

    /// <summary>Assembles the motion-path pipeline for a requested model.</summary>
    public static class MotorModelFactory
    {
        public static string ModelName(MotorModel m)
        {
            switch (m)
            {
                case MotorModel.MinimumJerk: return "Minimum Jerk";
                case MotorModel.Stochastic: return "Stochastic";
                case MotorModel.LegacyBezier: return "Bezier (legacy)";
                case MotorModel.LegacyOrganic: return "Organic (legacy)";
                default: return "Combined";
            }
        }

        public static MotionPath Create(MovementPlan plan, MotorModel model)
        {
            MotorRandom rng = plan.Random;
            switch (model)
            {
                case MotorModel.LegacyBezier:
                    return new BezierPath(plan.Delta, plan.DurationMs, rng);

                case MotorModel.MinimumJerk:
                    return new MinJerkPath(plan.Delta, plan.DurationMs, plan.CurvaturePx);

                case MotorModel.Stochastic:
                    return new NoisePath(new MinJerkPath(plan.Delta, plan.DurationMs, plan.CurvaturePx), plan.Delta, plan.NoisePx, rng);

                default:
                    return new SubmovementPath(plan, rng, delegate(Vec2 d, double dur, double lat)
                    {
                        return new NoisePath(new MinJerkPath(d, dur, lat), d, plan.NoisePx, rng);
                    });
            }
        }

        public static Trajectory Build(MovementPlan plan, MotorModel model)
        {
            MotionPath path = Create(plan, model);
            return Trajectory.Sample(plan, path, ModelName(model), plan.Config.SampleMs);
        }
    }
}
