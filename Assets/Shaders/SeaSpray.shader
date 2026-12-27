// Water thrown up where waves run into rock. Every puff waits at its spot; the vertex shader moves it when the crest arrives.
Shader "HomeRange/SeaSpray"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-30" "RenderType"="Transparent" } Blend One OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Ground.hlsl"
            #include "Coast.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float _WFull; struct A { float3 pos : POSITION; float3 n : NORMAL; float4 uv : TEXCOORD0; float4 seed : TEXCOORD1; };
            struct V { float4 cs : SV_POSITION; half4 c : COLOR; float4 uv : TEXCOORD0; half fog : TEXCOORD1; float up : TEXCOORD2; };
            V Vert(A i)
            {
                V o = (V)0; o.cs = float4(2, 2, 2, 1); float away = distance(i.pos, _WorldSpaceCameraPos); if (_GSea.y < 1.5 || away > 260) return o;
                Surf w = SurfAt(i.pos.xz, 0); float hit = w.big * i.n.y * _GSea.z, force = smoothstep(.3, .85, hit + (i.seed.w - .5) * .12); if (force <= .02 || i.uv.z > force * 1.1 + .1) return o;
                float mist = step(.6, i.seed.z), life = lerp(1.25, 2.1, mist) * (.75 + .5 * i.seed.y), a = w.s + .12 - i.seed.x * .3; if (a <= 0 || a > life) return o; float t = a / life;
                float3 side = float3(-i.n.z, 0, i.n.x), v = side * (i.seed.x - .5) * 3.4 + float3(i.n.x, 0, i.n.z) * (i.seed.y * 1.8 - .5) + float3(0, 2.4 + 5.2 * force * (.35 + .65 * i.seed.y), 0); float drag = (1 - exp(-a * 1.1)) / 1.1;
                float3 p = i.pos + side * (i.seed.y - .5) * 2.4 + v * drag + float3(0, -4.2 * a * a * lerp(1, .45, mist), 0) + float3(_GWind.x, 0, _GWind.y) * _GWind.z * 5 * a * a * (.4 + mist); float size = lerp(.35, 1.15, mist) * (.6 + force) * (.55 + 1.3 * t);
                float3 vs = TransformWorldToView(p); float turn = i.seed.z * 6.28 + a * (i.seed.x - .5) * 2, sn, cn; sincos(turn, sn, cn); float2 q = float2(i.uv.x * cn - i.uv.y * sn, i.uv.x * sn + i.uv.y * cn) * size; q.y *= 1.25; vs.xy += q; o.up = mul(UNITY_MATRIX_I_V, float4(vs, 1)).y - i.pos.y; o.cs = TransformWViewToHClip(vs);
                Light l = GetMainLight(); half3 view = normalize(_WorldSpaceCameraPos - p); half through = pow(saturate(dot(-view, l.direction)), 6) * .8h; o.c.rgb = half3(.80, .84, .86) * (SampleSH(half3(0, 1, 0)) + l.color * (.42h + through)); o.c.a = smoothstep(0, .12, t) * pow(1 - t, 1.3) * lerp(.58h, .27h, mist) * saturate((260 - away) / 60) * saturate(away * .12 - .3); o.uv = float4(i.uv.xy, i.seed.x * 31 + t * .6, -vs.z); o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float r = length(i.uv.xy); half n = Noise(i.uv.xy * 2.6 + i.uv.z) * .6h + Noise(i.uv.xy * 7 - i.uv.z * 2) * .4h, a = smoothstep(1, .15, r + (n - .5h) * .9h) * (.45h + .75h * n) * i.c.a * smoothstep(-.1, 1.1, i.up);
                if (_WFull > .5) a *= saturate((LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, GetNormalizedScreenSpaceUV(i.cs), 0).r, _ZBufferParams) - i.uv.w) * 1.6 + .25); clip(a - .004); return half4(MixFog(i.c.rgb, i.fog) * a, a);
            }
            ENDHLSL
        }
    }
}
