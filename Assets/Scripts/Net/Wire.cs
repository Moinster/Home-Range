using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HomeRange.Net
{
    /// <summary>What both ends agree on. Raise Version when an older game would misread a message.</summary>
    public static class Wire
    {
        public const int Version = 2, DefaultPort = 9210, FindPort = 9211;
        public const int Small = 64 * 1024, FromPlayer = 512 * 1024, FromHost = 16 * 1024 * 1024;

        /// <summary>A message is its length in four bytes, then JSON in UTF-8.</summary>
        public static byte[] Pack(JObject o)
        {
            var t = Encoding.UTF8.GetBytes(o.ToString(Formatting.None)); var b = new byte[t.Length + 4]; b[0] = (byte)(t.Length >> 24); b[1] = (byte)(t.Length >> 16); b[2] = (byte)(t.Length >> 8); b[3] = (byte)t.Length; Buffer.BlockCopy(t, 0, b, 4, t.Length); return b;
        }
        public static async Task Fill(Stream s, byte[] b, int n) { int at = 0; while (at < n) { int r = await s.ReadAsync(b, at, n - at).ConfigureAwait(false); if (r <= 0) throw new EndOfStreamException(); at += r; } }
        /// <summary>The next message. Anything too long or not JSON ends the connection.</summary>
        public static async Task<JObject> Read(Stream s, int most)
        {
            var h = new byte[4]; await Fill(s, h, 4).ConfigureAwait(false); int n = h[0] << 24 | h[1] << 16 | h[2] << 8 | h[3]; if (n < 2 || n > most) throw new InvalidDataException("a message of " + n + " bytes");
            var b = new byte[n]; await Fill(s, b, n).ConfigureAwait(false); using (var r = new JsonTextReader(new StringReader(Encoding.UTF8.GetString(b))) { MaxDepth = 24, DateParseHandling = DateParseHandling.None }) return JObject.Load(r);
        }
        public static async Task Write(Stream s, JObject o) { var b = Pack(o); await s.WriteAsync(b, 0, b.Length).ConfigureAwait(false); }
        /// <summary>The same work with an end to it. When time is up the connection is closed, which stops the reading too.</summary>
        public static async Task<T> Within<T>(Task<T> work, int ms, TcpClient c) { if (await Task.WhenAny(work, Task.Delay(ms)).ConfigureAwait(false) != work) { c.Close(); _ = work.ContinueWith(t => t.Exception); throw new TimeoutException(); } return await work.ConfigureAwait(false); }

        const string Abc = "abcdefghjkmnpqrstuvwxyz23456789";
        public static string Secret(int n = 24) { var r = new byte[n]; using (var g = RandomNumberGenerator.Create()) g.GetBytes(r); var c = new char[n]; for (int i = 0; i < n; i++) c[i] = Abc[r[i] % Abc.Length]; return new string(c); }
        /// <summary>Proof of knowing the password, without sending it.</summary>
        public static string Proof(string nonce, string password) { using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(password ?? ""))) return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(nonce ?? ""))); }
        public static bool Same(string a, string b) { if (a == null || b == null || a.Length != b.Length) return false; int d = 0; for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i]; return d == 0; }

        /// <summary>"192.168.1.20", "golf.example.com:9300", "[2001:db8::5]:9300" or a bare IPv6 address.</summary>
        public static bool Address(string text, out string host, out int port)
        {
            host = null; port = DefaultPort; text = (text ?? "").Trim(); if (text.Length == 0 || text.Length > 260 || text.IndexOfAny(new[] { ' ', '/', '\\', '@' }) >= 0) return false; string tail = null;
            if (text[0] == '[') { int e = text.IndexOf(']'); if (e < 0) return false; host = text.Substring(1, e - 1); string rest = text.Substring(e + 1); if (rest.Length > 0) { if (rest[0] != ':') return false; tail = rest.Substring(1); } }
            else { int c = text.IndexOf(':'); if (c >= 0 && text.IndexOf(':', c + 1) < 0) { host = text.Substring(0, c); tail = text.Substring(c + 1); } else host = text; }
            if (tail != null && (!int.TryParse(tail, out port) || port < 1 || port > 65535)) return false; return host.Length > 0;
        }
        /// <summary>On the home network, or on this PC itself.</summary>
        public static bool Near(IPAddress a)
        {
            if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4(); if (IPAddress.IsLoopback(a)) return true; var b = a.GetAddressBytes(); if (b.Length == 4) return b[0] == 10 || b[0] == 172 && b[1] >= 16 && b[1] < 32 || b[0] == 192 && b[1] == 168 || b[0] == 169 && b[1] == 254; return a.IsIPv6LinkLocal || (b[0] & 0xfe) == 0xfc;
        }
        public static async Task<TcpClient> Dial(string host, int port, int ms)
        {
            var all = IPAddress.TryParse(host, out var one) ? new[] { one } : await Dns.GetHostAddressesAsync(host).ConfigureAwait(false); Exception last = new SocketException((int)SocketError.HostNotFound);
            foreach (var a in all) { var c = new TcpClient(a.AddressFamily) { NoDelay = true }; try { var t = c.ConnectAsync(a, port); if (await Task.WhenAny(t, Task.Delay(ms)).ConfigureAwait(false) != t) { _ = t.ContinueWith(x => x.Exception); c.Close(); last = new TimeoutException(); continue; } await t.ConfigureAwait(false); return c; } catch (Exception e) { c.Close(); last = e; } }
            throw last;
        }
    }

    /// <summary>An open line to one other PC. Reading and writing run beside the game, so a course that takes long to load never looks like a lost connection.</summary>
    public class Link
    {
        readonly TcpClient tcp; readonly Stream s; readonly ConcurrentQueue<byte[]> queue = new ConcurrentQueue<byte[]>(); readonly SemaphoreSlim more = new SemaphoreSlim(0); long heard = DateTime.UtcNow.Ticks; int waiting, closed, budget; long budgetAt;
        public readonly string Id = Wire.Secret(10), Ticket = Wire.Secret(); public readonly IPAddress From; public Action<Link, JObject> Got; public Action<Link> Gone; public object Tag;
        const int Quiet = 25, Most = 32 * 1024 * 1024;
        static readonly byte[] Ping = Wire.Pack(new JObject { ["t"] = "ping" });
        public Link(TcpClient c) { tcp = c; s = c.GetStream(); From = ((IPEndPoint)c.Client.RemoteEndPoint).Address; }
        public bool Open => closed == 0;
        public void Start(int most) { heard = DateTime.UtcNow.Ticks; Task.Run(() => Listen(most)); Task.Run(Talk); }
        async Task Listen(int most)
        {
            try { while (closed == 0) { var o = await Wire.Read(s, most).ConfigureAwait(false); Interlocked.Exchange(ref heard, DateTime.UtcNow.Ticks); if ((string)o["t"] == "ping") continue; if (most != Wire.FromHost && Flood()) break; Got?.Invoke(this, o); } }
            catch (Exception) { }
            Close();
        }
        /// <summary>No game sends this much. It keeps one broken or hostile player from slowing down the others.</summary>
        bool Flood() { long now = DateTime.UtcNow.Ticks; if (now - budgetAt > TimeSpan.TicksPerSecond * 5) { budgetAt = now; budget = 0; } return ++budget > 400; }
        async Task Talk()
        {
            try
            {
                while (closed == 0)
                {
                    bool any = await more.WaitAsync(5000).ConfigureAwait(false); if (DateTime.UtcNow.Ticks - Interlocked.Read(ref heard) > TimeSpan.TicksPerSecond * Quiet) break; byte[] b = Ping; if (any && !queue.TryDequeue(out b)) continue; if (b == null) break;
                    await s.WriteAsync(b, 0, b.Length).ConfigureAwait(false); if (any) Interlocked.Add(ref waiting, -b.Length);
                }
            }
            catch (Exception) { }
            Close();
        }
        public void Send(JObject o) => Send(Wire.Pack(o));
        /// <summary>Someone whose line can't keep up is let go, so that nobody else waits.</summary>
        public void Send(byte[] b) { if (closed != 0) return; if (Interlocked.Add(ref waiting, b.Length) > Most) { Close(); return; } queue.Enqueue(b); more.Release(); }
        /// <summary>Closes after everything that was sent before is on its way.</summary>
        public void End() { queue.Enqueue(null); more.Release(); Task.Delay(3000).ContinueWith(_ => Close()); }
        public void Close() { if (Interlocked.Exchange(ref closed, 1) != 0) return; try { tcp.Close(); } catch (Exception) { } more.Release(); Gone?.Invoke(this); }
    }

    /// <summary>The host's door: players connect straight to this PC, and to nothing else.</summary>
    public class Door : IDisposable
    {
        const int Strangers = 64, EachStrangers = 24; readonly TcpListener l; readonly Dictionary<string, int> strangers = new Dictionary<string, int>(); int count; volatile bool shut;
        /// <summary>The first message of a new connection, on its own thread. Returns true when it keeps the connection.</summary>
        public Func<TcpClient, Stream, JObject, string, Task<bool>> Came; public Func<JObject> Hello; public int Port { get; }
        public Door(int port, bool local)
        {
            TcpListener Make(bool six) { var x = new TcpListener(local ? IPAddress.Loopback : six ? IPAddress.IPv6Any : IPAddress.Any, port); if (six) x.Server.DualMode = true; x.ExclusiveAddressUse = true; x.Start(128); return x; }
            try { l = Make(!local); } catch (SocketException e) when (e.SocketErrorCode != SocketError.AddressAlreadyInUse && e.SocketErrorCode != SocketError.AccessDenied) { l = Make(false); } Port = ((IPEndPoint)l.LocalEndpoint).Port;
        }
        public void Start() => Task.Run(Accept);
        async Task Accept() { while (!shut) { TcpClient c; try { c = await l.AcceptTcpClientAsync().ConfigureAwait(false); } catch (Exception) { if (shut) return; await Task.Delay(200).ConfigureAwait(false); continue; } _ = Task.Run(() => Greet(c)); } }
        async Task Greet(TcpClient c)
        {
            string who = "?"; bool keep = false, counted = false;
            try
            {
                who = ((IPEndPoint)c.Client.RemoteEndPoint).Address.ToString(); lock (strangers) { strangers.TryGetValue(who, out int n); if (count >= Strangers || n >= EachStrangers) return; strangers[who] = n + 1; count++; counted = true; }
                c.NoDelay = true; var s = c.GetStream(); string nonce = Wire.Secret(); var hi = Hello(); hi["t"] = "hi"; hi["app"] = "Home Range"; hi["v"] = Wire.Version; hi["nonce"] = nonce; await Wire.Write(s, hi).ConfigureAwait(false);
                var first = await Wire.Within(Wire.Read(s, Wire.FromPlayer), 10000, c).ConfigureAwait(false); Free(who, ref counted); keep = await Came(c, s, first, nonce).ConfigureAwait(false);
            }
            catch (Exception) { }
            finally { Free(who, ref counted); if (!keep) c.Close(); }
        }
        void Free(string who, ref bool counted) { if (!counted) return; counted = false; lock (strangers) { count--; if (--strangers[who] <= 0) strangers.Remove(who); } }
        public void Dispose() { shut = true; try { l.Stop(); } catch (Exception) { } }
    }

    /// <summary>Finds games on the home network: a question to everyone there, and an answer from each host.</summary>
    public class Finder : IDisposable
    {
        readonly UdpClient u; volatile bool shut; static readonly byte[] Ask = Encoding.ASCII.GetBytes("Home Range, who is hosting?".PadRight(400));       // as long as an answer, so nobody can use a host to flood somebody else
        Finder(UdpClient u) { this.u = u; }
        public static Finder Answer(Func<JObject> about, int port, bool local)
        {
            UdpClient u; try { u = new UdpClient(AddressFamily.InterNetwork); u.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true); u.Client.Bind(new IPEndPoint(local ? IPAddress.Loopback : IPAddress.Any, port)); } catch (SocketException) { return null; }
            var f = new Finder(u); Task.Run(async () => { while (!f.shut) try { var q = await u.ReceiveAsync().ConfigureAwait(false); if (q.Buffer.Length < Ask.Length || !Wire.Near(q.RemoteEndPoint.Address) || Encoding.ASCII.GetString(q.Buffer, 0, 27) != "Home Range, who is hosting?") continue; var a = Encoding.UTF8.GetBytes(about().ToString(Formatting.None)); if (a.Length <= 400) await u.SendAsync(a, a.Length, q.RemoteEndPoint).ConfigureAwait(false); } catch (Exception) { if (!f.shut) await Task.Delay(100).ConfigureAwait(false); } }); return f;
        }
        public static Finder Look(int port, Action<IPAddress, JObject> found)
        {
            UdpClient u; try { u = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true }; } catch (SocketException) { return null; }
            var f = new Finder(u); Task.Run(async () => { while (!f.shut) { foreach (var to in new[] { IPAddress.Broadcast, IPAddress.Loopback }) try { await u.SendAsync(Ask, Ask.Length, new IPEndPoint(to, port)).ConfigureAwait(false); } catch (Exception) { } await Task.Delay(2000).ConfigureAwait(false); } });
            Task.Run(async () => { while (!f.shut) try { var a = await u.ReceiveAsync().ConfigureAwait(false); if (a.Buffer.Length <= 2000) found(a.RemoteEndPoint.Address, JObject.Parse(Encoding.UTF8.GetString(a.Buffer))); } catch (Exception) { if (!f.shut) await Task.Delay(100).ConfigureAwait(false); } }); return f;
        }
        public void Dispose() { shut = true; u.Close(); }
    }
}
