using System;

namespace kBot
{
    public enum MotorModel
    {
        Combined,
        MinimumJerk,
        Stochastic,
        LegacyBezier,
        LegacyOrganic
    }

    public enum MotorProfileKind
    {
        Precise,
        Relaxed,
        Fast,
        Careful,
        Custom
    }

    /// <summary>
    /// A movement profile: the parameters that shape the motor behaviour.
    /// Profiles influence the underlying model (duration law, curvature, noise,
    /// corrections, overshoot), not just playback speed.
    /// </summary>
    public class MotorProfile
    {
        public string Name = "Relaxed";

        // Fitts's law: MT (s) = A + B * log2(2D / W)
        public double FittsA = 0.080;
        public double FittsB = 0.075;

        public double DurationScale = 1.0;
        public double MinDurationMs = 90;
        public double MaxDurationMs = 620;

        /// <summary>Lateral curvature amplitude as a fraction of the movement distance.</summary>
        public double Curvature = 0.040;

        /// <summary>Correlated noise amplitude as a fraction of the movement distance.</summary>
        public double Noise = 0.020;

        public double CorrectionProbability = 0.35;
        public int MaxCorrections = 2;
        public double OvershootProbability = 0.08;

        /// <summary>Share of the planned duration spent on the primary submovement.</summary>
        public double PrimaryShare = 0.65;

        private static readonly MotorProfile precise = MakePreset("Precise", 0.100, 0.100, 120, 800, 0.020, 0.010, 0.30, 2, 0.02, 0.60);
        private static readonly MotorProfile relaxed = MakePreset("Relaxed", 0.080, 0.075, 90, 620, 0.040, 0.020, 0.35, 2, 0.08, 0.65);
        private static readonly MotorProfile fast = MakePreset("Fast", 0.050, 0.060, 60, 380, 0.050, 0.025, 0.20, 1, 0.12, 0.70);
        private static readonly MotorProfile careful = MakePreset("Careful", 0.100, 0.110, 140, 900, 0.030, 0.012, 0.85, 3, 0.05, 0.55);

        private static MotorProfile MakePreset(string name, double a, double b, double minMs, double maxMs,
            double curvature, double noise, double correction, int maxCorr, double overshoot, double primaryShare)
        {
            MotorProfile p = new MotorProfile();
            p.Name = name;
            p.FittsA = a;
            p.FittsB = b;
            p.MinDurationMs = minMs;
            p.MaxDurationMs = maxMs;
            p.Curvature = curvature;
            p.Noise = noise;
            p.CorrectionProbability = correction;
            p.MaxCorrections = maxCorr;
            p.OvershootProbability = overshoot;
            p.PrimaryShare = primaryShare;
            return p;
        }

        public static MotorProfile Preset(MotorProfileKind kind)
        {
            switch (kind)
            {
                case MotorProfileKind.Precise: return precise;
                case MotorProfileKind.Fast: return fast;
                case MotorProfileKind.Careful: return careful;
                default: return relaxed;
            }
        }

        public MotorProfile Clone()
        {
            return (MotorProfile)MemberwiseClone();
        }

        public string DisplayName
        {
            get { return Name; }
        }
    }

    /// <summary>Everything the engine needs to plan and draw a movement.</summary>
    public class MotorConfig
    {
        public MotorModel Model = MotorModel.Combined;
        public MotorProfileKind Profile = MotorProfileKind.Relaxed;
        public MotorProfile CustomProfile = new MotorProfile();

        /// <summary>Sampling interval of the generated trajectory, in milliseconds.</summary>
        public double SampleMs = 10;

        /// <summary>0 = random seed, anything else = deterministic replay.</summary>
        public int Seed = 0;

        /// <summary>Assumed target diameter when the caller does not know the real target size.</summary>
        public double DefaultTargetWidth = 24;

        public MotorProfile ActiveProfile
        {
            get
            {
                if (Profile == MotorProfileKind.Custom)
                    return CustomProfile;
                return MotorProfile.Preset(Profile);
            }
        }

        public MotorConfig Clone()
        {
            MotorConfig c = (MotorConfig)MemberwiseClone();
            c.CustomProfile = CustomProfile.Clone();
            return c;
        }

        // ---------------------------------------------------------------
        //  String mapping (kept compatible with what MainForm stores)
        // ---------------------------------------------------------------
        public static MotorModel ParseModel(string s)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "minjerk":
                case "minimum jerk":
                case "min-jerk":
                    return MotorModel.MinimumJerk;
                case "stochastic":
                    return MotorModel.Stochastic;
                case "bezier":
                case "legacy bezier":
                    return MotorModel.LegacyBezier;
                case "organic":
                case "legacy organic":
                    return MotorModel.LegacyOrganic;
                default:
                    return MotorModel.Combined;
            }
        }

        public static string ModelToString(MotorModel m)
        {
            switch (m)
            {
                case MotorModel.MinimumJerk: return "minjerk";
                case MotorModel.Stochastic: return "stochastic";
                case MotorModel.LegacyBezier: return "bezier";
                case MotorModel.LegacyOrganic: return "organic";
                default: return "combined";
            }
        }

        public static MotorProfileKind ParseProfile(string s)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "precise": return MotorProfileKind.Precise;
                case "fast": return MotorProfileKind.Fast;
                case "careful": return MotorProfileKind.Careful;
                case "custom": return MotorProfileKind.Custom;
                default: return MotorProfileKind.Relaxed;
            }
        }

        public static string ProfileToString(MotorProfileKind p)
        {
            switch (p)
            {
                case MotorProfileKind.Precise: return "precise";
                case MotorProfileKind.Fast: return "fast";
                case MotorProfileKind.Careful: return "careful";
                case MotorProfileKind.Custom: return "custom";
                default: return "relaxed";
            }
        }
    }
}
