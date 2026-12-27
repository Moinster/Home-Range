// A pass over the whole picture for Ultra: small shadows where things touch the ground.
Shader "HomeRange/UltraLight"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" } ZTest Always ZWrite Off Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        float Raw(float2 u) { return SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, u, 0).r; }
        float Eye(float2 u) { return LinearEyeDepth(Raw(u), _ZBufferParams); }
        float2 Screen(float4 c) { float2 u = c.xy / c.w * .5 + .5;
            #if UNITY_UV_STARTS_AT_TOP
            u.y = 1 - u.y;
            #endif
            return u; }
        ENDHLSL
        Pass
        {
            Name "Contact" 
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float raw = Raw(i.texcoord);
                #if UNITY_REVERSED_Z
                if (raw <= 0) return 1;
                #else
                if (raw >= 1) return 1;
                #endif
                float3 p = ComputeWorldSpacePosition(i.texcoord, raw, UNITY_MATRIX_I_VP), l = _MainLightPosition.xyz; float eye = LinearEyeDepth(raw, _ZBufferParams); if (eye > 260 || l.y < .02) return 1;
                const int N = 20; float reach = .22 + eye * .022, thick = reach * .55, start = .008 + eye * .0016, jit = InterleavedGradientNoise(i.positionCS.xy, 0); half s = 1;
                for (int k = 0; k < N; k++)
                {
                    float f = (k + jit) / N, t = start + reach * f * f; float4 c = mul(UNITY_MATRIX_VP, float4(p + l * t, 1)); float2 u = Screen(c); if (any(u < 0) || any(u > 1)) break;
                    float gap = c.w - Eye(u); if (gap > .003 + eye * .0009 && gap < thick) { s = smoothstep(.55, 1, f); break; }
                }
                return lerp(s, 1, smoothstep(160, 260, eye));
            }
            ENDHLSL
        }
    }
}
