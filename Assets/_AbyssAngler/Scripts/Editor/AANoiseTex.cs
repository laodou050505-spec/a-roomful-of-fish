// 噪声查找图（11-28 性能：头显 GPU 扛不住每像素几十次程序噪声）
//   256×256 RGBA、可无缝平铺，着色器里一次采样代替一次 5 层 fbm：
//     R = 5 层 fbm（基础 4 格 / 整张）  G = 3 层 fbm（归一到 0~1，同 aaFbm3）  B = 单层值噪声（32 格 / 整张）  A = 另一套种子的 5 层 fbm
//   算法和 AANoise.hlsl 的 vnoise / fbm 一样（格点哈希 + smoothstep 插值、每层振幅减半），只是倍频取整数 2（才能平铺），格点按周期取模。
//   导入：线性（不做 sRGB）、不压缩、平铺、双线性、无 mipmap —— 编辑器和安卓同一份数据（安卓覆盖也设成不压缩）。
//   菜单：鱼满堂/生成噪声查找图
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AbyssAngler.EditorTools
{
    public static class AANoiseTex
    {
        public const string Path = "Assets/_AbyssAngler/Art/Generated/aa_noise.png";
        const int N = 256;

        static float Hash(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2246822519u); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xFFFFFF) / (float)0x1000000;
        }
        static float VNoise(float x, float y, int period, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y); float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int x0 = ((ix % period) + period) % period, y0 = ((iy % period) + period) % period, x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
            float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
        static float Fbm(float u, float v, int baseCells, int octaves, int seed)
        {
            float s = 0, a = 0.5f; int cells = baseCells;
            for (int k = 0; k < octaves; k++) { s += a * VNoise(u * cells + k * 17, v * cells + k * 31, cells, seed + k * 101); cells *= 2; a *= 0.5f; }
            return s;
        }

        public const string PuffPath = "Assets/_AbyssAngler/Art/Generated/aa_puff.asset";   // 16 位浮点（8 位时圆顶边缘量化成台阶，云里出现一圈圈“肥皂泡”）
        const int PN = 512, PC = 16;   // 512²，每边 16 格（每格 32 像素），可无缝平铺

        /// <summary>“圆鼓云团”查找图（11-28 性能：着色器里 aaPuff 每次 9 格循环，天空烘焙一个像素要算十几次 → 查表）。
        /// 算法同 AANoise.hlsl 的 aaPuff：抖动格点上各一个圆顶（半径随机），取最高的；格点哈希按 16 取模 → 可平铺。R / G 两套种子。</summary>
        public static string BuildPuff()
        {
            var t = new Texture2D(PN, PN, TextureFormat.RGBAHalf, false, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "aa_puff" }; var px = new Color[PN * PN];
            float Puff(float x, float y, int seed, bool soft = false)
            {
                int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y); float fx = x - ix, fy = y - iy, best = 0;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = ((ix + dx) % PC + PC) % PC, cy = ((iy + dy) % PC + PC) % PC;
                    float ox = Hash(cx, cy, seed) * 0.8f + 0.1f, oy = Hash(cx, cy, seed + 17) * 0.8f + 0.1f, r = 0.55f + 0.4f * Hash(cx, cy, seed + 41);
                    float ddx = dx + ox - fx, ddy = dy + oy - fy, d = Mathf.Sqrt(ddx * ddx + ddy * ddy) / r;
                    float k = Mathf.Clamp01(1 - d * d); best = Mathf.Max(best, soft ? k * Mathf.Sqrt(k) : Mathf.Sqrt(k));   // soft：边缘平缓（天上的积云用，不会一圈圈“肥皂泡”）；硬：边缘利落（墙边云堤的圆鼓轮廓）
                }
                return best;
            }
            for (int y = 0; y < PN; y++) for (int x = 0; x < PN; x++)
            {
                float u = (x + 0.5f) / PN * PC, v = (y + 0.5f) / PN * PC;
                px[y * PN + x] = new Color(Puff(u, v, 7), Puff(u, v, 91, true), 0, 1);   // R 硬边（云堤）/ G 软边（天上的积云）
            }
            t.SetPixels(px); t.Apply(false, false);
            AssetDatabase.DeleteAsset(PuffPath); AssetDatabase.DeleteAsset(PuffPath.Replace(".asset", ".png"));
            AssetDatabase.CreateAsset(t, PuffPath); AssetDatabase.SaveAssets();
            return "云团查找图：" + PuffPath;
        }

        [MenuItem("鱼满堂/生成噪声查找图")]
        public static string Build()
        {
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false, true); var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N, v = (y + 0.5f) / N;
                float r = Fbm(u, v, 4, 5, 11), g = Fbm(u, v, 4, 3, 23) / 0.875f, b = VNoise(u * 32, v * 32, 32, 37), a = Fbm(u, v, 4, 5, 53);
                px[y * N + x] = new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255), (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255), (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255), (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255));
            }
            t.SetPixels32(px); t.Apply(); File.WriteAllBytes(Path, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(Path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(Path);
            imp.sRGBTexture = false; imp.mipmapEnabled = false; imp.wrapMode = TextureWrapMode.Repeat; imp.filterMode = FilterMode.Bilinear; imp.textureCompression = TextureImporterCompression.Uncompressed; imp.alphaSource = TextureImporterAlphaSource.FromInput; imp.alphaIsTransparency = false; imp.npotScale = TextureImporterNPOTScale.None;
            foreach (var plat in new[] { "Android", "Standalone" }) { var ps = imp.GetPlatformTextureSettings(plat); ps.overridden = true; ps.format = TextureImporterFormat.RGBA32; ps.maxTextureSize = 256; imp.SetPlatformTextureSettings(ps); }
            imp.SaveAndReimport();
            BuildPuff();
            return "噪声查找图：" + Path;
        }
    }
}
