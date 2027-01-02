// The course's ground in one pass: which grass grows where comes straight from the course's own surface map, sharp to the mower's edge.
Shader "HomeRange/Ground"
{
    Properties
    {
        _T0("Rough", 2D) = "grey" {} _T1("Mown", 2D) = "grey" {} _T2("Green", 2D) = "grey" {} _T3("Sand", 2D) = "grey" {} _T4("Woodland", 2D) = "grey" {}
        _N0("Rough normal", 2D) = "bump" {} _N1("Mown normal", 2D) = "bump" {} _N2("Green normal", 2D) = "bump" {} _N3("Sand normal", 2D) = "bump" {} _N4("Woodland normal", 2D) = "bump" {}
        _A0("",Vector)=(1,1,1,1) _A1("",Vector)=(1,1,1,1) _A2("",Vector)=(1,1,1,1) _A3("",Vector)=(1,1,1,1) _A4("",Vector)=(1,1,1,1)
        [HideInInspector] _TerrainHolesTexture("Holes", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry-100" "TerrainCompatible"="True" "SplatCount"="8" }
        HLSLINCLUDE
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma instancing_options norenderinglayer assumeuniformscaling nomatrices nolightprobe nolightmap
        #include "Ground.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/UnityInstancing.hlsl"
        #ifdef UNITY_INSTANCING_ENABLED
        TEXTURE2D(_TerrainHeightmapTexture); float4 _TerrainHeightmapRecipSize, _TerrainHeightmapScale;
        #endif
        UNITY_INSTANCING_BUFFER_START(Terrain) UNITY_DEFINE_INSTANCED_PROP(float4, _TerrainPatchInstanceData) UNITY_INSTANCING_BUFFER_END(Terrain)
        struct A { float4 pos : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half fog : TEXCOORD1; };
        V Vert(A i)
        {
            V o; UNITY_SETUP_INSTANCE_ID(i); float3 p = i.pos.xyz;
            #ifdef UNITY_INSTANCING_ENABLED
            float4 d = UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData); float2 s = (i.pos.xy + d.xy) * d.z; float h = UnpackHeightmap(_TerrainHeightmapTexture.Load(int3(s, 0)));
            p = float3(s.x * _TerrainHeightmapScale.x, h * _TerrainHeightmapScale.y, s.y * _TerrainHeightmapScale.z);
            #endif
            o.ws = TransformObjectToWorld(p); o.cs = TransformWorldToHClip(o.ws); o.fog = ComputeFogFactor(o.cs.z); return o;
        }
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
            #pragma multi_compile_local_fragment _ _OWN_GROUND
            #include "Coast.hlsl"
            #include "Ultra.hlsl"
            TEXTURECUBE(_WSky); SAMPLER(sampler_WSky); float _WFull;
            TEXTURE2D(_T0); TEXTURE2D(_T1); TEXTURE2D(_T2); TEXTURE2D(_T3); TEXTURE2D(_T4); TEXTURE2D(_N0); TEXTURE2D(_N1); TEXTURE2D(_N2); TEXTURE2D(_N3); TEXTURE2D(_N4); SAMPLER(sampler_T0); SAMPLER(sampler_N0);
            TEXTURE2D(_GFar); TEXTURE2D(_GBare); SAMPLER(sampler_GFar); half4 _A0, _A1, _A2, _A3, _A4;
            // A designer's own ground: seven more pictures, and for every kind which one it has, how often it repeats, how rough it is, and whether it is their own
            #ifdef _OWN_GROUND
            float4 _GHow[KINDS]; half4 _A5, _A6, _A7, _A8, _A9, _A10, _A11; TEXTURE2D(_T5); TEXTURE2D(_T6); TEXTURE2D(_T7); TEXTURE2D(_T8); TEXTURE2D(_T9); TEXTURE2D(_T10); TEXTURE2D(_T11); TEXTURE2D(_N5); TEXTURE2D(_N6); TEXTURE2D(_N7); TEXTURE2D(_N8); TEXTURE2D(_N9); TEXTURE2D(_N10); TEXTURE2D(_N11);
            #define MORE(q) if (k == q) { c = PICK(_T##q, u).rgb; a = _A##q.rgb; } else
            #define MOREN(q) if (k == q) n = PICK(_N##q, u); else
            #define TEX(k) ((int)(_GHow[k].x + .5))
            #define OFTEN(k) _GHow[k].y
            #define ROUGH(k) (half)_GHow[k].z
            #else
            #define TEX(k) Tex[k]
            #define OFTEN(k) (1 / Tile[k])
            #define ROUGH(k) Bump[k]
            #endif
            static const int Tex[KINDS] = { 0, 1, 2, 3, 4, 1, 1, 1, 3, 1, 1, 0, 2, 3, 3, 2, 2, 1, 3, 3 };
            static const float Tile[KINDS] = { 2.4, 1.6, .9, 2.2, 3.1, 1.3, 1.6, 1.6, 1.7, 1.25, 1.95, 3.2, 1.5, 2.2, 2.6, 1.5, 1.5, 1.9, 1.7, 1.7 };
            static const half Bump[KINDS] = { .9, .6, .45, .6, .8, .5, .6, .6, .3, .5, .75, 1, 0, 0, .6, 0, 0, .7, .2, .2 };
            #define PICK(t, u) SAMPLE_TEXTURE2D_GRAD(t, s, u, dx, dy)
            half3 Albedo(int k, SamplerState s, float2 u, float2 dx, float2 dy) { half3 c, a;
            #ifdef _OWN_GROUND
                [branch] if (k > 4) { MORE(5) MORE(6) MORE(7) MORE(8) MORE(9) MORE(10) { c = PICK(_T11, u).rgb; a = _A11.rgb; } return c / a; }
            #endif
                if (k == 0) { c = PICK(_T0, u).rgb; a = _A0.rgb; } else if (k == 1) { c = PICK(_T1, u).rgb; a = _A1.rgb; } else if (k == 2) { c = PICK(_T2, u).rgb; a = _A2.rgb; } else if (k == 3) { c = PICK(_T3, u).rgb; a = _A3.rgb; } else { c = PICK(_T4, u).rgb; a = _A4.rgb; } return c / a; }
            half3 Bumps(int k, SamplerState s, float2 u, float2 dx, float2 dy, half b) { half4 n;
            #ifdef _OWN_GROUND
                [branch] if (k > 4) { MOREN(5) MOREN(6) MOREN(7) MOREN(8) MOREN(9) MOREN(10) n = PICK(_N11, u); return UnpackNormalScale(n, b); }
            #endif
                if (k == 0) n = PICK(_N0, u); else if (k == 1) n = PICK(_N1, u); else if (k == 2) n = PICK(_N2, u); else if (k == 3) n = PICK(_N3, u); else n = PICK(_N4, u); return UnpackNormalScale(n, b); }
            // One kind of ground on its own: colour, and how it bends the light
            half3 Layer(int k, float2 xz, float foot, float2 dx1, float2 dy1, out half2 bump)
            {
                int t = TEX(k); float z = OFTEN(k); half3 tx = Albedo(t, sampler_T0, xz * z, dx1 * z, dy1 * z); float2 r = float2(xz.x * .8 - xz.y * .6, xz.x * .6 + xz.y * .8) * z * .31; tx *= lerp(1, Albedo(t, sampler_T0, r, dx1 * z * .31, dy1 * z * .31), .55h);     // a second, larger layer hides the repeats
                half show =
                #ifdef _OWN_GROUND
                    _GHow[k].w > .5 ? 1 :
                #endif
                    k == 3 || k == 8 || k == 14 ? .8h : k == 0 || k == 11 ? .85h : k == 2 ? 1 : .9h; bump = Bumps(t, sampler_N0, xz * z, dx1 * z, dy1 * z, ROUGH(k)).xy; return KindColor(k, xz, foot) * lerp(1, tx, show);
            }
            // Still water or the sea: ripples, the sky in it, and the sun. Close to the bank the bed shows through
            half3 Water(float3 ws, float foot, float2 shore)
            {
                float2 xz = ws.xz; half sea = step(.25, shore.y), surf = sea * smoothstep(.5, 1, shore.y);
                float t = _Time.y * (.4 + _GWind.z); half2 rip = half2(Noise(xz * 1.3 + _GWind.xy * -t * 2) + Noise(xz * 4.1 - t) * .5 - .75, Noise(xz * 1.3 + 31 + _GWind.yx * t * 2) + Noise(xz * 4.1 + 57 + t) * .5 - .75) * (.05h + .12h * _GWind.z);
                half calm = saturate(foot * .35); if (sea > .5h) { float2 s = xz + _GWind.xy * -t * 1.5; rip += half2(Noise(s * .16 + t * .13) - Noise(s * .16 + t * .13 + float2(.35, 0)), Noise(s * .16 + t * .13) - Noise(s * .16 + t * .13 + float2(0, .35))) * .55h + half2(Noise(s * .47 - t * .2) - .5, Noise(s * .47 + 23 + t * .2) - .5) * .16h; } rip *= 1 - calm * .75h;      // far away the waves are smaller than a pixel
                half3 wn = normalize(half3(rip.x, 1, rip.y)), v = GetWorldSpaceNormalizeViewDir(ws); half f = .03h + .97h * pow(1 - saturate(dot(wn, v)), 5); half3 r = reflect(-v, wn); r.y = abs(r.y); Light l = SunAt(ws);
                half3 deep = lerp(_GColor[12].rgb, lerp(_GColor[15].rgb, _GColor[16].rgb, surf), sea); deep = lerp(lerp(half3(.055, .05, .032), half3(.16, .15, .11), sea), deep, saturate(shore.x * .75 + .2)); half3 sky = lerp(unity_AmbientEquator.rgb, unity_AmbientSky.rgb, saturate(r.y * 1.6h)) * 1.15h, w0 = lerp(deep * (SampleSH(wn) + l.color * l.shadowAttenuation * .5h), sky, f);
                // Foam: long lines of surf rolling in, broken up, and a few white tops when it blows
                half lace = Noise(xz * 1.1 + t * .35) * .55h + Noise(xz * 3.3 - t * .5) * .3h + Noise(xz * 9) * .15h, roll = sin(_Time.y * .55 + Noise(xz * .06) * 9 + Noise(xz * .25) * 2) * .5h + .5h, foam = surf * smoothstep(.40h, .85h, lace + roll * .22h) * .8h + sea * (1 - surf) * smoothstep(.80h, .86h, Noise(xz * .5 + _GWind.xy * -t) * .6h + lace * .5h) * saturate(_GWind.z * 2 - .5h) * (1 - calm);
                w0 = lerp(w0, half3(.75, .78, .78) * (SampleSH(half3(0, 1, 0)) + l.color * l.shadowAttenuation * saturate(l.direction.y) * .8h), saturate(foam) * .85h); return w0 + (1 - saturate(foam)) * l.color * l.shadowAttenuation * pow(saturate(dot(r, l.direction)), 220) * 2;
            }
            // Where no more blades are drawn, the ground itself looks like standing tall grass: the colour of its upper half, lighter and darker where it stands thick or thin
            TEXTURE2D(_GTuft); SAMPLER(sampler_GTuft); float4 _GReach, _GBlade[KINDS];
            half3 Standing(float2 xz, float foot) { half clump = Noise(xz * 1.7) * .7h + Noise(xz * 6) * .3h, fine = Noise(xz * float2(19, 23)) - .5h; return KindColor(11, xz, foot) * half3(1.45, 1.26, 1.0) * (1 + (clump - .5h) * .5h * saturate(1.6 - foot * .5) + fine * .45h * saturate(1.3 - foot * 6)); }
            half4 Frag(V i) : SV_Target
            {
                float2 xz = i.ws.xz, uv = (xz - _GLand.xy) / _GLand.z, ddx1 = ddx(xz), ddy1 = ddy(xz); float foot = max(length(ddx1), length(ddy1)), cell = _GLand.z / _GTall.w;
                half3 n0 = NormalAt(xz, clamp(foot, .6, 4));
                half far = saturate(foot / cell * .9 - .35); half stone = 0; half3 bend = 0, col = 0; half2 bump = 0; half shine = 0, grit = 0, dewy = 0;
                // Water, with a clean edge too
                float2 shore = ShoreAt(xz); half wet = saturate(shore.x / max(fwidth(shore.x), .008) + .5), gap = saturate(1.5 - foot * .8); if (wet > .998h)
                {
                    // Under water lies mud with stones, or sand in the sea; far away, where a pixel is wider than the bank is deep, the water itself is drawn here too
                    half sea = step(.25, shore.y), show = 1 - smoothstep(.25, .9, foot); half3 bed = 0; if (show < 1) bed = Water(i.ws, foot, shore) * (1 - show);
                    if (show > 0) { half a = Noise(xz * 2.1), b = Noise(xz * 9.7), peb = smoothstep(.62h, .8h, Noise(xz * 6.3 + 40)); half3 g = lerp(lerp(half3(.085, .072, .042), half3(.13, .115, .07), a), half3(.17, .165, .14), peb * .6h) * (.8h + .4h * b); g = lerp(g, _GColor[14].rgb * (.72h + .2h * a), sea); half4 by = SAMPLE_TEXTURE2D_LOD(_GCliff, sampler_LinearClamp, uv, 0); g = lerp(g, half3(.060, .058, .046) * (.6h + .8h * b), smoothstep(.12h, .4h, by.r + a * .1h)); /* at the foot of a cliff the bed is rock */ bed += GroundLight(g, normalize(half3(n0.x, n0.y + .5h, n0.z)), i.ws, 1, .05h) * show; }
                    // Sunlight that the waves gather into moving lines
                    [branch] if (_Ultra > .5 && show > 0) { float2 q = xz * 2.3; float t = _Time.y * .55; float a = 1 - abs(Noise(q + float2(t, t * .6) + Noise(q * .7 - t) * 1.3) * 2 - 1), b = 1 - abs(Noise(q * 1.37 - float2(t * .8, -t) + 19) * 2 - 1); bed *= 1 + show * pow(saturate(a * b), 5) * 2.2h * saturate(shore.x * 2) * exp(-max(0, shore.x) * .35) * SunAt(i.ws).shadowAttenuation; }
                    return half4(MixFog(bed, i.fog), 1);
                }
                // Bunkers, paths and tees lie on top with a clean edge, one pixel soft
                float3 rim = EdgeAt(xz), soft = max(fwidth(rim), .008); rim += (Noise(xz * 11) - .5) * float3(.035, .012, .02) * saturate(1.5 - foot * 12); half3 over = saturate(rim / soft + .5); over.y *= 1 - over.x; over.z *= 1 - over.x - over.y; half open = 1 - over.x - over.y - over.z, gone = saturate(foot / cell * .4 - 1);
                // The cuts of grass, one inside the other: first cut, fairway, fringe, green
                float4 cut = MownAt(xz), thin = max(fwidth(cut), .008); cut += (Noise(xz * 17) - .5) * .025 * saturate(1.5 - foot * 12); half4 mown = saturate(cut / thin + .5); mown.x *= open; half bare = open - mown.x; mown.y *= bare; bare -= mown.y; mown.z *= bare; bare -= mown.z; mown.w *= bare; bare -= mown.w;
                if (far < 1 && bare > .004)
                {
                    float2 wob = (float2(Noise(xz * 3.1), Noise(xz * 3.1 + 17)) - .5) * .9, p = uv * _GTall.w - .5 + wob; int2 q = (int2)floor(p); float2 f = smoothstep(.22, .78, frac(p));
                    int ids[4] = { KindPixel(q), KindPixel(q + int2(1, 0)), KindPixel(q + int2(0, 1)), KindPixel(q + int2(1, 1)) }; half w[4] = { (1 - f.x) * (1 - f.y), f.x * (1 - f.y), (1 - f.x) * f.y, f.x * f.y };
                    [unroll] for (int a = 0; a < 4; a++)
                    {
                        [unroll] for (int b = a + 1; b < 4; b++) if (ids[b] == ids[a]) { w[a] += w[b]; w[b] = 0; }
                        [branch] if (w[a] > .004)
                        {
                            int k = ids[a]; if (k == 12 || k == 15 || k == 16) k = 0; half2 b1; col += w[a] * Layer(k, xz, foot, ddx1, ddy1, b1); bump += w[a] * b1;
                            grit += w[a] * (k == 3 ? 1 : k == 14 ? .7h : 0); dewy += w[a] * (k == 2 ? 1 : k == 5 ? .6h : 0); shine += w[a] * (k == 8 ? .3h : k == 2 ? .12h : .05h);
                        }
                    }
                }
                                if (far > 0) { half4 g = SAMPLE_TEXTURE2D(_GBare, sampler_GFar, uv); col = lerp(col, Patchy(g.rgb, g.a, xz) * (1 - .3h * _GWind.w), far); bump *= 1 - far; shine = lerp(shine, .05h, far); }
                if (bare < .996h && gone < 1)
                {
                    half2 b1 = 0, b2 = 0, b3 = 0; half3 s1 = 0, p1 = 0, t1 = 0; if (over.z > .004h) t1 = Layer(9, xz, foot, ddx1, ddy1, b3); if (over.x > .004h) s1 = Layer(3, xz, foot, ddx1, ddy1, b1); if (over.y > .004h) p1 = Layer(8, xz, foot, ddx1, ddy1, b2);
                    // Turf is cut down to the sand: a line of earth, and the shadow it throws when the sun stands behind it
                    half close = saturate(1.5 - foot * 7); if (over.x > .004h && close > 0) { float2 g = float2(EdgeAt(xz + float2(.15, 0)).x - rim.x, EdgeAt(xz + float2(0, .15)).x - rim.x) / .15; half3 sun = GetMainLight().direction; half drop = saturate(dot(g, -sun.xz) / max(.25, sun.y)) * .16h; s1 *= lerp(1, lerp(.5h, 1, smoothstep(0, .05 + drop, rim.x)), close); s1 = lerp(s1, half3(.10, .075, .04), (1 - smoothstep(.005, .03, rim.x)) * .75h * close); }
                    p1 *= 1 - .3h * (1 - smoothstep(0, .05, rim.y)) * close; col = col * bare + s1 * over.x + p1 * over.y + t1 * over.z; bump = bump * bare + b1 * over.x + b2 * over.y + b3 * over.z; shine = shine * bare + .05h * over.x + .3h * over.y + .05h * over.z;
                    static const int Cut[4] = { 2, 5, 1, 10 }; [unroll] for (int m = 0; m < 4; m++) { [branch] if (mown[m] > .004h) { half2 b4; half3 g1 = Layer(Cut[m], xz, foot, ddx1, ddy1, b4); g1 *= 1 - .22h * (1 - smoothstep(0, .05, cut[m])) * close; col += mown[m] * g1; bump += mown[m] * b4; shine += mown[m] * (m == 0 ? .12h : .05h); } }      // longer grass outside throws a thin shadow on each cut
                }
                grit = grit * bare + over.x; dewy = dewy * bare + mown.x + mown.y * .6h + (mown.z + over.z) * .3h;
                if (gone > 0) { half4 g = SAMPLE_TEXTURE2D(_GFar, sampler_GFar, uv); col = lerp(col, Patchy(g.rgb, g.a, xz) * (1 - .3h * _GWind.w), gone); }
                half stands = SAMPLE_TEXTURE2D(_GTuft, sampler_GTuft, uv).r * bare * saturate(_GBlade[11].x * 3 - .2) * smoothstep(.62, 1, distance(i.ws, _WorldSpaceCameraPos) / _GReach.x); if (stands > .01h) { col = lerp(col, Standing(xz, foot), stands); bump *= 1 - .7h * stands; } else stands = 0;
                // Banks: no grass holds where they are steep, and by the water the ground is damp
                half beside = smoothstep(-.98, -.5, shore.x * _GTall.w / (4 * _GLand.z)), past; float4 cliff; half steep = RockAt(i.ws, foot, cliff, past) * (1 - over.x - over.y - over.z); steep = max(steep, beside * smoothstep(.76h, .6h, n0.y)); [branch] if (steep > .02h)
                {
                    // Between grass and rock lies a hand of dark earth, in the shadow of the turf that hangs over it
                    half3 s5 = Stone(i.ws, n0, cliff, foot, bend); half earth = (1 - smoothstep(.0h, .075h, past)) * step(0, past) * saturate(1.5 - foot * 3); s5 = lerp(s5, half3(.075, .052, .030) * (.7h + .6h * Noise(xz * 5)), earth * .8h); col = lerp(col, s5, steep); stands *= 1 - steep; bump *= 1 - steep; bend *= steep; shine *= 1 - steep;
                }
                float damp = shore.x + (Noise(xz * 2.3) - .5) * .16 * gap; half mud = smoothstep(-.34, -.03, damp); col = lerp(col, lerp(col * .55h, half3(.062, .05, .032), .45h * (1 - steep)), mud); shine += mud * .35h;
                // By the sea: rock that stays dark and wet as high as the waves reach, sand the water has just left, and the foam that runs up the beach
                half3 froth = 0; half white = 0, glaze = 0; [branch] if (_GSea.y > .5 && i.ws.y < _GSea.x + 4)
                {
                    float3 c = CoastAt(xz); float in1 = max(0, -shore.x), reach = 4 * cell; in1 = in1 < reach * .85 ? in1 : max(in1, -c.x); float up = i.ws.y - _GSea.x; [branch] if (c.x > -16 && in1 < 14)
                    {
                        half rough = Noise(xz * .55) * .6h + Noise(xz * 2.7) * .4h, hard = max(steep, stone); float high = (.7 + 1.5 * rough) * _GSea.z * (.4 + .6 * c.z); half soak = smoothstep(high, high * .55, up) * hard; half3 dark = col * half3(.36, .37, .36), weed = lerp(half3(.045, .05, .03), half3(.10, .095, .07), rough); col = lerp(col, dark, soak); col = lerp(col, weed, hard * smoothstep(.55, .12, up + (rough - .5h) * .5) * .75h); shine = lerp(shine, .28h, soak); bump *= 1 - .45h * soak; bend *= 1 - .45h * soak;
                        half soil = 1 - hard; float tide = (1.2 + 5.2 * (.75 + .25 * rough)) * _GSea.z * c.y * c.y * c.z, wetTo = tide * (.86 + .28 * rough) + .5; half moist = smoothstep(wetTo, wetTo * .62, in1) * soil * smoothstep(1.6, 1, up); col *= lerp(1, half3(.52, .50, .47), moist); shine = lerp(shine, .55h, moist * .7h); bump *= 1 - moist * .7h; glaze = moist * .4h;
                        half back; Surf w = SurfAt(xz, 0); float run = SwashAt(w, c, back) + (Noise(xz * .8 + w.k * 5) - .5) * .9 + (Noise(xz * 3.1) - .5) * .25; half film = smoothstep(-.04, .10, run - in1) * soil * smoothstep(1.7, 1.2, up); if (film > .01h) { half tear = Noise(xz * 1.7 + w.k * 3) * .5h + Noise(xz * 5.1 - w.k) * .3h + Noise(xz * 13) * .2h, lip = smoothstep(.55, .05, run - in1), veil = lip * .95h + (1 - lip) * lerp(.5h, .26h, back); white = film * smoothstep(1 - veil, 1.3h - veil, tear + .12h); col *= lerp(1, half3(.80, .88, .90), film); shine = lerp(shine, .95h, film); bump *= 1 - film * .9h; glaze = lerp(glaze, .95h, film); }
                        // A line of dried foam and small stuff where the highest waves stopped
                        half wrack = step(up, 1.6) * smoothstep(.22, .05, abs(in1 - wetTo * 1.04 - (rough - .5h) * .8)) * soil * c.y * step(.62h, Noise(xz * 4.3)) * saturate(1.5 - foot * 5); col = lerp(col, half3(.10, .08, .05), wrack * .6h); froth = half3(.76, .79, .79) * (.72h + .36h * Noise(xz * 6.1)); glaze *= 1 - white;
                    }
                }
                grit *= (1 - steep) * (1 - white) * (1 - .8h * glaze); dewy *= (1 - steep) * (1 - mud) * _GDew; col *= 1 - .13h * dewy; col = lerp(col, froth, white); shine *= 1 - white * .8h;
                half3 n = normalize(half3(n0.x + bump.x, n0.y, n0.z + bump.y) + bend); half ao = 1;
                #ifdef _SCREEN_SPACE_OCCLUSION
                ao = SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs));
                #endif
                // Wet turf: a soft sheen of sky toward the horizon, the sun spread over it, and drops that glitter close by. Sand: single grains that flash
                half3 wetting = 0; half film1 = 0; [branch] if (dewy + grit > .01h)
                {
                    half3 v = GetWorldSpaceNormalizeViewDir(i.ws), hv; Light l = SunAt(i.ws); hv = normalize(l.direction + v); half3 sun = l.color * l.shadowAttenuation * saturate(l.direction.y * 6); half nv = saturate(dot(n, v)), nh = saturate(dot(n, hv));
                    [branch] if (dewy > .01h) { half3 broad = normalize(n0 + (n - n0) * .5h); float3 r = reflect(-v, broad); r.y = abs(r.y); film1 = dewy * (.014h + .22h * pow(1 - saturate(dot(broad, v)), 4.5)) * ao; wetting = min(SAMPLE_TEXTURECUBE_LOD(_WSky, sampler_WSky, r, 4.5).rgb, 1.6) * film1 + sun * dewy * (pow(nh, 14) * .055h + pow(nh, 60) * .10h) * lerp(1, .35h + 1.3h * Noise(xz * 70), saturate(1.5 - foot * 60)); if (_WFull > .5 && foot < .03) wetting += Glint(sun, dewy * Glints(xz, n0, hv, foot, .006, .22h, .8h) * 2.0h * saturate(2 - foot * 70), .60h); }
                    [branch] if (grit > .01h && _WFull > .5 && foot < .2) wetting += Glint(sun, grit * saturate(dot(n, l.direction) * 5) * smoothstep(.4h, .95h, l.shadowAttenuation) * Glints(xz, n, hv, foot, .005, .4h, 1.0h) * 2.5h, .85h);
                }
                [branch] if (_Ultra > .5)
                {
                    // Under trees: less sky, thinner turf, old leaves between the blades
                    half shade = Canopy(xz) * saturate(1 - over.x - over.y - over.z), old = smoothstep(.45h, .95h, shade + (Noise(xz * .9) - .5h) * .5h) * bare; half3 leaf = lerp(half3(.115, .078, .040), half3(.060, .044, .026), Noise(xz * 7.3)) * (.75h + .5h * Noise(xz * 23)); col = lerp(col, leaf, old * .55h * (1 - steep)); Light l = SunAt(i.ws); half s = l.shadowAttenuation, small = lerp(1, Contact(i.cs), .85h);
                    half3 v = GetWorldSpaceNormalizeViewDir(i.ws), hv = normalize(l.direction + v); half sh = saturate(shine + _GWind.w * .3h), d = saturate(dot(n, l.direction) * .92h + .08h), sp = pow(saturate(dot(n, hv)), lerp(18, 90, sh)) * sh * d, rim = pow(1 - saturate(dot(n, v)), 5) * sh; half3 u = (col * d + sp * .5h) * l.color * s * small * lerp(1, ao, .4h) + col * SampleSH(n) * ao * (1 - .62h * Canopy(xz)) + SampleSH(half3(0, 1, 0)) * rim * .12h;
                    if (glaze > .01h) { float3 r = reflect(-v, n); r.y = abs(r.y); u = lerp(u, min(SAMPLE_TEXTURECUBE_LOD(_WSky, sampler_WSky, r, 2.5).rgb, 2.5), glaze * (.02h + .98h * pow(1 - saturate(dot(n, v)), 5)) * ao); } if (stands > .01h) u += col * l.color * s * small * stands * pow(saturate(dot(-v, l.direction)), 5) * .75h * half3(1.05, 1, .45); u = u * (1 - film1) + wetting; return half4(MixFog(u, i.fog), 1);
                }
                half3 lit = GroundLight(col, n, i.ws, ao, saturate(shine + _GWind.w * .3h)); [branch] if (stands > .01h) { Light l = SunAt(i.ws); lit += col * l.color * l.shadowAttenuation * stands * pow(saturate(dot(-GetWorldSpaceNormalizeViewDir(i.ws), l.direction)), 5) * .6h; } /* the sun behind tall grass shines through its tips */ [branch] if (glaze > .01h) { half3 v = GetWorldSpaceNormalizeViewDir(i.ws); float3 r = reflect(-v, n); r.y = abs(r.y); lit = lerp(lit, min(SAMPLE_TEXTURECUBE_LOD(_WSky, sampler_WSky, r, 2.5).rgb, 2.5), glaze * (.02h + .98h * pow(1 - saturate(dot(n, v)), 5)) * ao); } /* wet sand mirrors the sky */ lit = lit * (1 - film1) + wetting; return half4(MixFog(lit, i.fog), 1);
            }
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
            half4 FragN(V i) : SV_Target { return half4(NormalAt(i.ws.xz), 0); }
            ENDHLSL
        }
    }
}
