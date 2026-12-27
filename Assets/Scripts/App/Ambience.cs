using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HomeRange.Course;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>What sounds by itself around the player: wind, leaves, rain, the sea, streams, waterfalls, birds, crickets and the murmur of a crowd. Nothing is written in a course for it. It is all read from the
    /// course that was built (its trees, water, shore and models), so courses that players make have it too.</summary>
    public class Ambience : MonoBehaviour
    {
        class Bed { public string Name; public AudioSource Out; public Sounds.Group Of; public float Want, Now; }
        RangeApp app; Sounds sounds; readonly Dictionary<string, Bed> beds = new Dictionary<string, Bed>(); readonly List<(Vector3 at, float soft, float open)> shore = new List<(Vector3, float, float)>(); readonly List<(Vector3 at, float strong)> brooks = new List<(Vector3, float)>(); readonly List<(Bounds box, bool small)> falls = new List<(Bounds, bool)>(); readonly List<Bounds> stands = new List<Bounds>();
        float nextLook, nextBird = 4, sea = 999, still; Vector3 ballWas; int leavesNear, woods; bool mountain;
        /// <summary>Is the sea within earshot?</summary>
        public bool Seaside => sea < 220;
        /// <summary>For tests: what was found on the course, and how loud everything is right now, before the sliders.</summary>
        public string Found => $"{shore.Count} shore, {brooks.Count} stream, {falls.Count} waterfall or fountain, {stands.Count} stand"; public bool Ready { get; private set; }
        public Vector3? Spot(string kind) => kind == "shore" ? shore.Count > 0 ? shore.OrderBy(s => Mathf.Abs(s.soft - .8f)).First().at : null : kind == "rocks" ? shore.Count > 0 ? shore.OrderBy(s => s.soft - s.open).First().at : null : kind == "brook" ? brooks.Count > 0 ? brooks.OrderByDescending(s => s.strong).First().at : null : kind == "falls" ? falls.Count > 0 ? falls[0].box.center : null : stands.Count > 0 ? stands[0].center : (Vector3?)null;
        public float Loud(string bed) => beds.TryGetValue(bed, out var b) ? b.Now : 0;

        public void Init(RangeApp app, Sounds sounds)
        {
            this.app = app; this.sounds = sounds; void Make(string n, float blend, float near, float spread, Sounds.Group g = Sounds.Group.Nature) { var clip = app.art.sounds?.FirstOrDefault(s => s.name == n)?.takes.FirstOrDefault(); if (!clip) return; var o = new GameObject(n); o.transform.SetParent(transform); var a = o.AddComponent<AudioSource>(); a.playOnAwake = false; a.loop = true; a.clip = clip; a.dopplerLevel = 0; a.spatialBlend = blend; a.minDistance = near; a.maxDistance = 900; a.spread = spread; a.rolloffMode = AudioRolloffMode.Logarithmic; a.time = Random.Range(0, clip.length * .9f); beds[n] = new Bed { Name = n, Out = a, Of = g }; }
            Make("loop_wind", 0, 1, 0); Make("loop_trees", 0, 1, 0); Make("loop_rain", 0, 1, 0); Make("loop_crickets", 0, 1, 0); Make("loop_surf", .85f, 22, 140); Make("loop_surf_rocks", .85f, 22, 120); Make("loop_brook", .9f, 5, 70); Make("loop_falls", .9f, 14, 90); Make("loop_crowd", .8f, 35, 150, Sounds.Group.Crowd);
            var c = app.Course.Info; mountain = c.Playable && !c.coast && c.heightRange > 120; if (app.Course.Made != null) foreach (var (met, at) in app.Course.Made.Pieces()) { string m = met.ToLowerInvariant(); if (m.StartsWith("fans:")) stands.Add(at.bounds); else if (m.Contains("waterfall")) falls.Add((at.bounds, false)); else if (m.Contains("fountain") && m.Contains("water")) falls.Add((at.bounds, true)); }
            StartCoroutine(Search());
        }
        /// <summary>Finds the shore and running water, a strip of the course at a time.</summary>
        IEnumerator Search()
        {
            var c = app.Course.Info; var w = app.Course.Map.Water; if (w == null) { Ready = true; yield break; } var clock = System.Diagnostics.Stopwatch.StartNew(); float floor = app.Course.Terrain.transform.position.y; Vector3 World(float x, float z, float y) => new Vector3(x - c.tee[0], y + floor, z - c.tee[1]);
            const float S = 8, B = 3; if (w.Coast != null) for (float z = S; z < c.size - S; z += S) { for (float x = S; x < c.size - S; x += S) if (Mathf.Abs(w.Coast.Far(x, z)) < S * .6f) shore.Add((World(x, z, w.Coast.Level), w.Coast.Gentle(x, z), w.Coast.Open(x, z))); if (clock.ElapsedMilliseconds > 4) { yield return null; clock.Restart(); } }
            for (float z = B * 2; z < c.size - B * 2; z += B)
            {
                for (float x = B * 2; x < c.size - B * 2; x += B)
                {
                    float y = w.Top(x, z); if (float.IsNaN(y) || w.Coast != null && w.Coast.Far(x, z) > -25 && Mathf.Abs(y - w.Coast.Level) < .4f) continue; float drop = 0; for (int i = 0; i < 4; i++) { float q = w.Top(x + (i == 0 ? B : i == 1 ? -B : 0), z + (i == 2 ? B : i == 3 ? -B : 0)); if (!float.IsNaN(q)) drop = Mathf.Max(drop, Mathf.Abs(q - y)); }
                    if (drop > .05f) brooks.Add((World(x, z, y), Mathf.Clamp01(.35f + drop * 1.6f)));
                }
                if (clock.ElapsedMilliseconds > 4) { yield return null; clock.Restart(); }
            }
            Ready = true;
        }
        /// <summary>The nearest spectators within this many metres.</summary>
        public bool Fans(Vector3 p, float within, out Vector3 at) { at = p; float best = within; foreach (var b in stands) { var q = b.ClosestPoint(p); float d = Vector3.Distance(p, q); if (d < best) { best = d; at = q; } } return best < within; }

        void Update()
        {
            if (Time.time > nextLook) { nextLook = Time.time + .5f; Look(); }
            foreach (var b in beds.Values)
            {
                b.Now = Mathf.MoveTowards(b.Now, b.Want, Time.deltaTime * .4f); float v = b.Now * sounds.Level(b.Of) * (b.Of == Sounds.Group.Nature ? .8f : 1); if (b.Name == "loop_wind" || b.Name == "loop_trees") v *= .7f + .6f * Mathf.PerlinNoise(Time.time * .13f, b.Name.Length); b.Out.volume = Mathf.Clamp01(v); if (v > .0015f && !b.Out.isPlaying) b.Out.Play(); else if (v <= .0015f && b.Out.isPlaying) b.Out.Pause();
            }
            // Birds call one at a time, each from its own tree
            if (Time.time > nextBird) { int time = app.Options.time; nextBird = Time.time + Random.Range(2.5f, 6.5f) * (time == 0 ? .7f : time == 1 ? 1 : time == 2 ? 1.6f : 1.8f) * (Air.Wet ? 4 : app.Options.sky == 2 ? 1.4f : 1); Sing(); }
        }
        void Want(string bed, float gain, Vector3? at = null) { if (!beds.TryGetValue(bed, out var b)) return; b.Want = gain; if (at.HasValue) b.Out.transform.position = b.Now < .01f ? at.Value : Vector3.MoveTowards(b.Out.transform.position, at.Value, Mathf.Max(6, Vector3.Distance(b.Out.transform.position, at.Value) * .5f)); }
        void Look()
        {
            var cam = app.cam.transform.position; var o = app.Options; float mph = FlagWave.Mph; leavesNear = woods = 0; foreach (var t in app.Course.Info.trees) { float dx = t[1] - cam.x, dz = t[2] - cam.z, d = dx * dx + dz * dz; if (d < 2500) leavesNear++; if (d < 14400) woods++; }
            Want("loop_wind", .04f + .75f * Mathf.Pow(Mathf.Clamp01(mph / 24), 1.3f) + (mountain ? .06f : 0)); Want("loop_trees", Mathf.Clamp01(leavesNear / 14f) * (.03f + .6f * Mathf.Clamp01(mph / 22))); Want("loop_rain", Air.Wet ? .75f : 0); Want("loop_crickets", o.time == 3 && !Air.Wet && !Seaside && !mountain ? .32f : 0);
            // The nearest piece of shore; a beach hisses, rocks boom
            sea = 999; (Vector3 at, float soft, float open) s = default; foreach (var q in shore) { float d = Vector3.Distance(q.at, cam); if (d < sea) { sea = d; s = q; } } if (shore.Count > 0) { float swell = (.3f + .7f * s.open) * (.8f + .4f * Mathf.Clamp01(mph / 22)); Want("loop_surf", swell * Mathf.Lerp(.35f, .9f, s.soft), s.at); Want("loop_surf_rocks", swell * Mathf.Lerp(.95f, .15f, s.soft), s.at); }
            float near = 60; (Vector3 at, float strong) r = default; foreach (var q in brooks) { float d = Vector3.Distance(q.at, cam); if (d < near) { near = d; r = q; } } Want("loop_brook", near < 60 ? r.strong * .7f : 0, near < 60 ? r.at : (Vector3?)null);
            near = 260; (Bounds box, bool small) f = default; foreach (var q in falls) { float d = Mathf.Sqrt(q.box.SqrDistance(cam)) * (q.small ? 2.2f : 1); if (d < near) { near = d; f = q; } } Want("loop_falls", near < 260 ? f.small ? .4f : .95f : 0, near < 260 ? f.box.ClosestPoint(cam) : (Vector3?)null);
            // The crowd talks between shots and goes quiet once the player stands ready
            var ball = app.Ball.Flying ? app.Ball.Position : app.Round?.Ball ?? app.Ball.Position; if (app.Ball.Flying || (ball - ballWas).sqrMagnitude > .01f || app.hud.Busy) still = Time.time; ballWas = ball; bool here = Fans(cam, 260, out var fans); Want("loop_crowd", !here ? 0 : app.Ball.Flying ? .3f : Time.time - still > 5 ? .07f : .6f, here ? fans : (Vector3?)null);
        }
        public string Bird { get; private set; }
        void Sing()
        {
            var cam = app.cam.transform.position; bool gulls = sea < 160 || Seaside && Random.value < .4f; if (woods < 3 && !gulls || o3() && Random.value < .5f) return; bool o3() => app.Options.time == 3 && !Seaside;
            string[] who = gulls && (woods < 3 || Random.value < .65f) ? new[] { "gull" } : app.Course.Info.coast ? new[] { "bird_sparrow", "bird_crow", "bird_dove", "bird_sparrow" } : mountain ? new[] { "bird_chickadee", "bird_crow", "bird_robin", "bird_chickadee", "bird_sparrow" } : new[] { "bird_robin", "bird_cardinal", "bird_chickadee", "bird_sparrow", "bird_dove", "bird_crow", "bird_robin", "bird_cardinal" };
            Bird = who[Random.Range(0, who.Length)]; float a = Random.Range(0, 6.283f), d = Random.Range(18f, 75f); var p = cam + new Vector3(Mathf.Cos(a) * d, Random.Range(4f, 12f), Mathf.Sin(a) * d); sounds.Play(Bird, Sounds.Group.Nature, p, Random.Range(.45f, .9f), 1, .9f, Bird == "gull" || Bird == "bird_crow" ? 16 : 11);
        }
    }
}
