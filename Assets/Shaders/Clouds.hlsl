// The clouds as one map, for the sky (Sky.shader) and for everything made from it (Clouds.shader).
#ifndef HOMERANGE_CLOUDS
#define HOMERANGE_CLOUDS
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
float4 _Zenith, _Horizon, _Glow, _SunDir, _SunCol, _CloudLit, _CloudDark, _Cloud, _CloudSee;     // _Cloud: cover, softness, drift x, drift z; _CloudSee: where the eye stands x, z, clouds to a metre, how far the clouds have changed shape
float H(float2 p) { float3 q = frac(float3(p.xyx) * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * f * (f * (f * 6 - 15) + 10); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + 1), f.x), f.y); }
float Fbm(float2 p, int n) { float s = 0, a = .5; for (int i = 0; i < n; i++) { s += a * N(p); p = float2(p.x * 1.62 - p.y * 1.21, p.x * 1.21 + p.y * 1.62); a *= .5; } return s; }
float Dense(float2 p, int n) { float big = Fbm(p * .55 + 7 + _CloudSee.w * float2(.7, -.4), 3), s = Fbm(p + big * .9, n); return smoothstep(1 - _Cloud.x, 1 - _Cloud.x + _Cloud.y, s * .75 + big * .45); }
float2 Over(float3 d) { return d.xz / (d.y + .13) * 1.5; }
#endif
