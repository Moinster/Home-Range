// Models that designers bring along: colour, picture, cut-out holes, a little shine. Both sides are drawn.
Shader "HomeRange/Model"
{
    Properties { _BaseMap("Picture", 2D) = "white" {} _BaseColor("Colour", Color) = (1,1,1,1) _Glow("Glow", Color) = (0,0,0,0) _Cutoff("Cutoff", Range(0,1)) = 0 _Metal("Metal", Range(0,1)) = 0 _Rough("Rough", Range(0,1)) = 1 [Enum(UnityEngine.Rendering.CullMode)] _Cull("Hide", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Sun.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; half4 _BaseColor, _Glow; half _Cutoff, _Metal, _Rough; float _Cull; CBUFFER_END
        struct A { float3 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
        struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; half fog : TEXCOORD3; };
        V Vert(A i) { V o; o.ws = TransformObjectToWorld(i.pos); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.fog = ComputeFogFactor(o.cs.z); return o; }
        half4 Pic(float2 uv) { half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv); clip(t.a - _Cutoff); return t; }
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Glass.hlsl"
            half4 Frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 a = Pic(i.uv).rgb * _BaseColor.rgb, n = i.n / max(length(i.n), 1e-4) * (front ? 1 : -1), v = GetWorldSpaceNormalizeViewDir(i.ws); Light l = SunAt(i.ws); half d = saturate(dot(n, l.direction)) * l.shadowAttenuation;
                half g = 1 - _Rough, p = exp2(2 + 8 * g); half3 f0 = lerp(half3(.04, .04, .04), a, _Metal), f = f0 + (1 - f0) * pow(1 - saturate(dot(n, v)), 5) * g; half3 sp = pow(saturate(dot(n, normalize(l.direction + v))), p) * (p + 8) * .04h * f0 * d;
                half3 r = reflect(-v, n), env = SampleSH(r); half clear = smoothstep(.6h, .82h, g); [branch] if (clear > .01h) { env = lerp(env, InGlass(i.ws, r, _Rough), clear); f = max(f, clear * (.12h + .88h * pow(1 - saturate(dot(n, v)), 5))); }      // glass, still water, polish
                half3 c = a * (1 - _Metal * .85h) * (l.color * d + SampleSH(n)) + l.color * sp + env * f * (.3h + .7h * g) + _Glow.rgb; c = max(0, min(c, 60)); return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            // Only the colour: for the picture that stands in for a tree far away
            Name "Flat" Tags { "LightMode"="HomeRangeFlat" } Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragF
            half4 FragF(V i) : SV_Target { return half4(Pic(i.uv).rgb * _BaseColor.rgb, 1); }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma vertex VertS
            #pragma fragment FragS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            V VertS(A i) { V o = Vert(i); o.cs = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.ws, o.n, _LightDirection))); return o; }
            half4 FragS(V i) : SV_Target { Pic(i.uv); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragD
            half FragD(V i) : SV_Target { Pic(i.uv); return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragN
            half4 FragN(V i, bool front : SV_IsFrontFace) : SV_Target { Pic(i.uv); return half4(normalize(i.n) * (front ? 1 : -1), 0); }
            ENDHLSL
        }
    }
}
