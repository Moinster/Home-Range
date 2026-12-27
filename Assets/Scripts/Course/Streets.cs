using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>Roads, sidewalks, driveways, parking lots, pools and courts around a course: thin sheets that follow the ground, painted by their own shader.</summary>
    public class Streets
    {
        const float Cell = 256; static readonly string[] Kinds = { "highway", "road", "street", "drive", "walk", "crossing", "track", "pad", "lot", "pool", "court" };
        /// <summary>What lies on top where two of them cross.</summary>
        static readonly float[] Rank = { .085f, .075f, .065f, .05f, .06f, .10f, .035f, .042f, .04f, .06f, .05f };
        class Part { public List<Vector3> V = new List<Vector3>(); public List<Vector4> U = new List<Vector4>(), K = new List<Vector4>(); public List<int> T = new List<int>(); }
        readonly Dictionary<(int, int), Part> parts = new Dictionary<(int, int), Part>(); readonly CourseBuilder land; readonly float zero; Part here;
        Part At(Vector2 p) { var k = ((int)Mathf.Floor(p.x / Cell), (int)Mathf.Floor(p.y / Cell)); if (!parts.TryGetValue(k, out var o)) parts[k] = o = new Part(); return o; }
        static (int, int) Node(Vector2 p) => (Mathf.RoundToInt(p.x * 20), Mathf.RoundToInt(p.y * 20));

        public Streets(CourseFile c, CourseBuilder land, Material m, Transform root)
        {
            this.land = land; zero = land.Terrain.transform.position.y - (c.low ?? 0); var w = System.Diagnostics.Stopwatch.StartNew(); var roads = c.roads ?? new CourseFile.Road[0]; var lines = roads.Select(r => r.line.Select(p => new Vector2(p[0], p[1])).ToArray()).ToArray();
            // Painted lines stop where roads meet
            var meet = new Dictionary<(int, int), (int arms, float wide, Vector2 at)>(); for (int i = 0; i < roads.Length; i++) if (roads[i].kind is "highway" or "road" or "street") for (int j = 0; j < lines[i].Length; j++) { var n = Node(lines[i][j]); meet.TryGetValue(n, out var q); meet[n] = (q.arms + (j == 0 || j == lines[i].Length - 1 ? 1 : 2), Mathf.Max(q.wide, roads[i].width), lines[i][j]); }
            var joints = meet.Values.Where(q => q.arms > 2).Select(q => (q.at, r: q.wide / 2 + 5)).ToArray(); for (int i = 0; i < roads.Length; i++) try { Ribbon(roads[i], lines[i], joints, i); } catch (Exception e) { Debug.LogWarning("[course] a road was left out: " + e.Message); }
            if (c.lots != null) foreach (var l in c.lots) try { Sheet(l); } catch (Exception e) { Debug.LogWarning("[course] a parking lot was left out: " + e.Message); }
            var home = new GameObject("Streets").transform; home.SetParent(root); int dots = 0; foreach (var p in parts) { var q = p.Value; if (q.T.Count == 0) continue; dots += q.V.Count; var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.SetVertices(q.V); mesh.SetUVs(0, q.U); mesh.SetUVs(1, q.K); mesh.SetTriangles(q.T, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.UploadMeshData(true); var o = new GameObject($"Streets {p.Key}", typeof(MeshFilter), typeof(MeshRenderer), typeof(OwnMesh)); o.transform.SetParent(home); o.GetComponent<MeshFilter>().sharedMesh = mesh; var r = o.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            parts.Clear(); Debug.Log($"[ground] {roads.Length} roads and paths, {dots} points, in {w.ElapsedMilliseconds} ms");
        }
        void Ribbon(CourseFile.Road f, Vector2[] line, (Vector2 at, float r)[] joints, int no)
        {
            if (line.Length < 2) return; int kind = Mathf.Max(0, Array.IndexOf(Kinds, f.kind)); float half = f.width / 2, rank = Rank[kind] + no % 5 * .0015f; bool air = f.up != null && f.up.Length == line.Length, marks = kind < 3; var p = new List<Vector2>(); var y = new List<float>(); for (int i = 0; i < line.Length; i++) { if (i > 0) { float l = Vector2.Distance(line[i - 1], line[i]); int n = Mathf.Max(1, Mathf.CeilToInt(l / 1.5f)); for (int k = 1; k < n; k++) { p.Add(Vector2.Lerp(line[i - 1], line[i], k / (float)n)); if (air) y.Add(Mathf.Lerp(f.up[i - 1], f.up[i], k / (float)n)); } } p.Add(line[i]); if (air) y.Add(f.up[i]); }
            float over = air ? 0 : .3f; p[0] += (p[0] - p[1]).normalized * over; p[p.Count - 1] += (p[p.Count - 1] - p[p.Count - 2]).normalized * over; int across = f.width > 9 ? 6 : f.width > 4 ? 4 : 2, row = across + 3; var near = marks ? joints.Where(j => p.Any(v => (v - j.at).sqrMagnitude < j.r * j.r)).ToArray() : null;
            var gone = new float[p.Count]; for (int i = 1; i < p.Count; i++) gone[i] = gone[i - 1] + Vector2.Distance(p[i - 1], p[i]);
            for (int from = 0; from < p.Count - 1; from += 48)
            {
                here = At(p[from]); int to = Mathf.Min(from + 48, p.Count - 1); for (int i = from; i <= to; i++)
                {
                    var u = i > 0 ? (p[i] - p[i - 1]).normalized : (p[1] - p[0]).normalized; var v = i < p.Count - 1 ? (p[i + 1] - p[i]).normalized : u; var m = (u + v).sqrMagnitude < .1f ? u : (u + v).normalized; var s = new Vector2(-m.y, m.x) / Mathf.Max(.55f, Vector2.Dot(m, u)); float on = marks && !near.Any(j => (p[i] - j.at).sqrMagnitude < j.r * j.r) ? 1 : 0; int first = here.V.Count;
                    for (int k = -1; k <= across + 1; k++) { float a = Mathf.Lerp(-half, half, Mathf.Clamp01(k / (float)across)); var q = p[i] + s * a; float h = air ? y[i] + zero + .05f : land.HeightAt(q.x, q.y) + rank; if (k < 0 || k > across) h -= .22f; here.V.Add(new Vector3(q.x, h, q.y)); here.U.Add(new Vector4(a, gone[i], f.width, kind)); here.K.Add(new Vector4(f.lanes, f.oneway ? 1 : 0, on, no % 17)); }
                    if (i > from) for (int k = 0; k < row - 1; k++) { int a = first - row + k, b = first + k; here.T.Add(a); here.T.Add(a + 1); here.T.Add(b); here.T.Add(b); here.T.Add(a + 1); here.T.Add(b + 1); }
                }
            }
        }
        /// <summary>A flat shape, cut into squares so that it follows the ground.</summary>
        void Sheet(CourseFile.Lot f)
        {
            int kind = Mathf.Max(0, Array.IndexOf(Kinds, f.kind)); var o = f.outline.Select(p => new Vector2(p[0], p[1])).ToList(); float turn = 0; for (int i = 0, j = o.Count - 1; i < o.Count; j = i++) turn += o[j].x * o[i].y - o[i].x * o[j].y; if (turn < 0) o.Reverse(); float x0 = o.Min(p => p.x), x1 = o.Max(p => p.x), z0 = o.Min(p => p.y), z1 = o.Max(p => p.y), rank = Rank[kind], flat = kind == 9 ? o.Max(p => land.HeightAt(p.x, p.y)) : 0; const float S = 2; here = At(new Vector2((x0 + x1) / 2, (z0 + z1) / 2));
            var ax = Vector2.right; float most = 0; for (int i = 0, j = o.Count - 1; i < o.Count; j = i++) { var d = o[i] - o[j]; if (d.magnitude > most) { most = d.magnitude; ax = d.normalized; } } float w = o.Max(p => Vector2.Dot(p, ax)) - o.Min(p => Vector2.Dot(p, ax)), t0 = o.Min(p => Vector2.Dot(p, ax)); var ay = new Vector2(-ax.y, ax.x); float s0 = o.Min(p => Vector2.Dot(p, ay)), l = o.Max(p => Vector2.Dot(p, ay)) - s0;
            int Dot(Vector2 p) { here.V.Add(new Vector3(p.x, (kind == 9 ? flat : land.HeightAt(p.x, p.y)) + rank, p.y)); here.U.Add(new Vector4(Vector2.Dot(p, ax) - t0, Vector2.Dot(p, ay) - s0, w, kind)); here.K.Add(new Vector4(l, 0, 0, 0)); return here.V.Count - 1; }
            for (float z = z0; z < z1; z += S)
            {
                var strip = Half(Half(o, 1, z, 1), 1, z + S, -1); if (strip.Count < 3) continue; for (float x = x0; x < x1; x += S) { var q = Half(Half(strip, 0, x, 1), 0, x + S, -1); if (q.Count < 3) continue; var clean = new List<Vector2>(); foreach (var v in q) if (clean.Count == 0 || (v - clean[clean.Count - 1]).sqrMagnitude > 1e-6f) clean.Add(v); if (clean.Count > 1 && (clean[0] - clean[clean.Count - 1]).sqrMagnitude < 1e-6f) clean.RemoveAt(clean.Count - 1); if (clean.Count < 3) continue; foreach (var (a, b, c) in Town.Cut(clean.ToArray())) { int i = Dot(a), j = Dot(b), k = Dot(c); here.T.Add(i); here.T.Add(k); here.T.Add(j); } }
            }
        }
        /// <summary>The part of a shape on one side of a line along an axis.</summary>
        static List<Vector2> Half(List<Vector2> p, int axis, float at, int side) { var o = new List<Vector2>(); for (int i = 0; i < p.Count; i++) { Vector2 a = p[i], b = p[(i + 1) % p.Count]; float da = (a[axis] - at) * side, db = (b[axis] - at) * side; if (da >= 0) o.Add(a); if (da >= 0 != db >= 0) o.Add(Vector2.Lerp(a, b, da / (da - db))); } return o; }
    }
}
