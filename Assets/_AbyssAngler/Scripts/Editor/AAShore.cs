// 池边（11-28 用户：池子边缘有点死板，能不能用什么东西盖住）
//   原来：一圈大小差不多、间距均匀的石头（像一串珠子）+ 水面一圈硬边 + 水和石头之间露出一圈真实地面（黑缝）。
//   现在（全部程序建模，顶点色 + AA/Toon 的 _VCOL 风摆）：
//     1. 石头重摆：大小拉开（大的大、小的小）、有的往水里挪一点半浸着、去掉两块留出口子；
//     2. 卵石滩：池口外一圈浅色碎石滩，靠水那一段是湿的（深一点），水岸线被滩面盖住（岸线跟着滩面起伏，不是一条圆线），外缘一瓣一瓣不规则；
//     3. 青苔垫：盖在石缝和石脚上；小卵石：三五颗一堆撒在外圈；
//     4. 草丛（石圈外）+ 芦苇 / 香蒲（后面和两侧，一丛种在浅水里，叶子从水里长出来）——风里慢慢摆，根不动、梢摆得最多；
//     5. 睡莲：后半边水面上几片叶子（带缺口、边沿微翘、叶脉深浅）+ 两朵花。离浮漂和玩家这一侧远远的。
//   避让：竿架 / 石灯笼 / 惊鹿等池边物件的占地（包围盒外扩）里不放草和芦苇；草丛离石头也留缝（不穿模）。
//   菜单：鱼满堂/池边重做（会先按原规则重摆石头，再改；可重复跑，结果固定）
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AbyssAngler.EditorTools
{
    public static class AAShore
    {
        const string Gen = "Assets/_AbyssAngler/Art/Generated";
        static Vector3 C; static float R, WaterY;
        static System.Random rng;
        static float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static float Edge(float ang) => MeshKit.EdgeR(R, ang);
        static Vector3 At(float ang, float r, float y = 0) => new(C.x + Mathf.Cos(ang) * r, y, C.z + Mathf.Sin(ang) * r);

        // ── 网格拼装 ──
        class MB
        {
            public readonly List<Vector3> v = new(), n = new(); public readonly List<Color> c = new(); public readonly List<int> t = new();
            public int V(Vector3 p, Vector3 nn, Color cc) { v.Add(p); n.Add(nn.normalized); c.Add(cc); return v.Count - 1; }
            public void Tri(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }
            public Mesh Make(string name, bool recalcN = false)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0); if (recalcN) m.RecalculateNormals(); m.RecalculateBounds(); return m;
            }
        }

        static float Hash(float x) { x = Mathf.Sin(x * 127.1f + 311.7f) * 43758.5453f; return x - Mathf.Floor(x); }
        static float N3(Vector3 d, float seed) => 0.5f * Mathf.Sin(d.x * 3.1f + seed) * Mathf.Sin(d.y * 2.7f + seed * 1.3f) + 0.3f * Mathf.Sin(d.z * 4.3f + d.x * 1.7f + seed * 2.1f) + 0.2f * Mathf.Sin((d.x + d.y + d.z) * 6.1f + seed * 0.7f);

        /// 圆鼓鼓的一块（卵石 / 青苔垫）：经纬球按噪声起伏，底面压平到 y=0
        static void Lump(MB b, Vector3 pos, Vector3 rad, float yaw, float seed, float amp, System.Func<Vector3, Color> col, int seg = 14, int rings = 8)
        {
            var q = Quaternion.Euler(0, yaw, 0); int start = b.v.Count;
            for (int j = 0; j <= rings; j++)
            {
                float th = Mathf.PI * 0.5f * j / rings;   // 只要上半球（底面贴地）
                for (int i = 0; i < seg; i++)
                {
                    float ph = Mathf.PI * 2 * i / seg; var d = new Vector3(Mathf.Cos(th) * Mathf.Cos(ph), Mathf.Sin(th), Mathf.Cos(th) * Mathf.Sin(ph));
                    float k = 1 + amp * N3(d * 1.6f, seed); var p = Vector3.Scale(d * k, rad); if (j == 0) p.y = 0;
                    b.V(pos + q * p, q * new Vector3(d.x / rad.x, d.y / rad.y, d.z / rad.z), col(d));
                }
            }
            for (int j = 0; j < rings; j++) for (int i = 0; i < seg; i++) { int a = start + j * seg + i, a2 = start + j * seg + (i + 1) % seg; b.Tri(a, a + seg, a2); b.Tri(a2, a + seg, a2 + seg); }
        }

        /// 一片草叶 / 芦苇叶：沿一条往外弯的曲线，从根部宽到梢部尖；顶点色 a = 高度比例（风摆权重）
        static void Blade(MB b, Vector3 root, float h, float w, float yawOut, float lean, float droop, float twist, Color c0, Color c1, int segs = 6)
        {
            var dir = new Vector3(Mathf.Cos(yawOut), 0, Mathf.Sin(yawOut));
            var side = Quaternion.AngleAxis(twist, Vector3.up) * Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 P(float t) => root + dir * (lean * h * t + droop * h * t * t * t) + Vector3.up * (h * t * (1 - droop * 0.55f * t * t));
            int prevL = -1, prevR = -1, prevM = -1;
            for (int s = 0; s <= segs; s++)
            {
                float t = s / (float)segs; var p = P(t); var tg = (P(Mathf.Min(1, t + 0.02f)) - P(Mathf.Max(0, t - 0.02f))).normalized;
                var nn = Vector3.Lerp(Vector3.Cross(side, tg).normalized, Vector3.up, 0.55f);
                var col = Color.Lerp(c0, c1, Mathf.SmoothStep(0, 1, t)); col.a = t;
                if (s == segs) { int tip = b.V(p, nn, col); b.Tri(prevL, tip, prevM); b.Tri(prevM, tip, prevR); break; }
                float ww = w * Mathf.Pow(1 - t, 0.7f) * (s == 0 ? 0.8f : 1) * 0.5f;
                // 叶子中间一道折（中脉）：两边稍微往后折，侧面看是 V 形，不是一张纸片
                int l = b.V(p - side * ww + nn * ww * 0.25f, nn, col), r = b.V(p + side * ww + nn * ww * 0.25f, nn, col), m = b.V(p, nn, col * 0.94f + new Color(0, 0, 0, col.a * 0.06f));
                if (s > 0) { b.Tri(prevL, l, prevM); b.Tri(prevM, l, m); b.Tri(prevM, m, prevR); b.Tri(prevR, m, r); }
                prevL = l; prevR = r; prevM = m;
            }
        }

        /// 香蒲：细茎 + 褐色蒲棒 + 顶上一根细尖
        static void Cattail(MB b, Vector3 root, float h, float yawOut, float lean)
        {
            var dir = new Vector3(Mathf.Cos(yawOut), 0, Mathf.Sin(yawOut));
            Vector3 P(float t) => root + dir * lean * h * t * t + Vector3.up * h * t;
            var stem = new Color(0.42f, 0.55f, 0.3f); var head = new Color(0.52f, 0.34f, 0.2f);
            const int K = 7, S = 20; int prev = -1;
            for (int s = 0; s <= S; s++)
            {
                float t = s / (float)S; var p = P(t); float r = 0.0028f * (1 - t * 0.4f); var col = stem;
                if (t > 0.72f && t < 0.88f) { float u = (t - 0.72f) / 0.16f; r = 0.0028f + 0.0062f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.15f - 0.075f)) ; col = head; }
                if (t >= 0.88f) { r = 0.0016f * (1 - (t - 0.88f) / 0.12f) + 0.0003f; col = new Color(0.6f, 0.55f, 0.35f); }
                col.a = t; int st = b.v.Count;
                for (int k = 0; k < K; k++) { float a = Mathf.PI * 2 * k / K; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); b.V(p + o * r, o, col); }
                if (prev >= 0) for (int k = 0; k < K; k++) { int k2 = (k + 1) % K; b.Tri(prev + k, st + k, prev + k2); b.Tri(prev + k2, st + k, st + k2); }
                prev = st;
            }
        }

        /// 睡莲叶：圆叶带一道 V 形缺口，边沿微微往上翘，叶脉一道深一道浅
        static void LilyPad(MB b, Vector3 c, float r, float notchYaw, float curl)
        {
            const int A = 30, Rn = 4; float gap = 0.2f; var dark = new Color(0.3f, 0.52f, 0.33f); var lite = new Color(0.47f, 0.68f, 0.4f);
            int ctr = b.V(c + Vector3.up * 0.001f, Vector3.up, new Color(dark.r, dark.g, dark.b, 0.25f)); int start = b.v.Count;
            for (int i = 0; i <= A; i++)
            {
                float a = notchYaw + gap + (Mathf.PI * 2 - 2 * gap) * i / A; float vein = 0.5f + 0.5f * Mathf.Cos(i * Mathf.PI * 2 / 3f);
                for (int j = 1; j <= Rn; j++)
                {
                    float rr = r * j / Rn * (1 + 0.04f * Mathf.Sin(a * 5 + r * 40)); float y = curl * Mathf.Pow(j / (float)Rn, 4);
                    var col = Color.Lerp(dark, lite, 0.35f + 0.4f * j / Rn - 0.12f * vein); col.a = 0.25f;
                    b.V(c + new Vector3(Mathf.Cos(a) * rr, 0.001f + y, Mathf.Sin(a) * rr), new Vector3(-Mathf.Cos(a) * y * 3, 1, -Mathf.Sin(a) * y * 3), col);
                }
            }
            for (int i = 0; i < A; i++)
            {
                int a0 = start + i * Rn, a1 = start + (i + 1) * Rn; b.Tri(ctr, a1, a0);
                for (int j = 0; j < Rn - 1; j++) { b.Tri(a0 + j, a1 + j, a0 + j + 1); b.Tri(a0 + j + 1, a1 + j, a1 + j + 1); }
            }
        }

        /// 睡莲花：两层尖瓣（外层摊开、内层收拢），白里透粉，中间一团黄蕊
        static void Lotus(MB b, Vector3 c, float size, float yaw)
        {
            var white = new Color(0.99f, 0.96f, 0.95f, 0.25f); var pink = new Color(0.95f, 0.6f, 0.7f, 0.3f);
            void Petal(float ang, float open, float len, float wid)
            {
                var dir = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)); var side = Vector3.Cross(Vector3.up, dir);
                var tipDir = (dir * Mathf.Cos(open) + Vector3.up * Mathf.Sin(open)).normalized; var nn = Vector3.Cross(tipDir, side).normalized * -1;
                int prev0 = -1, prev1 = -1, prev2 = -1;
                for (int s = 0; s <= 4; s++)
                {
                    float t = s / 4f; var p = c + tipDir * len * t + Vector3.up * len * 0.12f * t * t; float w = wid * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.08f, 1f, t)) * (1 - t * 0.35f);
                    var col = Color.Lerp(white, pink, t * t);
                    int m = b.V(p - nn * w * 0.15f, nn, col), l = b.V(p - side * w, nn, col), r = b.V(p + side * w, nn, col);
                    if (s > 0) { b.Tri(prev1, l, prev0); b.Tri(prev0, l, m); b.Tri(prev0, m, prev2); b.Tri(prev2, m, r); }
                    prev0 = m; prev1 = l; prev2 = r;
                }
            }
            for (int i = 0; i < 8; i++) Petal(yaw + i * Mathf.PI / 4, 0.35f, size, size * 0.34f);
            for (int i = 0; i < 7; i++) Petal(yaw + 0.4f + i * Mathf.PI * 2 / 7, 0.95f, size * 0.8f, size * 0.3f);
            Lump(b, c + Vector3.up * 0.004f, new Vector3(size * 0.28f, size * 0.22f, size * 0.28f), 0, 3, 0.15f, d => new Color(0.98f, 0.8f, 0.32f, 0.25f), 10, 5);
        }

        /// 卵石滩：池口外一圈，靠水那一段湿（深），外缘一瓣一瓣；滩面在水岸线处刚好高出水面一点 → 岸线跟着滩面起伏，盖住水面的硬边
        static Mesh ShoreBed()
        {
            // 窄窄一圈（压在石头底下、往外只露十几厘米），外缘一瓣一瓣；颜色是湿沙 → 干的灰褐碎石，中间夹深浅不一的碎石斑
            var b = new MB(); const int A = 220; float[] rows = { -0.045f, -0.014f, 0.004f, 0.022f, 0.055f, 0.1f, 0.15f, 0.19f };
            var dry = new Color(0.71f, 0.66f, 0.56f, 0); var wet = new Color(0.47f, 0.46f, 0.41f, 0);
            for (int i = 0; i <= A; i++)
            {
                float a = Mathf.PI * 2 * i / A, e = Edge(a);
                float lobe = 0.055f * Mathf.Sin(a * 9 + 1.3f) + 0.04f * Mathf.Sin(a * 17 + 0.4f) + 0.035f * Mathf.Sin(a * 4 + 2.2f) + 0.02f * Mathf.Sin(a * 29 + 2.9f);
                float shoreJit = 0.013f * Mathf.Sin(a * 11 + 0.9f) + 0.008f * Mathf.Sin(a * 23 + 0.2f) + 0.005f * Mathf.Sin(a * 47);   // 水岸线进进出出（不是一条圆线）
                float patch = Mathf.PerlinNoise(Mathf.Cos(a) * 3 + 7, Mathf.Sin(a) * 3 + 3);   // 一片片深浅不一的碎石
                for (int j = 0; j < rows.Length; j++)
                {
                    float o = rows[j]; if (j == rows.Length - 1) o += lobe; else if (j == rows.Length - 2) o += lobe * 0.6f;
                    if (j is 1 or 2 or 3) o += shoreJit;
                    float y = j switch { 0 => WaterY - 0.012f, 1 => WaterY - 0.004f, 2 => WaterY + 0.0025f, 3 => WaterY + 0.0045f, 4 => 0.028f, 5 => 0.02f, 6 => 0.01f, _ => 0.002f };
                    float speck = Hash(i * 13.1f + j * 7.7f) * 0.16f - 0.08f;
                    var col = Color.Lerp(wet, dry, Mathf.SmoothStep(0, 1, (rows[j] - 0.004f) / 0.07f)) * (0.86f + 0.2f * patch + speck); col.a = 0;
                    b.V(At(a, e + o, y), Vector3.up, col);
                }
            }
            int S = rows.Length;
            for (int i = 0; i < A; i++) for (int j = 0; j < S - 1; j++) { int p = i * S + j, q = (i + 1) * S + j; b.Tri(p, q, p + 1); b.Tri(p + 1, q, q + 1); }
            var m = b.Make("shore_bed", true); return m;
        }

        // ── 材质 ──
        static Material Mat(string name, float wind, bool twoSided)
        {
            var p = $"{Gen}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("AA/Toon")); AssetDatabase.CreateAsset(m, p); }
            m.shader = Shader.Find("AA/Toon"); m.SetColor("_BaseColor", Color.white); m.SetFloat("_VCol", 1); m.EnableKeyword("_VCOL");
            m.SetFloat("_Wind", wind); m.SetFloat("_Cull", twoSided ? 0 : 2); m.SetFloat("_Rim", 0.08f); m.SetColor("_ShadowTint", new Color(0.66f, 0.6f, 0.7f));
            EditorUtility.SetDirty(m); return m;
        }
        static GameObject Put(Transform parent, string name, Mesh mesh, Material mat)
        {
            var path = $"{Gen}/{mesh.name}.asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);
            var o = new GameObject(name); o.transform.SetParent(parent, true); o.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return o;
        }

        // ── 避让 ──
        static List<Bounds> occupied, stoneB; static List<(Vector3 c, float r)> clumpAt;   // 已经种下的草丛 / 芦苇：中心 + 叶子伸到多远（两丛的范围不重叠 → 叶子不互相穿）
        static float Reach(MB b, Vector3 c) => b.v.Count == 0 ? 0 : b.v.Max(v => new Vector2(v.x - c.x, v.z - c.z).magnitude);   // 这一丛叶子实际伸到多远
        static bool ClumpFree(Vector3 p, float reach) => clumpAt.All(k => new Vector2(k.c.x - p.x, k.c.z - p.z).magnitude > k.r + reach + 0.01f);
        static bool Free(Vector3 p, float rad, bool avoidStones)
        {
            // Bounds.Expand 给的是总量（两边各一半）：物件外留 rad + 4 cm，石头外留 rad + 0.5 cm（石头包围盒本身已经比石头大一圈）
            foreach (var b in occupied) { var bb = b; bb.Expand(new Vector3((rad + 0.04f) * 2, 0, (rad + 0.04f) * 2)); if (bb.Contains(new Vector3(p.x, bb.center.y, p.z))) return false; }
            if (avoidStones) foreach (var b in stoneB) { var bb = b; bb.Expand(new Vector3((rad + 0.005f) * 2, 0, (rad + 0.005f) * 2)); if (bb.Contains(new Vector3(p.x, bb.center.y, p.z))) return false; }
            return true;
        }

        /// 这片叶子会不会扎进石头 / 池边物件（按叶子中线上几个点查，石头包围盒外扩 5 mm）
        static bool BladeOk(Vector3 root, float h, float yawOut, float lean, float droop, float margin = 0.01f)
        {
            var dir = new Vector3(Mathf.Cos(yawOut), 0, Mathf.Sin(yawOut));
            for (float t = 0.15f; t <= 1.001f; t += 0.17f)
            {
                var p = root + dir * (lean * h * t + droop * h * t * t * t) + Vector3.up * (h * t * (1 - droop * 0.55f * t * t));
                foreach (var b in stoneB) { var bb = b; bb.Expand(margin * 2); if (bb.Contains(p)) return false; }
                foreach (var b in occupied) { var bb = b; bb.Expand(0.03f); if (bb.Contains(p)) return false; }
            }
            return true;
        }

        [MenuItem("鱼满堂/池边重做")]
        public static string Build()
        {
            var pond = GameObject.Find("Pond")?.transform; if (!pond) return "场景里没有 Pond";
            var glob = Object.FindAnyObjectByType<AbyssAngler.AAGlobals>(); C = new Vector3(glob.pondCenter.x, 0, glob.pondCenter.z); R = glob.pondRadius; WaterY = glob.pondCenter.y;
            rng = new System.Random(1128);
            var old = pond.Find("Shore"); if (old) Object.DestroyImmediate(old.gameObject);
            var shore = new GameObject("Shore").transform; shore.SetParent(pond, true);

            // 1. 石头：先按原规则摆一圈，再拉开大小、挪一挪
            var stones = pond.Find("Stones"); AALookDev.PlaceStones(stones);
            var list = stones.Cast<Transform>().ToList();
            float AngOf(Transform t) => Mathf.Atan2(t.position.z - C.z, t.position.x - C.x);
            // 去掉两块（侧后方），口子里种草 / 铺青苔
            foreach (var t in list.OrderBy(t => Mathf.Abs(Mathf.DeltaAngle(AngOf(t) * Mathf.Rad2Deg, 25))).Take(1).Concat(list.OrderBy(t => Mathf.Abs(Mathf.DeltaAngle(AngOf(t) * Mathf.Rad2Deg, 150))).Take(1)).ToList()) { list.Remove(t); Object.DestroyImmediate(t.gameObject); }
            int idx = 0;
            foreach (var t in list)
            {
                float h = Hash(idx++ * 3.3f + 0.7f); float k = h < 0.3f ? Mathf.Lerp(0.62f, 0.78f, h / 0.3f) : h < 0.8f ? Mathf.Lerp(0.85f, 1.05f, (h - 0.3f) / 0.5f) : Mathf.Lerp(1.15f, 1.32f, (h - 0.8f) / 0.2f);
                t.localScale *= k; var a = AngOf(t); var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                t.position -= dir * Rand(0.0f, 0.035f) * (k < 1 ? 1.4f : 0.7f);   // 往水里挪一点（半浸着）
                var bnd = BoundsOf(t.gameObject); t.position += Vector3.up * (-bnd.min.y + 0.0005f); Rand(0, 1);   // 底面落在地板上（滩面比地板高 1~3 cm，看起来就是半埋在滩里；不往地板下埋：MR 里真地板挡不住虚拟物体）
                t.rotation = Quaternion.Euler(Rand(-8, 8), 0, Rand(-8, 8)) * t.rotation; var b2 = BoundsOf(t.gameObject); t.position += Vector3.up * (-b2.min.y + 0.0005f);
            }
            // 相邻两块穿了：后一块缩小一点再试
            Physics.SyncTransforms();
            for (int pass = 0; pass < 3; pass++) for (int i = 0; i < list.Count; i++) for (int j = i + 1; j < list.Count; j++)
                for (int it = 0; it < 8 && Overlap(list[i].gameObject, list[j].gameObject); it++) { list[j].localScale *= 0.94f; Physics.SyncTransforms(); }
            stoneB = list.Select(t => BoundsOf(t.gameObject)).ToList();

            // 池边其它物件（竿架、石灯笼、惊鹿……）的占地
            occupied = new List<Bounds>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.transform.IsChildOf(pond) || r.bounds.size.magnitude > 2.5f || r.bounds.min.y > 0.7f) continue;
                bool skip = false; for (var p = r.transform; p; p = p.parent) if (p.name is "RoomStandIn" or "Sky" or "SkyWindow" or "XROrigin" or "App") skip = true; if (skip) continue;
                var c = r.bounds.center; if (new Vector2(c.x - C.x, c.z - C.z).magnitude > R + 0.9f) continue;
                occupied.Add(r.bounds);
            }

            // 运行时才生成的道具（PropsView）编辑器场景里没有 → 按同一份布局 / 公式算出占地，一起避让（11-28 运行时巡检查出芦苇插进惊鹿）
            { var P = AALayout.PondC; float PR = AALayout.PondR; var sd = new Vector3(-0.8f, 0, 0.6f); var sp = new Vector3(P.x, 0, P.z) + sd * (PR + 0.32f);   // 惊鹿：同 PropsView.BuildShishi
              occupied.Add(new Bounds(sp - sd * 0.1f + Vector3.up * 0.3f, new Vector3(0.55f, 0.6f, 0.55f)));
              var Lay = AbyssAngler.LayoutFactory.Make(); occupied.Add(new Bounds(new Vector3(Lay.basket.c.x, 0.45f, Lay.basket.c.z), new Vector3(0.45f, 0.9f, 0.45f))); }   // 鱼篓 + 凳子
            // 2. 卵石滩
            Put(shore, "ShoreBed", ShoreBed(), Mat("shore_bed", 0, false));

            // 3. 青苔 + 小卵石
            var moss = new MB(); var peb = new MB();
            var sorted = list.OrderBy(AngOf).ToList();
            for (int i = 0; i < sorted.Count; i++)
            {
                float a0 = AngOf(sorted[i]), a1 = AngOf(sorted[(i + 1) % sorted.Count]); if (a1 < a0) a1 += Mathf.PI * 2;
                float am = (a0 + a1) * 0.5f; if (Hash(i * 5.1f) < 0.25f) continue;
                for (int q = 0; q < 2; q++)
                {
                    float aa = am + Rand(-0.06f, 0.06f), rr = Edge(aa) + Rand(0.05f, 0.16f); var p = At(aa, rr, 0.012f);
                    Lump(moss, p, new Vector3(Rand(0.05f, 0.09f), Rand(0.018f, 0.032f), Rand(0.04f, 0.07f)), Rand(0, 360), Rand(0, 20), 0.22f,
                        d => Color.Lerp(new Color(0.34f, 0.5f, 0.27f, 0), new Color(0.55f, 0.7f, 0.36f, 0), d.y * d.y + Hash(d.x * 9 + d.z * 7) * 0.15f));
                }
            }
            for (int g = 0; g < 16; g++)
            {
                float aa = Rand(0, Mathf.PI * 2), rr = Edge(aa) + Rand(0.2f, 0.3f); var p0 = At(aa, rr, 0.004f);
                int n = rng.Next(2, 5);
                for (int q = 0; q < n; q++)
                {
                    var p = p0 + new Vector3(Rand(-0.035f, 0.035f), 0, Rand(-0.035f, 0.035f)); float s = Rand(0.012f, 0.026f); var tone = Rand(0.5f, 0.66f);
                    Lump(peb, p, new Vector3(s * Rand(1.1f, 1.5f), s * Rand(0.45f, 0.7f), s), Rand(0, 360), Rand(0, 30), 0.12f, d => new Color(tone, tone * 0.98f, tone * 0.92f, 0) * (0.85f + 0.15f * d.y), 10, 5);
                }
            }
            for (int i = 0; i < 18; i++)   // 滩的外缘：一块块青苔压住轮廓（滩不是一圈完整的边）
            {
                float aa = i * Mathf.PI * 2 / 18 + Rand(-0.12f, 0.12f), rr = Edge(aa) + Rand(0.15f, 0.22f); var p = At(aa, rr, 0.0f);
                if (!Free(p, 0.03f, false)) continue;
                Lump(moss, p, new Vector3(Rand(0.06f, 0.11f), Rand(0.012f, 0.024f), Rand(0.04f, 0.07f)), aa * Mathf.Rad2Deg + 90 + Rand(-20, 20), Rand(0, 20), 0.25f,
                    d => Color.Lerp(new Color(0.36f, 0.52f, 0.28f, 0), new Color(0.56f, 0.7f, 0.37f, 0), d.y * d.y + Hash(d.x * 9 + d.z * 7) * 0.15f));
            }
            for (int g = 0; g < 14; g++)   // 水线上零星几颗湿石子
            {
                float aa = Rand(0, Mathf.PI * 2); if (Mathf.Abs(Mathf.DeltaAngle(aa * Mathf.Rad2Deg, -90)) < 25) continue; var p = At(aa, Edge(aa) + Rand(0.0f, 0.03f), WaterY - 0.004f);
                float s = Rand(0.01f, 0.018f); var tone = Rand(0.45f, 0.6f);
                Lump(peb, p, new Vector3(s * Rand(1.1f, 1.5f), s * Rand(0.5f, 0.75f), s), Rand(0, 360), Rand(0, 30), 0.12f, d => new Color(tone, tone * 0.98f, tone * 0.93f, 0) * (0.85f + 0.15f * d.y), 10, 5);
            }
            Put(shore, "Moss", moss.Make("shore_moss"), Mat("shore_moss", 0, false));
            Put(shore, "Pebbles", peb.Make("shore_pebbles"), Mat("shore_pebble", 0, false));

            // 4. 草丛 + 芦苇（玩家那一侧 −90° ± 50° 只放矮草）
            clumpAt = new List<(Vector3, float)>();
            var grassMat = Mat("shore_grass", 0.02f, true); var reedMat = Mat("shore_reed", 0.03f, true); int clumps = 0, reeds = 0;
            bool ReedClump(Vector3 root, float hmax, int nb, int tails)
            {
                var reed = new MB(); int put = 0;
                for (int q = 0; q < nb * 3 && put < nb; q++)
                {
                    float yaw = Rand(0, Mathf.PI * 2); var r0 = root + new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw)) * Rand(0, 0.035f);
                    float h = hmax * Rand(0.6f, 1f), le = Rand(0.03f, 0.12f), dr = Rand(0.25f, 0.6f); if (!BladeOk(r0, h, yaw, le, dr)) continue;
                    Blade(reed, r0, h, Rand(0.009f, 0.014f), yaw, le, dr, Rand(-20, 20), new Color(0.3f, 0.47f, 0.28f), new Color(0.74f, 0.76f, 0.46f), 8); put++;
                }
                for (int q = 0; q < tails; q++) { float yaw = Rand(0, Mathf.PI * 2); float le = Rand(0.02f, 0.08f), h = hmax * Rand(0.95f, 1.15f); var r0 = root + new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw)) * 0.02f; if (BladeOk(r0, h, yaw, le * 1.5f, 0, 0.025f)) Cattail(reed, r0, h, yaw, le); }
                float rc = Reach(reed, root); if (!ClumpFree(root, rc)) return false;
                Put(shore, "Reeds_" + reeds, reed.Make("shore_reeds_" + reeds), reedMat); clumpAt.Add((root, rc)); reeds++; return true;
            }
            foreach (var deg in new[] { 60f, 115f, 165f, 10f, 135f, 80f })
            {
                if (reeds >= 3) break;
                for (int tryI = 0; tryI < 40; tryI++)
                {
                    float aa = (deg + Rand(-15, 15)) * Mathf.Deg2Rad; var root = At(aa, Edge(aa) + Rand(0.08f, 0.3f), 0.006f);
                    float hm = Rand(0.4f, 0.55f); if (!Free(root, 0.05f, true) || !ClumpFree(root, 0.035f + hm * 0.4f)) continue; if (ReedClump(root, hm, rng.Next(10, 15), rng.Next(1, 3))) break;
                }
            }
            { float aa = 100 * Mathf.Deg2Rad; var wr = At(aa, Edge(aa) - 0.07f, WaterY - 0.03f); ReedClump(wr, 0.42f, 12, 2); }   // 一丛种在后面的浅水里（叶子从水里长出来）
            for (int g = 0; g < 2000 && clumps < 16; g++)
            {
                float aa = Rand(0, Mathf.PI * 2); bool near = Mathf.Abs(Mathf.DeltaAngle(aa * Mathf.Rad2Deg, -90)) < 50; float rr = Edge(aa) + Rand(0.06f, 0.32f);   // 石缝里或石圈外
                var root = At(aa, rr, 0.008f); float spread = 0.022f; if (!Free(root, spread + 0.012f, true)) continue;
                float hmax0 = near ? Rand(0.06f, 0.09f) : Rand(0.09f, 0.16f), reach = spread + hmax0 * 0.55f;   // 小丛、多丛：一圈都有点绿意
                if (!ClumpFree(root, reach)) continue;
                int nb = rng.Next(10, 16); float hmax = hmax0; var grass = new MB(); int put = 0;
                for (int q = 0; q < nb * 3 && put < nb; q++)
                {
                    float yaw = Rand(0, Mathf.PI * 2); var r0 = root + new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw)) * Rand(0, spread);
                    float h = hmax * Rand(0.55f, 1f), yo = yaw + Rand(-0.4f, 0.4f), le = Rand(0.06f, 0.24f), dr = Rand(0.12f, 0.38f);
                    if (!BladeOk(r0, h, yo, le, dr)) continue;
                    Blade(grass, r0, h, Rand(0.006f, 0.01f), yo, le, dr, Rand(-30, 30), new Color(0.27f, 0.44f, 0.24f), new Color(0.68f, 0.8f, 0.42f)); put++;
                }
                if (put < 6) continue;
                reach = Reach(grass, root); if (!ClumpFree(root, reach)) continue;   // 按实际长出来的范围再查一次
                Put(shore, "Grass_" + clumps, grass.Make("shore_grass_" + clumps), grassMat); clumpAt.Add((root, reach)); clumps++;
            }

            // 5. 睡莲：后半边（30°~150°），离浮漂（玩家这一侧）远
            var lily = new MB(); var lotus = new MB(); var pads = new List<Vector3>();
            for (int g = 0; g < 60 && pads.Count < 7; g++)
            {
                float aa = Rand(30, 150) * Mathf.Deg2Rad, rr = Edge(aa) * Rand(0.6f, 0.86f); float rad = Rand(0.045f, 0.075f);
                var c = At(aa, rr, WaterY + 0.002f); if (pads.Any(p => Vector3.Distance(p, c) < rad + 0.08f)) continue;
                if (new Vector2(c.x - C.x, c.z - C.z).magnitude + rad > Edge(aa) - 0.07f) continue;
                LilyPad(lily, c, rad, Rand(0, Mathf.PI * 2), Rand(0.004f, 0.008f)); pads.Add(c);
            }
            if (pads.Count > 2) { Lotus(lotus, pads[0] + new Vector3(0.012f, 0.006f, 0.006f), 0.034f, 0.3f); Lotus(lotus, pads[2] + new Vector3(-0.01f, 0.006f, 0), 0.026f, 1.1f); }
            Put(shore, "LilyPads", lily.Make("shore_lily"), Mat("shore_lily", 0.008f, true));
            Put(shore, "Lotus", lotus.Make("shore_lotus"), Mat("shore_lotus", 0.006f, true));

            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(pond.gameObject.scene);
            return $"池边：石头 {list.Count} 块、草丛 {clumps}、芦苇 {reeds} 丛、睡莲叶 {pads.Count}、避让物件 {occupied.Count}";
        }

        static Bounds BoundsOf(GameObject o)
        {
            var rs = o.GetComponentsInChildren<Renderer>().Where(r => !(r.transform.parent && r.transform.parent.name.StartsWith("LOD") && r.transform.parent.name != "LOD0") && !(r.name.StartsWith("LOD") && r.name != "LOD0")).ToArray();
            var b = rs.Length > 0 ? rs[0].bounds : new Bounds(o.transform.position, Vector3.zero); foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }
        static bool Overlap(GameObject a, GameObject b)
        {
            var ma = a.GetComponentInChildren<MeshFilter>(); var mb = b.GetComponentInChildren<MeshFilter>(); if (!ma || !mb || !ma.sharedMesh.isReadable || !mb.sharedMesh.isReadable) return false;
            var ca = ma.gameObject.AddComponent<MeshCollider>(); ca.sharedMesh = ma.sharedMesh; ca.convex = true;
            var cb = mb.gameObject.AddComponent<MeshCollider>(); cb.sharedMesh = mb.sharedMesh; cb.convex = true;
            Physics.SyncTransforms();
            bool hit = Physics.ComputePenetration(ca, ca.transform.position, ca.transform.rotation, cb, cb.transform.position, cb.transform.rotation, out _, out float d) && d > 0.002f;
            Object.DestroyImmediate(ca); Object.DestroyImmediate(cb); return hit;
        }
    }
}
