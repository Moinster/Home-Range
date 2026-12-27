// Waves that run ashore. One clock for the water, the wet beach, the rocks and the spray, so they always agree.
#ifndef HOMERANGE_COAST
#define HOMERANGE_COAST
TEXTURE2D(_GCoast);             // metres from the shore (out to sea above 0), how gentle the shore is, how open the sea is
float4 _GSea;                   // sea level in the world, 0 off / 1 simple / 2 full, height of the waves, seconds between them
float3 CoastAt(float2 xz) { float2 u = (xz - _GLand.xy) / _GLand.z, o = abs(u - .5) - .5; float3 c = SAMPLE_TEXTURE2D_LOD(_GCoast, sampler_LinearClamp, u, 0).rgb; c.x = lerp(c.x, 90, saturate(max(o.x, o.y) * _GLand.z / 30)); return c; }
struct Surf { float s; float k; float big; };      // seconds since the last crest passed (below 0: the next is on its way), which wave, how big it is here
// Waves slow down in shallow water, so the crests lie closer together the nearer they are to land
Surf SurfAt(float2 xz, float d)
{
    Surf o; float late = 2.6 * sqrt(max(d, 0)) + (Noise(xz * .016) - .5) * 6 + (Noise(xz * .07 + 9) - .5) * 1.5, ph = (_Time.y + late) / _GSea.w; o.k = floor(ph + .35); o.s = (ph - o.k) * _GSea.w;
    float set = .5 + .5 * sin(o.k * .9), run = Noise(xz * .022 + o.k * 13.7); o.big = saturate(.3 + .35 * set + (run - .4) * 1.1); return o;
}
float SurfSize(float d, float gentle) { return smoothstep(44, lerp(8, 20, gentle), d) * lerp(1, lerp(.3, 1, smoothstep(1, 15, d)), gentle); }
// Height of the wave, and how fast it changes with time: a steep front and a long back
float2 SurfShape(float s) { float w = s < 0 ? .5 : 1.25, e = exp(-s * s / (w * w)); return float2(e, -2 * s / (w * w) * e); }
// How far up a beach the water has run by now, in metres from the still waterline; back = 1 when it runs back down
float SwashAt(Surf w, float3 c, out half back) { float u = saturate(w.s / (_GSea.w * .62)); back = smoothstep(.35, .6, u); float up = sin(pow(u, .62) * PI); return up * (1.2 + 5.2 * w.big) * _GSea.z * c.y * c.y * c.z; }
#endif
