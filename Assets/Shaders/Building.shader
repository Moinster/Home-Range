// Buildings from plain outlines. The mesh says how far along and how high up a wall a point is; windows, boards and shingles are worked out from that.
// uv = metres along and up, length and height of the wall. uv1.x = 0 wall, 1 shingles, 2 flat roof, 3 trim, 4 deck, 5 wall without windows.
Shader "HomeRange/Building"
{
    Properties { _Smooth("Smoothness", Float) = .1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Sun.hlsl"
        CBUFFER_START(UnityPerMaterial) float _Smooth; CBUFFER_END
        struct A { float4 pos : POSITION; float3 n : NORMAL; float4 uv : TEXCOORD0; float2 k : TEXCOORD1; half4 c : COLOR; };
        struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float4 uv : TEXCOORD2; float2 kf : TEXCOORD3; half4 c : COLOR; };
        V Vert(A i) { V o; o.ws = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.kf = float2(i.k.x, ComputeFogFactor(o.cs.z)); o.c = half4(SRGBToLinear(i.c.rgb), 1); return o; }
        float3 Facing(V i) { float3 n = normalize(i.n); return dot(n, GetWorldSpaceViewDir(i.ws)) < 0 ? -n : n; }
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Glass.hlsl"
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y); }
            float Box(float2 p, float2 h, float2 w) { float2 d = h - abs(p); return saturate(d.x / w.x + .5) * saturate(d.y / w.y + .5); }
            half4 Frag(V i) : SV_Target
            {
                half3 c = i.c.rgb; float3 n = Facing(i), v = GetWorldSpaceNormalizeViewDir(i.ws); int k = (int)(i.kf.x + .5); float2 u = i.uv.xy, w = max(fwidth(u), 1e-4); float foot = max(w.x, w.y); half glass = 0; float pid = 0;
                if (k == 0 || k == 5)
                {
                    float board = frac(u.y / .19); c *= 1 - .22 * smoothstep(.80, .98, board) * saturate(1.4 - w.y / .06) ; c *= .93 + .14 * Noise(u * .7);
                    if (k == 0)
                    {
                        float L = round(i.uv.z * 50) / 50, H = round(i.uv.w * 50) / 50, dice = Hash(round(float2(L, H) * 4)); if (u.y < 0) c = half3(.24, .23, .21) * (.85 + .3 * Noise(u * 3));
                        c = lerp(c, half3(.62, .61, .58), Box(u - float2(L * .5, H), float2(1e4, .1), w));
                        float bays = floor(L / 3.3), floors = max(1, floor((H + .35) / 2.9)), row = floor(u.y / 2.9);
                        if (bays >= 1 && u.y > 0 && row < floors)
                        {
                            float bay = L / bays; float2 q = float2((frac(u.x / bay) - .5) * bay, u.y - row * 2.9 - 1.55); float id = floor(u.x / bay); bool door = row == 0 && bays > 1 && id == floor(bays * .5) && dice > .45;
                            float2 h = door ? float2(.55, 1.08) : float2(.62, .68); if (door) q.y += .47; float frame = Box(q, h + .11, w), pane = Box(q, h, w); c = lerp(c, half3(.66, .65, .62), frame);
                            if (door) c = lerp(c, half3(.10, .07, .05) + .12 * dice, pane); else { float bar = saturate((abs(q.x) - .035) / w.x + .5) * saturate((abs(q.y) - .035) / w.y + .5); bar = lerp(bar, .92, saturate(foot * 9)); glass = pane * bar; pid = Hash(float2(id, row) + dice * 31); }
                        }
                    }
                }
                else if (k == 1)
                {
                    float r = floor(u.y / .24), e = frac(u.y / .24), s = floor(u.x / .33 + .5 * fmod(r, 2)), near = saturate(1.5 - foot / .1); c *= lerp(1, .82 + .36 * Hash(float2(r, s)), near) * (1 - .35 * smoothstep(.86, 1, e) * near) * (.88 + .24 * Noise(i.ws.xz * .5));
                }
                else if (k == 2) c *= .85 + .3 * Noise(i.ws.xz * .8);
                else if (k == 4) { float b = u.x / .16; c *= lerp(1, (.8 + .4 * Hash(floor(b).xx)) * (1 - .6 * smoothstep(.88, .97, frac(b))), saturate(1.5 - foot / .07)) * (.85 + .3 * Noise(i.ws.xz)); }
                half ao = 1;
                #ifdef _SCREEN_SPACE_OCCLUSION
                ao = SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs));
                #endif
                Light l = SunAt(i.ws); half3 sun = l.color * l.shadowAttenuation; c = lerp(c, half3(.018, .022, .026), glass); half3 o = c * (sun * saturate(dot(n, l.direction)) + SampleSH(n) * ao);
                [branch] if (glass > .01) { float3 q = normalize(n + (float3(pid, frac(pid * 7.3), frac(pid * 19.1)) - .5) * .035); float3 m = reflect(-v, q); half f = .16 + .84 * pow(1 - saturate(dot(n, v)), 5); /* two panes, each hung a little differently */ o += glass * f * (InGlass(i.ws, m, .04h) + sun * pow(saturate(dot(m, l.direction)), 300) * 6); }
                return half4(MixFog(o, i.kf.y), 1);
            }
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
            float4 VertS(A i) : SV_POSITION { float3 n = TransformObjectToWorldNormal(i.n); if (dot(n, _LightDirection) < 0) n = -n; float4 p = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(i.pos.xyz), n, _LightDirection)); return ApplyShadowClamping(p); }
            half4 FragS() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragD
            half4 FragD(V i) : SV_Target { return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragN
            half4 FragN(V i) : SV_Target { return half4(Facing(i), 0); }
            ENDHLSL
        }
    }
}
