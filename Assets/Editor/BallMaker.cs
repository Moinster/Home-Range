using System.Collections.Generic;
using UnityEngine;

/// <summary>A golf ball with real dimples: a round shape with 336 shallow hollows spread evenly over it. Made once, when the project is built.</summary>
public static class BallMaker
{
    const int Dimples = 336; const float Reach = .0985f, Depth = .0135f;      // of the ball's radius: hollows 4.2 mm across and 0.29 mm deep
    static Vector3[] spots;

    /// <summary>Points on a ball that have pushed each other apart until they are evenly spread.</summary>
    static Vector3[] Spots()
    {
        if (spots != null) return spots; var p = new Vector3[Dimples]; for (int i = 0; i < Dimples; i++) { float y = 1 - (i + .5f) * 2 / Dimples, r = Mathf.Sqrt(1 - y * y), a = i * 2.39996323f; p[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
        for (int step = 0; step < 500; step++)
        {
            float k = .012f * (1 - step / 520f); var q = new Vector3[Dimples];
            for (int i = 0; i < Dimples; i++) { var f = Vector3.zero; for (int j = 0; j < Dimples; j++) { if (i == j) continue; var d = p[i] - p[j]; float s = d.sqrMagnitude; if (s < .3f) f += d / (s * s) * .0045f; } q[i] = (p[i] + Vector3.ClampMagnitude(f, 1) * k).normalized; }
            p = q;
        }
        return spots = p;
    }

    /// <summary>n = squares along one side of the cube the ball is blown up from; an even number. Width 1, like Unity's own sphere.</summary>
    public static Mesh Make(string name, int n)
    {
        var dots = Spots(); var v = new List<Vector3>(); var m = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (var d in dirs)
        {
            var a = new Vector3(d.y, d.z, d.x); var b = Vector3.Cross(d, a); var at = new Dictionary<int, int>(); float T(int i) => Mathf.Tan((i * 2f / n - 1) * Mathf.PI / 4);
            Vector3 P(int i, int j) => (d + a * T(i) + b * T(j)).normalized;
            int Vertex(int i, int j, bool front)      // the two halves have their own picture, so points between them are there twice
            {
                int key = (i * (n + 1) + j) * 2 + (front ? 1 : 0); if (at.TryGetValue(key, out int have)) return have; var p = P(i, j); float best = -2; var c = p; foreach (var s in dots) { float k = Vector3.Dot(s, p); if (k > best) { best = k; c = s; } }
                float far = Mathf.Acos(Mathf.Min(1, best)) / Reach, h = 0, slope = 0; if (far < 1) { float u = 1 - far * far, e = Mathf.SmoothStep(0, 1, (1 - far) / .14f); h = -Depth * u; slope = 2 * Depth * far / Reach * e; }
                var away = Vector3.ProjectOnPlane(p - c, p).normalized; v.Add(p * (1 + h) * .5f); m.Add((p - away * slope).normalized); uv.Add(new Vector2((front ? 0 : .5f) + ((front ? p.x : -p.x) * .49f + .5f) * .5f, p.y * .49f + .5f)); return at[key] = v.Count - 1;
            }
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
            {
                bool front = (P(i, j) + P(i + 1, j + 1)).z < 0; int q0 = Vertex(i, j, front), q1 = Vertex(i + 1, j, front), q2 = Vertex(i + 1, j + 1, front), q3 = Vertex(i, j + 1, front);
                var way = Vector3.Cross(v[q1] - v[q0], v[q2] - v[q0]); if (Vector3.Dot(way, v[q0]) > 0) t.AddRange(new[] { q0, q1, q2, q0, q2, q3 }); else t.AddRange(new[] { q0, q2, q1, q0, q3, q2 });
            }
        }
        var o = new Mesh { name = name }; o.SetVertices(v); o.SetNormals(m); o.SetUVs(0, uv); o.SetTriangles(t, 0); o.RecalculateBounds(); Debug.Log($"[setup] {name}: {v.Count} points"); return o;
    }
}
