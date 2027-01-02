// Real blades around the camera. Each one asks the ground what grows where it stands: that decides its height, width, how thick it grows and its colour.
Shader "HomeRange/Grass"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Blade.hlsl"
            float4 _GBall;              // the ball lies in a small dip, so it can be seen
            float4 _GReach;             // how far out grass is drawn, and bunches of tall grass
            float4 _GStep;              // where each thickness of grass hands over to the next
            struct A { float3 pos : POSITION; float4 r : TEXCOORD0; float2 lod : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float Over(float d, float at) { return saturate((d - at * .8) / (at * .3)); }
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); o = (V)0; float3 w = TransformObjectToWorld(float3(i.pos.x, 0, i.pos.z)); float2 xz = w.xz; float t = i.pos.y, wide = i.lod.x, d = distance(_WorldSpaceCameraPos.xz, xz);
                // Thick grass close by, fewer and wider blades farther out. Where one hands over to the next, blades of the one sink away while blades of the other come up, each in its turn, so nothing jumps
                int lv = (int)(i.lod.y + .5); float turn = frac(i.r.w * 91.7 + i.r.y * 17.3), here = 1; if (lv > 0) here = saturate((Over(d, _GStep[lv - 1]) * 1.4 - turn) * 2.5); if (lv < 3) here *= saturate(((1 - Over(d, _GStep[lv])) * 1.4 - turn) * 2.5); if (here <= 0) { o.cs = float4(0, 0, -2, 1); return o; }
                int k = KindAt(xz); if (k != 12 && k != 3 && k != 8 && k != 9 && k != 1 && k != 2 && k != 5 && k != 10) k = KindPixel((int2)floor((xz + (i.r.zw - .5) * .1 - _GLand.xy) / _GLand.z * _GTall.w)); float4 b = _GBlade[k]; float clump = Noise(xz * 1.7) * .7 + Noise(xz * 6) * .3;
                d = length(float2(d, _WorldSpaceCameraPos.y - HeightAt(xz))); float grow = saturate((_GReach.x - d) / (_GReach.x * .3)) * here;
                float4 cl; half pe; if (k == 12 || RockAt(float3(xz.x, HeightAt(xz), xz.y), .05, cl, pe) > .4 || i.r.y > b.z * lerp(1, .35 + 1.3 * clump, k == 0 || k > 9 || k == 4 ? .8 : .2) || grow <= 0 || b.x <= 0) { o.cs = float4(0, 0, -2, 1); return o; }
                float h = b.x * (.65 + .7 * i.r.z) * (k == 0 || k == 11 ? .6 + .8 * clump : 1) * grow, dip = distance(xz, _GBall.xz); h *= lerp(.12, 1, smoothstep(.03, .03 + min(.16, b.x * 1.6), dip));
                float a = i.r.w * 6.2832; float2 side = float2(cos(a), sin(a)), right = normalize(UNITY_MATRIX_V[0].xz + 1e-5); side = normalize(side * .7 + right * (dot(side, right) < 0 ? -1 : 1));
                float2 lean = float2(cos(a * 7.3), sin(a * 7.3)) * b.w * h * (.4 + i.r.z);
                float bend = Gusting(xz, i.r.z, a); lean += _GWind.xy * bend * h * .9;
                w.y = HeightAt(xz) - .004; w.xz += side * i.r.x * b.y * wide * (1 - t * .85) + lean * t * t; w.y += h * t * (1 - .35 * dot(lean, lean) / max(h * h, 1e-5) * t);
                o.c = BladeColor(k, xz, t, i.r.zw); o.n = normalize(NormalAt(xz) + float3(side.y, 0, -side.x) * .25 * (i.r.z - .5)); o.ws = w; o.cs = TransformWorldToHClip(w); o.tFog = half3(t, ComputeFogFactor(o.cs.z), i.r.x); return o;
            }
            ENDHLSL
        }
    }
}
