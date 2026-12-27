using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>One kind of turf: which pictures it uses, its colours, and how its blades stand. It is only a look; how the ball rolls is set by green speed and firmness.</summary>
    public class Grass
    {
        public string Id, Name, About; public string Fairway, Rough, Green;
        /// <summary>Colours (linear) and patchiness that differ from the plain ones, and blades that do.</summary>
        public Dictionary<string, Vector4> Colors = new Dictionary<string, Vector4>(), Blades = new Dictionary<string, Vector4>();
    }

    public static class Grasses
    {
        static Vector4 C(float r, float g, float b, float a) => new Vector4(r, g, b, a);
        /// <summary>fairway, rough, green and lawn as plain colours; the cuts in between are mixed from them.</summary>
        static Grass Make(string id, string name, string about, string fairway, string rough, string green, Vector4 f, Vector4 r, Vector4 g, Vector4 wild, Vector4 lawn, float stripes, params (string, Vector4)[] blades)
        {
            Vector4 Mul(Vector4 c, float k, float a) => new Vector4(c.x * k, c.y * k, c.z * k, a); Vector4 Mix(Vector4 a, Vector4 b, float t, float p) { var c = Vector4.Lerp(a, b, t); c.w = p; return c; }
            var o = new Grass { Id = id, Name = name, About = about, Fairway = fairway, Rough = rough, Green = green };
            o.Colors["fairway"] = f; o.Colors["fairway_light"] = Mul(f, 1 + stripes, f.w); o.Colors["fairway_dark"] = Mul(f, 1 - stripes, f.w); o.Colors["rough"] = r; o.Colors["green"] = g; o.Colors["fringe"] = Mix(f, g, .35f, f.w); o.Colors["tee"] = Mix(f, g, .15f, f.w * .6f); o.Colors["semi"] = Mix(f, r, .55f, (f.w + r.w) / 2); o.Colors["native"] = wild; o.Colors["lawn"] = lawn;
            foreach (var (k, v) in blades) o.Blades[k] = v; return o;
        }
        public static readonly Grass[] All =
        {
            Make("bent", "Bentgrass", "Bentgrass greens and fairways with bluegrass rough: the Midwest and the Northeast.", "fairway", "rough", "green", C(.072f, .132f, .034f, .35f), C(.050f, .092f, .026f, .7f), C(.090f, .160f, .050f, .15f), C(.150f, .135f, .058f, .8f), C(.060f, .112f, .030f, .35f), .15f),
            Make("poa", "Poa annua", "Poa annua greens, a little mottled, with dark ryegrass around them: the Pacific coast.", "fairway", "rough", "green_poa", C(.066f, .118f, .032f, .45f), C(.046f, .082f, .025f, .8f), C(.098f, .158f, .054f, .4f), C(.165f, .140f, .064f, .8f), C(.056f, .102f, .029f, .35f), .12f),
            Make("bermuda", "Bermuda", "Bermuda from tee to green, short, stiff and yellow-green: the South.", "fairway_warm", "rough_warm", "green", C(.088f, .138f, .030f, .35f), C(.074f, .112f, .028f, .6f), C(.098f, .148f, .034f, .15f), C(.170f, .145f, .065f, .8f), C(.078f, .124f, .030f, .4f), .10f, ("rough", new Vector4(.046f, .0068f, 1, .9f)), ("fairway", new Vector4(.011f, .0048f, 1, .7f))),
            Make("zoysia", "Zoysia", "Pale, dense zoysia fairways between dark tall fescue rough, with bentgrass greens: Missouri, Kansas and nearby.", "fairway_warm", "rough", "green", C(.098f, .138f, .042f, .3f), C(.044f, .080f, .024f, .7f), C(.090f, .158f, .050f, .15f), C(.160f, .140f, .062f, .8f), C(.058f, .104f, .029f, .4f), .08f, ("rough", new Vector4(.090f, .0078f, .95f, .6f))),
            Make("fescue", "Fescue", "Fine fescue with a lot of straw in it, and tall golden grass: seaside links.", "fairway_fescue", "rough_fescue", "green", C(.108f, .128f, .050f, .6f), C(.128f, .122f, .055f, .8f), C(.096f, .142f, .050f, .35f), C(.215f, .175f, .085f, .8f), C(.080f, .112f, .040f, .5f), .06f, ("rough", new Vector4(.115f, .0038f, .85f, 1)), ("native", new Vector4(.60f, .0055f, .6f, .7f))),
            Make("desert", "Desert ryegrass", "Bright ryegrass sown for the winter, with Bermuda gone tan beside it: Arizona and Nevada.", "fairway", "rough_warm", "green", C(.070f, .140f, .032f, .2f), C(.190f, .150f, .078f, .7f), C(.086f, .160f, .046f, .1f), C(.235f, .185f, .110f, .6f), C(.066f, .128f, .031f, .3f), .15f, ("rough", new Vector4(.038f, .0060f, .9f, .9f)), ("native", new Vector4(.34f, .0070f, .16f, .6f))),
        };
        public static Grass Get(string id) => All.FirstOrDefault(g => g.Id == id);

        static readonly (string id, string[] places)[] Regions =
        {
            ("bermuda", new[] { "florida", "georgia", "alabama", "mississippi", "louisiana", "texas", "south carolina", "north carolina", "oklahoma", "arkansas", "tennessee", "hawaii", "puerto rico" }), ("zoysia", new[] { "missouri", "kansas" }), ("desert", new[] { "arizona", "nevada" }),
            ("poa", new[] { "california", "oregon", "washington" }), ("fescue", new[] { "scotland", "ireland", "england", "wales" }),
        };
        /// <summary>The usual grass where this course is. place = town and state.</summary>
        public static Grass ByPlace(string place, bool coast)
        {
            string s = (place ?? "").Split(',').Last().Trim().ToLowerInvariant(); if (coast && s == "oregon") return Get("fescue"); foreach (var (id, places) in Regions) if (places.Contains(s)) return Get(id); return All[0];
        }
        /// <summary>The player's own choice, then the designer's, then the region's. pick = null or unknown for no choice.</summary>
        public static Grass For(CourseFile c, string pick) => Get(pick) ?? Get(c.grass) ?? ByPlace(c.place, c.coast);
    }
}
