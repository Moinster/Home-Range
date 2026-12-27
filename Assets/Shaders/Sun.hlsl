// The sun as it reaches a spot: shadows of things nearby, and of the clouds that drift over (Clouds.cs).
#ifndef HOMERANGE_SUN
#define HOMERANGE_SUN
TEXTURE2D(_ACover); float4 _ACoverAt, _ACoverGo;        // corner of the map of clouds x, y, 1 / its width, how dark a cloud's shadow is; where a spot on the ground finds the cloud between it and the sun x, y, clouds to a metre
half CloudShade(float3 ws) { [branch] if (_ACoverAt.w <= 0) return 1; return 1 - _ACoverAt.w * smoothstep(.12, .62, SAMPLE_TEXTURE2D_LOD(_ACover, sampler_LinearClamp, (ws.xz * _ACoverGo.z + _ACoverGo.xy - _ACoverAt.xy) * _ACoverAt.z, .7).r); }
Light SunAt(float3 ws) { Light l = GetMainLight(TransformWorldToShadowCoord(ws)); l.color *= CloudShade(ws); return l; }
#endif
