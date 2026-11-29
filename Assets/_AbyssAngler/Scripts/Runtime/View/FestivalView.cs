// 满堂祭（11-28 用户定：23 种鱼全齐后的庆祝；之后照样能钓，不是游戏结束）
//   触发：图鉴第 23 种钓到、手头没事（没在展示 / 没拿东西 / 不在等天亮 / 不在教学）时开始，只演一次（存档记着）。猫掌柜不做动作。
//   0 s     预警：祭典小调响起；天色慢慢转到黄昏（画面时刻，不改真实时间）
//   0~14 s  天空全开：墙边的云堤一圈圈退下去（Game.EnvelopTarget 在满堂祭时 = 1）；10 s 起转入夜，星星亮起来
//   3~14 s  百鱼巡游：房间里原来养的鱼先加入，图鉴里房间里还没有的种类一条接一条从池子里跃出加入，三条传说压轴最后出场；
//           不排队 —— 像一群鱼：大家跟着一个绕着玩家慢慢盘旋上升的“领头点”，各自有一个会慢慢漂的偏位、彼此避让、顺着邻居的方向游，前后拉开成一团
//           月鲸太大，单独在更高处绕大圈（转弯时轻轻侧倾，不翻身）
//   22~36 s 天灯：池面一盏盏纸天灯升起来飘向天空；24~38 s 花火：打开的夜空里开出柔和的花火（颜色取自鱼身上的颜色，声音轻）
//   40 s    收尾：面前垂下一张金边长卷“鱼满堂”+ 称号“满堂主人”+ 收集 23 / 23、用了几天、总收入；捏一下收起
//   收起后：巡游里新跃出的鱼一条条潜回池子；房间里原来的鱼游回原来的位置、接着自己游；天色慢慢回到当前时刻
//   之后留下：天空保持全开；夜里偶尔有一盏天灯从池面飘上去
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace AbyssAngler
{
    public class FestivalView : MonoBehaviour
    {
        AAApp app; Game G => app.game; Layout L => app.game.L;
        enum St { Idle, Run, Card, Outro }
        St st = St.Idle; float t, outroT, idleLanternT = 20, calmT, whaleAng = 1.3f;
        GlowBits bits; Transform root;

        class Swimmer
        {
            public FishActor actor; public FishInstance fi; public Vector3 pos, vel, home, offset; public float lag, size, ph, joinT, leapT; public Vector3 leapFrom; public float diveT = -1, diveDur; public Quaternion baseRot; public bool baseSet; public Vector3 dv0, dv1, dv2, dv3; public bool home2, splashed; public bool fromRoom, leaping, diving, gone, whale;
        }
        readonly List<Swimmer> school = new(); readonly Queue<string> toSpawn = new(); float spawnT;
        class Lantern { public Transform t; public Vector3 p, scale; public float age, ph, life; }
        readonly List<Lantern> lanterns = new(); float lanternT, fireT;
        class Shell { public Vector3 a, b; public float age, dur; public Color c; }
        readonly List<Shell> shells = new();
        static readonly Color[] Palette = { new(1f, 0.78f, 0.35f), new(1f, 0.55f, 0.45f), new(0.45f, 0.85f, 0.85f), new(0.78f, 0.65f, 1f), new(1f, 0.7f, 0.82f), new(0.7f, 0.85f, 1f) };

        // 收尾长卷
        Transform card, cardPaper; TextMeshPro cardHead; readonly TextMeshPro[] cardLines = new TextMeshPro[5]; float cardK;

        public bool Active => st != St.Idle;

        public void Init(AAApp a)
        {
            app = a; root = AA.Node(transform, "FestivalRoot");
            bits = GlowBits.Make(transform, "FestivalBits", new Material(AA.Mat("fx_glow")) { name = "festBits" }, 900, app.cam);
            card = AA.Node(transform, "FestivalCard");
            var dark = AA.Mat("toon_wood_dark");
            void Rod(string n, float y) { var g = new GameObject(n); g.transform.SetParent(card, false); g.transform.localPosition = new Vector3(0, y, 0); g.AddComponent<MeshFilter>().sharedMesh = PaperKit.Plank(0.46f, 0.02f, 0.02f, 0.01f, 0.003f); g.AddComponent<MeshRenderer>().sharedMaterial = dark; }
            Rod("RodTop", 0);
            foreach (var sx in new[] { -0.16f, 0.16f }) { var c = new GameObject("Cord"); c.transform.SetParent(card, false); c.AddComponent<MeshFilter>().sharedMesh = PaperKit.String(new Vector3(sx, 0.01f, 0), new Vector3(sx * 0.3f, 0.5f, 0)); c.AddComponent<MeshRenderer>().sharedMaterial = AA.Mat("string"); }
            cardPaper = AA.Node(card, "Paper", new Vector3(0, -0.012f, 0.004f));
            var sh = PaperKit.Paper(0.4f, 0.5f, null, 1128); var pg = new GameObject("Sheet"); pg.transform.SetParent(cardPaper, false); pg.transform.localPosition = new Vector3(0, -0.25f, 0);
            pg.AddComponent<MeshFilter>().sharedMesh = sh.mesh; pg.AddComponent<MeshRenderer>().sharedMaterial = AA.Mat("washi");
            // 金边：四条细金条贴在纸边上
            var gold = AA.Mat("gold_ribbon") ?? AA.Mat("toon_brass");
            foreach (var (w, h, x, y) in new[] { (0.38f, 0.006f, 0f, -0.018f), (0.38f, 0.006f, 0f, -0.482f), (0.006f, 0.46f, -0.186f, -0.25f), (0.006f, 0.46f, 0.186f, -0.25f) })
            { var g = new GameObject("Gold"); g.transform.SetParent(cardPaper, false); g.transform.localPosition = new Vector3(x, y, -0.0008f); g.AddComponent<MeshFilter>().sharedMesh = PaperKit.Plank(w, h, 0.001f, Mathf.Min(w, h) * 0.5f, 0.0003f); g.AddComponent<MeshRenderer>().sharedMaterial = gold; }
            var ink = new Color(0.13f, 0.06f, 0.03f);
            cardHead = TextKit.Text(cardPaper, "", 0.07f, ink, new Vector3(0, -0.1f, -0.001f), 0.34f, 0.1f, true);
            for (int i = 0; i < cardLines.Length; i++) cardLines[i] = TextKit.Text(cardPaper, "", i == cardLines.Length - 1 ? 0.016f : 0.022f, i == cardLines.Length - 1 ? new Color(0.32f, 0.2f, 0.12f) : ink, new Vector3(0, -0.19f - i * 0.052f, -0.001f), 0.34f, 0.042f);
            cardLines[1].color = new Color(0.66f, 0.17f, 0.11f); cardLines[1].fontSize *= 1.35f; cardLines[1].fontStyle = TMPro.FontStyles.Bold; cardLines[1].richText = true;
            PaperKit.Seal(cardPaper, "square1", 0.045f, new Vector3(0.13f, -0.44f, -0.0012f), -8);
            card.gameObject.SetActive(false);
        }

        public void OnEvent(GameEvent e)
        {
            if (e.type == "festCardDone" && st == St.Card) { st = St.Outro; outroT = 0; foreach (var s in school) if (!s.fromRoom && !s.whale) s.diving = false; }
        }

        Vector3 Head => app.cam.transform.position;
        // 领头点：绕着玩家慢慢盘旋上升（一圈约 15 秒），半径和高度都在轻轻起伏
        /// <summary>鱼群现在的中心（拍商店截图对准用）</summary>
        public Vector3? SchoolCenter { get { int n = 0; var c = Vector3.zero; foreach (var s in school) if (!s.gone && !s.whale) { c += s.pos; n++; } return n > 0 ? c / n : null; } }
        Vector3 Leader(float tt)
        {
            var hp = Head; float ang = tt * 0.42f, rad = 1.7f + 0.25f * Mathf.Sin(tt * 0.4f);
            float y = 1.75f + 0.5f * Mathf.SmoothStep(0, 1, (tt - 3f) / 22f) + 0.12f * Mathf.Sin(tt * 0.7f);   // 11-29：整群再高一点（不靠近地面）
            return new Vector3(hp.x + Mathf.Cos(ang) * rad, y, hp.z + Mathf.Sin(ang) * rad);
        }

        void Begin()
        {
            whaleAng = Mathf.Atan2(app.cam.transform.forward.z, app.cam.transform.forward.x) - 1.6f;   // 从侧面开始绕，很快转到面前
            st = St.Run; t = 0; spawnT = 0; lanternT = 0; fireT = 0; G.BeginFestival(); app.sfx.Play("fest", null, 0.8f, 1f);
            school.Clear(); toSpawn.Clear();
            // 房间里原来的鱼：先加入鱼群（记下原来的位置，结束后游回去）
            var have = new HashSet<string>();
            foreach (var uid in G.room) if (G.fishes.TryGetValue(uid, out var fi))
            {
                have.Add(fi.id);
                var home = fi.swim.pos; { var hd = home - Head; float need = G.HeadClearPublic(fi.swim) + 0.3f; if (hd.magnitude < need) home = G.ClampSwim(Head + (hd.sqrMagnitude > 1e-4f ? hd.normalized : Vector3.forward) * need, fi.swim.size); }   // 原位离头太近就往外挪（回家不回到脸前）
                school.Add(new Swimmer { fi = fi, fromRoom = true, pos = fi.swim.pos, vel = fi.swim.vel, home = home, offset = RandOffset(), lag = Random.Range(-4.5f, 0.5f), ph = Random.value * 10, joinT = 4f + Random.value * 1.5f, whale = fi.id == "moonwhale" });
            }
            // 房间里还没有的种类：一条接一条从池子里跃出（普通鱼打散顺序，三条传说压轴）
            foreach (var f in Defs.FISH.Where(f => !f.legend && !have.Contains(f.id)).OrderBy(_ => Random.value)) toSpawn.Enqueue(f.id);
            foreach (var id in new[] { "thundereel", "lantern", "moonwhale" }) if (!have.Contains(id)) toSpawn.Enqueue(id);
        }
        static bool Legend(Swimmer s) => s.fi != null ? Defs.FISH_BY_ID[s.fi.id].legend : s.actor != null && Defs.FISH_BY_ID.TryGetValue(s.actor.id, out var fd) && fd.legend;
        float Size(Swimmer s) => s.size > 0 ? s.size : s.fi != null ? FishLook.RoomSize(Defs.FISH_BY_ID[s.fi.id], s.fi.len) : 0.3f;
        /// <summary>鱼身的避让半径（按身长，鱼身和前进方向一致，取半长的九成）</summary>
        float Radius(Swimmer s)
        {
            float len = s.size > 0 ? s.size : s.fi != null ? FishLook.RoomSize(Defs.FISH_BY_ID[s.fi.id], s.fi.len) : 0.3f;
            return Mathf.Max(0.1f, len * 0.45f);
        }
        /// <summary>限速转向：方向每秒最多转 maxDeg（按鱼大小），速度大小每帧最多变 dv，且不低于 minSp（一直往前游 → 转弯是弧线，不会原地掉头、不会横着滑）</summary>
        Vector3 Turn(Swimmer s, Vector3 desired, float dt, float dv, float minSp)
        {
            float len = s.size > 0 ? s.size : s.fi != null ? FishLook.RoomSize(Defs.FISH_BY_ID[s.fi.id], s.fi.len) : 0.3f;
            float maxDeg = (s.whale ? 22f : len > 0.9f ? 40f : 75f) * Mathf.Lerp(3f, 1f, Mathf.Clamp01(s.vel.magnitude / 0.35f));   // 游得慢时能拧得急一点（真鱼慢下来能原地拧身），快时划大弧
            float cs = s.vel.magnitude, ds = desired.magnitude;
            if (cs < 1e-3f) return Vector3.MoveTowards(s.vel, desired, dv);
            var dir = ds > 1e-4f ? Vector3.RotateTowards(s.vel / cs, desired / ds, maxDeg * Mathf.Deg2Rad * dt, 0f) : s.vel / cs;
            float hz = new Vector2(dir.x, dir.z).magnitude; if (Mathf.Abs(dir.y) > hz * 0.6f && !s.leaping && !s.diving) { dir.y = Mathf.Sign(dir.y) * hz * 0.6f; dir.Normalize(); }   // 上下不太陡（鱼不竖着游）
            return dir * Mathf.Max(minSp, Mathf.MoveTowards(cs, ds, dv));
        }
        static Vector3 RandOffset() => new(Random.Range(-0.9f, 0.9f), Random.Range(-0.4f, 0.4f), Random.Range(-0.6f, 0.6f));   // 11-28 逐帧自查：原来 ±0.45 m 23 条鱼挤成一团、互相插在一起 → 摊开（再加上 lag 沿路线前后拉开）

        void Spawn(string id)
        {
            var f = Defs.FISH_BY_ID[id]; bool legend = f.legend; float len = legend ? FishLook.RoomSize(f, 0) : Mathf.Lerp(f.len[0], f.len[1], 0.5f) / 100f;
            var a = new FishActor(id, root, false, null, legend ? 0 : 1); a.SetSize(len);
            float ang = Random.value * 6.28f, q = Mathf.Sqrt(Random.value) * L.holeR * 0.7f; var from = new Vector3(L.holeC.x + Mathf.Cos(ang) * q, AALayout.PondC.y, L.holeC.z + Mathf.Sin(ang) * q);
            a.root.position = from; a.root.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            school.Add(new Swimmer { actor = a, pos = from, vel = Vector3.up * 1.2f, offset = RandOffset() * (legend ? 1.4f : 1), lag = legend ? Random.Range(-2.5f, 0.5f) : Random.Range(-4.5f, 0.5f), ph = Random.value * 10, size = len, leaping = true, leapFrom = from, leapT = 0, whale = id == "moonwhale" });
            app.fx.Splash(from, legend ? 1.6f : 0.6f); app.ripples.Add(from, legend ? 1.6f : 0.8f); app.sfx.Play("splash", from, legend ? 0.5f : 0.25f, Random.Range(0.9f, 1.25f));
        }

        public void Tick(float dt)
        {
            if (app == null || G == null) return;
            if (st == St.Idle)
            {
                // 条件满足并且安静了 2 秒才开始（最后一条是传说时：出水 → 展示 → 名牌收起、氛围淡回去 → 停一停 → 满堂祭）
                bool ready = G.FestivalPending && G.phase == "play" && G.rod.state == "empty" && !G.Busy && !G.dawnWait && !G.InTut && !app.interaction.menuCat && !app.legend.Busy;
                calmT = ready ? calmT + dt : 0;
                if (calmT > 2f) { calmT = 0; Begin(); }
                else { TickIdleLanterns(dt); TickLanterns(dt); return; }
            }
            t += dt;
            // ── 气氛：先转黄昏，10 s 起入夜；收尾时淡回当前时刻 ──
            float back = st == St.Outro ? Mathf.Clamp01(outroT / 6f) : 0;
            app.moodClock = Mathf.Lerp(2.55f, 3.5f, Mathf.SmoothStep(0, 1, (t - 10f) / 8f)); app.moodClockK = Mathf.SmoothStep(0, 1, t / 6f) * (1 - back);
            app.lightDim = 1; app.moonK = 0;

            // ── 巡游 ──
            if (st == St.Run && t > 3f && toSpawn.Count > 0 && (spawnT -= dt) <= 0) { var id = toSpawn.Dequeue(); Spawn(id); spawnT = Defs.FISH_BY_ID[id].legend ? 0.8f : 0.42f; }
            TickSchool(dt);
            // ── 天灯 / 花火 ──
            if (st != St.Outro && t > 22f && t < 38f && (lanternT -= dt) <= 0) { lanternT = Random.Range(0.9f, 1.5f); SpawnLantern(); }
            if (st != St.Outro && t > 24f && t < 40f && (fireT -= dt) <= 0) { fireT = Random.Range(1.0f, 1.7f); Launch(); }
            TickLanterns(dt); TickShells(dt);
            // ── 收尾长卷 ──
            if (st == St.Run && t > 40f) { st = St.Card; DrawCard(); }
            TickCard(dt);
            if (st == St.Outro)
            {
                outroT += dt;
                if ((outroT > 7f && school.All(s => s.gone || (s.fromRoom && s.home2))) || outroT > 30f) Finish();   // 新跃出的都潜回去、原来的都回到原位；30 秒兜底（之后房间里的鱼从当时的位置接着游）
            }
        }

        void TickSchool(float dt)
        {
            var hp = Head;
            for (int i = 0; i < school.Count; i++)
            {
                var s = school[i]; if (s.gone) continue;
                Vector3 target; float maxSp = 1.05f, accMax = 2.2f;
                if (s.whale)
                {
                    // 月鲸：在更高处单独绕大圈（不翻身）
                    // 11-29：原来 3.2 m 半径、2.9 m 高的大圈，抬头看鱼群时多半只看得到一截尾巴 → 圈小一点、低一点，并且半径随方向变：
                    //   转到玩家朝向那一侧时最近（约 2.1 m，从斜上方 25° 左右经过），背后那一侧远一些（约 3 m）；高度跟着一起一伏
                    var fwd0 = app.cam.transform.forward; fwd0.y = 0; fwd0 = fwd0.sqrMagnitude > 1e-4f ? fwd0.normalized : Vector3.forward;
                    var dirA = new Vector3(Mathf.Cos(whaleAng), 0, Mathf.Sin(whaleAng)); float facing = Vector3.Dot(dirA, fwd0);   // 1 = 正前方
                    whaleAng += dt * Mathf.Lerp(0.42f, 0.13f, Mathf.SmoothStep(0, 1, facing * 0.5f + 0.5f));   // 11-29：转到面前那一段慢下来（多看一会儿），背后快点绕过去
                    float rr = Mathf.Lerp(3.0f, 2.1f, Mathf.SmoothStep(0, 1, facing * 0.5f + 0.5f)), yy = Mathf.Lerp(2.95f, 2.45f, Mathf.SmoothStep(0, 1, facing * 0.5f + 0.5f)) + 0.12f * Mathf.Sin(t * 0.3f);
                    target = new Vector3(hp.x + dirA.x * rr, yy, hp.z + dirA.z * rr); maxSp = 0.9f; accMax = 0.9f;
                }
                else
                {
                    // 偏位慢慢漂（Perlin）：鱼群里的位置一直在变，不是固定队形
                    float w = t * 0.18f + s.ph;
                    var drift = new Vector3(Mathf.PerlinNoise(w, s.ph) - 0.5f, (Mathf.PerlinNoise(s.ph, w) - 0.5f) * 0.6f, Mathf.PerlinNoise(w + 7.3f, s.ph + 2.1f) - 0.5f) * 0.5f;
                    var lp = Leader(t + s.lag); var lp2 = Leader(t + s.lag + 0.1f); var fwd = (lp2 - lp).normalized; var side = Vector3.Cross(Vector3.up, fwd);
                    var off = s.offset + drift; target = lp + side * off.x + Vector3.up * off.y + fwd * off.z;
                    if (Legend(s))
                    {
                        // 11-29 用户：传说太大，离远一点、在头顶以上那一层绕 —— 目标抬到头顶上方 0.5 m 以上，水平离玩家至少 1.8 m
                        target.y = Mathf.Max(target.y, hp.y + 0.55f + Size(s) * 0.15f);
                        var hz = new Vector3(target.x - hp.x, 0, target.z - hp.z); float hd = hz.magnitude; if (hd < 1.8f) target += (hd > 1e-3f ? hz / hd : fwd) * (1.8f - hd);
                    }
                }
                bool homeward = st == St.Outro && s.fromRoom, diving = st == St.Outro && !s.fromRoom; s.diving = diving;   // 新跃出来的（月鲸也是）都潜回池子
                if (homeward) { target = s.home; float dh0 = (s.home - s.pos).magnitude; maxSp = Mathf.Clamp(dh0 * 0.7f, 0.12f, 0.6f); if (dh0 < 0.15f) s.home2 = true; }   // 11-28：靠近原位时减速（转得过弯），到了就算回家
                if (diving && s.diveT < 0 && !s.leaping && outroT >= (s.whale ? 4.5f : 0.3f * (i % 14)))
                {
                    // 11-28 用户：最后雷鳗和月鲸回不去（试了两次都一样）—— 原来靠转向去“对准”池口，大鱼转得慢、一直绕着池口转 →
                    //   改成一条定好的曲线（三次贝塞尔）：从现在的位置顺着现在的游向出发 → 绕到池口正上方 → 竖直扎进池口中心，一定进得去
                    float big = Mathf.Max(0.3f, Size(s));
                    s.dv0 = s.pos; var d0 = s.vel.sqrMagnitude > 1e-4f ? s.vel.normalized : Vector3.forward;
                    s.dv3 = new Vector3(L.holeC.x, AALayout.PondC.y - 0.35f - big * 0.6f, L.holeC.z);
                    s.dv1 = s.dv0 + d0 * (0.6f + big * 0.8f); s.dv1.y = Mathf.Max(s.dv1.y, 0.8f);
                    s.dv2 = s.dv3 + Vector3.up * (1.2f + big * 1.2f);
                    // 曲线别穿过屋台等道具：沿线取 16 个点查，碰到就把中段抬高再试（最多 5 次）
                    for (int tr = 0; tr < 5; tr++)
                    {
                        bool hit = false;
                        for (int q = 1; q < 15 && !hit; q++) { float kk = q / 15f, uu = 1 - kk; var pp = uu * uu * uu * s.dv0 + 3 * uu * uu * kk * s.dv1 + 3 * uu * kk * kk * s.dv2 + kk * kk * kk * s.dv3; if (pp.y > AALayout.PondC.y + 0.3f && AAObstacles.Push(app, pp, Radius(s)).sqrMagnitude > 1e-6f) hit = true; }
                        if (!hit) break; s.dv1.y += 0.45f; s.dv2.y += 0.45f;
                    }
                    float approx = (s.dv1 - s.dv0).magnitude + (s.dv2 - s.dv1).magnitude + (s.dv3 - s.dv2).magnitude;
                    s.diveDur = approx / (s.whale ? 0.75f : big > 0.9f ? 0.95f : 1.25f); s.diveT = 0;
                }
                if (diving && s.diveT >= 0)
                {
                    s.diveT += dt; float k = Mathf.Clamp01(s.diveT / s.diveDur), u1 = 1 - k;
                    var p = u1 * u1 * u1 * s.dv0 + 3 * u1 * u1 * k * s.dv1 + 3 * u1 * k * k * s.dv2 + k * k * k * s.dv3;
                    s.vel = (p - s.pos) / Mathf.Max(dt, 1e-4f); s.pos = p;
                    if (!s.splashed && p.y < AALayout.PondC.y + 0.05f) { s.splashed = true; app.fx.Splash(new Vector3(p.x, AALayout.PondC.y, p.z), s.whale ? 1.8f : Mathf.Max(0.6f, Size(s))); app.ripples.Add(p, s.whale ? 1.8f : 1f); app.sfx.Play("splash", p, s.whale ? 0.5f : 0.22f, s.whale ? 0.7f : Random.Range(1f, 1.3f)); }
                    if (s.actor != null)
                    {
                        var m = s.actor; m.root.position = p; m.Clip(AALayout.PondC.y, 1);   // 扎进水里的部分不画（和出水一样）
                        var tg = 3 * u1 * u1 * (s.dv1 - s.dv0) + 6 * u1 * k * (s.dv2 - s.dv1) + 3 * k * k * (s.dv3 - s.dv2);
                        if (s.actor != null && FishLook.Flat(s.actor.id)) { float hz2 = new Vector2(tg.x, tg.z).magnitude; tg.y = Mathf.Max(tg.y, -Mathf.Max(hz2, 0.2f) * 1.0f); }   // 鳐往下扎也不超过 45°
                        if (s.baseSet) m.root.rotation = s.baseRot; m.Face(tg, 6f, dt, s.whale ? 70f : 160f); s.baseRot = m.root.rotation; s.baseSet = true; m.amp = 1f; m.freq = s.whale ? 3f : 9f; m.flop = 0; m.hopScale = 0; m.Tick(dt);
                    }
                    if (k >= 1) { s.gone = true; if (s.actor != null) s.actor.Destroy(); }
                    continue;
                }
                if (s.leaping)
                {
                    // 从池子里跃出：一道弧线（1.1 s）并进鱼群
                    s.leapT += dt; float k = Mathf.Clamp01(s.leapT / 1.1f); var mid = Vector3.Lerp(s.leapFrom, target, 0.4f) + Vector3.up * 0.6f;
                    var p = Vector3.Lerp(Vector3.Lerp(s.leapFrom, mid, k), Vector3.Lerp(mid, target, k), k); s.vel = (p - s.pos) / Mathf.Max(dt, 1e-4f); s.pos = p;
                    if (k >= 1) s.leaping = false; if (Random.value < dt * 20 && k < 0.5f) app.fx.Drop(p, s.size);
                    if (s.actor != null) s.actor.Clip(k < 0.6f ? AALayout.PondC.y : 0, k < 0.6f ? 1 : 0);   // 还在水里的那截不画（出水和潜回一样）
                }
                else if (s.fromRoom && t < s.joinT && st == St.Run) { /* 原来房间里的鱼：先自己游一小会儿，再慢慢弯过去并进鱼群 */ var want = Vector3.ClampMagnitude((target - s.pos) * 0.4f, 0.5f); s.vel = Turn(s, want, dt, 0.8f * dt, 0.15f); s.pos += s.vel * dt; s.pos += AAObstacles.Push(app, s.pos, Radius(s)); }
                else
                {
                    var desired = Vector3.ClampMagnitude((target - s.pos) * 1.3f, maxSp);
                    // 彼此避让 + 顺着邻居游（鱼群的感觉，不是排队）
                    Vector3 sep = Vector3.zero, ali = Vector3.zero; int na = 0;
                    for (int j = 0; j < school.Count; j++)
                    {
                        if (j == i) continue; var o = school[j]; if (o.gone) continue; var d = s.pos - o.pos; float dd = d.magnitude;
                        float need = (Size(s) + Size(o)) * 0.42f + 0.1f; if (dd < need && dd > 1e-4f) sep += d / dd * (need - dd) * 3.5f;   // 按两条鱼的身长避让
                        if (dd < 0.7f) { ali += o.vel; na++; }
                    }
                    if (na > 0) desired = Vector3.Lerp(desired, ali / na, 0.25f);
                    desired += sep;
                    bool overHead = Legend(s) && s.pos.y - Size(s) * 0.15f > hp.y + 0.42f;   // 11-29：传说可以从头顶上空游过
                    var bodyP = new Vector3(hp.x, Mathf.Clamp(s.pos.y, 0f, hp.y + 0.12f), hp.z);   // 11-29 用户：不许穿过玩家身体 / 贴着玩家 —— 身体是地面到头顶的竖柱子
                    var toHead = s.pos - bodyP; float dh = toHead.magnitude, hc = 0.6f + Size(s) * 0.5f + (Legend(s) ? 0.5f : 0f); if (!overHead && dh < hc && dh > 1e-4f) desired += toHead / dh * (hc - dh) * 3f;   // 别贴脸（按身长：大鱼离头更远，身子不会从头顶擦过去）
                    // 道具（屋台、石灯笼……）：快碰到时往外 / 往上拐
                    float rr = Radius(s); var pu = AAObstacles.Push(app, s.pos + s.vel * 0.35f, rr); if (pu.sqrMagnitude > 0) desired += pu * 6f + Vector3.up * pu.magnitude * 2f;
                    // 11-28 用户：鱼转身不能一下子掉头 —— 速度方向每秒最多转一定角度（小鱼 75°、传说 40°、月鲸 22°），一直往前游着，掉头就是一道弧线
                    if (homeward && s.home2) desired = Vector3.ClampMagnitude((s.home - s.pos) * 1.5f, 0.12f);   // 到家了：在原位附近慢慢停住
                    s.vel = Turn(s, desired, dt, accMax * dt, homeward ? 0f : s.whale ? 0.25f : 0.3f);
                    s.pos += s.vel * dt;
                    s.pos += AAObstacles.Push(app, s.pos, rr);   // 兜底：不管怎么游，鱼身中心离道具始终至少一个半径（不穿模）
                    { var bp = new Vector3(hp.x, Mathf.Clamp(s.pos.y, 0f, hp.y + 0.12f), hp.z); var th = s.pos - bp; float lh = th.magnitude, hmin = 0.5f + Size(s) * 0.45f; if (!overHead && lh < hmin && lh > 1e-4f) s.pos = bp + th / lh * hmin; }   // 兜底：离头最近也有半个身长多
                    // 兜底：鱼和鱼不重叠（同房间游鱼的规则）
                    for (int j = 0; j < school.Count; j++)
                    {
                        if (j == i) continue; var o = school[j]; if (o.gone || o.leaping) continue; var d = s.pos - o.pos; float dd = d.magnitude, minD = (Size(s) + Size(o)) * 0.3f + 0.06f;
                        if (dd < minD && dd > 1e-4f) s.pos += d / dd * (minD - dd) * 0.5f;
                    }
                    if (!diving && !homeward) s.pos.y = Mathf.Clamp(s.pos.y, 1.05f + Size(s) * 0.2f, s.whale ? 3.4f : 2.5f);   // 11-29：不靠近地面（回原位时按房间游鱼的规则，原位本来就在 1.05 m 以上）
                }
                // 画：原来房间里的鱼写回它自己的游动状态（FishShowView 照常画）；新跃出的鱼自己画
                if (s.fromRoom) { s.fi.swim.pos = s.pos; s.fi.swim.vel = s.vel; }
                else if (s.actor != null)
                {
                    var m = s.actor; m.root.position = s.pos; float spd = s.vel.magnitude;
                    if (s.baseSet) m.root.rotation = s.baseRot;   // 11-28：从“基础朝向”转（侧倾只是画的时候临时加上，不叠进下一帧 —— 原来每帧往上乘，鲸越滚越多 = 用户说的“托马斯回旋”）
                    if (spd > 0.02f) m.Face(new Vector3(s.vel.x, Mathf.Clamp(s.vel.y, -spd * 0.5f, spd * 0.5f), s.vel.z), s.whale ? 1.5f : 4f, dt, s.whale ? 30f : s.size > 0.9f ? 60f : (s.leaping ? 240f : 110f));
                    s.baseRot = m.root.rotation; s.baseSet = true;
                    if (s.whale) m.root.rotation = s.baseRot * Quaternion.AngleAxis(Mathf.Clamp(-m.turn * 22f, -14f, 14f), Vector3.forward);   // 只在转弯时轻轻侧倾（不累积）
                    m.amp = 0.75f + spd * 0.9f; m.freq = (s.whale ? 2f : 6f) + spd * (s.whale ? 2f : 10f); m.flop = 0; m.hopScale = 0; m.Tick(dt);
                }
            }
        }

        void SpawnLantern()
        {
            var pf = AA.Model("ab_lantern"); if (!pf) return;
            var o = Instantiate(pf, root); o.name = "SkyLantern"; var b = AA.BoundsOf(o); float h = Mathf.Max(0.01f, b.size.y); o.transform.localScale *= 0.2f / h;
            foreach (var lg in o.GetComponentsInChildren<LODGroup>()) lg.ForceLOD(1);
            float ang = Random.value * 6.28f, q = Mathf.Sqrt(Random.value) * L.holeR * 0.6f;
            var p = new Vector3(L.holeC.x + Mathf.Cos(ang) * q, AALayout.PondC.y + 0.05f, L.holeC.z + Mathf.Sin(ang) * q);
            foreach (var li in o.GetComponentsInChildren<Light>()) Destroy(li);   // 11-28 用户：灯笼不要灯光，正常模型就行
            lanterns.Add(new Lantern { t = o.transform, p = p, scale = o.transform.localScale, ph = Random.value * 6.28f, life = Random.Range(18f, 24f) });
        }
        void TickIdleLanterns(float dt)
        {
            // 满堂祭以后：夜里偶尔有一盏天灯从池面飘上去
            if (!G.festivalDone || G.phase != "play" || app.Night < 0.6f) return;
            if ((idleLanternT -= dt) <= 0) { idleLanternT = Random.Range(35f, 60f); SpawnLantern(); }
        }
        void TickLanterns(float dt)
        {
            for (int i = lanterns.Count - 1; i >= 0; i--)
            {
                var l = lanterns[i]; l.age += dt;
                l.p += new Vector3(Mathf.Sin(l.age * 0.5f + l.ph) * 0.03f, 0.16f, Mathf.Cos(l.age * 0.4f + l.ph) * 0.03f) * dt;
                float fade = Mathf.Clamp01(l.age / 1.5f) * (1 - Mathf.SmoothStep(0, 1, (l.p.y - 3.6f) / 1.2f));
                l.t.position = l.p; l.t.rotation = Quaternion.Euler(Mathf.Sin(l.age + l.ph) * 4f, l.age * 6f, Mathf.Cos(l.age * 0.8f + l.ph) * 4f); l.t.localScale = l.scale * Mathf.Max(0.001f, fade);   // 11-28 用户：灯笼不要灯光 → 去掉光晕，只是模型；飞远时慢慢缩小消失（出水时也是慢慢长出来）
                if (fade <= 0.01f && l.age > 2f || l.age > l.life) { Destroy(l.t.gameObject); lanterns.RemoveAt(i); }
            }
        }

        void Launch()
        {
            var hp = Head; float ang = Random.value * 6.28f, dist = Random.Range(3.0f, 4.0f);
            var b = new Vector3(hp.x + Mathf.Cos(ang) * dist, Random.Range(3.0f, 3.9f), hp.z + Mathf.Sin(ang) * dist);
            shells.Add(new Shell { a = new Vector3(b.x, 1.4f, b.z), b = b, dur = Random.Range(0.55f, 0.75f), c = Palette[Random.Range(0, Palette.Length)] });
        }
        void TickShells(float dt)
        {
            for (int i = shells.Count - 1; i >= 0; i--)
            {
                var s = shells[i]; s.age += dt; float k = s.age / s.dur;
                if (k < 1) { var p = Vector3.Lerp(s.a, s.b, 1 - (1 - k) * (1 - k)); bits.Emit(p, Vector3.down * 0.05f, new Color(1, 0.9f, 0.7f, 0.7f), 0.03f, 0.35f); continue; }
                // 炸开：一圈柔和的光点慢慢散开、往下飘、一闪一闪
                var c2 = Palette[Random.Range(0, Palette.Length)];
                for (int n = 0; n < 70; n++) { var d = Random.onUnitSphere; bits.Emit(s.b, d * Random.Range(0.7f, 1.1f) + Vector3.up * 0.15f, n % 3 == 0 ? c2 : s.c, Random.Range(0.035f, 0.06f), Random.Range(1.5f, 2.2f), 0.25f, 0.9f, 10f); }
                bits.Emit(s.b, Vector3.zero, new Color(1, 0.95f, 0.85f, 0.8f), 0.7f, 0.18f);
                app.sfx.Play("pop", s.b, 0.45f, Random.Range(0.85f, 1.15f)); shells.RemoveAt(i);
            }
        }

        void DrawCard()
        {
            bool en = Loc.IsEn; cardHead.font = en ? TextKit.Body : TextKit.Brush; cardHead.text = Loc.T("鱼满堂");
            cardLines[0].text = Loc.T("二十三种鱼，都在这里了");
            cardLines[1].text = DawnView.TitleLine(G.Title, false);   // 称号醒目（和天亮卷轴一致；字号颜色在创建时设）
            cardLines[2].text = Loc.T("用了 {0} 天", G.day);
            cardLines[3].text = $"{Loc.T("总收入")}  {Loc.T("{0} 文", Mathf.RoundToInt(G.total.coins))}";
            cardLines[4].text = Loc.T("捏一下，收起");
        }
        void TickCard(float dt)
        {
            bool on = st == St.Card; cardK = Mathf.MoveTowards(cardK, on ? 1 : 0, dt * (on ? 0.8f : 1.4f));
            bool v = cardK > 0.001f; if (card.gameObject.activeSelf != v) card.gameObject.SetActive(v);
            if (!v) { G.festivalCardAt = null; return; }
            var cam = app.cam.transform; var fw = cam.forward; fw.y = 0; fw = fw.sqrMagnitude > 1e-4f ? fw.normalized : Vector3.forward;
            if (cardK < 0.02f && on) cardBase = new Vector3(cam.position.x, L.headY + 0.22f, cam.position.z) + fw * 0.72f;   // 垂下来时定在玩家面前，之后不跟头
            var pos = cardBase + Vector3.up * (1 - AA.Ease(Mathf.Min(1, cardK * 1.6f))) * 0.45f;
            card.position = pos; var toCam = cam.position - pos; toCam.y = 0; card.rotation = Quaternion.LookRotation(-toCam, Vector3.up) * Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 0.7f) * 1f);
            cardPaper.localScale = new Vector3(1, Mathf.Max(0.001f, AA.Ease(Mathf.Clamp01((cardK - 0.3f) / 0.7f))), 1);
            G.festivalCardAt = on && cardK > 0.9f ? pos + Vector3.down * 0.25f : null;
        }
        Vector3 cardBase;

        void Finish()
        {
            foreach (var s in school) if (!s.fromRoom && s.actor != null && !s.gone) s.actor.Destroy();
            school.Clear(); st = St.Idle; app.moodClockK = 0; G.EndFestival();
        }
    }
}
