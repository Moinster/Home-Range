// What a smooth surface mirrors: the picture taken at the nearest building (WindowLight), or only sky and grass where there is none.
#ifndef HOMERANGE_GLASS
#define HOMERANGE_GLASS
TEXTURECUBE_ARRAY(_GlassSky); SAMPLER(sampler_GlassSky); float4 _GlassAt[16]; float _GlassCount;        // _GlassAt.w: 1 = its picture is ready
TEXTURECUBE(_WSky); SAMPLER(sampler_WSky);
half3 InGlass(float3 ws, float3 r, half rough)
{
    half3 up = min(SAMPLE_TEXTURECUBE_LOD(_WSky, sampler_WSky, float3(r.x, abs(r.y) + .02, r.z), 1.5 + rough * 6).rgb, 3), turf = half3(.07, .10, .035) * (SampleSH(half3(0, 1, 0)) + _MainLightColor.rgb * saturate(_MainLightPosition.y)); half3 c = lerp(turf, up, smoothstep(-.05, .06, r.y));
    int best = -1; float near = 130; for (int i = 0; i < (int)_GlassCount; i++) { float d = distance(ws.xz, _GlassAt[i].xz); if (_GlassAt[i].w > .5 && d < near) { near = d; best = i; } }
    [branch] if (best >= 0) { float3 way = (ws - _GlassAt[best].xyz) + r * 60; c = lerp(c, min(SAMPLE_TEXTURECUBE_ARRAY_LOD(_GlassSky, sampler_GlassSky, way, best, rough * 7).rgb, 4), smoothstep(130, 95, near)); } return c;       // as if everything stood 60 m away
}
#endif
