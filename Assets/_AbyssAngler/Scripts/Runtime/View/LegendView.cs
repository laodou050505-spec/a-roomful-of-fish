// 传说鱼（11-28 用户：传说钓上来要马上有环境变化和音效；有和别的鱼不一样的展示动作；身边要有属性表现，比如雷鳗噼里啪啦的电）
//   ① 咬钩预警：池水从深处泛起这条鱼的颜色、水面一圈圈大涟漪（咬钩 → 出水这段）；
//   ② 出水那一刻起的环境（预警 → 发生 → 收尾，鱼离开展示后 3 秒慢慢恢复）：
//        雷鳗：天色压暗一点，出水时远处滚过一声闷雷、云里亮一下电光，之后隔几秒再亮一下（柔和，不刺眼）
//        月鲸：屋里转成深夜，天上的月亮变大变亮、月晕铺开
//        灯笼巨鮟：屋里的灯和灯笼都暗下去，只剩它额前那盏小灯，附近的萤火虫被引过来绕着它飞
//   ③ 身边的属性（展示、手里、房间里一直都有，房间里收一点）：
//        雷鳗：身体周围窜着细小的蓝白电弧（每 0.06~0.1 秒换一次形状），偶尔跳火花，噼啪声
//        月鲸：身上缓缓飘起银白的光点，往上升、一闪一闪
//        灯笼巨鮟：额前的灯一明一暗地呼吸，照亮周围（真的点光源）
//   ④ 鱼名长卷：出水落到面前时，展示位置上方垂下一张长卷“雷鳗”+ 朱印“传说”，鱼放走时卷回去。
//   展示动作本身在 FishShowView（头顶绕一大圈 + 各自的专属动作）。满堂祭进行时环境由 FestivalView 管，这里只画属性。
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace AbyssAngler
{
    public class LegendView : MonoBehaviour
    {
        AAApp app; Game G => app.game; Layout L => app.game.L;
        int topUid = -1; Renderer[] topRends; float scrollY = -99; GlowBits bits; Material arcMat; readonly List<LineRenderer> arcs = new(); readonly List<float> arcT = new(); Light lure;
        float warn, warnRipT, zapT; string warnId;
        string moodId; int moodUid = -1; float moodK, moodHold, flashT; bool moodLanded;
        Transform scroll, scrollPaper; TextMeshPro scrollText; float scrollK; string scrollId;
        static readonly Color EelCol = new(0.72f, 0.88f, 1f), MoonCol = new(0.88f, 0.92f, 1f), LanternCol = new(1f, 0.78f, 0.45f);
        static Color Tint(string id) => id == "thundereel" ? new Color(0.5f, 0.72f, 1f, 1) : id == "moonwhale" ? new Color(0.82f, 0.86f, 1f, 1) : new Color(1f, 0.72f, 0.38f, 1);
        static readonly int IdTint = Shader.PropertyToID("_AALegendTint");

        public void Init(AAApp a)
        {
            app = a;
            bits = GlowBits.Make(transform, "LegendBits", new Material(AA.Mat("fx_glow")) { name = "legendBits" }, 400, app.cam);
            arcMat = AA.Mat("fx_arc") ? AA.Mat("fx_arc") : new Material(AA.Mat("fx_glow"));
            for (int i = 0; i < 6; i++)
            {
                var lr = AA.Node(transform, "Arc" + i).gameObject.AddComponent<LineRenderer>(); lr.material = arcMat; lr.positionCount = 7; lr.useWorldSpace = true;
                lr.textureMode = LineTextureMode.Stretch; lr.numCapVertices = 2; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false; lr.enabled = false;
                arcs.Add(lr); arcT.Add(0);
            }
            lure = AA.Node(transform, "LureLight").gameObject.AddComponent<Light>(); lure.type = LightType.Point; lure.shadows = LightShadows.None; lure.intensity = 0; lure.color = LanternCol;
            // 鱼名长卷：上面一根木轴、两根细绳吊着，和纸上毛笔写鱼名，右下朱印“传说”
            scroll = AA.Node(transform, "LegendScroll");
            var rod = new GameObject("Rod"); rod.transform.SetParent(scroll, false); rod.AddComponent<MeshFilter>().sharedMesh = PaperKit.Plank(0.7f, 0.022f, 0.022f, 0.011f, 0.004f); rod.AddComponent<MeshRenderer>().sharedMaterial = AA.Mat("toon_wood_dark");
            foreach (var sx in new[] { -0.26f, 0.26f }) { var c = new GameObject("Cord"); c.transform.SetParent(scroll, false); c.AddComponent<MeshFilter>().sharedMesh = PaperKit.String(new Vector3(sx, 0.01f, 0), new Vector3(sx * 0.4f, 0.32f, 0)); c.AddComponent<MeshRenderer>().sharedMaterial = AA.Mat("string"); }
            scrollPaper = AA.Node(scroll, "Paper", new Vector3(0, -0.012f, 0.004f));
            var sh = PaperKit.Paper(0.62f, 0.24f, null, 811); var pg = new GameObject("Sheet"); pg.transform.SetParent(scrollPaper, false); pg.transform.localPosition = new Vector3(0, -0.12f, 0);
            pg.AddComponent<MeshFilter>().sharedMesh = sh.mesh; pg.AddComponent<MeshRenderer>().sharedMaterial = AA.Mat("washi");
            scrollText = TextKit.Text(scrollPaper, "", 0.11f, new Color(0.13f, 0.06f, 0.03f), new Vector3(sh.content.center.x - 0.04f, -0.12f + sh.content.center.y, -0.001f), sh.content.width * 0.8f, sh.content.height, true);
            PaperKit.Seal(scrollPaper, "square1", 0.085f, new Vector3(0.235f, -0.165f, -0.0012f), -6);   // 11-28：“传说”印章放大（原 6 cm 远看只是个小红点）
            var stamp = TextKit.Text(scrollPaper, "传说", 0.016f, new Color(0.98f, 0.94f, 0.88f), new Vector3(0.23f, -0.18f, -0.002f), 0.05f, 0.05f, true); stamp.name = "Stamp";
            scroll.gameObject.SetActive(false);
        }

        /// <summary>传说的演出还没收完（咬钩预警 / 氛围 / 名牌还在）—— 11-28 用户：最后一条是传说时，先演完传说，再开满堂祭</summary>
        public bool Busy => warn > 0.01f || scrollK > 0.01f || (moodId != null && moodK > 0.02f) || G.rod.state == "landing" || (G.rod.state == "show" && G.rod.showUid == moodUid);

        public void OnEvent(GameEvent e)
        {
            switch (e.type)
            {
                case "bite": if (e.data.TryGetValue("legend", out var lg) && lg is true) { warnId = e.data["fish"] as string; warn = Mathf.Max(warn, 0.01f); } break;
                case "miss": case "broke": warnId = null; break;
                case "landing":
                    if ((bool)e.data["legend"]) { moodId = e.data["fish"] as string; moodUid = (int)e.data["uid"]; moodHold = 0; moodLanded = false; flashT = 0; warnId = null; }
                    else warnId = null;
                    break;
            }
        }

        // 这条传说现在的身长（展示时大、房间里小一些，和 FishShowView 一致）
        float LenOf(FishInstance fi) { var f = Defs.FISH_BY_ID[fi.id]; return fi.where is "show" ? FishLook.ShowSize(f, fi.len) : FishLook.RoomSize(f, fi.len); }

        readonly List<(FishInstance fi, FishActor a)> visible = new();
        public void Tick(float dt)
        {
            if (app == null || G == null) return;
            var cam = app.cam.transform; float now = Time.time;
            // ── ① 咬钩预警 ──
            bool warnOn = warnId != null && G.rod.state is "bite" or "fight";
            warn = Mathf.MoveTowards(warn, warnOn ? 1 : 0, dt * (warnOn ? 0.8f : 0.6f));
            var tint = warnId != null ? Tint(warnId) : (moodId != null ? Tint(moodId) : Color.clear); tint.a = warn * 0.45f;
            Shader.SetGlobalVector(IdTint, tint);
            if (warn > 0.3f && (warnRipT -= dt) < 0) { warnRipT = 0.55f; float a = Random.value * 6.28f, q = Random.value * L.holeR * 0.4f; app.ripples.Add(new Vector3(L.holeC.x + Mathf.Cos(a) * q, AALayout.PondC.y, L.holeC.z + Mathf.Sin(a) * q), 1.6f * warn); }

            // ── ② 环境（满堂祭进行时不碰，交给 FestivalView）──
            bool showing = moodUid >= 0 && G.rod.showUid == moodUid;
            if (showing) moodHold = 0; else if (moodId != null) moodHold += dt;
            float want = moodId != null && moodHold < 0.01f ? 1 : 0;
            moodK = Mathf.MoveTowards(moodK, want, dt * (want > moodK ? 0.7f : 0.33f));
            if (moodK <= 0.001f && !showing) { moodId = null; moodUid = -1; }
            if (!G.festival)
            {
                float landT = showing && G.rod.state == "landing" ? G.rod.t : 99;
                app.lightDim = moodId == "thundereel" ? Mathf.Lerp(1, 0.72f, moodK) : moodId == "lantern" ? Mathf.Lerp(1, 0.26f, moodK) : 1;
                app.moodClock = 3.6f; app.moodClockK = moodId == "moonwhale" ? moodK : 0;
                app.moonK = moodId == "moonwhale" ? moodK : 0;
                if (moodId == "thundereel")
                {
                    if (!moodLanded && landT >= 2f && landT < 90) { moodLanded = true; G.flash = 0.85f; app.sfx.Play("thunder", null, 0.55f, 0.9f); flashT = Random.Range(2.5f, 4f); }   // 离开水面那一刻：一声闷雷、云里亮一下
                    else if (moodK > 0.5f && (flashT -= dt) < 0) { flashT = Random.Range(2.5f, 4.5f); G.flash = 0.35f; }
                }
                if (moodId != null && !moodLanded && landT >= 2f && landT < 90 && moodId != "thundereel") { moodLanded = true; app.sfx.Play(moodId == "moonwhale" ? "envelop" : "bell", null, 0.5f, moodId == "moonwhale" ? 0.7f : 0.8f); }
            }

            // ── ③ 身边的属性 ──
            visible.Clear();
            void Add(int uid) { if (G.fishes.TryGetValue(uid, out var fi) && Defs.FISH_BY_ID[fi.id].legend && app.show.TryActor(uid, out var a) && a.root.gameObject.activeInHierarchy) visible.Add((fi, a)); }
            if (G.rod.showUid.HasValue) Add(G.rod.showUid.Value);
            foreach (var h in app.interaction.hands) if (h.state == "fish" && h.data != null) Add(h.data.uid);
            foreach (var uid in G.room) Add(uid);
            int arcUsed = 0, eels = 0, whales = 0, lanterns = 0; Vector3? lurePos = null; float lureLen = 1;
            foreach (var (fi, a) in visible)
            {
                float len = LenOf(fi); bool big = fi.where == "show"; var c = a.root.position; var fw = a.root.forward;
                if (fi.id == "thundereel" && eels++ < 2)
                {
                    for (int k = 0; k < 3 && arcUsed < arcs.Count; k++, arcUsed++)
                    {
                        var lr = arcs[arcUsed]; lr.enabled = true; arcT[arcUsed] -= dt;
                        if (arcT[arcUsed] <= 0)
                        {
                            arcT[arcUsed] = Random.Range(0.06f, 0.1f);
                            float s1 = Random.Range(-0.45f, 0.3f), s2 = s1 + Random.Range(0.12f, 0.3f);
                            var n1 = Vector3.Cross(fw, Random.onUnitSphere).normalized; var n2 = Vector3.Cross(fw, Random.onUnitSphere).normalized;
                            var p1 = c + fw * (s1 * len) + n1 * len * 0.05f; var p2 = c + fw * (s2 * len) + n2 * len * 0.05f; var bow = (n1 + n2).normalized * len * Random.Range(0.04f, 0.09f);
                            for (int i = 0; i < 7; i++) { float u = i / 6f; var p = Vector3.Lerp(p1, p2, u) + bow * Mathf.Sin(u * Mathf.PI); if (i > 0 && i < 6) p += Random.insideUnitSphere * len * 0.025f; lr.SetPosition(i, p); }
                            float w = len * (big ? 0.005f : 0.0045f); lr.startWidth = w; lr.endWidth = w * 0.6f;
                            var col = EelCol; col.a = Random.Range(0.6f, 1f); lr.startColor = lr.endColor = col;
                            if (Random.value < 0.35f) for (int sp = 0; sp < 3; sp++) bits.Emit(p2, Random.insideUnitSphere * 0.4f, EelCol, len * 0.014f, Random.Range(0.15f, 0.3f), 1.5f, 2f);
                        }
                    }
                    if ((zapT -= dt) < 0) { zapT = Random.Range(0.5f, 1.4f); app.sfx.Play("zap", c, big ? 0.35f : 0.14f, Random.Range(0.9f, 1.15f)); }
                }
                else if (fi.id == "moonwhale" && whales++ < 2)
                {
                    float rate = big ? 30 : 8;
                    for (int i = 0; i < Mathf.FloorToInt(rate * dt + Random.value); i++)
                    {
                        var p = c + fw * Random.Range(-0.45f, 0.45f) * len + Random.insideUnitSphere * len * 0.1f;
                        bits.Emit(p, new Vector3(Random.Range(-0.02f, 0.02f), Random.Range(0.06f, 0.13f), Random.Range(-0.02f, 0.02f)), MoonCol, len * Random.Range(0.008f, 0.014f), Random.Range(2.5f, 4f), -0.005f, 0.2f, 6f);
                    }
                }
                else if (fi.id == "lantern" && lanterns++ < 1)
                {
                    var lp = c + fw * 0.56f * len + a.root.up * 0.2f * len; lurePos = lp; lureLen = len;
                    // 11-28 用户：灯笼不要灯光，正常模型就行 → 额前的光晕去掉（模型上画的灯照旧）；只留萤火虫被它吸引过来
                }
            }
            for (int i = arcUsed; i < arcs.Count; i++) if (arcs[i].enabled) arcs[i].enabled = false;
            if (lurePos.HasValue)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(now * 2.4f), night = app.Night;
                lure.intensity = 0;   // 不往周围打光（原来会把旁边的月鲸肚子照成粉色）
                app.fireflyLure = (moodId == "lantern" && moodK > 0.2f) || night > 0.5f ? lurePos : null;
            }
            else { lure.intensity = 0; if (!G.festival) app.fireflyLure = null; }

            // ── ④ 鱼名长卷 ──
            bool scrollOn = showing && moodId != null && (G.rod.state == "show" || (G.rod.state == "landing" && G.rod.t > G.LegendLandT - 1.6f));
            if (scrollOn && scrollId != moodId) { scrollId = moodId; scrollText.text = Loc.T(Defs.FISH_BY_ID[moodId].zh); scrollText.font = Loc.IsEn ? TextKit.Body : TextKit.Brush; }
            scrollK = Mathf.MoveTowards(scrollK, scrollOn ? 1 : 0, dt * (scrollOn ? 1.2f : 1.8f));
            bool sv = scrollK > 0.001f; if (scroll.gameObject.activeSelf != sv) scroll.gameObject.SetActive(sv); if (!sv) scrollY = -99;
            if (sv)
            {
                // 11-28 逐帧自查：月鲸还在往下落时名牌横杆从鲸背上穿出来 → 名牌底边（纸垂下 0.26 m）始终在鱼身实际最高点上方 6 cm 以上，平滑跟着
                var showAt = G.LegendShowAt(moodId);
                // 11-29：名牌按离眼睛的距离放大（展示位外移以后字太小）—— 2 m 以内原大，越远越大，最多 1.7 倍
                float plateK = Mathf.Clamp(Vector3.Distance(cam.position, showAt) / 2f, 1f, 1.7f); scroll.localScale = Vector3.one * plateK;
                float wantY = showAt.y + (moodId == "moonwhale" ? 0.95f : 0.78f);
                if (topUid != moodUid) { topUid = moodUid; topRends = app.show.TryActor(moodUid, out var fa) ? fa.root.GetComponentsInChildren<Renderer>(true) : null; }
                if (topRends != null) { float top = -99; foreach (var r in topRends) if (r && r.enabled && r.gameObject.activeInHierarchy) top = Mathf.Max(top, r.bounds.max.y); if (top > -50) wantY = Mathf.Max(wantY, top + 0.3f * plateK + 0.06f); }
                scrollY = scrollY < -50 ? wantY : Mathf.Lerp(scrollY, wantY, 1 - Mathf.Exp(-dt * 5f));
                var basePos = new Vector3(showAt.x, scrollY, showAt.z);
                scroll.position = basePos + Vector3.up * (1 - AA.Ease(Mathf.Min(1, scrollK * 1.6f))) * 0.4f;
                var toCam = cam.position - scroll.position; toCam.y = 0; scroll.rotation = Quaternion.LookRotation(-toCam, Vector3.up) * Quaternion.Euler(0, 0, Mathf.Sin(now * 0.8f) * 1.2f);
                scrollPaper.localScale = new Vector3(1, Mathf.Max(0.001f, AA.Ease(Mathf.Clamp01((scrollK - 0.35f) / 0.65f))), 1);   // 木轴先垂下来，纸再往下展开
            }
        }
    }
}
