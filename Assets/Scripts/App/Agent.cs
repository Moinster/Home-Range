using System;
using System.Collections;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>A door for an AI agent on this PC: a small MCP server (Model Context Protocol, plain JSON over HTTP). It only listens on this PC itself,
    /// turns web pages away, and needs the key in its address. Off until it is turned on in the menu. What an agent can do is in AgentTools.
    /// Speaks the version without a handshake (2026-07-28) and the older ones that start with "initialize".</summary>
    public class Agent : MonoBehaviour
    {
        public const int DefaultPort = 3031; const string New = "2026-07-28"; static readonly string[] Old = { "2025-11-25", "2025-06-18", "2025-03-26" };
        public static Agent Now { get; private set; } public static bool Busy => Now != null && Now.tools.Working;
        public RangeApp App { get; private set; } AgentTools tools; TcpListener listener; int port; string key; readonly ConcurrentQueue<Action> todo = new ConcurrentQueue<Action>(); volatile bool seen;
        public string Error { get; private set; } public bool On => listener != null; public bool Seen => seen;
        public string Url => $"http://127.0.0.1:{port}/mcp/{key}"; public string Command => "claude mcp add --transport http --scope user home-range " + Url;
        /// <summary>For Claude Code without a terminal: the contents of a file called .mcp.json in the folder it works in.</summary>
        public string Setup => new JObject { ["mcpServers"] = new JObject { ["home-range"] = new JObject { ["type"] = "http", ["url"] = Url } } }.ToString();

        /// <summary>Lives on when a course is opened, so a build that is under way is not lost.</summary>
        public static void Begin(RangeApp app)
        {
            if (Now == null) { Now = new GameObject("Agent").AddComponent<Agent>(); DontDestroyOnLoad(Now.gameObject); Now.App = app; Now.Init(); } else Now.App = app;
        }
        void Init()
        {
            tools = new AgentTools(this); var o = App.Options; if (string.IsNullOrEmpty(o.agentKey)) { var r = new byte[12]; using (var g = System.Security.Cryptography.RandomNumberGenerator.Create()) g.GetBytes(r); o.agentKey = string.Concat(r.Select(b => b.ToString("x2"))); o.Save(); }
            key = RangeApp.Arg("-agentkey") ?? o.agentKey; if (int.TryParse(RangeApp.Arg("-agent"), out int p)) { port = p; Listen(); } else { port = int.TryParse(RangeApp.Arg("-agentport"), out int q) ? q : DefaultPort; if (o.agent && RangeApp.Arg("-capture") == null) Listen(); }
        }
        public void Set(bool on) { App.Options.agent = on; App.Options.Save(); if (on) Listen(); else Close(); }
        void Listen()
        {
            if (listener != null) return; Error = null; try { var l = new TcpListener(IPAddress.Loopback, port) { ExclusiveAddressUse = true }; l.Start(); listener = l; _ = Task.Run(() => Accept(l)); Debug.Log("[agent] listening on port " + port); } catch (SocketException e) { Error = $"Port {port} is in use by another program."; Debug.LogWarning("[agent] " + e.Message); }
        }
        void Close() { try { listener?.Stop(); } catch (SocketException) { } listener = null; }
        void OnDestroy() { Close(); if (Now == this) Now = null; }
        void Update() { while (todo.TryDequeue(out var a)) a(); }

        /// <summary>Does something on the game's own thread and brings back the answer.</summary>
        public Task<T> Main<T>(Func<T> f) { var t = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously); todo.Enqueue(() => { try { t.SetResult(f()); } catch (Exception e) { t.SetException(e); } }); return t.Task; }
        public Task Main(IEnumerator e) { var t = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously); todo.Enqueue(() => StartCoroutine(Watch(e, t))); return t.Task; }
        static IEnumerator Watch(IEnumerator e, TaskCompletionSource<bool> t) { while (true) { object o; try { if (!e.MoveNext()) break; o = e.Current; } catch (Exception x) { t.SetException(x); yield break; } yield return o; } t.SetResult(true); }

        // ---- HTTP (not on the game's own thread) ----
        async Task Accept(TcpListener l) { while (true) { TcpClient c; try { c = await l.AcceptTcpClientAsync(); } catch (Exception) { return; } _ = Task.Run(() => Serve(c)); } }
        async Task Serve(TcpClient c) { try { using (c) using (var s = c.GetStream()) await Answer(s); } catch (Exception e) when (e is IOException || e is SocketException || e is ObjectDisposedException) { } catch (Exception e) { Debug.LogWarning("[agent] " + e); } }
        static async Task<int> Read(NetworkStream s, byte[] b, int at) { var r = s.ReadAsync(b, at, b.Length - at); return await Task.WhenAny(r, Task.Delay(10000)) == r ? await r : 0; }
        async Task Answer(NetworkStream s)
        {
            var buf = new byte[16384]; int n = 0, head = -1; while (head < 0 && n < buf.Length) { int r = await Read(s, buf, n); if (r <= 0) return; n += r; head = Encoding.ASCII.GetString(buf, 0, n).IndexOf("\r\n\r\n", StringComparison.Ordinal); } if (head < 0) { await Send(s, 431, null); return; }
            var lines = Encoding.ASCII.GetString(buf, 0, head).Split(new[] { "\r\n" }, StringSplitOptions.None); var first = lines[0].Split(' '); if (first.Length < 2) return; string H(string name) { foreach (var l in lines.Skip(1)) if (l.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase)) return l.Substring(name.Length + 1).Trim(); return null; }
            // A web page that found the port must not get in: browsers send Origin, and a disguised address shows in Host
            string host = H("Host") ?? ""; if (H("Origin") != null || host != "127.0.0.1:" + port && host != "localhost:" + port) { await Send(s, 403, null); return; }
            if (first[1] != "/mcp/" + key) { await Send(s, 404, null); return; } if (first[0] != "POST") { await Send(s, 405, null); return; }
            if (!int.TryParse(H("Content-Length"), out int want) || want <= 0) { await Send(s, 411, null); return; } if (want > 2000000) { await Send(s, 413, null); return; }
            if (H("Expect") != null) { var go = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n"); await s.WriteAsync(go, 0, go.Length); } var body = new byte[want]; int have = Math.Min(want, n - head - 4); Buffer.BlockCopy(buf, head + 4, body, 0, have); while (have < want) { int r = await Read(s, body, have); if (r <= 0) return; have += r; }
            seen = true; JObject q; try { q = JObject.Parse(Encoding.UTF8.GetString(body)); } catch (JsonException) { await Send(s, 400, Bad(null, -32700, "That is not one JSON object.")); return; }
            var id = q["id"]; string method = q["method"]?.Type == JTokenType.String ? (string)q["method"] : null; if (id == null || id.Type == JTokenType.Null) { await Send(s, method != null ? 202 : 400, null); return; } if (method == null) { await Send(s, 400, Bad(id, -32600, "The request has no method.")); return; }
            var p = q["params"] as JObject ?? new JObject(); string meta = (string)(p["_meta"] as JObject)?["io.modelcontextprotocol/protocolVersion"], said = H("MCP-Protocol-Version"); bool modern = meta != null || said == New;
            if (method != "initialize")
            {
                string v = meta ?? said; if (v != null && v != New && !Old.Contains(v)) { var e = Bad(id, -32022, "Unsupported protocol version"); e["error"]["data"] = new JObject { ["supported"] = new JArray(new[] { New }.Concat(Old)), ["requested"] = v }; await Send(s, 400, e); return; }
                if (modern && (meta != said || H("Mcp-Method") != method || method == "tools/call" && Plain(H("Mcp-Name")) != (string)p["name"])) { await Send(s, 400, Bad(id, -32020, "The headers do not match the request.")); return; }
            }
            JObject result; if (method == "initialize") { string v = (string)p["protocolVersion"]; result = new JObject { ["protocolVersion"] = Old.Contains(v) ? v : Old[0], ["capabilities"] = new JObject { ["tools"] = new JObject() }, ["serverInfo"] = Me(), ["instructions"] = AgentTools.Guide }; }
            else if (method == "server/discover") result = new JObject { ["supportedVersions"] = new JArray(new[] { New }.Concat(Old)), ["capabilities"] = new JObject { ["tools"] = new JObject() }, ["instructions"] = AgentTools.Guide, ["ttlMs"] = 3600000, ["cacheScope"] = "private", ["_meta"] = new JObject { ["io.modelcontextprotocol/serverInfo"] = Me() } };
            else if (method == "ping") result = new JObject();
            else if (method == "tools/list") { result = new JObject { ["tools"] = AgentTools.List() }; if (modern) { result["ttlMs"] = 3600000; result["cacheScope"] = "private"; } }
            else if (method == "tools/call")
            {
                string name = (string)p["name"]; if (!AgentTools.Has(name)) { await Send(s, modern ? 400 : 200, Bad(id, -32602, "There is no tool called " + name + ".")); return; }
                System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture; result = await tools.Call(name, p["arguments"] as JObject ?? new JObject());
            }
            else { await Send(s, modern ? 404 : 200, Bad(id, -32601, "Unknown method " + method)); return; }
            if (modern) result["resultType"] = "complete"; await Send(s, 200, new JObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = result });
        }
        static string Plain(string h) { if (h == null || !h.StartsWith("=?base64?") || !h.EndsWith("?=")) return h; try { return Encoding.UTF8.GetString(Convert.FromBase64String(h.Substring(9, h.Length - 11))); } catch (FormatException) { return null; } }
        static JObject Me() => new JObject { ["name"] = "home-range", ["title"] = "Home Range course builder", ["version"] = "1.0" };
        static JObject Bad(JToken id, int code, string why) { var j = new JObject { ["jsonrpc"] = "2.0", ["error"] = new JObject { ["code"] = code, ["message"] = why } }; if (id != null) j["id"] = id; return j; }
        static async Task Send(NetworkStream s, int code, JObject body)
        {
            var b = body == null ? new byte[0] : Encoding.UTF8.GetBytes(body.ToString(Formatting.None)); var h = Encoding.ASCII.GetBytes($"HTTP/1.1 {code} {(code == 200 ? "OK" : code == 202 ? "Accepted" : "Error")}\r\n{(b.Length > 0 ? "Content-Type: application/json\r\n" : "")}{(code == 405 ? "Allow: POST\r\n" : "")}Content-Length: {b.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n"); await s.WriteAsync(h, 0, h.Length); await s.WriteAsync(b, 0, b.Length); await s.FlushAsync();
        }
    }
}
