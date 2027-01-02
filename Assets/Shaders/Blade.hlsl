// What blades of grass share: the ones around the camera (Grass.shader) and the bunches of tall grass farther out (Straw.shader). Alike in colour, light and wind, so nobody sees where one ends and the other begins.
#ifndef HOMERANGE_BLADE
#define HOMERANGE_BLADE
#include "Ground.hlsl"
#include "Ultra.hlsl"
#include "Gust.hlsl"
float4 _GBlade[KINDS];      // height, width (metres), share of blades that grow, how far they lean
struct V { float4 cs : SV_POSITION; centroid float3 ws : TEXCOORD0; centroid half3 c : TEXCOORD1; centroid half3 n : TEXCOORD2; centroid half3 tFog : TEXCOORD3; };      // centroid: a far blade is thinner than a pixel, and its colour must be read on the blade. Read in the middle of the pixel it ran far past the tip and lit up as a dot or an orb
// The colour of a blade t of the way up (0 root, 1 tip); r = two numbers of its own
half3 BladeColor(int k, float2 xz, half t, float2 r)
{
    half3 c = KindColor(k, xz, 0); c *= .78h + .5h * (half)frac(r.x * 7.7 + r.y * 3.1); if (k == 0 || k == 4 || k == 10) c = lerp(c, c * half3(1.7, 1.2, .8), step(.93, frac(r.y * 13.7))); if (k == 11) c = lerp(c * half3(.55, .9, .5), c * half3(1.3, 1.15, 1), smoothstep(.1, .8, t));
    bool cut = k == 1 || k == 5 || k == 9 || k == 10; return c * (cut ? lerp(.62h, 1.42h, t) : lerp(.42h, 1.7h, t)) * lerp(1, half3(1.06, 1, .86), t);
}
half4 Frag(V i) : SV_Target
{
    Light l = SunAt(i.ws); half3 n = normalize(i.n), v = GetWorldSpaceNormalizeViewDir(i.ws); half thru = pow(saturate(dot(-v, l.direction)), 5) * i.tFog.x;
    [branch] if (_Ultra > .5)
    {
        // Every blade is a small trough: it catches the light on one side, shines a little, and glows when the sun is behind it. Deep in the turf the sky is hidden
        half shade = Canopy(i.ws.xz), t = i.tFog.x, s = l.shadowAttenuation * lerp(1, Contact(i.cs), .7h); half3 right = normalize(cross(half3(0, 1, 0), v)), b = normalize(n + right * i.tFog.z * .45h), hv = normalize(l.direction + v); half sky = lerp(.55h, 1, t) * (1 - .62h * shade);
        half3 u = i.c * (l.color * s * (saturate(dot(b, l.direction) * .85h + .15h) + thru * half3(1.05, 1, .45)) + SampleSH(n) * sky + Bounce(half3(0, 0, 1), l, shade) * .5h) + l.color * s * pow(saturate(dot(b, hv)), 28) * t * .055h; return half4(MixFog(u, i.tFog.y), 1);
    }
    half3 c = i.c * (l.color * l.shadowAttenuation * (saturate(dot(n, l.direction) * .85h + .15h) + thru * .8h) + SampleSH(n)); return half4(MixFog(c, i.tFog.y), 1);
}
#endif
