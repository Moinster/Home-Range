// Sand, turf, water and dust thrown up by a shot, and the marks it leaves. Vertex colour, lit simply; _Soft: 0 = solid crumbs, 1 = haze.
Shader "HomeRange/Spray"
{
    Properties { _Soft("Soft", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" } Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off Offset -1, -1
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial) half _Soft; CBUFFER_END
            struct A { float3 pos : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; }; struct V { float4 cs : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };
            V Vert(A i) { V o; o.cs = TransformObjectToHClip(i.pos); Light l = GetMainLight(); o.c = half4(i.c.rgb * (l.color * .55h + SampleSH(half3(0, 1, 0))), i.c.a); o.uv = i.uv * 2 - 1; o.fog = ComputeFogFactor(o.cs.z); return o; }
            half4 Frag(V i) : SV_Target
            {
                float a = atan2(i.uv.y, i.uv.x), r = length(i.uv) * (1 + (1 - _Soft) * (.09 * sin(a * 5 + i.c.r * 40) + .07 * sin(a * 9 + 1))); half k = lerp(smoothstep(1, .72, r), pow(saturate(1 - r), 1.5), _Soft);
                clip(k - .01); return half4(MixFog(i.c.rgb, i.fog), i.c.a * k);
            }
            ENDHLSL
        }
    }
}
