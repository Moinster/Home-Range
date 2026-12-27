using System.Collections.Generic;
using HomeRange.Course;
using HomeRange.Shots;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>A coloured dot on the grass where each of the session's shots stopped, all in one mesh.</summary>
    public class ShotMarks : MonoBehaviour
    {
        const float Yd = .9144f; CourseBuilder course; Mesh mesh;
        public int Count { get; private set; }
        public void Init(CourseBuilder course, Material m)
        {
            this.course = course; mesh = new Mesh { name = "Shot marks", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }
        public void Show(IEnumerable<Shot> shots, string selected)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); Count = 0;
            void Disc(float x, float z, float r, float up, Color col)
            {
                int b = v.Count; v.Add(new Vector3(x, course.HeightAt(x, z) + up, z)); c.Add(col);
                for (int i = 0; i <= 14; i++) { float a = i * Mathf.PI / 7, px = x + Mathf.Sin(a) * r, pz = z + Mathf.Cos(a) * r; v.Add(new Vector3(px, course.HeightAt(px, pz) + up, pz)); c.Add(col); if (i > 0) { t.Add(b); t.Add(b + i); t.Add(b + i + 1); } }
            }
            foreach (var s in shots)
            {
                float x = (float)s.RestRight * Yd, z = (float)s.RestDown * Yd, r = .22f + Mathf.Max(0, z) * .0025f; var col = BallView.ClubColor(s.Key); col = col.linear; col.a = .95f; Count++;
                if (s.Id == selected) Disc(x, z, r * 1.75f, .035f, Color.white); Disc(x, z, r, .05f, col);
            }
            mesh.Clear(); mesh.SetVertices(v); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
        }
    }
}
