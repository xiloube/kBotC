using System;
using System.Drawing;
using System.Threading;

namespace kBot
{
    /// <summary>
    /// Organic cursor movement: a fast ballistic phase that eases out, then slow
    /// corrective movements with drifting noise and hand tremor (damped near the
    /// target), ending with a small corrective settle.
    /// </summary>
    public static class HumanMouse
    {
        public static void Move(int tx, int ty, double slowFactor, string speedSpec, Func<bool> abort)
        {
            Native.POINT p;
            Native.GetCursorPos(out p);
            int sx = p.X;
            int sy = p.Y;
            int dx = tx - sx;
            int dy = ty - sy;
            double dist = Math.Sqrt((double)dx * dx + (double)dy * dy);
            if (dist < 3)
            {
                Native.SetCursorPos(tx, ty);
                return;
            }

            int dur = StepUtil.Rand(130, 310);
            dur += (int)Math.Round(dist * 0.45);
            double spd = StepUtil.RandomFloatRange(speedSpec, 1.0);
            if (spd <= 0)
                spd = 1;
            dur = (int)Math.Round(dur * slowFactor * spd);
            int steps = (int)Math.Round(dur / 11.0);
            if (steps < 10)
                steps = 10;

            double nx = 0, ny = 0, tNx = 0, tNy = 0;
            for (int i = 1; i <= steps; i++)
            {
                if (abort != null && abort())
                    return;
                double t = (double)i / steps;
                double e;
                if (t < 0.7)
                    e = 0.87 * (1 - Math.Pow(1 - t / 0.7, 2));
                else
                    e = 0.87 + 0.13 * Math.Pow((t - 0.7) / 0.3, 2);
                e += (StepUtil.Rand(-8, 8) / 1000.0) * (1 - t);
                if (e > 1) e = 1;
                if (e < 0) e = 0;
                if (i % 6 == 1)
                {
                    tNx = StepUtil.Rand(-35, 35) / 10.0;
                    tNy = StepUtil.Rand(-25, 25) / 10.0;
                }
                nx += (tNx - nx) * 0.3;
                ny += (tNy - ny) * 0.3;
                double tremorX = StepUtil.Rand(-6, 6) / 10.0;
                double tremorY = StepUtil.Rand(-6, 6) / 10.0;
                double damp = 1.0;
                if (t > 0.8)
                {
                    damp = (1 - t) * 5;
                    if (damp < 0)
                        damp = 0;
                }
                int px = (int)Math.Round(sx + dx * e + (nx + tremorX) * damp);
                int py = (int)Math.Round(sy + dy * e + (ny + tremorY) * damp);
                Native.SetCursorPos(px, py);
                Thread.Sleep(11);
            }

            int settle = StepUtil.Rand(1, 3);
            for (int i = 0; i < settle; i++)
            {
                if (abort != null && abort())
                    return;
                Native.SetCursorPos(tx + StepUtil.Rand(-1, 1), ty + StepUtil.Rand(-1, 1));
                Thread.Sleep(12);
            }
            Native.SetCursorPos(tx, ty);
        }
    }
}
