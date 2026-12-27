// The map of clouds and the picture of thick clouds that Clouds.cs draws.
Shader "HomeRange/Clouds"
{
    SubShader
    {
        Cull Off ZWrite Off
        HLSLINCLUDE
        #pragma target 4.5
        #include "Clouds.hlsl"
        float4 _To;         // 1 / pixels of the picture that is drawn
        float4 Full(uint id : SV_VertexID) : SV_POSITION { return float4(float2((id << 1) & 2, id & 2) * 2 - 1, 0, 1); }       // the place in the picture comes from the pixel itself
        ENDHLSL
        Pass
        {
            // The map of clouds, for the shadows and for the thick clouds
            Name "Cover" ZTest Always
            HLSLPROGRAM
            #pragma vertex Full
            #pragma fragment Frag
            float4 _CoverAt;
            float4 Frag(float4 cs : SV_POSITION) : SV_Target { return Dense(_CoverAt.xy + cs.xy * _To.x / _CoverAt.z, 5); }
            ENDHLSL
        }
        Pass
        {
            // Thick clouds over the whole sky, seen from where the eye stands: flat below, heaped up where the map is dense, frayed at the edges
            Name "Dome" ZTest Always
            HLSLPROGRAM
            #pragma vertex Full
            #pragma fragment Frag
            TEXTURE2D(_Cover); float4 _CoverAt, _DomeHow; TEXTURE3D(_GStone); SAMPLER(sampler_GStone);     // _DomeHow: steps, how thick against how high, noise
            float Map(float2 p, float lod) { return SAMPLE_TEXTURE2D_LOD(_Cover, sampler_LinearClamp, (p - _CoverAt.xy) * _CoverAt.z, lod).r; }
            float Heap(float2 p, float h, float far, bool fine)
            {
                float m = Map(p, fine ? 0 : 1.5), body = min(m * 1.25 - h * 1.05, h * 7); [branch] if (body <= 0) return 0; if (!fine) return saturate(body * 2.2);
// Lumps with creases between them, large to small, eat into the edges
                float3 q = float3(p * .5, h * .26 + _CloudSee.w * .5); float3 n = abs(float3(SAMPLE_TEXTURE3D_LOD(_GStone, sampler_GStone, q, far * .5).a, SAMPLE_TEXTURE3D_LOD(_GStone, sampler_GStone, q * 2.7 + .37, far * .7).a, SAMPLE_TEXTURE3D_LOD(_GStone, sampler_GStone, q * 7.6 + .71, far).a) * 2 - 1); float fray = saturate(dot(n, float3(1.15, .85, .55)));
                return saturate((body - (1 - fray) * .6 * (1 - saturate(body) * .5)) * 4.5);
            }
            float4 Frag(float4 cs : SV_POSITION) : SV_Target
            {
                float2 u = cs.xy * _To.x * 2 - 1; float r = dot(u, u); if (r > 1.02) return float4(0, 0, 0, 1); float3 d = float3(2 * u.x, 1 - r, 2 * u.y) / (1 + r); d.y = max(d.y, .004); float3 s = _SunDir.xyz;
                int n = (int)_DomeHow.x; float2 o = Over(d), at = _CloudSee.xy * _CloudSee.z + _Cloud.zw; float run = _DomeHow.y / (d.y + .13), far = saturate(length(o) * .12 - .3) * 3, m = dot(d, s), seen = 1; float3 sum = 0;
                float2 to = s.xz / max(s.y + .13, .12) * 1.5 * _DomeHow.y; float jit = frac(InterleavedGradientNoise(cs.xy, 0) + _DomeHow.z), g = .55, phase = .5 + .22 * (1 - g * g) / pow(1 + g * g - 2 * g * m, 1.5), rim = pow(saturate(m), 24);
                for (int k = 0; k < n; k++)
                {
                    float h = (k + jit) / n; float2 p = at + o * (1 + h * _DomeHow.y); float a = Heap(p, h, far, true); if (a <= .004) continue;
                    float deep = 0; for (int j = 1; j <= 4; j++) { float f = j * j * .045; deep += Heap(p + to * f, h + f, 0, false) * (j * 2 - 1) * .045; }
                    float lit = exp(-deep * 9) * .72 + exp(-deep * 2.2) * .28; lit *= lerp(.55, 1, saturate(a * 1.5 + h)); float3 c = lerp(_CloudDark.rgb * lerp(.78, 1.12, h), _CloudLit.rgb, saturate(lit * phase * 1.6)) + _SunCol.rgb * _SunCol.a * rim * exp(-deep * 5) * .8;
                    float t = exp(-a * run * 5.5 / n / _DomeHow.y); sum += seen * (1 - t) * c; seen *= t; if (seen < .01) break;
                }
                return float4(sum, seen);
            }
            ENDHLSL
        }
    }
}
