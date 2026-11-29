#if UNITY_EDITOR
// 编辑器调试快捷键（11-28 用户：想看每条传说鱼钓上来是什么样、最后的结局是什么样；相机不要固定）
//   相机照常自己控制：右键拖 = 转头，WASD = 走动（DeskSim）。只在编辑器里有，头显包里没有这段代码。
//   1 = 雷鳗（换成雷雨天）  2 = 月鲸（换成不下雨的夜）  3 = 灯笼巨鮟（换成夜里）
//       → 自动抛到池心 → 浮漂下沉 + 池水变色预警约 3 秒（这时自己捏一下也能提钩）→ 自动钓上 → 完整出场 + 名牌
//       → 展示完照常进房间 / 鱼篓；上一条还在面前展示的会先放进房间；正赶上天亮结算就等它过去再来
//   4 = 满堂祭（结局）：图鉴补齐（房间里原有的鱼照样加入鱼群），时间拨到下午好看黄昏转夜，手里没鱼时开始；看完可以再按一次重看
//   按过任何一个键后，这次运行不再存档（补齐的图鉴不会写进平时测试用的存档）
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

namespace AbyssAngler
{
    public class DebugKeys : MonoBehaviour
    {
        AAApp app; Game G => app.game; bool busy;
        public void Init(AAApp a) { app = a; }

        void Update()
        {
            var kb = Keyboard.current; if (kb == null || app == null || G == null || busy) return;
            if (kb.digit1Key.wasPressedThisFrame) Run(1);
            else if (kb.digit2Key.wasPressedThisFrame) Run(2);
            else if (kb.digit3Key.wasPressedThisFrame) Run(3);
            else if (kb.digit4Key.wasPressedThisFrame) Run(4);
        }

        // ── 性能探针（11-29：满堂祭最热闹时的开销）：读 Unity 自带计数器，每帧记一笔，Report 给出平均 / 最慢 10% / 最慢一帧 ──
        readonly List<float> pf = new(), pg = new(), pb = new(), pl = new(); Unity.Profiling.ProfilerRecorder rMain, rGc, rBatch, rLegend; bool probing;
        public void StartProbe()
        {
            pf.Clear(); pg.Clear(); pb.Clear(); pl.Clear(); probing = true;
            rMain = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "Main Thread", 1);
            rGc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", 1);
            rBatch = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Batches Count", 1);
            rLegend = Unity.Profiling.ProfilerRecorder.StartNew(new Unity.Profiling.ProfilerCategory("Scripts"), "AA.Legend", 1);
        }
        void LateUpdate()
        {
            if (!probing) return;
            if (rMain.Valid && rMain.LastValue > 0) pf.Add(rMain.LastValue / 1e6f); pl.Add(app.lastScriptMs); pg.Add(app.lastAllocKB); if (rBatch.Valid && rBatch.LastValue > 0) pb.Add(rBatch.LastValue);
        }
        static string Stat(List<float> v, string unit) { if (v.Count == 0) return "—"; var s = new List<float>(v); s.Sort(); float avg = 0; foreach (var x in s) avg += x; avg /= s.Count; float p90 = s[(int)(s.Count * 0.9f)]; return $"平均 {avg:0.00}{unit} / 最慢10% {p90:0.00}{unit} / 最慢 {s[s.Count - 1]:0.00}{unit}"; }
        public string StopProbe()
        {
            probing = false; rMain.Dispose(); rGc.Dispose(); rBatch.Dispose(); rLegend.Dispose();
            return $"帧数 {pl.Count}｜游戏脚本 {Stat(pl, " ms")}｜游戏每帧分配 {Stat(pg, " KB")}｜批次 {Stat(pb, "")}｜（编辑器整条主线程 {Stat(pf, " ms")}）";
        }

        /// <summary>按键和自动验收走同一条路</summary>
        public void Run(int k)
        {
            if (busy || app == null || G == null) return;
            if (k == 1) StartCoroutine(Legend("thundereel", "thunder", 1.6f, "thunder"));
            else if (k == 2) StartCoroutine(Legend("moonwhale", "moon", 3.15f, "sun"));   // 夜刚开始：看完出场和展示也不会马上天亮结算
            else if (k == 3) StartCoroutine(Legend("lantern", "glow", 3.15f, "sun"));
            else if (k == 4) StartCoroutine(Festival());
        }

        /// <summary>正赶上天亮结算 / 卷轴：等它过去（最多 30 秒）再接着做，不拒绝</summary>
        IEnumerator WaitPlay()
        {
            if (G.phase == "dayEnd" || G.dawnWait) Debug.Log("[调试键] 正在天亮结算，等它过去就接着来");
            float w = 0; while ((G.phase == "dayEnd" || G.dawnWait) && w < 30f) { w += Time.deltaTime; yield return null; }
        }

        /// <summary>进到能钓鱼的状态、把竿收干净。不行（天亮卷轴 / 满堂祭进行中 / 正在出水）就返回原因</summary>
        string Prep()
        {
            G.storage = null;   // 调试期间不存档
            if (G.festival) return "满堂祭正在进行，等它结束再按";
            if (G.phase == "title") G.Begin();
            if (G.phase == "intro") G.StartDay();
            if (G.phase != "play" || G.dawnWait) return "现在是 " + G.phase + (G.dawnWait ? "（天亮卷轴）" : "") + "，等回到钓鱼再按";
            G.tut = "done";
            var R = G.rod;
            if (R.state == "landing") return "上一条正在出水，等它落到面前再按";
            if (R.state == "show" && R.showUid.HasValue)
            {
                int uid = R.showUid.Value; R.state = "empty"; R.showUid = null;
                if (G.fishes.TryGetValue(uid, out var fi)) { fi.where = "hand"; G.PutFish(uid, "room", G.L.show); }
            }
            else if (R.state != "empty")
            {
                if (R.bait != null) G.ReturnBait(R.bait);
                R.state = "empty"; R.visitor = null; R.fight = null; R.bait = null; R.at = null; R.depth = 0; G.Emit("reeled");
            }
            return null;
        }

        IEnumerator Legend(string id, string bait, float clock, string weather)
        {
            busy = true;
            yield return WaitPlay();
            var why = Prep(); if (why != null) { Debug.LogWarning("[调试键] " + why); busy = false; yield break; }
            G.weather = weather; G.dayT = clock * Defs.TIME_LEN; app.sky.Snap();
            var R = G.rod; var p = new Vector3(G.L.holeC.x, G.L.waterY, G.L.holeC.z);
            if (!G.CastBait(bait, p)) { Debug.LogWarning("[调试键] 抛不了竿（" + R.state + "）"); busy = false; yield break; }
            Debug.Log("[调试键] " + Defs.FISH_BY_ID[id].zh + "：抛竿 → 咬钩预警 → 钓上");
            yield return new WaitForSeconds(1.2f);   // 浮漂落稳
            R.depth = R.target; R.state = "bite"; R.hookPull = 0f;
            R.visitor = new Visitor { fish = Defs.FISH_BY_ID[id], sizeK = 0.7f, phase = "bite", t = 99f };
            G.Emit("bite", new() { { "fish", id }, { "legend", true } });
            yield return new WaitForSeconds(3f);     // 浮漂下沉、池水变色、大涟漪
            if ((R.state == "bite" || R.state == "fight") && R.visitor != null) { R.state = "fight"; G.Land(); }
            busy = false;
        }

        IEnumerator Festival()
        {
            busy = true;
            yield return WaitPlay();
            var why = Prep(); if (why != null) { Debug.LogWarning("[调试键] " + why); busy = false; yield break; }
            foreach (var f in Defs.FISH) if (!G.dex.ContainsKey(f.id)) G.dex[f.id] = new DexEntry { count = 1, maxLen = f.len[0] };
            G.festivalDone = false; G.weather = "sun"; G.dayT = 1.5f * Defs.TIME_LEN; app.sky.Snap();
            Debug.Log("[调试键] 满堂祭：图鉴已补齐（房间里 " + G.room.Count + " 条鱼会加入鱼群）");
            float t = 0; while (!G.festival && t < 4f) { t += Time.deltaTime; yield return null; }
            if (!G.festival) Debug.LogWarning("[调试键] 满堂祭没开始：竿 " + G.rod.state + " / Busy " + G.Busy + " / 教学 " + G.InTut + " / 猫菜单开着 " + app.interaction.menuCat);
            busy = false;
        }
    }
}
#endif
