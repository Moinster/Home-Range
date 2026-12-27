using System;
using System.Collections.Generic;
using HomeRange.Flight;

namespace HomeRange.Shots
{
    /// <summary>Made-up shots for trying the range. They stay in this app and are never saved with real data.</summary>
    public static class DemoShots
    {
        static readonly Random rng = new Random();
        // club speed, smash, launch, spin: the web app's "typical" numbers
        static readonly Dictionary<string, double[]> typical = new Dictionary<string, double[]>
        {
            ["DR"] = new[] { 95, 1.45, 13, 2900 }, ["W3"] = new[] { 90, 1.43, 11.5, 3700 }, ["W5"] = new[] { 87, 1.41, 12.5, 4400 }, ["H4"] = new[] { 85, 1.38, 13, 4500 }, ["I4"] = new[] { 84, 1.35, 13, 4800 },
            ["I5"] = new[] { 82, 1.34, 14.5, 5300 }, ["I6"] = new[] { 80, 1.33, 16, 6000 }, ["I7"] = new[] { 78, 1.32, 18, 6800 }, ["I8"] = new[] { 76, 1.30, 20, 7600 }, ["I9"] = new[] { 74, 1.28, 22.5, 8300 },
            ["PW"] = new[] { 72, 1.25, 25, 9000 }, ["GW"] = new[] { 69, 1.21, 28, 9300 }, ["SW"] = new[] { 66, 1.17, 31, 9600 }, ["LW"] = new[] { 63, 1.12, 34, 9800 }, ["PT"] = new[] { 6, 1.5, 2, 100 },
            ["W4"] = new[] { 88.5, 1.42, 12, 4000 }, ["W7"] = new[] { 85, 1.40, 14, 4900 }, ["W9"] = new[] { 83, 1.38, 15.5, 5400 }, ["H2"] = new[] { 88, 1.40, 11.5, 3900 }, ["H3"] = new[] { 86.5, 1.39, 12, 4200 }, ["H5"] = new[] { 83, 1.37, 14.5, 4900 }, ["H6"] = new[] { 81, 1.36, 16, 5500 }, ["H7"] = new[] { 79, 1.34, 18, 6300 },
            ["I1"] = new[] { 88, 1.38, 10.5, 3800 }, ["I2"] = new[] { 87, 1.37, 11, 4100 }, ["I3"] = new[] { 85.5, 1.36, 12, 4400 }, ["UW"] = new[] { 70.5, 1.23, 26.5, 9150 },
        };
        static readonly Dictionary<string, double> swings = new Dictionary<string, double> { ["7:30"] = .62, ["8:00"] = .68, ["9:00"] = .78, ["10:00"] = .87, ["10:30"] = .9, ["3/4"] = .85 };
        static double Gauss() => Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());

        public static Shot Make(string club, Conditions env, bool perfect = false, string swing = null)
        {
            string id = club; club = MyBag.TypeOf(id); var t = typical.TryGetValue(club, out var v) ? v : typical["I7"];
            double full = swing != null && swings.TryGetValue(swing, out var part) ? part : 1;      // part swings in the wedge matrix
            double n = perfect ? 0 : 1, cs = t[0] * full * (1 + n * Gauss() * .025), smash = t[1] * (1 - n * Math.Abs(Gauss()) * .025), face = n * (Gauss() * 2.2 + .5), path = n * (Gauss() * 2.5 - 1);
            var launch = new LaunchData { BallSpeedMph = cs * smash, LaunchDeg = t[2] * (full < 1 ? 1.05 : 1) + n * Gauss() * 1.2, DirectionDeg = face * .78 + path * .22, SpinRpm = t[3] * (full < 1 ? .85 + full * .15 : 1) * (1 + n * Gauss() * .08), SpinAxisDeg = (face - path) * 2.2 + n * Gauss() * 1.5 };
            var r = BallFlight.Simulate(launch, env);
            return new Shot { Id = Guid.NewGuid().ToString(), Club = club, ClubId = id == club ? null : id, Device = "Demo", Ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), RestDown = r.Points[r.Points.Count - 1].Down, RestRight = r.Offline, Attack = club == "DR" ? 1 + n * Gauss() * 2 : -4 + n * Gauss() * 1.5, FaceToPath = face - path, IsDemo = true, Launch = launch, Carry = r.Carry, Total = r.Total, Offline = r.Offline, ApexFt = r.ApexFt, Descent = r.Descent, ClubSpeed = cs, Smash = smash, Path = path, Face = face, ImpactH = n * Gauss() * 7, ImpactV = n * Gauss() * 5 };
        }
    }
}
