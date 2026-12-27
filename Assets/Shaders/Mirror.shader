// The last step of the mirror in the water: haze by true distance, and in alpha the metres from the water to what is mirrored (5000 = the sky).
Shader "HomeRange/Mirror"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" } ZTest Always ZWrite Off Cull Off
        Pass
        {
            Name "Keep"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4x4 _WMirrorInv; float4 _WMirrorEye, _WMirrorHaze; float _WMirrorFog;       // _WMirrorEye.w = height of the water
            float4 Frag(Varyings i) : SV_Target
            {
                float2 u = i.texcoord; float3 c = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, u, 0).rgb; c = all(isfinite(c)) ? clamp(c, 0, 4) : 0; float z = SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, u, 0).r;
                #if UNITY_REVERSED_Z
                if (z <= 1e-9) return float4(c, 5000);
                #else
                if (z >= 1) return float4(c, 5000);
                #endif
                float4 p = mul(_WMirrorInv, float4(u.x * 2 - 1, 1 - u.y * 2, z, 1)); p.xyz /= p.w; float all1 = distance(p.xyz, _WMirrorEye.xyz), off = clamp(all1 * saturate((p.y - _WMirrorEye.w) / max(p.y - _WMirrorEye.y, .01)), .02, 5000), f = off * _WMirrorFog;
                return float4(lerp(_WMirrorHaze.rgb, c, exp(-f * f)), off);
            }
            ENDHLSL
        }
    }
}
