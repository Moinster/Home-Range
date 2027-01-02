using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>What grows where, to 25 cm. The shaders draw from the same map the ball rolls on, so what you see is what you get.</summary>
    public class GroundMap
    {
        public static readonly string[] Names = { "rough", "fairway", "green", "sand", "woodland", "fringe", "fairway_light", "fairway_dark", "path", "tee", "semi", "native", "water", "rock", "beach", "sea", "surf", "lawn", "road", "walk" };
        /// <summary>Plain colour of each kind (linear), and how patchy it grows.</summary>
        static readonly Vector4[] Colors =
        {
            new Vector4(.056f, .098f, .022f, 1), new Vector4(.075f, .15f, .03f, .3f), new Vector4(.098f, .19f, .046f, .12f), new Vector4(.60f, .52f, .385f, 0), new Vector4(.075f, .062f, .03f, .5f), new Vector4(.078f, .15f, .034f, .25f),
            new Vector4(.090f, .168f, .034f, .35f), new Vector4(.063f, .128f, .026f, .35f), new Vector4(.27f, .265f, .25f, .1f), new Vector4(.074f, .148f, .032f, .2f), new Vector4(.062f, .116f, .025f, .55f), new Vector4(.150f, .135f, .058f, .8f), new Vector4(.018f, .038f, .040f, .2f), new Vector4(.215f, .180f, .135f, 0), new Vector4(.44f, .36f, .245f, 0), new Vector4(.010f, .050f, .066f, 0), new Vector4(.05f, .13f, .14f, 0), new Vector4(.066f, .132f, .027f, .3f), new Vector4(.075f, .075f, .078f, 0), new Vector4(.33f, .32f, .30f, 0),
        };
        /// <summary>The blades: height and width in metres, share that grows, lean.</summary>
        static readonly Vector4[] Blades =
        {
            new Vector4(.075f, .0065f, .95f, .75f), new Vector4(.013f, .0042f, 1, .5f), Vector4.zero, Vector4.zero, new Vector4(.11f, .006f, .16f, .9f), new Vector4(.010f, .004f, 1, .4f),
            new Vector4(.013f, .0042f, 1, .5f), new Vector4(.013f, .0042f, 1, .5f), Vector4.zero, new Vector4(.010f, .004f, 1, .4f), new Vector4(.034f, .0052f, 1, .6f), new Vector4(.52f, .0085f, .5f, .55f), Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero, new Vector4(.026f, .005f, 1, .55f), Vector4.zero, Vector4.zero,
        };
        readonly byte[] map, designed, edge, cuts, light; byte[] under; bool straight; readonly int n; readonly CourseFile c; readonly Texture2D ids, far, height, edges, bare, mown, lights, shore; Color32[] shades; readonly CourseArt art; public Grass Grass { get; private set; } public Shores Water { get; } public Cliffs Rock { get; } byte[] drawn; public WaterMotion Motion { get; set; } public Texture ShoreMap => shore; public Vector4 LandAt => new Vector4(-c.tee[0], -c.tee[1], c.size, 0); public float Range { get; } Vector4[] tones, blades; const int FarSize = 2048;

        public GroundMap(CourseFile c, byte[] rawHeights, CourseArt art, Grass grass, bool[] stands = null, bool loose = false)
        {
            this.c = c; this.art = art; var tex = new Texture2D(2, 2, TextureFormat.R8, false, true); tex.LoadImage(File.ReadAllBytes(Path.Combine(c.Folder, "surface.png"))); var px = tex.GetPixels32(); n = tex.width; UnityEngine.Object.Destroy(tex);
            var to = c.surfaces.Select(s => (byte)Mathf.Max(0, Array.IndexOf(Names, s))).ToArray(); map = new byte[n * n];
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) map[z * n + x] = to[Mathf.Min(px[(n - 1 - z) * n + x].r, to.Length - 1)];       // the first row of the file is the nearest edge
            edge = new byte[n * n * 4]; cuts = new byte[n * n * 4]; light = new byte[n * n]; if (Array.IndexOf(Environment.GetCommandLineArgs(), "roughtees") < 0) Tees.Level(rawHeights, map, n, c, edge); float range = c.heightRange; bool rocks = Array.IndexOf(Environment.GetCommandLineArgs(), "-oldcliffs") < 0; if (rocks) Cliffs.Carve(rawHeights, range, map, n, c, stands, loose); Water = Shores.Dig(rawHeights, ref range, map, n, c); Range = range; Rock = new Cliffs(rawHeights, range, map, n, c, Water?.Coast); shore = new Texture2D(Water != null ? n : 1, Water != null ? n : 1, TextureFormat.RG16, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; shore.LoadRawTextureData(Water?.Line ?? new byte[2]); shore.Apply(false, true);
            designed = c.Playable ? map : (byte[])map.Clone();
            ids = new Texture2D(n, n, TextureFormat.R8, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; edges = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; mown = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; lights = new Texture2D(n, n, TextureFormat.R8, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            height = new Texture2D(c.heightResolution, c.heightResolution, TextureFormat.R16, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; height.LoadRawTextureData(rawHeights); height.Apply(false, true);
            Mix(grass); far = new Texture2D(FarSize, FarSize, TextureFormat.RGBA32, true, false) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 }; bare = new Texture2D(FarSize, FarSize, TextureFormat.RGBA32, true, false) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 }; Refresh();
            var m = art.terrain; m.SetTexture("_GFar", far); m.SetTexture("_GBare", bare); Paint();
        }
        // ---- What a designer made for this course ----
        Own own; bool worn; readonly Dictionary<string, (Texture2D pic, Texture2D bumps, Vector4 mean)> pics = new Dictionary<string, (Texture2D, Texture2D, Vector4)>();
        /// <summary>Is the grass on show a designer's own? Not when the player picked another one.</summary>
        public bool OwnTurf => own != null && worn && own.Ground.Keys.Any(Own.Turf);
        /// <summary>Puts a designer's own ground on the course. grass = also their turf, and not only sand, paths and the like.</summary>
        public void Wear(Own o, bool grass)
        {
            if (o.Ground.Count == 0) return; own = o; worn = grass; foreach (var (k, s) in o.Ground.Select(p => (p.Key, p.Value))) { var t = o.Picture(s.picture); pics[k] = (t, o.Picture(s.bumps, true), t ? Own.Average(t) : Vector4.one); } Mix(Grass); Bake(map, far); Bake(drawn, bare); Paint();
        }
        Own.Soil Soil(string kind) => own != null && (worn || !Own.Turf(kind)) && own.Ground.TryGetValue(kind, out var s) ? s : null;
        void Dye()
        {
            int I(string n) => Array.IndexOf(Names, n); Vector4 With(Vector4 c, float w) => new Vector4(c.x, c.y, c.z, w); bool Tone(string n) { var s = Soil(n); if (s == null) return false; var c = own.Color(s.color); if (c is Color q) tones[I(n)] = With(q.linear, tones[I(n)].w); else if (pics[n].pic) tones[I(n)] = With(pics[n].mean, tones[I(n)].w * .5f); else return false; return true; }
            bool f = Tone("fairway"), r = Tone("rough"), g = Tone("green"); Vector4 F = tones[1], R = tones[0], G = tones[2]; if (f || Soil("fairway")?.stripes != null) { float k = Mathf.Clamp(Soil("fairway")?.stripes ?? .12f, 0, .6f); tones[6] = With(F * (1 + k), F.w); tones[7] = With(F * (1 - k), F.w); }
            // The cuts in between are mixed from their neighbors, as with every other grass, unless they have a look of their own
            if (f || g) { tones[I("fringe")] = Vector4.Lerp(F, G, .35f); tones[I("tee")] = Vector4.Lerp(F, G, .15f); } if (f || r) tones[I("semi")] = Vector4.Lerp(F, R, .55f); foreach (var n in new[] { "fringe", "tee", "semi", "native", "lawn", "sand", "woodland", "path", "beach" }) Tone(n);
            foreach (var n in Own.Kinds) { var s = Soil(n); if (s == null) continue; int i = I(n); var b = blades[i]; if (s.bladeHeight != null) b.x = Mathf.Clamp(s.bladeHeight.Value, 0, 1200) / 1000; if (s.bladeWidth != null) b.y = Mathf.Clamp(s.bladeWidth.Value, .5f, 40) / 1000; else if (b.y == 0) b.y = .005f; if (s.cover != null) b.z = Mathf.Clamp01(s.cover.Value); else if (b.z == 0) b.z = 1; if (s.lean != null) b.w = Mathf.Clamp(s.lean.Value, 0, 1.5f); blades[i] = b; if (i == 1) blades[6] = blades[7] = b; }
        }
        static readonly int[] Slot = { 0, 1, 2, 3, 4, 1, 1, 1, 3, 1, 1, 0, 2, 3, 3, 2, 2, 1, 3, 3 }; static readonly float[] Tile = { 2.4f, 1.6f, .9f, 2.2f, 3.1f, 1.3f, 1.6f, 1.6f, 1.7f, 1.25f, 1.95f, 3.2f, 1.5f, 2.2f, 2.6f, 1.5f, 1.5f, 1.9f, 1.7f, 1.7f }, Bump = { .9f, .6f, .45f, .6f, .8f, .5f, .6f, .6f, .3f, .5f, .75f, 1, 0, 0, .6f, 0, 0, .7f, .2f, .2f };
        static (Texture, Texture, Vector4)[] usual;
        /// <summary>Hands a designer's pictures to the shader. Rough, fairway, green, sand and woodland share theirs with the kinds that usually look like them; every other kind gets one more place.</summary>
        void PaintOwn(Material m)
        {
            usual ??= new[] { 3, 4 }.Select(i => (m.GetTexture("_T" + i), m.GetTexture("_N" + i), m.GetVector("_A" + i))).ToArray(); for (int i = 0; i < 2; i++) { m.SetTexture("_T" + (i + 3), usual[i].Item1); m.SetTexture("_N" + (i + 3), usual[i].Item2); m.SetVector("_A" + (i + 3), usual[i].Item3); }
            var kinds = Own.Kinds.Where(k => Soil(k) != null).ToArray(); if (kinds.Length == 0) { m.DisableKeyword("_OWN_GROUND"); return; } m.EnableKeyword("_OWN_GROUND"); var how = new Vector4[Names.Length]; for (int i = 0; i < how.Length; i++) how[i] = new Vector4(Slot[i], 1 / Tile[i], Bump[i], 0); int next = 5;
            foreach (var k in kinds) { var s = Soil(k); int i = Array.IndexOf(Names, k), at = Slot[i]; var (pic, bumps, mean) = pics[k]; if (pic || bumps) { if (i > 4) at = next++; m.SetTexture("_T" + at, pic ? pic : m.GetTexture("_T" + Slot[i])); m.SetVector("_A" + at, pic ? mean : m.GetVector("_A" + Slot[i])); m.SetTexture("_N" + at, bumps ? bumps : pic ? Flat : m.GetTexture("_N" + Slot[i])); } var h = new Vector4(at, 1 / Mathf.Clamp(s.size ?? Tile[i], .1f, 60), Mathf.Clamp(s.bump ?? Bump[i], 0, 3), pic ? 1 : 0); how[i] = h; if (i == 1) how[6] = how[7] = h; }
            Shader.SetGlobalVectorArray("_GHow", how);
        }
        static Texture2D flat; static Texture2D Flat { get { if (!flat) { flat = new Texture2D(1, 1, TextureFormat.RGBA32, false, true); flat.SetPixel(0, 0, new Color(.5f, .5f, 1, 1)); flat.Apply(); } return flat; } }
        void Mix(Grass g)
        {
            Grass = g; tones = (Vector4[])Colors.Clone(); blades = (Vector4[])Blades.Clone(); for (int i = 0; i < Names.Length; i++) { if (g.Colors.TryGetValue(Names[i], out var c)) tones[i] = c; if (g.Blades.TryGetValue(i == 6 || i == 7 ? "fairway" : Names[i], out var b)) blades[i] = b; } if (own != null) Dye();
            shades = tones.Select(v => { Color q = new Color(v.x, v.y, v.z).gamma; return (Color32)new Color(q.r, q.g, q.b, v.w); }).ToArray();
        }
        void Paint()
        {
            var m = art.terrain; var use = new[] { Grass.Rough, Grass.Fairway, Grass.Green }; for (int i = 0; i < 3; i++) { var t = art.turf.First(x => x.name == use[i]); m.SetTexture("_T" + i, t.albedo); m.SetTexture("_N" + i, t.normal); m.SetVector("_A" + i, t.average); }
            PaintOwn(m); Shader.SetGlobalVectorArray("_GColor", tones); Shader.SetGlobalVectorArray("_GBlade", blades);
        }
        /// <summary>Another grass on the same course, at once.</summary>
        public void Sow(Grass g, bool mine = true) { if (g == Grass && (own == null || mine == worn)) return; worn = mine; Mix(g); Bake(map, far); Bake(drawn, bare); Paint(); }
        /// <summary>The map has changed: new edges for bunkers, paths, tees and every cut of grass, and new pictures for the shaders.</summary>
        void Refresh()
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); int dots = 0; void Line(byte[] from, byte[] into, int channel, int channels, params int[] kinds) => System.Threading.Interlocked.Add(ref dots, Edges.Draw(from, n, Edges.Set(kinds), into, channel, channels));
            // The cuts lie inside each other: green, then fringe, fairway and first cut, each drawn with everything inside it. So there is never a gap between two of them, and they run on underneath bunkers, paths and tees
            var whole = Edges.Under(map, n, Edges.Set(3, 8, 9), 6); byte[] rows = null; straight = Array.IndexOf(map, (byte)6) < 0 && Array.IndexOf(map, (byte)7) < 0;
            System.Threading.Tasks.Parallel.Invoke(() => Line(map, edge, 0, 4, 3), () => Line(map, edge, 1, 4, 8), () => Line(map, edge, 2, 4, 9), () => Line(whole, cuts, 0, 4, 2), () => Line(whole, cuts, 1, 4, 2, 5), () => Line(whole, cuts, 2, 4, 2, 5, 1, 6, 7), () => Line(whole, cuts, 3, 4, 2, 5, 1, 6, 7, 10),
                () => { if (straight) return; var other = Enumerable.Repeat(true, 256).ToArray(); other[6] = other[7] = false; rows = Edges.Under(whole, n, other, 6); Line(rows, light, 0, 1, 6); },       // light stripes run on past the fairway's edge
                () => under = Water != null ? Edges.Under(whole, n, Edges.Set(1, 2, 5, 6, 7, 10, 12, 15, 16), 9) : Edges.Under(whole, n, Edges.Set(1, 2, 5, 6, 7, 10), 6)); Salt(); Rock.Wild(under, map, n); drawn = Array.IndexOf(under, (byte)13) < 0 ? under : Edges.Under(under, n, Edges.Set(13), 10);
            mown.LoadRawTextureData(cuts); mown.Apply(false); lights.LoadRawTextureData(light); lights.Apply(false); Shader.SetGlobalFloat("_GStraight", straight ? 1 : 0); ids.LoadRawTextureData(drawn); ids.Apply(false); edges.LoadRawTextureData(edge); edges.Apply(false); Bake(map, far); Bake(drawn, bare); Tall(drawn); Debug.Log($"[ground] edges with {dots} points in {w.ElapsedMilliseconds} ms");
        }
        /// <summary>Grass doesn't grow where the waves run up a beach.</summary>
        void Salt()
        {
            var sea = Water?.Coast; if (sea == null) return; float cell = c.size / n; System.Threading.Tasks.Parallel.For(0, n, z => { for (int x = 0; x < n; x++) { int i = z * n + x; byte k = under[i]; if (k != 0 && k != 4 && k != 11 && k != 17 || map[i] == 13) continue; float u = x * cell, v = z * cell, d = sea.Far(u, v), g = sea.Gentle(u, v); if (d < -11 || d > 14 || g < .35f) continue; float ragged = Mathf.PerlinNoise(u * .23f, v * .23f) * 4; if (d > -(2 + 6.5f * g * g * sea.Open(u, v)) - ragged) under[i] = 14; } });
        }
        public float SeaLevel { get; private set; } = -9999;
        /// <summary>How much of the coast is drawn: 0 nothing, 1 waves, foam and wet ground, 2 also rolling water and spray. Stronger wind brings larger waves.</summary>
        public static int CoastLevel = 2;
        public void Swell() { float w = Mathf.Clamp01(Air.Mph / 22); Shader.SetGlobalVector("_GSea", new Vector4(SeaLevel, Water?.Coast != null ? CoastLevel : 0, .72f + .5f * w, 7.4f - 1.2f * w)); }
        /// <summary>Hands everything to the shaders. floor = height of the terrain's lowest point.</summary>
        public void Use(float floor)
        {
            Shader.SetGlobalTexture("_GId", ids); Shader.SetGlobalTexture("_GTuft", tufted); Shader.SetGlobalTexture("_GCliff", Rock.Map); Shader.SetGlobalTexture("_GStone", Cliffs.Grain()); Shader.SetGlobalTexture("_GShore", shore); SeaLevel = Water?.Coast != null ? floor + Water.Coast.Level : -9999; Shader.SetGlobalTexture("_GCoast", Water?.Coast != null ? Water.Coast.Map : Texture2D.blackTexture); Swell(); Shader.SetGlobalTexture("_GEdge", edges); Shader.SetGlobalTexture("_GMown", mown); Shader.SetGlobalTexture("_GLight", lights); Shader.SetGlobalFloat("_GStraight", straight ? 1 : 0); Shader.SetGlobalTexture("_GHeight", height); Shader.SetGlobalVector("_GLand", new Vector4(-c.tee[0], -c.tee[1], c.size, c.stripes?.width ?? 7.5f)); Shader.SetGlobalVector("_GTall", new Vector4(floor, Range, c.heightResolution, n)); Paint(); Shader.SetGlobalVector("_GBall", new Vector4(0, -999, 0, 0));
        }
        public Texture2D Shade; public void Free() { UnityEngine.Object.Destroy(Shade); UnityEngine.Object.Destroy(tufted); UnityEngine.Object.Destroy(ids); UnityEngine.Object.Destroy(Rock.Map); UnityEngine.Object.Destroy(shore); if (Water?.Coast != null) UnityEngine.Object.Destroy(Water.Coast.Map); UnityEngine.Object.Destroy(edges); UnityEngine.Object.Destroy(mown); UnityEngine.Object.Destroy(lights); UnityEngine.Object.Destroy(bare); UnityEngine.Object.Destroy(far); UnityEngine.Object.Destroy(height); }

        int Cell(float v, float origin) => Mathf.Clamp((int)((v + origin) / c.size * n), 0, n - 1);
        public string At(float x, float z) { float u = (x + c.tee[0]) / c.size * n, v = (z + c.tee[1]) / c.size * n; if (Water?.Inside(u, v) > 0) return "water"; if (Edges.At(edge, n, 0, u, v) > 0) return "sand"; if (Edges.At(edge, n, 1, u, v) > 0) return "path"; if (Edges.At(edge, n, 2, u, v) > 0) return "tee"; if (Edges.At(cuts, n, 0, u, v) > 0) return "green"; if (Edges.At(cuts, n, 1, u, v) > 0) return "fringe"; if (Edges.At(cuts, n, 2, u, v) > 0) return "fairway"; if (Edges.At(cuts, n, 3, u, v) > 0) return "semi"; int k = under[Cell(z, c.tee[1]) * n + Cell(x, c.tee[0])]; return Water != null && Shores.Wet((byte)k) ? "rough" : k == 6 || k == 7 ? "fairway" : k == 15 || k == 16 ? "water" : Names[k]; }
        /// <summary>For tests: the square of the map itself, without the clean edges.</summary>
        public string Square(float x, float z) { int k = map[Cell(z, c.tee[1]) * n + Cell(x, c.tee[0])]; return k == 6 || k == 7 ? "fairway" : k == 15 || k == 16 ? "water" : Names[k]; }
        public bool Sea(float x, float z) => map[Cell(z, c.tee[1]) * n + Cell(x, c.tee[0])] is 15 or 16;

        /// <summary>The view from far away: plain colours that shrink cleanly.</summary>
        /// <summary>Where tall grass stands, 0 to 1 and with smaller copies, so the ground can look like standing grass where no more blades are drawn.</summary>
        Texture2D tufted; void Tall(byte[] map)
        {
            if (!tufted) tufted = new Texture2D(FarSize, FarSize, TextureFormat.R8, true, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear }; int step = Mathf.Max(1, n / FarSize), up = Mathf.Max(1, FarSize / n); var a = new byte[FarSize * FarSize];
            System.Threading.Tasks.Parallel.For(0, FarSize, z => { for (int x = 0; x < FarSize; x++) { int sum = 0, of = 0; for (int i = 0; i < step; i++) for (int k = 0; k < step; k++, of++) if (map[Mathf.Min(n - 1, z * step / up + i) * n + Mathf.Min(n - 1, x * step / up + k)] == 11) sum++; a[z * FarSize + x] = (byte)(255 * sum / of); } }); tufted.SetPixelData(a, 0); tufted.Apply(true); Shader.SetGlobalTexture("_GTuft", tufted);
        }
        void Bake(byte[] map, Texture2D far)
        {
            int step = Mathf.Max(1, n / FarSize), up = Mathf.Max(1, FarSize / n), half = step / 2; var a = new Color32[FarSize * FarSize]; float cell = c.size / FarSize, sw = c.stripes?.width ?? 7.5f;
            for (int z = 0; z < FarSize; z++) for (int x = 0; x < FarSize; x++) { int k = map[Mathf.Min(n - 1, z * step / up + half) * n + Mathf.Min(n - 1, x * step / up + half)]; if (k == 1) { float u = ((x + .5f) * cell - c.tee[0] - sw * .5f) / (2 * sw); u -= Mathf.Floor(u); k = Mathf.Abs(u * 2 - 1) > .5f ? 6 : 7; } a[z * FarSize + x] = shades[k]; }
            far.SetPixels32(a); far.Apply(true);
        }

        /// <summary>range = as designed; driving = one fairway this wide (metres) with rough beside it; target = plain mown range with a green around the pin.</summary>
        public void Dress(string mode, float fairway, Vector2? pin)
        {
            int x0 = Cell(-75, c.tee[0]), x1 = Cell(75, c.tee[0]), z0 = Cell(-14, c.tee[1]), z1 = Cell(331, c.tee[1]); float cell = c.size / n;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    byte k = designed[z * n + x]; float wx = (x + .5f) * cell - c.tee[0], wz = (z + .5f) * cell - c.tee[1];
                    if (mode == "driving" && wz >= 5) k = Mathf.Abs(wx) <= fairway / 2 ? (byte)1 : k == 3 || k == 4 ? k : (byte)0;
                    if (mode == "target") { if (k == 2 || k == 5) k = 1; if (pin.HasValue) { float d = Vector2.Distance(pin.Value, new Vector2(wx, wz)); if (d < 8) k = 2; else if (d < 9.3f) k = 5; } }
                    map[z * n + x] = k;
                }
            Refresh();
        }
    }
}
