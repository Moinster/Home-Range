using System;
using System.Collections.Generic;
using System.Linq;
using HomeRange.Flight;
using Newtonsoft.Json.Linq;

namespace HomeRange.Shots
{
    /// <summary>Turns a launch monitor's message into the record that is saved, and joins two readings of one swing.
    /// The same rules, rounding and field names as the web app (server/shots.js and pairing.js), because both use the same files.</summary>
    public static class ShotMaker
    {
        public static double? Num(JToken t)
        {
            if (t == null) return null; if (t.Type == JTokenType.Integer || t.Type == JTokenType.Float) { double d = (double)t; return double.IsNaN(d) || double.IsInfinity(d) ? (double?)null : d; }
            return t.Type == JTokenType.String && double.TryParse((string)t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && !double.IsNaN(v) && !double.IsInfinity(v) ? v : (double?)null;
        }
        static double Round(double v) => Math.Floor(v + .5);        // halves go up, as in JavaScript
        static JToken Whole(double v) => new JValue((long)Round(v));
        /// <summary>One decimal, and whole numbers without ".0", like the web app writes them.</summary>
        static JToken R1(double? v) => v == null ? JValue.CreateNull() : Tidy(Round(v.Value * 10) / 10);
        static JToken Tidy(double d) => d == Math.Floor(d) && Math.Abs(d) < 1e15 ? new JValue((long)d) : new JValue(d);

        public static string Device(string id)
        {
            string d = (id ?? "").ToLowerInvariant(), pre = d.Contains("test") ? "Test " : ""; if (d.Contains("sky") || d.Contains("pgsim")) return pre + "SkyTrak"; if (pre != "" && (d.Contains("r10") || d.Contains("garmin"))) return "Test R10";
            return d.Contains("r10") || d.Contains("garmin") || d.Contains("approach") ? "Garmin R10" : pre != "" ? "Test shots" : "SkyTrak";       // other senders, like PGSimConnector with the PC's name, are the SkyTrak
        }

        public static JObject Make(JObject msg, long ts, string session, string club, string ball, string mode, string tag, double[] target, Conditions env)
        {
            JObject b = msg["BallData"] as JObject ?? new JObject(), c = msg["ClubData"] as JObject ?? new JObject(); double speed = Num(b["Speed"]) ?? 0; double? total = Num(b["TotalSpin"]), axis = Num(b["SpinAxis"]), back = Num(b["BackSpin"]), side = Num(b["SideSpin"]);
            if (total == null && back != null) total = Math.Sqrt(back.Value * back.Value + (side ?? 0) * (side ?? 0)); if (axis == null && back != null) axis = Math.Atan2(side ?? 0, back.Value) * 180 / Math.PI; double spin = total ?? 0, ax = axis ?? 0; back = back ?? spin * Math.Cos(ax * Math.PI / 180); side = side ?? spin * Math.Sin(ax * Math.PI / 180);
            var data = new JObject { ["speed"] = R1(speed), ["vla"] = R1(Num(b["VLA"]) ?? 0), ["hla"] = R1(Num(b["HLA"]) ?? 0), ["totalSpin"] = Whole(spin), ["spinAxis"] = R1(ax), ["backSpin"] = Whole(back.Value), ["sideSpin"] = Whole(side.Value), ["carryReported"] = Num(b["CarryDistance"]) > 0 ? R1(Num(b["CarryDistance"])) : JValue.CreateNull() }; if (msg["R10"] is JObject r10 && r10["spinCalculation"] != null) data["spinCalc"] = r10["spinCalculation"];
            var cd = new JObject(); foreach (var (k, from) in new[] { ("speed", "Speed"), ("aoa", "AngleOfAttack"), ("face", "FaceToTarget"), ("path", "Path"), ("lie", "Lie"), ("loft", "Loft"), ("closureRate", "ClosureRate"), ("impactH", "HorizontalFaceImpact"), ("impactV", "VerticalFaceImpact") }) if (Num(c[from]) is double v) cd[k] = R1(v);
            double D(string k) => (double)data[k]; var sim = BallFlight.Simulate(new LaunchData { BallSpeedMph = D("speed"), LaunchDeg = D("vla"), DirectionDeg = D("hla"), SpinRpm = D("totalSpin"), SpinAxisDeg = D("spinAxis") }, env);
            double? told = Num(data["carryReported"]), cs = Num(c["Speed"]); double scale = told > 0 && sim.Carry > 1 ? told.Value / sim.Carry : 1; var land = sim.Points[sim.LandingIndex]; var rest = sim.Points[sim.Points.Count - 1];
            var result = new JObject
            {
                ["carry"] = R1(sim.Carry * scale), ["total"] = R1(sim.Total * scale), ["offline"] = R1(sim.Offline * scale), ["carryOffline"] = R1(sim.CarryOffline * scale), ["apex"] = R1(sim.ApexFt), ["descent"] = R1(sim.Descent), ["flightTime"] = R1(sim.FlightTime),
                ["restX"] = R1(rest.Down * scale), ["restZ"] = R1(rest.Right * scale), ["landX"] = R1(land.Down * scale), ["landZ"] = R1(land.Right * scale), ["scale"] = Tidy(Round(scale * 10000) / 10 / 1000), ["smash"] = cs > 0 ? Tidy(Round(speed / cs.Value * 100) / 100) : JValue.CreateNull(), ["faceToPath"] = FaceToPath(cd),
            };
            string id = (string)msg["DeviceID"]; var s = new JObject { ["id"] = Guid.NewGuid().ToString(), ["ts"] = ts, ["sessionId"] = session, ["device"] = Device(id), ["deviceId"] = id, ["shotNumber"] = msg["ShotNumber"] ?? JValue.CreateNull(), ["club"] = club, ["ball"] = ball, ["mode"] = mode, ["tag"] = tag, ["data"] = data, ["clubData"] = cd, ["result"] = result };
            if (target != null) { s["target"] = new JObject { ["x"] = Tidy(target[0]), ["z"] = Tidy(target[1]) }; Miss(s); } return s;
        }
        static JToken FaceToPath(JObject c) => c["face"] != null && c["path"] != null ? R1((double)c["face"] - (double)c["path"]) : JValue.CreateNull();
        static void Miss(JObject s) { var t = (JObject)s["target"]; double dx = (double)s["result"]["restX"] - (double)t["x"], dz = (double)s["result"]["restZ"] - (double)t["z"]; t["miss"] = R1(Math.Sqrt(dx * dx + dz * dz)); t["long"] = R1(dx); t["right"] = R1(dz); }

        public static JObject Reading(JObject s) { var r = new JObject(); foreach (var k in new[] { "device", "deviceId", "shotNumber", "ts", "data", "clubData", "result" }) r[k] = s[k].DeepClone(); return r; }
        public static void Alone(JObject s) { string d = (string)s["device"]; s["readings"] = new JObject { [d] = Reading(s) }; s["sources"] = new JObject { ["ball"] = d, ["club"] = d }; }

        /// <summary>An earlier shot from the other device that is the same swing, or null.</summary>
        public static JObject Partner(IReadOnlyList<JObject> shots, JObject shot, GolfSettings g)
        {
            if (!g.PairShots) return null; double window = g.PairWindowSec * 1000; long ts = (long)shot["ts"];
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i]; long gap = ts - ((long?)s["ts"] ?? 0); if (gap > window) break; if (!(s["readings"] is JObject r) || r[(string)shot["device"]] != null || r.Count >= 2 || (string)s["sessionId"] != (string)shot["sessionId"]) continue;
                // Within 1.5 s it is the same swing. Later than that the ball speeds have to be alike too, so two shots are never joined
                double a = (double)s["data"]["speed"], b = (double)shot["data"]["speed"]; if (gap > 1500 && a > 0 && b > 0 && Math.Abs(a - b) / Math.Max(a, b) > .35) continue; return s;
            }
            return null;
        }
        /// <summary>Works out a shot's own numbers from its two readings. True when the ball data changed, so its flight has to be shown again.</summary>
        public static bool Merge(JObject shot, GolfSettings g)
        {
            var all = (JObject)shot["readings"]; var names = all.Properties().Select(p => p.Name).ToList(); string Pick(string want) => names.FirstOrDefault(n => n.ToLowerInvariant().Contains(want.ToLowerInvariant()));
            string ballFrom = Pick(g.BallSource) ?? names[0], clubFrom = Pick(g.ClubSource) ?? ballFrom; JObject b = (JObject)all[ballFrom], c = (JObject)all[clubFrom]; bool changed = !JToken.DeepEquals(shot["data"], b["data"]) || !JToken.DeepEquals(shot["result"]["carry"], b["result"]["carry"]);
            shot["data"] = b["data"].DeepClone(); var cd = (JObject)(b["clubData"] ?? new JObject()).DeepClone(); var gaps = new List<string>(); foreach (var p in cd.Properties()) if (clubFrom != ballFrom && (c["clubData"]?[p.Name] == null || c["clubData"][p.Name].Type == JTokenType.Null)) gaps.Add(p.Name); if (c["clubData"] is JObject cc) foreach (var p in cc.Properties()) cd[p.Name] = p.Value.DeepClone(); shot["clubData"] = cd;
            var r = (JObject)b["result"].DeepClone(); double? cs = Num(cd["speed"]); r["smash"] = cs > 0 ? Tidy(Round((double)shot["data"]["speed"] / cs.Value * 100) / 100) : JValue.CreateNull(); r["faceToPath"] = FaceToPath(cd); shot["result"] = r;
            shot["device"] = string.Join(" + ", names); shot["sources"] = new JObject { ["ball"] = ballFrom, ["club"] = clubFrom, ["clubFallback"] = gaps.Count > 0 ? new JObject { ["from"] = ballFrom, ["fields"] = new JArray(gaps) } : (JToken)JValue.CreateNull() };
            if (shot["target"] is JObject) Miss(shot); return changed;
        }

        // ---- Pretend swings, to try everything without a launch monitor ----
        static readonly Random rng = new Random(); static double Gauss() => Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
        /// <summary>One swing as both devices would report it: the SkyTrak's ball data and club speed, and the R10's full club data with slightly different ball numbers.</summary>
        public static (JObject sky, JObject r10) TestPair(string club, string tag, int no)
        {
            var s = DemoShots.Make(club, Conditions.Default, false, tag != null && tag.Contains("|") ? tag.Split('|')[1] : null); var l = s.Launch;
            JObject M(string id, double speed, double vla, double hla, double spin, double axis, JObject cd) => new JObject { ["DeviceID"] = id, ["Units"] = "Yards", ["ShotNumber"] = no, ["APIversion"] = "1", ["BallData"] = new JObject { ["Speed"] = speed, ["SpinAxis"] = axis, ["TotalSpin"] = spin, ["HLA"] = hla, ["VLA"] = vla }, ["ClubData"] = cd, ["ShotDataOptions"] = new JObject { ["ContainsBallData"] = true, ["ContainsClubData"] = true, ["LaunchMonitorIsReady"] = true, ["IsHeartBeat"] = false } };
            return (M("Test SkyTrak", l.BallSpeedMph, l.LaunchDeg, l.DirectionDeg, l.SpinRpm, l.SpinAxisDeg, new JObject { ["Speed"] = s.ClubSpeed * (1 + Gauss() * .02) }),
                M("Test R10", l.BallSpeedMph * (1 + Gauss() * .012), l.LaunchDeg + Gauss() * .8, l.DirectionDeg + Gauss() * .6, l.SpinRpm * (1.04 + Gauss() * .08), l.SpinAxisDeg + Gauss() * 3, new JObject { ["Speed"] = s.ClubSpeed, ["AngleOfAttack"] = s.Attack, ["FaceToTarget"] = s.Face, ["Path"] = s.Path }));
        }
    }
}
