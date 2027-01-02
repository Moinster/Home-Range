using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using UnityEngine;

namespace HomeRange.Making
{
    /// <summary>Turns latitude and longitude into metres around a middle point. Good to a few centimetres over the size of a golf course.</summary>
    public class Spot
    {
        public readonly double Lat, Lon; readonly double m, n, bend;
        public Spot(double lat, double lon) { Lat = lat; Lon = lon; double s = Math.Sin(lat * Math.PI / 180), w = 1 - .00669438 * s * s; n = 6378137 / Math.Sqrt(w) * Math.PI / 180; m = 6378137 * (1 - .00669438) / Math.Pow(w, 1.5) * Math.PI / 180; bend = Math.Tan(lat * Math.PI / 180) / (2 * 6378137); }
        public Vector2 To(double lat, double lon) { double x = (lon - Lon) * n * Math.Cos(lat * Math.PI / 180); return new Vector2((float)x, (float)((lat - Lat) * m + x * x * bend)); }
        public (double lat, double lon) From(float x, float z) { double lat = Lat + (z - (double)x * x * bend) / m; return (lat, Lon + x / (n * Math.Cos(lat * Math.PI / 180))); }
    }

    /// <summary>A picture or height grid with its corners in degrees. Row 0 is the north edge.</summary>
    public class Sheet { public int W, H; public double West, South, East, North; public float[] Height; public Color32[] Photo; public (float u, float v) Cell(double lat, double lon) => ((float)((lon - West) / (East - West) * W - .5), (float)((North - lat) / (North - South) * H - .5)); }

    /// <summary>Everything the map says about one golf course, in OpenStreetMap's own words.</summary>
    public class MapData
    {
        public class Area { public List<(double lat, double lon)[]> Rings = new List<(double, double)[]>(); public Dictionary<string, string> Tags; public string Id; public string Tag(string k) => Tags.TryGetValue(k, out var v) ? v : null; }
        public List<Area> Areas = new List<Area>(), Lines = new List<Area>(); public List<(double lat, double lon)> Pins = new List<(double, double)>();

        public static MapData Read(string xml)
        {
            var node = new Dictionary<string, (double, double)>(); var ways = new Dictionary<string, (List<string> refs, Dictionary<string, string> tags)>(); var rels = new List<(string id, List<(string way, string role)> parts, Dictionary<string, string> tags)>(); var d = new MapData();
            // The file comes from the internet: no outside references are followed
            using (var r = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
            {
                string kind = null, id = null; (double, double) at = default; var refs = new List<string>(); var parts = new List<(string, string)>(); var tags = new Dictionary<string, string>();
                void Done() { if (kind == "node") { node[id] = at; if (tags.TryGetValue("golf", out var g) && g == "pin") d.Pins.Add(at); } else if (kind == "way") { if (tags.Count > 0 || !ways.ContainsKey(id)) ways[id] = (refs, tags); } else if (kind == "relation") rels.Add((id, parts, tags)); kind = null; }
                while (r.Read())
                {
                    if (r.NodeType == XmlNodeType.EndElement && r.Name == kind) { Done(); continue; } if (r.NodeType != XmlNodeType.Element) continue;
                    switch (r.Name)
                    {
                        case "node": case "way": case "relation": kind = r.Name; id = r.GetAttribute("id"); refs = new List<string>(); parts = new List<(string, string)>(); tags = new Dictionary<string, string>(); if (kind == "node") at = (double.Parse(r.GetAttribute("lat")), double.Parse(r.GetAttribute("lon"))); if (r.IsEmptyElement) Done(); break;
                        case "nd": refs.Add(r.GetAttribute("ref")); break;
                        case "member": if (r.GetAttribute("type") == "way") parts.Add((r.GetAttribute("ref"), r.GetAttribute("role"))); break;
                        case "tag": if (kind != null) tags[r.GetAttribute("k")] = r.GetAttribute("v"); break;
                        case "remark": throw new Exception("The map server stopped early: " + r.ReadElementContentAsString());
                    }
                }
            }
            (double, double)[] Points(IEnumerable<string> q) => q.Where(node.ContainsKey).Select(i => node[i]).ToArray();
            foreach (var w in ways) { if (w.Value.tags.Count == 0 || w.Value.refs.Count < 2) continue; var p = Points(w.Value.refs); if (p.Length < 2) continue; var a = new Area { Tags = w.Value.tags, Id = "way/" + w.Key }; a.Rings.Add(p); (w.Value.refs[0] == w.Value.refs[w.Value.refs.Count - 1] && a.Tag("golf") != "cartpath" && a.Tag("golf") != "hole" ? d.Areas : d.Lines).Add(a); }
            foreach (var (id, parts, tags) in rels)
            {
                var left = parts.Where(p => ways.ContainsKey(p.way)).Select(p => new List<string>(ways[p.way].refs)).ToList(); var a = new Area { Tags = tags, Id = "relation/" + id };
                while (left.Count > 0)
                {
                    var c = left[0]; left.RemoveAt(0); bool more = true;
                    while (c[0] != c[c.Count - 1] && more) { more = false; for (int i = 0; i < left.Count; i++) { string end = c[c.Count - 1]; if (left[i][0] == end) c.AddRange(left[i].Skip(1)); else if (left[i][left[i].Count - 1] == end) c.AddRange(Enumerable.Reverse(left[i]).Skip(1)); else continue; left.RemoveAt(i); more = true; break; } }
                    var p2 = Points(c); if (c[0] == c[c.Count - 1] && p2.Length > 3) a.Rings.Add(p2);
                }
                if (a.Rings.Count > 0) d.Areas.Add(a);
            }
            return d;
        }
    }

    /// <summary>Reads the plain kinds of TIFF that height services send: one channel of 32-bit numbers, unpacked or deflated.</summary>
    public static class HeightTiff
    {
        public static float[] Read(byte[] b, out int w, out int h)
        {
            if (b.Length < 8 || b[0] != b[1] || b[0] != 'I' && b[0] != 'M') throw new Exception("The height file is not a TIFF."); bool big = b[0] == 'M';
            ushort S(long o) => big ? (ushort)(b[o] << 8 | b[o + 1]) : (ushort)(b[o] | b[o + 1] << 8); uint L(long o) => big ? (uint)(b[o] << 24 | b[o + 1] << 16 | b[o + 2] << 8 | b[o + 3]) : (uint)(b[o] | b[o + 1] << 8 | b[o + 2] << 16 | b[o + 3] << 24);
            var tag = new Dictionary<int, uint[]>(); uint at = L(4); int count = S(at);
            for (int i = 0; i < count; i++) { long e = at + 2 + i * 12; int type = S(e + 2); uint c = L(e + 4); int size = type == 3 ? 2 : type == 4 ? 4 : 0; if (size == 0 || c > 1 << 22) continue; long p = c * size <= 4 ? e + 8 : L(e + 8); var v = new uint[c]; for (int k = 0; k < c; k++) v[k] = size == 2 ? S(p + k * 2) : L(p + k * 4); tag[S(e)] = v; }
            uint One(int k, uint or) => tag.TryGetValue(k, out var v) ? v[0] : or; w = (int)One(256, 0); h = (int)One(257, 0); uint pack = One(259, 1), guess = One(317, 1); if (w < 2 || h < 2 || (long)w * h > 1 << 26 || One(258, 0) != 32 || One(339, 1) != 3 || One(277, 1) != 1 || guess == 2) throw new Exception("The height file is in a form this app can't read."); if (pack != 1 && pack != 8 && pack != 32946 && pack != 5) throw new Exception("The height file is packed in a way this app can't read.");
            bool tiles = tag.ContainsKey(322); int tw = tiles ? (int)One(322, 0) : w, th = tiles ? (int)One(323, 0) : (int)Math.Min(One(278, (uint)h), (uint)h); var off = tag[tiles ? 324 : 273]; var len = tag[tiles ? 325 : 279]; int across = (w + tw - 1) / tw; var a = new float[w * h]; var four = new byte[4];
            for (int t = 0; t < off.Length; t++)
            {
                byte[] d; int start = 0; if (pack == 1) { d = b; start = (int)off[t]; } else if (pack == 5) d = Lzw(b, (int)off[t], (int)len[t], tw * th * 4); else using (var z = new DeflateStream(new MemoryStream(b, (int)off[t] + 2, (int)len[t] - 2), CompressionMode.Decompress)) using (var m = new MemoryStream()) { z.CopyTo(m); d = m.ToArray(); }
                int x0 = t % across * tw, y0 = t / across * th; var line = new byte[tw * 4];
                for (int y = 0; y < th && y0 + y < h; y++)
                {
                    int o = start + y * tw * 4; if (o + tw * 4 > d.Length) break;
                    if (guess == 3) { Buffer.BlockCopy(d, o, line, 0, line.Length); for (int i = 1; i < line.Length; i++) line[i] += line[i - 1]; for (int x = 0; x < tw && x0 + x < w; x++) { four[3] = line[x]; four[2] = line[tw + x]; four[1] = line[2 * tw + x]; four[0] = line[3 * tw + x]; a[(y0 + y) * w + x0 + x] = BitConverter.ToSingle(four, 0); } }
                    else for (int x = 0; x < tw && x0 + x < w; x++) { for (int i = 0; i < 4; i++) four[i] = d[o + x * 4 + (big ? 3 - i : i)]; a[(y0 + y) * w + x0 + x] = BitConverter.ToSingle(four, 0); }
                }
            }
            return a;
        }
        /// <summary>One block of a big height file, little end first, unpacked.</summary>
        public static float[] Block(byte[] b, int at, int len, int pack, int guess, int tw, int th)
        {
            byte[] d; int size = tw * th * 4; if (pack == 1) { d = new byte[size]; Array.Copy(b, at, d, 0, Math.Min(len, size)); } else if (pack == 5) d = Lzw(b, at, len, size); else if (pack == 8 || pack == 32946) using (var z = new DeflateStream(new MemoryStream(b, at + 2, len - 2), CompressionMode.Decompress)) using (var m = new MemoryStream()) { z.CopyTo(m); d = m.ToArray(); if (d.Length < size) Array.Resize(ref d, size); } else throw new Exception("The height file is packed in a way this app can't read.");
            var a = new float[tw * th]; if (guess == 1) { Buffer.BlockCopy(d, 0, a, 0, size); return a; } if (guess != 3) throw new Exception("The height file is in a form this app can't read."); var four = new byte[4]; for (int y = 0; y < th; y++) { int o = y * tw * 4; for (int i = 1; i < tw * 4; i++) d[o + i] += d[o + i - 1]; for (int x = 0; x < tw; x++) { four[3] = d[o + x]; four[2] = d[o + tw + x]; four[1] = d[o + 2 * tw + x]; four[0] = d[o + 3 * tw + x]; a[y * tw + x] = BitConverter.ToSingle(four, 0); } } return a;
        }
        /// <summary>Writes heights as a plain TIFF that Read understands.</summary>
        public static void Write(string file, float[] a, int w, int h)
        {
            using var f = new BinaryWriter(File.Create(file)); f.Write((ushort)0x4949); f.Write((ushort)42); f.Write(8u); var t = new (ushort id, ushort type, uint v)[] { (256, 4, (uint)w), (257, 4, (uint)h), (258, 3, 32), (259, 3, 1), (262, 3, 1), (273, 4, 138), (277, 3, 1), (278, 4, (uint)h), (279, 4, (uint)(w * h * 4)), (339, 3, 3) }; f.Write((ushort)t.Length); foreach (var (id, type, v) in t) { f.Write(id); f.Write(type); f.Write(1u); f.Write(v); } f.Write(0u); f.Write((ushort)0); f.Write((ushort)0);
            var b = new byte[w * h * 4]; Buffer.BlockCopy(a, 0, b, 0, b.Length); f.Write(b);
        }
        static byte[] Lzw(byte[] b, int at, int len, int size)
        {
            var o = new byte[size]; int n = 0, bits = 9, next = 258, old = -1; uint hold = 0; int have = 0; var from = new int[4097]; var long_ = new int[4097]; int end = at + len;
            while (n < size)
            {
                while (have < bits) { if (at >= end) return o; hold = hold << 8 | b[at++]; have += 8; } int code = (int)(hold >> (have - bits)) & (1 << bits) - 1; have -= bits; if (code == 257) break; if (code == 256) { bits = 9; next = 258; old = -1; continue; }
                int start = n, l; if (code < 256) { o[n++] = (byte)code; l = 1; } else { if (code > next || old < 0) throw new Exception("The height file is damaged."); int f = from[code == next ? 4096 : code]; l = long_[code == next ? 4096 : code]; for (int i = 0; i < l && n < size; i++) o[n++] = o[f + i]; }
                if (old >= 0 && next < 4096) { from[next] = old; long_[next] = start - old + 1; next++; } old = start; from[4096] = start; long_[4096] = l + 1; if (next >= (1 << bits) - 1 && bits < 12) bits++;
            }
            return o;
        }
    }
}
