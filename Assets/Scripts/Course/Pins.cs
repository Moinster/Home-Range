using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>One flag position for every hole of a course: x, z.</summary>
    public class PinSet { public string land; public string name; public float[][] pins; }

    /// <summary>The flag positions of one course: three that come with it, and the player's own, kept outside the course folder so an update never touches them.</summary>
    public class PinBook
    {
        public const float Edge = 1;         // metres a cup stays from the edge of the green
        public static string Dir;            // where the player's sets are saved; null = only until the app closes
        static readonly Dictionary<string, PinBook> open = new Dictionary<string, PinBook>();
        readonly CourseFile course; readonly string id; readonly ushort[] raw; readonly List<PinSet> given = new List<PinSet>(), mine = new List<PinSet>();

        /// <summary>Ask for this before a set is put on the course: its own pins become "Standard".</summary>
        public static PinBook For(CourseFile c) { string id = Path.GetFileName(c.Folder.TrimEnd('/', '\\')); if (!open.TryGetValue(id, out var b)) open[id] = b = new PinBook(c, id); return b; }
        /// <summary>The course was made again: its ground and greens may be different.</summary>
        public static void Forget(string folder) => open.Remove(Path.GetFileName(folder.TrimEnd('/', '\\')));
        PinBook(CourseFile c, string id)
        {
            course = c; this.id = id; var bytes = File.ReadAllBytes(Path.Combine(c.Folder, "height.r16")); raw = new ushort[bytes.Length / 2]; Buffer.BlockCopy(bytes, 0, raw, 0, raw.Length * 2);
            given.Add(new PinSet { name = "Standard", pins = c.holes.Select(h => (float[])h.pin.Clone()).ToArray() });
            given.Add(new PinSet { name = "Front", pins = c.holes.Select((h, i) => Far(i, -1)).ToArray() }); given.Add(new PinSet { name = "Back", pins = c.holes.Select((h, i) => Far(i, 1)).ToArray() }); Read();
        }
        public IEnumerable<PinSet> All => given.Concat(mine);
        public bool IsMine(PinSet s) => mine.Contains(s);
        public PinSet Get(string name) => All.FirstOrDefault(s => s.name == name) ?? given[0];
        public PinSet Copy(PinSet from, string name) { var s = new PinSet { name = Free(name), pins = from.pins.Select(p => (float[])p.Clone()).ToArray() }; mine.Add(s); Save(); return s; }
        public void Rename(PinSet s, string name) { if (!mine.Contains(s) || string.IsNullOrWhiteSpace(name) || name.Trim() == s.name) return; s.name = Free(name); Save(); }
        public void Delete(PinSet s) { if (mine.Remove(s)) Save(); }
        string Free(string name) { name = name.Trim(); if (name.Length > 28) name = name.Substring(0, 28).Trim(); string n = name; for (int i = 2; All.Any(s => string.Equals(s.name, n, StringComparison.OrdinalIgnoreCase)); i++) n = name + " " + i; return n; }

        // ---- The ground ----
        float Height(float x, float z)
        {
            int n = course.heightResolution; float u = Mathf.Clamp((x + course.tee[0]) / course.size * (n - 1), 0, n - 1.001f), v = Mathf.Clamp((z + course.tee[1]) / course.size * (n - 1), 0, n - 1.001f); int i = (int)u, j = (int)v; float a = u - i, b = v - j;
            return Mathf.Lerp(Mathf.Lerp(raw[j * n + i], raw[j * n + i + 1], a), Mathf.Lerp(raw[(j + 1) * n + i], raw[(j + 1) * n + i + 1], a), b) / 65535f * course.heightRange;
        }
        /// <summary>Downhill direction times steepness in percent.</summary>
        public Vector2 Slope(float x, float z) { const float d = .5f; return new Vector2(Height(x - d, z) - Height(x + d, z), Height(x, z - d) - Height(x, z + d)) * 100 / (2 * d); }

        // ---- Where a cup can go ----
        public static Vector2 Middle(CourseFile.Hole h) => new Vector2(h.green.Average(p => p[0]), h.green.Average(p => p[1]));
        /// <summary>The way the hole is played onto the green.</summary>
        public static Vector2 Approach(CourseFile.Hole h) { var from = h.way.Length > 0 ? h.way[h.way.Length - 1] : h.tees.First().Value; return (Middle(h) - new Vector2(from[0], from[1])).normalized; }
        static float ToEdge(float[][] g, Vector2 p)
        {
            float best = 1e9f; for (int i = 0, j = g.Length - 1; i < g.Length; j = i++) { var a = new Vector2(g[j][0], g[j][1]); var ab = new Vector2(g[i][0], g[i][1]) - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude)); best = Mathf.Min(best, Vector2.Distance(p, a + ab * t)); } return best;
        }
        /// <summary>Metres from here to the edge of the green, looking this way.</summary>
        public static float Reach(CourseFile.Hole h, Vector2 p, Vector2 dir) { float s = 0; while (s < 90 && CourseShot.Inside(h.green, p.x + dir.x * s, p.y + dir.y * s)) s += .1f; return s; }
        static IEnumerable<Vector2> Spots(CourseFile.Hole h, float gap, float edge)
        {
            float x0 = h.green.Min(p => p[0]), x1 = h.green.Max(p => p[0]), z0 = h.green.Min(p => p[1]), z1 = h.green.Max(p => p[1]);
            for (float z = z0; z <= z1; z += gap) for (float x = x0; x <= x1; x += gap) if (CourseShot.Inside(h.green, x, z)) { var p = new Vector2(x, z); if (ToEdge(h.green, p) >= edge) yield return p; }
        }
        public bool Fits(int hole, Vector2 p) => CourseShot.Inside(course.holes[hole].green, p.x, p.y) && ToEdge(course.holes[hole].green, p) >= Edge;
        /// <summary>This spot, or the nearest one on the green where a cup fits.</summary>
        public Vector2 Nearest(int hole, Vector2 p) => Fits(hole, p) ? p : Spots(course.holes[hole], .25f, Edge).DefaultIfEmpty(new Vector2(course.holes[hole].pin[0], course.holes[hole].pin[1])).OrderBy(q => (q - p).sqrMagnitude).First();
        /// <summary>A fair spot near the front (-1) or the back (1): four paces in, and not on a steep part when there is a choice.</summary>
        float[] Far(int hole, int way)
        {
            var h = course.holes[hole]; var u = Approach(h); var l = Spots(h, .5f, 3.6f).ToList(); if (l.Count == 0) l = Spots(h, .5f, Edge).ToList(); if (l.Count == 0) return (float[])h.pin.Clone();
            var m = Middle(h); var side = new Vector2(u.y, -u.x); var b = l.OrderByDescending(p => way * Vector2.Dot(p - m, u) - Mathf.Max(0, Slope(p.x, p.y).magnitude - 2) * 3 - Mathf.Abs(Vector2.Dot(p - m, side)) * .15f).First(); return new[] { b.x, b.y };
        }

        // ---- Keeping them ----
        string FilePath => Dir == null ? null : Path.Combine(Dir, id + ".json");
        void Read()
        {
            if (FilePath == null || !File.Exists(FilePath)) return;
            try
            {
                foreach (var s in JsonConvert.DeserializeObject<List<PinSet>>(File.ReadAllText(FilePath)) ?? new List<PinSet>())
                {
                    if (s?.name == null || s.pins == null || s.pins.Length != course.holes.Length) { Debug.LogWarning("[pins] skipped a set that doesn't fit this course"); continue; }
                    if (course.land != null && course.was?.Length == 6 && s.land != course.land) { var w = course.was; foreach (var p in s.pins) if (p?.Length == 2) { float x = p[0], z = p[1]; p[0] = w[0] * x + w[1] * z + w[2]; p[1] = w[3] * x + w[4] * z + w[5]; } }        // saved when this course lay a little differently
                    s.name = Free(s.name); for (int i = 0; i < s.pins.Length; i++) if (s.pins[i] == null || s.pins[i].Length != 2 || !Fits(i, new Vector2(s.pins[i][0], s.pins[i][1]))) s.pins[i] = (float[])given[0].pins[i].Clone(); mine.Add(s);
                }
            }
            catch (Exception e) when (e is JsonException || e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("[pins] could not read, kept as .bad: " + e.Message); try { File.Copy(FilePath, FilePath + ".bad", true); } catch (IOException) { } }
        }
        public void Save()
        {
            if (FilePath == null) return;
            try { Directory.CreateDirectory(Dir); foreach (var s in mine) s.land = course.land; string t = FilePath + ".new"; File.WriteAllText(t, JsonConvert.SerializeObject(mine, Formatting.Indented)); if (File.Exists(FilePath)) File.Replace(t, FilePath, null); else File.Move(t, FilePath); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("[pins] could not save: " + e.Message); }
        }
    }
}
