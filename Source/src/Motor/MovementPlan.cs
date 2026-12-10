using System;

namespace kBot
{
    /// <summary>
    /// The plan for a single aimed movement: geometry, difficulty, duration and
    /// the behavioural parameters selected by the profile.
    /// </summary>
    public class MovementPlan
    {
        public Vec2 Start;
        public Vec2 Target;
        public Vec2 Delta;
        public double Distance;
        public Vec2 Direction;
        public Vec2 Normal;
        public double TargetWidth = 24;

        public double IndexOfDifficulty;
        public double Complexity;

        public double DurationMs;
        public double CurvaturePx;
        public double NoisePx;

        public MotorProfile Profile;
        public MotorConfig Config;
        public MotorRandom Random;

        public bool Overshoot;
        public bool Corrections;
        public int MaxCorrections;

        public string Describe()
        {
            return string.Format("distance {0:0.0}px  width {1:0.0}px  ID {2:0.00} bits  duration {3:0}ms",
                Distance, TargetWidth, IndexOfDifficulty, DurationMs);
        }
    }

    /// <summary>Builds a MovementPlan using Fitts's law plus profile parameters.</summary>
    public static class MovementPlanner
    {
        public static MovementPlan Plan(Vec2 start, Vec2 target, double targetWidth, MotorConfig cfg, double speedFactor, MotorRandom rng)
        {
            MotorProfile prof = cfg.ActiveProfile;

            MovementPlan p = new MovementPlan();
            p.Start = start;
            p.Target = target;
            p.Delta = target - start;
            p.Distance = p.Delta.Length;
            p.Direction = p.Delta.Normalized();
            p.Normal = p.Direction.Perpendicular();
            p.TargetWidth = Math.Max(2.0, targetWidth > 0 ? targetWidth : cfg.DefaultTargetWidth);
            p.Profile = prof;
            p.Config = cfg;
            p.Random = rng;

            // Fitts's law: index of difficulty in bits.
            double id = 0;
            if (p.Distance > 1)
                id = Math.Log(2.0 * p.Distance / p.TargetWidth, 2.0);
            if (id < 0)
                id = 0;
            p.IndexOfDifficulty = id;
            p.Complexity = Math.Min(1.0, id / 8.0);

            double mtSec = prof.FittsA + prof.FittsB * id;
            mtSec *= prof.DurationScale;
            if (speedFactor <= 0)
                speedFactor = 1;
            mtSec *= speedFactor;

            double durMs = mtSec * 1000.0;
            durMs = MotionMath.Clamp(durMs, prof.MinDurationMs, prof.MaxDurationMs);
            durMs *= rng.Range(0.92, 1.08);
            p.DurationMs = durMs;

            // Curvature: a small fraction of the distance, signed and varied.
            p.CurvaturePx = prof.Curvature * p.Distance * rng.Range(0.5, 1.5);
            if (rng.Chance(0.5))
                p.CurvaturePx = -p.CurvaturePx;

            // Correlated-noise amplitude.
            p.NoisePx = prof.Noise * Math.Max(8.0, p.Distance) * rng.Range(0.6, 1.4);

            p.Overshoot = rng.Chance(prof.OvershootProbability);
            p.Corrections = rng.Chance(prof.CorrectionProbability);
            p.MaxCorrections = prof.MaxCorrections;

            return p;
        }
    }
}
