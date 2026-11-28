// 纸和木牌的网格：
//   Paper(w, h)：和纸九宫格 —— 真纸原件（Resources/UI/washi.png + washi.json，Tools/ui/washi_atlas.py 生成）四周的毛边原样保留、只拉中间，
//                任意长宽都不变形；按长宽比挑形状最接近的那块纸（长条用短冊纸转 90°）。返回版心（扣掉毛边和边距后能排字的矩形）。
//   Plank(w, h, t)：圆角 + 前后倒角的木板（代替方块），正面 UV 平铺整张木纹。
// 两种网格都以中心为原点，正面朝 −z（SignTag.FaceCam 让 −z 对着人）。
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AbyssAngler
{
    public static class PaperKit
    {
        [Serializable] class Piece { public string name; public float[] uv; public float aspect; public float[] border; }
        [Serializable] class Wrap { public Piece[] items; }
        static Piece[] pieces;
        static Piece[] Pieces
        {
            get
            {
                if (pieces == null) { var ta = Resources.Load<TextAsset>("UI/washi"); pieces = ta ? JsonUtility.FromJson<Wrap>("{\"items\":" + ta.text + "}").items : new Piece[0]; }
                return pieces;
            }
        }
        public struct Sheet { public Mesh mesh; public Rect content; }
        static readonly Dictionary<string, Sheet> cache = new();

        /// <summary>w × h 米的一张和纸。kind 可指定 "scrap"（撕下来的小纸片，不规则，按原比例放进 w × h 里）；seed 决定用哪一块。</summary>
        public static Sheet Paper(float w, float h, string kind = null, int seed = 0)
        {
            var key = $"{w:0.0000}|{h:0.0000}|{kind}|{seed}";
            if (cache.TryGetValue(key, out var hit) && hit.mesh) return hit;
            float r = w / h; bool rot = false; string want;
            if (kind != null) want = kind;
            else if (r >= 2.2f) { want = "strip"; rot = true; }
            else if (r <= 0.45f) want = "strip";
            else if (r >= 0.8f && r <= 1.25f) want = "square";
            else { want = "sheet"; rot = r > 1; }
            var cands = Array.FindAll(Pieces, p => p.name.StartsWith(want));
            if (cands.Length == 0) cands = Pieces;
            if (cands.Length == 0) { var q = Quad(w, h, new[] { 0f, 0, 1, 1 }, new[] { 0f, 0, 0, 0 }, false, 1, 1, out var cr0); return cache[key] = new Sheet { mesh = q, content = cr0 }; }
            var pc = cands[Mathf.Abs(seed) % cands.Length];
            float ps = rot ? 1 : pc.aspect, pt = rot ? pc.aspect : 1;     // 这块纸在网格 x / y 方向的相对尺寸
            Mesh m; Rect cr;
            if (want == "scrap")
            {   // 小纸片：整张用，按原比例塞进 w × h
                float k = Mathf.Min(w / ps, h / pt); m = Quad(ps * k, pt * k, pc.uv, new[] { 0f, 0, 0, 0 }, rot, ps * k, pt * k, out cr);
                float mg = 0.16f * Mathf.Min(ps, pt) * k; cr = new Rect(-ps * k / 2 + mg, -pt * k / 2 + mg, ps * k - 2 * mg, pt * k - 2 * mg);
            }
            else
            {
                // 毛边（占这块纸宽 / 高的比例）换到网格方向：l, b, r, t
                var b = pc.border; float[] bs = rot ? new[] { b[1], b[2], b[3], b[0] } : new[] { b[0], b[1], b[2], b[3] };
                float k = Mathf.Min(w, h) / Mathf.Min(ps, pt);                // 纸的短边对齐网格的短边，毛边按这个比例换成米
                m = Quad(w, h, pc.uv, bs, rot, ps * k, pt * k, out cr);
            }
            return cache[key] = new Sheet { mesh = m, content = cr };
        }

        // 九宫格四边形：4×4 顶点；bs = 毛边占纸宽 / 高的比例（l, b, r, t，网格方向）；physW / physH = 这块纸按比例换算后的米数（毛边宽度从这里来）
        static Mesh Quad(float w, float h, float[] uv, float[] bs, bool rot, float physW, float physH, out Rect content)
        {
            float bl = Mathf.Min(bs[0] * physW, w * 0.3f), bb = Mathf.Min(bs[1] * physH, h * 0.3f), br = Mathf.Min(bs[2] * physW, w * 0.3f), bt = Mathf.Min(bs[3] * physH, h * 0.3f);
            float[] xs = { -w / 2, -w / 2 + bl, w / 2 - br, w / 2 }, ys = { -h / 2, -h / 2 + bb, h / 2 - bt, h / 2 };
            float[] ss = { 0, bs[0], 1 - bs[2], 1 }, ts = { 0, bs[1], 1 - bs[3], 1 };
            var v = new Vector3[16]; var u = new Vector2[16]; var n = new Vector3[16];
            for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++)
                {
                    int k = j * 4 + i; v[k] = new Vector3(xs[i], ys[j], 0); n[k] = Vector3.back;
                    float s = ss[i], t = ts[j];
                    u[k] = rot ? new Vector2(Mathf.Lerp(uv[0], uv[2], 1 - t), Mathf.Lerp(uv[1], uv[3], s))   // 转 90°：网格 x 沿纸的高、网格 y 沿纸的宽
                               : new Vector2(Mathf.Lerp(uv[0], uv[2], s), Mathf.Lerp(uv[1], uv[3], t));
                }
            var tri = new List<int>();
            for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++) { int a = j * 4 + i; tri.AddRange(new[] { a, a + 4, a + 5, a, a + 5, a + 1 }); }
            var m = new Mesh { name = "Washi", vertices = v, uv = u, normals = n, triangles = tri.ToArray() }; m.RecalculateBounds();
            float mg = 0.07f * Mathf.Min(w, h);
            content = new Rect(xs[1] + mg, ys[1] + mg, (xs[2] - xs[1]) - 2 * mg, (ys[2] - ys[1]) - 2 * mg);
            return m;
        }

        [Serializable] class SealPiece { public string name; public float[] uv; public float aspect; }
        [Serializable] class SealWrap { public SealPiece[] items; }
        static SealPiece[] seals;
        static readonly Dictionary<string, Mesh> sealMeshes = new();
        /// <summary>朱印（真印原件）：name = ring1 / ring2 / square1 / square2 / oval / dot；size = 宽（米）。挂在 parent 下、局部 −z 方向 0.3 mm（盖在纸面上）。</summary>
        public static GameObject Seal(Transform parent, string name, float size, Vector3 pos, float angle)
        {
            if (seals == null) { var ta = Resources.Load<TextAsset>("UI/seals"); seals = ta ? JsonUtility.FromJson<SealWrap>("{\"items\":" + ta.text + "}").items : new SealPiece[0]; }
            var pc = Array.Find(seals, p => p.name == name); var key = $"{name}|{size:0.0000}";
            if (!sealMeshes.TryGetValue(key, out var m) || !m)
            {
                float w = size, h = pc != null ? size / pc.aspect : size; var uv = pc != null ? pc.uv : new[] { 0f, 0, 1, 1 };
                m = new Mesh { name = "Seal_" + name, vertices = new[] { new Vector3(-w / 2, -h / 2), new Vector3(-w / 2, h / 2), new Vector3(w / 2, h / 2), new Vector3(w / 2, -h / 2) },
                               uv = new[] { new Vector2(uv[0], uv[1]), new Vector2(uv[0], uv[3]), new Vector2(uv[2], uv[3]), new Vector2(uv[2], uv[1]) },
                               normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
                m.RecalculateBounds(); sealMeshes[key] = m;
            }
            var g = new GameObject("Seal_" + name); g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(0, 0, angle);
            g.AddComponent<MeshFilter>().sharedMesh = m; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = AA.Mat("ink"); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        /// <summary>细绳：两股互绞的麻线（每股半径 r、绞距 pitch），从 a 到 b（局部坐标）。挂签、号牌都用它，不用一根光杆。</summary>
        public static Mesh String(Vector3 a, Vector3 b, float r = 0.0008f, float pitch = 0.007f)   // 11-28：半径 0.55 → 0.8 mm（1 米外原来只有约 1.3 像素，头显里细绳会断续闪）
        {
            var d = b - a; float L = d.magnitude; var ax = d / Mathf.Max(1e-6f, L);
            var s1 = Vector3.Cross(ax, Mathf.Abs(ax.y) > 0.9f ? Vector3.right : Vector3.up).normalized; var s2 = Vector3.Cross(ax, s1);
            int rings = Mathf.Max(8, Mathf.CeilToInt(L / pitch * 8)); const int sides = 5;
            var V = new List<Vector3>(); var T = new List<int>();
            for (int strand = 0; strand < 2; strand++)
            {
                int b0 = V.Count;
                for (int i = 0; i <= rings; i++)
                {
                    float t = i / (float)rings, ph = t * L / pitch * Mathf.PI * 2 + strand * Mathf.PI;
                    var c = a + d * t + (Mathf.Cos(ph) * s1 + Mathf.Sin(ph) * s2) * r * 0.9f;
                    var tg = (d + (-Mathf.Sin(ph) * s1 + Mathf.Cos(ph) * s2) * (r * 0.9f * Mathf.PI * 2 * L / pitch)).normalized;
                    var n1 = Vector3.Cross(tg, s1).normalized; var n2 = Vector3.Cross(tg, n1);
                    for (int k = 0; k < sides; k++) { float an = k * Mathf.PI * 2 / sides; V.Add(c + (Mathf.Cos(an) * n1 + Mathf.Sin(an) * n2) * r); }
                }
                for (int i = 0; i < rings; i++) for (int k = 0; k < sides; k++) { int k2 = (k + 1) % sides, p0 = b0 + i * sides; T.AddRange(new[] { p0 + k, p0 + sides + k, p0 + sides + k2, p0 + k, p0 + sides + k2, p0 + k2 }); }
            }
            var m = new Mesh { name = "String", vertices = V.ToArray(), triangles = T.ToArray() }; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        /// <summary>绳环：在局部 XY 平面里的一圈细绳（半径 R、绳粗 r），用来穿过牌子上的孔 / 绕住纸带边。</summary>
        public static Mesh Ring(float R, float r = 0.0008f)
        {
            const int N = 24, S = 6; var V = new List<Vector3>(); var T = new List<int>();
            for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2 / N; var c = new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * R; var o = c.normalized; for (int k = 0; k < S; k++) { float b = k * Mathf.PI * 2 / S; V.Add(c + (o * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b)) * r); } }
            for (int i = 0; i < N; i++) for (int k = 0; k < S; k++) { int i2 = (i + 1) % N, k2 = (k + 1) % S; T.AddRange(new[] { i * S + k, i2 * S + k, i2 * S + k2, i * S + k, i2 * S + k2, i * S + k2 }); }
            var m = new Mesh { name = "Ring", vertices = V.ToArray(), triangles = T.ToArray() }; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        /// <summary>把一块牌子用细绳挂在 hangAt 下面：牌子顶边 topLocal（牌子局部）处穿一个绳环，绳从环顶往上到挂点，挂点再绕一个小环。返回绳的 Transform（挂在 parent 下）。</summary>
        public static Transform HangOn(Transform parent, Transform tag, Vector3 hangAtWorld, Vector3 topLocal, Material m, float thick = 0.004f)
        {   // 牌子顶边往下 4 mm 打个孔，绳环从孔里穿过去（斜 65°，正面看得出是个环），细绳从环顶往上拉到挂点
            var holeL = topLocal + Vector3.down * 0.004f;
            var ring = new GameObject("Loop"); ring.transform.SetParent(tag, false); ring.transform.localPosition = holeL; ring.transform.localRotation = Quaternion.Euler(0, 65, 0);
            ring.AddComponent<MeshFilter>().sharedMesh = Ring(0.0045f); ring.AddComponent<MeshRenderer>().sharedMaterial = m;
            foreach (float z in new[] { -1f, 1f })
            {   // 孔：前后两面各一圈深色
                var h = new GameObject("Hole"); h.transform.SetParent(tag, false); h.transform.localPosition = holeL + new Vector3(0, 0, z * (thick / 2 + 0.0002f));
                h.AddComponent<MeshFilter>().sharedMesh = Ring(0.0014f, 0.0009f); h.AddComponent<MeshRenderer>().sharedMaterial = AA.Mat("toon_dark");
            }
            var cg = new GameObject("String"); cg.transform.SetParent(parent, true); cg.transform.position = Vector3.zero; cg.transform.rotation = Quaternion.identity; cg.transform.localScale = Vector3.one;
            var a = parent.InverseTransformPoint(hangAtWorld); var b = parent.InverseTransformPoint(tag.TransformPoint(holeL + Vector3.up * 0.0048f));
            cg.transform.localPosition = Vector3.zero; cg.AddComponent<MeshFilter>().sharedMesh = String(a, b); cg.AddComponent<MeshRenderer>().sharedMaterial = m;
            return cg.transform;
        }

        static readonly Dictionary<string, Mesh> planks = new();
        /// <summary>圆角木板：w × h × t 米，圆角半径 rc，前后两面一圈倒角 ch。</summary>
        public static Mesh Plank(float w, float h, float t, float rc = -1, float ch = -1)
        {
            if (rc < 0) rc = Mathf.Min(w, h) * 0.12f; if (ch < 0) ch = Mathf.Min(t * 0.35f, rc * 0.5f);
            var key = $"{w:0.0000}|{h:0.0000}|{t:0.0000}|{rc:0.0000}|{ch:0.0000}";
            if (planks.TryGetValue(key, out var hit) && hit) return hit;
            const int seg = 5; var outline = new List<Vector2>();
            Vector2[] cs = { new(w / 2 - rc, h / 2 - rc), new(-w / 2 + rc, h / 2 - rc), new(-w / 2 + rc, -h / 2 + rc), new(w / 2 - rc, -h / 2 + rc) };
            for (int c = 0; c < 4; c++) for (int i = 0; i <= seg; i++) { float a = (c * 90 + 90f * i / seg) * Mathf.Deg2Rad; outline.Add(cs[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a))); }
            int N = outline.Count;
            Vector2 P(int i, float inset) { var c = cs[i / (seg + 1)]; var d = outline[i] - c; return c + d * (rc - inset); }
            var V = new List<Vector3>(); var U = new List<Vector2>(); var T = new List<int>();
            Vector2 Puv(Vector2 p) => new(p.x / w + 0.5f, p.y / h + 0.5f);
            void Cap(float z, float inset, bool front)
            {
                int c0 = V.Count; V.Add(new Vector3(0, 0, z)); U.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i < N; i++) { var p = P(i, inset); V.Add(new Vector3(p.x, p.y, z)); U.Add(Puv(p)); }
                for (int i = 0; i < N; i++) { int a = c0 + 1 + i, b = c0 + 1 + (i + 1) % N; if (front) T.AddRange(new[] { c0, b, a }); else T.AddRange(new[] { c0, a, b }); }
            }
            void Band(float z0, float in0, float z1, float in1)
            {
                int s = V.Count;
                for (int i = 0; i <= N; i++) { var p0 = P(i % N, in0); var p1 = P(i % N, in1); float uu = (float)i / N * 4; V.Add(new Vector3(p0.x, p0.y, z0)); U.Add(new Vector2(uu, 0.02f)); V.Add(new Vector3(p1.x, p1.y, z1)); U.Add(new Vector2(uu, 0.06f)); }
                for (int i = 0; i < N; i++) { int a = s + i * 2; T.AddRange(new[] { a, a + 3, a + 1, a, a + 2, a + 3 }); }   // 从外面看顺时针（Unity 正面）
            }
            Cap(-t / 2, ch, true); Band(-t / 2, ch, -t / 2 + ch, 0); Band(-t / 2 + ch, 0, t / 2 - ch, 0); Band(t / 2 - ch, 0, t / 2, ch); Cap(t / 2, ch, false);
            var m = new Mesh { name = "Plank", vertices = V.ToArray(), uv = U.ToArray(), triangles = T.ToArray() }; m.RecalculateNormals(); m.RecalculateBounds();
            return planks[key] = m;
        }
    }
}
