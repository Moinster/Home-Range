using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using HomeRange.Course;
using UnityEngine;

namespace HomeRange.Making
{
    /// <summary>What lies around a course: roads, sidewalks, driveways, parking lots and yards from the map, and bridges wherever a path or road crosses a gap.</summary>
    public partial class CourseMaker
    {
        class Street { public Vector2[] P; public string Kind; public float W; public int Lanes = 1; public bool One, Bridge; public float[] Up; public bool Paved => Kind != "walk" && Kind != "crossing" && Kind != "track" && Kind != "pad"; }
        readonly List<Street> streets = new List<Street>(); readonly List<(string kind, Vector2[] ring)> lots = new List<(string, Vector2[])>(); readonly List<Vector2[]> homes = new List<Vector2[]>();
        /// <summary>True when the map told what lies around the course. Without that, it stays in the woods as before.</summary>
        public bool Surrounded { get; private set; } public int RoadCount { get; private set; } public int BridgeCount { get; private set; }
        /// <summary>The cart paths as lines. They stay known when a designer's shapes take the place of the map, so that bridges can still be found.</summary>
        readonly List<Vector2[]> carts = new List<Vector2[]>();

        static float Metres(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0; s = s.Trim(); string n = new string(s.TakeWhile(c => char.IsDigit(c) || c == '.').ToArray()); if (!float.TryParse(n, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) return 0; string rest = s.Substring(n.Length).Trim(); if (!rest.StartsWith("'") && !rest.StartsWith("ft")) return v;
            string inch = new string(rest.TrimStart('\'', 'f', 't', ' ').TakeWhile(char.IsDigit).ToArray()); return v * .3048f + (int.TryParse(inch, out int i) ? i * .0254f : 0);
        }
        /// <summary>Takes the roads of a third map over. Call it once, before the course is made.</summary>
        public void Streets(MapData m)
        {
            if (Surrounded || Scratch) return; Surrounded = true; var mine = new HashSet<string>(map.Lines.Concat(map.Areas).Where(a => a.Tag("golf") == "cartpath" || a.Tag("golf") == "path" || a.Tag("golf_cart") == "designated").Select(a => a.Id));
            void Add(MapData.Area a)
            {
                string h = a.Tag("highway"), foot = a.Tag("footway"), sv = a.Tag("service"), sf = a.Tag("surface") ?? ""; if (h == null || mine.Contains(a.Id) || h == "construction" || h == "proposed" || h == "razed" || h == "abandoned" || h == "platform" || h == "corridor" || h == "elevator") return; string tn = a.Tag("tunnel"); if (tn != null && tn != "no" || a.Tag("indoor") == "yes" || a.Tag("covered") == "yes" && a.Tag("bridge") == null) return;
                var p = Flats(a.Rings[0]); var q = new List<Vector2>(); foreach (var v in p) if (q.Count == 0 || (v - q[q.Count - 1]).magnitude > .05f) q.Add(v); if (q.Count < 2) return; string b = a.Tag("bridge"); var s = new Street { P = q.ToArray(), One = a.Tag("oneway") == "yes" || h.StartsWith("motorway"), Bridge = b != null && b != "no" }; int.TryParse(a.Tag("lanes"), out int lanes); float w = Metres(a.Tag("width")); bool link = h.EndsWith("_link"), dirt = sf == "dirt" || sf == "ground" || sf == "sand" || sf == "gravel" || sf == "grass" || sf == "unpaved" || sf == "earth" || sf == "fine_gravel" || sf == "compacted" || sf == "wood_chips";
                switch (link ? h.Substring(0, h.Length - 5) : h)
                {
                    case "motorway": case "trunk": s.Kind = "highway"; s.Lanes = lanes > 0 ? lanes : link ? 1 : 2; s.W = s.Lanes * 3.7f + (link ? 2.5f : 4.5f); break;
                    case "primary": case "secondary": case "tertiary": s.Kind = "road"; s.Lanes = lanes > 0 ? lanes : s.One ? 1 : 2; s.W = s.Lanes * 3.4f + (link ? 1.8f : 1.2f); break;
                    case "residential": case "unclassified": case "living_street": case "road": s.Kind = "street"; s.Lanes = 2; s.W = s.One ? 5.5f : h == "unclassified" ? 6.4f : 7.4f; break;
                    case "service": s.Kind = "drive"; s.W = sv == "driveway" ? 3.2f : sv == "parking_aisle" ? 5.5f : sv == "alley" ? 3.6f : 4.8f; break;
                    case "track": s.Kind = "track"; s.W = 2.6f; break;
                    case "footway": case "path": case "cycleway": case "pedestrian": case "steps": case "bridleway": s.Kind = foot == "crossing" ? "crossing" : dirt || h == "path" && sf == "" && !s.Bridge || h == "bridleway" ? "track" : "walk"; s.W = foot == "crossing" ? 2.6f : h == "cycleway" ? 2.6f : h == "pedestrian" ? 4 : 1.6f; if (foot == "crossing" && (a.Tag("crossing") == "unmarked" || a.Tag("crossing:markings") == "no")) return; break;
                    default: return;
                }
                if (dirt && s.Paved) s.Kind = "track"; if (w >= 1 && w <= 40 && s.Kind != "highway") s.W = w; s.Lanes = Mathf.Clamp(s.Lanes, 1, 8); streets.Add(s);
                // Sidewalks that the map only mentions with the road
                string side = a.Tag("sidewalk") ?? (a.Tag("sidewalk:both") == "yes" ? "both" : null); if (side == "both" || side == "left" || side == "right") foreach (int k in new[] { 1, -1 }) if (side == "both" || side == "left" == k > 0) streets.Add(new Street { P = Beside(s.P, k * (s.W / 2 + 2)), Kind = "walk", W = 1.5f, Bridge = s.Bridge });
            }
            foreach (var a in m.Lines) Add(a);
            foreach (var a in m.Areas)
            {
                bool flat = a.Tag("area") == "yes" || a.Tag("highway") == null; if (!flat) { Add(a); continue; } foreach (var r in a.Rings.OrderByDescending(q => Area(Flats(q))).Take(1))
                {
                    var p = Tidy(Flats(r)); if (p == null) continue; string park = a.Tag("parking"), use = a.Tag("landuse"), fun = a.Tag("leisure"), sport = a.Tag("sport") ?? ""; float size = Area(p);
                    if (a.Tag("amenity") == "parking" && park != "underground" && park != "multi-storey" && park != "rooftop" || a.Tag("highway") != null) { if (size > 20 && size < 80000) lots.Add(("lot", p)); }
                    else if (fun == "swimming_pool") { if (size > 5 && size < 3000 && a.Tag("indoor") != "yes") lots.Add(("pool", p)); }
                    else if (fun == "pitch" && (sport.Contains("tennis") || sport.Contains("basketball") || sport.Contains("pickleball"))) { if (size < 8000) lots.Add(("court", p)); }
                    else if (use is "residential" or "commercial" or "retail" or "industrial" or "institutional" or "education" or "religious" or "grass" or "cemetery" or "village_green" || fun is "park" or "playground" or "pitch") homes.Add(p);
                }
            }
            float half = Size / 2; bool Near(Vector2[] p) => p.Any(v => Mathf.Abs(v.x) < half && Mathf.Abs(v.y) < half); streets.RemoveAll(s => !Near(s.P)); lots.RemoveAll(l => !l.ring.All(v => Mathf.Abs(v.x) < half - 2 && Mathf.Abs(v.y) < half - 2)); RoadCount = streets.Count(s => s.Kind == "highway" || s.Kind == "road" || s.Kind == "street");
        }
        static Vector2[] Beside(Vector2[] p, float off) { var o = new Vector2[p.Length]; for (int i = 0; i < p.Length; i++) { var u = i > 0 ? (p[i] - p[i - 1]).normalized : (p[1] - p[0]).normalized; var v = i < p.Length - 1 ? (p[i + 1] - p[i]).normalized : u; var m = (u + v).sqrMagnitude < .1f ? u : (u + v).normalized; o[i] = p[i] + new Vector2(-m.y, m.x) * (off / Mathf.Max(.5f, Vector2.Dot(m, u))); } return o; }
        /// <summary>The same line with a point at least every few metres; its own corners stay.</summary>
        static Vector2[] Dense(Vector2[] p, float step) { var o = new List<Vector2> { p[0] }; for (int i = 1; i < p.Length; i++) { float l = Vector2.Distance(p[i - 1], p[i]); int n = Mathf.Max(1, Mathf.CeilToInt(l / step)); for (int k = 1; k <= n; k++) o.Add(Vector2.Lerp(p[i - 1], p[i], k / (float)n)); } return o.ToArray(); }
        /// <summary>The stretches of a line where something holds.</summary>
        static IEnumerable<Vector2[]> Runs(Vector2[] p, Func<Vector2, bool> ok) { if (p.All(ok)) { var d = Dense(p, 2); if (d.All(ok)) { yield return p; yield break; } } var o = new List<Vector2>(); foreach (var v in Dense(p, 1.5f)) { if (ok(v)) { o.Add(v); continue; } if (o.Count > 2) yield return o.ToArray(); o.Clear(); } if (o.Count > 2) yield return o.ToArray(); }

        /// <summary>A driveway for every house that has none on the map: along one side of the house, straight to its street.</summary>
        void Driveways(Func<Vector2, bool> free)
        {
            var road = streets.Where(s => s.Kind == "street" || s.Kind == "road" && !s.One).SelectMany(s => Dense(s.P, 3)).ToArray(); var drive = streets.Where(s => s.Kind == "drive").SelectMany(s => Dense(s.P, 3)).ToArray(); if (road.Length == 0) return; var all = houses.Where(h => h.Kind != "pier").Select(h => (h, m: Mean(h.Line), r: h.Line.Max(v => (v - Mean(h.Line)).magnitude))).ToArray(); var made = new List<Street>();
            foreach (var (h, m, r) in all)
            {
                if (h.Kind != "house" || Area(h.Line) < 60) continue; var to = road.OrderBy(v => (v - m).sqrMagnitude).First(); float far = (to - m).magnitude; if (far > r + 45 || far < r || drive.Any(v => (v - m).magnitude < r + 9)) continue; var u = (to - m) / far; var side = new Vector2(-u.y, u.x); float left = h.Line.Max(v => Vector2.Dot(v - m, side)), right = h.Line.Max(v => -Vector2.Dot(v - m, side));
                foreach (float s in new[] { left - 1.9f, -(right - 1.9f) }) { var a = m + side * s; var b = a + u * far; bool ok = true; for (float t = 0; t < far && ok; t += 1.5f) { var v = a + u * t; ok = free(v) && !all.Any(x => x.h != h && (x.m - v).magnitude < x.r + 2 && In(x.h.Line, v)); } if (!ok) continue; made.Add(new Street { P = new[] { a, b }, Kind = "pad", W = 3 }); break; }
            }
            streets.AddRange(made);
        }

        // ---- The ground under roads and paths ----
        static float Lift(float[] H, float half, float hc, Vector2 p) => Raster.At(H, HR, HR, (p.x + half) / hc, (p.y + half) / hc);
        /// <summary>Roads and paths lie level from side to side and run smoothly along the ground, with a soft shoulder.</summary>
        void Grade(float[] H, float hc, Func<Vector2, bool> free)
        {
            float half = Size / 2; var sum = new float[H.Length]; var wt = new float[H.Length]; var most = new float[H.Length]; var jobs = streets.Where(s => !s.Bridge && s.Kind != "crossing").Select(s => (p: s.P, w: s.W, soft: s.W > 5 ? 4f : 1.6f, calm: s.W > 5 ? 6f : 3f)).Concat(carts.Select(p => (p, w: 2.4f, soft: 1.3f, calm: 1.6f))).ToList(); var done = new List<(int i, float d, float h)>[jobs.Count];
            Parallel.For(0, jobs.Count, j =>
            {
                var (line, w, soft, calm) = jobs[j]; var p = Dense(line, 1); var h = p.Select(v => Lift(H, half, hc, v)).ToArray(); var s = new float[h.Length]; int r = Mathf.CeilToInt(calm * 2.5f); for (int i = 0; i < h.Length; i++) { float a = 0, b = 0; for (int k = Mathf.Max(0, i - r); k <= Mathf.Min(h.Length - 1, i + r); k++) { float g = Mathf.Exp(-(k - i) * (k - i) / (2 * calm * calm)); a += h[k] * g; b += g; } s[i] = a / b; }
                float reach = w / 2 + .5f + soft; var best = new Dictionary<int, (float d, float h)>(); int C(float v) => Mathf.Clamp((int)((v + half) / hc), 0, HR - 1);
                for (int i = 1; i < p.Length; i++) { var a = p[i - 1]; var d = p[i] - a; float l = Mathf.Max(d.sqrMagnitude, 1e-6f); for (int z = C(Mathf.Min(a.y, p[i].y) - reach); z <= C(Mathf.Max(a.y, p[i].y) + reach); z++) for (int x = C(Mathf.Min(a.x, p[i].x) - reach); x <= C(Mathf.Max(a.x, p[i].x) + reach); x++) { var q = new Vector2(x * hc - half, z * hc - half); float t = Mathf.Clamp01(Vector2.Dot(q - a, d) / l), e = (q - a - d * t).magnitude; if (e > reach) continue; int k = z * HR + x; if (best.TryGetValue(k, out var was) && was.d <= e) continue; best[k] = (e, Mathf.Lerp(s[i - 1], s[i], t)); } }
                done[j] = best.Select(b => (b.Key, b.Value.d, b.Value.h)).ToList();
            });
            var own = new bool[H.Length]; bool Fast(int j) => jobs[j].w > 12 && streets.Any(s => s.Kind == "highway" && s.P == jobs[j].p); var fast = Enumerable.Range(0, jobs.Count).Select(Fast).ToArray(); for (int j = 0; j < jobs.Count; j++) if (fast[j]) foreach (var (i, d, _) in done[j]) if (d < jobs[j].w / 2 + .6f) own[i] = true;        // a freeway stays level whatever runs beside it
            for (int j = 0; j < jobs.Count; j++) { float w = jobs[j].w, soft = jobs[j].soft; foreach (var (i, d, h) in done[j]) { if (own[i] && !fast[j]) continue; float f = 1 - Mathf.SmoothStep(0, 1, (d - w / 2 - .5f) / soft); if (f <= 0) continue; float g = f * f * w; sum[i] += h * g; wt[i] += g; most[i] = Mathf.Max(most[i], f); } }
            Parallel.For(0, HR, z => { for (int x = 0; x < HR; x++) { int i = z * HR + x; if (wt[i] > 0 && free(new Vector2(x * hc - half, z * hc - half))) H[i] = Mathf.Lerp(H[i], sum[i] / wt[i], most[i]); } });
            // Up to a bridge a road runs on a bank as high as the bridge
            var low = streets.Where(s => s.Kind == "highway" && !s.Bridge).ToList(); foreach (var (line, w, _, _) in jobs)
            {
                var on = new HashSet<(int, int)>(line.Select(Node)); foreach (var e in ends) if (on.Contains(e.Key))
                {
                    var p = Dense(line, 1); var at = new Vector2(e.Key.Item1 / 20f, e.Key.Item2 / 20f); int m = 0; for (int i = 1; i < p.Length; i++) if ((p[i] - at).sqrMagnitude < (p[m] - at).sqrMagnitude) m = i; int i0 = Mathf.Max(0, m - 30), i1 = Mathf.Min(p.Length - 1, m + 30); var top = new float[p.Length]; for (int i = i0; i <= i1; i++) { float f = 1 - Mathf.SmoothStep(0, 1, (Mathf.Abs(i - m) - 5) / 25f), h = Lift(H, half, hc, p[i]); top[i] = Mathf.Lerp(h, Mathf.Max(h, e.Value), f) - .01f; }
                    float reach = w / 2 + 5; bool Lane(Vector2 q) => low.Any(s => s.W > w && Apart(s.P, q) < s.W / 2 + .4f); int C(float v) => Mathf.Clamp((int)((v + half) / hc), 0, HR - 1); for (int i = i0; i <= i1; i++) for (int z = C(p[i].y - reach); z <= C(p[i].y + reach); z++) for (int x = C(p[i].x - reach); x <= C(p[i].x + reach); x++) { var q = new Vector2(x * hc - half, z * hc - half); float d = (q - p[i]).magnitude, h = top[i] - Mathf.Max(0, d - w / 2 - .4f) * 1.6f; if (d < reach && h > H[z * HR + x] && free(q) && !Lane(q)) H[z * HR + x] = h; }
                }
            }
        }

        static float Apart(Vector2[] p, Vector2 q) { float m = 1e9f; for (int i = 1; i < p.Length; i++) { var d = p[i] - p[i - 1]; float t = Mathf.Clamp01(Vector2.Dot(q - p[i - 1], d) / Mathf.Max(d.sqrMagnitude, 1e-6f)); m = Mathf.Min(m, (p[i - 1] + d * t - q).sqrMagnitude); } return Mathf.Sqrt(m); }
        /// <summary>Marks the strip a road covers, square at its ends.</summary>
        void Strip(bool[] m, Vector2[] p, float w) { Vector2[] a = Beside(p, w / 2), b = Beside(p, -w / 2); for (int i = 1; i < p.Length; i++) Raster.Fill(m, SR, Size, new[] { new[] { a[i - 1], a[i], b[i], b[i - 1], a[i - 1] } }); }

        // ---- Bridges ----
        /// <summary>How high the end of a bridge is where a road on the ground meets it.</summary>
        readonly Dictionary<(int, int), float> ends = new Dictionary<(int, int), float>();
        static (int, int) Node(Vector2 p) => (Mathf.RoundToInt(p.x * 20), Mathf.RoundToInt(p.y * 20));
        /// <summary>Road bridges stand on the map. Each end takes the height of the road it meets, and where several bridges join in the air, they meet at one height.</summary>
        void Overpasses(float[] H, float hc)
        {
            float half = Size / 2, edge = half - 1; var parts = new List<Street>(); var use = new Dictionary<(int, int), int>(); foreach (var s in streets.Where(s => s.Bridge)) foreach (var n in s.P.Select(Node).Distinct()) use[n] = use.TryGetValue(n, out int c) ? c + 1 : 1;
            foreach (var s in streets.Where(s => s.Bridge)) { int from = 0; for (int i = 1; i < s.P.Length; i++) if (i == s.P.Length - 1 || use[Node(s.P[i])] > 1) { parts.Add(new Street { P = s.P.Skip(from).Take(i - from + 1).ToArray(), Kind = s.Kind, W = s.W, Lanes = s.Lanes, One = s.One, Bridge = true }); from = i; } } streets.RemoveAll(s => s.Bridge);
            var land = new HashSet<(int, int)>(streets.SelectMany(s => s.P.Select(Node)).Concat(carts.SelectMany(c => c.Select(Node)))); var tip = new Dictionary<(int, int), float>(); var free = new HashSet<(int, int)>(); float Top(Vector2 p) { float m = -1e9f; for (int a = 0; a < 12; a++) foreach (float r in new[] { 0, 2f, 4f }) m = Mathf.Max(m, Lift(H, half, hc, p + new Vector2(Mathf.Cos(a * .5236f), Mathf.Sin(a * .5236f)) * r)); return m; }
            foreach (var g in parts.SelectMany(s => new[] { s.P[0], s.P[s.P.Length - 1] }).GroupBy(Node)) { tip[g.Key] = Top(g.First()); if (!land.Contains(g.Key) && g.Count() > 1) free.Add(g.Key); }
            for (int round = 0; round < 300 && free.Count > 0; round++) foreach (var n in free) { float a = 0, b = 0; foreach (var s in parts) { var u = Node(s.P[0]); var v = Node(s.P[s.P.Length - 1]); if (u == v || u != n && v != n) continue; float w = 1 / Mathf.Max(1, Long(s.P)); a += tip[u == n ? v : u] * w; b += w; } if (b > 0) tip[n] = a / b; }
            foreach (var s in parts)
            {
                float a = tip[Node(s.P[0])], b = tip[Node(s.P[s.P.Length - 1])], l = Long(s.P), gone = 0, deep = 0; s.Up = new float[s.P.Length]; for (int i = 0; i < s.P.Length; i++) { if (i > 0) gone += Vector2.Distance(s.P[i - 1], s.P[i]); s.Up[i] = Mathf.Lerp(a, b, l > 0 ? gone / l : 0); } for (float t = 0; t <= l; t += 1) deep = Mathf.Max(deep, Mathf.Lerp(a, b, l > 0 ? t / l : 0) - Lift(H, half, hc, Along(s.P, t)));
                if (!(deep < .8f || s.P.Any(p => Mathf.Abs(p.x) > edge || Mathf.Abs(p.y) > edge))) foreach (var q in new[] { s.P[0], s.P[s.P.Length - 1] }) if (land.Contains(Node(q))) ends[Node(q)] = tip[Node(q)]; if (deep < .8f || s.P.Any(p => Mathf.Abs(p.x) > edge || Mathf.Abs(p.y) > edge)) { s.Bridge = false; s.Up = null; } streets.Add(s);
            }
        }
        /// <summary>Finds where a path would dive into a gap or through water and climb out again, and spans it.</summary>
        List<CourseFile.Bridge> Spans(float[] H, float hc, bool[] water, bool[] sea, bool[] path)
        {
            var o = new List<CourseFile.Bridge>(); float half = Size / 2, cell = Size / SR; int C(float v) => Mathf.Clamp((int)((v + half) / cell), 0, SR - 1); const float Step = .5f;
            foreach (var (line, w, cart) in carts.Select(c => (c, 2.4f, true)).Concat(streets.Where(s => !s.Bridge && (s.Kind == "walk" || s.Kind == "track")).Select(s => (s.P, s.W, false))))
            {
                float len = Long(line); int n = (int)(len / Step) + 1; if (n < 12) continue; var p = new Vector2[n]; { int k = 1; float left = 0; for (int i = 0; i < n; i++) { float t = i * Step; while (k < line.Length - 1 && left + Vector2.Distance(line[k - 1], line[k]) < t) { left += Vector2.Distance(line[k - 1], line[k]); k++; } float l = Vector2.Distance(line[k - 1], line[k]); p[i] = Vector2.Lerp(line[k - 1], line[k], l > 0 ? (t - left) / l : 0); } }
                var h = p.Select(v => Lift(H, half, hc, v)).ToArray(); var wet = p.Select(v => { int i = C(v.y) * SR + C(v.x); return water[i] || sea != null && sea[i]; }).ToArray(); var far = p.Select(v => Mathf.Abs(v.x) > half - 4 || Mathf.Abs(v.y) > half - 4).ToArray();
                for (int i = 1; i < n - 6; i++)
                {
                    if (!wet[i] && h[i] - h[Mathf.Min(n - 1, i + 4)] < .42f) continue; int a = i; while (a > 0 && i - a < 24 && (wet[a] || h[a - 1] - h[a] > .035f)) a--; if (wet[a]) continue; int b = -1; float low = h[a]; bool any = false; int soaked = 0;
                    for (int k = a + 1; k < n && k - a <= 140; k++) { if (far[k]) break; low = Mathf.Min(low, h[k]); if (wet[k]) { any = true; soaked++; } if (wet[k] || k - a < 5 || h[Mathf.Min(n - 1, k + 4)] - h[k] > .16f) continue; float run = (k - a) * Step; if (Mathf.Abs(h[k] - h[a]) > Mathf.Max(.7f, .12f * run)) continue; float under = Mathf.Min(h[a], h[k]) - low; if (under < .8f && !(any && soaked >= 5 && under > .3f)) continue; b = k; break; }
                    if (b < 0) continue; float up = 0, down = 0; for (int k = a; k + 4 <= b; k++) { up = Mathf.Max(up, h[k + 4] - h[k]); down = Mathf.Max(down, h[k] - h[k + 4]); } if (!any && (up < .4f || down < .4f)) { i = b; continue; }
                    if (cart && !path[C(p[a].y) * SR + C(p[a].x)] && !path[C(p[b].y) * SR + C(p[b].x)]) { i = b; continue; }        // a designer took this path away
                    a = Mathf.Max(0, a - 1); b = Mathf.Min(n - 1, b + 1); var at = new List<int> { a }; for (int k = a + 6; k < b - 3; k += 6) at.Add(k); at.Add(b); o.Add(new CourseFile.Bridge { kind = "wood", width = (float)Math.Round(w + .5f, 2), line = Flat(at.Select(k => p[k])), up = at.Select(k => (float)Math.Round(Mathf.Lerp(h[a], h[b], (k - a) / (float)(b - a)), 2)).ToArray() });
                    for (int k = a + 5; k <= b - 5; k++) for (float z = -1.8f; z <= 1.8f; z += cell * .7f) for (float x = -1.8f; x <= 1.8f; x += cell * .7f) if (x * x + z * z < 3.3f) path[C(p[k].y + z) * SR + C(p[k].x + x)] = false; i = b + 2;
                }
            }
            // Old stone bridges are marked on the map by what they are paved with
            foreach (var a in map?.Lines ?? new List<MapData.Area>()) { string sf = a.Tag("surface") ?? "", br = a.Tag("bridge"); if (br == null || br == "no" || !(sf.Contains("cobblestone") || sf == "stone" || sf == "sett" || a.Tag("bridge:structure") == "arch") || a.Tag("highway") != "path" && a.Tag("highway") != "footway") continue; var l = Flats(a.Rings[0]).ToArray(); var m = Along(l, Long(l) / 2); foreach (var b in o) if (b.line.Any(v => Vector2.Distance(V(v), m) < 3)) { b.kind = "stone"; b.width = 2.5f; } }
            // The same gap found along two lines that run on top of each other is one bridge
            for (int i = o.Count - 1; i > 0; i--) { var m = V(o[i].line[o[i].line.Length / 2]); if (o.Take(i).Any(q => q.line.Any(v => Vector2.Distance(V(v), m) < 1.5f))) o.RemoveAt(i); } return o;
        }

        // ---- What grows between the houses ----
        /// <summary>Where the photo shows trees standing close together.</summary>
        bool[] Thick(List<(float x, float z, float r, float blue)> trees)
        {
            const int n = 1024; float half = Size / 2, k = n / Size; var a = new float[n * n]; foreach (var t in trees) { if (t.blue < -50) continue; float r = t.r * k; int cx = (int)((t.x + half) * k), cz = (int)((t.z + half) * k), e = Mathf.CeilToInt(r); for (int z = Mathf.Max(0, cz - e); z <= Mathf.Min(n - 1, cz + e); z++) for (int x = Mathf.Max(0, cx - e); x <= Mathf.Min(n - 1, cx + e); x++) if ((x - cx) * (x - cx) + (z - cz) * (z - cz) <= r * r) a[z * n + x] = 1; }
            a = Raster.Blur(a, n, n, 9 * k); var o = new bool[SR * SR]; Parallel.For(0, SR, z => { for (int x = 0; x < SR; x++) o[z * SR + x] = Raster.At(a, n, n, (x + .5f) * n / SR - .5f, (z + .5f) * n / SR - .5f) > .42f; }); return o;
        }
        /// <summary>Roads as they go into the course file: cut where they would run over a green, a tee, a bunker or water.</summary>
        CourseFile.Road[] Paving(Func<Vector2, bool> free)
        {
            float half = Size / 2 - .6f; var o = new List<CourseFile.Road>(); foreach (var s in streets) foreach (var r in s.Bridge ? new[] { s.P } : Runs(s.P, v => Mathf.Abs(v.x) < half && Mathf.Abs(v.y) < half && free(v))) o.Add(new CourseFile.Road { kind = s.Kind, width = (float)Math.Round(s.W, 2), lanes = s.Lanes, oneway = s.One, line = Flat(r), up = s.Bridge ? s.Up.Select(v => (float)Math.Round(v, 2)).ToArray() : null }); return o.ToArray();
        }
    }
}
