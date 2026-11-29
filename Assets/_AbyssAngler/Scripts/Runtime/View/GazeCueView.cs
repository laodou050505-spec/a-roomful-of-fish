// 交互反馈（11-28 用户：眼睛看到的交互点都要有反馈，不然玩家不知道能不能交互；捏的反馈要做好）
//   11-28 第二版（用户：星星很丑，不要；标签照原来那样动一动，物体本身加个简单描边提示）——
//   全游戏统一的一套，叠在各物件自己的小动作（抬起、转过来、凑近、点头……）上面：
//   ① 看着：这个物件外面出现一圈暖白细描边（AA/Outline：给它临时套一层外壳 —— 立体物件沿法线外撑、纸从中心放大并按撕边裁、
//      鱼的外壳也跟着摆尾；宽度按距离换算，远近都是同样的细线），换到新目标时一声很轻的“嗒”；
//   ② 手伸到捏得到的距离（含“看着它、手在 0.42 m 内”）：描边更宽更亮 —— “现在捏就拿到了”；
//   ③ 捏到了：描边闪一下再淡掉；④ 捏了但什么都没捏到：指尖处一圈小小的涟漪 + 轻“嗒”（玩家知道捏合被识别了，只是那里没东西）。
//   拉线 / 翻书拖动时不显示（手里已经有东西）。
using System.Collections.Generic;
using UnityEngine;

namespace AbyssAngler
{
    public class GazeCueView : MonoBehaviour
    {
        AAApp app; Interaction It => app.interaction; Game G => app.game;
        Transform pulse; Mesh pulseMesh; Material mat;
        float cueK, readyK, burstT = -1, pulseT = -1, lastTick; Vector3 pulsePos; PickTarget shown;
        readonly bool[] prevPinch = new bool[2]; readonly string[] prevState = { "free", "free" };
        readonly List<Renderer> lit = new(); readonly List<(Renderer src, MeshRenderer r, Material m, bool fish, Bounds lb)> shells = new(); Shader outlineSh;
        static readonly int IdA = Shader.PropertyToID("_Alpha"), IdW = Shader.PropertyToID("_W"), IdGrow = Shader.PropertyToID("_Grow");
        readonly List<Renderer> cands = new(); float candsAt = -99, retryT;

        static Mesh Ring()
        {
            // 一圈 12 颗小光点（涟漪）
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); var c = new List<Color>();
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI * 2 / 12; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * 0.42f; float s = 0.07f; int b = v.Count;
                v.Add(o + new Vector3(-s, -s)); v.Add(o + new Vector3(s, -s)); v.Add(o + new Vector3(-s, s)); v.Add(o + new Vector3(s, s));
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1));
                for (int i = 0; i < 4; i++) c.Add(Color.white);
                t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
            var m = new Mesh { name = "pinchRing" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one); return m;
        }

        public void Init(AAApp a)
        {
            app = a; outlineSh = AA.Mat("fx_outline") ? AA.Mat("fx_outline").shader : null; mat = AA.Mat("fx_spark") ? AA.Mat("fx_spark") : new Material(AA.Mat("fx_glow"));
            pulseMesh = Ring(); var go = new GameObject("PinchPulse"); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = pulseMesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            go.SetActive(false); pulse = go.transform;
        }

        // ── 找到“被看着的那个物件”的渲染器 ──
        //   鱼（展示 / 鱼篓 / 房间）：直接拿它的身子；其它：在能交互的几组东西（柜台道具、屋台、晴天娃娃、钟、猫菜单、封面、提示纸、收尾卷）里，
        //   找包围盒罩住目标点的最小的那个渲染器，再往上并到“一个物件”（往上一级的整体不超过 0.7 m 就并：灯笼、罐子盖、价签一起亮）。
        void Resolve(PickTarget t, Vector3 at, List<Renderer> outList)
        {
            outList.Clear();
            if ((t.kind == "fish" || t.kind == "basketFish") && app.show.TryActor(t.uid, out var fa)) { fa.root.GetComponentsInChildren(false, outList); outList.RemoveAll(r => r.name == "Outline"); return; }
            Renderer best = null; float bestD = float.MaxValue, bestV = float.MaxValue;
            for (int attempt = 0; attempt < 2; attempt++)
            {
            if (Time.time - candsAt > 2f || attempt == 1)
            {
                candsAt = Time.time; cands.Clear(); var tmp = new List<Renderer>();
                foreach (var root in new[] { app.props ? app.props.transform : null, AA.Root("Stall")?.transform, app.teru ? app.teru.transform : null, app.clock ? app.clock.transform : null, app.catMenu ? app.catMenu.transform : null, app.cover ? app.cover.transform : null, app.ui ? app.ui.transform : null, app.festival ? app.festival.transform : null })
                {
                    if (!root) continue; root.GetComponentsInChildren(false, tmp);
                    foreach (var r in tmp) if (!(r is ParticleSystemRenderer) && !(r is LineRenderer) && !r.GetComponent<GlowBits>() && r.name != "Outline") cands.Add(r);
                }
            }
            // 11-29：交互点和看得见的物件不一定重合（封面的牌子挂在纸带下，离拾取点约 5 cm）→ 取离交互点最近（6 cm 以内）的那个，一样近就取小的
            //   （原来 Bounds.Expand(0.05) 实际每边只外扩 2.5 cm，封面牌子一个都找不到，没有描边）
            best = null; bestD = float.MaxValue; bestV = float.MaxValue;
            foreach (var r in cands)
            {
                if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                var b = r.bounds; if (b.size.magnitude > 1.2f) continue;   // 柜台、屋台架子这种大件不算
                float d = Vector3.Distance(b.ClosestPoint(at), at); if (d > 0.06f) continue;
                float v = b.size.x * b.size.y * b.size.z; d = Mathf.Round(d * 100f);   // 按厘米比远近
                if (d < bestD || (d == bestD && v < bestV)) { bestD = d; bestV = v; best = r; }
            }
            if (best || Time.time - candsAt < 0.25f) break;   // 没找到：可能是候选表缓存时物件还没出现（封面牌子刚垂下来）→ 立刻重建一次再找
            }
            if (!best) return;
            var g = best.transform;
            for (int k = 0; k < 4 && g.parent; k++)
            {
                var p = g.parent; if (p == app.transform || p.parent == null || p == app.props?.transform || p.name == "Stall") break;
                var rs = p.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) break; var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                if (bb.size.magnitude > 0.7f) break; g = p;
            }
            g.GetComponentsInChildren(false, outList);
            outList.RemoveAll(r => r is ParticleSystemRenderer || r is LineRenderer || r.name == "Outline");
        }

        // ── 描边外壳：给 lit 里的每个网格套一层（只套 LOD0 / 不是文字 / 不是发光件），跟着它动（挂成子物体） ──
        void BuildShells()
        {
            ClearShells(); if (!outlineSh) return;
            // 11-29 用户：只要外轮廓 —— 每块部件（只取 LOD0）都挂遮罩 + 描边，遮罩先画完，内部的线被遮掉，只剩整个物件最外面一圈
            bool Lod0(Renderer r) { for (var q = r.transform; q; q = q.parent) if (q.name.StartsWith("LOD") && q.name != "LOD0") return false; return true; }
            foreach (var r in lit)
            {
                if (!r || !Lod0(r)) continue;
                // 11-29：所有部件都挂（遮罩先把整个物件标完，内部的线全被遮掉，只剩最外圈）
                if (!r || !(r is MeshRenderer mr) || r.GetComponent<TMPro.TMP_Text>()) continue;
                var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                bool skip = false; for (var q = r.transform; q; q = q.parent) if (q.name.StartsWith("LOD") && q.name != "LOD0") { skip = true; break; }
                var sm = r.sharedMaterial; if (skip || !sm || sm.shader.name is "AA/Glow" or "AA/Spark" or "AA/Arc") continue;
                var go = new GameObject("Outline"); go.transform.SetParent(r.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh; var or = go.AddComponent<MeshRenderer>(); or.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; or.receiveShadows = false;
                var m = new Material(outlineSh); m.SetColor("_Color", new Color(1f, 0.86f, 0.56f, 1f)); var lb = mf.sharedMesh.bounds; var e = lb.extents; float mx = Mathf.Max(e.x, Mathf.Max(e.y, e.z)), mn = Mathf.Min(e.x, Mathf.Min(e.y, e.z));   // 描边暖金（和奶白的猫、浅色木头拉开）
                bool flat = mn < mx * 0.04f; bool fish = sm.shader.name == "AA/Fish";
                m.SetFloat("_Mode", flat ? 1 : 0); m.SetVector("_Pivot", lb.center);
                if (flat && sm.HasProperty("_BaseMap") && sm.HasProperty("_Cutoff")) { m.SetTexture("_BaseMap", sm.GetTexture("_BaseMap")); m.SetTextureScale("_BaseMap", sm.GetTextureScale("_BaseMap")); m.SetTextureOffset("_BaseMap", sm.GetTextureOffset("_BaseMap")); m.SetFloat("_Cutoff", Mathf.Max(0.01f, sm.GetFloat("_Cutoff"))); }
                if (fish) { m.SetFloat("_Swim", 1); }
                var mm = new Material(m); mm.SetShaderPassEnabled("UniversalForward", false); mm.SetShaderPassEnabled("UniversalForwardOnly", false); mm.renderQueue = 2989;   // 遮罩：只标位置，先画
                m.SetShaderPassEnabled("SRPDefaultUnlit", false); m.renderQueue = 2990;   // 描边：等所有遮罩画完再画
                or.sharedMaterials = new[] { mm, m }; masks.Add(mm); shells.Add((r, or, m, fish, lb));
            }
        }
        readonly List<Material> masks = new();
        void ClearShells() { foreach (var s in shells) { if (s.r) Destroy(s.r.gameObject); if (s.m) Destroy(s.m); } foreach (var m in masks) if (m) Destroy(m); shells.Clear(); masks.Clear(); }
        /// <summary>调试：现在描着谁（几块部件 / 几层壳）</summary>
        public string Debug => (shown != null ? shown.kind : "-") + " lit " + lit.Count + " shells " + shells.Count + " k " + cueK.ToString("F2") + (lit.Count > 0 && lit[0] ? " first " + lit[0].name + "<" + lit[0].transform.parent?.name : "");
        void SetLit(float k)
        {
            if (k <= 0.001f) { ClearShells(); return; }
            if (shells.Count == 0 && lit.Count > 0) BuildShells();
            var cp = app.cam.transform.position;
            foreach (var s in shells)
            {
                if (!s.r || !s.src) continue;
                s.r.enabled = s.src.enabled && s.src.gameObject.activeInHierarchy;
                float dist = Vector3.Distance(cp, s.src.bounds.center), w = Mathf.Clamp(dist * (0.0028f + 0.002f * readyK), 0.0012f, 0.01f);   // 内圈约 0.16°（捏得到时 0.27°），外圈深边再宽 2.4 倍
                s.m.SetFloat(IdA, Mathf.Clamp01(k)); s.m.SetFloat(IdW, w);
                var mk = s.r.sharedMaterials.Length > 1 ? s.r.sharedMaterials[0] : null;
                if (s.fish) { var fm = s.src.sharedMaterial; foreach (var n in SwimProps) if (fm.HasProperty(n)) { s.m.SetFloat(n, fm.GetFloat(n)); if (mk) mk.SetFloat(n, fm.GetFloat(n)); } if (fm.HasProperty("_FinHinge")) { s.m.SetVector("_FinHinge", fm.GetVector("_FinHinge")); if (mk) mk.SetVector("_FinHinge", fm.GetVector("_FinHinge")); } }
                else if (s.m.GetFloat("_Mode") > 0.5)
                {
                    var ls = s.src.transform.lossyScale; var e = s.lb.extents;
                    float g(float ext, float sc) => ext * Mathf.Abs(sc) < 1e-4f ? 1f : 1f + w / (ext * Mathf.Abs(sc));
                    s.m.SetVector(IdGrow, new Vector4(g(e.x, ls.x), g(e.y, ls.y), g(e.z, ls.z), 0));
                }
            }
        }
        static readonly string[] SwimProps = { "_SwimAmp", "_SwimFreq", "_SwimLen", "_SwimPhase", "_SwimDir", "_SwimCenter", "_SwimAxis", "_SwimSpan", "_FlopBend", "_FlopTail", "_FlopHop", "_FlopPivot", "_FlopPlane" };

        public void Tick(float dt)
        {
            if (app == null || It == null) return;
            var cam = app.cam.transform;
            // ── 焦点：手伸到能捏的（含看着它的远处目标）优先，否则眼睛看着的 ──
            PickTarget focus = null; bool ready = false;
            foreach (var h in It.hands) if (h.present && h.state == "free" && h.hover != null && h.hover.kind != "line") { focus = h.hover; ready = true; break; }
            if (focus == null && It.gaze != null && It.gaze.kind != "line") focus = It.gaze;
            bool busy = false; foreach (var h in It.hands) if (h.state is "line" or "page") busy = true;
            if (busy) focus = null;
            Vector3? at = focus != null ? (focus.kind == "page" ? G.L.book : It.TargetPos(focus)) : null;
            if (!at.HasValue) focus = null;
            if (focus != null && !Interaction.Same(focus, shown))
            {
                if (shown == null || Time.time - lastTick > 0.2f) { app.sfx.Play("button", at, 0.1f, 1.8f); lastTick = Time.time; }   // 换到新目标：一声很轻的“嗒”
                if (burstT < 0) { ClearShells(); Resolve(focus, at.Value, lit); cueK = 0; }
                shown = focus;
            }
            else if (focus == null && burstT < 0) shown = null;
            else if (focus != null && lit.Count == 0 && burstT < 0 && Time.time - retryT > 0.3f) { retryT = Time.time; Resolve(focus, at.Value, lit); }   // 还没找到物件（刚出现 / 还在落下）：每 0.3 秒再找一次
            cueK = Mathf.MoveTowards(cueK, focus != null ? 1 : 0, dt * (focus != null ? 6 : 4));
            readyK = Mathf.MoveTowards(readyK, ready ? 1 : 0, dt * 6);

            // ── 捏：捏到东西 → 描边闪一下淡掉；什么都没捏到 → 指尖一圈涟漪 ──
            for (int i = 0; i < 2; i++)
            {
                var h = It.hands[i]; bool down = h.present && h.pinch && !prevPinch[i];
                if (down)
                {
                    if (prevState[i] == "free" && h.state != "free") { burstT = 0; }
                    else if (h.state == "free" && G.phase is "play" or "title" or "dayEnd") { pulseT = 0; pulsePos = h.pos; app.sfx.Play("button", h.pos, 0.12f, 0.8f); }
                }
                prevPinch[i] = h.present && h.pinch; prevState[i] = h.state;
            }

            float k = AA.Ease(cueK) * (0.6f + 0.4f * readyK) * (0.92f + 0.08f * Mathf.Sin(Time.time * 4f));   // 轻轻呼吸
            if (burstT >= 0) { burstT += dt; float q = burstT / 0.4f; k = q < 0.25f ? 1 : 1 - (q - 0.25f) / 0.75f; if (q >= 1) { burstT = -1; cueK = 0; ClearShells(); lit.Clear(); shown = null; } }
            if (lit.Count > 0) { SetLit(Mathf.Clamp01(k)); if (k <= 0.001f && focus == null && burstT < 0) { ClearShells(); lit.Clear(); } }

            // 空捏涟漪
            if (pulseT >= 0)
            {
                pulseT += dt; float q = pulseT / 0.4f; if (q >= 1) { pulseT = -1; pulse.gameObject.SetActive(false); }
                else { pulse.gameObject.SetActive(true); pulse.position = pulsePos; pulse.rotation = Quaternion.LookRotation(pulsePos - cam.position, cam.up); pulse.localScale = Vector3.one * Mathf.Lerp(0.015f, 0.05f, AA.Ease(q)); SetAlpha(pulseMesh, 0.8f * (1 - q), 12); }
            }
        }

        readonly Color[] buf = new Color[48];
        void SetAlpha(Mesh m, float a, int quads)
        {
            int n = quads * 4;
            for (int i = 0; i < n; i++) { float baseA = 1f; buf[i] = new Color(1, 1, 1, baseA * a); }
            m.SetColors(buf, 0, n);
        }
    }
}
