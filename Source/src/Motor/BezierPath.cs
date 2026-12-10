using System;
using System.Collections.Generic;

namespace kBot
{
    /// <summary>
    /// Cubic Bezier geometry with minimum-jerk timing along the curve.
    /// The geometry decides the shape, the timing profile decides the dynamics -
    /// they are no longer conflated.
    /// </summary>
    public class BezierPath : MotionPath
    {
        private readonly Vec2 p0;
        private readonly Vec2 p1;
        private readonly Vec2 p2;
        private readonly Vec2 p3;
        private readonly double duration;

        public BezierPath(Vec2 delta, double durationMs, MotorRandom rng)
        {
            p0 = Vec2.Zero;
            p3 = delta;
            Vec2 normal = delta.Normalized().Perpendicular();
            double d = delta.Length;
            // Asymmetric control points: never a perfectly symmetric curve.
            double first = rng.Range(0.24, 0.40);
            double second = rng.Range(0.58, 0.80);
            double lat1 = rng.Range(-0.22, 0.22) * d;
            double lat2 = rng.Range(-0.16, 0.16) * d;
            p1 = delta * first + normal * lat1;
            p2 = delta * second + normal * lat2;
            duration = Math.Max(1.0, durationMs);
        }

        public override double Duration
        {
            get { return duration; }
        }

        public override void Evaluate(double t, out Vec2 position, out Vec2 velocity, out Vec2 acceleration, out Vec2 jerk)
        {
            double T = duration;
            double tau = t / T;
            if (tau < 0) tau = 0;
            if (tau > 1) tau = 1;

            double u, du, ddu, dddu;
            MotionMath.MinJerk(tau, out u, out du, out ddu, out dddu);

            double mu = 1 - u;
            // B(u)
            position = p0 * (mu * mu * mu) + p1 * (3 * mu * mu * u) + p2 * (3 * mu * u * u) + p3 * (u * u * u);
            // B'(u)
            Vec2 b1 = (p1 - p0) * (3 * mu * mu) + (p2 - p1) * (6 * mu * u) + (p3 - p2) * (3 * u * u);
            // B''(u)
            Vec2 b2 = (p2 - p1 * 2 + p0) * (6 * mu) + (p3 - p2 * 2 + p1) * (6 * u);
            // B'''(u)
            Vec2 b3 = (p3 - p2 * 3 + p1 * 3 - p0) * 6;

            // Chain rule with u = u(tau), tau = t / T.
            double u1 = du / T;
            double u2 = ddu / (T * T);
            double u3 = dddu / (T * T * T);

            velocity = b1 * u1;
            acceleration = b2 * (u1 * u1) + b1 * u2;
            jerk = b3 * (u1 * u1 * u1) + b2 * (3 * u1 * u2) + b1 * u3;
        }
    }
}
