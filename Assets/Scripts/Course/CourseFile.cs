using System.IO;
using Newtonsoft.Json;

namespace HomeRange.Course
{
    /// <summary>
    /// A course is a folder: course.json + height.r16 + surface.png. The range is just the first one.
    /// height.r16 is the RAW 16-bit little-endian heightmap that LiDAR terrain tools already export for Unity.
    /// surface.png is grey: each pixel's value is an index into "surfaces". Units are metres.
    /// </summary>
    public class CourseFile
    {
        public int format; public string name, kind; public float size, heightRange; public int heightResolution;
        public float? low;                      // the ground height (metres) that a value of 0 stands for; not in older courses
        public float[] tee; public Stripes stripes; public string[] surfaces, treeKinds; public Item[] objects;
        public float[][] trees;                  // kind, x, z, scale, rotation; x/z from the tee
        // Playable courses (kind "course"): world origin is the middle of the land, +Z is north
        public bool coast; public string place, credit;
        /// <summary>The grass its designer chose (see Grasses), or nothing: then the region decides.</summary>
        public string grass; public string[] teeSets; public float[] crown, picture; public float[][] boundary; public Hole[] holes;
        /// <summary>Where the outline comes from: map, holes (a guess around the holes, because the map has none) or own (a course from scratch). Not in older courses.</summary>
        public string boundaryFrom;
        [JsonIgnore] public string Folder;
        [JsonIgnore] public bool Playable => kind == "course" && holes?.Length > 0;
        [JsonIgnore] public int Par { get { int p = 0; foreach (var h in holes) p += h.par; return p; } }

        /// <summary>way = the corners of the hole between tee and green; card = the scorecard's yardage for each set of tees.</summary>
        public class Hole { public int number, par, handicap; public float[] pin; public float[][] way, green; public System.Collections.Generic.Dictionary<string, float[]> tees; public System.Collections.Generic.Dictionary<string, int> card; }

        public Building[] buildings;             // none in courses made before there were buildings
        /// <summary>outline = its corners in order; height = from the ground to the edge of the roof; roof and wall may be left open.</summary>
        public class Building { public string kind, roof, wall; public float[][] outline; public float height; }

        /// <summary>A name for how this course lies on its grid, and how to turn places from before it had that name into its own: x = a x + b z + c, z = d x + e z + f.</summary>
        public string land; public float[] was;
        public Road[] roads; public Lot[] lots; public Bridge[] bridges;       // none in courses made before there were roads
        /// <summary>kind = highway, road, street, drive, pad (a concrete driveway), walk, crossing or track. up = height above sea level at each point of a road that runs over a bridge.</summary>
        public class Road { public string kind; public float width; public int lanes; public bool oneway; public float[][] line; public float[] up; }
        /// <summary>kind = lot, pool or court.</summary>
        public class Lot { public string kind; public float[][] outline; }
        /// <summary>kind = wood or concrete; up = height of the deck above sea level at each point.</summary>
        public class Bridge { public string kind; public float width; public float[][] line; public float[] up; }

        public class Stripes { public float width, angle; }
        public class Item { public string type; public float x, z; public int yards; }

        public static CourseFile Load(string folder)
        {
            var c = JsonConvert.DeserializeObject<CourseFile>(File.ReadAllText(Path.Combine(folder, "course.json")));
            c.Folder = folder;
            return c;
        }
    }
}
