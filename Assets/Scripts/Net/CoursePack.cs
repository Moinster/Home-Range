using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using HomeRange.Course;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HomeRange.Net
{
    /// <summary>What a course is made of: the files needed to play it, each with its fingerprint. Two PCs have the same course when the fingerprints of the ground, the outlines and the things on it are the same, whatever their folders are called.</summary>
    public class CoursePack
    {
        public class Item { public string path, sha; public long size; }
        public string id, name, place, credit; public int holes, par; public string[] tees; public int[] yards; public List<Item> files = new List<Item>();
        [JsonIgnore] public long Size => files.Sum(f => f.size);
        [JsonIgnore] public string Folder;

        const long MostFile = 800L << 20, MostAll = 2L << 30; const int MostFiles = 600;
        static readonly string[] Main = { "course.json", "height.r16", "surface.png", "models.glb", "models.json", "plants.json" }, Extra = { "photo.jpg", "map.jpg" };      // the designer's working files are not in here
        static readonly Regex Plain = new Regex(@"^[\p{L}\p{N}_][\p{L}\p{N} _.()&'+,-]{0,99}$"), Reserved = new Regex(@"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", RegexOptions.IgnoreCase);
        static readonly string[] LookEnds = { ".json", ".png", ".jpg", ".jpeg", ".glb", ".txt" };
        static bool Name(string n) => n != null && Plain.IsMatch(n) && !Reserved.IsMatch(n) && !n.EndsWith(".") && !n.EndsWith(" ") && !n.Contains("..");
        static bool InLook(string p) => p.StartsWith("look/") && Name(p.Substring(5)) && LookEnds.Contains(Path.GetExtension(p).ToLowerInvariant());
        static bool Note(string p) => Name(p) && p.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);
        /// <summary>Only these can come over the line: known files right in the course's folder, and pictures, models and texts in its look folder.</summary>
        public static bool Allowed(string p) => p != null && (Main.Contains(p) || Extra.Contains(p) || Note(p) || InLook(p));
        static bool Matters(string p) => Main.Contains(p) || p.StartsWith("look/") && !p.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);

        static readonly Dictionary<string, (string stamp, CoursePack pack)> known = new Dictionary<string, (string, CoursePack)>(); static readonly object gate = new object();
        static IEnumerable<string> Paths(string folder)
        {
            foreach (var f in Main.Concat(Extra)) if (File.Exists(Path.Combine(folder, f))) yield return f; foreach (var f in Directory.GetFiles(folder, "*.txt").Select(Path.GetFileName).Where(Note).OrderBy(f => f, StringComparer.Ordinal)) yield return f;
            string look = Path.Combine(folder, "look"); if (Directory.Exists(look)) foreach (var f in Directory.GetFiles(look).Select(f => "look/" + Path.GetFileName(f)).Where(InLook).OrderBy(f => f, StringComparer.Ordinal)) yield return f;
        }
        /// <summary>Reads every file once, so call it off the game's own thread. Remembered until a file changes.</summary>
        public static CoursePack Of(string folder)
        {
            folder = Path.GetFullPath(folder); var paths = Paths(folder).ToList(); string stamp = string.Join("|", paths.Select(p => { var i = new FileInfo(Path.Combine(folder, p)); return p + i.Length + "." + i.LastWriteTimeUtc.Ticks; })); lock (gate) if (known.TryGetValue(folder, out var k) && k.stamp == stamp) return k.pack;
            var c = CourseFile.Load(folder); if (!c.Playable) throw new InvalidDataException("not a course"); var o = new CoursePack { Folder = folder, name = c.name, place = c.place, credit = c.credit, holes = c.holes.Length, par = c.Par, tees = c.teeSets, yards = c.teeSets.Select(t => c.holes.Sum(h => h.card[t])).ToArray() };
            foreach (var p in paths) using (var f = File.OpenRead(Path.Combine(folder, p))) using (var h = SHA256.Create()) o.files.Add(new Item { path = p, size = f.Length, sha = Hex(h.ComputeHash(f)) });
            o.id = o.Print(); lock (gate) known[folder] = (stamp, o); return o;
        }
        string Print() { using (var h = SHA256.Create()) return Hex(h.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", files.Where(f => Matters(f.path)).OrderBy(f => f.path, StringComparer.Ordinal).Select(f => f.path + " " + f.sha))))).Substring(0, 32); }
        static string Hex(byte[] b) => string.Concat(b.Select(x => x.ToString("x2")));

        /// <summary>A pack another PC describes. Null when anything in it isn't as it should be.</summary>
        public static CoursePack Read(JToken j)
        {
            CoursePack p; try { p = j?.ToObject<CoursePack>(); } catch (Exception e) when (e is JsonException || e is ArgumentException || e is FormatException || e is OverflowException) { return null; }
            if (p?.files == null || p.tees == null || p.tees.Length < 1 || p.tees.Length > 20 || p.tees.Any(string.IsNullOrEmpty) || p.yards?.Length != p.tees.Length || p.holes < 1 || p.holes > 36 || p.files.Count > MostFiles) return null; string Cut(string s, int n) => s == null ? "" : new string(s.Where(c => !char.IsControl(c)).Take(n).ToArray()); p.name = Cut(p.name, 80); p.place = Cut(p.place, 80); p.credit = Cut(p.credit, 400);
            if (p.files.Any(f => f == null || !Allowed(f.path) || f.size < 0 || f.size > MostFile || f.sha == null || !Regex.IsMatch(f.sha, "^[0-9a-f]{64}$")) || p.files.Select(f => f.path.ToLowerInvariant()).Distinct().Count() != p.files.Count || p.Size > MostAll || new[] { "course.json", "height.r16", "surface.png" }.Any(n => p.files.All(f => f.path != n))) return null;
            p.id = p.Print(); return p;
        }
        /// <summary>The folder on this PC that holds this very course, or null. Only compares files in full where the sizes match.</summary>
        public string Find(IEnumerable<string> folders)
        {
            foreach (var d in folders) try { if (files.Where(f => Main.Contains(f.path)).All(f => { var i = new FileInfo(Path.Combine(d, f.path)); return i.Exists && i.Length == f.size; }) && Of(d).id == id) return d; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException || e is InvalidDataException || e is NullReferenceException) { }
            return null;
        }

        // ---- The host's side ----
        /// <summary>Sends the files one after the other. skip: those the player already has from an earlier try.</summary>
        public async Task Give(TcpClient c, Stream s, HashSet<string> skip, Func<bool> still)
        {
            var b = new byte[128 * 1024]; foreach (var f in files) { if (skip.Contains(f.path)) continue; using (var r = File.OpenRead(Path.Combine(Folder, f.path))) { if (r.Length != f.size) return; int n; while ((n = await r.ReadAsync(b, 0, b.Length).ConfigureAwait(false)) > 0) { if (!still()) return; var w = s.WriteAsync(b, 0, n); if (await Task.WhenAny(w, Task.Delay(30000)).ConfigureAwait(false) != w) { c.Close(); _ = w.ContinueWith(x => x.Exception); return; } await w.ConfigureAwait(false); } } }
            c.Client.Shutdown(SocketShutdown.Send); var end = s.ReadAsync(b, 0, 1); await Task.WhenAny(end, Task.Delay(30000)).ConfigureAwait(false); _ = end.ContinueWith(x => x.Exception);      // the other end closes when it has everything
        }

        // ---- The player's side ----
        long got; [JsonIgnore] public long Got => Interlocked.Read(ref got);
        static string Print(string file) { using (var f = File.OpenRead(file)) using (var h = SHA256.Create()) return Hex(h.ComputeHash(f)); }
        /// <summary>Fetches the course straight from the host into a folder of its own, checks every file, and only then puts it with the other courses. It never replaces a course that is there already.</summary>
        public async Task<string> Fetch(string host, int port, string ticket, string courses, string incoming, string from, CancellationToken stop)
        {
            string at = Path.Combine(incoming, id); Directory.CreateDirectory(Path.Combine(at)); var root = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(at))); if (root.AvailableFreeSpace < Size + (200L << 20)) throw new IOException($"There is not enough room on drive {root.Name.TrimEnd('\\')} for this course.");
            var have = new List<string>(); Interlocked.Exchange(ref got, 0); foreach (var f in files) { string p = Path.Combine(at, f.path); if (File.Exists(p) && new FileInfo(p).Length == f.size && Print(p) == f.sha) { have.Add(f.path); Interlocked.Add(ref got, f.size); } }
            if (have.Count < files.Count) using (var c = await Wire.Dial(host, port, 10000).ConfigureAwait(false)) using (stop.Register(c.Close))
            {
                var s = c.GetStream(); await Wire.Within(Wire.Read(s, Wire.Small), 10000, c).ConfigureAwait(false); await Wire.Write(s, new JObject { ["t"] = "course", ["v"] = Wire.Version, ["ticket"] = ticket, ["id"] = id, ["have"] = new JArray(have) }).ConfigureAwait(false);
                var a = await Wire.Within(Wire.Read(s, Wire.Small), 30000, c).ConfigureAwait(false); if ((string)a["t"] != "files") throw new IOException((string)a["text"] ?? "The host said no.");
                var b = new byte[128 * 1024]; foreach (var f in files)
                {
                    if (have.Contains(f.path)) continue; string p = Path.Combine(at, f.path); Directory.CreateDirectory(Path.GetDirectoryName(p));
                    using (var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256)) { using (var w = File.Create(p)) { long left = f.size; while (left > 0) { stop.ThrowIfCancellationRequested(); int n = await Wire.Within(s.ReadAsync(b, 0, (int)Math.Min(b.Length, left)), 30000, c).ConfigureAwait(false); if (n <= 0) throw new EndOfStreamException(); w.Write(b, 0, n); h.AppendData(b, 0, n); left -= n; Interlocked.Add(ref got, n); } } if (Hex(h.GetHashAndReset()) != f.sha) { File.Delete(p); throw new IOException($"{f.path} did not arrive in one piece. The host may have changed the course. Try again."); } }
                }
            }
            stop.ThrowIfCancellationRequested(); var known = new HashSet<string>(files.Select(f => f.path)); foreach (var f in Directory.GetFiles(at, "*", SearchOption.AllDirectories)) if (!known.Contains(f.Substring(at.Length + 1).Replace('\\', '/'))) File.Delete(f);
            string bad = Sound(at); if (bad != null) { Directory.Delete(at, true); throw new IOException(bad); }
            File.WriteAllText(Path.Combine(at, Mark), new JObject { ["from"] = from, ["on"] = DateTime.Now.ToString("yyyy-MM-dd") }.ToString()); string slug = Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-'); if (slug.Length > 40) slug = slug.Substring(0, 40).Trim('-'); string to = Path.Combine(courses, $"from-{(slug == "" ? "course" : slug)}-{id.Substring(0, 6)}"); for (int i = 2; Directory.Exists(to); i++) to = Path.Combine(courses, $"from-{slug}-{id.Substring(0, 6)}-{i}"); Directory.CreateDirectory(courses); Directory.Move(at, to); return to;
        }
        /// <summary>The note in a course that came from another player.</summary>
        public const string Mark = "from.json";
        public static string From(string folder) { try { string f = Path.Combine(folder, Mark); return File.Exists(f) ? (string)JObject.Parse(File.ReadAllText(f))["from"] ?? "another player" : null; } catch (Exception e) when (e is IOException || e is JsonException) { return "another player"; } }
        /// <summary>Would the game be able to open it?</summary>
        static string Sound(string folder)
        {
            const string No = "The course that arrived can't be played."; try
            {
                var c = CourseFile.Load(folder); int n = c.heightResolution; bool P(float[] p) => p != null && p.Length >= 2 && p.All(v => !float.IsNaN(v) && Math.Abs(v) < 20000);
                bool ok = c.Playable && n >= 33 && n <= 4097 && new FileInfo(Path.Combine(folder, "height.r16")).Length == (long)n * n * 2 && c.size > 50 && c.size < 20000 && c.heightRange > 0 && c.heightRange < 9000 && P(c.tee) && c.teeSets?.Length > 0 && c.surfaces?.Length > 0 && c.trees != null && c.trees.Length < 200000 && c.holes.All(h => P(h.pin) && h.green?.Length > 2 && h.green.All(P) && h.way != null && h.way.All(P) && h.tees != null && h.card != null && c.teeSets.All(t => h.tees.TryGetValue(t, out var q) && P(q) && h.card.ContainsKey(t))); return ok ? null : No;
            }
            catch (Exception e) when (e is IOException || e is JsonException || e is NullReferenceException || e is ArgumentException) { return No; }
        }
    }
}
