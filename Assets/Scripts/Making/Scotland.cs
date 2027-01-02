using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace HomeRange.Making
{
    /// <summary>The British National Grid (EPSG:27700), which maps and height data in Great Britain use. Uses the published seven-number shift, good to about 5 m.</summary>
    public static class BritishGrid
    {
        const double A = 6377563.396, B = 6356256.909, F0 = .9996012717, N0 = -100000, E0 = 400000, Lat0 = 49 * Math.PI / 180, Lon0 = -2 * Math.PI / 180;
        public static (double e, double n) To(double lat, double lon)
        {
            // From GPS latitude and longitude to the older shape of the earth the grid is drawn on
            double p = lat * Math.PI / 180, l = lon * Math.PI / 180, a = 6378137, e2 = .00669437999014, v = a / Math.Sqrt(1 - e2 * Math.Sin(p) * Math.Sin(p)), x = v * Math.Cos(p) * Math.Cos(l), y = v * Math.Cos(p) * Math.Sin(l), z = v * (1 - e2) * Math.Sin(p);
            const double sec = Math.PI / 648000, s = 1 + 20.4894e-6, rx = -.1502 * sec, ry = -.2470 * sec, rz = -.8421 * sec;
            double x2 = -446.448 + s * x - rz * y + ry * z, y2 = 125.157 + rz * x + s * y - rx * z, z2 = -542.060 - ry * x + rx * y + s * z;
            double f2 = 1 - B * B / (A * A), q = Math.Sqrt(x2 * x2 + y2 * y2); p = Math.Atan2(z2, q * (1 - f2)); for (int i = 0; i < 8; i++) { v = A / Math.Sqrt(1 - f2 * Math.Sin(p) * Math.Sin(p)); p = Math.Atan2(z2 + f2 * v * Math.Sin(p), q); } l = Math.Atan2(y2, x2);
            // And onto the flat grid
            double sn = Math.Sin(p), cs = Math.Cos(p), t2 = Math.Tan(p) * Math.Tan(p), nn = (A - B) / (A + B); v = A * F0 / Math.Sqrt(1 - f2 * sn * sn); double r = A * F0 * (1 - f2) / Math.Pow(1 - f2 * sn * sn, 1.5), h2 = v / r - 1, d = p - Lat0, u = p + Lat0, n2 = nn * nn, n3 = n2 * nn;
            double m = B * F0 * ((1 + nn + 1.25 * n2 + 1.25 * n3) * d - (3 * nn + 3 * n2 + 2.625 * n3) * Math.Sin(d) * Math.Cos(u) + (1.875 * n2 + 1.875 * n3) * Math.Sin(2 * d) * Math.Cos(2 * u) - 35 / 24.0 * n3 * Math.Sin(3 * d) * Math.Cos(3 * u)), k = l - Lon0, k2 = k * k;
            return (E0 + k * v * cs + k2 * k * v / 6 * cs * cs * cs * (v / r - t2) + k2 * k2 * k * v / 120 * Math.Pow(cs, 5) * (5 - 18 * t2 + t2 * t2 + 14 * h2 - 58 * t2 * h2),
                m + N0 + k2 * v / 2 * sn * cs + k2 * k2 * v / 24 * sn * cs * cs * cs * (5 - t2 + 9 * h2) + k2 * k2 * k2 * v / 720 * sn * Math.Pow(cs, 5) * (61 - 58 * t2 + t2 * t2));
        }
        /// <summary>The two letters of the 100 km square a place is in, such as NO.</summary>
        public static string Letters(int e, int n) { int c = (int)Math.Floor(e / 100000.0), r = (int)Math.Floor(n / 100000.0), a = 19 - r - (19 - r) % 5 + (c + 10) / 5, b = (19 - r) * 5 % 25 + c % 5; if (a > 7) a++; if (b > 7) b++; return $"{(char)('A' + a)}{(char)('A' + b)}"; }
        /// <summary>Where the 100 km square with these letters starts.</summary>
        public static (int e, int n) Square(string two) { int a = two[0] - 'A', b = two[1] - 'A'; if (a > 7) a--; if (b > 7) b--; return (((a - 2 + 25) % 5 * 5 + b % 5) * 100000, (19 - a / 5 * 5 - b / 5) * 100000); }
    }

    /// <summary>Ground heights for courses in Scotland, from the Scottish Government's open lidar surveys (Open Government Licence v3). The files are hundreds of megabytes,
    /// but they are made of small blocks, so only the blocks under the course are fetched. There are two heights for each spot: the bare ground, and the top of what stands on it.</summary>
    public class Scotland
    {
        public const string Credit = "Ground height: lidar surveys for Scotland, © Crown copyright Scottish Government, Open Government Licence v3.0."; const string Bucket = "https://srsp-open-data.s3.eu-west-2.amazonaws.com/";
        /// <summary>Newest and finest first. Each one only fills what the ones before it left empty.</summary>
        static readonly string[] Surveys = { "coastal/coastal-2025-2026", "national-lidar-programme", "phase-6", "phase-5", "phase-4", "phase-3", "phase-2", "phase-1" };
        const float Step = .5f; readonly Func<string, string> at; readonly Action<string> say; public string Error { get; private set; } float mb;
        public Scotland(Func<string, string> at, Action<string> say) { this.at = at; this.say = say; }
        public static bool Here(double lat, double lon) => lat > 54.6 && lat < 61 && lon > -8.8 && lon < -.7;

        class Tile { public string Key; public double E, N, Wide; }         // south-west corner and width, from the name
        class Head { public int W, H, TW, TH, Pack, Guess; public double E, N, Px; public long[] Off, Len; public float Empty = -9999; }
        class Plan { public double E0, N1; public int W, H; public float[] A; }       // row 0 is the north edge

        /// <summary>Writes ground.tif (bare ground) and above.tif (how far things stand up from it) for a square given in degrees.</summary>
        public IEnumerator Fill(Fetch.Bounds b, int px, string dir)
        {
            Plan ground = null, top = null; yield return Mosaic(b, "dtm", "Ground height", p => ground = p); if (Error != null) yield break; yield return Mosaic(b, "dsm", "Trees and bushes", p => top = p); if (Error != null) yield break;
            say("Fitting the heights to the map"); string bad = null; var t = Task.Run(() =>
            {
                int have = ground.A.Count(v => !float.IsNaN(v)); if (have < ground.A.Length * .4f) { bad = "The Scottish surveys do not cover this course yet."; return; }
                var up = new float[ground.A.Length]; for (int i = 0; i < up.Length; i++) { float v = top.A[i] - ground.A[i]; up[i] = float.IsNaN(v) ? 0 : Mathf.Clamp(v, 0, 60); } Sea(ground);
                HeightTiff.Write(Path.Combine(dir, "above.tif"), Lay(new Plan { E0 = ground.E0, N1 = ground.N1, W = ground.W, H = ground.H, A = up }, b, px), px, px); HeightTiff.Write(Path.Combine(dir, "ground.tif"), Lay(ground, b, px), px, px); File.WriteAllText(Path.Combine(dir, "credit.txt"), Credit);
            }); while (!t.IsCompleted) yield return null; if (t.IsFaulted) { Debug.LogWarning("[studio] " + t.Exception.GetBaseException()); bad = "The Scottish heights could not be read: " + t.Exception.GetBaseException().Message; } Error = bad;
        }
        /// <summary>From the National Grid to a square in degrees, which is what the course maker reads.</summary>
        static float[] Lay(Plan p, Fetch.Bounds b, int px)
        {
            var o = new float[px * px]; Parallel.For(0, px, y => { for (int x = 0; x < px; x++) { var (e, n) = BritishGrid.To(b.north - (y + .5) / px * (b.north - b.south), b.west + (x + .5) / px * (b.east - b.west)); o[y * px + x] = Raster.At(p.A, p.W, p.H, (float)((e - p.E0) / Step - .5), (float)((p.N1 - n) / Step - .5)); } }); return o;
        }
        /// <summary>Lasers get nothing back from open water. Small gaps take the height beside them; the rest is laid flat at the height of the water's edge.</summary>
        static void Sea(Plan p)
        {
            var a = p.A; int w = p.W, h = p.H; for (int pass = 0; pass < 12; pass++) { var b = (float[])a.Clone(); Parallel.For(0, h, y => { for (int x = 0; x < w; x++) { int i = y * w + x; if (!float.IsNaN(a[i])) continue; float s = 0; int n = 0; void Add(int k, bool ok) { if (ok && !float.IsNaN(a[k])) { s += a[k]; n++; } } Add(i - 1, x > 0); Add(i + 1, x < w - 1); Add(i - w, y > 0); Add(i + w, y < h - 1); if (n > 0) b[i] = s / n; } }); a = b; }
            var edge = new List<float>(); for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++) { int i = y * w + x; if (!float.IsNaN(a[i]) && (float.IsNaN(a[i - 1]) || float.IsNaN(a[i + 1]) || float.IsNaN(a[i - w]) || float.IsNaN(a[i + w]))) edge.Add(a[i]); }
            if (edge.Count > 0) { edge.Sort(); float level = edge[edge.Count / 2]; for (int i = 0; i < a.Length; i++) if (float.IsNaN(a[i])) a[i] = level; } p.A = a;
        }

        IEnumerator Mosaic(Fetch.Bounds b, string kind, string what, Action<Plan> done)
        {
            var c = new[] { BritishGrid.To(b.south, b.west), BritishGrid.To(b.south, b.east), BritishGrid.To(b.north, b.west), BritishGrid.To(b.north, b.east) }; double e0 = Math.Floor(c.Min(q => q.e)) - 4, e1 = Math.Ceiling(c.Max(q => q.e)) + 4, n0 = Math.Floor(c.Min(q => q.n)) - 4, n1 = Math.Ceiling(c.Max(q => q.n)) + 4;
            var p = new Plan { E0 = e0, N1 = n1, W = (int)((e1 - e0) / Step), H = (int)((n1 - n0) / Step) }; p.A = Enumerable.Repeat(float.NaN, p.W * p.H).ToArray(); var squares = new HashSet<string>();
            for (int e = (int)Math.Floor(e0 / 10000); e <= (int)Math.Floor(e1 / 10000); e++) for (int n = (int)Math.Floor(n0 / 10000); n <= (int)Math.Floor(n1 / 10000); n++) if (e >= 0 && n >= 0) squares.Add($"{BritishGrid.Letters(e * 10000, n * 10000)}{e % 10}{n % 10}");
            foreach (string s in Surveys)
            {
                if (!p.A.Any(float.IsNaN)) break; foreach (string q in squares)
                {
                    var tiles = new List<Tile>(); yield return Get($"{Bucket}?list-type=2&prefix=lidar/{s}/{kind}/27700/gridded/{q}", 0, 0, what, d => { foreach (Match m in Regex.Matches(System.Text.Encoding.UTF8.GetString(d), "<Key>([^<]+)</Key>")) { var t = Named(m.Groups[1].Value); if (t != null && t.E < e1 && t.E + t.Wide > e0 && t.N < n1 && t.N + t.Wide > n0) tiles.Add(t); } }); if (Error != null) yield break;
                    foreach (var t in tiles) { if (!Gap(p, t.E, t.N, t.E + t.Wide, t.N + t.Wide)) continue; yield return Take(p, t, what); if (Error != null) yield break; }
                }
            }
            done(p);
        }
        /// <summary>NO51 is 10 km wide, NO51NW a quarter of that square, NO5117 one kilometre.</summary>
        static Tile Named(string key)
        {
            var m = Regex.Match(key, @"/([A-Z]{2})(\d\d)(\d\d)?(NE|NW|SE|SW)?_[^/]*\.tif$", RegexOptions.IgnoreCase); if (!m.Success) return null; var (e, n) = BritishGrid.Square(m.Groups[1].Value.ToUpperInvariant()); string d = m.Groups[2].Value, d2 = m.Groups[3].Value, part = m.Groups[4].Value.ToUpperInvariant();
            if (d2 != "") return new Tile { Key = key, E = e + int.Parse(d) * 1000, N = n + int.Parse(d2) * 1000, Wide = 1000 }; double x = e + (d[0] - '0') * 10000, y = n + (d[1] - '0') * 10000; return part == "" ? new Tile { Key = key, E = x, N = y, Wide = 10000 } : new Tile { Key = key, E = x + (part[1] == 'E' ? 5000 : 0), N = y + (part[0] == 'N' ? 5000 : 0), Wide = 5000 };
        }
        static bool Gap(Plan p, double e0, double n0, double e1, double n1)
        {
            int x0 = Math.Max(0, (int)((e0 - p.E0) / Step)), x1 = Math.Min(p.W, (int)((e1 - p.E0) / Step) + 1), y0 = Math.Max(0, (int)((p.N1 - n1) / Step)), y1 = Math.Min(p.H, (int)((p.N1 - n0) / Step) + 1); for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) if (float.IsNaN(p.A[y * p.W + x])) return true; return false;
        }
        /// <summary>Fetches the blocks of one file that lie over gaps, a row of blocks at a time, and fills the gaps from them.</summary>
        IEnumerator Take(Plan p, Tile t, string what)
        {
            string url = Bucket + t.Key; Head h = null; yield return Open(url, what, x => h = x); if (Error != null) yield break; int across = (h.W + h.TW - 1) / h.TW, down = (h.H + h.TH - 1) / h.TH; double bw = h.TW * h.Px, bh = h.TH * h.Px;
            int c0 = Math.Max(0, (int)Math.Floor((p.E0 - h.E) / bw)), c1 = Math.Min(across - 1, (int)Math.Floor((p.E0 + p.W * Step - h.E) / bw)), r0 = Math.Max(0, (int)Math.Floor((h.N - p.N1) / bh)), r1 = Math.Min(down - 1, (int)Math.Floor((h.N - p.N1 + p.H * Step) / bh)); if (c1 < c0 || r1 < r0) yield break;
            int w = (c1 - c0 + 1) * h.TW, tall = (r1 - r0 + 1) * h.TH; var a = Enumerable.Repeat(float.NaN, w * tall).ToArray(); int busy = 0; string bad = null;
            IEnumerator Run(int r, int from, int to)
            {
                long start = h.Off[r * across + from], end = h.Off[r * across + to] + h.Len[r * across + to]; byte[] d = null; var one = new Scotland(at, say); yield return one.Get(url, start, end - start, what, x => d = x); if (one.Error != null) { bad = one.Error; busy--; yield break; } mb += d.Length / 1048576f;
                var job = Task.Run(() => { for (int c = from; c <= to; c++) { int i = r * across + c; if (h.Len[i] == 0) continue; var v = HeightTiff.Block(d, (int)(h.Off[i] - start), (int)h.Len[i], h.Pack, h.Guess, h.TW, h.TH); int x0 = (c - c0) * h.TW, y0 = (r - r0) * h.TH; // The last blocks run past the edge of the file and hold rubbish there
                    for (int y = 0; y < h.TH && r * h.TH + y < h.H; y++) for (int x = 0; x < h.TW && c * h.TW + x < h.W; x++) { float f = v[y * h.TW + x]; a[(y0 + y) * w + x0 + x] = f == h.Empty || float.IsNaN(f) || f < -500 || f > 9000 ? float.NaN : f; } } });
                while (!job.IsCompleted) yield return null; if (job.IsFaulted) bad = "The height file is damaged or in a form this app can't read."; busy--;
            }
            for (int r = r0; r <= r1 && bad == null; r++) for (int c = c0; c <= c1 && bad == null; c++)
            {
                // A block with nothing in it packs down to about a kilobyte
                bool Want(int k) { int i = r * across + k; if (h.Len[i] < 1500) return false; double e = h.E + k * bw, n = h.N - r * bh; return Gap(p, e, n - bh, e + bw, n); } if (!Want(c)) continue; int to = c; while (to < c1 && h.Off[r * across + to + 1] >= h.Off[r * across + to] && h.Off[r * across + to + 1] - h.Off[r * across + to] - h.Len[r * across + to] < 4096 && Want(to + 1)) to++;
                while (busy >= 4) { say($"{what}: {mb:0} MB"); yield return null; } busy++; Host.StartCoroutine(Run(r, c, to)); c = to;
            }
            while (busy > 0) { say($"{what}: {mb:0} MB"); yield return null; } if (bad != null) { Error = bad; yield break; } double ox = h.E + c0 * bw, oy = h.N - r0 * bh;
            var fill = Task.Run(() => Parallel.For(0, p.H, y => { for (int x = 0; x < p.W; x++) { int i = y * p.W + x; if (!float.IsNaN(p.A[i])) continue; float u = (float)((p.E0 + (x + .5) * Step - ox) / h.Px - .5), v = (float)((oy - p.N1 + (y + .5) * Step) / h.Px - .5); if (u < -.51f || v < -.51f || u > w - .49f || v > tall - .49f) continue; float f = Raster.At(a, w, tall, u, v); if (float.IsNaN(f)) f = a[Mathf.Clamp(Mathf.RoundToInt(v), 0, tall - 1) * w + Mathf.Clamp(Mathf.RoundToInt(u), 0, w - 1)]; p.A[i] = f; } })); while (!fill.IsCompleted) yield return null;
        }
        public MonoBehaviour Host;

        /// <summary>Reads what is in a file from its first few kilobytes, and the lists of blocks, wherever in the file they are.</summary>
        IEnumerator Open(string url, string what, Action<Head> done)
        {
            byte[] b = null; yield return Get(url, 0, 65536, what, d => b = d); if (Error != null) yield break; if (b.Length < 16 || b[0] != 'I' || b[1] != 'I') { Error = "The height file is not one this app can read."; yield break; }
            bool big = BitConverter.ToUInt16(b, 2) == 43; long at = big ? BitConverter.ToInt64(b, 8) : BitConverter.ToUInt32(b, 4), home = 0; var d0 = b; if (at + 4096 > b.Length) { yield return Get(url, at, 65536, what, d => d0 = d); if (Error != null) yield break; home = at; }
            int o = (int)(at - home), count = big ? (int)BitConverter.ToInt64(d0, o) : BitConverter.ToUInt16(d0, o), row = big ? 20 : 12; o += big ? 8 : 2; var tag = new Dictionary<int, (int type, byte[] raw)>(); var wanted = new HashSet<int> { 256, 257, 258, 259, 277, 317, 322, 323, 324, 325, 339, 33550, 33922, 42113 };
            for (int i = 0; i < count; i++, o += row)
            {
                int id = BitConverter.ToUInt16(d0, o), type = BitConverter.ToUInt16(d0, o + 2); if (!wanted.Contains(id)) continue; long n = big ? BitConverter.ToInt64(d0, o + 4) : BitConverter.ToUInt32(d0, o + 4); int each = type == 3 ? 2 : type == 4 ? 4 : type == 12 || type == 16 ? 8 : 1, v = o + (big ? 12 : 8); long size = n * each; if (size > 1 << 24) { Error = "The height file is not one this app can read."; yield break; }
                var raw = new byte[size]; if (size <= (big ? 8 : 4)) Array.Copy(d0, v, raw, 0, size); else { long p = big ? BitConverter.ToInt64(d0, v) : BitConverter.ToUInt32(d0, v); if (p >= home && p + size <= home + d0.Length) Array.Copy(d0, p - home, raw, 0, size); else { byte[] far = null; yield return Get(url, p, size, what, d => far = d); if (Error != null) yield break; raw = far; } } tag[id] = (type, raw);
            }
            long[] All(int id, long or) { if (!tag.TryGetValue(id, out var t)) return new[] { or }; int each = t.type == 3 ? 2 : t.type == 4 ? 4 : 8; var r = new long[t.raw.Length / each]; for (int i = 0; i < r.Length; i++) r[i] = each == 2 ? BitConverter.ToUInt16(t.raw, i * 2) : each == 4 ? BitConverter.ToUInt32(t.raw, i * 4) : BitConverter.ToInt64(t.raw, i * 8); return r; }
            if (!tag.ContainsKey(324) || !tag.ContainsKey(33550) || !tag.ContainsKey(33922) || All(258, 0)[0] != 32 || All(339, 1)[0] != 3 || All(277, 1)[0] != 1) { Error = "The height file is not one this app can read."; yield break; }
            double px = BitConverter.ToDouble(tag[33550].raw, 0); var h = new Head { W = (int)All(256, 0)[0], H = (int)All(257, 0)[0], TW = (int)All(322, 0)[0], TH = (int)All(323, 0)[0], Pack = (int)All(259, 1)[0], Guess = (int)All(317, 1)[0], Off = All(324, 0), Len = All(325, 0), Px = px, E = BitConverter.ToDouble(tag[33922].raw, 24), N = BitConverter.ToDouble(tag[33922].raw, 32) };
            if (tag.TryGetValue(42113, out var no) && float.TryParse(System.Text.Encoding.ASCII.GetString(no.raw).Trim('\0', ' '), NumberStyles.Float, CultureInfo.InvariantCulture, out float empty)) h.Empty = empty; done(h);
        }
        /// <summary>Part of a file (size 0: all of it). The survey's storage is made for many small questions, so there is no pause between them; a failed one is asked twice more.</summary>
        IEnumerator Get(string url, long from, long size, string what, Action<byte[]> got)
        {
            for (int i = 0; i < 3; i++)
            {
                Error = null; using var q = UnityWebRequest.Get(at(url)); q.SetRequestHeader("User-Agent", Fetch.Agent); if (size > 0) q.SetRequestHeader("Range", $"bytes={from}-{from + size - 1}"); q.timeout = 120; q.SendWebRequest(); while (!q.isDone) yield return null;
                if (q.result == UnityWebRequest.Result.Success && (size == 0 || q.responseCode == 206)) { got(q.downloadHandler.data); yield break; } Error = q.responseCode == 0 ? $"{what}: no answer. Is this PC online?" : $"{what}: the server answered with error {q.responseCode}."; if (q.responseCode >= 400 && q.responseCode < 500) yield break; float end = Time.realtimeSinceStartup + 2 + 4 * i; while (Time.realtimeSinceStartup < end) yield return null;
            }
        }
    }
}
