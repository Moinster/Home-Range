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
            #include "Ground.hlsl"
            #include "Ultra.hlsl"
            float4 _GBlade[KINDS];      // height, width (metres), share of blades that grow, how far they lean
            float4 _GBall;              // the ball lies in a small dip, so it can be seen
            float4 _GReach;             // how far out grass is drawn
            struct A { float3 pos : POSITION; float4 r : TEXCOORD0; float2 lod : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 c : TEXCOORD1; half3 n : TEXCOORD2; half3 tFog : TEXCOORD3; };
            V Vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); float3 w = TransformObjectToWorld(float3(i.pos.x, 0, i.pos.z)); float2 xz = w.xz; float t = i.pos.y, wide = i.lod.x;
                int k = KindAt(xz); if (k != 12 && k != 3 && k != 8 && k != 9 && k != 1 && k != 2 && k != 5 && k != 10) k = KindPixel((int2)floor((xz + (i.r.zw - .5) * .1 - _GLand.xy) / _GLand.z * _GTall.w)); float4 b = _GBlade[k]; float d = distance(_WorldSpaceCameraPos.xz, xz), clump = Noise(xz * 1.7) * .7 + Noise(xz * 6) * .3;
                float grow = saturate((_GReach.x - d) / (_GReach.x * .3)); o = (V)0;
                float4 cl; half pe; if (k == 12 || RockAt(float3(xz.x, HeightAt(xz), xz.y), .05, cl, pe) > .4 || i.r.y > b.z * lerp(1, .35 + 1.3 * clump, k == 0 || k > 9 || k == 4 ? .8 : .2) || grow <= 0 || b.x <= 0) { o.cs = float4(0, 0, -2, 1); return o; }
                float h = b.x * (.65 + .7 * i.r.z) * (k == 0 || k == 11 ? .6 + .8 * clump : 1) * grow, dip = distance(xz, _GBall.xz); h *= lerp(.12, 1, smoothstep(.03, .03 + min(.16, b.x * 1.6), dip));
                float a = i.r.w * 6.2832; float2 side = float2(cos(a), sin(a)), right = normalize(UNITY_MATRIX_V[0].xz + 1e-5); side = normalize(side * .7 + right * (dot(side, right) < 0 ? -1 : 1));
                float2 lean = float2(cos(a * 7.3), sin(a * 7.3)) * b.w * h * (.4 + i.r.z);
                float gust = Noise(xz * .12 - _GWind.xy * _Time.y * (1.2 + 5 * _GWind.z)), bend = _GWind.z * (.25 + 1.1 * gust) + _GWind.z * .12 * sin(_Time.y * (5 + 6 * i.r.z) + a * 3); lean += _GWind.xy * bend * h * .9;
                w.y = HeightAt(xz) - .004; w.xz += side * i.r.x * b.y * wide * (1 - t * .85) + lean * t * t; w.y += h * t * (1 - .35 * dot(lean, lean) / max(h * h, 1e-5) * t);
                half3 c = KindColor(k, xz, 0); c *= .78h + .5h * (half)frac(i.r.z * 7.7 + i.r.w * 3.1); if (k == 0 || k == 4 || k == 10) c = lerp(c, c * half3(1.7, 1.2, .8), step(.93, frac(i.r.w * 13.7))); if (k == 11) c = lerp(c * half3(.55, .9, .5), c * half3(1.3, 1.15, 1), smoothstep(.1, .8, t));
                bool cut = k == 1 || k == 5 || k == 9 || k == 10; o.c = c * (cut ? lerp(.62h, 1.42h, t) : lerp(.42h, 1.7h, t)) * lerp(1, half3(1.06, 1, .86), t); o.n = normalize(NormalAt(xz) + float3(side.y, 0, -side.x) * .25 * (i.r.z - .5)); o.ws = w; o.cs = TransformWorldToHClip(w); o.tFog = half3(t, ComputeFogFactor(o.cs.z), i.r.x); return o;
            }
            half4 Frag(V i) : SV_Target
            {
                Light l = SunAt(i.ws); half3 n = normalize(i.n), v = GetWorldSpaceNormalizeViewDir(i.ws); half thru = pow(saturate(dot(-v, l.direction)), 5) * i.tFog.x;
                [branch] if (_Ultra > .5)
                {
                    // Every blade is a small trough: it catches the light on one side, shines a little, and glows when the sun is behind it. Deep in the turf the sky is hidden
                    half shade = Canopy(i.ws.xz), t = i.tFog.x, s = l.shadowAttenuation * lerp(1, Contact(i.cs), .7h); half3 right = normalize(cross(half3(0, 1, 0), v)), b = normalize(n + right * i.tFog.z * .45h), hv = normalize(l.direction + v); half sky = lerp(.55h, 1, t) * (1 - .62h * shade);
                    half3 u = i.c * (l.color * s * (saturate(dot(b, l.direction) * .85h + .15h) + thru * half3(1.05, 1, .45)) + SampleSH(n) * sky + Bounce(half3(0, 0, 1), l, shade) * .5h) + l.color * s * pow(saturate(dot(b, hv)), 28) * t * .055h; return half4(MixFog(u, i.tFog.y), 1);
                }
                half3 c = i.c * (l.color * l.shadowAttenuation * (saturate(dot(n, l.direction) * .85h + .15h) + thru * .8h) + SampleSH(n)); return half4(MixFog(c, i.tFog.y), 1);
            }
            ENDHLSL
        }
    }
}
