// Rain: one mesh of short streaks that wraps around the camera.
Shader "HomeRange/Rain"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" "RenderType"="Transparent" } Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Fall, _Drop;       // speed in metres a second; colour
            struct A { float3 pos : POSITION; float2 uv : TEXCOORD0; }; struct V { float4 cs : SV_POSITION; half a : TEXCOORD0; };
            V Vert(A i)
            {
                const float3 box = float3(26, 14, 26); V o; float3 cam = _WorldSpaceCameraPos, p = frac(i.pos + _Fall.xyz * _Time.y / box - cam / box) * box - box * .5 + cam; float3 along = normalize(_Fall.xyz), v = p - cam; float d = length(v);
                float3 side = normalize(cross(along, v)); p += side * i.uv.x * (.0022 + d * .00035) + along * i.uv.y * .42; o.cs = TransformWorldToHClip(p); o.a = saturate(d * .5 - .4) * saturate(1.6 - d / 9); return o;
            }
            half4 Frag(V i) : SV_Target { return half4(_Drop.rgb, _Drop.a * i.a); }
            ENDHLSL
        }
    }
}
