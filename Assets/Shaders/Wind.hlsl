// How trees and plants give in the wind. Wood (Bark.shader) and leaves (Foliage.shader) are moved by the same function, in every pass, so leaves stay on their twigs and shadows on their trees.
#ifndef HOMERANGE_WIND
#define HOMERANGE_WIND
#ifndef HOMERANGE_GROUND
float4 _GWind;       // which way the air moves (x, z), strength 0-1, wetness 0-1
#endif
#include "Gust.hlsl"
// Small plants: soft = how far they give (0 = not a small plant). Roots stay, and the higher a part the farther it goes, in the gusts that run through the grass around it. up = metres above the ground. A bush moves a little later on its far side.
float3 Small(float3 w, float3 foot, float up, float soft)
{
    up = max(up, 0); float2 own = w.xz - foot.xz; float k = soft * .9 * up * up / (up + .35), id = frac(dot(foot.xz, float2(.371, .617))); float2 d = _GWind.xy * min(k * Gusting(foot.xz + own * .6, id * .3, id * 6.28 + dot(own, float2(1.1, .8))), up * .75);
    float f = sin(_Time.y * 4.3 + w.x * 1.7 + w.y * 2.3) * .5 + sin(_Time.y * 6.1 + w.z * 2.1) * .3; d += float2(f, -f) * .012 * saturate(up) * (.3 + _GWind.z) * saturate(soft * 8); return float3(w.x + d.x, w.y - dot(d, d) * .5 / max(up, .1), w.z + d.y);
}
// The older way, by height alone: for models without a second UV (small plants, designers' own trees) and for the pictures of far trees. Wood and leaves at the same height move alike.
float2 SwayByHeight(float3 w, float up) { float g = sin(_Time.y * .9 + dot(w.xz, _GWind.xy) * -.06) * .5 + .6, f = sin(_Time.y * 4.3 + w.x * 1.7 + w.y * 2.3) * .5 + sin(_Time.y * 6.1 + w.z * 2.1) * .3; return _GWind.xy * _GWind.z * saturate(up * .08) * (g * .30 + f * .07) + float2(f, -f) * .012 * saturate(up) * (.3 + _GWind.z); }
// give: the second UV, from tools/treebend.py. x = 1 + how far this place goes with the wind (0 foot of the trunk, 1 tips), y = how much it flutters (leaves only). 0 = the model has none.
// foot: where the tree stands. The whole tree leans by that, so every level of detail leans alike.
float3 Windy(float3 w, float3 foot, float up, float2 give, float soft)
{
    if (soft > .001) return Small(w, foot, w.y - foot.y, soft);
    if (give.x < .5) { w.xz += SwayByHeight(w, up); return w; }
    float k = saturate(give.x - 1), t = _Time.y, s = _GWind.z, far = dot(foot.xz, _GWind.xy) * -.06; float2 d = _GWind.xy, x = float2(-d.y, d.x);
    float lean = s * k * (.24 + .19 * sin(t * .9 + far) + .05 * sin(t * 2.3 + far * 2)), q = dot(w, float3(.31, .23, .37));          // the gusts; then boughs on their own, each part of the crown a little later than the next
    float limb = k * k * (.02 + s * .075); w.xz += d * (lean + limb * sin(t * 1.9 + q)) + x * limb * .7 * sin(t * 1.5 + q * 1.3 + 2); w.y += limb * .5 * sin(t * 2.1 + q * 1.1 + 4);
    float f = sin(t * 4.3 + w.x * 1.7 + w.y * 2.3) * .5 + sin(t * 6.1 + w.z * 2.1) * .3; w.xz += (d * s * .06 + float2(.012, -.012) * (.3 + s)) * (f * give.y); return w;
}
#endif
