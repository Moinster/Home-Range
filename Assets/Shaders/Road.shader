// Roads, sidewalks, driveways, parking lots, pools and courts. The mesh is a thin sheet on the ground; lanes, lines and joints are worked out here.
// uv = metres across (0 in the middle, left is positive) and along, width, kind. uv1 = lanes, one way, are lines painted here, a number of its own.
// Kinds: 0 highway, 1 road, 2 street, 3 drive, 4 sidewalk, 5 crossing, 6 track, 7 concrete driveway, 8 parking lot, 9 pool, 10 court
Shader "HomeRange/Road"
{
    Properties { _Smooth("Smoothness", Float) = .1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Offset -1, -8
        HLSLINCLUDE
        #pragma target 4.5
        #include "Ground.hlsl"
        CBUFFER_START(UnityPerMaterial) float _Smooth; CBUFFER_END
        struct A { float4 pos : POSITION; float3 n : NORMAL; float4 uv : TEXCOORD0; float4 k : TEXCOORD1; };
        struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float4 n : TEXCOORD1; float4 uv : TEXCOORD2; float4 k : TEXCOORD3; };
        V Vert(A i) { V o; o.ws = TransformObjectToWorld(i.pos.xyz); float3 to = _WorldSpaceCameraPos - o.ws; float far = length(to); o.cs = TransformWorldToHClip(o.ws + to / max(far, .01) * min(far * .004, 1.5));       // a little nearer, so that ground drawn coarsely far away does not cover it
            o.n = float4(normalize(TransformObjectToWorldNormal(i.n) + float3(0, 1.5, 0)), ComputeFogFactor(o.cs.z)); o.uv = i.uv; o.k = i.k; return o; }
        // White bars lie on the road only
        void Gaps(V i) { if (i.uv.w > 4.5 && i.uv.w < 5.5) { float w = max(fwidth(i.uv.y), 1e-4); clip(w > .5 ? 1 : .27 - abs(frac(i.uv.y / 1.1) - .5)); clip(KindPixel((int2)floor((i.ws.xz - _GLand.xy) / _GLand.z * _GTall.w)) == 18 ? 1 : -1); } }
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
            // A painted line of this width around x = at, as sharp as the screen allows; far away it fades instead of flickering
            half Line(float x, float at, float wide, float w) { return saturate((wide * .5 - abs(x - at)) / w + .5) * saturate(wide / w); }
            half4 Frag(V i) : SV_Target
            {
                Gaps(i); int k = (int)(i.uv.w + .5); float2 u = i.uv.xy, w = max(fwidth(u), 1e-4), xz = i.ws.xz; float foot = max(w.x, w.y), half0 = i.uv.z * .5; half near = saturate(1.3 - foot * 9), shine = .12;
                half fine = lerp(1, .82 + .36 * Hash(floor(xz * 60)), saturate(1.2 - foot * 50)), worn = Noise(xz * .35) * .6 + Noise(xz * 2.1) * .4; half3 c = half3(.075, .075, .078), white = half3(.62, .62, .60), yellow = half3(.60, .38, .05);
                if (k <= 2 || k == 3 || k == 8)
                {
                    if (k == 0) { c = half3(.20, .195, .185); c *= 1 - .3 * Line(frac(u.y / 5), .5, .012, w.y / 5) * near; } else if (k == 3) c *= 1.12; else if (k == 2) c *= 1.2;
                    c *= (.82 + .36 * worn) * fine; float crack = abs(Noise(xz * .8 + 7) - .5); c *= 1 - .16 * smoothstep(.012, .0, crack) * near * (k != 0) * step(.45, Noise(xz * .09));
                    if (k == 1 || k == 2) c = lerp(c, half3(.30, .29, .27) * (.9 + .2 * worn), saturate((abs(u.x) - half0 + .38) / w.x + .5) * saturate(.6 / w.x) * saturate(i.k.z * 4 - 2));                 // concrete gutter
                    if (k <= 1 && i.k.z > .02)
                    {
                        float lanes = round(i.k.x), lane = k == 0 ? 3.7 : 3.4, spare = i.uv.z - lanes * lane, right = k == 0 ? -half0 + spare * .64 : -half0 + spare * .5, left = right + lanes * lane; bool one = i.k.y > .5; half dash = saturate((abs(frac(u.y / 12.2) - .5) * -12.2 + 1.52) / w.y + .5); dash = lerp(dash, .25, saturate(w.y * .3)); half on = saturate(i.k.z * 4 - 2) * (.8 + .2 * worn);
                        float m = (u.x - right) / lane, at = round(m); half inner = at > .5 && at < lanes - .5; bool mid = !one && abs(at - lanes * .5) < .1;
                        half lineW = Line(u.x, right, .12, w.x) + (one ? 0 : Line(u.x, left, .12, w.x)) + inner * (mid ? 0 : 1) * Line(u.x, right + at * lane, .12, w.x) * dash; half lineY = one ? Line(u.x, left, .12, w.x) : 0; if (mid && inner) lineY = Line(u.x, right + at * lane + .13, .11, w.x) + Line(u.x, right + at * lane - .13, .11, w.x);
                        if (k == 1 && lanes < 2.5) lineW *= .8; c = lerp(c, white, saturate(lineW) * on); c = lerp(c, yellow, saturate(lineY) * on);
                    }
                    if (k == 8 && i.uv.z > 11 && i.k.x > 11) { float r = fmod(u.y, 18); half bay = saturate((5.2 - r) / w.y + .5) + saturate((r - 12.8) / w.y + .5); float x = (frac(u.x / 2.75) - .5) * 2.75; c = lerp(c, white, saturate(bay) * Line(x, 0, .1, w.x) * .8); }
                }
                else if (k == 5) c = white * (.85 + .2 * worn);
                else if (k == 6) { c = half3(.17, .125, .08) * (.7 + .6 * worn) * fine; shine = 0; }
                else if (k == 9) { float2 q = xz * 1.3 + _Time.y * .12; half r = Noise(q) + Noise(q * 2.3 - _Time.y * .2) * .5; c = half3(.035, .26, .34) * (.8 + .4 * r); shine = .9; }
                else if (k == 10) { float2 q = min(u, float2(i.uv.z, i.k.x) - u); half ring = saturate((min(q.x, q.y) - 2.2) / foot + .5); c = lerp(half3(.05, .13, .07), half3(.04, .10, .17), ring) * (.92 + .16 * worn); c = lerp(c, white, Line(min(q.x, q.y), 2.2, .09, foot) + (q.y > 2.2 && q.x > 2.2 ? Line(u.x, i.uv.z * .5, .09, w.x) : 0)); shine = .05; }
                else { float gap = k == 7 ? 3 : 1.5; c = half3(.34, .33, .31) * (.84 + .3 * worn) * lerp(1, fine, .5); c *= 1 - .45 * Line(frac(u.y / gap), .5, .014 / gap, w.y / gap) * saturate(1.3 - foot * 14); c *= .95 + .1 * Hash(floor(u.y / gap).xx + i.k.w); }
                half wet = _GWind.w; if (k != 9) { c *= 1 - .4 * wet; shine = lerp(shine, .75, wet); } half ao = 1;
                #ifdef _SCREEN_SPACE_OCCLUSION
                ao = SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs));
                #endif
                return half4(MixFog(GroundLight(c, normalize(i.n.xyz), i.ws, ao, shine), i.n.w), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragD
            half4 FragD(V i) : SV_Target { Gaps(i); return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragN
            half4 FragN(V i) : SV_Target { Gaps(i); return half4(normalize(i.n.xyz), 0); }
            ENDHLSL
        }
    }
}
