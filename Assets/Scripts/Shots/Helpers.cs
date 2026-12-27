using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HomeRange.Shots
{
    /// <summary>The Bluetooth link to a Garmin R10: a small program beside the game (tools/r10), started and ended with it, that talks in lines of JSON.</summary>
    public class R10Link : IDisposable
    {
        readonly string exe, arguments; readonly Action<string> log; Process p; readonly object gate = new object(); bool ended;
        public string Status { get; private set; } = "off";      // off, looking, asleep, connecting, connected, not-paired, no-bluetooth, trouble
        public string Detail { get; private set; } = ""; public string State { get; private set; } public int? Battery { get; private set; }
        public Action Changed; public Action<JObject, long> Shot; public Action<string> Problem;
        public bool On { get; private set; }
        public R10Link(string exe, string arguments, Action<string> log) { this.exe = exe; this.arguments = arguments ?? ""; this.log = log; }

        /// <summary>Connects and stays connected. With find it also looks for one this PC isn't paired with, once.</summary>
        public void Connect(GolfSettings g, bool find)
        {
            On = true; Send(new JObject { ["cmd"] = "connect", ["find"] = find, ["autoWake"] = g.R10AutoWake, ["calibrateTilt"] = g.R10CalibrateTilt, ["temperatureF"] = g.TemperatureF, ["altitudeFt"] = g.AltitudeFt, ["teeDistanceFt"] = g.R10TeeDistanceFt });
        }
        public void Disconnect() { On = false; if (p != null) Send(new JObject { ["cmd"] = "disconnect" }); }
        void Send(JObject o)
        {
            lock (gate)
            {
                if (ended) return;
                try
                {
                    if (p == null || p.HasExited)
                    {
                        if (!File.Exists(exe)) { Set("trouble", "A file of the app is missing: " + Path.GetFileName(exe)); return; }
                        p = Process.Start(new ProcessStartInfo(exe, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, StandardOutputEncoding = new UTF8Encoding(false), WorkingDirectory = Path.GetDirectoryName(exe) }); var mine = p; Task.Run(() => Read(mine));
                    }
                    var b = Encoding.UTF8.GetBytes(o.ToString(Formatting.None) + "\n"); p.StandardInput.BaseStream.Write(b, 0, b.Length); p.StandardInput.BaseStream.Flush();
                }
                catch (Exception e) { log("R10 link: " + e.Message); Set("trouble", "The Bluetooth link didn't start: " + e.Message); }
            }
        }
        void Set(string status, string detail) { Status = status; Detail = detail; Changed?.Invoke(); }
        void Read(Process from)
        {
            try
            {
                string l; while ((l = from.StandardOutput.ReadLine()) != null)
                {
                    long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); JObject m; try { m = JObject.Parse(l); } catch (JsonException) { log("R10 link: " + l); continue; }
                    switch ((string)m["type"])
                    {
                        case "status": Battery = (int?)m["battery"]; State = (string)m["state"]; string s = (string)m["status"]; if (s != Status) log("R10: " + s + " " + (string)m["detail"]); Set(s, (string)m["detail"]); break;
                        case "shot": if (m["msg"] is JObject shot) Shot?.Invoke(shot, now); break;
                        case "problem": Problem?.Invoke((string)m["text"]); break;
                        case "log": log("R10: " + (string)m["text"]); break;
                    }
                }
            }
            catch (Exception e) { log("R10 link: " + e.Message); }
            if (ended || p != from) return; Battery = null; State = null; log("the R10 link stopped"); On = false; Set("trouble", "The Bluetooth link stopped. Press Connect to start it again.");
        }
        public void Dispose() { lock (gate) { if (ended) return; ended = true; try { p?.StandardInput.Close(); } catch (Exception) { } } }     // it ends when its input does
    }

    /// <summary>The program that sends the SkyTrak's shots, such as PGSimConnector: finding out which one it is, and starting it together with the game.</summary>
    public static class Connector
    {
        [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool order, int family, int kind, uint reserved);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, uint id);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr process, uint flags, StringBuilder name, ref uint size);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        /// <summary>The program on this PC at the other end of a connection ("127.0.0.1:54472"), or null when it is on another device.</summary>
        public static string Program(string from)
        {
            int c = from.LastIndexOf(':'); if (c < 0 || !from.StartsWith("127.0.0.1:") || !int.TryParse(from.Substring(c + 1), out int port)) return null; int size = 0; GetExtendedTcpTable(IntPtr.Zero, ref size, false, 2, 5, 0); size += 4096; var t = Marshal.AllocHGlobal(size);
            try
            {
                if (GetExtendedTcpTable(t, ref size, false, 2, 5, 0) != 0) return null; int n = Marshal.ReadInt32(t);
                for (int i = 0; i < n; i++)      // state, local address, local port, remote address, remote port, process: four bytes each
                {
                    int at = 4 + i * 24, p = Marshal.ReadInt32(t, at + 8); if (((p & 0xff) << 8 | p >> 8 & 0xff) != port || Marshal.ReadInt32(t, at + 4) != 0x0100007f) continue;
                    var h = OpenProcess(0x1000, false, (uint)Marshal.ReadInt32(t, at + 20)); if (h == IntPtr.Zero) return null; try { var b = new StringBuilder(1024); uint len = 1024; return QueryFullProcessImageNameW(h, 0, b, ref len) ? b.ToString() : null; } finally { CloseHandle(h); }
                }
                return null;
            }
            finally { Marshal.FreeHGlobal(t); }
        }
        public static bool Running(string exe) { try { var l = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)); foreach (var p in l) p.Dispose(); return l.Length > 0; } catch (Exception) { return false; } }
        /// <summary>Starts it in the background. Null when that worked, or why not.</summary>
        public static string Start(string exe)
        {
            if (!File.Exists(exe)) return "it isn't at " + exe + " any more"; if (Running(exe)) return null;
            try { using (Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Minimized, WorkingDirectory = Path.GetDirectoryName(exe) })) { } return null; } catch (Exception e) { return e.Message; }
        }
    }
}
