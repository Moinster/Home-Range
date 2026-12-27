using System;
using System.Collections.Generic;
using System.Linq;

namespace HomeRange.Shots
{
    /// <summary>A number that can be averaged and compared. Same list as the web app's stats.js.</summary>
    public class Metric
    {
        public string Key, Label, Unit; public int Dp; public Func<Reading, double?> Get;
        static Metric M(string k, string l, string u, int dp, Func<Reading, double?> g) => new Metric { Key = k, Label = l, Unit = u, Dp = dp, Get = g };
        public static readonly Metric[] All =
        {
            M("carry", "Carry", "yd", 1, s => s.Carry), M("total", "Total", "yd", 1, s => s.Total), M("offline", "Offline", "yd", 1, s => s.Offline),
            M("ballSpeed", "Ball speed", "mph", 1, s => s.Launch.BallSpeedMph), M("clubSpeed", "Club speed", "mph", 1, s => s.ClubSpeed), M("smash", "Smash", "", 2, s => s.Smash),
            M("vla", "Launch", "°", 1, s => s.Launch.LaunchDeg), M("hla", "Direction", "°", 1, s => s.Launch.DirectionDeg), M("spin", "Spin", "rpm", 0, s => s.Launch.SpinRpm), M("spinAxis", "Spin axis", "°", 1, s => s.Launch.SpinAxisDeg),
            M("apex", "Apex", "ft", 0, s => s.ApexFt), M("descent", "Descent", "°", 1, s => s.Descent), M("aoa", "Attack angle", "°", 1, s => s.Attack), M("path", "Club path", "°", 1, s => s.Path), M("face", "Face to target", "°", 1, s => s.Face), M("faceToPath", "Face to path", "°", 1, s => s.FaceToPath),
        };
        public static Metric Of(string key) => All.First(m => m.Key == key);
        public Summary Over(IEnumerable<Reading> shots) => Summary.Of(shots.Select(Get));
    }

    public class Summary
    {
        public double? Avg, Sd, Min, Max; public int N;
        public static Summary Of(IEnumerable<double?> values)
        {
            var v = values.Where(x => x.HasValue && !double.IsNaN(x.Value) && !double.IsInfinity(x.Value)).Select(x => x.Value).ToArray(); var s = new Summary { N = v.Length }; if (v.Length == 0) return s;
            double m = v.Sum() / v.Length; s.Avg = m; s.Min = v.Min(); s.Max = v.Max(); if (v.Length > 1) s.Sd = Math.Sqrt(v.Sum(x => (x - m) * (x - m)) / (v.Length - 1)); return s;
        }
        public static string Fmt(double? v, int dp = 1, bool sign = false)
        {
            if (v == null || double.IsNaN(v.Value)) return "—"; string t = v.Value.ToString(dp == 0 ? "#,0" : "F" + dp); if (t.StartsWith("-") && t.Trim('-', '0', '.') == "") t = t.Substring(1); return sign && v > 0 ? "+" + t : t;
        }
    }
}
