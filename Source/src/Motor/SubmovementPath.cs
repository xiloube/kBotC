using System;
using System.Collections.Generic;

namespace kBot
{
    /// <summary>Creates the primary submovement path (lets models be composed).</summary>
    public delegate MotionPath PrimaryPathFactory(Vec2 delta, double durationMs, double lateral);

    /// <summary>
    /// Primary movement plus optional overshoot and corrective submovements,
    /// each generated as a real motion segment with its own duration and profile.
    /// Inspired by Woodworth's two-component model and Meyer's optimized
    /// submovement model.
    /// </summary>
    public class SubmovementPath : MotionPath
    {
        private class Segment
        {
            public MotionPath Path;
            public double Start;
            public Vec2 EndPosition;
            public SubmovementInfo Info;
        }

        private readonly List<Segment> segments = new List<Segment>();
        private readonly List<SubmovementInfo> infos = new List<SubmovementInfo>();
        private readonly double duration;
        private readonly Vec2 start;

        public SubmovementPath(MovementPlan plan, MotorRandom rng, PrimaryPathFactory primaryFactory)
        {
            start = plan.Start;
            Vec2 delta = plan.Delta;

            bool overshoot = plan.Overshoot && plan.Distance > 20 && rng.Chance(0.8);
            double primaryFraction = 1.0;
            if (overshoot)
                primaryFraction = rng.Range(1.02, 1.08);
            else if (plan.Corrections && plan.Distance > 8)
                primaryFraction = rng.Range(0.86, 0.99);
            if (plan.Distance < 8)
            {
                primaryFraction = 1.0;
                overshoot = false;
            }

            double primaryDur = plan.DurationMs * rng.Range(0.55, 0.75);
            if (primaryDur < 30)
                primaryDur = 30;
            Vec2 primaryDelta = delta * primaryFraction;
            MotionPath primary = primaryFactory(primaryDelta, primaryDur, plan.CurvaturePx);
            Add(primary, primaryDelta, overshoot ? "overshoot" : "primary");

            Vec2 pos = primaryDelta;
            Vec2 rem = delta - pos;
            int count = 0;
            double threshold = Math.Max(0.6, Math.Min(plan.TargetWidth, 40) * 0.18);
            while (rem.Length > threshold && count < plan.MaxCorrections)
            {
                count++;
                Vec2 step = rem * rng.Range(0.65, 1.0);
                double dur = MotionMath.Clamp(90 + rem.Length * 0.30, 90, 240) * rng.Range(0.85, 1.2);
                double lat = plan.CurvaturePx * 0.12 * rng.Signed();
                Add(new MinJerkPath(step, dur, lat), step, "corrective");
                pos += step;
                rem = delta - pos;
            }
            if (rem.Length > 0.3)
            {
                double dur = MotionMath.Clamp(35 + rem.Length * 0.5, 30, 90);
                Add(new MinJerkPath(rem, dur, 0), rem, "corrective");
                pos += rem;
                rem = delta - pos;
            }

            Segment last = segments[segments.Count - 1];
            duration = last.Start + last.Path.Duration;
        }

        private void Add(MotionPath path, Vec2 delta, string kind)
        {
            Segment seg = new Segment();
            seg.Path = path;
            seg.Start = segments.Count == 0 ? 0 : segments[segments.Count - 1].Start + segments[segments.Count - 1].Path.Duration;
            Vec2 prevEnd = segments.Count == 0 ? Vec2.Zero : segments[segments.Count - 1].EndPosition;
            seg.EndPosition = prevEnd + delta;
            seg.Info = new SubmovementInfo();
            seg.Info.Kind = kind;
            seg.Info.StartMs = seg.Start;
            seg.Info.EndMs = seg.Start + path.Duration;
            seg.Info.From = start + prevEnd;
            seg.Info.To = start + seg.EndPosition;
            segments.Add(seg);
            infos.Add(seg.Info);
        }

        public override double Duration
        {
            get { return duration; }
        }

        public override List<SubmovementInfo> Segments
        {
            get { return infos; }
        }

        public override void Evaluate(double t, out Vec2 position, out Vec2 velocity, out Vec2 acceleration, out Vec2 jerk)
        {
            int idx = 0;
            while (idx < segments.Count - 1 && t >= segments[idx].Start + segments[idx].Path.Duration)
                idx++;
            Segment seg = segments[idx];
            Vec2 basePos = idx == 0 ? Vec2.Zero : segments[idx - 1].EndPosition;
            double local = t - seg.Start;
            if (local < 0) local = 0;
            if (local > seg.Path.Duration) local = seg.Path.Duration;
            seg.Path.Evaluate(local, out position, out velocity, out acceleration, out jerk);
            position += basePos;
        }
    }
}
