using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace HomeRange.Making
{
    /// <summary>Gets public data for a course, and keeps it in the course's "source" folder so nothing is asked for twice.
    /// The free servers ask apps to say who they are, to search only on request and to make one call at a time.</summary>
    public class Fetch
    {
        public const string Agent = "HomeRangeCourseBuilder/1.0 (desktop golf simulator)"; const string Usgs = "https://elevation.nationalmap.gov/arcgis/rest/services/3DEPElevation/ImageServer/exportImage", Plain = "https://basemap.nationalmap.gov/arcgis/rest/services/USGSImageryOnly/MapServer/export", Photo = "https://imagery.nationalmap.gov/arcgis/rest/services/USGSNAIPPlus/ImageServer/exportImage";
        static readonly string[] Maps = { "https://overpass-api.de/api/interpreter", "https://overpass.private.coffee/api/interpreter" };
        public class Found { public string Name, Place, Osm, Country; public double Lat, Lon, South, North, West, East; }
        public class Bounds { public double west, south, east, north; }
        public string Error { get; private set; } public Action<string> Say = _ => { }; static float last = -9;
        /// <summary>Tests use a stand-in server on this PC: -sources http://127.0.0.1:port</summary>
        static string At(string url) { string own = HomeRange.App.RangeApp.Arg("-sources"); return own == null ? url : own + new Uri(url).PathAndQuery; }
        static string N(double v) => v.ToString("0.#######", CultureInfo.InvariantCulture);

        IEnumerator Get(UnityWebRequest q, int timeout, string what, Action<byte[]> got)
        {
            Error = null; while (Time.realtimeSinceStartup < last + 1.1f) yield return null; last = Time.realtimeSinceStartup; q.SetRequestHeader("User-Agent", Agent); q.timeout = timeout; q.SendWebRequest();
            while (!q.isDone) { if (q.downloadedBytes > 200000) Say($"{what}: {q.downloadedBytes / 1048576f:0.0} MB"); yield return null; }
            Tired = q.responseCode >= 502 && q.responseCode <= 504; if (q.result == UnityWebRequest.Result.Success) got(q.downloadHandler.data); else Error = q.responseCode == 429 || Tired ? $"{what}: the free server is busy. Please try again in a few minutes." : q.responseCode == 0 ? $"{what}: no answer. Is this PC online?" : $"{what}: the server answered with error {q.responseCode}."; q.Dispose();
        }
        /// <summary>Runs the photo pieces that are fetched side by side.</summary>
        public MonoBehaviour Host; public bool Simple { get; private set; } bool Tired;
        /// <summary>The survey's servers sometimes trip over a request they answer a moment later: two more tries, further apart.</summary>
        IEnumerator Patient(string url, string what, Action<byte[]> got) { for (int i = 0; i < 3; i++) { yield return Get(UnityWebRequest.Get(url), 180, what, got); if (Error == null || !Tired || i == 2) break; Say($"{what}: the server is busy, trying again"); float end = Time.realtimeSinceStartup + 4 + 8 * i; while (Time.realtimeSinceStartup < end) yield return null; } }
        public IEnumerator Search(string text, Action<List<Found>> done)
        {
            List<Found> Read(byte[] b) => JArray.Parse(System.Text.Encoding.UTF8.GetString(b)).Where(j => (string)j["type"] == "golf_course").Select(j => { var a = j["address"]; var x = j["boundingbox"].Select(v => double.Parse((string)v, CultureInfo.InvariantCulture)).ToArray(); string town = (string)(a?["city"] ?? a?["town"] ?? a?["village"] ?? a?["municipality"] ?? a?["county"]), state = (string)a?["state"]; return new Found { Name = (string)j["name"] ?? "", Place = string.Join(", ", new[] { town, state?.Replace("Alba / Scotland", "Scotland") }.Where(s => !string.IsNullOrEmpty(s))), Country = (string)a?["country_code"], Osm = $"{(string)j["osm_type"]}/{(string)j["osm_id"]}", Lat = double.Parse((string)j["lat"], CultureInfo.InvariantCulture), Lon = double.Parse((string)j["lon"], CultureInfo.InvariantCulture), South = x[0], North = x[1], West = x[2], East = x[3] }; }).Where(f => f.Osm.StartsWith("way/") || f.Osm.StartsWith("relation/")).ToList();
            string Url(string s) => At("https://nominatim.openstreetmap.org/search?format=jsonv2&addressdetails=1&limit=12&q=" + UnityWebRequest.EscapeURL(s)); var o = new List<Found>();
            // Courses are often on the map under a plainer name than the sign at the gate says
            string plain = System.Text.RegularExpressions.Regex.Replace(text, @"\b(golf|links|course|club|country|resort|gc|cc|the)\b", " ", System.Text.RegularExpressions.RegexOptions.IgnoreCase), bare = System.Text.RegularExpressions.Regex.Replace(plain, @"\s+", " ").Replace(" ,", ",").Trim(' ', ',');
            string With(string kind) => bare.Contains(",") ? bare.Insert(bare.IndexOf(','), kind) : bare + kind; foreach (string ask in new[] { text, With(" golf course"), With(" golf"), bare }.Where(q => q.Length > 2).Distinct(StringComparer.OrdinalIgnoreCase)) { yield return Get(UnityWebRequest.Get(Url(ask)), 20, "Search", b => o = Read(b)); if (Error != null || o.Count > 0) break; } done(o);
        }
        /// <summary>True where there are open ground heights for this course.</summary>
        public static bool Covers(Found f) => f.Country == "us" || f.Country == "gb" && f.Place.EndsWith("Scotland") && Scotland.Here(f.Lat, f.Lon);
        public IEnumerator Map(Found f, string folder)
        {
            double kx = Math.Cos(f.Lat * Math.PI / 180) * 111320, side = Math.Max(1100, Math.Max((f.North - f.South) * 111200, (f.East - f.West) * kx) + 400), cy = (f.North + f.South) / 2, cx = (f.East + f.West) / 2, dy = side / 2 / 111200, dx = side / 2 / kx; string box = $"({N(cy - dy)},{N(cx - dx)},{N(cy + dy)},{N(cx + dx)})", ask = $"[out:xml][timeout:60][maxsize:100000000];(nwr[golf]{box};wr[leisure=golf_course]{box};wr[natural~\"^(water|wood|scrub|heath|grassland|wetland|coastline|cliff|beach|sand|shoal|bare_rock|rock|stone|scree|shingle)$\"]{box};wr[landuse=forest]{box};way[waterway]{box};way[golf_cart]{box};);out body;>;out skel qt;";
            for (int i = 0; i < Maps.Length; i++) { var w = new WWWForm(); w.AddField("data", ask); yield return Get(UnityWebRequest.Post(At(Maps[i]), w), 90, "Map", b => { Directory.CreateDirectory(Path.Combine(folder, "source")); File.WriteAllBytes(Path.Combine(folder, "source", "map.osm"), b); }); if (Error == null) break; if (i + 1 < Maps.Length) Say("That map server is busy, trying another"); }
        }
        /// <summary>Everything on the land of a course that is not its map: ground height, photo, and the buildings around it.</summary>
        public IEnumerator Land(Spot o, float size, string folder) { yield return Ground(o, size, folder); if (Error == null) yield return Buildings(o, size, folder); if (Error == null) yield return Around(o, size, folder); }
        public static string TownFile(string folder) => Path.Combine(folder, "source", "buildings.osm");
        /// <summary>True when the map servers had no time for the buildings. The course is made without them, and the next build asks again.</summary>
        public bool NoBuildings { get; private set; }
        IEnumerator Buildings(Spot o, float size, string folder)
        {
            string f = TownFile(folder); if (File.Exists(f)) yield break; float h = size / 2; var a = o.From(-h, -h); var b = o.From(h, h); string box = $"({N(a.lat)},{N(a.lon)},{N(b.lat)},{N(b.lon)})", ask = $"[out:xml][timeout:60][maxsize:100000000];(way[building]{box};relation[building][type=multipolygon]{box};way[man_made=pier]{box};);out body;>;out skel qt;"; Say("Buildings");
            for (int i = 0; i < Maps.Length; i++) { var w = new WWWForm(); w.AddField("data", ask); yield return Get(UnityWebRequest.Post(At(Maps[i]), w), 90, "Buildings", d => { string x = System.Text.Encoding.UTF8.GetString(d); if (x.Contains("</osm>") && !x.Contains("<remark>")) File.WriteAllBytes(f, d); }); if (File.Exists(f)) break; } NoBuildings = !File.Exists(f); if (NoBuildings) Debug.LogWarning("[studio] no buildings: " + Error); Error = null;
        }
        public static string RoadFile(string folder) => Path.Combine(folder, "source", "roads.osm");
        /// <summary>Roads, sidewalks, parking lots and how the land around the course is used.</summary>
        IEnumerator Around(Spot o, float size, string folder)
        {
            string f = RoadFile(folder); if (File.Exists(f)) yield break; float h = size / 2; var a = o.From(-h, -h); var b = o.From(h, h); string box = $"({N(a.lat)},{N(a.lon)},{N(b.lat)},{N(b.lon)})", ask = $"[out:xml][timeout:60][maxsize:100000000];(way[highway]{box};wr[amenity=parking]{box};wr[landuse]{box};wr[leisure~\"^(park|pitch|playground|swimming_pool)$\"]{box};);out body;>;out skel qt;"; Say("Roads and sidewalks");
            for (int i = 0; i < Maps.Length; i++) { var w = new WWWForm(); w.AddField("data", ask); yield return Get(UnityWebRequest.Post(At(Maps[i]), w), 90, "Roads", d => { string x = System.Text.Encoding.UTF8.GetString(d); if (x.Contains("</osm>") && !x.Contains("<remark>")) File.WriteAllBytes(f, d); }); if (File.Exists(f)) break; } if (!File.Exists(f)) { NoBuildings = true; Debug.LogWarning("[studio] no roads: " + Error); } Error = null;
        }
        /// <summary>Gives the maker the roads that were fetched before, if there are any.</summary>
        public static void AddRoads(CourseMaker m, string folder) { string f = RoadFile(folder); if (m.Surrounded || m.Scratch || !File.Exists(f)) return; try { m.Streets(MapData.Read(File.ReadAllText(f))); } catch (System.Xml.XmlException) { File.Delete(f); } }
        /// <summary>Gives the maker the buildings that were fetched before, if there are any.</summary>
        public static void AddTown(CourseMaker m, string folder) { string f = TownFile(folder); if (!File.Exists(f)) return; try { m.Town(MapData.Read(File.ReadAllText(f))); } catch (System.Xml.XmlException) { File.Delete(f); } }
        /// <summary>Ground height and photo for a square of land. Skips what is already there.</summary>
        IEnumerator Ground(Spot o, float size, string folder)
        {
            Error = null; string dir = Path.Combine(folder, "source"), note = Path.Combine(dir, "land.json"), gf = Path.Combine(dir, "ground.tif"), pf = Path.Combine(dir, "photo.jpg"); float h = size / 2 + 8; var c = new[] { o.From(-h, -h), o.From(h, -h), o.From(-h, h), o.From(h, h) }; var b = new Bounds { west = c.Min(p => p.lon), east = c.Max(p => p.lon), south = c.Min(p => p.lat), north = c.Max(p => p.lat) };
            if (File.Exists(note)) { var was = JsonConvert.DeserializeObject<Bounds>(File.ReadAllText(note)); const double e = 1e-5; if (was.west <= b.west + e && was.east >= b.east - e && was.south <= b.south + e && was.north >= b.north - e) b = was; else { File.Delete(gf); foreach (var old in Directory.GetFiles(dir, "photo*.jpg")) File.Delete(old); } } Directory.CreateDirectory(dir); File.WriteAllText(note, JsonConvert.SerializeObject(b));
            if (Scotland.Here(o.Lat, o.Lon))
            {
                // No open aerial photo exists for Scotland: trees come from the height of what stands on the ground, and the pictures are drawn
                if (File.Exists(gf) && File.Exists(Path.Combine(dir, "above.tif"))) yield break; var s = new Scotland(At, t => Say(t)) { Host = Host }; yield return s.Fill(b, Mathf.Clamp(Mathf.CeilToInt(2 * h / .7f), 512, 4000), dir); Error = s.Error; yield break;
            }
            string Url(string s, int px, string more) => At($"{s}?f=image&bbox={N(b.west)},{N(b.south)},{N(b.east)},{N(b.north)}&bboxSR=4326&imageSR=4326&size={px},{px}&adjustAspectRatio=false&{more}");
            if (!File.Exists(gf)) { yield return Patient(Url(Usgs, Mathf.Clamp(Mathf.CeilToInt(2 * h), 512, 3000), "format=tiff&pixelType=F32&interpolation=RSP_BilinearInterpolation"), "Ground height", d => { if (d.Length > 1000 && d[0] == d[1] && (d[0] == 'I' || d[0] == 'M')) File.WriteAllBytes(gf, d); }); if (Error == null && !File.Exists(gf)) Error = "Ground height: the server sent something else. Please try again later."; if (Error != null) yield break; }
// The photo comes in pieces: the server gives up on one big picture
            int px = Mathf.Clamp(Mathf.CeilToInt(2 * h / (size > 1300 ? .5f : .4f)), 1024, 6000), k = Mathf.CeilToInt(px / 1500f), one = px / k, done = 0, busy = 0; string bad = null; if (File.Exists(pf)) yield break;
            foreach (var old in Directory.GetFiles(dir, "photo-*.jpg")) if (!Path.GetFileName(old).StartsWith($"photo-{k}-")) File.Delete(old);
            // Each piece takes the server about half a minute however small it is, so three are asked for side by side
            IEnumerator One(int y, int x)
            {
                string to = Path.Combine(dir, $"photo-{k}-{y}-{x}.jpg"); double w = (b.east - b.west) / k, t = (b.north - b.south) / k; string box = $"{N(b.west + x * w)},{N(b.north - (y + 1) * t)},{N(b.west + (x + 1) * w)},{N(b.north - y * t)}"; var f = new Fetch();
                yield return f.Patient(At($"{Photo}?f=image&bbox={box}&bboxSR=4326&imageSR=4326&size={one},{one}&adjustAspectRatio=false&format=jpg&compressionQuality=90&bandIds=0,1,2&interpolation=RSP_BilinearInterpolation"), "Aerial photo", d => { if (d.Length > 1000 && d[0] == 0xFF && d[1] == 0xD8) File.WriteAllBytes(to, d); }); if (File.Exists(to)) done++; else bad = f.Error ?? "Aerial photo: the server sent something else. Please try again later."; busy--;
            }
            for (int i = 0; i < k * k && bad == null; i++) { if (File.Exists(Path.Combine(dir, $"photo-{k}-{i / k}-{i % k}.jpg"))) { done++; continue; } while (busy >= 3) { Say($"Aerial photo: {done} of {k * k} pieces"); yield return null; } if (bad != null) break; busy++; Host.StartCoroutine(One(i / k, i % k)); }
            while (busy > 0) { Say($"Aerial photo: {done} of {k * k} pieces"); yield return null; }
            // The detailed photo server is slow on bad days. The survey's ready-made base map is coarser, but it answers.
            if (bad != null) { Say("The detailed photo is not available, getting a simpler one"); yield return Patient(At($"{Plain}?f=image&bbox={N(b.west)},{N(b.south)},{N(b.east)},{N(b.north)}&bboxSR=4326&imageSR=4326&size={Mathf.Min(px, 4000)},{Mathf.Min(px, 4000)}&format=jpg"), "Aerial photo", d => { if (d.Length > 1000 && d[0] == 0xFF && d[1] == 0xD8) File.WriteAllBytes(pf, d); }); if (File.Exists(pf)) { bad = null; Simple = true; } } Error = bad;
        }
        public static Sheet ReadGround(string folder) { var s = Corners(folder); s.Height = HeightTiff.Read(File.ReadAllBytes(Path.Combine(folder, "source", "ground.tif")), out s.W, out s.H); return s; }
        /// <summary>How far trees, bushes and houses stand up from the ground, or null where no survey measured it.</summary>
        public static Sheet ReadAbove(string folder) { string f = Path.Combine(folder, "source", "above.tif"); if (!File.Exists(f)) return null; var s = Corners(folder); s.Height = HeightTiff.Read(File.ReadAllBytes(f), out s.W, out s.H); return s; }
        /// <summary>Who measured the ground, when it was not the US Geological Survey.</summary>
        public static string CreditOf(string folder) { string f = Path.Combine(folder, "source", "credit.txt"); return File.Exists(f) ? File.ReadAllText(f) : null; }
        /// <summary>Needs the main thread, because Unity unpacks the picture. Null where there is no open photo.</summary>
        public static Sheet ReadPhoto(string folder)
        {
            if (CreditOf(folder) != null) return null; var s = Corners(folder); string dir = Path.Combine(folder, "source"); var files = File.Exists(Path.Combine(dir, "photo.jpg")) ? new[] { Path.Combine(dir, "photo.jpg") } : Directory.GetFiles(dir, "photo-*.jpg"); int k = files.Length == 1 && files[0].EndsWith("photo.jpg") ? 1 : int.Parse(Path.GetFileName(files[0]).Split('-')[1]);
            for (int f = 0; f < k * k; f++)
            {
                string from = k == 1 && files.Length == 1 ? files[0] : Path.Combine(dir, $"photo-{k}-{f / k}-{f % k}.jpg"); var t = new Texture2D(2, 2, TextureFormat.RGB24, false); if (!t.LoadImage(File.ReadAllBytes(from))) { File.Delete(from); throw new Exception("Part of the aerial photo is damaged. Please build again to fetch it once more."); } int w = t.width, h = t.height; if (s.Photo == null) { s.W = w * k; s.H = h * k; s.Photo = new Color32[s.W * s.H]; }
                var p = t.GetPixels32(); UnityEngine.Object.Destroy(t); int x0 = f % k * w, y0 = f / k * h; for (int y = 0; y < h; y++) Array.Copy(p, y * w, s.Photo, (y0 + h - 1 - y) * s.W + x0, w);
            }
            return s;
        }
        static Sheet Corners(string folder) { var b = JsonConvert.DeserializeObject<Bounds>(File.ReadAllText(Path.Combine(folder, "source", "land.json"))); return new Sheet { West = b.west, East = b.east, South = b.south, North = b.north }; }
    }
}
