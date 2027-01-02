// Gusts that travel over the land. Grass and small plants bend to the same ones, so a gust can be seen running through both.
#ifndef HOMERANGE_GUST
#define HOMERANGE_GUST
#ifndef HOMERANGE_GROUND
float Hash(float2 p) { float3 q = frac(float3(p.xyx) * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float Noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y); }
#endif
// How hard the wind leans on this spot now: 0 in calm air, a little over 1 in a strong gust. own, turn: numbers of the blade, for its own trembling
float Gusting(float2 xz, float own, float turn) { float s = _GWind.z; return s * (.25 + 1.1 * Noise(xz * .12 - _GWind.xy * _Time.y * (1.2 + 5 * s))) + s * .12 * sin(_Time.y * (5 + 6 * own) + turn * 3); }
#endif
