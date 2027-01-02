// The wood of trees: Unity's own lit surface, moved by the wind with the leaves (Wind.hlsl) and faded between levels of detail.
Shader "HomeRange/Bark"
{
    Properties
    {
        [MainTexture] _BaseMap("Bark", 2D) = "white" {} [MainColor] _BaseColor("Tint", Color) = (1,1,1,1) _Cutoff("Cutoff", Range(0,1)) = .5 _Smoothness("Smoothness", Range(0,1)) = .08 _Metallic("Metallic", Range(0,1)) = 0 _BumpScale("Relief", Float) = 1 _BumpMap("Relief picture", 2D) = "bump" {}
        [HideInInspector] _SpecColor("Specular", Color) = (.2,.2,.2) [HideInInspector] _EmissionColor("Glow", Color) = (0,0,0) [HideInInspector] _OcclusionStrength("Occlusion", Float) = 1 [HideInInspector] _Parallax("Height", Float) = .005 [HideInInspector] _Surface("Surface", Float) = 0
        [HideInInspector] _DetailAlbedoMapScale("Detail", Float) = 1 [HideInInspector] _DetailNormalMapScale("Detail relief", Float) = 1 [HideInInspector] _ClearCoatMask("How far a small plant gives in the wind (this shader has no coat)", Float) = 0 [HideInInspector] _ClearCoatSmoothness("Coat shine", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Wind.hlsl"
        // Where the wind takes a spot, still in the tree's own space, so Unity's passes go on from there
        float4 Blown(float4 p, float2 give) { float3 w = Windy(TransformObjectToWorld(p.xyz), UNITY_MATRIX_M._m03_m13_m23, p.y, give, _ClearCoatMask); return float4(TransformWorldToObject(w), p.w); }
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment LitPassFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer lodfade
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            Varyings Vert(Attributes i) { UNITY_SETUP_INSTANCE_ID(i); i.positionOS = Blown(i.positionOS, i.staticLightmapUV); return LitPassVertex(i); }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment ShadowPassFragment
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options lodfade
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            struct Own { Attributes a; float2 give : TEXCOORD1; };
            Varyings Vert(Own i) { UNITY_SETUP_INSTANCE_ID(i.a); i.a.positionOS = Blown(i.a.positionOS, i.give); return ShadowPassVertex(i.a); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options lodfade
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            struct Own { Attributes a; float2 give : TEXCOORD1; };
            Varyings Vert(Own i) { UNITY_SETUP_INSTANCE_ID(i.a); i.a.position = Blown(i.a.position, i.give); return DepthOnlyVertex(i.a); }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options lodfade
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            struct Own { Attributes a; float2 give : TEXCOORD1; };
            Varyings Vert(Own i) { UNITY_SETUP_INSTANCE_ID(i.a); i.a.positionOS = Blown(i.a.positionOS, i.give); return DepthNormalsVertex(i.a); }
            ENDHLSL
        }
    }
}
