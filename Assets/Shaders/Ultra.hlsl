// What Ultra adds to every surface: small shadows found on the screen, the shade under trees, and light thrown back by sunlit grass.
#ifndef HOMERANGE_ULTRA
#define HOMERANGE_ULTRA
#ifndef HOMERANGE_GROUND
float4 _GLand;
#endif
float _Ultra, _UScreen;        // 1 = Ultra is on; 1 = this camera has the small shadows
TEXTURE2D(_UContact); TEXTURE2D(_UCanopy);
half Contact(float4 cs) { [branch] if (_UScreen < .5) return 1; return SAMPLE_TEXTURE2D_LOD(_UContact, sampler_LinearClamp, GetNormalizedScreenSpaceUV(cs), 0).r; }
// 0 = open sky, 1 = deep in the woods
half Canopy(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_UCanopy, sampler_LinearClamp, (xz - _GLand.xy) / _GLand.z, 0).r; }
// Sunlit turf lights whatever faces it from above
half3 Bounce(half3 n, Light l, half shade) { return half3(.10, .125, .045) * l.color * saturate(l.direction.y) * (1 - .85h * shade) * (.5h - .5h * n.y); }
#endif
