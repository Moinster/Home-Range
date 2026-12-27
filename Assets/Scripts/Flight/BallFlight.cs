using System;
using System.Collections.Generic;

namespace HomeRange.Flight
{
    public struct LaunchData { public double BallSpeedMph, LaunchDeg, DirectionDeg, SpinRpm, SpinAxisDeg; }
    public struct Conditions
    {
        public double AltitudeFt, TemperatureF, Firmness;
        /// <summary>Miles an hour at flag height and above: pushing the ball toward the target, and to the right.</summary>
        public double WindDown, WindRight;
        /// <summary>For shots that a poor lie took spin off: the run grows bit by bit as spin drops, not all at once at 4,500 rpm. Off, everything matches the web app.</summary>
        public bool SoftRoll;
        public static Conditions Default => new Conditions { AltitudeFt = 600, TemperatureF = 70, Firmness = 1 };
    }
    /// <summary>Yards. Down = toward the target, Up = height, Right = right of the target line.</summary>
    public struct FlightPoint { public double T, Down, Up, Right; }

    public class FlightResult
    {
        public List<FlightPoint> Points = new List<FlightPoint>();
        public double Carry, Total, CarryOffline, Offline, ApexFt, Descent, FlightTime;
        public int LandingIndex;
        public double Roll, RollDown, RollRight, LandSpeed, Steep;      // yards of run on a flat fairway and which way it goes; for courses with real ground
    }

    /// <summary>
    /// Ball flight, ported line for line from the web app's physics.js so both apps agree on every number.
    /// No Unity types in here: it can be tested and reused on its own.
    /// </summary>
    public static class BallFlight
    {
        const double MphToMs = 0.44704, MToYd = 1.0936133, G = 9.81, Mass = 0.04593, Radius = 0.021335, Deg = Math.PI / 180;
        const double Cd0 = 0.212, Cd1 = 0.113, CdLow = 0.42, Cl0 = 0.033, Cl1 = 1.4, Cl2 = 1.19, ClMax = 0.264, SpinDecay = 25;

        public static double AirDensity(Conditions c)
        {
            double h = c.AltitudeFt * 0.3048, t = (c.TemperatureF - 32) * 5 / 9 + 273.15;
            return 101325 * Math.Pow(1 - 2.25577e-5 * h, 5.25588) / (287.05 * t);
        }

        public static FlightResult Simulate(LaunchData shot, Conditions env, double dt = 0.01, Func<double, double, double> ground = null)
        {
            double speed = shot.BallSpeedMph * MphToMs, vla = shot.LaunchDeg * Deg, hla = shot.DirectionDeg * Deg, axis = shot.SpinAxisDeg * Deg;
            double omega = shot.SpinRpm * 2 * Math.PI / 60;
            double sy = -Math.Sin(axis), sz = Math.Cos(axis);
            double px = 0, py = 0, pz = 0;
            double vx = speed * Math.Cos(vla) * Math.Cos(hla), vy = speed * Math.Sin(vla), vz = speed * Math.Cos(vla) * Math.Sin(hla);
            var r = new FlightResult();
            r.Points.Add(new FlightPoint());
            bool windy = env.WindDown != 0 || env.WindRight != 0; double t = 0, apex = 0, k = 0.5 * AirDensity(env) * Math.PI * Radius * Radius / Mass;

            while (t < 20)
            {
                // The ball feels the air, not the ground: with no wind these are simply its own speeds
                double gx = vx, gz = vz, gust = windy ? MphToMs * Math.Max(.45, Math.Min(1.3, Math.Pow(Math.Max(.05, py) / 10, .16))) : 0; if (windy) { vx -= env.WindDown * gust; vz -= env.WindRight * gust; }
                double vm = Math.Sqrt(vx * vx + vy * vy + vz * vz); if (vm == 0) vm = 1e-6;
                double s = Radius * omega / vm;
                double cd = (vm < 35 ? CdLow : Cd0) + Cd1 * s;
                double cl = Math.Max(0, Math.Min(ClMax, Cl0 + Cl1 * s - Cl2 * s * s));
                double lx = sy * vz - sz * vy, ly = sz * vx, lz = -sy * vx;
                double lm = Math.Sqrt(lx * lx + ly * ly + lz * lz); if (lm == 0) lm = 1e-6;
                double ax = -k * cd * vm * vx + k * cl * vm * vm * (lx / lm);
                double ay = -k * cd * vm * vy + k * cl * vm * vm * (ly / lm) - G;
                double az = -k * cd * vm * vz + k * cl * vm * vm * (lz / lm);
                vx = gx; vz = gz;
                double nx = px + vx * dt, ny = py + vy * dt, nz = pz + vz * dt;
                vx += ax * dt; vy += ay * dt; vz += az * dt;
                omega *= Math.Exp(-dt / SpinDecay);
                t += dt;
                double g0 = ground == null ? 0 : ground(px, pz), g1 = ground == null ? 0 : ground(nx, nz);      // height of the ground, metres above the ball's start
                if (ny < g1 && t > 0.05)
                {
                    double f = Math.Max(0, Math.Min(1, (py - g0) / ((py - g0) - (ny - g1))));
                    px += (nx - px) * f; pz += (nz - pz) * f; py = ground == null ? 0 : ground(px, pz);
                    r.Points.Add(new FlightPoint { T = t, Down = px * MToYd, Up = py * MToYd, Right = pz * MToYd });
                    break;
                }
                px = nx; py = ny; pz = nz;
                apex = Math.Max(apex, py);
                r.Points.Add(new FlightPoint { T = t, Down = px * MToYd, Up = py * MToYd, Right = pz * MToYd });
            }
            r.LandingIndex = r.Points.Count - 1;

            double vh = Math.Sqrt(vx * vx + vz * vz), landSpeed = Math.Sqrt(vx * vx + vy * vy + vz * vz);
            double descent = Math.Atan2(-vy, vh) / Deg, spinRpm = omega * 60 / (2 * Math.PI);
            double steep = Math.Min(1, Math.Max(0, (descent - 25) / 30)), spinCheck = Math.Min(1, spinRpm / 9000);
            double rollFactor = Math.Max(0, 2.4 * (1 - steep) - 0.6 * spinCheck) * (spinRpm > 4500 ? 0.35 : env.SoftRoll ? Math.Min(1, 0.35 + (4500 - spinRpm) / 1500 * 0.65) : 1);
            double roll = vh * MToYd * rollFactor - (spinRpm > 8000 && descent > 45 ? 1.5 : 0);
            roll = Math.Max(-2, roll * env.Firmness);
            double dx = vh > 0 ? vx / vh : 1, dz = vh > 0 ? vz / vh : 0;
            r.Roll = roll; r.RollDown = dx; r.RollRight = dz; r.LandSpeed = landSpeed; r.Steep = steep;
            double rollTime = Math.Max(0.4, Math.Abs(roll) / 6);
            const int n = 30;
            for (int i = 1; i <= n; i++)
            {
                double f = i / (double)n, ease = 1 - (1 - f) * (1 - f);
                double bounce = i < n / 2 ? Math.Abs(Math.Sin(f * 2 * Math.PI)) * Math.Min(3, landSpeed * 0.06) * (1 - steep * 0.6) * (1 - f * 2) : 0;
                r.Points.Add(new FlightPoint { T = t + rollTime * f, Down = px * MToYd + dx * roll * ease, Up = Math.Max(0, bounce), Right = pz * MToYd + dz * roll * ease });
            }
            var end = r.Points[r.Points.Count - 1];
            r.Carry = Math.Sqrt(px * px + pz * pz) * MToYd;
            r.Total = Math.Sqrt(end.Down * end.Down + end.Right * end.Right);
            r.CarryOffline = pz * MToYd; r.Offline = end.Right;
            r.ApexFt = apex * MToYd * 3; r.Descent = descent; r.FlightTime = t;
            return r;
        }
    }
}
