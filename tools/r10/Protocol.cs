// Garmin Approach R10 Bluetooth protocol.
//
// Ported from the web app's JavaScript, which is derived from gsp-r10-adapter (https://github.com/mholow/gsp-r10-adapter),
// Copyright (c) 2022 mholow, MIT License, and GarminR10-BLE-Connector (https://github.com/jasonlandreth/GarminR10-BLE-Connector),
// Copyright (c) 2026 Jason Landreth, Apache License 2.0. See THIRD-PARTY-NOTICES.txt beside the program.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

/// <summary>Protobuf without a schema: numbers and nested messages by field number.</summary>
class Msg
{
    public readonly List<KeyValuePair<int, object>> Fields = new List<KeyValuePair<int, object>>();
    public Msg Add(int no, object v) { Fields.Add(new KeyValuePair<int, object>(no, v)); return this; }     // int, float or Msg

    static void Varint(ulong n, List<byte> o) { while (n > 0x7f) { o.Add((byte)(n & 0x7f | 0x80)); n >>= 7; } o.Add((byte)n); }
    public byte[] Bytes()
    {
        var o = new List<byte>();
        foreach (var f in Fields)
        {
            if (f.Value is Msg) { var b = ((Msg)f.Value).Bytes(); Varint((ulong)(f.Key * 8 + 2), o); Varint((ulong)b.Length, o); o.AddRange(b); }
            else if (f.Value is float) { Varint((ulong)(f.Key * 8 + 5), o); o.AddRange(BitConverter.GetBytes((float)f.Value)); }
            else { Varint((ulong)(f.Key * 8), o); Varint((ulong)Convert.ToInt64(f.Value), o); }
        }
        return o.ToArray();
    }

    readonly byte[] b; readonly int from, to;
    public Msg() { }
    public Msg(byte[] b, int from, int to) { this.b = b; this.from = from; this.to = to; }
    ulong Read(ref int i) { ulong r = 0; int shift = 0; byte x; do { if (i >= to) throw new Exception("message ends too early"); x = b[i++]; r |= (ulong)(x & 0x7f) << shift; shift += 7; } while ((x & 0x80) != 0); return r; }
    /// <summary>The last value of a field: a long, a float, or a Msg for anything with a length. Null when it isn't there.</summary>
    object Find(int want)
    {
        object got = null; int i = from;
        while (i < to)
        {
            ulong k = Read(ref i); int no = (int)(k / 8), wire = (int)(k & 7); object v;
            if (wire == 0) v = (long)Read(ref i);
            else if (wire == 5) { Need(i, 4); v = BitConverter.ToSingle(b, i); i += 4; }
            else if (wire == 1) { Need(i, 8); v = BitConverter.ToDouble(b, i); i += 8; }
            else if (wire == 2) { int n = (int)Read(ref i); Need(i, n); v = new Msg(b, i, i + n); i += n; }
            else throw new Exception("unknown kind of field " + wire);
            if (no == want) got = v;
        }
        return got;
    }
    void Need(int i, int n) { if (n < 0 || i + n > to) throw new Exception("message ends too early"); }
    public Msg Sub(params int[] path) { var m = this; foreach (int p in path) { m = m.Find(p) as Msg; if (m == null) return null; } return m; }
    public long? Int(int no) { return Find(no) as long?; }
    public float? Float(int no) { return Find(no) as float?; }
}

/// <summary>Frames, checksums and answers. Give it a way to write bytes and feed it what the device sends.</summary>
class R10Protocol
{
    readonly Func<byte[], Task> write; readonly Action<string> log; readonly Action<Msg> onMessage;
    readonly object gate = new object(); readonly SemaphoreSlim one = new SemaphoreSlim(1, 1);
    Task queue = Task.FromResult(0); byte header; bool ready; uint counter; List<byte> current = new List<byte>();
    TaskCompletionSource<bool> shaken; TaskCompletionSource<Msg> pending;

    public R10Protocol(Func<byte[], Task> write, Action<Msg> onMessage, Action<string> log) { this.write = write; this.onMessage = onMessage; this.log = log; }

    static readonly ushort[] table = Enumerable.Range(0, 256).Select(i => { int v = 0, t = i; for (int j = 0; j < 8; j++) { v = ((v ^ t) & 1) != 0 ? v >> 1 ^ 0xa001 : v >> 1; t >>= 1; } return (ushort)v; }).ToArray();
    public static ushort Crc(IList<byte> b, int n) { int c = 0; for (int i = 0; i < n; i++) c = c >> 8 ^ table[(c ^ b[i]) & 0xff]; return (ushort)c; }

    public static List<byte> Cobs(IList<byte> input)
    {
        var o = new List<byte> { 0 }; int at = 0; byte code = 1;
        foreach (byte b in input)
        {
            if (b == 0) { o[at] = code; at = o.Count; o.Add(0); code = 1; continue; }
            o.Add(b); code++; if (code == 0xff) { o[at] = code; at = o.Count; o.Add(0); code = 1; }
        }
        o[at] = code; return o;
    }
    public static List<byte> UnCobs(IList<byte> input)
    {
        var o = new List<byte>(); int i = 0;
        while (i < input.Count)
        {
            int d = input[i]; if (d < 1 || input.Count < i + d) return new List<byte>();
            for (int k = 1; k < d; k++) o.Add(input[i + k]); i += d; if (d < 0xff && i < input.Count) o.Add(0);
        }
        return o;
    }

    void Send(IEnumerable<byte> bytes)
    {
        lock (gate) { var chunk = new[] { header }.Concat(bytes).ToArray(); queue = queue.ContinueWith(async _ => { try { await write(chunk); } catch (Exception e) { log("write failed: " + e.Message); } }, TaskScheduler.Default).Unwrap(); }
    }
    void SendMessage(IList<byte> body)
    {
        int n = body.Count + 4; var f = new List<byte> { (byte)n, (byte)(n >> 8) }; f.AddRange(body); int crc = Crc(f, f.Count); f.Add((byte)crc); f.Add((byte)(crc >> 8));
        var enc = new List<byte> { 0 }; enc.AddRange(Cobs(f)); enc.Add(0); lock (gate) for (int i = 0; i < enc.Count; i += 19) Send(enc.Skip(i).Take(19).ToArray());
    }

    static async Task<bool> Within(Task t, int ms) { using (var c = new CancellationTokenSource()) { bool ok = await Task.WhenAny(t, Task.Delay(ms, c.Token)) == t; c.Cancel(); return ok; } }

    public async Task Handshake()
    {
        ready = false; header = 0; shaken = new TaskCompletionSource<bool>(); Send(new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0 });
        if (!await Within(shaken.Task, 10000)) throw new Exception("The R10 didn't answer the handshake.");
    }
    /// <summary>Asks the device something and waits for the answer; null when there is none. One at a time.</summary>
    public async Task<Msg> Ask(Msg m)
    {
        await one.WaitAsync();
        try
        {
            var body = m.Bytes(); var o = new List<byte> { 0xb3, 0x13 }; o.AddRange(BitConverter.GetBytes(counter)); o.Add(0); o.Add(0); o.AddRange(BitConverter.GetBytes(body.Length)); o.AddRange(BitConverter.GetBytes(body.Length)); o.AddRange(body);
            var t = pending = new TaskCompletionSource<Msg>(); SendMessage(o); if (await Within(t.Task, 15000)) { counter++; return t.Task.Result; }
            pending = null; log("no answer to a request"); return null;
        }
        finally { one.Release(); }
    }

    static readonly byte[] hello = { 1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0 };
    /// <summary>One packet from the device. Call these in order, one at a time.</summary>
    public void Receive(byte[] v)
    {
        if (v.Length == 0) return; var m = v.Skip(1).ToList();
        if (v[0] == 0 || !ready)
        {
            if (m.Count > 12 && m.Take(12).SequenceEqual(hello)) { lock (gate) header = m[12]; Send(new byte[] { 0 }); ready = true; log("handshake done, channel " + header); shaken?.TrySetResult(true); }
            return;
        }
        bool complete = m.Count > 0 && m[m.Count - 1] == 0; if (complete) m.RemoveAt(m.Count - 1);
        if (m.Count > 0 && m[0] == 0) { current.Clear(); m.RemoveAt(0); }
        current.AddRange(m); if (!complete || current.Count == 0) return;
        var f = UnCobs(current); current = new List<byte>(); if (f.Count >= 4) Frame(f);
    }
    void Frame(List<byte> f)
    {
        if (Crc(f, f.Count - 2) != (f[f.Count - 2] | f[f.Count - 1] << 8)) log("checksum differs (continuing)");
        var m = f.Skip(2).Take(f.Count - 4).ToArray(); var ack = new List<byte> { 0x88, 0x13, m.Length > 0 ? m[0] : (byte)0, m.Length > 1 ? m[1] : (byte)0, 0 };
        if (m.Length < 4) { SendMessage(ack); return; }
        bool answer = m[0] == 0xb4 && m[1] == 0x13, news = m[0] == 0xb3 && m[1] == 0x13; if (answer || news) ack.AddRange(new byte[] { m[2], m[3], 0, 0, 0, 0, 0, 0, 0 });
        SendMessage(ack); if (m.Length <= 16) return; var body = new Msg(m, 16, m.Length);
        if (answer) { var p = pending; if (p != null && (m[2] | m[3] << 8) == (counter & 0xffff)) { pending = null; p.TrySetResult(body); } }
        else if (news) Task.Run(() => { try { onMessage(body); } catch (Exception e) { log("message not understood: " + e.Message); } });      // not on this thread: it may ask something and wait
    }
}
