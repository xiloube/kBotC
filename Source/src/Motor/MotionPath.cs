using System;
using System.Collections.Generic;

namespace kBot
{
    /// <summary>A section of a movement (primary, overshoot or corrective), for the timeline.</summary>
    public class SubmovementInfo
    {
        public string Kind;   // "primary", "overshoot", "corrective"
        public double StartMs;
        public double EndMs;
        public Vec2 From;
        public Vec2 To;

        public double Duration
        {
            get { return EndMs - StartMs; }
        }
    }

    /// <summary>
    /// A continuous movement path. Evaluate() returns the full 4D state
    /// (position, velocity, acceleration, jerk) as displacement from the start.
    /// </summary>
    public abstract class MotionPath
    {
        public abstract double Duration { get; }

        public abstract void Evaluate(double t, out Vec2 position, out Vec2 velocity, out Vec2 acceleration, out Vec2 jerk);

        /// <summary>Submovement breakdown, or null when the path is a single movement.</summary>
        public virtual List<SubmovementInfo> Segments
        {
            get { return null; }
        }
    }

    /// <summary>
    /// Minimum-jerk transport: the quintic profile 10t^3-15t^4+6t^5 minimises the
    /// integrated squared jerk. A sin^3(pi*tau) lateral component adds curvature
    /// with zero lateral position, velocity and acceleration at both ends.
    /// </summary>
    public class MinJerkPath : MotionPath
    {
        private readonly Vec2 delta;
        private readonly Vec2 lateralDir;
        private readonly double lateral;
        private readonly double duration;

        public MinJerkPath(Vec2 delta, double durationMs, double lateral)
        {
            this.delta = delta;
            this.duration = Math.Max(1.0, durationMs);
            this.lateralDir = delta.Normalized().Perpendicular();
            this.lateral = lateral;
        }

        public override double Duration
        {
            get { return duration; }
        }

        public Vec2 Delta
        {
            get { return delta; }
        }

        public override void Evaluate(double t, out Vec2 position, out Vec2 velocity, out Vec2 acceleration, out Vec2 jerk)
        {
            double T = duration;
            double tau = t / T;
            if (tau < 0) tau = 0;
            if (tau > 1) tau = 1;

            double mj, dmj, ddmj, dddmj;
            MotionMath.MinJerk(tau, out mj, out dmj, out ddmj, out dddmj);

            double lat, dlat, ddlat, dddlat;
            MotionMath.Lateral(tau, out lat, out dlat, out ddlat, out dddlat);

            position = delta * mj + lateralDir * (lateral * lat);
            velocity = delta * (dmj / T) + lateralDir * (lateral * dlat / T);
            acceleration = delta * (ddmj / (T * T)) + lateralDir * (lateral * ddlat / (T * T));
            jerk = delta * (dddmj / (T * T * T)) + lateralDir * (lateral * dddlat / (T * T * T));
        }
    }
}
