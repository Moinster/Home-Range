// Loose bunches of tall grass, out where the single blades have ended. Each blade of a bunch asks the ground for its colour and height, bends in the same gusts, and sinks away before the last bunch ends.
Shader "HomeRange/Straw"
{
    Properties { _BaseMap("Not used", 2D) = "white" {} _BaseColor("Not used", Color) = (1,1,1,1) }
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
            float4 _GReach; TEXTURE2D(_GTuft);
            struct A { float3 pos : POSITION; float2 root : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };     // root: where the blade stands; c: its turn to go, how far up, a number of its own
            V Vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i); V o = (V)0; float3 foot = TransformObjectToWorld(float3(i.root.x, 0, i.root.y)), w = TransformObjectToWorld(i.pos); float2 xz = foot.xz; float t = i.c.g, turn = frac(i.c.r + Hash(xz)), d = distance(_WorldSpaceCameraPos, foot), here = saturate(((_GReach.y - d) / (_GReach.y * .4) * 1.5 - turn) * 2); float4 cl; half pe;
                // None on paths, mown grass and bare rock, also where a bunch stands across the edge
                if (here <= 0 || SAMPLE_TEXTURE2D_LOD(_GTuft, sampler_LinearClamp, (xz - _GLand.xy) / _GLand.z, 0).r < .6 || KindAt(xz) != 11) { o.cs = float4(0, 0, -2, 1); return o; } float ground = HeightAt(xz); if (RockAt(float3(xz.x, ground, xz.y), .05, cl, pe) > .4) { o.cs = float4(0, 0, -2, 1); return o; }
                float h = length(UNITY_MATRIX_M._m01_m11_m21) * i.c.a * here; float2 lean = (w.xz - foot.xz) * t * here + _GWind.xy * Gusting(xz, i.c.b, turn * 6.28) * h * .9 * t; w.y = ground + h * t * (1 - .35 * dot(lean, lean) / max(h * h, 1e-5)); w.xz = (t > .5 ? foot.xz : w.xz) + lean;
                o.c = BladeColor(11, xz, t, float2(i.c.b, turn)); o.n = NormalAt(xz); o.ws = w; o.cs = TransformWorldToHClip(w); o.tFog = half3(t, ComputeFogFactor(o.cs.z), 0); return o;
            }
            ENDHLSL
        }
    }
}
