using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>Reads and writes .glb files (binary glTF 2.0), the format Blender opens and saves.
    /// In Blender a course lies with x to the east, y to the north and z up, in metres, with the middle of the course at zero.
    /// Nothing here touches the scene, so it can run in the background.</summary>
    public static class Glb
    {
        public class Paint { public string Name; public Color Color = Color.white, Glow = Color.black; public float Metal, Rough = 1, Cut, Relief = 1; public byte[] Picture, Bumps; }
        /// <summary>W = what the file says about the wind (Glb.Wind), or null: how far each corner goes with it, how much it flutters, and how light it is in the crown (below 0: not said).</summary>
        public class Piece { public string Name; public Vector3[] V, N, W; public Vector2[] U; public int[] T; public int Paint = -1, Node; }
        /// <summary>An object's place: where it stands, how much it is scaled, and how far it is turned (degrees, clockwise from above).</summary>
        public class Mark { public string Name; public Vector3 At; public float Scale, Turn; public int Node; public bool Mesh; }
        public class Scene { public readonly List<Piece> Pieces = new List<Piece>(), Course = new List<Piece>(), Owned = new List<Piece>(); public readonly List<Mark> Marks = new List<Mark>(); public readonly List<Paint> Paints = new List<Paint>(); public readonly HashSet<string> Names = new HashSet<string>(); public int Triangles => Pieces.Sum(p => p.T.Length / 3); }
        public const string Ours = "HR ";            // everything the app put into the file starts with this. Shapes and marks of the course are read apart from a designer's own models
        /// <summary>The extra data of a mesh that says how each corner moves in the wind. A name of its own, so that colors or second UVs made for something else are never taken for it.</summary>
        public const string Wind = "_WIND";
        const int MostTriangles = 2000000, MostLand = 12000000;
        static bool Starts(string a, string b) => a.StartsWith(b, StringComparison.OrdinalIgnoreCase);

        // ---- Reading ----
        /// <summary>all = everything counts as a model, for a program that shows the whole file.</summary>
        public static Scene Read(byte[] d, bool all = false)
        {
            if (d.Length < 20 || BitConverter.ToUInt32(d, 0) != 0x46546C67) throw new Exception("This is not a .glb file. In Blender choose File, Export, glTF 2.0, and the format glTF Binary (.glb).");
            if (BitConverter.ToUInt32(d, 4) != 2) throw new Exception("This .glb file is an old version. Please save it as glTF 2.0."); JObject j = null; int bin = -1, size = 0;
            for (long at = 12; at + 8 <= d.Length;) { long n = BitConverter.ToUInt32(d, (int)at); uint kind = BitConverter.ToUInt32(d, (int)at + 4); if (at + 8 + n > d.Length) throw new Exception("This .glb file is cut off."); if (kind == 0x4E4F534A) j = JObject.Parse(Encoding.UTF8.GetString(d, (int)at + 8, (int)n)); else if (kind == 0x004E4942 && bin < 0) { bin = (int)at + 8; size = (int)n; } at += 8 + n; }
            if (j == null) throw new Exception("This .glb file has nothing in it."); foreach (string x in j["extensionsRequired"] ?? new JArray()) if (x != "KHR_texture_transform" && x != "KHR_materials_unlit" && !x.StartsWith("KHR_materials_")) throw new Exception(x.Contains("draco") || x.Contains("meshopt") ? "This file is compressed. Please switch Compression off in Blender's export window." : $"This file needs {x}, which the app can't read.");
            var views = j["bufferViews"] as JArray ?? new JArray(); var accs = j["accessors"] as JArray ?? new JArray(); var nodes = j["nodes"] as JArray ?? new JArray(); var meshes = j["meshes"] as JArray ?? new JArray(); var s = new Scene();
            (int at, int n, int step) View(int i) { var v = (JObject)views[i]; int at = (int?)v["byteOffset"] ?? 0, n = (int)v["byteLength"]; if (((int?)v["buffer"] ?? 0) != 0 || bin < 0 || at < 0 || n < 0 || (long)at + n > size) throw new Exception("This .glb file points outside itself."); return (bin + at, n, (int?)v["byteStride"] ?? 0); }
            float[] Floats(int i, int want)
            {
                var a = (JObject)accs[i]; int count = (int)a["count"], type = (int)a["componentType"], has = (string)a["type"] switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, _ => 0 }, w = type == 5126 || type == 5125 ? 4 : type == 5122 || type == 5123 ? 2 : 1; if (has < want || a["sparse"] != null || count < 0 || count > 20000000) throw new Exception("This .glb file has data the app can't read."); var o = new float[count * want]; if (a["bufferView"] == null) return o;
                var (at, n, step) = View((int)a["bufferView"]); if (step == 0) step = w * has; int off = (int?)a["byteOffset"] ?? 0; bool norm = (bool?)a["normalized"] ?? false; if (off < 0 || count > 0 && (long)off + (long)(count - 1) * step + w * has > n) throw new Exception("This .glb file points outside itself.");
                for (int k = 0; k < count; k++) for (int c = 0; c < want; c++) { int p = at + off + k * step + c * w; float v = type switch { 5126 => BitConverter.ToSingle(d, p), 5125 => BitConverter.ToUInt32(d, p), 5123 => norm ? BitConverter.ToUInt16(d, p) / 65535f : BitConverter.ToUInt16(d, p), 5122 => norm ? Mathf.Max(-1, BitConverter.ToInt16(d, p) / 32767f) : BitConverter.ToInt16(d, p), 5121 => norm ? d[p] / 255f : d[p], _ => norm ? Mathf.Max(-1, (sbyte)d[p] / 127f) : (sbyte)d[p] }; if (float.IsNaN(v) || float.IsInfinity(v)) throw new Exception("This .glb file has a broken number in it."); o[k * want + c] = v; } return o;
            }
            int[] Ints(int i) { var a = (JObject)accs[i]; int count = (int)a["count"], type = (int)a["componentType"], w = type == 5125 ? 4 : type == 5123 ? 2 : 1; var (at, n, _) = View((int)a["bufferView"]); int off = (int?)a["byteOffset"] ?? 0; if (count < 0 || off < 0 || (long)off + (long)count * w > n) throw new Exception("This .glb file points outside itself."); var o = new int[count]; for (int k = 0; k < count; k++) { int p = at + off + k * w; o[k] = w == 4 ? BitConverter.ToInt32(d, p) : w == 2 ? BitConverter.ToUInt16(d, p) : d[p]; } return o; }
            byte[] Picture(JToken info) { if (info == null) return null; var tex = (j["textures"] as JArray)?[(int)info["index"]]; if (tex?["source"] == null) return null; var im = (JObject)((JArray)j["images"])[(int)tex["source"]]; string mime = (string)im["mimeType"]; if (im["bufferView"] == null || mime != "image/png" && mime != "image/jpeg") return null; var (at, n, _) = View((int)im["bufferView"]); return d.AsSpan(at, n).ToArray(); }
            foreach (JObject m in j["materials"] as JArray ?? new JArray())
            {
                var q = m["pbrMetallicRoughness"] as JObject ?? new JObject(); Color C(JToken t, Color normal) => t is JArray a && a.Count >= 3 ? new Color((float)a[0], (float)a[1], (float)a[2], a.Count > 3 ? (float)a[3] : 1) : normal; string alpha = (string)m["alphaMode"] ?? "OPAQUE"; var pic = Picture(q["baseColorTexture"]);
                s.Paints.Add(new Paint { Name = (string)m["name"], Color = C(q["baseColorFactor"], Color.white), Glow = m["emissiveTexture"] == null ? C(m["emissiveFactor"], Color.black) : Color.black, Metal = q["metallicRoughnessTexture"] != null ? 0 : (float?)q["metallicFactor"] ?? 1, Rough = (float?)q["roughnessFactor"] ?? 1, Picture = pic, Bumps = Picture(m["normalTexture"]), Relief = Mathf.Clamp((float?)m["normalTexture"]?["scale"] ?? 1, 0, 3), Cut = pic != null && alpha != "OPAQUE" ? (float?)m["alphaCutoff"] ?? .5f : 0 });
            }
            int total = 0, land = 0; void Walk(int i, Matrix4x4 up, int deep, int owner = -1)
            {
                if (deep > 200) throw new Exception("The objects in this file are nested in a loop."); var o = (JObject)nodes[i]; string name = (string)o["name"] ?? ""; s.Names.Add(name); bool ours = Starts(name, Ours); if (!all && ours && Own.Is(name)) owner = i; else if (ours) owner = -1; bool owned = owner >= 0, skip = !all && ours && (Starts(name, Ours + "building") || Starts(name, Ours + "tree") || Starts(name, Ours + "hole") || Starts(name, Ours + "greens")); Matrix4x4 m;
                if (o["matrix"] is JArray x) { m = default; for (int k = 0; k < 16; k++) m[k] = (float)x[k]; } else { Vector3 V3(string key, Vector3 v) => o[key] is JArray a ? new Vector3((float)a[0], (float)a[1], (float)a[2]) : v; var r = o["rotation"] is JArray b ? new Quaternion((float)b[0], (float)b[1], (float)b[2], (float)b[3]) : Quaternion.identity; m = Matrix4x4.TRS(V3("translation", Vector3.zero), r, V3("scale", Vector3.one)); } m = up * m; if (ours || all) { var c0 = m.GetColumn(0); s.Marks.Add(new Mark { Name = name, Node = i, Mesh = o["mesh"] != null, At = new Vector3(m.m03, m.m13, -m.m23), Scale = Mathf.Pow(Mathf.Abs(m.determinant), 1 / 3f), Turn = Mathf.Atan2(c0.z, c0.x) * Mathf.Rad2Deg }); }
                if (o["mesh"] != null && !skip) foreach (JObject p in (JArray)meshes[(int)o["mesh"]]["primitives"])
                {
                    if (((int?)p["mode"] ?? 4) != 4) continue; var at = (JObject)p["attributes"]; if (at["POSITION"] == null) continue; var v = Floats((int)at["POSITION"], 3); int n = v.Length / 3; var pos = new Vector3[n]; for (int k = 0; k < n; k++) { var w = m.MultiplyPoint3x4(new Vector3(v[k * 3], v[k * 3 + 1], v[k * 3 + 2])); pos[k] = new Vector3(w.x, w.y, -w.z); }
                    var t = p["indices"] != null ? Ints((int)p["indices"]) : Enumerable.Range(0, n - n % 3).ToArray(); if (t.Length % 3 != 0 || t.Any(k => k < 0 || k >= n)) throw new Exception("This .glb file has broken faces in it."); if (ours && !owned) { if ((land += t.Length / 3) > MostLand) throw new Exception("The ground in this file has more than 12 million triangles. Please make it simpler, for example with Blender's Decimate."); } else if ((total += t.Length / 3) > MostTriangles) throw new Exception("These models have more than 2 million triangles. Please make them simpler, for example with Blender's Decimate."); if (m.determinant > 0) for (int k = 0; k < t.Length; k += 3) (t[k + 1], t[k + 2]) = (t[k + 2], t[k + 1]);
                    if (ours && !all && !owned) { s.Course.Add(new Piece { Name = name, V = pos, T = t, Node = i }); continue; }
                    Vector3[] nn = null; if (at["NORMAL"] != null && Mathf.Abs(m.determinant) > 1e-12f) { var f = Floats((int)at["NORMAL"], 3); var it = m.inverse.transpose; if (f.Length == v.Length) { nn = new Vector3[n]; for (int k = 0; k < n; k++) { var w = it.MultiplyVector(new Vector3(f[k * 3], f[k * 3 + 1], f[k * 3 + 2])).normalized; nn[k] = new Vector3(w.x, w.y, -w.z); } } }
                    var info = ((j["materials"] as JArray)?.ElementAtOrDefault((int?)p["material"] ?? -1))?["pbrMetallicRoughness"]?["baseColorTexture"]; var shift = info?["extensions"]?["KHR_texture_transform"]; string set = "TEXCOORD_" + ((int?)shift?["texCoord"] ?? (int?)info?["texCoord"] ?? 0); Vector2[] uu = null; if (at[set] != null) { var f = Floats((int)at[set], 2); if (f.Length == n * 2) { Vector2 sc = shift?["scale"] is JArray a ? new Vector2((float)a[0], (float)a[1]) : Vector2.one, of = shift?["offset"] is JArray b ? new Vector2((float)b[0], (float)b[1]) : Vector2.zero; float r = (float?)shift?["rotation"] ?? 0, cs = Mathf.Cos(r), sn = Mathf.Sin(r); uu = new Vector2[n]; for (int k = 0; k < n; k++) { float a1 = f[k * 2] * sc.x, b1 = f[k * 2 + 1] * sc.y; uu[k] = new Vector2(cs * a1 + sn * b1 + of.x, 1 - (-sn * a1 + cs * b1 + of.y)); } } }
                    Vector3[] ww = null; if (at[Wind] != null) { string kind = (string)accs[(int)at[Wind]]["type"]; int wide = kind == "VEC2" ? 2 : kind == "VEC3" || kind == "VEC4" ? 3 : 0; if (wide > 0) { var f = Floats((int)at[Wind], wide); if (f.Length == n * wide) { ww = new Vector3[n]; for (int k = 0; k < n; k++) ww[k] = new Vector3(Mathf.Clamp01(f[k * wide]), Mathf.Clamp01(f[k * wide + 1]), wide > 2 ? Mathf.Clamp01(f[k * wide + 2]) : -1); } } }
                    (owned ? s.Owned : s.Pieces).Add(new Piece { Name = name, V = pos, N = nn, W = ww, U = uu, T = t, Node = owned ? owner : i, Paint = (int?)p["material"] ?? -1 });
                }
                foreach (int c in o["children"] ?? new JArray()) Walk(c, m, deep + 1, owner);
            }
            var scenes = j["scenes"] as JArray; var roots = scenes != null && scenes.Count > 0 ? ((JArray)scenes[(int?)j["scene"] ?? 0]["nodes"])?.Select(q => (int)q) ?? new int[0] : Enumerable.Range(0, nodes.Count).Except(nodes.SelectMany(q => q["children"]?.Select(c => (int)c) ?? new int[0])); foreach (int r in roots.ToList()) Walk(r, Matrix4x4.identity, 0); return s;
        }

        // ---- Writing ----
        public class Writer
        {
            readonly MemoryStream bin = new MemoryStream(); readonly JArray views = new JArray(), accs = new JArray(), meshes = new JArray(), nodes = new JArray(), mats = new JArray(), images = new JArray(), textures = new JArray(), kids = new JArray(); bool bumps = true;
            int View(byte[] b, int target) { while (bin.Length % 4 != 0) bin.WriteByte(0); var v = new JObject { ["buffer"] = 0, ["byteOffset"] = bin.Length, ["byteLength"] = b.Length }; if (target > 0) v["target"] = target; views.Add(v); bin.Write(b, 0, b.Length); return views.Count - 1; }
            int Acc(float[] f, int wide, bool range) { var b = new byte[f.Length * 4]; Buffer.BlockCopy(f, 0, b, 0, b.Length); var a = new JObject { ["bufferView"] = View(b, 34962), ["componentType"] = 5126, ["count"] = f.Length / wide, ["type"] = "VEC" + wide }; if (range) { var lo = new float[wide]; var hi = new float[wide]; for (int c = 0; c < wide; c++) { lo[c] = float.MaxValue; hi[c] = float.MinValue; } for (int i = 0; i < f.Length; i++) { lo[i % wide] = Mathf.Min(lo[i % wide], f[i]); hi[i % wide] = Mathf.Max(hi[i % wide], f[i]); } a["min"] = new JArray(lo); a["max"] = new JArray(hi); } accs.Add(a); return accs.Count - 1; }
            public int Paint(string name, Color c, byte[] jpg = null)
            {
                var q = new JObject { ["baseColorFactor"] = new JArray(c.r, c.g, c.b, 1), ["metallicFactor"] = 0, ["roughnessFactor"] = 1 }; if (jpg != null) { images.Add(new JObject { ["name"] = name, ["mimeType"] = "image/jpeg", ["bufferView"] = View(jpg, 0) }); textures.Add(new JObject { ["source"] = images.Count - 1, ["sampler"] = 0 }); q["baseColorTexture"] = new JObject { ["index"] = textures.Count - 1 }; }
                mats.Add(new JObject { ["name"] = name, ["pbrMetallicRoughness"] = q, ["doubleSided"] = true }); return mats.Count - 1;
            }
            public int Paint(Paint p)
            {
                int i = Paint(p.Name ?? "Model", p.Color, p.Picture); var m = (JObject)mats[i]; var q = m["pbrMetallicRoughness"]; q["baseColorFactor"] = new JArray(p.Color.r, p.Color.g, p.Color.b, p.Color.a); q["metallicFactor"] = p.Metal; q["roughnessFactor"] = p.Rough; if (p.Glow != Color.black) m["emissiveFactor"] = new JArray(p.Glow.r, p.Glow.g, p.Glow.b);
                if (p.Cut > 0) { m["alphaMode"] = "MASK"; m["alphaCutoff"] = p.Cut; } if (p.Picture != null && p.Picture.Length > 1 && p.Picture[0] == 0x89) images[images.Count - 1]["mimeType"] = "image/png";
                if (p.Bumps != null && bumps) { images.Add(new JObject { ["name"] = (p.Name ?? "Model") + " bumps", ["mimeType"] = p.Bumps.Length > 1 && p.Bumps[0] == 0x89 ? "image/png" : "image/jpeg", ["bufferView"] = View(p.Bumps, 0) }); textures.Add(new JObject { ["source"] = images.Count - 1, ["sampler"] = 0 }); m["normalTexture"] = new JObject { ["index"] = textures.Count - 1, ["scale"] = p.Relief }; } return i;
            }
            /// <summary>Only a designer's own models, without the ground and pictures the app put in the file.</summary>
            /// bumps = false leaves normal maps out, for models that are drawn without them.
            public static byte[] Keep(Scene s, bool bumps = true) { var w = new Writer { bumps = bumps }; w.Add(s); return w.Done("Models"); }
            public void Add(Scene s) { var w = this; var at = new Dictionary<int, int>(); foreach (var p in s.Pieces) { int k = -1; if (p.Paint >= 0 && p.Paint < s.Paints.Count && !at.TryGetValue(p.Paint, out k)) at[p.Paint] = k = w.Paint(s.Paints[p.Paint]); w.Mesh(p.Name, p.V, p.T, k, p.U, false, p.N, default, true, p.W); } }
            /// <summary>v in the app's directions (x east, y up, z north), turned clockwise like Unity's; lines = pairs instead of triangles.</summary>
            public int Mesh(string name, Vector3[] v, int[] t, int paint, Vector2[] uv = null, bool lines = false, Vector3[] normals = null, Vector3 at0 = default, bool place = true, Vector3[] wind = null)
            {
                var f = new float[v.Length * 3]; for (int i = 0; i < v.Length; i++) { f[i * 3] = v[i].x - at0.x; f[i * 3 + 1] = v[i].y - at0.y; f[i * 3 + 2] = at0.z - v[i].z; } if (!lines) { t = (int[])t.Clone(); for (int i = 0; i < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]); } var at = new JObject { ["POSITION"] = Acc(f, 3, true) };
                if (uv != null) { var u = new float[uv.Length * 2]; for (int i = 0; i < uv.Length; i++) { u[i * 2] = uv[i].x; u[i * 2 + 1] = 1 - uv[i].y; } at["TEXCOORD_0"] = Acc(u, 2, false); } if (normals != null) { var g = new float[v.Length * 3]; for (int i = 0; i < v.Length; i++) { g[i * 3] = normals[i].x; g[i * 3 + 1] = normals[i].y; g[i * 3 + 2] = -normals[i].z; } at["NORMAL"] = Acc(g, 3, false); } if (wind != null) { bool light = wind.All(q => q.z >= 0); int wide = light ? 3 : 2; var g = new float[v.Length * wide]; for (int i = 0; i < v.Length; i++) for (int c = 0; c < wide; c++) g[i * wide + c] = wind[i][c]; at[Wind] = Acc(g, wide, false); } var b = new byte[t.Length * 4]; Buffer.BlockCopy(t, 0, b, 0, b.Length); accs.Add(new JObject { ["bufferView"] = View(b, 34963), ["componentType"] = 5125, ["count"] = t.Length, ["type"] = "SCALAR" });
                meshes.Add(new JObject { ["name"] = name, ["primitives"] = new JArray(new JObject { ["attributes"] = at, ["indices"] = accs.Count - 1, ["mode"] = lines ? 1 : 4 }) }); if (paint >= 0) meshes[meshes.Count - 1]["primitives"][0]["material"] = paint; if (place) Copy(name, meshes.Count - 1, at0); return meshes.Count - 1;
            }
            /// <summary>Stands a mesh somewhere, under a name of its own.</summary>
            public void Copy(string name, int mesh, Vector3 p, float turn = 0, float scale = 1) { var o = new JObject { ["name"] = name, ["mesh"] = mesh }; if (p != Vector3.zero) o["translation"] = new JArray(p.x, p.y, -p.z); if (turn != 0) { float a = -turn * Mathf.Deg2Rad / 2; o["rotation"] = new JArray(0, Mathf.Sin(a), 0, Mathf.Cos(a)); } if (scale != 1) o["scale"] = new JArray(scale, scale, scale); nodes.Add(o); kids.Add(nodes.Count - 1); }
            /// <summary>Takes a model into the file without standing it anywhere yet: the name and mesh of each of its parts.</summary>
            public (string name, int mesh)[] Shape(Scene s, float size) { var at = new Dictionary<int, int>(); return s.Pieces.Where(p => p.T.Length > 0).Select(p => { int k = -1; if (p.Paint >= 0 && p.Paint < s.Paints.Count && !at.TryGetValue(p.Paint, out k)) at[p.Paint] = k = Paint(s.Paints[p.Paint]); return (p.Name, Mesh(p.Name, size == 1 ? p.V : p.V.Select(v => v * size).ToArray(), p.T, k, p.U, false, p.N, default, false, p.W)); }).ToArray(); }
            /// <summary>Stands such a model somewhere as one object.</summary>
            public void Group(string name, (string name, int mesh)[] parts, Vector3 p, float turn, float scale) { if (parts.Length == 1) { Copy(name, parts[0].mesh, p, turn, scale); return; } var c = new JArray(); foreach (var q in parts) { nodes.Add(new JObject { ["name"] = q.name, ["mesh"] = q.mesh }); c.Add(nodes.Count - 1); } Copy(name, -1, p, turn, scale); var o = (JObject)nodes[nodes.Count - 1]; o.Remove("mesh"); o["children"] = c; }
            public void Mark(string name, Vector3 p) { nodes.Add(new JObject { ["name"] = name, ["translation"] = new JArray(p.x, p.y, -p.z) }); kids.Add(nodes.Count - 1); }
            public byte[] Done(string root)
            {
                nodes.Add(new JObject { ["name"] = root, ["children"] = kids }); while (bin.Length % 4 != 0) bin.WriteByte(0); var j = new JObject { ["asset"] = new JObject { ["version"] = "2.0", ["generator"] = "Home Range" }, ["scene"] = 0, ["scenes"] = new JArray(new JObject { ["nodes"] = new JArray(nodes.Count - 1) }), ["nodes"] = nodes, ["meshes"] = meshes, ["materials"] = mats, ["accessors"] = accs, ["bufferViews"] = views, ["buffers"] = new JArray(new JObject { ["byteLength"] = bin.Length }) };
                if (images.Count > 0) { j["images"] = images; j["textures"] = textures; j["samplers"] = new JArray(new JObject { ["magFilter"] = 9729, ["minFilter"] = 9987, ["wrapS"] = 10497, ["wrapT"] = 10497 }); } var text = Encoding.UTF8.GetBytes(j.ToString(Newtonsoft.Json.Formatting.None)); int pad = (4 - text.Length % 4) % 4; var o = new MemoryStream(); var w = new BinaryWriter(o);
                w.Write(0x46546C67u); w.Write(2u); w.Write((uint)(12 + 8 + text.Length + pad + 8 + bin.Length)); w.Write((uint)(text.Length + pad)); w.Write(0x4E4F534Au); w.Write(text); for (int i = 0; i < pad; i++) w.Write((byte)32); w.Write((uint)bin.Length); w.Write(0x004E4942u); w.Write(bin.ToArray()); return o.ToArray();
            }
        }
    }
}
