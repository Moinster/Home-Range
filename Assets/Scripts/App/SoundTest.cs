using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HomeRange.Course;
using HomeRange.Flight;
using HomeRange.Shots;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>Checks which sounds play and how loud they come out: -capture folder -course folder -sounds 1. Recordings of the real mix land in the folder; the speakers stay silent.</summary>
    public class SoundTest : MonoBehaviour
    {
        RangeApp app; Ear ear; string dir; readonly List<string> heard = new List<string>(); int bad;
        void Check(string what, bool ok) { if (ok) Debug.Log("[sound] ok " + what); else { bad++; Debug.LogError("[sound] FAIL " + what); } }
        static string Db(float v) => v < 1e-5f ? "silent" : $"{20 * Mathf.Log10(v):0} dB";
        IEnumerator Take(string name, float seconds) { ear.Begin(); yield return new WaitForSecondsRealtime(seconds); var r = ear.End(Path.Combine(dir, name + ".wav")); peak = r.peak; rms = r.rms; Debug.Log($"[sound] {name}: peak {Db(r.peak)}, average {Db(r.rms)}"); }
        float peak, rms;
        Shot Make(string club, float mph, float up, float spin) => new Shot { Id = System.Guid.NewGuid().ToString(), Club = club, Device = "Demo", IsDemo = true, Ts = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), Launch = new LaunchData { BallSpeedMph = mph, LaunchDeg = up, SpinRpm = spin } };
        IEnumerator Hit(Shot s) { heard.Clear(); app.Play(s); yield return null; float end = Time.realtimeSinceStartup + 25; while (app.Ball.Flying && Time.realtimeSinceStartup < end) yield return null; yield return new WaitForSecondsRealtime(.2f); }
        string Heard => string.Join(", ", heard);

        public IEnumerator Run(RangeApp app, CaptureRun run)
        {
            this.app = app; dir = RangeApp.Arg("-capture"); ear = app.cam.GetComponent<Ear>(); var o = app.Options; var a = app.Sound.Around; app.Sound.Played += (n, g, v) => { if (g != Sounds.Group.Nature) heard.Add(n); }; yield return new WaitForSecondsRealtime(3); var round = app.Round; var land = app.Course;
            Check($"{app.Sound.Names.Count()} sounds are in the build, each with takes", app.art.sounds.Length > 55 && app.art.sounds.All(s => s.takes.Length > 0 && s.takes.All(t => t && t.length > .05f)));
            foreach (string s in GroundMap.Names.Select(Sounds.Lands).Distinct()) Check("landing sound " + s, app.Sound.Has(s));
            foreach (var c in Club.All) foreach (string lie in GroundMap.Names.Append("mat").Append("othergreen")) foreach (var m in Sounds.Strike(Make(c.Code, 60, 15, 3000), lie, true)) if (!app.Sound.Has(m.Name)) Check($"{c.Code} from {lie}: {m.Name}", false);
            float until = Time.realtimeSinceStartup + 30; while (!a.Ready && Time.realtimeSinceStartup < until) yield return null; Check("the course was searched: " + a.Found, a.Ready);
            if (land.Made != null) foreach (var g in land.Made.Pieces().Select(p => p.met).Distinct().GroupBy(Sounds.Hits)) { Check("model sound " + g.Key, app.Sound.Has(g.Key)); Debug.Log($"[sound] {g.Key} <- {string.Join(" | ", g.Select(m => System.Text.RegularExpressions.Regex.Replace(m, "[0-9]+", "#")).Distinct())}"); }

            // How the place sounds
            o.wind = 2; o.time = 1; o.sky = 0; app.Sky.Apply(); yield return new WaitForSecondsRealtime(3); yield return Take("place-breezy", 5); float breezy = rms; Check("the place can be heard", rms > .001f); Check("nothing clips", peak < .99f);
            o.natureSounds = false; yield return new WaitForSecondsRealtime(.6f); yield return Take("place-off", 1.5f); Check("nature can be turned off", rms < .0005f); o.natureSounds = true;
            o.sky = 3; o.wind = 3; app.Sky.Apply(); yield return new WaitForSecondsRealtime(3); yield return Take("place-storm", 4); Check("rain and strong wind are louder", rms > breezy); o.sky = 0; o.time = 3; o.wind = 1; app.Sky.Apply(); yield return new WaitForSecondsRealtime(3); yield return Take("place-sunset", 4); Check("crickets at sunset, inland only", (a.Loud("loop_crickets") > 0) == (!a.Seaside && !(!land.Info.coast && land.Info.Playable && land.Info.heightRange > 120))); o.time = 2; app.Sky.Apply();
            app.Rig.enabled = false; foreach (var (kind, bed) in new[] { ("shore", "loop_surf"), ("rocks", "loop_surf_rocks"), ("brook", "loop_brook"), ("falls", "loop_falls"), ("stand", "loop_crowd") })
            {
                if (!(a.Spot(kind) is Vector3 at)) continue; o.natureSounds = kind != "stand"; app.cam.transform.position = at + new Vector3(6, 4, 6); yield return new WaitForSecondsRealtime(3.5f); yield return Take("by-" + kind, 4); float near = rms; Check($"{kind} plays {bed}: {a.Loud(bed):0.00}", a.Loud(bed) > .05f); app.cam.transform.position = at + new Vector3(0, kind == "stand" ? 150 : 90, 0); yield return new WaitForSecondsRealtime(3); yield return Take("far-" + kind, 2); Check($"{kind} fades with distance", rms < near); o.natureSounds = true;
            }
            app.Rig.enabled = true; app.Rig.Snap();

            // Shots, only their own sound
            o.natureSounds = false; if (round == null)
            {
                yield return Hit(Make("DR", 150, 13, 2600)); Check("driver on the range: " + Heard, heard[0] == "strike_driver" && !heard.Contains("turf_mat") && heard.Any(h => h.StartsWith("land_"))); yield return Hit(Make("I7", 112, 18, 6500)); Check("7 iron off the mat: " + Heard, heard[0] == "strike_iron" && heard[1] == "turf_mat");
                yield return Hit(Make("W3", 135, 12, 3500)); Check("3 wood: " + Heard, heard[0] == "strike_wood"); yield return Hit(Make("SW", 28, 34, 5000)); Check("chip: " + Heard, heard[0] == "strike_chip");
                ear.Begin(); yield return Hit(Make("I7", 112, 18, 6500)); var r = ear.End(Path.Combine(dir, "shot-iron.wav")); Debug.Log($"[sound] iron shot: peak {Db(r.peak)}"); Check("a shot is loud but doesn't clip", r.peak > .1f && r.peak < .99f); app.Practice.SetMode("range");
            }
            else
            {
                // Every lie: the ground adds its own sound
                var rng = new System.Random(4); float S = land.Info.size; var want = new Dictionary<string, string> { ["fairway"] = "turf_mown", ["rough"] = "turf_rough", ["native"] = "turf_deep", ["sand"] = "turf_sand", ["woodland"] = "turf_leaves", ["path"] = "turf_hard", ["semi"] = "turf_rough" };
                var spots = new Dictionary<string, Vector2>(); for (int i = 0; i < 90000 && spots.Count < want.Count; i++) { float x = ((float)rng.NextDouble() - .5f) * S * .9f, z = ((float)rng.NextDouble() - .5f) * S * .9f; string k = land.SurfaceAt(x, z); if (want.ContainsKey(k) && !spots.ContainsKey(k) && land.Made?.Covers(x, z) != true) spots[k] = new Vector2(x, z); }
                foreach (var (lie, p) in spots.Select(q => (q.Key, q.Value))) { round.GoTo(0); round.Drop(p.x, p.y); ear.Begin(); yield return Hit(Make("I8", 62, 24, 5500)); var r = ear.End(Path.Combine(dir, "from-" + lie + ".wav")); Check($"from {lie} ({Db(r.peak)}): {Heard}", heard.Contains(want[lie]) && heard[0] == "strike_iron" && r.peak > .05f && r.peak < .99f); }
                // At things: trees, then everything a model or a building is made of
                IEnumerator At(string what, Vector3 q, float mph, float up, System.Func<bool> ok, int tries = 6) { for (int i = 0; i < tries; i++) { float t = i * 2.4f + .3f; var f = new Vector2(q.x + Mathf.Cos(t) * 14, q.z + Mathf.Sin(t) * 14); if (land.SurfaceAt(f.x, f.y) == "water" || land.Made?.Covers(f.x, f.y) == true || land.Town?.Blocks(new Vector3(f.x, land.HeightAt(f.x, f.y) + .2f, f.y)) == true) continue; round.GoTo(0); round.Drop(f.x, f.y); round.AimAt(new Vector2(q.x, q.z)); float climb = Mathf.Atan2(q.y - round.Ball.y, 14) * Mathf.Rad2Deg; heard.Clear(); app.Play(Make("I5", mph, Mathf.Clamp(climb + up, 2, 60), 2000)); if (!ok()) continue; float end = Time.realtimeSinceStartup + 14; while (app.Ball.Flying && Time.realtimeSinceStartup < end) yield return null; Check($"{what}: {Heard}", ok2()); yield break; bool ok2() => heard.Count > 1; } Debug.Log("[sound] no clear way to hit " + what); }
                bool Has(string n) => app.Sound.Moments.Any(m => m.Name == n); var trees = land.Info.trees.Where(t => t[0] < 3 && Mathf.Abs(t[1]) < S * .4f && Mathf.Abs(t[2]) < S * .4f).OrderBy(_ => rng.Next()).Take(12).ToArray(); foreach (string n in new[] { "hit_trunk", "hit_leaves" }) { bool done = false; foreach (var t in trees.Take(5)) { if (done) break; float y = land.HeightAt(t[1], t[2]) + (n == "hit_trunk" ? 1.2f : 7); yield return At(n, new Vector3(t[1], y, t[2]), 90, n == "hit_trunk" ? 1 : 2, () => done = Has(n), 3); } Check(n + " can be heard", done); }
                if (land.Made != null) foreach (var g in land.Made.Pieces().Where(p => Sounds.Hits(p.met) is var h && h.StartsWith("hit_") && h != "hit_leaves" && h != "hit_trunk").GroupBy(p => Sounds.Hits(p.met))) { bool done = false; foreach (var piece in g.OrderBy(_ => rng.Next()).Take(6)) { if (done) break; var b = piece.at.bounds; var v = piece.at.GetComponent<MeshFilter>().sharedMesh.vertices; var q = piece.at.transform.TransformPoint(v[rng.Next(v.Length)]); yield return At(g.Key + " <- " + piece.met, q, 95, 1, () => done = Has(g.Key), 4); } if (!done) Debug.Log("[sound] not reached: " + g.Key); }
                if (land.Info.buildings?.Length > 0) { bool done = false; foreach (var b in land.Info.buildings.OrderBy(_ => rng.Next()).Take(8)) { if (done) break; var m = new Vector2(b.outline.Average(p => p[0]), b.outline.Average(p => p[1])); yield return At("building", new Vector3(m.x, land.HeightAt(m.x, m.y) + 2, m.y), 95, 2, () => done = Has("hit_wall") || Has("hit_wood") || Has("hit_roof"), 3); } Debug.Log("[sound] building reached: " + done); }
                // Water
                var wet = new List<Vector2>(); for (int i = 0; i < 60000 && wet.Count < 8; i++) { float x = ((float)rng.NextDouble() - .5f) * S * .9f, z = ((float)rng.NextDouble() - .5f) * S * .9f; if (land.SurfaceAt(x, z) == "water" && land.SurfaceAt(x - 60, z) is string k && k != "water" && k != "rock" && land.SurfaceAt(x + 8, z) == "water" && land.SurfaceAt(x - 8, z) == "water") wet.Add(new Vector2(x, z)); }
                if (wet.Count > 0) { bool done = false; foreach (var (w, mph) in wet.SelectMany(q => new[] { (q, 56f), (q, 64f) })) { round.GoTo(0); round.Drop(w.x - 60, w.y); round.AimAt(w); yield return Hit(Make("SW", mph, 32, 7000)); if (heard.Contains("splash")) { done = true; break; } } Check("into the water: " + Heard, done && heard.Contains("splash")); }
                // In the hole, and past it
                round.GoTo(0); var pin = round.Pin; o.chimeSounds = true; bool holed = false; for (int i = 0; i < 5 && !holed; i++) { round.GoTo(0); round.Drop(pin.x + 1.6f + i * .2f, pin.y); app.UseRead(); ear.Begin(); yield return Hit(app.DemoPutt(0)); holed = heard.Contains("cup"); var r = ear.End(Path.Combine(dir, "putt.wav")); Debug.Log($"[sound] putt {Db(r.peak)}: {Heard}"); } yield return new WaitForSecondsRealtime(1); Check("a putt drops and a birdie chimes: " + Heard, holed && heard.Contains("strike_putt") && heard.Any(h => h.StartsWith("chime_")) && !heard.Contains("flagstick"));
                round.GoTo(0); bool lip = false; for (int i = 0; i < 14 && !lip; i++) { round.GoTo(0); round.Drop(pin.x + 1.5f, pin.y); round.Turn(-1.4f + i * .2f); heard.Clear(); app.Play(new Shot { Id = "lip" + i, Club = "PT", IsDemo = true, Launch = new LaunchData { BallSpeedMph = 6.2, LaunchDeg = 2 } }); lip = app.Sound.Moments.Any(m => m.Name == "lip"); if (lip) while (app.Ball.Flying) yield return null; } Check("a putt that catches the edge: " + Heard, lip);
                // The crowd, on a hole that has one
                int full = System.Array.FindIndex(land.Info.holes, h => a.Fans(new Vector3(h.pin[0], land.HeightAt(h.pin[0], h.pin[1]), h.pin[1]), 100, out _)); if (full >= 0)
                {
                    app.GoToHole(full); yield return new WaitForSecondsRealtime(2.5f); float chatter = a.Loud("loop_crowd"); yield return new WaitForSecondsRealtime(8); Check($"the crowd hushes before the swing: {chatter:0.00} to {a.Loud("loop_crowd"):0.00}", chatter > .2f && a.Loud("loop_crowd") < .1f); pin = round.Pin;
                    round.Drop(pin.x + 6, pin.y); app.UseRead(); ear.Begin(); for (int i = 0; i < 5; i++) { yield return Hit(app.DemoPutt(0)); if (heard.Contains("cup")) break; round.GoTo(full); round.Drop(pin.x + 1.5f, pin.y); app.UseRead(); } yield return new WaitForSecondsRealtime(3); var r = ear.End(Path.Combine(dir, "crowd.wav")); Check($"the crowd cheers ({Db(r.peak)}): {Heard}", heard.Contains("crowd_cheer") && r.peak < .995f); o.crowdSounds = false; yield return new WaitForSecondsRealtime(1.5f); yield return Take("crowd-off", 1); Check("the crowd can be turned off", rms < .0005f); o.crowdSounds = true;
                    round.GoTo(full); bool groan = false; for (int i = 0; i < 30 && !groan; i++) { round.GoTo(full); heard.Clear(); round.Turn(-15 + i); app.Play(Make("I8", 105 - i % 3 * 12, 20, 7000)); groan = app.Sound.Moments.Any(m => m.Name == "crowd_groan"); if (groan) while (app.Ball.Flying) yield return null; } yield return new WaitForSecondsRealtime(.5f); Check("the crowd groans at a miss: " + Heard, groan);
                }
            }
            // The page with the volumes, at every text size
            o.natureSounds = true; app.Ball.Clear(); var wait = new WaitForSecondsRealtime(.4f); foreach (int size in new[] { 0, 1, 2 }) { o.uiSize = size; app.OptionsChanged(); app.hud.Menu.Open(); yield return wait; yield return run.Shot("menu-main" + size); run.Click("Sound"); yield return wait; yield return run.Shot("menu-sound" + size); if (size < 2) app.hud.Menu.Close(); }
            heard.Clear(); var root = app.hud.GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement; var bar = UnityEngine.UIElements.UQueryExtensions.Q(root, "volume/Crowd"); run.Press(bar, new Vector2(8 + 134 * .25f, 13)); yield return wait; Check($"the crowd bar goes to 25: {o.volCrowd}, and plays an example: {Heard}", o.volCrowd == 25 && heard.Contains("crowd_clap")); run.Click("Chimes/Off"); yield return wait; Check("chimes off", !o.chimeSounds && app.Sound.Level(Sounds.Group.Chimes) == 0); run.Click("All sound/Off"); yield return wait; Check("all sound off", !o.sound && app.Sound.Level(Sounds.Group.Ball) == 0); yield return new WaitForSecondsRealtime(.6f); yield return Take("all-off", 1); Check("and it is silent", rms < .0002f); run.Click("All sound/On"); yield return wait; app.hud.Menu.Close();
            int f = Time.frameCount; float t0 = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(3); Debug.Log($"[sound] {(Time.frameCount - f) / (Time.realtimeSinceStartup - t0):0} fps"); Debug.Log($"[sound] done, {bad} failed"); Application.Quit();
        }
    }
}
