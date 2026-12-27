// Opens the ground over a cup: marks the pixels where the mouth of the hole can be seen. Drawn right after the terrain.
Shader "HomeRange/CupMask"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry-90" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" } ColorMask 0 ZWrite Off ZTest LEqual Cull Off
            Stencil { Ref 8 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            // The terrain is drawn a little above or below its true height, so the depth test is done from a few centimetres nearer to the camera
            float4 Vert(float4 p : POSITION) : SV_POSITION
            {
                float3 w = TransformObjectToWorld(p.xyz), to = _WorldSpaceCameraPos - w; float d = length(to); float4 o = TransformWorldToHClip(w), q = TransformWorldToHClip(w + to / d * min(d * .3, .05 + d * .012)); o.z = q.z / q.w * o.w; return o;
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
