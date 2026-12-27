using System.Collections.Generic;
using HomeRange.Course;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>What flies when club or ball meets the ground: sand, turf, blades of grass, water, leaves. Divots stay for the round.</summary>
    public class Impacts : MonoBehaviour
    {
        RangeApp app; ParticleSystem crumbs, haze; Material solid, soft; readonly Queue<GameObject> marks = new Queue<GameObject>(); CourseShot shot; string club, under; public int Divots => marks.Count; public int Thrown { get; private set; }
        static readonly Color Sand = new Color(.86f, .78f, .62f), Soil = new Color(.16f, .10f, .055f), Turf = new Color(.17f, .27f, .06f), Straw = new Color(.45f, .40f, .18f), Water = new Color(.75f, .84f, .88f), Leaf = new Color(.14f, .24f, .05f);

        public void Init(RangeApp app)
        {
            this.app = app; solid = new Material(app.art.spray); soft = new Material(app.art.spray); soft.SetFloat("_Soft", 1); crumbs = Make("Crumbs", solid, 1, 0); haze = Make("Haze", soft, .12f, 1.6f); app.Ball.Struck += Struck; app.Ball.Passed += Passed;
        }
        void OnDestroy() { Destroy(solid); Destroy(soft); foreach (var m in marks) if (m) Destroy(m.GetComponent<MeshFilter>().sharedMesh); }
        ParticleSystem Make(string n, Material m, float gravity, float grow)
        {
            var o = new GameObject(n); o.transform.SetParent(transform); var p = o.AddComponent<ParticleSystem>(); p.Stop(); var a = p.main; a.playOnAwake = false; a.loop = false; a.simulationSpace = ParticleSystemSimulationSpace.World; a.gravityModifier = gravity; a.maxParticles = 2500; a.startSpeed = 0; var e = p.emission; e.enabled = false; var s = p.shape; s.enabled = false;
            var c = p.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(grow > 0 ? .5f : 1, .6f), new GradientAlphaKey(0, 1) }); c.color = g; if (grow > 0) { var z = p.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .4f, 1, 1)); var d = p.limitVelocityOverLifetime; d.enabled = true; d.drag = 2.5f; }
            var r = o.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; return p;
        }
        static float R(float a, float b) => Random.Range(a, b);
        /// <summary>n pieces from one spot, thrown forward (along) and up, in metres and metres a second.</summary>
        void Throw(ParticleSystem p, int n, Vector3 at, Vector3 along, float fwd, float up, float wide, float s0, float s1, Color c, float alpha, float life)
        {
            Thrown += n; var side = Vector3.Cross(Vector3.up, along); for (int i = 0; i < n; i++)
            {
                float k = Mathf.Sqrt(R(.03f, 1)), shade = R(.8f, 1.15f); var e = new ParticleSystem.EmitParams { position = at + along * R(-.04f, .08f) + side * R(-.05f, .05f) + Vector3.up * .015f, velocity = along * fwd * k * R(.6f, 1.1f) + Vector3.up * up * k * R(.5f, 1.1f) + side * R(-wide, wide), startSize = R(s0, s1), rotation = R(0, 360), angularVelocity = R(-300, 300), startLifetime = life * R(.6f, 1.1f), startColor = new Color(c.r * shade, c.g * shade, c.b * shade, alpha) }; p.Emit(e, 1);
            }
        }
        static bool Grassy(string s) => s != null && !(s is "sand" or "beach" or "water" or "rock" or "path" or "road" or "walk");

        void Struck(bool again)
        {
            shot = app.Round?.Last; if (shot == null || shot.Path.Length < 2) { shot = null; return; } if (!again) club = app.Round.LastClub; if (club == "PT") { shot = null; return; }
            var p = shot.From; p.y = app.Course.HeightAt(p.x, p.z); var way = Vector3.ProjectOnPlane(shot.Path[1] - shot.Path[0], Vector3.up).normalized; string s = under = shot.FromLie; bool iron = club != null && !(club[0] == 'D' || club[0] == 'W' || club[0] == 'H');
            if (s == "sand") { Throw(crumbs, iron ? 750 : 260, p, way, 5.5f, 4.6f, 1.2f, .005f, .019f, Sand, 1, 1.4f); Throw(haze, 26, p, way, 4, 3, .9f, .3f, .8f, Sand, .4f, 1.1f); if (!again) Mark(p + way * .06f, way, .2f, .42f, Sand * .62f); }
            else if (Grassy(s))
            {
                bool tall = s == "native", rough = s == "rough" || s == "woodland" || tall; if (iron) { Throw(crumbs, 46, p, way, 4.5f, 3.4f, .7f, .01f, .035f, Soil, 1, 1.3f); Throw(crumbs, 7, p, way, 5.5f, 3.8f, .4f, .045f, .09f, Turf, 1, 1.6f); if (!again) Mark(p + way * .11f, way, rough ? .07f : .085f, rough ? .13f : .19f, Soil); }
                Throw(crumbs, tall ? 120 : rough ? 70 : iron ? 30 : 14, p, way, tall ? 4.2f : 3.8f, tall ? 5 : 3, 1, .008f, tall ? .04f : .026f, tall ? Straw : Turf, 1, 1.5f);
            }
            if (Air.Wet) { Throw(crumbs, 60, p, way, 4, 3, 1.4f, .006f, .016f, Water, .7f, .9f); Throw(haze, 10, p, way, 3, 1.6f, .8f, .2f, .5f, Water, .25f, .7f); }
        }
        void Passed(int i)
        {
            if (shot == null || i < 1 || i >= shot.Path.Length) return; if (i == shot.TreeAt) { var q = shot.Path[i]; Throw(crumbs, 45, q, Vector3.forward, 0, .6f, 1.2f, .03f, .09f, Leaf, 1, 2.2f); }
            if (i < shot.Landing) return; var p = shot.Path[i]; string s = app.Course.SurfaceAt(p.x, p.z); if (i > shot.Landing && s == under) return; under = s; if (i > shot.Landing && s != "water" && s != "sand" && s != "beach") return;
            var v = (p - shot.Path[i - 1]) / Mathf.Max(.004f, shot.Times[i] - shot.Times[i - 1]); float hard = Mathf.Clamp(v.magnitude, 1, 45), k = Mathf.Clamp01(hard / 30); if (i > shot.Landing && hard < 1.2f && s != "water") return; var way = Vector3.ProjectOnPlane(v, Vector3.up).normalized; p.y = app.Course.HeightAt(p.x, p.z); bool first = i == shot.Landing;
            if (s == "water") { app.Course.Map.Motion?.Drop(p, k); Throw(crumbs, (int)(60 + 240 * k), p, way, 1.2f, 2 + 5 * k, 1.1f, .015f, .055f, Water, .85f, 1.5f); Throw(haze, 20, p, way, .6f, 1 + 2.5f * k, .8f, .5f, 1.3f, Water, .5f, 1); }
            else if (s == "sand" || s == "beach") { Throw(crumbs, (int)(20 + 200 * k), p, way, 2.2f * k, 1 + 2.8f * k, .9f, .01f, .034f, Sand, 1, 1.1f); if (first) { Throw(haze, 12, p, way, 1.4f, 1.3f, .5f, .2f, .6f, Sand, .35f, .9f); Mark(p, way, .07f, .08f, Sand * .6f); } }
            else if (Grassy(s) && first) { Throw(crumbs, (int)(6 + 22 * k), p, way, 2, 1.8f * k + .5f, .5f, .008f, .024f, Turf, 1, .9f); if (Air.Wet) Throw(crumbs, 50, p, way, 2.5f, 2.2f, 1, .008f, .02f, Water, .7f, .8f); if (s == "green" && -v.y > 12) Mark(p, way, .022f, .028f, Soil); }
        }
        /// <summary>A flat patch on the ground, turned along the shot; half sizes in metres.</summary>
        void Mark(Vector3 p, Vector3 way, float wide, float lng, Color c)
        {
            var side = Vector3.Cross(Vector3.up, way); Vector3 At(float x, float z) { var q = p + side * x * wide + way * z * lng; q.y = app.Course.HeightAt(q.x, q.z) + .008f; return q; } c = c.linear; c.a = .92f; var m = new Mesh { vertices = new[] { At(-1, -1), At(-1, 1), At(1, 1), At(1, -1) }, uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, colors = new[] { c, c, c, c }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            var o = new GameObject("Divot", typeof(MeshFilter), typeof(MeshRenderer)); o.transform.SetParent(transform); o.GetComponent<MeshFilter>().sharedMesh = m; var r = o.GetComponent<MeshRenderer>(); r.sharedMaterial = solid; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; marks.Enqueue(o); if (marks.Count > 60) { var old = marks.Dequeue(); Destroy(old.GetComponent<MeshFilter>().sharedMesh); Destroy(old); }
        }
    }
}
