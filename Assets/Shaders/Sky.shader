// A drawn sky for every hour and weather: colour from horizon to zenith, the sun, and drifting clouds lit from the sun's side.
// Only one pass here: Unity draws every pass of a sky over the whole picture.
// The clouds are one map seen from below (Dense). The sky, the shadows on the ground and the thick clouds of the better graphics levels all come from it, so they always belong together.
Shader "HomeRange/Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" } Cull Off ZWrite Off
        HLSLINCLUDE
        #pragma target 4.5
        #include "Clouds.hlsl"
        ENDHLSL
        Pass
        {
            Name "Sky"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_DomeA); TEXTURE2D(_DomeB); float4 _Dome;       // 1 = there are thick clouds, how far from picture A to B
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            V Vert(float4 p : POSITION) { V o; o.cs = TransformObjectToHClip(p.xyz); o.d = p.xyz; return o; }
            float4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.d), s = _SunDir.xyz; float up = saturate(d.y), m = dot(d, s); float3 c = lerp(_Horizon.rgb, _Zenith.rgb, 1 - pow(1 - up, 3.2));
                c = lerp(c, _Glow.rgb, _Glow.a * pow(saturate(m * .5 + .5), 5) * pow(1 - up, 3)); float open = 1;
                [branch] if (_Dome.x > .5)
                {
                    if (d.y > .008) { float2 u = d.xz / (1 + d.y) * .5 + .5; float4 k = lerp(SAMPLE_TEXTURE2D_LOD(_DomeA, sampler_LinearClamp, u, 0), SAMPLE_TEXTURE2D_LOD(_DomeB, sampler_LinearClamp, u, 0), _Dome.y); float haze = exp(-d.y * 9), a = 1 - k.a; k.rgb = lerp(k.rgb, c * a, haze * .8); float f = (1 - haze * .4) * smoothstep(.008, .04, d.y); c = lerp(c, c * k.a + k.rgb, f); open = 1 - a * f; }
                }
                else if (d.y > .008)
                {
                    float2 p = Over(d) + _CloudSee.xy * _CloudSee.z + _Cloud.zw; float a = Dense(p, 6);
                    if (a > .003)
                    {
                        float2 to = s.xz / max(length(s.xz), .05); float thick = Dense(p + to * .16, 4) * .6 + Dense(p + to * .38, 3) * .4, lit = exp(-thick * 1.9) * .75 + .25 * (1 - a); float edge = pow(saturate(m), 24) * (1 - a * .8);
                        float3 k = lerp(_CloudDark.rgb, _CloudLit.rgb, saturate(lit)) + _SunCol.rgb * edge * .7; float haze = exp(-d.y * 9); k = lerp(k, c, haze * .85); a *= 1 - haze * .5; c = lerp(c, k, a); open = 1 - a;
                    }
                }
                c += _SunCol.rgb * _SunCol.a * open * (smoothstep(.99985, .99995, m) * 14 + pow(saturate(m), 900) * 1.2 + pow(saturate(m), 60) * .12); return float4(c, 1);
            }
            ENDHLSL
        }
    }
}
