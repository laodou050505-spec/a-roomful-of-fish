// 程序网格小工具（样板间用）：参差的圆盘、内壁环、带顶点色明暗的盒子、竹节、程序贴图
using UnityEngine;

namespace AbyssAngler.EditorTools
{
    public static class MeshKit
    {
        /// 池子轮廓：圆里带一点自然起伏
        public static float EdgeR(float R, float a) => R * (1 + 0.035f * Mathf.Sin(a * 3 + 0.7f) + 0.02f * Mathf.Sin(a * 7 + 1.9f));

        /// 水平圆盘（池口形状），y=0，法线朝上
        public static Mesh Disc(float R, int n = 96, bool wobble = true)
        {
            var v = new Vector3[n + 1]; var t = new int[n * 3];
            v[0] = Vector3.zero;
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n, r = wobble ? EdgeR(R, a) : R; v[i + 1] = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); }
            for (int i = 0; i < n; i++) { t[i * 3] = 0; t[i * 3 + 1] = 1 + (i + 1) % n; t[i * 3 + 2] = 1 + i; }
            var m = new Mesh { vertices = v, triangles = t }; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        /// 池壁：沿池口往下的一圈（从里面看），顶点色上浅下深
        public static Mesh Wall(float R, float depth, int n = 96)
        {
            var rows = new[] { (0f, 1f), (-0.08f, 0.55f), (-0.3f, 0.2f), (-depth, 0.05f) };
            int S = rows.Length; var v = new Vector3[(n + 1) * S]; var c = new Color[v.Length]; var tri = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2 / n, r = EdgeR(R, a);
                for (int j = 0; j < S; j++) { float rr = r + j * 0.03f; v[i * S + j] = new Vector3(Mathf.Cos(a) * rr, rows[j].Item1, Mathf.Sin(a) * rr); float k = rows[j].Item2 * (0.85f + 0.15f * Mathf.Sin(i * 1.7f + j)); c[i * S + j] = new Color(0.2f * k, 0.3f * k, 0.3f * k, 1); }
            }
            for (int i = 0; i < n; i++) for (int j = 0; j < S - 1; j++) { int a = i * S + j, b = (i + 1) * S + j; tri.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b }); }
            var m = new Mesh { vertices = v, colors = c, triangles = tri.ToArray() }; m.RecalculateNormals(); return m;
        }

        /// 盒子 + 按法线烘明暗的顶点色（透视画面替身用：不受虚拟光照影响）
        public static Mesh ShadedBox(Vector3 size, float uvScale = 1)
        {
            var src = GameObject.CreatePrimitive(PrimitiveType.Cube); var m = Object.Instantiate(src.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(src);
            var v = m.vertices; var n = m.normals; var uv = m.uv; var c = new Color[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = Vector3.Scale(v[i], size);
                float k = n[i].y > 0.5f ? 1f : n[i].y < -0.5f ? 0.5f : 0.74f + n[i].x * 0.06f + n[i].z * 0.08f;
                c[i] = new Color(k, k, k, 1);
                var a = Mathf.Abs(n[i].x) > 0.5f ? new Vector2(v[i].z, v[i].y) : Mathf.Abs(n[i].y) > 0.5f ? new Vector2(v[i].x, v[i].z) : new Vector2(v[i].x, v[i].y);
                uv[i] = a * uvScale;
            }
            m.vertices = v; m.colors = c; m.uv = uv; m.RecalculateBounds(); return m;
        }

        /// 竖直平面（墙），顶点色：墙脚和墙角暗一点
        public static Mesh WallPlane(float w, float h, float uvScale)
        {
            int nx = 16, ny = 10; var v = new Vector3[(nx + 1) * (ny + 1)]; var uv = new Vector2[v.Length]; var c = new Color[v.Length]; var t = new int[nx * ny * 6];
            for (int y = 0; y <= ny; y++) for (int x = 0; x <= nx; x++)
                {
                    int i = y * (nx + 1) + x; float px = (x / (float)nx - 0.5f) * w, py = y / (float)ny * h;
                    v[i] = new Vector3(px, py, 0); uv[i] = new Vector2(px, py) * uvScale;
                    float u = Mathf.Abs(px) / (w / 2), k = (0.7f + 0.3f * Mathf.Min(1, py / 0.9f)) * (1 - 0.22f * u * u); c[i] = new Color(k, k, k, 1);
                }
            int q = 0;
            for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) { int a = y * (nx + 1) + x; t[q++] = a; t[q++] = a + nx + 1; t[q++] = a + 1; t[q++] = a + 1; t[q++] = a + nx + 1; t[q++] = a + nx + 2; }
            var m = new Mesh { vertices = v, uv = uv, colors = c, triangles = t }; m.RecalculateNormals(); return m;
        }

        /// 水平平面（地板 / 天花板）：up=true 法线朝上
        public static Mesh FlatPlane(float w, float d, float uvScale, bool up, float edgeDark = 0.35f)
        {
            int n = 24; var v = new Vector3[(n + 1) * (n + 1)]; var uv = new Vector2[v.Length]; var c = new Color[v.Length]; var t = new int[n * n * 6];
            for (int z = 0; z <= n; z++) for (int x = 0; x <= n; x++)
                {
                    int i = z * (n + 1) + x; float px = (x / (float)n - 0.5f) * w, pz = (z / (float)n - 0.5f) * d;
                    v[i] = new Vector3(px, 0, pz); uv[i] = new Vector2(px, pz) * uvScale;
                    float e = Mathf.Min(w / 2 - Mathf.Abs(px), d / 2 - Mathf.Abs(pz)), k = 1 - edgeDark + edgeDark * Mathf.Min(1, e / 0.7f); c[i] = new Color(k, k, k, 1);
                }
            int q = 0;
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
                {
                    int a = z * (n + 1) + x, b = a + n + 1;
                    if (up) { t[q++] = a; t[q++] = b; t[q++] = a + 1; t[q++] = a + 1; t[q++] = b; t[q++] = b + 1; }
                    else { t[q++] = a; t[q++] = a + 1; t[q++] = b; t[q++] = a + 1; t[q++] = b + 1; t[q++] = b; }
                }
            var m = new Mesh { vertices = v, uv = uv, colors = c, triangles = t }; m.RecalculateNormals(); return m;
        }

        // ───────── 程序贴图 ─────────
        static float H(int x, int y, int s) { unchecked { int h = x * 374761393 + y * 668265263 + s * 982451653; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }

        /// 浅橡木地板（替身用：长条木板 + 淡木纹）
        public static Texture2D OakFloor()
        {
            int W = 512; var t = new Texture2D(W, W, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, name = "oak_floor" };
            var px = new Color[W * W];
            for (int y = 0; y < W; y++) for (int x = 0; x < W; x++)
                {
                    int board = x / 64; float off = H(board, 0, 3) * W; int seg = (int)((y + off) / 256);
                    float tone = 0.88f + 0.12f * H(board, seg, 7);
                    float grain = 0.94f + 0.06f * Mathf.Sin((x % 64) * 0.9f + Mathf.Sin(y * 0.02f + board) * 3f) * (0.5f + 0.5f * H(x, y / 9, 2));
                    float seam = (x % 64 < 1 || ((y + (int)off) % 256) < 1) ? 0.7f : 1f;
                    var c = new Color(0.78f, 0.62f, 0.45f) * tone * grain * seam; c.a = 1; px[y * W + x] = c;
                }
            t.SetPixels(px); t.Apply(); return t;
        }

        /// 乳白墙面（极淡斑驳）
        public static Texture2D Plaster()
        {
            int W = 256; var t = new Texture2D(W, W, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat, name = "plaster" };
            var px = new Color[W * W];
            for (int i = 0; i < px.Length; i++) { float k = 0.96f + 0.04f * H(i % W, i / W, 5); px[i] = new Color(0.93f * k, 0.91f * k, 0.87f * k, 1); }
            t.SetPixels(px); t.Apply(); return t;
        }

        /// 金色横云（すやり霞）一条：长条圆头，上亮下暗的金色，带横向刷痕；alpha 圆头
        public static Texture2D GoldBar()
        {
            int W = 512, Hh = 64; var t = new Texture2D(W, Hh, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "gold_bar" };
            var px = new Color[W * Hh]; float r = Hh * 0.5f;
            for (int y = 0; y < Hh; y++) for (int x = 0; x < W; x++)
                {
                    float cx = Mathf.Clamp(x, r, W - r), dx = x - cx, dy = y - r, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((r - 1.5f - d) / 1.5f);
                    float v = y / (float)Hh, streak = 0.94f + 0.06f * Mathf.Sin(y * 1.7f + H(0, y, 9) * 6) + 0.04f * (H(x / 7, y, 4) - 0.5f);
                    var c = Color.Lerp(new Color(0.74f, 0.53f, 0.2f), new Color(0.95f, 0.79f, 0.42f), Mathf.SmoothStep(0, 1, v)) * streak;
                    float edge = Mathf.Clamp01((r - d - 1.5f) / 3f); c = Color.Lerp(new Color(0.5f, 0.34f, 0.12f), c, edge);   // 暗金描边
                    c.a = a; px[y * W + x] = c;
                }
            t.SetPixels(px); t.Apply(); return t;
        }

        /// 木条（盒子，每个面 UV 都是 0..1：手绘木板贴图的描边正好框住每个面）
        public static Mesh PlankBox(Vector3 size)
        {
            var src = GameObject.CreatePrimitive(PrimitiveType.Cube); var m = Object.Instantiate(src.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(src);
            var v = m.vertices; for (int i = 0; i < v.Length; i++) v[i] = Vector3.Scale(v[i], size);
            m.vertices = v; m.RecalculateBounds(); m.RecalculateNormals(); return m;
        }

        /// 手绘木板：蜂蜜木色平涂 + 几道木纹 + 四边细棕线（每块板自带描边 → 拼起来就是概念图的手绘线条感）
        /// 木牌面：蜜色木纹笔触，四周压深一圈、边缘略不齐
        public static Texture2D SignWood()
        {
            const int W = 512, H = 320; var t = new Texture2D(W, H, TextureFormat.RGB24, true);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.006f, y * 0.05f + 3 * Mathf.PerlinNoise(x * 0.01f, y * 0.01f)), g = Mathf.PerlinNoise(x * 0.02f, y * 0.22f), e = Mathf.Min(Mathf.Min(x, W - 1 - x) / 14f, Mathf.Min(y, H - 1 - y) / 14f) + (Mathf.PerlinNoise(x * 0.06f, y * 0.06f) - 0.5f) * 0.9f;
                var c = Color.Lerp(new Color(0.8f, 0.6f, 0.37f), new Color(0.87f, 0.69f, 0.46f), Mathf.SmoothStep(0.35f, 0.65f, n)); c = Color.Lerp(c, new Color(0.73f, 0.52f, 0.31f), Mathf.SmoothStep(0.62f, 0.7f, g) * 0.6f); c = Color.Lerp(new Color(0.6f, 0.4f, 0.24f), c, Mathf.SmoothStep(0.2f, 0.9f, e)); t.SetPixel(x, y, c);
            }
            t.Apply(); return t;
        }
        /// 便签纸：米白纸面，纤维点 + 边缘微黄
        public static Texture2D SignPaper()
        {
            const int W = 256, H = 256; var t = new Texture2D(W, H, TextureFormat.RGB24, true); var r = new System.Random(5);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { float n = Mathf.PerlinNoise(x * 0.05f, y * 0.05f), e = Mathf.Min(Mathf.Min(x, W - 1 - x), Mathf.Min(y, H - 1 - y)) / 10f; var c = Color.Lerp(new Color(0.95f, 0.91f, 0.81f), new Color(0.97f, 0.94f, 0.86f), n); c = Color.Lerp(new Color(0.88f, 0.81f, 0.67f), c, Mathf.Clamp01(e)); if (r.NextDouble() < 0.004) c *= 0.93f; t.SetPixel(x, y, c); }
            t.Apply(); return t;
        }
        /// 水滴 / 雨点：实心圆点（硬边，1 像素过渡）
        public static Texture2D Dot()
        {
            const int S = 64; var t = new Texture2D(S, S, TextureFormat.RGBA32, true); for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)); t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(30 - d))); } t.Apply(); return t;
        }
        public static Texture2D PaintedPlank()
        {
            int W = 256, Hh = 128; var t = new Texture2D(W, Hh, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp, name = "painted_plank", anisoLevel = 8 };
            var px = new Color[W * Hh];
            var baseC = new Color(0.8f, 0.62f, 0.42f); var line = new Color(0.38f, 0.24f, 0.14f);
            for (int y = 0; y < Hh; y++) for (int x = 0; x < W; x++)
                {
                    float v = y / (float)Hh;
                    var c = baseC * (0.92f + 0.08f * v);   // 上亮下暗一点点
                    // 木纹：几道细长的深色弧线
                    for (int k = 0; k < 4; k++) { float gy = (0.2f + k * 0.2f) * Hh + Mathf.Sin(x * 0.02f + k * 2.1f) * 3; if (Mathf.Abs(y - gy) < 0.6f && H(x / 60, k, 3) > 0.4f) c = Color.Lerp(c, line, 0.16f); }
                    // 四边描边（手绘线：宽度略有起伏）
                    float bw = 2.2f + 0.8f * Mathf.Sin(x * 0.11f + y * 0.07f);
                    if (x < bw || x > W - 1 - bw || y < bw || y > Hh - 1 - bw) c = line;
                    c.a = 1; px[y * W + x] = c;
                }
            t.SetPixels(px); t.Apply(); return t;
        }

        /// 暖帘：靛蓝棉布（11-26 用户：要像布）。u 跨 4 条帘子；v 0 = 下摆，0~NorenFrontV = 正面，往上 = 包住挂杆的袖套
        ///   平纹组织（经纬线一压一挑，每根纱粗细不一）+ 粗节纱 + 染色不匀；每条帘子两侧卷边、下摆双层折边、袖套缝线（浅色线迹）；
        ///   家徽 = 防染留白的圆环 + 鱼（白也是本白棉布，同样有织纹；边缘按噪声晕开一点，像蓝染防染的边）。整张 1024×320 ≈ 1.3 px/mm。
        public const float NorenFrontV = 0.86f;
        public static Texture2D Noren()
        {
            int W = 1024, Hh = 320; var t = new Texture2D(W, Hh, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp, name = "noren", anisoLevel = 4 };
            var px = new Color[W * Hh]; var ind = new Color(0.12f, 0.18f, 0.34f); var wht = new Color(0.92f, 0.9f, 0.84f); var stitch = new Color(0.78f, 0.76f, 0.7f);
            int pw = W / 4, top = Mathf.RoundToInt(Hh * NorenFrontV);
            float cx = W * 0.5f, cy = top * 0.5f + 6;
            for (int y = 0; y < Hh; y++) for (int x = 0; x < W; x++)
                {
                    // 织纹：经纱（竖）和纬纱（横）交替浮在上面；每根纱自己的粗细 / 颜色深浅；偶尔一段粗节纱
                    bool warpUp = ((x + y) & 1) == 0;
                    float warp = 0.92f + 0.1f * H(x, 0, 21) + 0.05f * Mathf.PerlinNoise(x * 0.7f, y * 0.013f);
                    float weft = 0.9f + 0.1f * H(0, y, 22) + 0.08f * Mathf.Max(0, Mathf.PerlinNoise(x * 0.02f + y * 3.1f, y * 0.9f) - 0.62f) * 4;
                    float weave = warpUp ? warp * 1.03f : weft * 0.97f;
                    float dye = 0.94f + 0.08f * Mathf.PerlinNoise(x * 0.008f + 3, y * 0.02f) + 0.03f * Mathf.PerlinNoise(x * 0.05f, y * 0.004f);   // 染色不匀（竖向带一点，像浸染时布的垂纹）
                    // 家徽（防染留白）：圆环 + 鱼身（椭圆）+ 鱼尾（三角）− 鱼眼
                    float dx = x - cx, dy = y - cy, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float sRing = Mathf.Abs(r - 74) - 6.5f;
                    float ex = (dx - 10) / 44f, ey = dy / 21f, sBody = (Mathf.Sqrt(ex * ex + ey * ey) - 1) * 21f;
                    float tx = -dx - 24, sTail = Mathf.Max(-tx, Mathf.Max(tx - 34, Mathf.Abs(dy) - tx * 0.75f));
                    float sEye = 4.5f - Mathf.Sqrt((dx - 33) * (dx - 33) + (dy - 5) * (dy - 5));
                    float sd = Mathf.Min(sRing, Mathf.Max(Mathf.Min(sBody, sTail), sEye));
                    sd += (Mathf.PerlinNoise(x * 0.18f, y * 0.18f) - 0.5f) * 2.4f;                                   // 防染边缘不齐
                    float white = Mathf.Clamp01(0.5f - sd / 1.6f);
                    var c = Color.Lerp(ind * dye, wht * (0.97f + 0.03f * dye), white) * weave;
                    // 缝边：每条帘子两侧卷边（双层更深）+ 一路线迹；下摆双层折边 + 线迹；袖套缝线
                    int lx = x % pw; int ed = Mathf.Min(lx, pw - 1 - lx);
                    bool hemSide = ed < 9, hemBot = y < 12, sleeve = y >= top;
                    if (hemSide || hemBot) c *= 0.86f;
                    if (sleeve) c *= 0.9f + 0.04f * Mathf.Sin((y - top) * 0.25f);
                    if (y == top || y == top + 1) c *= 0.7f;                                                         // 袖套折进去的那道缝
                    bool st = (ed == 6 && (y / 3) % 2 == 0 && y > 12 && y < top) || (y == 9 && (x / 3) % 2 == 0 && ed > 6) || (y == top - 4 && (x / 3) % 2 == 0 && ed > 6);
                    if (st) c = Color.Lerp(c, stitch * weave, 0.8f);
                    if (ed == 0) c *= 0.75f;                                                                         // 布边
                    c.a = 1; px[y * W + x] = c;
                }
            t.SetPixels(px); t.Apply(); return t;
        }

        /// 红纸灯笼面：红底 + 横向竹骨
        public static Texture2D LanternPaper()
        {
            int W = 128; var t = new Texture2D(W, W, TextureFormat.RGB24, true) { name = "lantern_paper" }; var px = new Color[W * W];
            for (int y = 0; y < W; y++) for (int x = 0; x < W; x++) { bool rib = y % 11 < 1; var c = rib ? new Color(0.45f, 0.12f, 0.05f) : new Color(0.86f, 0.26f, 0.14f) * (0.95f + 0.05f * H(x, y, 1)); c.a = 1; px[y * W + x] = c; }
            t.SetPixels(px); t.Apply(); return t;
        }
    }
}
