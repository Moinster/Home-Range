// What every piece of ground looks like, shared by the terrain and the grass standing on it, so the two always match.
#ifndef HOMERANGE_GROUND
#define HOMERANGE_GROUND
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Sun.hlsl"
// Kinds: 0 rough, 1 fairway (straight stripes), 2 green, 3 sand, 4 woodland, 5 fringe, 6 fairway light, 7 fairway dark, 8 path, 9 tee, 10 first cut, 11 tall grass, 12 water, 13 rock, 14 beach, 15 sea, 16 surf, 17 lawn, 18 road, 19 sidewalk
#define KINDS 20
Texture2D<float> _GId; TEXTURE2D(_GEdge); SAMPLER(sampler_GEdge); TEXTURE2D(_GMown); SAMPLER(sampler_GMown); TEXTURE2D(_GLight); TEXTURE2D(_GShore); TEXTURE2D(_GHeight); SAMPLER(sampler_GHeight);
float4 _GLand;                  // west edge, south edge, size, stripe width (metres)
float4 _GTall;                  // lowest height, height range, pixels of the height map, pixels of the kind map
float4 _GColor[KINDS];          // plain colour of each kind; a = how patchy it grows
float _GStraight;               // 1 = the fairway has straight stripes instead of drawn ones
float4 _GWind;                  // which way the air moves (x, z), strength 0-1, wetness 0-1

float Hash(float2 p) { float3 q = frac(float3(p.xyx) * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float Noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y); }
int KindPixel(int2 p) { return (int)(_GId.Load(int3(clamp(p, 0, (int)_GTall.w - 1), 0)) * 255 + .5); }
// How far inside a bunker (x), a path (y) and a tee (z) this spot is, in metres; outside is below 0. Known up to four map squares from the edge
float3 EdgeAt(float2 xz) { return (SAMPLE_TEXTURE2D_LOD(_GEdge, sampler_GEdge, (xz - _GLand.xy) / _GLand.z, 0).rgb - .5) * 8 * _GLand.z / _GTall.w; }
// The same for the cuts of grass, each with everything inside it: green (x), fringe (y), fairway (z), first cut (w)
float4 MownAt(float2 xz) { return (SAMPLE_TEXTURE2D_LOD(_GMown, sampler_GMown, (xz - _GLand.xy) / _GLand.z, 0) - .5) * 8 * _GLand.z / _GTall.w; }
// How far inside the water this spot is (x), and whether that water is the sea (y: .5) or its surf (y: 1)
float2 ShoreAt(float2 xz) { float rim = 5 / _GTall.w; float2 past = abs((xz - _GLand.xy) / _GLand.z - .5); if (max(past.x, past.y) > .5005) return float2(8, .5); float2 s = SAMPLE_TEXTURE2D_LOD(_GShore, sampler_LinearClamp, clamp((xz - _GLand.xy) / _GLand.z, rim, 1 - rim), 0).rg; return float2((s.x - .5) * 8 * _GLand.z / _GTall.w, s.y); }
int KindAt(float2 xz) { if (ShoreAt(xz).x > -.04) return 12; float3 e = EdgeAt(xz); if (e.x > 0) return 3; if (e.y > 0) return 8; if (e.z > 0) return 9; float4 m = MownAt(xz); if (m.x > 0) return 2; if (m.y > 0) return 5; if (m.z > 0) return 1; if (m.w > 0) return 10; return KindPixel((int2)floor((xz - _GLand.xy) / _GLand.z * _GTall.w)); }
float HeightAt(float2 xz) { float2 u = ((xz - _GLand.xy) / _GLand.z * (_GTall.z - 1) + .5) / _GTall.z; return SAMPLE_TEXTURE2D_LOD(_GHeight, sampler_GHeight, u, 0).r * _GTall.y + _GTall.x; }
float3 NormalAt(float2 xz, float d = .6) { return normalize(float3(HeightAt(xz - float2(d, 0)) - HeightAt(xz + float2(d, 0)), 2 * d, HeightAt(xz - float2(0, d)) - HeightAt(xz + float2(0, d)))); }
// Slow changes over the course: greener and drier patches
half3 Patchy(half3 c, half much, float2 xz)
{
    half a = Noise(xz * .045) * .6 + Noise(xz * .16 + 40) * .4, b = Noise(xz * .021 + 90);
    c *= 1 + (a - .5h) * .7h * much; return lerp(c, dot(c, half3(.3, .6, .1)) * half3(1.35, 1.12, .42), saturate(b * 1.7h - .85h) * .38h * much);
}
// Rock. The map says where it can show, and how far it is to the lip above and the foot below; a cube of noise, the same from every side, does the rest
TEXTURE2D(_GCliff); TEXTURE3D(_GStone); SAMPLER(sampler_GStone);
half4 Grain(float3 p, float size, float foot) { half4 g = SAMPLE_TEXTURE3D_LOD(_GStone, sampler_GStone, p / size, log2(max(foot * 64 / size, 1))); g.rgb = g.rgb * 2 - 1; return g; }
// How much this spot is rock, 0-1. Grass holds on longest just below the lip, on ledges and in cracks. c = the map here: metres up to the lip (y) and down to the foot (z), sea close by (w); edge = how far past the line between the two
half RockAt(float3 p, float foot, out float4 c, out half edge)
{
    c = SAMPLE_TEXTURE2D_LOD(_GCliff, sampler_LinearClamp, ((p.xz - _GLand.xy) / _GLand.z * (_GTall.z - 1) + .5) / _GTall.z, 0); c.yz *= 24; edge = -1; [branch] if (c.x < .16) return 0;
    half big = Grain(p, 31, foot).a, mid = Grain(p, 7.3, foot).a, tall = c.y + c.z, hold = smoothstep(3, 6, tall) * smoothstep(.45, .05, c.y / max(tall, .1)); half t = c.x + (big - .5h) * .5h + (mid - .5h) * .42h - hold * .16h * saturate(mid * 2); float soft = .02 + foot * .04; edge = t - .5h; return smoothstep(.5 - soft, .5 + soft, t);
}
// Weathered stone: upright ribs with dark gullies on a wall, blocks and cracks everywhere. Warm where rain and roots reach it, grey and dark toward the foot
half3 Stone(float3 p, half3 n, float4 c, float foot, out half3 bend)
{
    half wall = smoothstep(.86h, .5h, n.y); half4 w = Grain(p, 47, foot); float3 q = p + w.rgb * 1.6; q.y *= lerp(1, .17, wall); half4 a = Grain(q, 26, foot), b = Grain(q + 5, 8.5, foot), d = Grain(p + 9, 3.4, foot), e = Grain(p, .9, foot);
    half gully = smoothstep(.62h, .30h, a.a), joint = 1 - smoothstep(.0h, .07h, abs(b.a - .5h)), crack = (1 - smoothstep(.0h, .05h, abs(d.a - .5h))) * saturate(1.5 - foot * 6), bed = Grain(float3(p.x * .12, p.y + w.a * 3, p.z * .12), 11, foot).a;
    half tone = a.a * .30h + b.a * .28h + d.a * .22h + bed * .20h; half3 s = _GColor[13].rgb; half lum = dot(s, half3(.3, .6, .1)), deep = saturate(c.z > 23 ? 0 : 1 - c.z / max(3, (c.y + c.z) * .55)), high = 1 - saturate(c.y / max(2, (c.y + c.z) * .6)); 
    s = lerp(s, s * half3(1.22, .98, .70), saturate(high * .7h + bed * .5h - .2h) * lerp(.45h, 1, c.w)); s = lerp(s, lum * half3(.60, .60, .60), deep * lerp(.35h, .85h, c.w)); s *= .42h + 1.16h * smoothstep(.22h, .78h, tone); s = lerp(s, s * half3(.80, .92, .74), smoothstep(.55h, .8h, w.a) * .5h);
    s *= (1 - gully * .55h * wall) * (1 - joint * .30h) * (1 - crack * .32h) * lerp(1, .74h + e.a * .52h, saturate(1.4 - foot * 9));
    half3 up = half3(1, lerp(1, .17h, wall), 1); bend = -(a.rgb * up * 1.15h * wall + b.rgb * up * .95h + d.rgb * .75h + e.rgb * .5h * saturate(1.4 - foot * 9)); bend -= n * dot(bend, n); return s;
}
// Grains of sand and drops of water that catch the sun one at a time: each has a place and a tilt of its own, so they light up and go out as you move. Farther away fewer, larger ones stand for many
float _GDew;                    // how wet the turf is: 1 at sunrise and in rain, less later in the day
half Glints(float2 p, half3 n, half3 hv, float foot, float size, half share, half tilt)
{
    float lod = max(0, log2(max(foot * 1.5 / size, 1e-4))), a = floor(lod); half o = 0; [unroll] for (int k = 0; k < 2; k++)
    {
        float s = size * exp2(a + k); float2 q = p / s, c = floor(q); float h = Hash(c + (a + k) * 17.3), g = Hash(c + 71.7 + (a + k) * 5.1), e = Hash(c * 1.31 + 23.9); if (h > share) continue; half3 m = normalize(n + tilt * half3(g * 2 - 1, 0, e * 2 - 1)); float2 d = frac(q) - .5 - (float2(g, e) - .5) * .4;
        o += smoothstep(.955h, .998h, dot(m, hv)) * smoothstep(.32, .12, length(d)) * (k ? lod - a : 1 - (lod - a));
    }
    return o * saturate(1.15 - lod * .3);      // gone before a grain is much smaller than a pixel, where it would only flicker
}
// A glint has the colour of the sun but never more than top of light, so the glow of the camera can't blow one pixel up into an orb
half3 Glint(half3 sun, half g, half top) { return sun / max(1, max(sun.r, max(sun.g, sun.b))) * min(g, top); }
half Stripe(float x, float w, float soft) { return smoothstep(-soft, soft, abs(frac(x / (2 * w)) * 2 - 1) - .5); }
half3 KindColor(int k, float2 xz, float foot)
{
    half3 c = _GColor[k].rgb;
    if (k == 1)
    {
        half s; if (_GStraight > .5) s = Stripe(xz.x - _GLand.w * .5, _GLand.w, .04 + foot * .2); else { float d = (SAMPLE_TEXTURE2D_LOD(_GLight, sampler_GMown, (xz - _GLand.xy) / _GLand.z, 0).r - .5) * 8 * _GLand.z / _GTall.w, w = .05 + foot * .6; s = smoothstep(-w, w, d); }
        c = lerp(_GColor[7].rgb, _GColor[6].rgb, s);
    }
    bool turf = k < 3 || k == 5 || k == 9 || k == 10 || k == 17;
    if (turf) { float2 q = float2(xz.x * .74 + xz.y * .67, xz.y * .74 - xz.x * .67); half t = Noise(q * .83 + 11) * .55h + Noise(xz * .31 + 70) * .45h - .5h; if (k == 2) c *= 1 + (Noise(q * 7.3) * .6h + Noise(xz * 17) * .4h - .5h) * .16h * saturate(1.3 - foot * 14); c *= 1 + t * half3(.26, .15, -.10) * (k == 2 ? .6h : 1) * saturate(1.5 - foot * .5); }      // some plants are bluer, some more yellow
    float2 r = float2(xz.x * .82 + xz.y * .57, xz.y * .82 - xz.x * .57); half near = saturate(1.5 - foot * 1.1); float2 look = xz - _WorldSpaceCameraPos.xz; look /= length(look) + 2;
    // Mown grass leans the way the mower went: it shines when it leans away from you and is dark when it leans toward you
    if (k == 2) c *= 1 + near * ((Stripe(r.x, .55, .05 + foot * .5) * 2 - 1) * (.02h + .085h * (half)dot(look, float2(-.57, .82))) + (Stripe(r.y, .55, .05 + foot * .5) * 2 - 1) * (.02h + .085h * (half)dot(look, float2(.82, .57)))); if (k == 9) { float a = SAMPLE_TEXTURE2D_LOD(_GEdge, sampler_GEdge, (xz - _GLand.xy) / _GLand.z, 0).a * PI; c *= 1 + saturate(1.4 - foot * .8) * .16h * (Stripe(xz.x * cos(a) - xz.y * sin(a), 1.1, .05 + foot * .4) - .5h); }      // mown along the box
    return Patchy(c, _GColor[k].a, xz) * (1 - .3h * _GWind.w);
}
half3 GroundLight(half3 c, half3 n, float3 ws, half ao, half shine)
{
    Light l = SunAt(ws); half3 v = GetWorldSpaceNormalizeViewDir(ws), hv = normalize(l.direction + v);
    half s = l.shadowAttenuation, d = saturate(dot(n, l.direction) * .85h + .15h), sp = pow(saturate(dot(n, hv)), lerp(18, 90, shine)) * shine * d;
    half rim = pow(1 - saturate(dot(n, v)), 5) * shine;
    return (c * l.color * s * d + l.color * s * sp * .5h) * lerp(1, ao, .4h) + c * SampleSH(n) * ao + SampleSH(half3(0, 1, 0)) * rim * .12h;
}
#endif
