using System;
using System.Collections.Generic;
using System.Linq;

namespace HomeRange.Shots
{
    public class Tip { public string Level, Title, Text; }

    /// <summary>Rule-based feedback, the same rules and wording as the web app's tips.js.</summary>
    public static class Tips
    {
        /// <summary>Rounds the exact value, like toFixed in the web app: 58.4999… is 58, and an average just under 5.55 is 5.5.</summary>
        public static string F(double v, int dp)
        {
            if (v == 0 || double.IsNaN(v) || double.IsInfinity(v) || Math.Abs(v) > 1e15) return v.ToString("F" + dp); long bits = BitConverter.DoubleToInt64Bits(Math.Abs(v)); int e = (int)(bits >> 52); var m = new System.Numerics.BigInteger((bits & 0xFFFFFFFFFFFFFL) | (e == 0 ? 0 : 1L << 52)); e = Math.Max(e, 1) - 1075;
            var up = m * System.Numerics.BigInteger.Pow(10, dp) * 2; var n = e >= 0 ? (up << e) / 2 : ((up + (System.Numerics.BigInteger.One << -e)) >> (1 - e)); string t = n.ToString().PadLeft(dp + 1, '0'); return (v < 0 ? "-" : "") + (dp == 0 ? t : t.Substring(0, t.Length - dp) + "." + t.Substring(t.Length - dp));
        }
        static string R(double? v) => (v ?? 0).ToString("0.##");
        public static string Curve(double axis, string handed)
        {
            bool away = axis > 0 == (handed != "LH"), big = Math.Abs(axis) > 10; return away ? (big ? "slice" : "fade") : big ? "hook" : "draw";
        }

        public static List<Tip> For(Shot shot, IEnumerable<Shot> history, string handed)
        {
            var tips = new List<Tip>(); var club = Club.Get(shot.Club); if (club == null || club.Cat == "putter") return tips;
            void Add(string level, string title, string text) => tips.Add(new Tip { Level = level, Title = title, Text = text });
            var d = shot.Launch; double spin = d.SpinRpm, vla = d.LaunchDeg;

            if (shot.Smash != null && club.Smash != null && shot.Smash < club.Smash - .06) Add("warn", "Strike quality", $"Smash factor {F(shot.Smash.Value, 2)} is below the {F(club.Smash.Value, 2)} a centred strike gives with this club. Check impact location (spray foot powder on the face) and focus on centre contact before adding speed.");
            if (club.Cat == "driver")
            {
                if (spin > 3300) Add("warn", "Driver spin is high", $"{R(spin)} rpm costs carry and roll. Common causes: hitting down on it, strikes low on the face, or a steep, out-to-in path. Tee it a little higher, ball off your lead heel, and feel like you hit up.");
                else if (spin < 1800 && spin > 0) Add("info", "Very low spin", $"{R(spin)} rpm can fall out of the sky. Strikes high on the face reduce spin; a touch more loft or a slightly lower tee helps stabilise it.");
                if (shot.Attack < -1) Add("warn", "Hitting down on the driver", $"Attack angle {R(shot.Attack)}°. With a driver, hitting up (0° to +5°) adds carry for the same speed. Tilt your spine away from the target at address and keep the ball forward.");
                if (vla < 9) Add("info", "Launch is low", $"{R(vla)}° launch. For your speed, 12°–15° with lower spin is usually the longest combination.");
            }
            else if (club.Vla != null)
            {
                if (vla > club.Vla[1] + 3) Add("info", "Launching high", $"{R(vla)}° vs a typical {R(club.Vla[0])}–{R(club.Vla[1])}°. Often a sign of adding loft at impact (flipping). Feel hands slightly ahead of the ball at impact.");
                if (vla < club.Vla[0] - 3) Add("info", "Launching low", $"{R(vla)}° vs a typical {R(club.Vla[0])}–{R(club.Vla[1])}°. Ball may be too far back, or the shaft leaning too far forward. Could also be a thin strike.");
                if (club.Spin != null && spin < club.Spin[0] * .75 && club.Cat != "wood") Add("info", "Low spin for this club", $"{R(spin)} rpm. Low spin with irons/wedges usually means a strike high on the face or a flier lie feel; it makes the ball harder to stop on greens.");
            }
            if ((club.Cat == "iron" || club.Cat == "wedge") && shot.Attack > 0) Add("warn", "Hitting up on an iron", $"Attack angle +{R(shot.Attack)}°. Irons want a descending blow (around -3° to -6°). Keep your weight on the lead side and let the low point move in front of the ball.");
            if (Math.Abs(d.SpinAxisDeg) > 6)
            {
                string why = shot.FaceToPath == null ? "" : $" Face to path is {(shot.FaceToPath > 0 ? "+" : "")}{R(shot.FaceToPath)}°, which is what creates the curve: face {R(shot.Face)}°, path {R(shot.Path)}°.";
                Add(Math.Abs(d.SpinAxisDeg) > 12 ? "warn" : "info", "Curving: " + Curve(d.SpinAxisDeg, handed), $"Spin axis {R(d.SpinAxisDeg)}°.{why} The ball starts mostly where the face points and curves away from the path.");
            }
            if (Math.Abs(d.DirectionDeg) > 5) Add("info", "Start line", $"Started {R(Math.Abs(d.DirectionDeg))}° {(d.DirectionDeg > 0 ? "right" : "left")}. Start direction is roughly 75–85% face angle, so this is mostly a face control issue. Check alignment with a stick on the ground.");

            var same = history.Where(s => s.Key == shot.Key && s.Id != shot.Id && !s.Excluded).OrderBy(s => s.Ts).ToList();      // oldest first, so sums end on the same last digit as in the web app
            if (same.Count >= 5)
            {
                double avg = Metric.Of("carry").Over(same).Avg.Value; double? side = Metric.Of("offline").Over(same).Sd;
                if (shot.Carry > avg + Math.Max(5, avg * .04)) Add("good", "Longer than usual", $"{F(shot.Carry, 0)} yd vs your {F(avg, 0)} yd average with this club. Note what that felt like.");
                if (side > Math.Max(8, avg * .08)) Add("info", "Dispersion", $"Your side-to-side spread with this club is ±{F(side.Value, 0)} yd (1 std dev). Tightening face control will lower scores faster than more distance.");
            }
            if (tips.Count == 0) Add("good", "Solid", "Numbers are in a good window for this club.");
            return tips;
        }

        public static List<string> Takeaways(IEnumerable<Shot> shots, string handed)
        {
            var o = new List<string>();
            foreach (var g in shots.Where(s => !s.Excluded).GroupBy(s => s.Key))
            {
                var list = g.ToList(); if (list.Count < 4) continue; string name = Club.NameOf(g.Key);
                double axis = Metric.Of("spinAxis").Over(list).Avg ?? 0; if (Math.Abs(axis) > 5) o.Add($"{name}: average spin axis {F(axis, 1)}°, a consistent {Curve(axis, handed)} pattern.");
                double? smash = Metric.Of("smash").Over(list).Avg, t = Club.Get(g.Key)?.Smash; if (smash > 0 && t != null && smash < t - .05) o.Add($"{name}: average smash {F(smash.Value, 2)} (good is {F(t.Value, 2)}), so centre contact is the easy distance win.");
                double? aoa = Metric.Of("aoa").Over(list).Avg; if (MyBag.TypeOf(g.Key) == "DR" && aoa < 0) o.Add($"{name}: average attack angle {F(aoa.Value, 1)}°. Hitting up would add carry for free.");
            }
            return o;
        }
    }
}
