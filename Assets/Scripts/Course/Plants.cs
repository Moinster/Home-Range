using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>Garden and wild plants that a course places by name, in plants.json beside its models. The app draws them like its trees: modeled up
    /// close, simpler far away, moving in the wind. Each group stands in for one piece of models.glb, which is then not shown. When a
    /// designer takes that piece out, its plants go too, and a version of the app without these plants still shows the piece. A group without a piece always stands, also on a course without models.</summary>
    public class Plants
    {
        /// <summary>at = x, z, size, turn (radians), then if wanted how much taller than wide, and a height for plants that stand in a planter (as in models.glb).</summary>
        public class Group { public string piece, kind; public float[][] at; }
        class Book { public Group[] groups; }
        /// <summary>For the ball, at size 1: how wide and tall the leaves are, where they begin, how thick the trunk is and how well the leaves hold a ball.</summary>
        public struct Body { public float r, top, low, trunk, hold; public Body(float r, float top, float low, float trunk, float hold) { this.r = r; this.top = top; this.low = low; this.trunk = trunk; this.hold = hold; } }
        static readonly Body Shrub = new Body(1.25f, 1.55f, -.2f, 0, 4), Soft = new Body();
        public static readonly Dictionary<string, Body> Bodies = new Dictionary<string, Body>
        {
            ["azalea_pink"] = Shrub, ["azalea_white"] = Shrub, ["azalea_red"] = Shrub, ["hydrangea"] = Shrub, ["bougainvillea"] = Shrub, ["hibiscus"] = new Body(1.2f, 2, -.2f, 0, 4), ["brittlebush"] = new Body(.6f, .7f, -.1f, 0, 4),
            ["lupine"] = Soft, ["heather"] = Soft, ["fern"] = Soft, ["poppy"] = Soft, ["iceplant"] = Soft, ["cordgrass"] = Soft, ["prairie"] = Soft, ["sunflower"] = Soft,
            ["agave"] = new Body(.5f, .6f, -.1f, 0, 10), ["barrel"] = new Body(.33f, .68f, -.1f, .3f, 20), ["saguaro"] = new Body(0, 6.2f, 0, .3f, 0),
            ["willow"] = new Body(6, 9.6f, 2, .4f, 1), ["liveoak"] = new Body(7.4f, 9.4f, 2.4f, .6f, 1), ["eucalyptus"] = new Body(3.6f, 16.5f, 5.6f, .35f, 1), ["dogwood"] = new Body(2.8f, 5.5f, 1.7f, .14f, 1), ["palm"] = new Body(2.6f, 12.4f, 9.6f, .2f, 1),
            ["eighteen"] = new Body(6, 8.8f, 2, .42f, 1), ["eighteen_1"] = new Body(6, 8.8f, 2, .42f, 1), ["eighteen_2"] = new Body(4, 7.6f, 2.1f, .3f, 1),          // the two cypresses in the 18th fairway of Pebble Beach
        };
        public readonly Group[] Groups; readonly HashSet<string> pieces;
        readonly string[][] looks; Plants(Group[] g, CourseArt art) { Groups = g; looks = art.looks == null ? g.Select(q => q.at.Select(a => q.kind).ToArray()).ToArray() : Forest.Vary(g, art); if (art.looks != null) foreach (var l in art.looks) if (Is2(l.name) && !Bodies.ContainsKey(l.name) && Bodies.TryGetValue(Parent(l.name), out var b)) Bodies[l.name] = new Body(b.r > 0 ? l.r : 0, l.top, b.r > 0 ? l.low : 0, b.trunk, b.hold); pieces = new HashSet<string>(g.Where(q => q.piece != null).Select(q => q.piece)); }
        static bool Is2(string name) => Forest.Family(name) != name; static string Parent(string name) => Forest.Family(name) == "fanpalm" ? "palm" : Forest.Family(name);
        static bool Is(string name, string piece) => name == piece || name.StartsWith(piece + " ", StringComparison.Ordinal);

        /// <summary>The plants of a course; null when it has none. made = its models, art = the plants this version of the app has.</summary>
        public static Plants Of(CourseFile c, Glb.Scene made, CourseArt art)
        {
            string f = Path.Combine(c.Folder, "plants.json"); if (art.plants == null || !File.Exists(f)) return null;
            try
            {
                var names = made == null ? new string[0] : made.Pieces.Select(p => p.Name).Distinct().ToArray(); var known = new HashSet<string>(art.plants.Select(p => p.name)); var all = JsonConvert.DeserializeObject<Book>(File.ReadAllText(f))?.groups ?? new Group[0];
                // a piece whose plants are not all known stays as it is
                var strange = new HashSet<string>(all.Where(g => g.at == null || !known.Contains(g.kind) || g.at.Any(a => a == null || a.Length < 4)).Select(g => g.piece ?? ""));
                var use = all.Where(g => g.piece == null ? g.at != null && known.Contains(g.kind) && g.at.All(a => a != null && (a.Length == 4 || a.Length == 5)) : !strange.Contains(g.piece) && names.Any(n => Is(n, g.piece))).ToArray(); return use.Length > 0 ? new Plants(use, art) : null;
            }
            catch (Exception e) when (e is JsonException || e is IOException) { Debug.LogWarning("[course] the plants can't be read: " + e.Message); return null; }
        }
        public bool Replaces(string name) => pieces.Any(p => Is(name, p));
        /// <summary>Every plant that stands on the ground.</summary>
        public IEnumerable<(string kind, float x, float z, float size, float turn, float tall)> Growing() { for (int i = 0; i < Groups.Length; i++) for (int j = 0; j < Groups[i].at.Length; j++) { var a = Groups[i].at[j]; if (a.Length < 6) yield return (looks[i][j], a[0], a[1], a[2], a[3], a.Length > 4 ? a[4] : 1); } }
        /// <summary>Plants in planters are set one by one. up = how far the models were moved.</summary>
        public void Pot(CourseArt art, Transform root, float up)
        {
            var home = new GameObject("Potted plants").transform; home.SetParent(root); var kind = art.plants.ToDictionary(p => p.name, p => p.prefab);
            foreach (var g in Groups) foreach (var a in g.at) if (a.Length >= 6) { var o = UnityEngine.Object.Instantiate(kind[g.kind], new Vector3(a[0], a[5] + up, a[1]), Quaternion.Euler(0, a[3] * Mathf.Rad2Deg, 0), home); o.transform.localScale = new Vector3(a[2], a[2] * a[4], a[2]); }
        }
        /// <summary>The same spot, or the nearest one beside the trunk when it is inside one.</summary>
        public Vector3 Beside(Vector3 p)
        {
            foreach (var t in Growing()) if (Bodies.TryGetValue(t.kind, out var b) && b.trunk > 0) { float dx = p.x - t.x, dz = p.z - t.z, r = b.trunk * t.size + .04f, d = Mathf.Sqrt(dx * dx + dz * dz); if (d >= r) continue; if (d < .001f) { dx = 1; dz = 0; d = 1; } return new Vector3(t.x + dx / d * r, p.y, t.z + dz / d * r); }
            return p;
        }
        /// <summary>Does the crown or trunk of a plant stand over this spot? Around the two cypresses in the 18th fairway of Pebble Beach nothing else stands within 13 m: trees there are stand-ins from before they were modeled.</summary>
        public bool Over(float x, float z) => Growing().Any(p => Bodies.TryGetValue(p.kind, out var b) && Mathf.Max(Forest.Family(p.kind) == "eighteen" ? 13 : b.r * .7f, b.trunk) * p.size is float r && (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) < r * r);
    }
}
