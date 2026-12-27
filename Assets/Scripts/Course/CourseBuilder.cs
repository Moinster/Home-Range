using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>Turns a course folder into a playable landscape. World origin is the tee, +Z is downrange.</summary>
    public class CourseBuilder
    {
        const float Yd = 0.9144f;
        readonly CourseFile c; readonly CourseArt art;
        public Terrain Terrain { get; private set; }
        public Transform Root { get; private set; }

        public CourseBuilder(CourseFile course, CourseArt art, string grass = null) { c = course; this.art = art; pick = grass; }
        readonly string pick;

        /// <summary>How high the ground is, or the water on top of it.</summary>
        public float HeightAt(float x, float z) { float wet = map.Water != null ? map.Water.Top(x + c.tee[0], z + c.tee[1]) : float.NaN; return (float.IsNaN(wet) ? Terrain.SampleHeight(new Vector3(x, 0, z)) : wet) + Terrain.transform.position.y; }

        public void Build()
        {
            Root = new GameObject("Course: " + c.name).transform;
            var data = new TerrainData { heightmapResolution = c.heightResolution };
            raw = File.ReadAllBytes(Path.Combine(c.Folder, "height.r16")); Glb.Scene made = null; if (Models.Of(c.Folder)?.pieces > 0) try { made = Models.Load(c); } catch (Exception e) { Debug.LogWarning("[course] the models can't be read: " + e.Message); }
            float middle = Cliffs.Middle(raw, c); var stands = made != null ? Cliffs.Stands(made, raw, c, Models.Shift(c)) : null;
            map = new GroundMap(c, raw, art, Grasses.For(c, pick), stands, Array.IndexOf(Environment.GetCommandLineArgs(), "-loosemodels") >= 0); data.size = new Vector3(c.size, map.Range, c.size); data.SetHeights(0, 0, Heights());       // the map makes the tees level first
            Own = Own.Read(c.Folder); if (art.tuft) PlantTufts(data);
            Plants = Plants.Of(c, made, art); if (Plants != null) { c.trees = c.trees.Where(t => !Plants.Over(t[1], t[2])).ToArray(); Debug.Log($"[course] {Plants.Growing().Count()} plants of {Plants.Groups.Select(g => g.kind).Distinct().Count()} kinds"); }
            if (Own != null) try { c.trees = Own.Begin(c, art, Root); map.Wear(Own, pick == null || Grasses.Get(pick) == null); } catch (Exception e) { Debug.LogException(e); Own = null; }
            PlaceTrees(data);

            var go = Terrain.CreateTerrainGameObject(data);
            go.transform.SetParent(Root);
            Terrain = go.GetComponent<Terrain>();
            Terrain.materialTemplate = art.terrain;
            Terrain.drawInstanced = true;
            Terrain.heightmapPixelError = 3;
            Terrain.basemapDistance = 20000;
            Terrain.treeDistance = 2000; Terrain.treeBillboardDistance = 2000;   // LODGroups do the work
            Terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.position = new Vector3(-c.tee[0], 0, -c.tee[1]);
            go.transform.position += Vector3.down * Terrain.SampleHeight(Vector3.zero); map.Use(go.transform.position.y); Root.gameObject.AddComponent<OwnMap>().Map = map; if (map.Water != null) { var o = new GameObject("Water", typeof(MeshFilter), typeof(MeshRenderer), typeof(OwnMesh)) { layer = 4 /* the mirror leaves it out */ }; o.transform.SetParent(Root); o.GetComponent<MeshFilter>().sharedMesh = map.Water.Sheet(go.transform.position); var r = o.GetComponent<MeshRenderer>(); r.sharedMaterial = art.water; map.Motion = o.AddComponent<WaterMotion>(); map.Motion.Init(art, map.ShoreMap, map.LandAt); map.Water.Coast?.Spray(go.transform.position, art.seaSpray, Root); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }

            foreach (var o in c.objects)
            {
                if (o.type == "pin") pins.Add(MakePin(o.x, o.z).gameObject);
                else if (o.type == "sign") MakeSign(o.x, o.z, o.yards);
            }
            if (!c.Playable) HittingMat(); if (c.coast) OpenSea(); if (c.buildings?.Length > 0 || c.bridges?.Length > 0) Town = new Town(c, this, art.building, Root); if (c.roads?.Length > 0 || c.lots?.Length > 0) new Streets(c, this, art.road, Root);
            bool again = false; if (made != null) try { float hang = go.transform.position.y + middle + map.Range - c.heightRange; if (Mathf.Abs(hang) > .02f) Debug.Log($"[course] the middle of the course moved {hang:0.00} m, the models stay with the rest"); Made = new Models(c, this, art.model, Root, made, hang, Plants); Plants?.Pot(art, Root, Models.Shift(c) + hang); if (Made.Count > 0 && c.trees.Length > 0) { var keep = c.trees.Where(t => !Made.Covers(t[1], t[2])).ToArray(); if (keep.Length < c.trees.Length) { c.trees = keep; again = true; } } if (Made.Count > 0 && Own != null && Own.Clear(Made.Covers)) again = true; if (again) { PlaceTrees(data); Terrain.Flush(); } } catch (Exception e) { Debug.LogWarning("[course] the models can't be read: " + e.Message); }
            Own?.Place(this); if (c.Playable) { Edge = new CourseEdge(c, this); Edge.Mark(Root, new Material(art.sign) { color = Color.white }, art.tracer); }
            shade = Lush.Shade(c, Forest, Plants); Shader.SetGlobalTexture("_UCanopy", shade); map.Shade = shade;
        }
        Texture2D shade; bool lush; System.Collections.Generic.List<(string kind, float x, float z, float size, float turn)> floor;
        /// <summary>Fuller trees and plants on the floor of the woods, for Ultra. Only for the eye: the ball knows nothing of them.</summary>
        public void Fill(bool on)
        {
            bool crowns = Lush.Crowns(art, on); if (on == lush && !crowns) return; lush = on; if (on && floor == null) { floor = Lush.Floor(c, this, Forest); Debug.Log($"[course] {floor.Count} plants on the floor of the woods"); } var data = Terrain.terrainData; PlaceTrees(data); Terrain.Flush();
        }
        /// <summary>Where the course ends; null on the range.</summary>
        public CourseEdge Edge { get; private set; }
        /// <summary>The sea goes on past the edge of the land that was built, out to the horizon.</summary>
        void OpenSea()
        {
            const float Out = 6500, Step = 16; float a = -c.tee[0], b = -c.tee[1], e = c.size, inset = e / 4096 * 3; var v = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>(); float level = float.MaxValue; int n = (int)(e / Step); bool Wet(float x, float z) => map.Sea(Mathf.Clamp(x, a + inset, a + e - inset), Mathf.Clamp(z, b + inset, b + e - inset));
            for (int i = 0; i <= n; i++) { float s = i * Step; foreach (var p in new[] { new Vector2(a + s, b), new Vector2(a + s, b + e), new Vector2(a, b + s), new Vector2(a + e, b + s) }) if (Wet(p.x, p.y)) level = Mathf.Min(level, HeightAt(Mathf.Clamp(p.x, a + 1, a + e - 1), Mathf.Clamp(p.y, b + 1, b + e - 1))); } if (level == float.MaxValue) return; if (map.Water?.Coast != null) level = map.SeaLevel;
            void Sheet(float x0, float z0, float x1, float z1) { int k = v.Count; v.Add(new Vector3(x0, level, z0)); v.Add(new Vector3(x0, level, z1)); v.Add(new Vector3(x1, level, z1)); v.Add(new Vector3(x1, level, z0)); t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); }
            for (int i = 0; i < n; i++) { float s = i * Step, m = s + Step / 2; if (Wet(a + m, b)) Sheet(a + s, b - Out, a + s + Step, b); if (Wet(a + m, b + e)) Sheet(a + s, b + e, a + s + Step, b + e + Out); if (Wet(a, b + m)) Sheet(a - Out, b + s, a, b + s + Step); if (Wet(a + e, b + m)) Sheet(a + e, b + s, a + e + Out, b + s + Step); }
            foreach (int x in new[] { 0, 1 }) foreach (int z in new[] { 0, 1 }) if (Wet(a + x * e, b + z * e)) Sheet(x == 0 ? a - Out : a + e, z == 0 ? b - Out : b + e, x == 0 ? a : a + e + Out, z == 0 ? b : b + e + Out);
            // Where a rock or a short piece of land touches the edge, the sea closes behind it; where the coast leaves the map, the sea fans out behind it
            foreach (int side in new[] { 0, 1, 2, 3 })
            {
                Vector2 P(float s) => side == 0 ? new Vector2(a + s, b) : side == 1 ? new Vector2(a + s, b + e) : side == 2 ? new Vector2(a, b + s) : new Vector2(a + e, b + s); var away = side == 0 ? Vector2.down : side == 1 ? Vector2.up : side == 2 ? Vector2.left : Vector2.right; var on = new bool[n]; for (int i = 0; i < n; i++) { var p = P(i * Step + Step / 2); on[i] = Wet(p.x, p.y); }
                void Three(Vector2 f, Vector2 g, Vector2 h) { if ((g.x - f.x) * (h.y - f.y) - (g.y - f.y) * (h.x - f.x) > 0) (g, h) = (h, g); int k = v.Count; foreach (var y in new[] { f, g, h }) { v.Add(new Vector3(y.x, level, y.y)); t.Add(k++); } }
                for (int i = 0; i < n; i++) { if (on[i]) continue; int j = i; while (j < n && !on[j]) j++; Vector2 p = P(i * Step), q = P(j * Step), along = (q - p).normalized; bool one = i > 0, two = j < n; float wide = (j - i) * Step; if (one && two && wide <= 200) { Three(p, p + away * Out, q + away * Out); Three(p, q + away * Out, q); } else { float w = one && two ? wide / 2 : Out; if (one) { Three(p, p + away * Out, p + away * w / 1.5f + along * w); if (w < Out) Three(p + away * Out, p + away * w / 1.5f + along * w, p + away * Out + along * w); } if (two) { Three(q, q + away * Out, q + away * w / 1.5f - along * w); if (w < Out) Three(q + away * Out, q + away * w / 1.5f - along * w, q + away * Out - along * w); } } i = j - 1; }
            }
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); if (Camera.main) Camera.main.farClipPlane = 7500; var o = new GameObject("Open sea", typeof(MeshFilter), typeof(MeshRenderer), typeof(OwnMesh)) { layer = 4 }; o.transform.SetParent(Root); o.GetComponent<MeshFilter>().sharedMesh = mesh; var r = o.GetComponent<MeshRenderer>(); r.sharedMaterial = map.Motion ? art.water : art.terrain; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (map.Motion) map.Motion.Also = r;
        }
        /// <summary>The look a designer gave this course: own trees, objects, flags, markers and ground. Null when it has none.</summary>
        public Own Own { get; private set; }
        /// <summary>Is there anything on this course, besides its buildings, that a ball can hit?</summary>
        public bool Solids => Made != null || Own != null; Collider met;
        /// <summary>Does a model or something else solid stand between these two spots? n = the way its surface faces.</summary>
        public bool Solid(Vector3 a, Vector3 b, out Vector3 n)
        {
            n = Vector3.up; if (!Solids) return false; var d = b - a; float l = d.magnitude; if (l < 1e-5f || !Physics.Raycast(a, d / l, out var h, l + .0213f, 1 << 8 | Own.Mask)) return false; n = Vector3.Dot(h.normal, d) > 0 ? -h.normal : h.normal; met = h.collider; return true;
        }
        /// <summary>What Against met last, for a person to read: "the flagstick", "a tree". Null for buildings and models. Tree = it was one.</summary>
        public string MetSaid { get; private set; } public bool MetTree { get; private set; }
        /// <summary>Models a designer added, or null.</summary>
        public Models Made { get; private set; }
        /// <summary>Modeled plants the course places by name; null when it has none.</summary>
        public Plants Plants { get; private set; }
        /// <summary>Would a ball going from p to q meet a wall, a roof or a model? If so, v becomes the way it goes on.</summary>
        public bool Against(Vector3 p, Vector3 q, ref Vector3 v)
        {
            MetSaid = null; MetTree = false; if (Town != null && Town.Between(p, q, out var at)) { v = Town.Off(p, at, v); Met = Town.Met; return true; } if (!Solid(p, q, out var n)) return false; if (met.TryGetComponent<Own.Stuff>(out var own)) { Met = own.Met; MetSaid = own.Said; MetTree = own.Tree; if (own.Cloth) { v = v * .12f + n * .15f; return true; } } else Met = Models.Said(met);      // cloth gives way, and the ball drops
            float into = Vector3.Dot(v, n); v = (v - n * into) * (n.y > .5f ? .8f : .6f) + n * Mathf.Max(-into * .38f, .25f); return true;
        }
        /// <summary>What Against met last, in words: the material of a model and its name, or the part of a building.</summary>
        public string Met { get; private set; }
        /// <summary>The nearest open ground for a ball that lies on or in a building or a model.</summary>
        public Vector3 Open(Vector3 p) { if (Town != null) p = Town.Out(p); if (Made != null) p = Made.Out(p); return Own != null ? Own.Out(p, this) : p; }
        /// <summary>The buildings, or null when the course has none.</summary>
        public Town Town { get; private set; }
        public CourseFile Info => c;
        GroundMap map; public GroundMap Map => map;
        /// <summary>What the ball is lying on: rough, semi, fairway, green, fringe, sand, tee, path, native or woodland.</summary>
        public string SurfaceAt(float x, float z) => map.At(x, z);

        // ---- Dressing the mown area for a practice mode ----
        readonly System.Collections.Generic.List<GameObject> pins = new System.Collections.Generic.List<GameObject>();
        bool dressed;
        /// <summary>range = as designed; driving = one fairway this wide (metres) with rough beside it; target = plain mown range with a green around the pin.</summary>
        public void Dress(string mode, float fairway = 0, Vector2? pin = null)
        {
            foreach (var p in pins) p.SetActive(mode == "range"); if (mode == "range" && !dressed) return;     // nothing has been changed yet
            dressed = mode != "range"; map.Dress(mode, fairway, pin);
        }

        byte[] raw;
        float[,] Heights()
        {
            int n = c.heightResolution; var h = new float[n, n];
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) { int i = (z * n + x) * 2; h[z, x] = (raw[i] | raw[i + 1] << 8) / 65535f; }
            return h;
        }

        /// <summary>Tall grass that can be seen from further away than the blades reach, and a few tufts under the trees.</summary>
        void PlantTufts(TerrainData data)
        {
            const int dn = 1024; data.SetDetailResolution(dn, 32); data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            DetailPrototype Kind(GameObject o, float w0, float w1, float h0, float h1) => new DetailPrototype { usePrototypeMesh = true, prototype = o, useInstancing = true, renderMode = DetailRenderMode.VertexLit, minWidth = w0, maxWidth = w1, minHeight = h0, maxHeight = h1, noiseSpread = .3f, positionJitter = 1f, healthyColor = Color.white, dryColor = Color.white };
            data.detailPrototypes = new[] { Kind(art.tuft, .55f, 1.15f, .6f, 1.3f), Kind(art.tall, .8f, 1.5f, .75f, 1.3f) }; var low = new int[dn, dn]; var tall = new int[dn, dn]; var rng = new System.Random(4);
            bool ownTall = Own?.Ground.ContainsKey("native") == true;      // the bunches of straw would not match
            for (int z = 0; z < dn; z++) for (int x = 0; x < dn; x++) { string k = SurfaceAt((x + .5f) * c.size / dn - c.tee[0], (z + .5f) * c.size / dn - c.tee[1]); if (k == "native") { if (!ownTall) tall[z, x] = rng.Next(2, 5); } else if (k == "woodland" && rng.NextDouble() < .35) low[z, x] = 1; }
            data.SetDetailLayer(0, 0, 0, low); data.SetDetailLayer(0, 0, 1, tall);
        }

        void PlaceTrees(TerrainData data)
        {
            // Only the models that this course uses are given to the terrain
            Forest = art.looks?.Length > 0 ? new Forest(c, art, Plants) : null; var used = new System.Collections.Generic.List<GameObject>(); var index = new System.Collections.Generic.Dictionary<GameObject, int>(); int Use(GameObject o) { if (!index.TryGetValue(o, out int i)) { index[o] = i = used.Count; used.Add(o); } return i; }
            var named = new System.Collections.Generic.Dictionary<string, GameObject>(); if (Plants != null || lush) foreach (var p in art.plants) named[p.name] = p.prefab; Vector3 At(float x, float z) => new Vector3((x + c.tee[0]) / c.size, 0, (z + c.tee[1]) / c.size);
            var all = c.trees.Select((t, i) => { var s = Forest != null ? Forest.Trees[i] : new Forest.Stand { look = -1, size = t[3] }; return new TreeInstance { prototypeIndex = Use(s.look < 0 ? art.trees[(int)t[0]] : art.looks[s.look].prefab), position = At(t[1], t[2]), widthScale = s.size, heightScale = s.size, rotation = t[4] * Mathf.Deg2Rad, color = Color.white, lightmapColor = Color.white }; })
                .Concat(Plants == null ? new TreeInstance[0] : Plants.Growing().Select(p => new TreeInstance { prototypeIndex = Use(named[p.kind]), position = At(p.x, p.z), widthScale = p.size, heightScale = p.size * p.tall, rotation = p.turn, color = Color.white, lightmapColor = Color.white }))
                .Concat(Own == null ? new TreeInstance[0] : Own.Growing.Select(s => new TreeInstance { prototypeIndex = Use(s.shape.Model), position = At(s.x, s.z), widthScale = s.size, heightScale = s.size, rotation = s.turn * Mathf.Deg2Rad, color = Color.white, lightmapColor = Color.white }))
                .Concat(!lush || floor == null ? new TreeInstance[0] : floor.Select(s => (s, kind: s.kind == "fern" ? "fern" : "wildbush_" + (1 + (int)(Mathf.Repeat(s.turn * 7, 1) * 3)))).Where(q => named.ContainsKey(q.kind)).Select(q => new TreeInstance { prototypeIndex = Use(named[q.kind]), position = At(q.s.x, q.s.z), widthScale = q.s.size, heightScale = q.s.size, rotation = q.s.turn, color = Color.white, lightmapColor = Color.white })).ToArray();
            data.SetTreeInstances(new TreeInstance[0], false); data.treePrototypes = used.Select(o => new TreePrototype { prefab = o }).ToArray(); data.RefreshPrototypes(); data.SetTreeInstances(all, true); Debug.Log($"[course] {all.Length} trees and plants in {used.Count} models");
        }
        /// <summary>Which model each tree has.</summary>
        public Forest Forest { get; private set; }

        GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material m, bool shadows = true)
        {
            var g = GameObject.CreatePrimitive(type); UnityEngine.Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }
        Transform Group(string name, float x, float z) { var t = new GameObject(name).transform; t.SetParent(Root); t.position = new Vector3(x, HeightAt(x, z), z); return t; }

        public Transform MakePin(float x, float z)
        {
            var g = Group("Pin", x, z); if (Own?.Pin != null) { Cup(g); Own.Raise(g, art); return g; }
            Part(PrimitiveType.Cylinder, g, new Vector3(0, 1.4f, 0), new Vector3(.035f, 1f, .035f), art.flagPole);
            Part(PrimitiveType.Cylinder, g, new Vector3(0, .15f, 0), new Vector3(.018f, .25f, .018f), art.flagPole); Cup(g);
            var f = new GameObject("Flag", typeof(MeshFilter), typeof(MeshRenderer), typeof(FlagWave)); f.transform.SetParent(g, false); f.transform.localPosition = new Vector3(0, 2.35f, 0); f.transform.localRotation = Quaternion.Euler(0, 18, 0);
            f.GetComponent<Renderer>().sharedMaterial = art.flag; return g;
        }

        public const float CupRadius = .054f, CupDepth = .105f;
        /// <summary>A real hole in the ground: the mask opens the terrain, and the cup below it follows the slope at its rim.</summary>
        void Cup(Transform g)
        {
            const int N = 40; var top = new Vector3[N + 1]; for (int i = 0; i <= N; i++) { float a = i * 2 * Mathf.PI / N; var p = new Vector3(Mathf.Cos(a) * CupRadius, 0, Mathf.Sin(a) * CupRadius); p.y = HeightAt(g.position.x + p.x, g.position.z + p.z) - g.position.y + .002f; top[i] = p; }
            var mv = new Vector3[N + 2]; mv[N + 1] = new Vector3(0, .002f, 0); top.CopyTo(mv, 0); var mt = new int[N * 3]; for (int i = 0; i < N; i++) { mt[i * 3] = N + 1; mt[i * 3 + 1] = i + 1; mt[i * 3 + 2] = i; }
            Piece("Cup mask", new Mesh { vertices = mv, triangles = mt }, art.cupMask);
            var v = new System.Collections.Generic.List<Vector3>(); var n = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var t = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= N; i++) { var p = top[i]; var into = new Vector3(-p.x, 0, -p.z).normalized; v.Add(p); v.Add(new Vector3(p.x, -CupDepth, p.z)); n.Add(into); n.Add(into); uv.Add(Vector2.zero); uv.Add(new Vector2(CupDepth, 0)); if (i < N) { int q = i * 2; t.AddRange(new[] { q, q + 1, q + 2, q + 1, q + 3, q + 2 }); } }
            int c = v.Count; v.Add(new Vector3(0, -CupDepth, 0)); for (int i = 0; i <= N; i++) v.Add(new Vector3(top[i].x, -CupDepth, top[i].z)); for (int i = c; i < v.Count; i++) { n.Add(Vector3.up); uv.Add(new Vector2(CupDepth, 1)); } for (int i = 0; i < N; i++) t.AddRange(new[] { c, c + i + 2, c + i + 1 });
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); Piece("Cup", m, art.cup);
            void Piece(string name, Mesh mesh, Material mat) { var o = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(OwnMesh)); o.transform.SetParent(g, false); o.GetComponent<MeshFilter>().sharedMesh = mesh; var r = o.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        }

        public Transform MakeSign(float x, float z, int number)
        {
            var g = Group($"Sign {number}", x, z); g.rotation = Quaternion.LookRotation(new Vector3(x, 0, z));
            Part(PrimitiveType.Cube, g, new Vector3(-.7f, .75f, .06f), new Vector3(.09f, 1.5f, .09f), art.matFrame); Part(PrimitiveType.Cube, g, new Vector3(.7f, .75f, .06f), new Vector3(.09f, 1.5f, .09f), art.matFrame);
            Part(PrimitiveType.Cube, g, new Vector3(0, 1.75f, 0), new Vector3(2.3f, 1.25f, .07f), art.sign);
            string text = number.ToString(); const float dw = .46f, dh = .92f, inset = .017f; var v = new Vector3[text.Length * 4]; var uv = new Vector2[v.Length]; var tris = new int[text.Length * 6]; var nrm = new Vector3[v.Length];
            for (int i = 0; i < text.Length; i++)
            {
                float l = (i - text.Length * .5f) * dw, d = text[i] - '0'; int q = i * 4;
                v[q] = new Vector3(l, -dh / 2, 0); v[q + 1] = new Vector3(l + dw, -dh / 2, 0); v[q + 2] = new Vector3(l + dw, dh / 2, 0); v[q + 3] = new Vector3(l, dh / 2, 0);
                uv[q] = new Vector2(d / 10 + inset, 0); uv[q + 1] = new Vector2((d + 1) / 10 - inset, 0); uv[q + 2] = new Vector2((d + 1) / 10 - inset, 1); uv[q + 3] = new Vector2(d / 10 + inset, 1);
                for (int k = 0; k < 4; k++) nrm[q + k] = Vector3.back; new[] { q, q + 2, q + 1, q, q + 3, q + 2 }.CopyTo(tris, i * 6);
            }
            var face = new GameObject("Number", typeof(MeshFilter), typeof(MeshRenderer)); face.transform.SetParent(g, false); face.transform.localPosition = new Vector3(0, 1.75f, -.045f);
            face.GetComponent<MeshFilter>().sharedMesh = new Mesh { vertices = v, uv = uv, normals = nrm, triangles = tris }; face.GetComponent<Renderer>().sharedMaterial = art.digits; return g;
        }

        /// <summary>Two coloured blocks either side of the ball.</summary>
        public Transform MakeTeeMarkers(float x, float z, float heading, Color colour, string set = null)
        {
            var g = Group("Tee markers", x, z); g.rotation = Quaternion.Euler(0, heading, 0); var own = Own?.Markers(set); var m = own != null ? null : new Material(art.sign) { color = colour };
            foreach (float way in new[] { -1f, 1f }) { float side = 2.4f * way; for (; Mathf.Abs(side) > 1.2f; side -= .1f * way) { var q = g.TransformPoint(new Vector3(side + .3f * way, 0, .4f)); if (SurfaceAt(q.x, q.z) == "tee") break; } var w = g.TransformPoint(new Vector3(side, 0, .4f)); if (own != null) { var o = new GameObject("Own marker").transform; o.SetParent(g, false); o.localPosition = new Vector3(side, HeightAt(w.x, w.z) - g.position.y, .4f); Own.Marker(own, o, colour); continue; } Part(PrimitiveType.Sphere, g, new Vector3(side, HeightAt(w.x, w.z) - g.position.y + .06f, .4f), Vector3.one * .16f, m); }
            return g;
        }

        void HittingMat()
        {
            var g = Group("Hitting mat", 0, 0);
            Part(PrimitiveType.Cube, g, new Vector3(-.75f, .02f, -.1f), new Vector3(2.3f, .05f, 1.75f), art.matFrame);
            Part(PrimitiveType.Cube, g, new Vector3(-.75f, .035f, -.1f), new Vector3(2.18f, .05f, 1.63f), art.mat);
            Part(PrimitiveType.Cylinder, g, new Vector3(0, .062f, 0), new Vector3(.045f, .004f, .045f), art.rubber);
        }
        public const float MatTop = .066f;
    }

    /// <summary>Lets go of a mesh that was made for one object only.</summary>
    public class OwnMesh : MonoBehaviour { void OnDestroy() { var f = GetComponent<MeshFilter>(); if (f && f.sharedMesh) Destroy(f.sharedMesh); } }

    /// <summary>Lets go of the ground textures with the course.</summary>
    public class OwnMap : MonoBehaviour { public GroundMap Map; void OnDestroy() => Map?.Free(); }

    /// <summary>A flag that shows the wind: which way, and how hard.</summary>
    public class FlagWave : MonoBehaviour
    {
        const int N = 12; Mesh mesh; Vector3[] v; public float Wide = .62f, Tall = .42f; public bool Sides; float phase, droop = -1; public static float Mph = 5;
        void Start()
        {
            phase = transform.position.z; v = new Vector3[(N + 1) * (Sides ? 4 : 2)]; mesh = new Mesh(); var tris = new System.Collections.Generic.List<int>();
            for (int i = 0; i < N; i++) { int a = i * 2; tris.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }); }
            // With a picture on it, the back is a cloth of its own, so that words read the right way from both sides
            var uv = new Vector2[v.Length]; for (int i = 0; i <= N; i++) { float u = i / (float)N; uv[i * 2] = new Vector2(u, 1); uv[i * 2 + 1] = new Vector2(u, 0); if (Sides) { int b = (N + 1 + i) * 2; uv[b] = new Vector2(1 - u, 1); uv[b + 1] = new Vector2(1 - u, 0); } } if (Sides) for (int i = 0; i < N; i++) { int a = (N + 1 + i) * 2; tris.AddRange(new[] { a, a + 2, a + 1, a + 2, a + 3, a + 1 }); }
            Shape(); mesh.vertices = v; mesh.uv = uv; mesh.triangles = tris.ToArray(); mesh.RecalculateNormals(); mesh.bounds = new Bounds(new Vector3(.2f, -.4f, 0), Vector3.one * 2f); GetComponent<MeshFilter>().sharedMesh = mesh;
        }
        void Shape()
        {
            float to = Mathf.Lerp(72, 4, Mathf.Clamp01(Mph / 15) * (.85f + .15f * Mathf.Sin(Time.time * 1.3f + phase))), quick = 2.5f + Mph * .5f; droop = droop < 0 ? to : Mathf.Lerp(droop, to, Time.deltaTime * 2); float c = Mathf.Cos(droop * Mathf.Deg2Rad), s = Mathf.Sin(droop * Mathf.Deg2Rad);
            for (int i = 0; i <= N; i++) { float u = i / (float)N, w = Mathf.Sin(u * 7 - Time.time * quick + phase) * (.02f + .05f * Mathf.Clamp01(Mph / 12)) * u, x = u * Wide; v[i * 2] = new Vector3(x * c, -x * s - u * u * .04f, w); v[i * 2 + 1] = new Vector3(x * c, -Tall - x * s * .85f - u * u * .04f, w * 1.1f); if (Sides) { v[(N + 1 + i) * 2] = v[i * 2]; v[(N + 1 + i) * 2 + 1] = v[i * 2 + 1]; } }
            transform.rotation = Quaternion.Euler(0, Air.Toward - 90, 0);
        }
        void Update() { Shape(); mesh.vertices = v; mesh.RecalculateNormals(); }
    }
}
