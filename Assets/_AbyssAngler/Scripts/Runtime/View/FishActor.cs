// 一条鱼的身子：P2 预制体 + 摆尾参数 + 水面裁剪 + 水下鱼影副本。
// 摆尾用 _SwimPhase 累加（频率变化时不会跳一下），_SwimFreq 固定 0。
using UnityEngine;

namespace AbyssAngler
{
    public class FishActor
    {
        public readonly Transform root; public readonly string id;
        readonly Renderer[] rs; readonly Material[] mats; readonly float baseLen; readonly bool shadowMode;
        float phase; public float amp = 1, freq = 5;
        static readonly int IdPhase = Shader.PropertyToID("_SwimPhase"), IdAmp = Shader.PropertyToID("_SwimAmp"), IdFreq = Shader.PropertyToID("_SwimFreq"), IdClip = Shader.PropertyToID("_ClipY"), IdClipDir = Shader.PropertyToID("_ClipDir");
        readonly float ampBase;

        /// <param name="lod">只保留这一级（0 = 完整 LODGroup；2 = 剪影 / 小装饰用，面数约 1/7）</param>
        public FishActor(string fishId, Transform parent, bool shadow = false, Color? glow = null, int lod = 0)
        {
            id = fishId; shadowMode = shadow;
            var pf = AA.Model("ab_fish_" + fishId) ?? AA.Model("ab_fish_copper");   // 还没做好的鱼先用铜鲤顶上
            var o = Object.Instantiate(pf); o.name = "Fish_" + fishId + (shadow ? "_shadow" : ""); root = o.transform;
            if (lod > 0)
            {
                // 只留一层：省掉 LODGroup 和其它层的 Renderer（鱼影 14 条 × 4 层会把 draw call 吃光）
                var lg = o.GetComponent<LODGroup>(); if (lg) Object.Destroy(lg);
                for (int li = 0; li < 4; li++) { var t = o.transform.Find("LOD" + li); if (t && li != lod) Object.Destroy(t.gameObject); }
            }
            rs = o.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) rs = o.GetComponentsInChildren<Renderer>(true);
            var src = rs[0].sharedMaterial;
            if (shadow)
            {
                var sm = new Material(AA.Mat("fish_shadow"));
                foreach (var k in new[] { "_SwimLen", "_SwimDir", "_SwimCenter", "_SwimAmp", "_SwimAxis", "_SwimSpan" }) if (src.HasProperty(k)) sm.SetFloat(k, src.GetFloat(k));
                if (glow.HasValue) sm.SetColor("_Glow", glow.Value);
                mats = new[] { sm }; foreach (var r in rs) r.sharedMaterial = sm;
            }
            else
            {
                mats = new Material[rs.Length]; for (int i = 0; i < rs.Length; i++) mats[i] = rs[i].material;   // 每条鱼自己一份材质（摆尾相位不同）
            }
            // 11-28 用户：不同体型的鱼游法要不一样 —— 鳗整条 S 形（4）、鲸尾巴上下拍 + 胸鳍划水（3）；鳐（2）在导入时就设好了
            float axis = fishId is "amber" or "thundereel" ? 4 : fishId == "moonwhale" ? 3 : -1;
            if (axis > 0) foreach (var m in mats) m.SetFloat("_SwimAxis", axis);
            if (fishId == "moonwhale") WhaleFins(rs, mats);
            ampBase = src.HasProperty(IdAmp) ? src.GetFloat(IdAmp) : 0.12f;
            foreach (var m in mats) { if (m.HasProperty(IdFreq)) m.SetFloat(IdFreq, 0); }
            var b = AA.BoundsOf(o); baseLen = Mathf.Max(b.size.z, 0.01f); o.transform.SetParent(parent, false);   // 先量再挂父物体（父物体转过身，量出来的就不是身长了）
            phase = Random.value * 10;
        }
        // ── 鲸的胸鳍：按网格形状找出来（挂在肚子下方、身体前半段两侧的那部分），写进顶点色 G（0 鳍根 → 1 鳍尖），算出鳍根位置给着色器 ──
        //   网格空间：身长沿 z（头在 +z）、横向 x、上 y。每个网格只算一次，所有月鲸共用处理好的副本。
        static readonly System.Collections.Generic.Dictionary<Mesh, (Mesh m, Vector4 hinge)> finCache = new();
        static void WhaleFins(Renderer[] rs, Material[] mats)
        {
            for (int ri = 0; ri < rs.Length; ri++)
            {
                var mf = rs[ri].GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                if (!finCache.TryGetValue(mf.sharedMesh, out var done))
                {
                    var src = mf.sharedMesh; var v = src.vertices; var col = src.colors; if (col == null || col.Length != v.Length) { col = new Color[v.Length]; for (int i = 0; i < col.Length; i++) col[i] = new Color(0, 0, 0, 1); }
                    var b = src.bounds; float len = b.size.z, zTop = b.max.z; const int N = 48; var bottom = new float[N]; for (int k = 0; k < N; k++) bottom[k] = float.MaxValue;
                    int St(float z) => Mathf.Clamp((int)((zTop - z) / len * N), 0, N - 1);   // 0 头 → N 尾
                    for (int i = 0; i < v.Length; i++) if (Mathf.Abs(v[i].x) < len * 0.05f) { int k = St(v[i].z); bottom[k] = Mathf.Min(bottom[k], v[i].y); }
                    for (int k = 0; k < N; k++) if (bottom[k] == float.MaxValue) bottom[k] = k > 0 ? bottom[k - 1] : b.min.y;
                    float hx = 0, hy = 0; int hn = 0;
                    for (int i = 0; i < v.Length; i++)
                    {
                        float t = (zTop - v[i].z) / len; float fin = 0;
                        if (t > 0.12f && t < 0.6f && Mathf.Abs(v[i].x) > len * 0.05f)
                        {
                            float bo = bottom[St(v[i].z)]; fin = Mathf.Clamp01((bo + len * 0.03f - v[i].y) / (len * 0.16f));
                            fin *= Mathf.SmoothStep(0.12f, 0.2f, t) * (1 - Mathf.SmoothStep(0.5f, 0.6f, t));
                            if (fin > 0.02f && fin < 0.2f) { hx += Mathf.Abs(v[i].x); hy += v[i].y; hn++; }
                        }
                        col[i].g = fin;
                    }
                    var m = Object.Instantiate(src); m.name = src.name + "_fins"; m.colors = col;
                    done = (m, hn > 0 ? new Vector4(hx / hn, hy / hn, 0, 0) : Vector4.zero); finCache[src] = done;
                }
                mf.sharedMesh = done.m; if (ri < mats.Length) mats[ri].SetVector("_FinHinge", done.hinge); else foreach (var mm in mats) mm.SetVector("_FinHinge", done.hinge);
            }
        }

        public void SetSize(float metres) => root.localScale = Vector3.one * (metres / baseLen);
        /// <param name="maxDeg">每秒最多转多少度（11-28 用户：鱼转身不能一下子掉过头 —— 真鱼是顺着身子划弧线慢慢转；大鱼传更小的值）</param>
        public void Face(Vector3 dir, float rate = 99, float dt = 1, float maxDeg = 140f)
        {
            if (dir.sqrMagnitude < 1e-6f) return; var f0 = root.forward; var r0 = root.rotation;
            // 11-28 用户：鲸一直“托马斯回旋” —— 头快竖直（跃出 / 扎下去）时拿世界上方当参考轴会算不稳、绕竖轴乱转 → 那时改用鱼自己当前的“上方”
            var q = Quaternion.LookRotation(dir, Mathf.Abs(Vector3.Dot(dir.normalized, Vector3.up)) > 0.85f ? root.up : Vector3.up);
            root.rotation = rate > 50 ? q : Quaternion.Slerp(r0, q, 1 - Mathf.Exp(-rate * dt));
            if (rate <= 50) root.rotation = Quaternion.RotateTowards(r0, root.rotation, maxDeg * dt);
            // 转弯带身子：偏航角速度 → 身体弯向转弯内侧（每秒转 90° ≈ 弯 0.6）
            var a = new Vector3(f0.x, 0, f0.z); var b = new Vector3(root.forward.x, 0, root.forward.z);
            if (a.sqrMagnitude > 1e-6f && b.sqrMagnitude > 1e-6f && dt > 1e-4f) turn = Vector3.SignedAngle(a, b, Vector3.up) / dt / 150f;
        }
        // ── 扑腾：离水的鱼活蹦乱跳 ──
        // 一阵一阵地甩：猛地往一边卷（冲量）→ 弹簧把它拉回来、过冲到另一边 → 再补一下；一阵 2～5 下，歇 0.6～2.5 秒。
        // 每甩一下累一点（力气 1 → 0.45，歇着时慢慢恢复）；甩的时候尾巴快拍、整条往上一弹。
        /// <summary>扑腾强度（0 = 不扑腾，只游泳；1 = 刚出水猛扑）。</summary>
        public float flop;
        /// <summary>弯曲支点（0 头 → 1 尾）：平时 0.38；捏着尾巴时 0.92（甩的是头）。</summary>
        public float flopPivot = 0.38f;
        /// <summary>弹起的幅度系数（鱼篓里 / 托盘上的鱼会弹起来；手里的鱼弹得小）。</summary>
        public float hopScale = 1;
        /// <summary>弯曲平面的范围（弧度）：每甩一下在 planeMin ~ planeMax 里挑一个（0 = 左右甩，π/2 = 上下拱背）。侧身给人看的鱼用 0.7 ~ 1.3。</summary>
        public float planeMin, planeMax;
        /// <summary>转弯弯曲（−0.6 ~ 0.6）：驱动方按偏航角速度给；身体沿弧线弯向转弯内侧（11-26 用户：转弯不能整条硬转）。</summary>
        public float turn;
        float turnS;
        float plane, planeTo;
        float bend, bendV, tailPh, tailK, hop, hopV, kickT, energy = 1; int burstLeft; float side = 1;
        static readonly int IdBend = Shader.PropertyToID("_FlopBend"), IdTail = Shader.PropertyToID("_FlopTail"), IdHop = Shader.PropertyToID("_FlopHop"), IdPivot = Shader.PropertyToID("_FlopPivot"), IdPlane = Shader.PropertyToID("_FlopPlane");
        /// <summary>现在弯了多少（−1 ~ 1），给声音 / 水珠用</summary>
        public float Bend => bend;
        /// <summary>这一帧刚甩了一下（给声音 / 水珠用）</summary>
        public bool Kicked { get; private set; }

        void TickFlop(float dt)
        {
            Kicked = false;
            if (flop <= 0.001f && Mathf.Abs(bend) < 0.002f && Mathf.Abs(hop) < 0.0005f) { bend = bendV = hop = hopV = 0; tailK = 0; return; }
            kickT -= dt;
            if (kickT <= 0 && flop > 0.001f)
            {
                if (burstLeft <= 0) { burstLeft = Random.Range(1, 4); side = Random.value < 0.5f ? -1 : 1; planeTo = Random.Range(planeMin, planeMax); plane = planeTo; }   // 新一阵直接换平面（在两阵之间的静止期换，不会看到身子绕着脊柱拧）   // 一阵里弯曲平面不变（扭身子是一阵一阵换的）
                // 一下：往 side 那边猛卷；连着的几下左右交替
                bendV += side * Random.Range(12f, 19f) * energy * flop; hopV += Random.Range(3.5f, 5f) * energy * flop * hopScale; tailK = 1;
                side = -side; burstLeft--; energy = Mathf.Max(0.45f, energy - 0.07f); Kicked = true;
                kickT = burstLeft > 0 ? Random.Range(0.3f, 0.45f) : Random.Range(1.2f, 3.2f) / Mathf.Max(0.35f, flop);   // 11-26 用户：别抽搐 —— 两下之间留够时间回弹，一阵最多 3 下
            }
            energy = Mathf.Min(1, energy + dt * 0.04f);
            bendV += (-bend * 70f - bendV * 7f) * dt; bend = Mathf.Clamp(bend + bendV * dt, -1.15f, 1.15f);   // 有点过冲的弹簧
            hopV -= 30f * dt; hop += hopV * dt; if (hop < 0) { hop = 0; hopV = hopV < -1.5f ? -hopV * 0.25f : 0; }   // 落回来再小弹一下（每甩一下弹起约 0.1 身长、滞空约 0.3 秒）
            plane = Mathf.Lerp(plane, planeTo, 1 - Mathf.Exp(-dt * 10)); tailK = Mathf.Max(0, tailK - dt * 1.4f); tailPh += dt * (7f + 9f * tailK);
        }

        /// <summary>立刻甩一下（演出用：月鲸翻身后抬尾拍一下）。plane：0 左右甩、π/2 上下拱背</summary>
        public void Kick(float strength, float planeRad) { plane = planeTo = planeRad; bendV += strength; tailK = 1; kickT = 1.2f; burstLeft = 0; Kicked = true; }
        public void Tick(float dt)
        {
            TickFlop(dt); phase += dt * freq; turnS = Mathf.Lerp(turnS, Mathf.Clamp(turn, -0.6f, 0.6f), 1 - Mathf.Exp(-dt * 6f));
            float tail = Mathf.Sin(tailPh) * (0.15f + 0.85f * tailK) * Mathf.Clamp01(flop * 1.5f + tailK);
            float swimAmp = ampBase * amp * (1 - 0.6f * Mathf.Clamp01(Mathf.Abs(bend) * 2));   // 卷着的时候游泳的摆尾收一收
            foreach (var m in mats) { m.SetFloat(IdPhase, phase); m.SetFloat(IdAmp, swimAmp); m.SetFloat(IdBend, bend + turnS); m.SetFloat(IdTail, tail); m.SetFloat(IdHop, hop * 0.35f); m.SetFloat(IdPivot, flopPivot); m.SetFloat(IdPlane, Mathf.Abs(bend) > 0.02f ? plane : 0); }
        }
        /// <summary>只画水面以上（dir=1）/ 以下（dir=-1）/ 不裁（0）</summary>
        public void Clip(float y, float dir) { foreach (var m in mats) if (m.HasProperty(IdClip)) { m.SetFloat(IdClip, y); m.SetFloat(IdClipDir, dir); } }
        /// <summary>刚出水的湿亮（1 → 0，十几秒慢慢干）</summary>
        public void Wet(float k) { foreach (var m in mats) if (m.HasProperty("_Wet")) m.SetFloat("_Wet", k); }
        public void Emission(Color c) { foreach (var m in mats) if (m.HasProperty("_Emission")) m.SetColor("_Emission", c); }
        /// <summary>图鉴剪影：整条压成一个颜色</summary>
        public void Silhouette(Color c) { foreach (var m in mats) { m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", c); if (m.HasProperty("_Pearl")) m.SetFloat("_Pearl", 0); if (m.HasProperty("_GlowCol")) m.SetColor("_GlowCol", Color.black); } }
        public void Show(bool on) { if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on); }
        public void Destroy() { foreach (var m in mats) Object.Destroy(m); Object.Destroy(root.gameObject); }
    }
}
