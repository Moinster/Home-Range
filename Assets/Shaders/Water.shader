// Ponds, creeks and the sea: moving waves, the sky, trees and banks mirrored in them, glitter of the sun, and the bed showing through where it is shallow.
Shader "HomeRange/Water"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-450" }
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" } Blend One OneMinusSrcAlpha ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Ground.hlsl"
            #include "Coast.hlsl"
            #include "Ultra.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURECUBE(_WSky); SAMPLER(sampler_WSky); TEXTURE2D_ARRAY(_WWaves); SAMPLER(sampler_WWaves); TEXTURE2D(_WRings); SAMPLER(sampler_WRings); float4 _WSize, _WRingAt; float _WFull;     // _WSize: metres of each tile; _WRingAt: corner x, z, size, 1 = there are rings; _WFull: 1 = depth and colour of the scene are there
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half fog : TEXCOORD1; float2 flow : TEXCOORD2; };
            V Vert(A i) { V o; o.ws = TransformObjectToWorld(i.pos.xyz);
                if (_GSea.y > 1.5) { float3 c = CoastAt(o.ws.xz); if (c.x > 0 && c.x < 46) { float near = saturate(3 - distance(o.ws, _WorldSpaceCameraPos) / 110); if (near > 0) { Surf w = SurfAt(o.ws.xz, c.x); o.ws.y += (SurfShape(w.s).x - .18) * w.big * SurfSize(c.x, c.y) * _GSea.z * c.z * 1.15 * near * smoothstep(lerp(.4, 1.5, c.y), lerp(2, 8, c.y), c.x); } } }      // breakers rise out of the flat sheet
 o.cs = TransformWorldToHClip(o.ws); o.fog = ComputeFogFactor(o.cs.z); o.flow = i.n.xz / max(i.n.y, .2); return o; }       // water runs the way its surface leans

            float4 Tile(int t, float2 p, float2 dx, float2 dy) { float z = 1 / _WSize[t]; return SAMPLE_TEXTURE2D_ARRAY_GRAD(_WWaves, sampler_WWaves, p * z, t, dx * z, dy * z); }
            float SceneDepth(float2 u) { return SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, u, 0).r; }
            half3 SceneColor(float2 u) { return SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_LinearClamp, u, 0).rgb; }
            // Slopes x and z, height, and how much rougher it is than one pixel can show
            float4 Ripples(float2 p, float2 dx, float2 dy)
            {
                float4 a = Tile(0, p, dx, dy), b = Tile(1, p, dx, dy); float2 q = float2(p.x * .8 - p.y * .6, p.x * .6 + p.y * .8) * .73 + 5.3, qx = float2(dx.x * .8 - dx.y * .6, dx.x * .6 + dx.y * .8) * .73, qy = float2(dy.x * .8 - dy.y * .6, dy.x * .6 + dy.y * .8) * .73; float4 c = Tile(0, q, qx, qy); c.xy = float2(c.x * .8 + c.y * .6, c.y * .8 - c.x * .6);       // the same tile again, turned and larger, so no pattern repeats
                float4 s = float4((a.xy + c.xy) * .72 + b.xy, a.z + c.z, 0); s.w = max(0, a.w - dot(a.xy, a.xy)) * .52 + max(0, c.w - dot(c.xy, c.xy)) * .52 + max(0, b.w - dot(b.xy, b.xy)); return s;
            }
            float2 Rain(float2 p, float foot)
            {
                float2 s = 0; if (foot > .06) return s; for (int k = 0; k < 2; k++) { float2 q = p * 2.6 + k * 17.3, c = floor(q); float h = Hash(c + k * 31), t = frac(_Time.y * .9 + h), n = floor(_Time.y * .9 + h); float2 at = c + .3 + .4 * float2(Hash(c + n * 3.1), Hash(c + n * 5.7 + 9)); float2 d = q - at; float r = length(d) + 1e-4, w = r - t * .5; s += d / r * sin(w * 55) * exp(-w * w * 260) * (1 - t) * .5; } return s * saturate(1.5 - foot * 25);
            }
            float2 Screen(float4 c) { float2 u = c.xy / c.w * .5 + .5;
                #if UNITY_UV_STARTS_AT_TOP
                u.y = 1 - u.y;
                #endif
                return u; }
            // Follow the mirrored line of sight over the picture until it runs into something
            half4 Mirror(float3 ws, float3 r, float2 pixel)
            {
                int steps = _Ultra > .5 ? 72 : 30; float grow = _Ultra > .5 ? 1.075 : 1.2, t = _Ultra > .5 ? .06 : .15, step = _Ultra > .5 ? .14 : .28, was = 0, noise = InterleavedGradientNoise(pixel, 0); t += step * noise;
                [loop] for (int i = 0; i < steps; i++)
                {
                    float4 c = mul(UNITY_MATRIX_VP, float4(ws + r * t, 1)); if (c.w < .1) break; float2 u = Screen(c); if (any(u < 0) || any(u > 1)) break; float gap = c.w - LinearEyeDepth(SceneDepth(u), _ZBufferParams);
                    if (gap > 0 && gap < step * 1.6 + .25)
                    {
                        float lo = was, hi = t; [unroll] for (int k = 0; k < 5; k++) { float m = (lo + hi) * .5; float4 e = mul(UNITY_MATRIX_VP, float4(ws + r * m, 1)); if (e.w > LinearEyeDepth(SceneDepth(Screen(e)), _ZBufferParams)) hi = m; else lo = m; }
                        u = Screen(mul(UNITY_MATRIX_VP, float4(ws + r * hi, 1))); float2 side = min(u, 1 - u); return half4(SceneColor(u), saturate(side.x * 12) * saturate(side.y * 9));
                    }
                    was = t; step *= grow; t += step;
                }
                return 0;
            }
            // The mirror (WaterMirror): the course as an eye below the water sees it. Every wave looks at the picture where its own bent line of sight ends
            TEXTURE2D(_WMirror); SAMPLER(sampler_WMirror); float4x4 _WMirrorVP; float4 _WMirrorAt;       // height, how much, pixels to a slope of 1, how far waves bend it
            float2 InMirror(float3 p) { float4 c = mul(_WMirrorVP, float4(p, 1)); return c.xy / max(c.w, 1e-3) * float2(.5, -.5) + .5; }
            half4 Planar(float3 ws, float3 v, float3 r, float rough, float eye)
            {
                float3 w = float3(ws.x, _WMirrorAt.x, ws.z), to = normalize(lerp(reflect(-v, float3(0, 1, 0)), r, _WMirrorAt.w)); float2 u = InMirror(w); float far = SAMPLE_TEXTURE2D_LOD(_WMirror, sampler_WMirror, saturate(u), 0).a;
                [unroll] for (int k = 0; k < 2; k++) { u = InMirror(w + to * far); far = SAMPLE_TEXTURE2D_LOD(_WMirror, sampler_WMirror, saturate(u), 0).a; }
                float2 side = min(u, 1 - u); float blur = log2(max(1, sqrt(rough) * .06 * _WMirrorAt.z * far / (far + eye))); return half4(SAMPLE_TEXTURE2D_LOD(_WMirror, sampler_WMirror, saturate(u), min(blur, 2.5)).rgb, saturate(side.x * 25 + .5) * saturate(side.y * 25 + .5));
            }
            half4 Frag(V i) : SV_Target
            {
                float2 xz = i.ws.xz, shore = ShoreAt(xz); half wet = saturate(shore.x / max(fwidth(shore.x), .008) + .5); clip(wet - .004);
                float2 dx = ddx(xz), dy = ddy(xz); float foot = max(length(dx), length(dy)), eye = i.cs.w; half sea = step(.25, shore.y), surf = sea * smoothstep(.5, 1, shore.y), roller = 0, crest = 0; float3 coast = 0; float reach = 4 * _GLand.z / _GTall.w, off = saturate(shore.x / reach);
                // Waves. Gusts leave darker, rougher patches; close to a bank it is calmer
                float gust = Noise(xz * .035 - _GWind.xy * _Time.y * .12) * .65 + Noise(xz * .11 - _GWind.xy * _Time.y * .3) * .35; float amp = lerp(.45, 1.25, smoothstep(.25, .7, gust)) * lerp(.35, 1, off);
                float run = length(i.flow); float2 way = i.flow / max(run, 1e-4) * saturate(run * 14) * 1.1 * (1 - sea); float4 w;
                [branch] if (dot(way, way) > .0016) { float a = frac(_Time.y * .4), b = frac(a + .5), m = abs(a * 2 - 1); w = lerp(Ripples(xz - way * a * 2.5, dx, dy), Ripples(xz - way * b * 2.5 + 3.7, dx, dy), m); amp = max(amp, .7 + saturate(run * 5)); } else w = Ripples(xz, dx, dy);
                float2 s = w.xy * amp; float rough = w.w * amp * amp, high = 0;
                [branch] if (sea > .5) { float4 a = Tile(2, xz, dx, dy), b = Tile(3, xz, dx, dy); float k = lerp(.5, 1, off); s += (a.xy + b.xy) * k; rough += (max(0, a.w - dot(a.xy, a.xy)) + max(0, b.w - dot(b.xy, b.xy))) * k * k; high = a.z + b.z; }
                // Breakers running ashore
                Surf wave = (Surf)0; [branch] if (sea > .5 && _GSea.y > .5)
                {
                    surf = 0; coast = CoastAt(xz); [branch] if (coast.x < 46)
                    {
                        if (shore.x < reach * .9) coast.x = lerp(shore.x, coast.x, smoothstep(.5, .9, shore.x / reach)); wave = SurfAt(xz, coast.x); float2 to = float2(CoastAt(xz + float2(2, 0)).x - CoastAt(xz - float2(2, 0)).x, CoastAt(xz + float2(0, 2)).x - CoastAt(xz - float2(0, 2)).x) * .25; float size = wave.big * SurfSize(coast.x, coast.y) * coast.z; float2 shape = SurfShape(wave.s); roller = size; crest = shape.x * size;
                        s += to * shape.y * size * _GSea.z * 1.3 / sqrt(max(coast.x, 3)) * saturate(2 - foot * .5); high += crest * 1.6;
                    }
                }
                if (_WRingAt.w > .5) { float2 u = (xz - _WRingAt.xy) / _WRingAt.z; if (all(u > .01) && all(u < .99)) { float e = 1 / 256.0, d = 2 * _WRingAt.z / 256; s -= -float2(SAMPLE_TEXTURE2D_LOD(_WRings, sampler_WRings, u + float2(e, 0), 0).r - SAMPLE_TEXTURE2D_LOD(_WRings, sampler_WRings, u - float2(e, 0), 0).r, SAMPLE_TEXTURE2D_LOD(_WRings, sampler_WRings, u + float2(0, e), 0).r - SAMPLE_TEXTURE2D_LOD(_WRings, sampler_WRings, u - float2(0, e), 0).r) / d * 1.9 * saturate(2 - foot * 8); } }
                if (_GWind.w > .5) { s += Rain(xz, foot); rough += .004; }
                float3 n = normalize(float3(-s.x, 1, -s.y)), v = GetWorldSpaceNormalizeViewDir(i.ws); float nv = max(dot(n, v), .02); Light l = SunAt(i.ws); half3 sun = l.color * l.shadowAttenuation;
                float f = .02 + .98 * pow(1 - nv, 5 * exp(-2.69 * sqrt(rough))) / (1 + 22.7 * pow(rough, .75));
                // What it mirrors
                float3 r = reflect(-v, n); r.y = abs(r.y) + .015; r = normalize(r); half3 sky = min(SAMPLE_TEXTURECUBE_LOD(_WSky, sampler_WSky, r, 1 + sqrt(rough) * 9).rgb, 3); half4 glassy = 0; half flat1 = _WMirrorAt.y * (1 - smoothstep(.03 + .6 * sea, .12 + 1.4 * sea, abs(i.ws.y - _WMirrorAt.x))); [branch] if (flat1 > .004h) { glassy = Planar(i.ws, v, r, rough, eye); glassy.a *= flat1; } [branch] if (_WFull > .5 && glassy.a < .99h) { float3 rs = normalize(lerp(reflect(-v, float3(0, 1, 0)), r, .6)); half4 m = Mirror(i.ws, rs, i.cs.xy); [branch] if (_Ultra > .5 && m.a < .5h) { half4 m2 = Mirror(i.ws, normalize(lerp(reflect(-v, float3(0, 1, 0)), r, .15)), i.cs.xy); m = lerp(m2, m, m.a); } sky = lerp(sky, m.rgb, m.a); } sky = lerp(sky, glassy.rgb, glassy.a);
                // What it lets through: the bed, less and less with depth
                half3 murk = lerp(half3(2.3, 1.55, 2.2), half3(1.5, .42, .36), sea), deep = lerp(_GColor[12].rgb, lerp(_GColor[15].rgb, _GColor[16].rgb, surf), sea); float2 at = GetNormalizedScreenSpaceUV(i.cs); half3 through = 0, clear; float more = 1 + max(0, shore.x) * 1.4; if (sea > .5 && _GSea.y > .5) more = 1 + max(0, coast.x) * lerp(1.4, .5, coast.y) - .7 * coast.y;
                if (_WFull > .5)
                {
                    float d0 = max(0, LinearEyeDepth(SceneDepth(at), _ZBufferParams) - eye); float2 bent = saturate(at + s * float2(.35, -.35) * saturate(d0) / max(eye, 1)); float d1 = LinearEyeDepth(SceneDepth(bent), _ZBufferParams) - eye; if (d1 < 0) { d1 = d0; bent = at; }
                    clear = exp(-murk * d1 * more); through = SceneColor(bent) * clear;
                }
                else clear = exp(-murk * max(0, shore.x) * .6 * more);
                half3 up = SampleSH(half3(0, 1, 0)); half glow = sea * saturate(high * .5 + .1) * pow(saturate(dot(v, -normalize(l.direction + n * .4))), 3); half3 body = deep * (up + sun * (.35h + .3h * saturate(l.direction.y))) + half3(.02, .10, .08) * sun * glow; body *= 1 - clear;
                // The sun: one small disc, or thousands of sparks where the waves are finer than a pixel
                float3 hv = normalize(l.direction + v); float nh = saturate(dot(n, hv)), a2 = .00035 + rough * 2, dn = nh * nh * (a2 - 1) + 1, fh = .02 + .98 * pow(1 - saturate(dot(hv, v)), 5); float spark = min(a2 / (3.14159 * dn * dn) * fh / (4 * max(nv, .15)), 18) * saturate(l.direction.y * 8); 
                half3 c = (through + body) * (1 - f) + sky * f + sun * spark; half solid = _WFull > .5 ? 1 : 1 - (1 - f) * dot(clear, .3333h);
                // Foam: surf rolling in, and white tops when it blows
                [branch] if (sea > .5)
                {
                    float t = _Time.y * (.4 + _GWind.z), calm = saturate(foot * .35); half lace = Noise(xz * 1.1 + t * .35 + s * 2) * .55h + Noise(xz * 3.3 - t * .5) * .3h + Noise(xz * 9) * .15h, roll = sin(_Time.y * .55 + Noise(xz * .06) * 9 + Noise(xz * .25) * 2) * .5h + .5h;
                    half white = 0; [branch] if (roller > .01)
                    {
                        // The crest topples and leaves a sheet of foam that tears open and fades
                        float2 q = xz + s * .5; half tear = Noise(q * .8 + wave.k * 3.1) * .42h + Noise(q * 2.3 - wave.k) * .33h + Noise(q * 6.7) * .25h, web = 1 - abs(Noise(q * 1.5 + 5) - .5h) * 2; tear = lerp(tear, tear * .55h + web * .45h, saturate(wave.s * .4)); tear = lerp(tear, .5h, calm * .8h);
                        half over = smoothstep(lerp(7, 26, coast.y), lerp(3, 15, coast.y), coast.x) * smoothstep(.2h, .5h, wave.big * coast.z), age = saturate(wave.s / (_GSea.w * .72)), lip = smoothstep(-.42, -.12, wave.s) * smoothstep(.9, .2, wave.s), last = wave.s < 0 ? saturate(1 + wave.s / (_GSea.w * .35)) * .12h : pow(1 - age, 1.4); half much = over * max(lip * .98h, last * .8h);
                        white = smoothstep(1 - much, 1.32h - much, tear + .12h) * saturate(much * 3); half edge = smoothstep(1.6, .1, coast.x) * coast.z * (.3h + .6h * saturate(1 - abs(wave.s) * .5)) * (1 - .6h * coast.y); white = max(white, smoothstep(1 - edge, 1.3h - edge, tear + .1h));
                    }
                    // Whatever stands in the sea has a collar of foam
                    if (_WFull > .5 && _GSea.y > .5 && eye < 400) { float gap = LinearEyeDepth(SceneDepth(at), _ZBufferParams) - eye, w2 = .5 + .35 * sin(_Time.y * .8 + Noise(xz * .2) * 6); half ring = saturate(1 - gap * saturate(v.y * 1.5 + .15) / w2) * step(3, coast.x); white = max(white, smoothstep(.45h, .8h, ring * .75h + lace * .5h) * .8h); }
                    half foam = white + surf * smoothstep(.40h, .85h, lace + roll * .22h) * .8h + (1 - surf) * smoothstep(.55h, 1.1h, high * .7h + dot(s, _GWind.xy) * -.6h + lace * .7h) * saturate(_GWind.z * 2 - .4h) * (1 - calm); foam = saturate(foam) * .9h; c = lerp(c, half3(.74, .77, .77) * (.66h + .42h * smoothstep(.25h, .75h, lace)) * (up + sun * saturate(l.direction.y) * .8h), foam); solid = lerp(solid, 1, foam);
                }
                // Out at sea the haze takes the colour of the sky behind it, so the horizon melts away
                [branch] if (sea > .5 && _GSea.y > .5 && eye > 60) { float3 e = -v; e.y = max(e.y, .012); half3 mist = min(SAMPLE_TEXTURECUBE_LOD(_WSky, sampler_WSky, normalize(e), 2.5).rgb, 2.5); float far2 = distance(i.ws, _WorldSpaceCameraPos), thick = unity_FogParams.x * far2 * 1.25; half clearAir = saturate(exp2(-thick * thick)); half m = smoothstep(150, 1100, far2); half3 plain = MixFog(c, i.fog); return half4(lerp(plain, lerp(mist, c, clearAir), m) * wet, solid * wet); }
                return half4(MixFog(c, i.fog) * wet, solid * wet);
            }
            ENDHLSL
        }
    }
}
