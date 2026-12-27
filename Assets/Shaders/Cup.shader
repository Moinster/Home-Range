// The inside of a cup, seen only through its mask. It replaces the ground's depth, so a ball or a flagstick can stand in it.
// uv = depth below the rim in metres, and 1 on the floor. The sun reaches in as far as the rim lets it.
Shader "HomeRange/Cup"
{
    Properties { _Radius("Radius", Float) = .054 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry-89" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" } ZWrite On ZTest Always Cull Back
            Stencil { Ref 8 Comp Equal }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Sun.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Radius; CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float3 os : TEXCOORD2; float3 uvFog : TEXCOORD3; };
            V Vert(A i) { V o; o.ws = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.os = i.pos.xyz; o.uvFog = float3(i.uv, ComputeFogFactor(o.cs.z)); return o; }
            half4 Frag(V i) : SV_Target
            {
                float d = i.uvFog.x, r = length(i.os.xz) / _Radius; half3 soil = half3(.16, .11, .06), liner = half3(.86, .86, .83);
                half3 a = lerp(soil, liner, smoothstep(.021, .024, d)); if (i.uvFog.y > .5) a *= r < .3 ? .12 : r > .9 ? .6 : .8;
                Light l = SunAt(i.ws); float2 q = i.os.xz + l.direction.xz / max(.05, l.direction.y) * d;      // where this point's sunbeam crosses the rim
                half sun = 1 - smoothstep(_Radius * .96, _Radius * 1.04, length(q)); half open = lerp(.8, .3, saturate(d / .105));
                half3 c = a * (l.color * (sun * l.shadowAttenuation * saturate(dot(normalize(i.n), l.direction)) + .05 * open) + SampleSH(half3(0, 1, 0)) * open);
                return half4(MixFog(c, i.uvFog.z), 1);
            }
            ENDHLSL
        }
    }
}
