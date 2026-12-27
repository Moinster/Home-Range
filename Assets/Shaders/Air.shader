// Mist that lies on the water and in the hollows, and sunlight that shows in the air between the trees. Drawn small, softened, then laid over the picture.
Shader "HomeRange/Air"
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
        #include "Sun.hlsl"
        float Raw(float2 u) { return SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, u, 0).r; }
        float Eye(float2 u) { return LinearEyeDepth(Raw(u), _ZBufferParams); }
        TEXTURE2D(_UHaze); float4 _UHazeSize;
        ENDHLSL
        Pass
        {
            Name "Air"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            float4 _GLand; TEXTURE2D(_MLand); TEXTURE3D(_GStone); SAMPLER(sampler_GStone);      // _MLand: height the mist lies on, how much gathers here
            float4 _MAir, _MGo, _MSky;       // _MAir: sunlit air, mist, how high it reaches (metres), steps; _MGo: how far it has drifted x, z, turned over; _MSky: light from all around
            float Lobe(float m, float g) { return (1 - g * g) / pow(abs(1 + g * g - 2 * g * m), 1.5); }
            half4 Frag(Varyings i) : SV_Target
            {
                float raw = Raw(i.texcoord); float3 p = ComputeWorldSpacePosition(i.texcoord, raw, UNITY_MATRIX_I_VP), o = _WorldSpaceCameraPos, d = p - o; float far = length(d); d /= max(far, 1e-4);
                bool misty = _MAir.y > .0001; far = min(far, misty ? 700 : 260); int n = (int)_MAir.w; float jit = InterleavedGradientNoise(i.positionCS.xy, 0), was = 0, seen = 1, m = dot(d, _MainLightPosition.xyz), ray = Lobe(m, .62) / 12.566 * _MAir.x, glow = .20 + .16 * Lobe(m, .55) + .02 * Lobe(m, .85); float3 sun = 0, all1 = 0;
                for (int k = 0; k < n; k++)
                {
                    float f = (k + 1.0) / n, to = far * f * f, t = lerp(was, to, jit), step = to - was; was = to; float3 q = o + d * t; float lit = MainLightRealtimeShadow(TransformWorldToShadowCoord(q)) * CloudShade(q), fog = 0;
                    [branch] if (misty)
                    {
                        float2 u = (q.xz - _GLand.xy) / _GLand.z; float4 land = SAMPLE_TEXTURE2D_LOD(_MLand, sampler_LinearClamp, u, 0); float h = q.y - land.r; [branch] if (h > -.6 && h < _MAir.z * 6)
                        {
                            float3 g = float3(q.x + _MGo.x, q.y * 1.6 + _MGo.z, q.z + _MGo.y); float a = SAMPLE_TEXTURE3D_LOD(_GStone, sampler_GStone, g / 210, 0).a, b = SAMPLE_TEXTURE3D_LOD(_GStone, sampler_GStone, (g + float3(_MGo.x, 0, _MGo.y) * .5) / 57, saturate(t / 200) * 2).a, w = a * .62 + b * .38;
                            float top = _MAir.z * (.35 + 1.5 * smoothstep(.3, .7, a)); fog = _MAir.y * land.g * exp(-max(h, 0) / top) * smoothstep(-.6, 0, h) * lerp(.25, 1.9, smoothstep(.36, .66, w)); fog *= smoothstep(1.5, 9, t);       // never a wall right before the eye
                        }
                    }
                    float gone = 1 - exp(-fog * step); if (t < 260) sun += seen * lit * ray * step * exp(-max(0, q.y - o.y) / 28); sun += seen * gone * glow * lit; all1 += seen * gone * _MSky.rgb; seen *= 1 - gone;
                }
                return half4(min(_MainLightColor.rgb * min(sun, 1.1) + all1, 4), seen);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Soften"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float2 u = i.texcoord; float eye = Eye(u), w = 0; half4 c = 0;
                for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) { float2 q = u + float2(x, y) * _UHazeSize.xy; float a = exp(-(x * x + y * y) * .22) / (.02 + abs(Eye(q) - eye) / max(eye, .1)); c += SAMPLE_TEXTURE2D_LOD(_UHaze, sampler_PointClamp, q, 0) * a; w += a; }
                return c / w;
            }
            ENDHLSL
        }
        Pass
        {
            Name "Add" Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                // The four nearest small pixels, those at the same distance first, so light doesn't leak around edges
                float2 u = i.texcoord, p = u * _UHazeSize.zw - .5, b = floor(p), f = p - b; float eye = Eye(u), w = 0; half4 c = 0;
                for (int y = 0; y < 2; y++) for (int x = 0; x < 2; x++) { float2 q = (b + float2(x, y) + .5) * _UHazeSize.xy; float a = (x ? f.x : 1 - f.x) * (y ? f.y : 1 - f.y) + .001; a /= .02 + abs(Eye(q) - eye) / max(eye, .1); c += SAMPLE_TEXTURE2D_LOD(_UHaze, sampler_PointClamp, q, 0) * a; w += a; }
                return c / w;
            }
            ENDHLSL
        }
    }
}
