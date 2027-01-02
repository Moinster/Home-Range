using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HomeRange.Course
{
    /// <summary>Lays patches of grass blades around the camera: thick close by, thinner and wider further out. The shader does the rest.</summary>
    public class GrassField : MonoBehaviour
    {
        public static int Level = 2;         // 0 to 3, how far out grass is drawn
        static readonly float[] Reach = { 16, 38, 62, 130 }, Close = { 5, 9, 13, 16 };
        /// <summary>How far out the bunches of tall grass stand (the terrain draws those), so the shaders can let them sink away before that.</summary>
        public static float Bunches = 110;
        Mesh near, middle, wide, far, nearFull, middleFull, wideFull; static readonly int Ultra = Shader.PropertyToID("_Ultra"); Material material; Camera cam; readonly List<Matrix4x4>[] sets = { new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>() }; readonly Plane[] planes = new Plane[6]; CourseBuilder land;

        public void Init(CourseBuilder land, Material m, Camera cam) { this.land = land; material = m; this.cam = cam; near = Patch(2, 3400, 1, 1, 0); middle = Patch(4, 3000, 2.1f, 2, 1); wide = Patch(8, 3000, 4.4f, 3, 2); far = Patch(16, 4500, 7.5f, 4, 3); }
        /// <summary>For Ultra: about twice the blades, a little finer, and curved ones up close.</summary>
        void Full() { if (nearFull) return; nearFull = Patch(2, 7600, .72f, 5, 0, 4); middleFull = Patch(4, 7000, 1.45f, 6, 1, 2); wideFull = Patch(8, 7000, 3, 7, 2); }
        void OnDestroy() { Destroy(near); Destroy(middle); Destroy(wide); Destroy(far); if (nearFull) { Destroy(nearFull); Destroy(middleFull); Destroy(wideFull); } }

        static Mesh Patch(float size, int blades, float width, int seed, int level, int parts = 1)
        {
            var r = new System.Random(seed); float R() => (float)r.NextDouble(); int each = parts * 2 + 1; var v = new Vector3[blades * each]; var d = new Vector4[v.Length]; var l = new Vector2[v.Length]; var t = new int[blades * (each - 2) * 3]; int side = Mathf.CeilToInt(Mathf.Sqrt(blades));
            for (int i = 0; i < blades; i++)
            {
                float x = (i % side + R()) / side * size, z = (i / side + R()) / Mathf.Ceil(blades / (float)side) * size, a = R(), b = R(), c = R();
                for (int k = 0; k < each; k++) { int q = i * each + k; bool tip = k == each - 1; v[q] = new Vector3(x, tip ? 1 : k / 2 / (float)parts, z); d[q] = new Vector4(tip ? 0 : k % 2 * 2 - 1, a, b, c); l[q] = new Vector2(width, level); if (k < each - 2) { int w = (i * (each - 2) + k) * 3; t[w] = q; t[w + 1] = q + 1 + k % 2; t[w + 2] = q + 2 - k % 2; } }
            }
            var m = new Mesh { name = "Grass patch", indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(v); m.SetUVs(0, d); m.SetUVs(1, l); m.SetTriangles(t, 0); m.bounds = new Bounds(new Vector3(size / 2, 0, size / 2), new Vector3(size + 1, 60, size + 1)); m.UploadMeshData(true); return m;
        }

        void LateUpdate()
        {
            if (!cam) return; float reach = Reach[Level]; steps[0] = Close[Level]; steps[1] = steps[0] * 2.2f; steps[2] = Level < 3 ? 1e5f : 62; Shader.SetGlobalVector("_GReach", new Vector4(reach, Bunches, 0, 0)); Shader.SetGlobalVector("_GStep", new Vector4(steps[0], steps[1], steps[2], 0)); var p = cam.transform.position; if (p.y - land.HeightAt(p.x, p.z) > reach) return;       // nothing to see from high up
            foreach (var s in sets) s.Clear(); GeometryUtility.CalculateFrustumPlanes(cam, planes); int x0 = Mathf.FloorToInt((p.x - reach) / 16), x1 = Mathf.FloorToInt((p.x + reach) / 16), z0 = Mathf.FloorToInt((p.z - reach) / 16), z1 = Mathf.FloorToInt((p.z + reach) / 16);
            for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) Place(x * 16, z * 16, 16, 3, p, reach);
            bool full = Shader.GetGlobalFloat(Ultra) > .5f; if (full) Full(); Draw(full ? nearFull : near, sets[0]); Draw(full ? middleFull : middle, sets[1]); Draw(full ? wideFull : wide, sets[2]); Draw(far, sets[3]);
        }
        // Grass.shader hands over from one thickness to the next between .8 and 1.1 times these distances, so there both are laid
        readonly float[] steps = new float[3];
        void Place(float x, float z, float size, int set, Vector3 p, float reach)
        {
            float dx = Mathf.Max(x - p.x, 0, p.x - x - size), dz = Mathf.Max(z - p.z, 0, p.z - z - size), d = Mathf.Sqrt(dx * dx + dz * dz); if (d > reach) return; float a = land.HeightAt(x + size / 2, z + size / 2), b = a;
            if (size > 3) for (int i = 0; i < 4; i++) { float y = land.HeightAt(x + i % 2 * size, z + i / 2 * size); a = Mathf.Min(a, y); b = Mathf.Max(b, y); }        // along a cliff the middle can lie far below the grass
            if (!GeometryUtility.TestPlanesAABB(planes, new Bounds(new Vector3(x + size / 2, (a + b) / 2, z + size / 2), new Vector3(size + 1, 3 + size * .6f + b - a, size + 1)))) return;
            float fx = Mathf.Max(Mathf.Abs(x - p.x), Mathf.Abs(x + size - p.x)), fz = Mathf.Max(Mathf.Abs(z - p.z), Mathf.Abs(z + size - p.z)), most = Mathf.Sqrt(fx * fx + fz * fz);
            if ((set == 3 || d < steps[set] * 1.1f) && (set == 0 || most > steps[set - 1] * .8f)) sets[set].Add(Matrix4x4.Translate(new Vector3(x, 0, z))); if (set == 0 || d >= steps[set - 1] * 1.1f) return;
            float h = size / 2; Place(x, z, h, set - 1, p, reach); Place(x + h, z, h, set - 1, p, reach); Place(x, z + h, h, set - 1, p, reach); Place(x + h, z + h, h, set - 1, p, reach);
        }
        void Draw(Mesh m, List<Matrix4x4> at)
        {
            var q = new RenderParams(material) { camera = cam, receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off, worldBounds = new Bounds(cam.transform.position, Vector3.one * (Reach[Level] * 2 + 80)) };
            for (int i = 0; i < at.Count; i += 400) Graphics.RenderMeshInstanced(q, m, 0, at, Mathf.Min(400, at.Count - i), i);
        }
    }
}
