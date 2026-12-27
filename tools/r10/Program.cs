// Home Range R10: the Bluetooth link to a Garmin Approach R10. Home Range starts it by itself and it ends with the game.
// Unity's own .NET can't use Windows' Bluetooth, so this is a program of its own. It needs nothing installed: .NET Framework 4.8 is part of Windows.
// It reads commands from its input and writes what happens to its output, one JSON object on each line:
//   in:  {"cmd":"connect","find":false,"autoWake":true,"calibrateTilt":true,"temperatureF":70,"altitudeFt":600,"teeDistanceFt":7}   {"cmd":"disconnect"}
//   out: {"type":"status","status":"looking","detail":"…","battery":80,"state":"WAITING"}   {"type":"shot","msg":{…}}   {"type":"problem","text":"…"}   {"type":"log","text":"…"}
// "shot" carries the same Open Connect message every other connector sends. "-fake <port>" talks to a pretend R10 on this PC instead of Bluetooth.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Storage.Streams;

/// <summary>Lets "await" work on Windows' own operations. The library that normally does this can't be compiled against without the Windows SDK.</summary>
static class Waiting
{
    public static System.Runtime.CompilerServices.TaskAwaiter<T> GetAwaiter<T>(this Windows.Foundation.IAsyncOperation<T> op)
    {
        var t = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        op.Completed = (o, s) => { try { if (s == Windows.Foundation.AsyncStatus.Completed) t.TrySetResult(o.GetResults()); else if (s == Windows.Foundation.AsyncStatus.Canceled) t.TrySetCanceled(); else t.TrySetException(o.ErrorCode ?? new Exception("Windows gave no reason")); } catch (Exception e) { t.TrySetException(e); } };
        return t.Task.GetAwaiter();
    }
}

/// <summary>The way to the device: Bluetooth, or a pretend one.</summary>
abstract class Wire : IDisposable
{
    public Action<byte[]> Received = _ => { }; public Action Lost = () => { }; public Action<int> Battery = _ => { }; public string Model;
    public abstract Task Write(byte[] b); public abstract Task Listen(); public abstract void Dispose();
}

class FakeWire : Wire
{
    readonly TcpClient c = new TcpClient(); StreamReader r; StreamWriter w;
    public FakeWire(int port) { c.Connect("127.0.0.1", port); r = new StreamReader(c.GetStream()); w = new StreamWriter(c.GetStream()) { AutoFlush = true }; Model = "Pretend R10"; }
    public override Task Write(byte[] b) { return w.WriteLineAsync(BitConverter.ToString(b).Replace("-", "")); }
    public override Task Listen()
    {
        Task.Run(() => { try { string l; while ((l = r.ReadLine()) != null) { var s = l; Received(Enumerable.Range(0, s.Length / 2).Select(i => Convert.ToByte(s.Substring(i * 2, 2), 16)).ToArray()); } } catch (Exception) { } Lost(); });
        Battery(77); return Task.FromResult(0);
    }
    public override void Dispose() { c.Close(); }
}

class BluetoothWire : Wire
{
    static Guid G(string s) { return new Guid(s); }
    static readonly Guid Info = G("0000180a-0000-1000-8000-00805f9b34fb"), ModelName = G("00002a24-0000-1000-8000-00805f9b34fb"), BatteryService = G("0000180f-0000-1000-8000-00805f9b34fb"), Level = G("00002a19-0000-1000-8000-00805f9b34fb"),
        Channel = G("6A4E2800-667B-11E3-949A-0800200C9A66"), FromDevice = G("6A4E2812-667B-11E3-949A-0800200C9A66"), ToDevice = G("6A4E2822-667B-11E3-949A-0800200C9A66"),
        Measure = G("6A4E3400-667B-11E3-949A-0800200C9A66"), Data = G("6A4E3401-667B-11E3-949A-0800200C9A66"), Control = G("6A4E3402-667B-11E3-949A-0800200C9A66"), Status = G("6A4E3403-667B-11E3-949A-0800200C9A66");
    readonly BluetoothLEDevice device; readonly GattSession session; readonly Action<string> log; readonly List<IDisposable> open = new List<IDisposable>(); readonly List<GattCharacteristic> kept = new List<GattCharacteristic>(); GattCharacteristic to; bool up, gone;

    static bool Ours(string name) { return name != null && (name.StartsWith("Approach") || name.StartsWith("R10") || name.StartsWith("Garmin")); }

    /// <summary>Null when Bluetooth can be used, or what is wrong.</summary>
    public static async Task<string> Trouble()
    {
        var a = await BluetoothAdapter.GetDefaultAsync(); if (a == null || !a.IsLowEnergySupported) return "This PC has no Bluetooth";
        var r = await a.GetRadioAsync(); return r != null && r.State != RadioState.On ? "Bluetooth is turned off in Windows" : null;
    }
    /// <summary>The R10 this PC is paired with. With find, also one that is only nearby.</summary>
    public static async Task<string> Find(bool find, CancellationToken stop, Action<string> log)
    {
        var l = await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)); var d = l.FirstOrDefault(x => Ours(x.Name) && x.Name.Contains("R10")) ?? l.FirstOrDefault(x => Ours(x.Name)); if (d != null) { log("paired with " + d.Name); return d.Id; }
        if (!find) return null; var got = new TaskCompletionSource<ulong>(); var w = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Active };
        w.Received += (_, e) => { if (Ours(e.Advertisement.LocalName) || e.Advertisement.ServiceUuids.Any(u => u == Channel || u == Measure)) { log("nearby: " + e.Advertisement.LocalName); got.TrySetResult(e.BluetoothAddress); } };
        w.Start(); try { await Task.WhenAny(got.Task, Task.Delay(15000, stop)); } finally { w.Stop(); }
        stop.ThrowIfCancellationRequested(); if (!got.Task.IsCompleted) return null; using (var b = await BluetoothLEDevice.FromBluetoothAddressAsync(got.Task.Result)) return b == null ? null : b.DeviceId;
    }

    BluetoothWire(BluetoothLEDevice d, GattSession s, Action<string> log)
    {
        device = d; session = s; this.log = log; if (s != null) try { s.MaintainConnection = true; } catch (Exception e) { log("can't hold the link open: " + e.Message); }
        d.ConnectionStatusChanged += Changed;
    }
    void Changed(BluetoothLEDevice d, object _) { if (up && !gone && d.ConnectionStatus == BluetoothConnectionStatus.Disconnected) { gone = true; Lost(); } }
    /// <summary>Null when the device doesn't answer: asleep, off, or talking to a phone.</summary>
    public static async Task<BluetoothWire> Open(string id, CancellationToken stop, Action<string> log)
    {
        var d = await BluetoothLEDevice.FromIdAsync(id); if (d == null) return null; var w = new BluetoothWire(d, await GattSession.FromDeviceIdAsync(d.BluetoothDeviceId), log);
        try
        {
            var from = await w.Get(Channel, FromDevice); w.to = await w.Get(Channel, ToDevice); if (from == null || w.to == null) { w.Dispose(); return null; }
            stop.ThrowIfCancellationRequested(); w.up = true; w.kept.Add(from); return w;
        }
        catch (Exception) { w.Dispose(); throw; }
    }
    readonly Dictionary<Guid, GattDeviceService> services = new Dictionary<Guid, GattDeviceService>();
    async Task<GattCharacteristic> Get(Guid service, Guid id)
    {
        GattDeviceService s; if (!services.TryGetValue(service, out s)) { var r = await device.GetGattServicesForUuidAsync(service, BluetoothCacheMode.Uncached); if (r.Status != GattCommunicationStatus.Success || r.Services.Count == 0) { if (r.Status != GattCommunicationStatus.Unreachable) log("service " + service.ToString().Substring(0, 8) + ": " + (r.Status == GattCommunicationStatus.Success ? "not there" : r.Status.ToString())); return null; } s = services[service] = r.Services[0]; foreach (var x in r.Services) open.Add(x); }
        var c = await s.GetCharacteristicsForUuidAsync(id, BluetoothCacheMode.Uncached); if (c.Status != GattCommunicationStatus.Success || c.Characteristics.Count == 0) { log("channel " + id.ToString().Substring(0, 8) + ": " + (c.Status == GattCommunicationStatus.Success ? "not there" : c.Status.ToString())); return null; } return c.Characteristics[0];
    }
    static byte[] Bytes(IBuffer b) { var a = new byte[b.Length]; if (a.Length > 0) using (var r = DataReader.FromBuffer(b)) r.ReadBytes(a); return a; }
    async Task<bool> Follow(GattCharacteristic c, Action<byte[]> got)
    {
        if (c == null) return false; if (!kept.Contains(c)) kept.Add(c); if (got != null) c.ValueChanged += (_, e) => got(Bytes(e.CharacteristicValue));
        var how = c.CharacteristicProperties.HasFlag(GattCharacteristicProperties.Notify) ? GattClientCharacteristicConfigurationDescriptorValue.Notify : GattClientCharacteristicConfigurationDescriptorValue.Indicate;
        var r = await c.WriteClientCharacteristicConfigurationDescriptorAsync(how); if (r != GattCommunicationStatus.Success) log("can't listen to " + c.Uuid.ToString().Substring(0, 8) + ": " + r); return r == GattCommunicationStatus.Success;
    }
    async Task Try(string what, Func<Task> f) { try { await f(); } catch (Exception e) { log(what + ": " + e.Message); } }

    public override async Task Listen()
    {
        // The device expects the measurement channels to be listened to first, although the shots come over the other one
        await Try("measurement channel", async () => { await Follow(await Get(Measure, Data), null); await Follow(await Get(Measure, Control), null); await Follow(await Get(Measure, Status), v => { if (v.Length >= 3) log("status: awake=" + (v[1] == 0) + " ready=" + (v[2] == 0)); }); });
        await Try("model", async () => { var c = await Get(Info, ModelName); if (c != null) { var r = await c.ReadValueAsync(BluetoothCacheMode.Uncached); if (r.Status == GattCommunicationStatus.Success) Model = Encoding.UTF8.GetString(Bytes(r.Value)).Trim('\0', ' '); } });
        await Try("battery", async () => { var c = await Get(BatteryService, Level); if (c == null) return; var r = await c.ReadValueAsync(BluetoothCacheMode.Uncached); if (r.Status == GattCommunicationStatus.Success && r.Value.Length > 0) Battery(Bytes(r.Value)[0]); await Follow(c, v => { if (v.Length > 0) Battery(v[0]); }); });
        if (!await Follow(kept[0], v => Received(v))) throw new Exception("The R10 didn't let this PC listen to it.");
    }
    public override async Task Write(byte[] b)
    {
        using (var w = new DataWriter()) { w.WriteBytes(b); var r = await to.WriteValueWithResultAsync(w.DetachBuffer(), GattWriteOption.WriteWithResponse); if (r.Status != GattCommunicationStatus.Success) throw new Exception(r.Status.ToString()); }
    }
    public override void Dispose() { up = false; device.ConnectionStatusChanged -= Changed; foreach (var o in open) try { o.Dispose(); } catch (Exception) { } if (session != null) session.Dispose(); device.Dispose(); }
}

static class Program
{
    static readonly JavaScriptSerializer json = new JavaScriptSerializer(); static readonly object gate = new object(); static TextWriter output; static int fake;
    static readonly string[] States = { "STANDBY", "INTERFERENCE_TEST", "WAITING", "RECORDING", "PROCESSING", "ERROR" }, Spins = { "RATIO", "BALL_FLIGHT", "OTHER", "MEASURED" };
    static string status = "off", detail = "", state; static int? battery; static Dictionary<string, object> want = new Dictionary<string, object>(); static CancellationTokenSource running;

    static void Out(object o) { lock (gate) { output.Write(json.Serialize(o) + "\n"); output.Flush(); } }
    static void Log(string text) { Out(new { type = "log", text }); }
    static void Tell(string s = null, string d = null) { if (s != null) { if (s == status && d == detail) return; status = s; detail = d ?? ""; } Out(new { type = "status", status, detail, battery, state }); }
    static bool Yes(string k, bool d) { object v; return want.TryGetValue(k, out v) && v is bool ? (bool)v : d; }
    static float Num(string k, float d) { object v; try { return want.TryGetValue(k, out v) && v != null ? Convert.ToSingle(v) : d; } catch (Exception) { return d; } }

    static int Main(string[] a)
    {
        Thread.CurrentThread.CurrentCulture = CultureInfoDefault(); output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)); var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
        int i = Array.IndexOf(a, "-fake"); if (i >= 0) fake = int.Parse(a[i + 1]);
        string line; while ((line = input.ReadLine()) != null)
        {
            try
            {
                var m = json.Deserialize<Dictionary<string, object>>(line); if (m == null) continue; string cmd = m["cmd"] as string;
                if (cmd == "connect") { Stop(); want = m; var c = running = new CancellationTokenSource(); Task.Run(() => Run(c.Token)); }
                else if (cmd == "disconnect") { Stop(); state = null; battery = null; Tell("off", ""); }
            }
            catch (Exception e) { Log("command not understood: " + e.Message); }
        }
        Stop(); return 0;       // the game has ended
    }
    static System.Globalization.CultureInfo CultureInfoDefault() { return System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture; }
    static readonly ManualResetEventSlim idle = new ManualResetEventSlim(true);
    static void Stop() { if (running != null) { running.Cancel(); idle.Wait(4000); running = null; } }       // lets go of the device before anything else happens

    /// <summary>Looks for the R10, stays with it, and looks again when it goes away.</summary>
    static async Task Run(CancellationToken stop)
    {
        idle.Reset();
        try
        {
            while (!stop.IsCancellationRequested)
            {
                int wait = 4000;
                try
                {
                    Wire w = null;
                    if (fake > 0) { Tell("looking", "Looking for the R10"); try { w = new FakeWire(fake); } catch (SocketException) { } }
                    else
                    {
                        string bad = await BluetoothWire.Trouble(); if (bad != null) { Tell("no-bluetooth", bad); wait = 10000; }
                        else
                        {
                            bool find = Yes("find", false); if (find || status != "asleep") Tell("looking", "Looking for the R10"); string id = await BluetoothWire.Find(find, stop, Log);
                            if (id == null) { Tell("not-paired", find ? "No R10 found nearby" : "No R10 is paired with this PC"); if (find) return; wait = 15000; }
                            else { w = await BluetoothWire.Open(id, stop, Log); if (w == null) Tell("asleep", "The R10 doesn't answer yet"); }
                        }
                    }
                    if (w != null) using (w) await Serve(w, stop);
                }
                catch (OperationCanceledException) { }
                catch (Exception e) { Log("link: " + e.Message); if (!stop.IsCancellationRequested) Tell("trouble", e.Message.Trim()); }
                state = null; battery = null; if (!stop.IsCancellationRequested) try { await Task.Delay(wait, stop); } catch (OperationCanceledException) { }
            }
        }
        finally { idle.Set(); }
    }

    static Msg Service(int no, Msg m = null) { return new Msg().Add(38, new Msg().Add(no, m ?? new Msg())); }
    static async Task Serve(Wire w, CancellationToken stop)
    {
        Tell("connecting", "Connecting to the R10"); var lost = new TaskCompletionSource<bool>(); w.Lost = () => lost.TrySetResult(true); w.Battery = b => { battery = b; Tell(); }; var seen = new HashSet<long>(); R10Protocol p = null;
        p = new R10Protocol(w.Write, m => Heard(m, p, seen), Log); w.Received = p.Receive;
        using (stop.Register(() => lost.TrySetResult(false)))
        {
            var setup = Setup(w, p); if (await Task.WhenAny(setup, lost.Task) == setup) { await setup; Tell("connected", (w.Model ?? "R10") + " ready"); await lost.Task; }
            else { var _ = setup.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted); }
        }
        if (!stop.IsCancellationRequested) { Log("the R10 went away"); state = null; battery = null; Tell("looking", "The R10 went away, looking for it"); }
    }
    static async Task Setup(Wire w, R10Protocol p)
    {
        await w.Listen(); await p.Handshake(); await p.Ask(Service(3));                                            // wake up
        var s = await p.Ask(Service(1)); var st = s?.Sub(38, 2, 1); if (s != null) state = Name(st?.Int(1));
        var t = (await p.Ask(Service(5)))?.Sub(38, 6, 1); if (t != null) Log("tilt: roll " + (t.Float(1) ?? 0).ToString("0.0") + ", pitch " + (t.Float(2) ?? 0).ToString("0.0"));
        if (await p.Ask(new Msg().Add(30, new Msg().Add(1, new Msg().Add(1, new Msg().Add(1, 8))))) == null) Log("no answer to the subscription; continuing");
        if (Yes("calibrateTilt", true)) await p.Ask(Service(7));
        var c = await p.Ask(Service(11, new Msg().Add(1, Num("temperatureF", 70)).Add(2, .5f).Add(3, Num("altitudeFt", 0)).Add(4, 1.225f).Add(5, Num("teeDistanceFt", 7) * .3048f))); Log("conditions " + ((c?.Sub(38, 12)?.Int(1) ?? 0) != 0 ? "accepted" : "not confirmed"));
    }
    static string Name(long? s) { long i = s ?? 0; return i >= 0 && i < States.Length ? States[i] : "STANDBY"; }

    static void Heard(Msg m, R10Protocol p, HashSet<long> seen)
    {
        var n = m.Sub(30, 3, 1001); if (n == null) return;
        var s = n.Sub(1); if (s != null) { state = Name(s.Int(1)); Tell(); if (state == "STANDBY" && Yes("autoWake", true)) { var _ = p.Ask(Service(3)); } }
        var e = n.Sub(3); if (e != null && e.Int(1) != null) { var tilt = e.Sub(3); long code = e.Int(1).Value; string text = code == 1 ? "It is too hot" : code == 2 ? "Its radar is overloaded: something close by is in the way" : code == 3 ? "It isn't level" : "It reports a problem"; if (tilt != null) text += " (roll " + (tilt.Float(1) ?? 0).ToString("0.0") + ", pitch " + (tilt.Float(2) ?? 0).ToString("0.0") + ")"; Log("device: " + text); Out(new { type = "problem", text }); }
        var c = n.Sub(4); if (c != null) Log("tilt calibration: status " + (c.Int(1) ?? 0) + ", result " + (c.Int(2) ?? 0));
        var x = n.Sub(2); if (x == null) return; long id = x.Int(1) ?? 0; lock (seen) if (!seen.Add(id)) return;
        var b = x.Sub(3); var k = x.Sub(4); double speed = b?.Float(3) ?? 0; string spin = Spins[Math.Max(0, Math.Min(3, b?.Int(6) ?? 0))];
        Log("shot " + id + ": " + (speed > 0 ? (speed * 2.23694).ToString("0.0") + " mph" : "no ball data (practice swing)") + ", club data " + (k == null ? "none" : "yes") + ", spin " + spin); if (!(speed > 0)) return;
        double axis = -(b.Float(4) ?? 0), total = b.Float(5) ?? 0; var msg = new Dictionary<string, object>
        {
            ["DeviceID"] = "Garmin R10", ["Units"] = "Yards", ["ShotNumber"] = id, ["APIversion"] = "1",
            ["BallData"] = new Dictionary<string, object> { ["Speed"] = speed * 2.23694, ["VLA"] = b.Float(1) ?? 0, ["HLA"] = b.Float(2) ?? 0, ["TotalSpin"] = total, ["SpinAxis"] = axis, ["BackSpin"] = total * Math.Cos(axis * Math.PI / 180), ["SideSpin"] = total * Math.Sin(axis * Math.PI / 180) },
            ["ShotDataOptions"] = new Dictionary<string, object> { ["ContainsBallData"] = true, ["ContainsClubData"] = k != null }, ["R10"] = new Dictionary<string, object> { ["spinCalculation"] = spin, ["shotType"] = x.Int(2) == 0 ? "PRACTICE" : "NORMAL" },
        };
        if (k != null) msg["ClubData"] = new Dictionary<string, object> { ["Speed"] = (k.Float(1) ?? 0) * 2.23694, ["FaceToTarget"] = k.Float(2), ["Path"] = k.Float(3), ["AngleOfAttack"] = k.Float(4) };
        Out(new { type = "shot", msg });
    }
}
