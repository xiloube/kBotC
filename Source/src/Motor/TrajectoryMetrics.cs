using System;
using System.Collections.Generic;

namespace kBot
{
    /// <summary>
    /// Mathematical validation of a generated trajectory: continuity of the four
    /// dimensions, peak / average values, curvature and plausibility warnings.
    /// </summary>
    public class TrajectoryMetrics
    {
        public double DurationMs;
        public double PathLength;
        public double DirectDistance;
        public double CurvatureRatio;
        public double PeakVelocity;
        public double AverageVelocity;
        public double PeakAcceleration;
        public double PeakJerk;
        public int CorrectionCount;
        public int PointCount;
        public double StartError;
        public double EndError;
        public bool Valid = true;
        public List<string> Warnings = new List<string>();

        public static TrajectoryMetrics Compute(Trajectory traj)
        {
            TrajectoryMetrics m = new TrajectoryMetrics();
            List<TrajectoryPoint> pts = traj.Points;
            m.PointCount = pts.Count;
            m.DurationMs = traj.DurationMs;
            m.CorrectionCount = traj.CorrectionCount;
            if (pts.Count == 0)
            {
                m.Valid = false;
                m.Warnings.Add("empty trajectory");
                return m;
            }

            m.DirectDistance = (traj.Plan.Target - traj.Plan.Start).Length;

            // ---- pass 1: finiteness, peaks, path length ----
            for (int i = 0; i < pts.Count; i++)
            {
                TrajectoryPoint p = pts[i];
                if (!p.Position.IsFinite() || !p.Velocity.IsFinite() || !p.Acceleration.IsFinite() || !p.Jerk.IsFinite())
                {
                    m.Valid = false;
                    m.Warnings.Add(string.Format("non-finite state at sample {0} (t={1:0}ms)", i, p.Time));
                    return m;
                }
                m.PeakVelocity = Math.Max(m.PeakVelocity, p.Speed);
                m.PeakAcceleration = Math.Max(m.PeakAcceleration, p.AccelerationMagnitude);
                m.PeakJerk = Math.Max(m.PeakJerk, p.JerkMagnitude);
                if (i == 0)
                {
                    m.StartError = (p.Position - traj.Plan.Start).Length;
                    continue;
                }
                TrajectoryPoint prev = pts[i - 1];
                m.PathLength += (p.Position - prev.Position).Length;
            }

            // ---- pass 2: continuity with global bounds ----
            // Position, velocity and acceleration are continuous by construction;
            // jerk may jump at submovement boundaries, so it bounds the checks.
            double maxV = Math.Max(1e-9, m.PeakVelocity);
            double maxA = Math.Max(1e-9, m.PeakAcceleration);
            double maxJ = Math.Max(1e-9, m.PeakJerk);
            for (int i = 1; i < pts.Count; i++)
            {
                TrajectoryPoint p = pts[i];
                TrajectoryPoint prev = pts[i - 1];
                double dt = p.Time - prev.Time;
                if (dt <= 0)
                {
                    m.Valid = false;
                    m.Warnings.Add(string.Format("non-monotonic time at sample {0}", i));
                    continue;
                }
                double step = (p.Position - prev.Position).Length;
                double dv = (p.Velocity - prev.Velocity).Length;
                double da = (p.Acceleration - prev.Acceleration).Length;

                if (step > maxV * dt * 2.0 + 1.0)
                    Warn(m, string.Format("position jump at t={0:0}ms ({1:0.00}px in {2:0.0}ms)", p.Time, step, dt));
                if (dv > maxA * dt * 2.0 + 1e-6)
                    Warn(m, string.Format("velocity discontinuity at t={0:0}ms (dv={1:0.0000})", p.Time, dv));
                if (da > maxJ * dt * 2.0 + 1e-6)
                    Warn(m, string.Format("acceleration discontinuity at t={0:0}ms (da={1:0.0000})", p.Time, da));
            }

            TrajectoryPoint last = pts[pts.Count - 1];
            m.EndError = (last.Position - traj.Plan.Target).Length;
            m.CurvatureRatio = m.PathLength / Math.Max(1.0, m.DirectDistance);
            m.AverageVelocity = m.PathLength / Math.Max(1.0, traj.DurationMs);

            // ---- plausibility: compare against the natural scale of each phase ----
            double d = Math.Max(1.0, m.DirectDistance);
            double t = Math.Max(1.0, traj.DurationMs);
            double expectedPeakVel = 2.0 * d / t;       // ~1.875 for min-jerk
            double expectedPeakAcc = 6.5 * d / (t * t);
            double expectedPeakJerk = 70.0 * d / (t * t * t);
            // Corrective submovements are short and fast on purpose: their own
            // min-jerk scale legitimately exceeds the whole-movement scale.
            foreach (SubmovementInfo seg in traj.Submovements)
            {
                double sd = (seg.To - seg.From).Length;
                double st = Math.Max(1.0, seg.Duration);
                expectedPeakAcc = Math.Max(expectedPeakAcc, 7.0 * sd / (st * st));
                expectedPeakJerk = Math.Max(expectedPeakJerk, 70.0 * sd / (st * st * st));
            }

            if (m.StartError > 1.5)
                Warn(m, string.Format("start offset {0:0.00}px", m.StartError));
            if (m.EndError > 1.5)
                Warn(m, string.Format("end offset {0:0.00}px", m.EndError));
            if (m.PeakVelocity > expectedPeakVel * 4)
                Warn(m, string.Format("unrealistic peak velocity {0:0.000} (expected ~{1:0.000})", m.PeakVelocity, expectedPeakVel));
            if (m.PeakAcceleration > expectedPeakAcc * 3)
                Warn(m, string.Format("unrealistic peak acceleration {0:0.0000} (expected ~{1:0.0000})", m.PeakAcceleration, expectedPeakAcc));
            if (m.PeakJerk > expectedPeakJerk * 6)
                Warn(m, string.Format("excessive jerk {0:0.00000} (expected ~{1:0.00000})", m.PeakJerk, expectedPeakJerk));
            if (m.CurvatureRatio > 1.6)
                Warn(m, string.Format("path is {0:0.00}x longer than the direct line", m.CurvatureRatio));

            return m;
        }

        private static void Warn(TrajectoryMetrics m, string text)
        {
            if (m.Warnings.Count < 12)
                m.Warnings.Add(text);
        }

        public List<string> SummaryLines()
        {
            List<string> lines = new List<string>();
            lines.Add(string.Format("duration   {0:0.0} ms", DurationMs));
            lines.Add(string.Format("samples    {0}", PointCount));
            lines.Add(string.Format("distance   {0:0.0} px (direct {1:0.0} px)", PathLength, DirectDistance));
            lines.Add(string.Format("curvature  {0:0.000} x", CurvatureRatio));
            lines.Add(string.Format("peak speed {0:0.0000} px/ms", PeakVelocity));
            lines.Add(string.Format("avg speed  {0:0.0000} px/ms", AverageVelocity));
            lines.Add(string.Format("peak accel {0:0.00000} px/ms2", PeakAcceleration));
            lines.Add(string.Format("peak jerk  {0:0.000000} px/ms3", PeakJerk));
            lines.Add(string.Format("corrections {0}", CorrectionCount));
            lines.Add(string.Format("start err  {0:0.00} px", StartError));
            lines.Add(string.Format("end err    {0:0.00} px", EndError));
            if (!Valid)
                lines.Add("VALIDATION: INVALID");
            else if (Warnings.Count == 0)
                lines.Add("validation  OK");
            else
                lines.Add(string.Format("validation  {0} warning(s)", Warnings.Count));
            foreach (string w in Warnings)
                lines.Add("  ! " + w);
            return lines;
        }
    }
}
