using System.Collections.Generic;
using System.Linq;
using HomeRange.Course;
using HomeRange.Shots;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>Everything that is heard: the club, the ball on its way, the crowd's answer and the chimes. When a shot starts, its whole path is read and every sound gets its place on it (Moments).
    /// What sounds all the time, such as wind and waves, is in Ambience.</summary>
    public class Sounds : MonoBehaviour
    {
        public enum Group { Club, Ball, Nature, Crowd, Chimes }
        /// <summary>A sound at one point of the ball's path.</summary>
        public struct Moment { public int At; public string Name; public Group Of; public Vector3 Where; public float Gain, Pitch, Wait; }
        class Voice { public AudioSource Out; public Group Of; public float Gain; }

        RangeApp app; readonly Dictionary<string, AudioClip[]> takes = new Dictionary<string, AudioClip[]>(); readonly Dictionary<string, int> last = new Dictionary<string, int>(); readonly List<Voice> voices = new List<Voice>();
        Voice roll, rollHard; float[] rolling; bool[] hard; Shot shot; CourseShot on; string struckId; float struckAt = -99; CourseRound.Card card; bool cardDone, best; public Ambience Around { get; private set; }
        public List<Moment> Moments { get; private set; } = new List<Moment>();
        /// <summary>For tests: every sound that starts, with its volume before the sliders.</summary>
        public event System.Action<string, Group, float> Played;
        /// <summary>False in a build without the sound files.</summary>
        public bool Any => takes.Count > 0;
        public bool Has(string name) => takes.ContainsKey(name);
        public IEnumerable<string> Names => takes.Keys;

        public void Init(RangeApp app)
        {
            this.app = app; if (app.art.sounds != null) foreach (var s in app.art.sounds) { var real = s.takes.Where(t => t).ToArray(); if (real.Length > 0) takes[s.name] = real; } if (takes.Count == 0) Debug.Log("[sound] no sounds in this build");
            if (RangeApp.Arg("-capture") != null) app.cam.gameObject.AddComponent<Ear>();      // tests listen, but stay silent
            for (int i = 0; i < 20; i++) voices.Add(new Voice { Out = Speaker("Voice") }); roll = Loop("loop_roll", Group.Ball, 6); rollHard = Loop("loop_roll_hard", Group.Ball, 6);
            app.Ball.Struck += Struck; app.Ball.Passed += Passed; Around = gameObject.AddComponent<Ambience>(); Around.Init(app, this); best = app.Practice.NewBest;
        }
        AudioSource Speaker(string n) { var o = new GameObject(n); o.transform.SetParent(transform); var a = o.AddComponent<AudioSource>(); a.playOnAwake = false; a.dopplerLevel = 0; a.rolloffMode = AudioRolloffMode.Logarithmic; a.maxDistance = 900; return a; }
        Voice Loop(string name, Group g, float near, float blend = 1) { var v = new Voice { Out = Speaker(name), Of = g }; var a = v.Out; a.loop = true; a.minDistance = near; a.spatialBlend = blend; if (takes.TryGetValue(name, out var c)) a.clip = c[0]; return v; }

        // ---- Volume ----
        /// <summary>What a slider and its switch let through, 0 to 1.</summary>
        public float Level(Group g)
        {
            var o = app.Options; if (!o.sound) return 0; if (g == Group.Nature && !o.natureSounds || g == Group.Crowd && !o.crowdSounds || g == Group.Chimes && !o.chimeSounds) return 0;
            float C(int v) => Mathf.Pow(v / 100f, 1.6f); return 1.9f * C(o.volAll) * C(g == Group.Club ? o.volClub : g == Group.Ball ? o.volBall : g == Group.Nature ? o.volNature : g == Group.Crowd ? o.volCrowd : o.volChimes);
        }
        /// <summary>Plays one take of a sound. blend: 1 = from its place in the world, 0 = everywhere the same. near = metres at which it starts to fade.</summary>
        public void Play(string name, Group g, Vector3 at, float gain, float pitch = 1, float blend = 1, float near = 10, float wait = 0)
        {
            if (takes.Count == 0) return; if (!takes.TryGetValue(name, out var t) || t.Length == 0) { Debug.LogError("[sound] FAIL there is no sound " + name); return; } if (gain < .004f) return; Played?.Invoke(name, g, gain);
            int n = Random.Range(0, t.Length); if (t.Length > 1 && last.TryGetValue(name, out int was) && n == was) n = (n + 1) % t.Length; last[name] = n;
            var v = voices.FirstOrDefault(x => !x.Out.isPlaying) ?? voices.OrderBy(x => x.Gain * Level(x.Of)).First(); var a = v.Out; a.Stop(); v.Of = g; v.Gain = gain; a.transform.position = at; a.clip = t[n]; a.pitch = pitch * Random.Range(.97f, 1.03f); a.spatialBlend = blend; a.minDistance = near; a.spread = 30; a.volume = Mathf.Clamp01(gain * Level(g)); if (wait > 0) a.PlayDelayed(wait); else a.Play();
        }
        public void Example(Group g)
        {
            var p = app.cam.transform.position + app.cam.transform.forward * 3; if (g == Group.Club) { Play("strike_iron", g, p, .8f, 1, 0); Play("turf_mown", g, p, .4f, 1, 0); } else if (g == Group.Ball) Play("land_mown", g, p, .7f, 1, 0); else if (g == Group.Crowd) Play("crowd_clap", g, p, .5f, 1, 0); else if (g == Group.Chimes) Play("chime_birdie", g, p, .6f, 1, 0); else Play(Around.Seaside ? "gull" : "bird_robin", g, p, .5f, 1, 0);
        }

        // ---- The club ----
        void Struck(bool again)
        {
            if (!again) { shot = app.Selected; on = app.Round?.Last; Moments = Read(); }
            // The second launch monitor can start the same flight again a moment later: the club was already heard
            bool same = !again && shot != null && shot.Id == struckId && Time.time - struckAt < 8; struckId = shot?.Id; struckAt = Time.time; if (shot != null && !same) foreach (var m in Strike(shot, on == null ? "mat" : on.FromLie, Air.Wet)) Play(m.Name, m.Of, app.Ball.From, m.Gain, m.Pitch, .35f, 10);
        }
        /// <summary>The club's own sound for this swing, and what the ground adds to it.</summary>
        public static List<Moment> Strike(Shot s, string lie, bool wet)
        {
            var l = new List<Moment>(); var c = Club.Get(s.Club); string cat = c?.Cat ?? "iron"; float mph = (float)s.Launch.BallSpeedMph; void Add(string n, float gain, float pitch = 1) => l.Add(new Moment { Name = n, Of = Group.Club, Gain = gain, Pitch = pitch });
            if (cat == "putter") { Add("strike_putt", Mathf.Lerp(.16f, .75f, Mathf.Pow(Mathf.Clamp01(mph / 18), .7f)), Mathf.Lerp(.96f, 1.05f, mph / 18)); return l; }
            float full = cat == "driver" ? 160 : cat == "wood" || cat == "hybrid" ? 145 : cat == "wedge" ? 88 : 120, k = Mathf.Clamp01(mph / full), loud = Mathf.Lerp(.18f, .95f, k); bool chip = (cat == "wedge" || cat == "iron") && mph < 42;
            bool thin = !chip && (cat == "iron" || cat == "wedge") && c?.Vla != null && s.Launch.LaunchDeg < c.Vla[0] * .55 && mph > 50, fat = !chip && !thin && cat != "driver" && lie != "tee" && s.Smash.HasValue && c?.Smash != null && s.Smash > .3 && s.Smash < c.Smash * .8;
            Add(chip ? "strike_chip" : thin ? "strike_thin" : fat ? "strike_fat" : cat == "driver" ? "strike_driver" : cat == "wood" || cat == "hybrid" ? "strike_wood" : "strike_iron", chip ? Mathf.Lerp(.25f, .6f, mph / 42) : loud, cat == "hybrid" ? 1.06f : cat == "wedge" && !chip ? .95f : 1);
            float dig = (cat == "wedge" ? 1 : cat == "iron" ? .85f : cat == "driver" ? .35f : .5f) * Mathf.Lerp(.45f, 1, k);
            switch (lie)
            {
                case "tee": if (cat == "iron" || cat == "wedge") Add("turf_mown", .3f * dig); break;
                case "mat": if (cat != "driver") Add("turf_mat", .55f * dig); break;
                case "rough": case "lawn": Add("turf_rough", .75f * dig); break; case "native": Add("turf_deep", .9f * Mathf.Max(.6f, dig)); break; case "semi": Add("turf_rough", .5f * dig, 1.06f); break;
                case "sand": case "beach": Add("turf_sand", .9f * Mathf.Max(.65f, dig)); break; case "woodland": Add("turf_leaves", .75f * Mathf.Max(.6f, dig)); break; case "path": case "road": case "walk": case "rock": Add("turf_hard", .8f * Mathf.Max(.6f, dig)); break;
                default: Add("turf_mown", .65f * dig); break;
            }
            if (wet && lie != "mat" && lie != "sand" && lie != "beach") Add("turf_wet", .4f * Mathf.Max(.5f, dig)); return l;
        }

        // ---- The ball ----
        /// <summary>The sound of a ball that meets this ground, or null for none.</summary>
        public static string Lands(string surface) => surface switch { "green" or "othergreen" or "fringe" => "land_green", "sand" or "beach" => "land_sand", "path" or "road" or "walk" => "hit_path", "rock" => "hit_rock", "water" => "splash", "rough" or "native" or "woodland" => "land_rough", _ => "land_mown" };
        static readonly (string sound, string[] words)[] Stuff =
        {
            ("splash", new[] { "water", "foam", "pool", "falling" }), ("hit_glass", new[] { "glass", "solar" }), ("hit_cloth", new[] { "canvas", "fabric", "sail", "fans", "tent", "umb", "flag", "chair", "cartseat" }), ("hit_metal", new[] { "steel", "iron", "metal", "metalwall", "metalroof", "wire", "lampred", "rim", "hub", "post", "clean", "plate" }),
            ("hit_rock", new[] { "rock", "rocks", "boulder", "boulders" }), ("hit_leaves", new[] { "leaves", "leaf", "hedge", "frond", "moss", "azalea", "bougainvillea", "brittlebush", "agave", "cordgrass", "dogwood", "fern", "heather", "hibiscus", "hydrangea", "ice", "lupine", "poppy", "prairie", "sunflower", "bush" }), ("hit_trunk", new[] { "bark", "trunk", "cactus" }),
            ("land_mown", new[] { "turf", "lawn", "mulch", "snow" }), ("hit_roof", new[] { "roof", "shingle" }), ("hit_path", new[] { "pave", "paving", "paver", "asphalt" }), ("hit_wall", new[] { "stone", "wall", "brick", "coping", "concrete", "cap" }), ("hit_wood", new[] { "wood", "deck", "cedar", "plank", "pile", "timber", "beam", "sleepers", "bulkhead", "siding", "trim", "sign", "warning", "insul" }),
            ("hit_wood", new[] { "clubhouse", "lodge", "club", "pier", "fence", "rail", "windmill", "barn", "shed", "gazebo", "yachts", "harbour", "benches", "house", "stadium" }), ("hit_metal", new[] { "car", "cars", "cart", "carts", "lighthouse", "tyre" }),
        };
        static readonly Dictionary<string, string> known = new Dictionary<string, string>();
        /// <summary>The sound of what a ball ran into. met = the material, then the name of the piece; the material decides when it says anything.</summary>
        public static string Hits(string met)
        {
            if (met == null) return "hit_wall"; if (known.TryGetValue(met, out var s)) return s; if (met == "leaves" || met == "branch" || met == "trunk") return known[met] = "hit_" + met;
            bool material = true; foreach (string part in met.Split(new[] { ": " }, System.StringSplitOptions.None)) { var words = System.Text.RegularExpressions.Regex.Matches(part.ToLowerInvariant(), "[a-z]+").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).ToArray(); foreach (var (sound, list) in Stuff) if ((material || sound != "splash") && words.Any(w => list.Contains(w))) return known[met] = sound; material = false; }
            return known[met] = "hit_wall";
        }
        /// <summary>How loud something hits at this speed, metres a second.</summary>
        static float Hard(float speed) => Mathf.Clamp(Mathf.Pow(Mathf.Max(0, speed) / 24, .75f), 0, 1);

        List<Moment> Read()
        {
            var l = new List<Moment>(); var p = app.Ball.Path; var t = app.Ball.Times; int n = p.Length, land = app.Ball.LandsAt; const float R = .02134f; rolling = new float[n]; hard = new bool[n]; if (n < 2) return l; bool putt = shot?.Club == "PT" && on != null, wetNow = false; var town = app.Course.Town;
            void Add(int i, string name, float gain, float pitch = 1, Group g = Group.Ball, float wait = 0, Vector3? at = null) { if (gain > .015f) l.Add(new Moment { At = Mathf.Clamp(i, 1, n - 1), Name = name, Of = g, Where = at ?? p[Mathf.Clamp(i, 0, n - 1)], Gain = gain, Pitch = pitch, Wait = wait }); }
            float Speed(int i) => i < 1 ? 0 : Vector3.Distance(p[i], p[i - 1]) / Mathf.Max(.004f, t[i] - t[i - 1]);
            string Under(int i, out float ground) { if (town != null && town.OnDeck(p[i].x, p[i].z, p[i].y, out ground)) return town.DeckOf(p[i].x, p[i].z, p[i].y) == "wood" ? "deck" : "path"; ground = app.Course.HeightAt(p[i].x, p[i].z); return app.Course.SurfaceAt(p[i].x, p[i].z); }
            void Touch(int i, string s, float down)
            {
                if (s == "water") { if (!wetNow) Add(i, down > 7 ? "splash" : "splash_small", Mathf.Lerp(.35f, 1, down / 25), Mathf.Lerp(1.15f, .95f, down / 25)); wetNow = true; return; } if (wetNow) return;
                string name = s == "deck" ? "hit_wood" : Lands(s); float k = Hard(down); Add(i, name, k * (name == "hit_path" || name == "hit_rock" || name == "hit_wood" ? .8f : name == "land_sand" ? .9f : .85f), s == "semi" || s == "lawn" ? .95f : Mathf.Lerp(1.08f, .97f, down / 25)); if (s == "woodland") Add(i, "land_leaves", k * .6f, 1); if (Air.Wet && down > 5 && name.StartsWith("land_") && name != "land_sand") Add(i, "turf_wet", k * .35f, 1.1f);
            }
            // What the shot met on its way
            if (on != null)
            {
                float quiet = -1, again = -9; string before = null; foreach (var (i, what, speed) in on.Hits) { if (i < n && t[Mathf.Clamp(i, 0, n - 1)] - quiet < .05f && what != "trunk" && what != "branch") continue; quiet = t[Mathf.Clamp(i, 0, n - 1)]; if (what == "lip") { Add(i, "lip", Mathf.Lerp(.35f, .8f, speed / 3)); continue; } if (speed < .5f) continue; string name = Hits(what); float now = t[Mathf.Clamp(i, 0, n - 1)], soft = 1; if (name == before) { if (now - again < .3f) continue; soft = .45f; } before = name; again = now; Add(i, name, soft * Hard(speed) * (what == "leaves" ? .6f : 1), what == "leaves" ? 1.1f : 1); if (what == "branch") Add(i, "hit_leaves", Hard(speed) * .7f); }
                if (on.Holed) { Add(n - 1, "cup", .9f); if (!putt || Vector2.Distance(new Vector2(p[0].x, p[0].z), app.Round.Pin) > 9 * .9144f) Add(n - 8, "flagstick", .6f); }       // close up the flag is taken out
            }
            // The landing, every hop after it, and where it rolls
            int end = on != null && on.Holed ? n - 8 : n; if (!putt) { string s = Under(land, out _); float down = 0, flat = Speed(land); for (int i = Mathf.Max(1, land - 2); i <= land; i++) if (t[i] - t[i - 1] > .004f) down = Mathf.Max(down, (p[i - 1].y - p[i].y) / (t[i] - t[i - 1])); if (down > .5f || s == "water") Touch(land, s, Mathf.Sqrt(down * down + flat * flat * .08f)); }
            float peak = 0; string was = null; for (int i = Mathf.Max(1, putt ? 1 : land + 1); i < end; i++)
            {
                string s = Under(i, out float g); float h = p[i].y - g - R, next = i + 1 < n ? p[i + 1].y - app.Course.HeightAt(p[i + 1].x, p[i + 1].z) - R : 0; if (s == "water") { if (!wetNow) Touch(i, s, Mathf.Max(Speed(i) * .7f, 2)); break; } peak = Mathf.Max(peak, h);
                if (peak > .025f && h <= peak * .4f && (next >= h || h < .006f)) { Touch(i, s, Mathf.Sqrt(2 * 9.81f * peak)); peak = Mathf.Max(0, h); }
                hard[i] = s is "path" or "road" or "walk" or "rock" or "deck"; if (h < .03f) rolling[i] = Speed(i); if (was != null && s != was && h < .03f && (s == "sand" || s == "beach") && Speed(i) > 1) Add(i, "land_sand", .3f * Hard(Speed(i) * 2)); was = s;
            }
            if (on != null) Crowd(p, t, Add); l.Sort((a, b) => a.At.CompareTo(b.At)); return l;
        }
        void Passed(int i)
        {
            if (Moments == null) return; foreach (var m in Moments) if (m.At == i) Play(m.Name, m.Of, m.Where, m.Gain, m.Pitch, m.Of == Group.Crowd ? .75f : .9f, m.Of == Group.Crowd ? 40 : 10, m.Wait);
        }

        // ---- The crowd ----
        /// <summary>People in the stands beside this hole answer to where the ball ends.</summary>
        void Crowd(Vector3[] p, float[] t, System.Action<int, string, float, float, Group, float, Vector3?> add)
        {
            var end = p[p.Length - 1]; if (!Around.Fans(end, 130, out var at) && !Around.Fans(p[0], 60, out at)) return; int n = p.Length - 1, land = Mathf.Max(1, app.Ball.LandsAt); var pin = app.Round.Pin; float Off(Vector3 q) => Vector2.Distance(new Vector2(q.x, q.z), pin); float left = Off(end); bool putt = shot?.Club == "PT"; void Say(int i, string name, float gain, float wait = 0) => add(i, name, gain, 1, Group.Crowd, wait, at);
            if (on.Holed) { Say(n, "crowd_cheer", putt ? .8f : 1, .15f); Say(n, "crowd_clap", .7f, 2.2f); return; }
            if (on.OutOfBounds || on.Surface == "water" || on.Surface == "sand" || on.HitTree || on.HitBuilding) { Say(land, "crowd_groan", .8f, .35f); return; }
            int close = -1; float least = .35f; for (int i = putt ? 1 : land; i <= n; i++) if (Off(p[i]) < least) { least = Off(p[i]); close = i; }
            if (close > 0) { Say(close, "crowd_ooh", .85f, .1f); Say(n, "crowd_clap", .45f, .8f); return; } if (putt) { if (left < 1) Say(n, "crowd_ooh", .45f); return; }
            if (on.Surface == "green") { if (left < 3) Say(n, "crowd_cheer", .75f); Say(n, "crowd_clap", left < 8 ? .7f : .5f, left < 3 ? 1.2f : .1f); } else if (on.Surface is "fringe" or "fairway" or "semi") Say(n, "crowd_clap", .3f, .1f); else Say(land, "crowd_groan", .5f, .4f);
        }

        // ---- Chimes ----
        /// <summary>A real drive that beats every one saved so far. The first few don't count, or each would be a record.</summary>
        static bool Record(Shot s, IEnumerable<Shot> all) { if (s == null || s.Club != "DR" || s.IsTest || s.Excluded) return false; var old = all.Where(x => x.Club == "DR" && !x.IsTest && !x.Excluded && x.Id != s.Id).Select(x => x.Total).ToList(); return old.Count >= 5 && s.Total > old.Max(); }
        public void Chime(string name) => Play(name, Group.Chimes, app.cam.transform.position, .7f, 1, 0);
        bool wasFlying; string praised;
        void Update()
        {
            foreach (var v in voices) if (v.Out.isPlaying) v.Out.volume = Mathf.Clamp01(v.Gain * Level(v.Of));
            // The ball rolls
            var b = app.Ball; float speed = b.Flying && rolling != null && b.Index < rolling.Length ? rolling[b.Index] : 0; bool firm = speed > 0 && hard[b.Index]; Turn(roll, firm ? 0 : speed * (shot?.Club == "PT" ? .055f : .035f), speed); Turn(rollHard, firm ? speed * .05f : 0, speed);
            if (app.Round != null) { var c = app.Round.Score; if (c != card) { card = c; cardDone = c.Done; } if (c.Done && !cardDone) { int d = c.Total - app.Round.Hole.par; if (d < 0) Chime(d == -1 && c.Total > 1 ? "chime_birdie" : "chime_eagle"); } cardDone = c.Done; }
            if (app.Practice.NewBest && !best) Chime("chime_best"); best = app.Practice.NewBest; if (wasFlying && !b.Flying && shot != null && praised != shot.Id && Record(shot, app.Store.Shots)) { praised = shot.Id; Chime("chime_best"); } wasFlying = b.Flying;
        }
        void Turn(Voice v, float want, float speed) { v.Gain = Mathf.MoveTowards(v.Gain, Mathf.Min(want, .3f), Time.deltaTime * 2.5f); var a = v.Out; a.volume = v.Gain * Level(v.Of); a.transform.position = app.Ball.Position; a.pitch = Mathf.Lerp(.8f, 1.25f, speed / 8); bool on = a.volume > .001f; if (on && !a.isPlaying && a.clip) a.Play(); else if (!on && a.isPlaying) a.Stop(); }
    }

    /// <summary>In tests: takes down what would be heard and keeps the PC silent, unless -hear 1 is given.</summary>
    public class Ear : MonoBehaviour
    {
        readonly object gate = new object(); readonly List<float> kept = new List<float>(); volatile bool on; volatile int channels = 2; bool aloud; int rate;
        void Awake() { aloud = RangeApp.Arg("-hear") != null; rate = AudioSettings.outputSampleRate; }
        void OnAudioFilterRead(float[] data, int ch) { channels = ch; if (on) lock (gate) kept.AddRange(data); if (!aloud) System.Array.Clear(data, 0, data.Length); }
        public void Begin() { lock (gate) kept.Clear(); on = true; }
        /// <summary>Stops, writes a .wav when a file is given, and says how loud it was: peak and average, 0 to 1.</summary>
        public (float peak, float rms, float seconds) End(string file = null)
        {
            on = false; float[] d; lock (gate) d = kept.ToArray(); float peak = 0; double sum = 0; foreach (float v in d) { peak = Mathf.Max(peak, Mathf.Abs(v)); sum += v * v; }
            if (file != null) using (var w = new System.IO.BinaryWriter(System.IO.File.Create(file))) { int size = d.Length * 2; void S(string s) => w.Write(System.Text.Encoding.ASCII.GetBytes(s)); S("RIFF"); w.Write(36 + size); S("WAVEfmt "); w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16); S("data"); w.Write(size); foreach (float v in d) w.Write((short)(Mathf.Clamp(v, -1, 1) * 32767)); }
            return (peak, d.Length == 0 ? 0 : (float)System.Math.Sqrt(sum / d.Length), d.Length / (float)(channels * rate));
        }
    }
}
