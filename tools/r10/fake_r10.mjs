// A pretend R10 for tests, built on the web app's own protocol code, so both versions of the protocol check each other.
// node tools/r10/fake_r10.mjs <web app folder> <port> [shots] [seconds between]   It expects "HomeRangeR10.exe -fake <port>".
import net from 'node:net'; import { pathToFileURL } from 'node:url';
const [, , web, port, shots = 3, gap = 2] = process.argv; const P = pathToFileURL(web + '/public/js/r10/').href;
const { crc16, cobsEncode, cobsDecode } = await import(P + 'protocol.js'); const { encodeWrapper, decodeWrapper } = await import(P + 'proto.js');
const le16 = (n) => [n & 255, n >> 8 & 255], le32 = (n) => [...le16(n), ...le16(n >>> 16)], hex = (b) => Buffer.from(b).toString('hex').toUpperCase();
net.createServer((sock) => {
  console.log('link open'); let buf = '', cur = [], channel = 0, count = 100, id = 0, asked = []; sock.on('error', () => {}); sock.on('close', () => { clearInterval(t); console.log('link closed; asked for:', asked.join(' ')); });
  const raw = (b) => sock.write(hex(b) + '\n');
  const frame = (body) => { const w = [...le16(body.length + 4), ...body], f = [...w, ...le16(crc16(w))]; let e = [0, ...cobsEncode(f), 0]; while (e.length) { raw([channel, ...e.slice(0, 19)]); e = e.slice(19); } };
  const packet = (kind, n, o) => { const b = encodeWrapper(o); frame([kind, 0x13, ...le16(n), 0, 0, 0, 0, ...le32(b.length), ...le32(b.length), ...b]); };
  const alert = (o) => packet(0xb3, count++, { event: { notification: { type: 8, alertNotification: o } } });
  const answer = (n, w) => {
    const s = w.service, key = s ? Object.keys(s)[0] : 'subscribe'; asked.push(key + (key === 'shotConfigRequest' ? JSON.stringify(s[key]) : ''));
    packet(0xb4, n, !s ? { event: { subscribeResponse: { alertStatus: [{ subscribeStatus: 0, type: { type: 8 } }] } } } : { service: { statusRequest: { statusResponse: { state: { state: 2 } } }, wakeUpRequest: { wakeUpResponse: { status: 0 } }, tiltRequest: { tiltResponse: { tilt: { roll: .4, pitch: -1.25 } } }, startTiltCalRequest: { startTiltCalResponse: { status: 0 } }, shotConfigRequest: { shotConfigResponse: { success: true } } }[key] });
    if (key === 'shotConfigRequest') begin();
  };
  let t; const begin = () => { t = setInterval(() => {
    if (id >= +shots) { clearInterval(t); alert({ state: { state: 0 } }); alert({ error: { code: 3, severity: 1, deviceTilt: { roll: 9.5, pitch: 2 } } }); return; }
    id++; const m = { metrics: { shotId: id, shotType: 1, ballMetrics: { launchAngle: 17.5 + id, launchDirection: -2.25, ballSpeed: 46.5 + id, spinAxis: 6.5, totalSpin: 6400 + id, spinCalculationType: 3, golfBallType: 1 }, clubMetrics: { clubHeadSpeed: 35.25, clubAngleFace: -1.5, clubAnglePath: 2.75, attackAngle: -4.5 }, swingMetrics: { backSwingStartTime: 1, downSwingStartTime: 300000, impactTime: 4000000000 } } };
    alert({ state: { state: 4 } }); alert(m); alert(m);                                   // the device repeats itself; it has to count once
    if (id === 2) alert({ metrics: { shotId: 900, shotType: 0, clubMetrics: { clubHeadSpeed: 30 } } });   // a practice swing without a ball
  }, gap * 1000); };
  sock.setEncoding('utf8'); sock.on('data', (d) => { buf += d; let i; while ((i = buf.indexOf('\n')) >= 0) {
    const v = [...Buffer.from(buf.slice(0, i).trim(), 'hex')]; buf = buf.slice(i + 1); let m = v.slice(1);
    if (v.length > 20) console.log('FAIL packet of', v.length);
    if (!channel) { if (hex(m) === '000000000000000000010000') { channel = 0x42; raw([0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, channel, 0]); } continue; }
    if (v[0] !== channel) { console.log('FAIL wrong channel', v[0]); continue; } if (m.length === 1 && m[0] === 0 && !cur.length) continue;
    const end = m.at(-1) === 0; if (end) m = m.slice(0, -1); if (m[0] === 0) { cur = []; m = m.slice(1); } cur.push(...m); if (!end) continue;
    const f = cobsDecode(cur); cur = []; if (crc16(f.slice(0, -2)) !== (f.at(-2) | f.at(-1) << 8) || (f[0] | f[1] << 8) !== f.length) { console.log('FAIL bad frame', hex(f)); continue; }
    const b = f.slice(2, -2); if (b[0] === 0xb3) answer(b[2] | b[3] << 8, decodeWrapper(Uint8Array.from(b.slice(16)))); else if (b[0] !== 0x88) console.log('FAIL kind', b[0]);
  } });
}).listen(+port, '127.0.0.1', () => console.log('pretend R10 on', port));
