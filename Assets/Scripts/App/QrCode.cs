using System.Text;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>A QR code for a short web address (up to 53 letters: version 3, lowest error correction).</summary>
    public static class QrCode
    {
        const int N = 29, Data = 55, Ec = 15;
        public static bool[,] Make(string text)
        {
            var b = Encoding.ASCII.GetBytes(text); if (b.Length > 53) return null; var bits = new StringBuilder("0100"); void Put(int v, int n) { for (int i = n - 1; i >= 0; i--) bits.Append((v >> i & 1) == 1 ? '1' : '0'); }
            Put(b.Length, 8); foreach (var x in b) Put(x, 8); for (int i = 0; i < 4 && bits.Length < Data * 8; i++) bits.Append('0'); while (bits.Length % 8 != 0) bits.Append('0'); for (int i = 0; bits.Length < Data * 8; i++) Put(i % 2 == 0 ? 0xEC : 0x11, 8);
            var d = new byte[Data]; for (int i = 0; i < Data * 8; i++) if (bits[i] == '1') d[i / 8] |= (byte)(128 >> i % 8);
            int Mul(int x, int y) { int z = 0; for (int i = 7; i >= 0; i--) { z = z << 1 ^ (z >> 7) * 0x11D; z ^= (y >> i & 1) * x; } return z; }
            var gen = new int[Ec]; gen[Ec - 1] = 1; int root = 1; for (int i = 0; i < Ec; i++) { for (int j = 0; j < Ec; j++) { gen[j] = Mul(gen[j], root); if (j + 1 < Ec) gen[j] ^= gen[j + 1]; } root = Mul(root, 2); }
            var rem = new int[Ec]; foreach (var x in d) { int f = x ^ rem[0]; for (int j = 0; j < Ec - 1; j++) rem[j] = rem[j + 1]; rem[Ec - 1] = 0; for (int j = 0; j < Ec; j++) rem[j] ^= Mul(gen[j], f); }
            foreach (var x in rem) Put(x, 8);
            var on = new bool[N, N]; var used = new bool[N, N]; void Set(int x, int y, bool v) { if (x < 0 || y < 0 || x >= N || y >= N) return; on[x, y] = v; used[x, y] = true; }
            for (int i = 0; i < N; i++) { Set(6, i, i % 2 == 0); Set(i, 6, i % 2 == 0); }
            foreach (var (cx, cy) in new[] { (3, 3), (N - 4, 3), (3, N - 4) }) for (int y = -4; y <= 4; y++) for (int x = -4; x <= 4; x++) { int m = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)); Set(cx + x, cy + y, m != 2 && m != 4); }
            for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) Set(22 + x, 22 + y, Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != 1);
            const int form = 0x77C4; bool F(int i) => (form >> i & 1) == 1;
            for (int i = 0; i < 6; i++) Set(8, i, F(i)); Set(8, 7, F(6)); Set(8, 8, F(7)); Set(7, 8, F(8)); for (int i = 9; i < 15; i++) Set(14 - i, 8, F(i)); for (int i = 0; i < 8; i++) Set(N - 1 - i, 8, F(i)); for (int i = 8; i < 15; i++) Set(8, N - 15 + i, F(i)); Set(8, N - 8, true);
            int k = 0; for (int right = N - 1; right >= 1; right -= 2) { if (right == 6) right = 5; for (int v = 0; v < N; v++) for (int j = 0; j < 2; j++) { int x = right - j, y = (right + 1 & 2) == 0 ? N - 1 - v : v; if (used[x, y]) continue; on[x, y] = (k < bits.Length && bits[k] == '1') ^ (x + y) % 2 == 0; k++; } }
            return on;
        }
        public static Texture2D Picture(string text)
        {
            var q = Make(text); if (q == null) return null; const int S = 8, E = 4; int w = (N + E * 2) * S; var t = new Texture2D(w, w, TextureFormat.RGB24, false) { filterMode = FilterMode.Point }; var px = new Color32[w * w];
            for (int y = 0; y < w; y++) for (int x = 0; x < w; x++) { int i = x / S - E, j = N - 1 - (y / S - E); bool dark = i >= 0 && j >= 0 && i < N && j < N && q[i, j]; px[y * w + x] = dark ? new Color32(0, 0, 0, 255) : new Color32(255, 255, 255, 255); }
            t.SetPixels32(px); t.Apply(); return t;
        }
    }
}
