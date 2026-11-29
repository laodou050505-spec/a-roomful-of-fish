// 出水展示（本游戏的重点）+ 手里拿着的鱼 + 房间里游的鱼。移植自原型 fishShowView.js。
//   普通鱼：从浮漂处破水 → 慢放往上飞 → 停在眼前慢慢转身、身上滴水
//   传说：竖着、头朝上从池子远端拱出来（竖着比池口窄）→ 慢慢放平落到展示位置；水面以下那段画成鱼影（只在池口里）
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AbyssAngler
{
    public class FishShowView : MonoBehaviour
    {
        /// <summary>自检：房间里在游的鱼，朝向和速度的最大夹角（度）/ 最大扑腾强度 / 最大转弯弯曲</summary>
        public string RoomDebug()
        {
            float wa = 0, wf = 0, wt = 0; int n = 0;
            foreach (var uid in G.room) { if (!G.fishes.TryGetValue(uid, out var fi) || !actors.TryGetValue(uid, out var m)) continue; var v = fi.swim.vel; if (v.magnitude < 0.03f) continue; n++; wa = Mathf.Max(wa, Vector3.Angle(m.root.forward, v)); wf = Mathf.Max(wf, m.flop); wt = Mathf.Max(wt, Mathf.Abs(m.turn)); }
            return $"在游 {n} 条 朝向-速度最大夹角 {wa:F1}° 扑腾 {wf:F2} 转弯弯曲 {wt:F2}";
        }

        AAApp app; Game G => app.game; Interaction It => app.interaction;
        readonly Dictionary<int, FishActor> actors = new(); readonly Dictionary<int, FishActor> twins = new(); readonly Dictionary<int, float> showT = new(), wetT = new();
        class Landing { public int uid; public float t; public Vector3 from; public bool legend, slapped; public Quaternion baseRot = Quaternion.identity; public bool baseSet; public float[] lift; }
        Vector3? mouth; public Vector3? Mouth => mouth;   // 出水时鱼嘴的位置（鱼线拴在这里）
        Landing landing;
        readonly Light[] glows = new Light[4];
        Transform root;

        public void Init(AAApp a)
        {
            app = a; root = AA.Node(transform, "FishActors");
            for (int i = 0; i < glows.Length; i++) { var l = AA.Node(root, "FishGlow").gameObject.AddComponent<Light>(); l.type = LightType.Point; l.range = 1.6f; l.intensity = 0; l.shadows = LightShadows.None; glows[i] = l; }
        }
        /// <summary>这条鱼现在的身子（传说的属性特效 / 满堂祭要用）</summary>
        public bool TryActor(int uid, out FishActor a) => actors.TryGetValue(uid, out a);
        FishActor For(FishInstance fi) { if (!actors.TryGetValue(fi.uid, out var a)) { a = new FishActor(fi.id, root, false); actors[fi.uid] = a; showT[fi.uid] = 0; } return a; }
        /// 出水后 14 秒里慢慢干（展示、拿在手里、放进房间都算）
        void Dry(int uid, FishActor m, float dt) { if (!wetT.TryGetValue(uid, out var t)) return; t -= dt; if (t <= 0) { wetT.Remove(uid); m.Wet(0); } else { wetT[uid] = t; m.Wet(Mathf.SmoothStep(0, 1, t / 14f)); } }
        FishActor TwinFor(FishInstance fi) { if (!twins.TryGetValue(fi.uid, out var a)) { a = new FishActor(fi.id, root, true, FishLook.Glow(fi.id), 1); twins[fi.uid] = a; } return a; }
        void Twin(FishInstance fi, FishActor m, bool on)
        {
            if (on)
            {
                var t = TwinFor(fi); t.Show(true); t.root.SetPositionAndRotation(m.root.position, m.root.rotation); t.root.localScale = m.root.localScale; t.amp = m.amp; t.freq = m.freq; t.Tick(0.016f);
                float wy = AALayout.PondC.y; m.Clip(wy, 1); t.Clip(wy, -1);
            }
            else { m.Clip(0, 0); if (twins.TryGetValue(fi.uid, out var t)) { t.Destroy(); twins.Remove(fi.uid); } }
        }

        public void OnEvent(GameEvent ev)
        {
            if (ev.type != "landing") return;
            int uid = (int)ev.data["uid"]; bool legend = (bool)ev.data["legend"];
            var from = app.pond.lineEntry ?? new Vector3(G.L.holeC.x, AALayout.PondC.y, G.L.holeC.z - 0.3f);
            landing = new Landing { uid = uid, from = from, legend = legend }; wetT[uid] = 14;
            For(G.fishes[uid]).root.position = from;
            app.fx.Splash(from, legend ? 2.2f : 1); app.ripples.Add(from, legend ? 2 : 1.2f);
        }

        public void Tick(float dt)
        {
            var alive = new HashSet<int>(); var R = G.rod; var L = G.L;
            mouth = null;
            if (R.showUid.HasValue && G.fishes.TryGetValue(R.showUid.Value, out var sf))
            {
                var f = Defs.FISH_BY_ID[sf.id]; var m = For(sf); alive.Add(sf.uid); float size = FishLook.ShowSize(f, sf.len); m.SetSize(size);
                var target = G.ShowPos();
                if (R.state == "landing" && landing != null && landing.uid == sf.uid)
                {
                    if (f.legend)
                    {
                        // 11-28 传说出水（Game.LegendLandT：雷鳗 9 s / 灯笼巨鮟 10 s / 月鲸 11 s）：每条传说有自己的展示动作 ——
                        //   A 0~2 s   竖着、头朝上从池子远端慢慢拱出来（水面以下画成鱼影）
                        //   B 绕圈（Game.LegendCircleT 秒，顺时针）离开水面，在玩家头顶上方缓缓绕一大圈（顺着游的方向转身、身子跟着弯，转身每秒有上限；经过屋台等道具时从上方掠过），绕圈中途做专属动作：
                        //             雷鳗：像蛇一样整条扭着，盘成 S 形“之”字游走两下；月鲸：太大，绕在更高处，转弯时轻轻侧倾，抬尾拍一下；灯笼巨鮟：慢慢绕，头左右晃两下
                        //   C 1.5 s   慢慢落到面前的展示位置（绕完头本来就朝 +x，和展示朝向一致，不用掉头）
                        landing.t += dt; float t = landing.t; var hp = app.cam.transform.position;
                        float z0 = L.holeC.z + L.holeR * 0.45f, wy = AALayout.PondC.y;
                        bool whale = f.id == "moonwhale", eel = f.id == "thundereel"; float tB = Game.LegendCircleT(f.id);
                        float rad = whale ? 2.6f : eel ? 1.95f : 1.8f, hUp = whale ? 1.2f : eel ? 0.8f : 0.7f,   /* 11-29 用户：这么大一条太近了 → 绕得更远、更高（都在头顶以上那一层） */ sweep = Mathf.PI * 2 - (whale ? 0.62f : 0.42f);
                        var top = new Vector3(target.x, size * 0.5f + 0.2f, z0);
                        var cc = new Vector3(hp.x, hp.y + hUp, hp.z); float a0 = Mathf.Atan2(top.z - cc.z, top.x - cc.x);
                        float Lift(float u) { if (landing.lift == null) return 0; float q = Mathf.Clamp01(u) * 72; int qi = Mathf.Min(71, (int)q); return Mathf.Lerp(landing.lift[qi], landing.lift[qi + 1], q - qi) * Mathf.SmoothStep(0, 1, u / 0.2f); }   // 出水时渐入（不跳）；末尾不收，交给最后 1.5 s 慢慢降下来
                        Vector3 Circle0(float u) { float e = u * u * (3 - 2 * u), ang = a0 - e * sweep; var c = cc + new Vector3(Mathf.Cos(ang) * rad, Mathf.Sin(u * Mathf.PI) * 0.15f, Mathf.Sin(ang) * rad); c = Vector3.Lerp(top, c, Mathf.SmoothStep(0, 1, u / 0.22f)); return Vector3.Lerp(c, target, Mathf.SmoothStep(0, 1, (u - 0.8f) / 0.2f) * 0.5f); }
                        if (landing.lift == null)
                        {
                            // 11-28 逐帧自查：绕圈会穿过屋台的暖帘和屋檐 → 沿整圈测一遍，鱼身（直的，按半长、半厚）落在道具上方的那几段抬高到顶面以上，再膨胀、抹平成一道平缓的起伏（像从屋台上方掠过去）
                            float half = size * 0.5f, ry = whale ? 0.62f : eel ? 0.24f : size * 0.3f, rw = whale ? 0.5f : eel ? 0.36f : size * 0.2f; var raw = new float[73]; landing.lift = new float[73];
                            for (int k = 6; k <= 64; k++) { float uu = k / 72f; var c0 = Circle0(uu); var fw = Circle0(Mathf.Min(1, uu + 0.01f)) - Circle0(Mathf.Max(0, uu - 0.01f)); raw[k] = AAObstacles.NeedLift(app, c0, fw, half + (eel ? 0.25f : 0.1f), rw, ry, 0.12f); }
                            for (int k = 0; k <= 72; k++) { float mx = 0; for (int j = -6; j <= 6; j++) mx = Mathf.Max(mx, raw[Mathf.Clamp(k + j, 0, 72)]); landing.lift[k] = mx; }
                            for (int pass = 0; pass < 2; pass++) { var sm = (float[])landing.lift.Clone(); for (int k = 0; k <= 72; k++) { float a = 0; for (int j = -4; j <= 4; j++) a += sm[Mathf.Clamp(k + j, 0, 72)]; landing.lift[k] = Mathf.Max(raw[k], a / 9f); } }
                        }
                        Vector3 Circle(float u)   // u 0~1 绕一圈（两头缓），开头从出水点并进来、结尾落向展示位置
                        {
                            float e = u * u * (3 - 2 * u), ang = a0 - e * sweep;   // 顺时针、少绕一小段：停在展示位左前方，最后顺着 +x 游进展示位（头朝向和展示时一致，不用回头）
                            var c = cc + new Vector3(Mathf.Cos(ang) * rad, Mathf.Sin(u * Mathf.PI) * 0.15f, Mathf.Sin(ang) * rad);
                            c = Vector3.Lerp(top, c, Mathf.SmoothStep(0, 1, u / 0.22f)) + Vector3.up * Lift(u);
                            return Vector3.Lerp(c, target, Mathf.SmoothStep(0, 1, (u - 0.8f) / 0.2f) * 0.5f);
                        }
                        Vector3 P(float tt)
                        {
                            if (tt < 2f) { float k1 = AA.Ease(tt / 2f); return new Vector3(target.x, Mathf.Lerp(-size * 0.55f, top.y, k1), z0); }
                            if (tt < 2f + tB) return Circle((tt - 2f) / tB);
                            return Vector3.Lerp(Circle(1), target, AA.Ease((tt - 2f - tB) / 1.5f));
                        }
                        var pos = P(t);
                        float u = Mathf.Clamp01((t - 2f) / tB), win = Mathf.SmoothStep(0, 1, (u - 0.3f) / 0.1f) * (1 - Mathf.SmoothStep(0, 1, (u - 0.72f) / 0.1f));   // 专属动作的窗口
                        if (eel && t > 2f && t < 2f + tB)   // 雷鳗：“之”字游走（左右横移 ±22 cm，两下）
                        {
                            var vel = P(t + 0.05f) - pos; var side = Vector3.Cross(Vector3.up, vel.normalized);
                            pos += side * Mathf.Sin((u - 0.3f) / 0.42f * Mathf.PI * 4) * 0.22f * win;
                        }
                        m.root.position = pos;
                        if (t < 2f) { m.root.rotation = Quaternion.Euler(-90, 90, 0); Twin(sf, m, true); m.amp = 0.7f; m.freq = 3; m.flop = 0.4f; m.flopPivot = 0.38f; m.hopScale = 0; m.planeMin = m.planeMax = 0; }
                        else
                        {
                            Twin(sf, m, false);
                            // 基础朝向单独存一份（翻身 / 晃头叠在它上面，不会一帧帧累积）；转弯时身子弯向内侧（按偏航角速度）
                            if (!landing.baseSet) { landing.baseRot = m.root.rotation; landing.baseSet = true; }
                            var d = P(t + 0.08f) - P(t); var f0 = landing.baseRot * Vector3.forward;
                            float hzd = new Vector2(d.x, d.z).magnitude; if (d.sqrMagnitude > 1e-8f) d.y = Mathf.Clamp(d.y, -hzd * (t < 2f + tB ? 0.7f : 0.35f), hzd * 0.7f);   // 俯仰封顶：升降时身子基本平着（不会一头扎下来）
                            var side = Quaternion.Euler(0, 90, 0); float kc = Mathf.SmoothStep(0, 1, (t - 2f - tB) / 1.3f);
                            var want = d.sqrMagnitude > 1e-8f && hzd > 1e-4f ? Quaternion.Slerp(Quaternion.LookRotation(d, Vector3.up), side, kc) : side;   // 落下那 1.5 s 边降边慢慢转成侧身，到位时正好是展示朝向
                            var rPrev = landing.baseRot; landing.baseRot = Quaternion.Slerp(landing.baseRot, want, 1 - Mathf.Exp(-dt * (t < 2.3f + tB ? (whale ? 2.2f : 3.5f) : 3f)));
                            landing.baseRot = Quaternion.RotateTowards(rPrev, landing.baseRot, (whale ? 80f : eel ? 160f : 120f) * dt);   // 转身限速（不会一下子掉头）
                            var f1 = landing.baseRot * Vector3.forward; var ha = new Vector3(f0.x, 0, f0.z); var hb = new Vector3(f1.x, 0, f1.z);
                            m.turn = t < 2.3f + tB && ha.sqrMagnitude > 1e-6f && hb.sqrMagnitude > 1e-6f ? Mathf.Clamp(Vector3.SignedAngle(ha, hb, Vector3.up) / Mathf.Max(dt, 1e-4f) / 150f, -0.6f, 0.6f) : 0;
                            m.root.rotation = landing.baseRot;
                            m.flop = Mathf.MoveTowards(m.flop, 0, dt); m.hopScale = 0;
                            m.amp = whale ? 0.55f : eel ? 1.1f : 0.8f; m.freq = whale ? 2.2f : eel ? 7f : 4.5f;
                            if (eel) { m.turn = Mathf.Lerp(m.turn, Mathf.Sin((u - 0.3f) / 0.42f * Mathf.PI * 4 + 1.2f) * 0.6f, win); m.amp = 1.25f; }   // 盘成 S 形游（11-28 用户：像蛇，别绷直 → 去掉“一下绷直”，一直扭着）
                            if (whale && t < 2.3f + tB) { m.root.rotation *= Quaternion.AngleAxis(Mathf.Clamp(-m.turn * 22f, -14f, 14f), Vector3.forward); if (u > 0.76f && !landing.slapped) { landing.slapped = true; m.Kick(6f, Mathf.PI * 0.5f); app.fx.Sparkle(pos - m.root.forward * size * 0.45f, 1.6f); app.sfx.Play("splash", pos, 0.5f, 0.6f); } }   // 11-28 用户：翻身像“托马斯回旋”很怪 → 不翻身，只在转弯时轻轻侧倾；抬尾拍一下
                            if (!eel && !whale && t < 2.3f + tB) m.root.rotation = Quaternion.AngleAxis(Mathf.Sin((u - 0.3f) / 0.42f * Mathf.PI * 4) * 24f * win, Vector3.up) * m.root.rotation;   // 灯笼巨鮟：头左右晃两下
                        }
                        if (t < 2f && Random.value < dt * 60) app.fx.Drop(new Vector3(target.x + Random.Range(-.25f, .25f), wy + Random.value * 0.4f, z0 + Random.Range(-.2f, .2f)), size);
                        if (t > 2f && t < 3.2f && Random.value < dt * 30) app.fx.Drop(pos + Random.insideUnitSphere * size * 0.3f, size);   // 离水时一路往下滴
                    }
                    else
                    {
                        // 11-27 用户：出水要有“鱼头被饵拖出水面”的感觉 ——
                        //   0 ~ 0.45 s 破水：嘴叼着线，头先从入水点被拽出水面（水面以下不画），身子还在水里扭；
                        //   0.45 s 起被线拽着划一道弧飞到面前：头朝着前进方向（被拉着走）、身子吊在嘴后面甩（支点在头），一路滴水；快到面前时转成侧身。
                        landing.t += dt; float wy = AALayout.PondC.y;
                        if (landing.t < 0.45f)
                        {
                            float a = AA.Ease(landing.t / 0.45f);
                            var p = landing.from + Vector3.up * Mathf.Lerp(-size * 0.55f, size * 0.22f, a);
                            var pull = app.rod.Tip - p; pull.y = Mathf.Max(pull.y, pull.magnitude * 0.9f);   // 被往上（往竿梢那边）拽
                            if (FishLook.Flat(sf.id)) { var hz0 = new Vector3(pull.x, 0, pull.z); if (hz0.sqrMagnitude < 1e-4f) hz0 = Vector3.forward; pull = hz0.normalized + Vector3.up * 0.55f; }   // 鳐：平着出水（头微微抬起），不竖起来
                            m.root.position = p; m.root.rotation = Quaternion.LookRotation(pull.normalized, Vector3.up);
                            m.Clip(wy, 1); m.amp = 1.4f; m.freq = 16; m.flop = 1; m.flopPivot = 0.12f; m.hopScale = 0; m.planeMin = 0; m.planeMax = 0.4f; Twin(sf, m, true);
                            if (Random.value < dt * 30) app.fx.Drop(landing.from + Random.insideUnitSphere * size * 0.2f + Vector3.up * size * 0.15f, size);
                            if (Random.value < dt * 6) app.ripples.Add(landing.from, 0.6f);
                        }
                        else
                        {
                            float k = AA.Ease(Mathf.Clamp01((landing.t - 0.45f) / 0.8f)), k2 = Mathf.Min(1, k + 0.02f);
                            var a0 = landing.from + Vector3.up * size * 0.22f; var mid = Vector3.Lerp(a0, target, 0.45f) + Vector3.up * 0.28f;
                            Vector3 Arc(float s) => Vector3.Lerp(Vector3.Lerp(a0, mid, s), Vector3.Lerp(mid, target, s), s);
                            var p = Arc(k); var head = Arc(k2) - p; if (head.sqrMagnitude < 1e-8f) head = Vector3.forward;
                            head = Vector3.Slerp(head.normalized, Quaternion.Euler(0, 90, 0) * Vector3.forward, k * k);   // 快到面前时转成侧身
                            if (FishLook.Flat(sf.id)) { float hz1 = new Vector2(head.x, head.z).magnitude; head.y = Mathf.Clamp(head.y, -hz1 * 0.55f, hz1 * 0.55f); if (hz1 < 1e-3f) head = Vector3.forward; }   // 鳐：俯仰不超过约 30°
                            m.root.position = p; m.root.rotation = Quaternion.LookRotation(head, Vector3.up);
                            m.Clip(0, 0); m.amp = 1.2f; m.freq = 14; m.flop = Mathf.Lerp(1, 0.8f, k); m.flopPivot = Mathf.Lerp(0.12f, 0.38f, k); m.hopScale = 0; m.planeMin = 0; m.planeMax = 0.8f; Twin(sf, m, true);   // 吊在嘴上甩尾，越到面前越像正常扑腾
                            if (Random.value < dt * 40) app.fx.Drop(p, size);
                        }
                        mouth = m.root.position + m.root.forward * size * 0.48f;
                    }
                }
                else
                {
                    // 停在眼前：侧身对着玩家，左右慢慢转，两面都看得到
                    Twin(sf, m, false); showT[sf.uid] += dt; float t = showT[sf.uid];
                    m.root.position = AA.Damp(m.root.position, target + new Vector3(0, Mathf.Sin(t * 1.5f) * 0.012f, 0), 4, dt);
                    m.root.rotation = Quaternion.Slerp(m.root.rotation, Quaternion.Euler(0, 90 + Mathf.Sin(t * 0.4f) * 34, 0), 1 - Mathf.Exp(-dt * 4)); m.amp = 0.85f; m.freq = 6.5f;
                    m.flop = t < 4 ? Mathf.Lerp(1, 0.6f, t / 4) : 0.22f; m.flopPivot = 0.38f; m.hopScale = 0.6f; m.planeMin = 0.75f; m.planeMax = 1.35f;   // 刚钓上来猛扑，慢慢变成隔一会儿扑腾一下（一直是活的）
                    if (m.Kicked) { app.fx.Drop(m.root.position + new Vector3(Random.Range(-.3f, .3f) * size, 0, 0), size); app.sfx.Play("flop", m.root.position, 0.75f, Random.Range(0.85f, 1.2f)); }
                    if (t < 6 && Random.value < dt * 6) app.fx.Drop(m.root.position + new Vector3(Random.Range(-.3f, .3f) * size, -size * 0.1f, 0), size);
                }
                Dry(sf.uid, m, dt); m.Tick(dt);
            }
            // 手里拿着的鱼：捏着尾巴，身子往外垂、扭动
            foreach (var h in It.hands)
            {
                if (h.state != "fish" || h.data == null || !G.fishes.TryGetValue(h.data.uid, out var fi)) continue;
                var f = Defs.FISH_BY_ID[fi.id]; var m = For(fi); alive.Add(fi.uid); Twin(fi, m, false);
                float size = f.legend ? FishLook.RoomSize(f, fi.len) : FishLook.ShowSize(f, fi.len); m.SetSize(size);
                var side = h.side == "left" ? 1f : -1f;   // 头朝身体中间前方垂下，不挡视线
                var rot = FishLook.Flat(fi.id) ? Quaternion.Euler(14, side * 25, 0) : Quaternion.Euler(72, side * 25, 0); m.root.rotation = Quaternion.Slerp(m.root.rotation, rot, 1 - Mathf.Exp(-dt * 10));   // 鳐：捏着尾巴平端着（头微微低），不竖着垂下来把背 / 肚皮对着人
                m.root.position = h.pos + m.root.forward * (size * 0.46f); m.amp = 0.8f; m.freq = 9; m.flop = 0.9f; m.flopPivot = 0.92f; m.hopScale = 0.25f; m.planeMin = 0.6f; m.planeMax = 1.3f;   // 捏着尾巴：支点在尾巴上，甩的是头
                if (m.Kicked) app.sfx.Play("flop", m.root.position, 0.75f, Random.Range(0.85f, 1.2f));
                Dry(fi.uid, m, dt); m.Tick(dt);
            }
            // 房间里的鱼
            int li = 0; float night = app.Night;
            foreach (var uid in G.room)
            {
                if (!G.fishes.TryGetValue(uid, out var fi)) continue;
                var f = Defs.FISH_BY_ID[fi.id]; var s = fi.swim; var m = For(fi); alive.Add(uid); Twin(fi, m, false);
                m.SetSize(f.legend ? Mathf.Lerp(FishLook.ShowSize(f, fi.len), FishLook.RoomSize(f, fi.len), AA.Ease(s.grow)) : FishLook.RoomSize(f, fi.len) * Mathf.Min(1, 0.6f + s.grow * 0.4f));
                m.root.position = s.pos; float sp = new Vector2(s.vel.x, s.vel.z).magnitude;
                if (sp > 0.01f) { float pk = 0.4f * Mathf.Clamp01(sp / 0.15f); var d = new Vector3(s.vel.x, Mathf.Clamp(s.vel.y, -sp * pk, sp * pk), s.vel.z); m.Face(d, 4f, dt, f.legend ? 50f : 110f); }   // 11-28：游得慢时身子放平（慢速时一点上下抖动会被放大成来回点头）   // 逻辑里已经是顺滑的弧线，这里跟得紧一点（不会横着滑）
                // 11-27 用户：空中的鱼别夸张扭、抬头别变形 → 进房间后扑腾慢慢停下（从手里放出来时还带着“捏尾巴甩头”的设置），只留左右摆尾
                m.flop = Mathf.MoveTowards(m.flop, 0, dt * 1.2f); m.flopPivot = Mathf.MoveTowards(m.flopPivot, 0.38f, dt); m.planeMin = m.planeMax = 0; m.hopScale = 0;
                m.amp = 0.75f + sp * 1.0f; m.freq = 6f + sp * 12f; Dry(uid, m, dt); m.Tick(dt);
                var gc = FishLook.Glow(fi.id);
                if (gc.HasValue && !f.legend && li < glows.Length) {   /* 11-28：传说不往周围打彩光（太大，染一片） */ var l = glows[li++]; l.transform.position = s.pos; l.color = gc.Value; l.intensity = 0.08f + 0.55f * night; }
            }
            for (; li < glows.Length; li++) glows[li].intensity = 0;
            foreach (var uid in actors.Keys.ToList()) if (!alive.Contains(uid)) { if (twins.TryGetValue(uid, out var t)) { t.Destroy(); twins.Remove(uid); } actors[uid].Destroy(); actors.Remove(uid); }
        }
    }
}
