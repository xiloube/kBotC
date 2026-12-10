using System;

namespace kBot
{
    /// <summary>Minimal 2D vector used by the motor-control engine (no external deps).</summary>
    public struct Vec2
    {
        public double X;
        public double Y;

        public Vec2(double x, double y)
        {
            X = x;
            Y = y;
        }

        public static readonly Vec2 Zero = new Vec2(0, 0);

        public double Length
        {
            get { return Math.Sqrt(X * X + Y * Y); }
        }

        public double LengthSquared
        {
            get { return X * X + Y * Y; }
        }

        public Vec2 Normalized()
        {
            double len = Length;
            if (len < 1e-9)
                return Zero;
            return new Vec2(X / len, Y / len);
        }

        /// <summary>90 degrees counter-clockwise.</summary>
        public Vec2 Perpendicular()
        {
            return new Vec2(-Y, X);
        }

        public bool IsFinite()
        {
            return !double.IsNaN(X) && !double.IsInfinity(X) && !double.IsNaN(Y) && !double.IsInfinity(Y);
        }

        public static Vec2 operator +(Vec2 a, Vec2 b)
        {
            return new Vec2(a.X + b.X, a.Y + b.Y);
        }

        public static Vec2 operator -(Vec2 a, Vec2 b)
        {
            return new Vec2(a.X - b.X, a.Y - b.Y);
        }

        public static Vec2 operator -(Vec2 a)
        {
            return new Vec2(-a.X, -a.Y);
        }

        public static Vec2 operator *(Vec2 a, double s)
        {
            return new Vec2(a.X * s, a.Y * s);
        }

        public static Vec2 operator *(double s, Vec2 a)
        {
            return new Vec2(a.X * s, a.Y * s);
        }

        public static Vec2 operator /(Vec2 a, double s)
        {
            return new Vec2(a.X / s, a.Y / s);
        }

        public static double Dot(Vec2 a, Vec2 b)
        {
            return a.X * b.X + a.Y * b.Y;
        }

        public override string ToString()
        {
            return string.Format("({0:0.0}, {1:0.0})", X, Y);
        }
    }

    /// <summary>Seeded random source so a movement can be replayed deterministically.</summary>
    public class MotorRandom
    {
        private static int instanceCounter;
        private readonly Random rng;
        private readonly object gate = new object();

        public MotorRandom(int seed)
        {
            // seed 0 means "surprise me": mix the tick count with an instance
            // counter so engines created in the same millisecond still differ.
            if (seed == 0)
                seed = Environment.TickCount ^ (System.Threading.Interlocked.Increment(ref instanceCounter) * 7919);
            rng = new Random(seed);
        }

        public double Next()
        {
            lock (gate)
            {
                return rng.NextDouble();
            }
        }

        public double Range(double lo, double hi)
        {
            return lo + (hi - lo) * Next();
        }

        public int Range(int lo, int hi)
        {
            if (hi < lo)
            {
                int t = lo;
                lo = hi;
                hi = t;
            }
            return lo + (int)(Next() * (hi - lo + 1));
        }

        public bool Chance(double p)
        {
            return Next() < p;
        }

        public double Signed()
        {
            return Next() * 2.0 - 1.0;
        }
    }

    /// <summary>Closed-form smooth profiles shared by every trajectory model.</summary>
    public static class MotionMath
    {
        /// <summary>Minimum-jerk position profile and its first three derivatives at tau in [0,1].</summary>
        public static void MinJerk(double tau, out double mj, out double dmj, out double ddmj, out double dddmj)
        {
            if (tau < 0) tau = 0;
            if (tau > 1) tau = 1;
            double t2 = tau * tau;
            double t3 = t2 * tau;
            double t4 = t3 * tau;
            double t5 = t4 * tau;
            mj = 10 * t3 - 15 * t4 + 6 * t5;
            dmj = 30 * t2 - 60 * t3 + 30 * t4;
            ddmj = 60 * tau - 180 * t2 + 120 * t3;
            dddmj = 60 - 360 * tau + 360 * t2;
        }

        /// <summary>Path curvature profile sin^3(pi*tau): zero value, slope and second derivative at both ends.</summary>
        public static void Lateral(double tau, out double lat, out double dlat, out double ddlat, out double dddlat)
        {
            if (tau < 0) tau = 0;
            if (tau > 1) tau = 1;
            double pi = Math.PI;
            double s = Math.Sin(pi * tau);
            double c = Math.Cos(pi * tau);
            lat = s * s * s;
            dlat = 3 * pi * s * s * c;
            ddlat = 3 * pi * pi * (2 * s * c * c - s * s * s);
            dddlat = 3 * pi * pi * pi * (2 * c * c * c - 7 * s * s * c);
        }

        public static double Clamp(double v, double lo, double hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }
    }
}
