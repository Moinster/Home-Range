// Cut-out leaves: vertex colour darkens the inside of the crown, and leaves glow a little when the sun is behind them.
Shader "HomeRange/Foliage"
{
    Properties { _BaseMap("Leaves", 2D) = "white" {} _BaseColor("Tint", Color) = (1,1,1,1) _Cutoff("Cutoff", Range(0,1)) = .4 _Through("Light through leaves", Range(0,1)) = .45 _Vary("How much plants differ in colour", Range(0,1)) = 0 _Far("A picture of a far tree", Float) = 0 _Gloss("Shine of the leaves", Range(0,1)) = 1 _Soft("How far a small plant gives in the wind", Range(0,1)) = 0 _Ends("Sinks away where the tufts end", Float) = 0 _Relief("Strength of the relief, for wood of a course's own trees", Float) = 0 [NoScaleOffset] _BumpMap("Relief picture", 2D) = "bump" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #define _ALPHATEST_ON 1
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Sun.hlsl"
        #include "Ultra.hlsl"
        #include "Wind.hlsl"
        #if defined(LOD_FADE_CROSSFADE)
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
        #endif
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); float4 _BaseMap_TexelSize; TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; half4 _BaseColor; half _Cutoff; half _Through; half _Vary; float _Far; half _Gloss; float _Soft; float _Ends; float _Relief; CBUFFER_END float4 _GReach;
        struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 give : TEXCOORD1; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; centroid half2 shadeFog : TEXCOORD3; half3 own : TEXCOORD4; float up : TEXCOORD5; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
        // Every tree has a green of its own, a little lighter or darker, fresher or more yellow
        half3 Own() { float2 p = UNITY_MATRIX_M._m03_m23; float a = frac(sin(dot(p, float2(12.9898, 78.233))) * 4375.85), b = frac(a * 91.7) - .5; return 1 + _Vary * ((a - .5) * .26 + b * half3(.20, .03, -.14)); }
        // A far tree is one picture that turns toward whoever looks, so it is never seen from its thin side. From high up it leans back. Half of them are mirrored.
        void Face(inout A i, float3 to, inout float3 w, inout float3 n)
        {
            float wide = length(UNITY_MATRIX_M._m00_m10_m20), tall = length(UNITY_MATRIX_M._m01_m11_m21), off = length(i.pos.xz) * (i.uv.x < .5 ? -1 : 1) * (abs(i.pos.x) >= abs(i.pos.z) ? 1 : 0); float3 foot = UNITY_MATRIX_M._m03_m13_m23; to = normalize(to);
            float3 flat3 = normalize(float3(to.x, 0, to.z) + float3(1e-4, 0, 0)), right = float3(-flat3.z, 0, flat3.x), up = normalize(lerp(float3(0, 1, 0), cross(right, to) * sign(cross(right, to).y + 1e-5), smoothstep(.45, .85, abs(to.y))));
            float half0 = abs(off) * tall; w = foot + float3(0, half0, 0) + right * off * wide + up * (i.pos.y * tall - half0); n = normalize(right * sign(off) * .55 + flat3 * .5 + float3(0, .25 + .5 * i.uv.y, 0)); i.c.r = lerp(.62, 1, i.uv.y); if (frac(dot(foot.xz, float2(.371, .617))) < .5) i.uv.x = 1 - i.uv.x;
        }
        V VertTo(A i, float3 light) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.ws = TransformObjectToWorld(i.pos.xyz); float3 n = TransformObjectToWorldNormal(i.n); if (_Far > .5) Face(i, dot(light, light) > .5 ? light : _WorldSpaceCameraPos - UNITY_MATRIX_M._m03_m13_m23, o.ws, n); float3 foot = UNITY_MATRIX_M._m03_m13_m23, was = o.ws; if (_Ends > .5) { float turn = frac(dot(foot.xz, float2(.371, .617))); o.ws = was = lerp(foot, o.ws, saturate(((_GReach.y - distance(foot, _WorldSpaceCameraPos)) / (_GReach.y * .4) * 1.5 - turn) * 2)); } o.ws = Windy(o.ws, foot, i.pos.y, _Far > .5 ? 0 : i.give, _Soft); if (_Soft > .001) n = normalize(n + float3(o.ws.x - was.x, 0, o.ws.z - was.z) / max(.3, was.y - foot.y)); o.cs = TransformWorldToHClip(o.ws); o.uv = i.uv; o.own = Own(); o.up = o.ws.y - UNITY_MATRIX_M._m13; o.n = n; o.shadeFog = half2(i.c.r, ComputeFogFactor(o.cs.z)); return o; }
        V Vert(A i) { return VertTo(i, 0); }
        half depth0(half d) { return lerp(.42h, 1, d * d); }
        // While a tree changes to its next level of detail both are drawn, each on the dots the other leaves out
        void Fade(V i) {
            #if defined(LOD_FADE_CROSSFADE)
            UNITY_SETUP_INSTANCE_ID(i); LODFadeCrossFade(i.cs);
            #endif
        }
        // The relief of bark. Which way its picture runs is read from the surface itself, so models need no extra data for it.
        half3 Carved(half3 n, float3 ws, float2 uv)
        {
            float3 px = ddx(ws), py = ddy(ws); float2 ux = ddx(uv), uy = ddy(uv); float3 a = cross(py, n), b = cross(n, px), t = a * ux.x + b * uy.x, v = a * ux.y + b * uy.y; float k = max(dot(t, t), dot(v, v)); if (k < 1e-20) return n; k = rsqrt(k) * (dot(cross(px, py), n) < 0 ? -1 : 1);
            half3 m = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _Relief); return normalize(t * k * m.x + v * k * m.y + n * m.z);
        }
        half4 Leaf(float2 uv) { half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv); t.a = AlphaDiscard(t.a, _Cutoff); return t; }
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" } AlphaToMask On      // soft edges on small leaves far away
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options lodfade
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            half4 Frag(V i) : SV_Target
            {
                Fade(i); half4 leaf = Leaf(i.uv); half3 a = leaf.rgb * _BaseColor.rgb * i.own; half3 n = normalize(i.n), view = GetWorldSpaceNormalizeViewDir(i.ws); [branch] if (_Relief > 0) n = Carved(n, i.ws, i.uv);
                Light l = SunAt(i.ws + (_Far > .5 ? 7 * _MainLightPosition.xyz : 0))      /* a flat picture must not lie in its own shadow */; half shadow = lerp(.25h, 1, l.shadowAttenuation), wrap = saturate(dot(n, l.direction) * .6h + .4h);
                [branch] if (_Ultra > .5)
                {
                    // Leaves at their own angles, waxy on top, letting yellow-green light through from behind; the lower ones in a wood see little of the sky
                    half shade = Canopy(i.ws.xz) * saturate(1.15h - (half)i.up * .085h), s = lerp(.16h, 1, _Far > .5 ? l.shadowAttenuation : SunAt(i.ws + l.direction * .55).shadowAttenuation) * lerp(1, Contact(i.cs), _Far > .5 ? 0 : .4h), in1 = lerp(.5h, 1, i.shadeFog.x), ridge = 0; half3 face = n;
                    if (_Far < .5) { half3 g = normalize(cross(ddy(i.ws), ddx(i.ws))); g *= dot(g, view) < 0 ? -1 : 1; g *= dot(g, n) < -.35h ? -1 : 1; float2 e = _BaseMap_TexelSize.xy * 1.5; half x = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv + float2(e.x, 0)).g - leaf.g, y = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv + float2(0, e.y)).g - leaf.g; ridge = clamp((x + y) * 2.4h, -.45h, .45h); face = normalize(n + g * .55h + ridge * half3(.7, .3, .7)); }
                    half front = saturate(dot(face, l.direction) * .72h + .28h) * 1.18h, behind = saturate(-dot(view, l.direction) * .5h + .5h), glow = (behind * behind * .55h + pow(saturate(-dot(view, l.direction)), 6) * .9h) * _Through * 2.4h * (.35h + .65h * saturate(.6h - dot(face, l.direction)));
                    half3 hv = normalize(l.direction + view), wax = l.color * s * (pow(saturate(dot(face, hv)), 22) * .035h + pow(saturate(dot(face, hv)), 70) * .13h) * (1 + 3 * pow(1 - saturate(dot(hv, view)), 5)) * in1 * _Gloss * (_Far > .5 ? .4h : 1);
                    wax += SampleSH(reflect(-view, face)) * (.012h + .05h * pow(1 - saturate(dot(face, view)), 5)) * _Gloss * depth0(i.shadeFog.x) * (1 - .7h * shade) * (_Far > .5 ? .35h : 1);
                    half3 u = a * (l.color * s * in1 * (front + glow * half3(1.25, 1.12, .38)) + (SampleSH(face) * (1.5h - .6h * shade) + Bounce(face, l, shade)) * depth0(i.shadeFog.x)) + wax; return half4(MixFog(u, i.shadeFog.y), IsAlphaToMaskAvailable() ? leaf.a : 1);
                }
                half back = pow(saturate(dot(-view, l.direction)), 4) * _Through; half depth = i.shadeFog.x * i.shadeFog.x;
                half3 c = a * (l.color * shadow * (wrap + back) * lerp(.35h, 1, i.shadeFog.x) + SampleSH(n) * depth);
                // Waxy leaves: the sun on the ones that face the right way, and a little sky on the ones seen from the side
                half3 leafn = n; if (_Far < .5) { half3 g = normalize(cross(ddy(i.ws), ddx(i.ws))); g *= dot(g, view) < 0 ? -1 : 1; leafn = normalize(n + g * .6h); } half3 hv1 = normalize(l.direction + view); half nh = saturate(dot(leafn, hv1)), in2 = lerp(.3h, 1, i.shadeFog.x);
                c += _Gloss * (_Far > .5 ? .4h : 1) * (l.color * l.shadowAttenuation * (pow(nh, 20) * .025h + pow(nh, 70) * .08h) * in2 + SampleSH(reflect(-view, leafn)) * (.010h + .045h * pow(1 - saturate(dot(leafn, view)), 5)) * depth);
                return half4(MixFog(c, i.shadeFog.y), IsAlphaToMaskAvailable() ? leaf.a : 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma vertex VertS
            #pragma fragment FragS
            #pragma multi_compile_instancing
            #pragma instancing_options lodfade
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            float3 _LightDirection;
            V VertS(A i) { V o = VertTo(i, _LightDirection); o.cs = TransformWorldToHClip(ApplyShadowBias(o.ws, _LightDirection, _LightDirection)); o.cs = ApplyShadowClamping(o.cs); return o; }
            half4 FragS(V i) : SV_Target { Fade(i); Leaf(i.uv); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragD
            #pragma multi_compile_instancing
            #pragma instancing_options lodfade
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            half4 FragD(V i) : SV_Target { Fade(i); Leaf(i.uv); return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragN
            #pragma multi_compile_instancing
            #pragma instancing_options lodfade
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            half4 FragN(V i) : SV_Target { Fade(i); Leaf(i.uv); return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
