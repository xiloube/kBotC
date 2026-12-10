using System;

namespace kBot
{
    /// <summary>
    /// Correlated stochastic variation layered on top of another path.
    ///
    /// The noise is a small sum of harmonics with random phases and decreasing
    /// weights, windowed by the minimum-jerk envelope (so it vanishes with zero
    /// value, velocity and acceleration at both ends). It is band-limited -
    /// correlated over tens of milliseconds - instead of independent per-sample
    /// jitter. All derivatives are analytic.
    /// </summary>
    public class NoisePath : MotionPath
    {
        private const int Harmonics = 3;

        private readonly MotionPath inner;
        private readonly Vec2 lateralDir;
        private readonly double amplitude;
        private readonly double[] freq = new double[Harmonics];   // Hz (hand tremor / drift)
        private readonly double[] phase = new double[Harmonics];
        private readonly double[] weight = new double[Harmonics];

        public NoisePath(MotionPath inner, Vec2 direction, double amplitudePx, MotorRandom rng)
        {
            this.inner = inner;
            this.amplitude = amplitudePx;
            this.lateralDir = direction.Normalized().Perpendicular();

            double weightSum = 0;
            for (int k = 0; k < Harmonics; k++)
            {
                // Drift ~1.5-3 Hz, tremor ~5-6 Hz, fine tremor ~8-10 Hz.
                freq[k] = 1.5 + k * 3.25 + rng.Range(0, 1.5);
                phase[k] = rng.Range(0, Math.PI * 2);
                weight[k] = 1.0 / (k + 1);
                weightSum += weight[k];
            }
            for (int k = 0; k < Harmonics; k++)
                weight[k] /= weightSum;
        }

        public override double Duration
        {
            get { return inner.Duration; }
        }

        public override void Evaluate(double t, out Vec2 position, out Vec2 velocity, out Vec2 acceleration, out Vec2 jerk)
        {
            inner.Evaluate(t, out position, out velocity, out acceleration, out jerk);

            double T = inner.Duration;
            double tau = t / T;
            if (tau < 0) tau = 0;
            if (tau > 1) tau = 1;

            // Envelope: sin^3(pi*tau) - zero value, slope and second derivative at
            // both ends so the noise cannot offset the start or the target.
            double env, denv, ddenv, dddenv;
            MotionMath.Lateral(tau, out env, out denv, out ddenv, out dddenv);

            double nPos = 0;
            double nVel = 0;
            double nAcc = 0;
            double nJerk = 0;
            for (int k = 0; k < Harmonics; k++)
            {
                double w = weight[k];
                // Frequency is a property of the hand (Hz), converted to phase per
                // normalised movement time for this particular duration.
                double om = 2 * Math.PI * freq[k] * T / 1000.0;
                double ph = phase[k];
                double s = Math.Sin(om * tau + ph);
                double c = Math.Cos(om * tau + ph);

                nPos += w * s * env;
                nVel += w * (om * c * env + s * denv);
                nAcc += w * (-om * om * s * env + 2 * om * c * denv + s * ddenv);
                nJerk += w * (-om * om * om * c * env - 3 * om * om * s * denv + 3 * om * c * ddenv + s * dddenv);
            }

            Vec2 offset = lateralDir * amplitude;
            position += offset * nPos;
            velocity += offset * (nVel / T);
            acceleration += offset * (nAcc / (T * T));
            jerk += offset * (nJerk / (T * T * T));
        }
    }
}
