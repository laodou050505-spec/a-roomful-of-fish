// 鱼满堂逻辑层测试 + 节奏模拟 — Unity Editor 工具
// RunAll() → 22 条测试，每条返回 "✓ 名称" 或 "✗ 名称: 信息"
// Sim(n) → 节奏模拟，对应 sim.mjs
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using AbyssAngler;
using static AbyssAngler.Defs;

namespace AbyssAngler.EditorTools
{
    // ── 内存存档 ──
    class DictStorage : IStorage
    {
        readonly Dictionary<string, object> d = new();
        public object Get(string k) => d.TryGetValue(k, out var v) ? v : null;
        public void Set(string k, object v) => d[k] = MiniJson.Parse(MiniJson.Write(v));   // 真的写成 JSON 再读回来（和真机存档一样），不许只在内存里自洽
    }

    // ── 测试断言辅助 ──
    class TestError : Exception { public TestError(string m) : base(m) {} }

    static class Assert
    {
        public static void Equal<T>(T a, T b, string msg = null)
        {
            if (!EqualityComparer<T>.Default.Equals(a, b))
                throw new TestError(msg ?? $"期望 {b}，实际 {a}");
        }
        public static void Ok(bool cond, string msg = "断言失败")
        {
            if (!cond) throw new TestError(msg);
        }
        public static void DeepEqual(object a, object b, string msg = null)
        {
            var sa = Fmt(a); var sb = Fmt(b);
            if (sa != sb) throw new TestError(msg ?? $"不相等\n  期望 {sb}\n  实际 {sa}");
        }
        static string Fmt(object o) => o switch {
            null => "null",
            System.Collections.IList list => "[" + string.Join(", ", list.Cast<object>().Select(Fmt)) + "]",
            _ => o.ToString()
        };
    }

    // ── 脚本手（对应 rig()）──
    class Rig
    {
        public Game g;
        public Interaction it;
        public Layout L;
        // 右手内部状态
        bool handPresent = true;
        bool handPinch = false;
        Vector3 handPos;
        public Vector3? gazeAt;   // 眼睛看着哪里（null = 没有视线）

        const float DT = 1f / 60f;

        public Rig(int seed = 3)
        {
            g = new Game(seed);
            it = new Interaction(g);
            L = g.L;
            handPos = new Vector3(0.2f, 1.0f, -0.2f);
        }

        HandFrame MakeFrame() => new HandFrame
        {
            hasHead = true, headPos = new Vector3(0f, L.headY, 0f),
            right = new HandIn { present = handPresent, pinch = handPinch, pos = handPos },
            left  = new HandIn { present = false },
            hasGaze = gazeAt.HasValue, gazeDir = gazeAt.HasValue ? (gazeAt.Value - new Vector3(0f, L.headY, 0f)).normalized : Vector3.zero,
        };

        public void Run(float sec, Action<float> fn = null)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(sec / DT));
            for (int i = 0; i < n; i++) { fn?.Invoke((float)i / n); it.Update(MakeFrame(), DT); }
        }

        public void MoveTo(Vector3 p, float sec = 0.25f)
        {
            Vector3 a = handPos;
            Run(sec, (k) => { handPos = Vector3.Lerp(a, p, k); });
            handPos = p; Run(DT);
        }

        public void Pinch(bool on) { handPinch = on; Run(DT * 2f); }
        public void Tap(Vector3 p) { MoveTo(p); Pinch(true); Run(0.1f); Pinch(false); }

        public Vector3 Front() => new Vector3(0.15f, L.headY - 0.5f, -0.32f);

        // 在面前捏住往回（往身体方向）拉 d 米
        // Unity 坐标下池子在 +z，往身体方向 = -z，所以用 f.z - d。
        public void Pull(float d = 0.15f, float sec = 0.25f)
        {
            var f = Front();
            MoveTo(f); Pinch(true);
            MoveTo(new Vector3(f.x, f.y + 0.04f, f.z - d), sec);
            Pinch(false);
        }

        // 拿 i 号饵，手伸到 (0.03, headY-0.45, -handZ) 松开
        // 注意：handZ 参数沿用 JS 原型约定（池子在 -z 方向），
        //        Unity 坐标池子在 +z，取反后才指向池面。
        public void Cast(int i, float handZ)
        {
            MoveTo(L.BaitSlot(i)); Pinch(true);
            MoveTo(new Vector3(0.03f, L.headY - 0.45f, -handZ));
            Pinch(false);
        }

        public void StartPlay(bool tutorial = false)
        {
            Tap(L.titleSign); if (!tutorial) g.tut = "done";   // 其它测试不带第一天教学（教学会停时钟、线不断）
            Run(7.2f);
            Assert.Equal(g.phase, "play", $"startPlay 后应为 play，实际 {g.phase}");
        }

        // 把手设为跟丢
        public void SetPresent(bool p) { handPresent = p; }
        // 直接设置捏合（不经过 Run，用于测试低层）
        public void SetPinch(bool p) { handPinch = p; }
        // 读取当前 Interaction 右手状态
        public Hand Right => it.right;
    }

    // ══════════════════════════════════════════════════════════════
    public static class AALogicTests
    {
        const float DT = 1f / 60f;

        // ─────── 主入口 ───────
        [MenuItem("AbyssAngler/运行全部测试")]
        public static List<string> RunAll()
        {
            var results = new List<string>();
            var tests = new (string name, Action fn)[]
            {
                ("搏鱼 每种普通鱼都能收上来", Test01_FightAllFish),
                ("搏鱼 线太弱断/线够强能过", Test02_FightLineStr),
                ("搏鱼 硬拉断/停手稳/放线最稳", Test03_FightPullGive),
                ("天空包裹进度 房间里养的鱼越多越大、只增不减", Test04_Envelop),
                ("搏鱼 手跟丢时全部冻结", Test05_FightFrozen),
                ("单手抛饵 越往池心越深 不超线长", Test06_CastDepth),
                ("单手 饵盒附近松手回饵 / 偏远松手也回饵", Test07_BaitReturn),
                ("咬钩后捏合 + 拉 = 提钩；没咬时收线", Test08_HookAndReel),
                ("搏鱼时短暂松手不算松 / 1 秒后算松", Test09_GracePeriod),
                ("错过提钩 鱼走开 missed+1", Test10_MissedBite),
                ("跟丢 搏鱼状态冻结不丢鱼", Test11_LostFreeze),
                ("展示鱼 放鱼篓/秤/放生 / 超时自动进鱼篓", Test12_ShowFish),
                ("订单 符合进订单箱完成 不符合退鱼篓", Test13_Orders),
                ("商店 买线 / 退货 / 钱不够买不了", Test14_Shop),
                ("房间养满 游 3 分 不贴脸不出界不穿障碍", Test15_Room),
                ("今日委托 点名未钓到的鱼 送饵 完成", Test16_DailyOrder),
                ("超第 7 天继续 存档读档完整", Test17_SaveLoad),
                ("自动玩家第 1 天 钓到鱼挣到钱", Test18_BotDay1),
                ("每种鱼含传说都能被脚本手钓起", Test19_BotAllFish),
                ("布局净空 默认房间", Test20_LayoutGapDefault),
                ("布局净空 小房间", Test21_LayoutGapSmall),
                ("柜台物件互不重叠且在台面内", Test22_CounterItems),
                ("玩中学 自动玩家按顺序学完 不断线 天不走 教完提委托", Test23_TutorialBot),
                ("玩中学 饵没抛进池子 退回捏饵并换口气", Test24_TutorialRetry),
                ("头显对准 任意站位朝向 → 头在原点朝前 / 高度正确", Test25_MRAlign),
                ("鱼篓 放进去能拿出来 / 鱼多时拿离手最近的那条", Test26_BasketTake),
                ("天亮 正在搏鱼时不结算 收完竿才结算 / 等天亮时不能再抛", Test27_DawnWait),
                ("晴天娃娃 捏一下换明天天气 / 明天真的照这个天气 / 结算写明日天气", Test28_Teru),
                ("猫掌柜菜单 开 / 关 / 回到封面存档能继续", Test29_CatMenu),
                ("告示板的钟 拨到下一个时段 / 夜里拨到天亮 / 教学中拨不动 / 教完逐个介绍功能", Test30_ClockIntro),
                ("看着它捏：一臂之外的货品 / 钟 手到 0.42 m 内能抓，再远不抓；近处照旧按手的位置", Test31_GazeGrab),
                ("教学交差：委托的鱼放进了鱼篓 → 留在交差这一步提示拿出来，不重钓；卖掉了才重钓", Test32_TutDeliverBasket),
                ("订单箱判定够大：箱口上方 30 cm、偏 15 cm 松手也进箱；看着箱子、手 35 cm 外松手也进；离远了不进", Test33_OrderBoxDrop),
                ("翻译表没有重复键（重复会让整张表初始化失败、游戏起不来 —— 11-28 踩过）", Test35_LocKeys),
                ("所有字两种字体都显示得出来（毛笔字体缺的字走霞鹜文楷补 —— 11-28 “灯笼巨□”）", Test36_Glyphs),
                ("房间里三条传说 + 普通鱼游 3 分钟：谁都不会卡住不动（11-28 月鲸 / 雷鳗卡在墙角、卡在正上方的目标下）", Test37_NoStuck),
                ("称号五档按收集种数；天亮挂轴写称号、升级那天标出来；23 种全齐 → 满堂祭（期间天不走、不能抛竿、天空全开），演完记进存档、之后照样能钓", Test34_TitleFestival),
            };

            foreach (var (name, fn) in tests)
            {
                try { fn(); results.Add("✓ " + name); }
                catch (TestError e) { results.Add("✗ " + name + ": " + e.Message); }
                catch (Exception e) { results.Add("✗ " + name + ": [异常] " + e.GetType().Name + " " + e.Message.Split('\n')[0]); }
            }
            foreach (var r in results) Debug.Log(r);
            return results;
        }

        // ══ 测试 01 ══
        static void Test01_FightAllFish()
        {
            foreach (var f in FISH)
            {
                float strVal = f.legend ? LINE_STR[3] : LINE_STR[Mathf.Min(3, new[]{"shallow","mid","deep","abyss"}.ToList().IndexOf(f.layer))];
                var F = new Fight(f, 0.5f, strVal, new Rng(5));
                float t = 0f; float pullT = 0f;
                while (F.done == null && t < 300f)
                {
                    bool safe = F.state != "run" && !F.warn;
                    pullT += DT;
                    bool pulling = safe && (pullT % 0.9f) < 0.3f;
                    F.Update(DT, pulling, pulling ? 0.15f / 0.3f * DT : 0f);
                    t += DT;
                }
                Assert.Equal(F.done, "landed", $"{f.zh} 没收上来（{F.done}，{t:F1}s）");
            }
        }

        // ══ 测试 02 ══
        static void Test02_FightLineStr()
        {
            string Play(float str)
            {
                var F = new Fight(FISH_BY_ID["moonwhale"], 0.5f, str, new Rng(2));
                float t = 0f;
                while (F.done == null && t < 200f)
                {
                    bool danger = F.state == "run" || F.warn;
                    F.Update(DT, true, danger ? 0f : 0.004f);
                    t += DT;
                }
                return F.done;
            }
            Assert.Equal(Play(1.0f), "broke");
            Assert.Equal(Play(2.4f), "landed");
        }

        // ══ 测试 03 ══
        static void Test03_FightPullGive()
        {
            Fight RunOnce(string mode)
            {
                var F = new Fight(FISH_BY_ID["starcod"], 0.5f, 1.35f, new Rng(4));
                F.Enter("run"); F.stateT = 1.8f; F.tension = 0.2f;
                for (int i = 0; i < Mathf.RoundToInt(1.8f / DT) && F.done == null; i++)
                    F.Update(DT, true, mode=="pull" ? 0.15f*DT : 0f, mode=="give" ? 0.08f*DT : 0f);
                return F;
            }
            var a = RunOnce("pull"); var b = RunOnce("hold"); var c = RunOnce("give");
            Assert.Equal(a.done, "broke", $"硬拉张力 {a.tension}");
            Assert.Ok(b.done != "broke" || b.tension > c.tension, "停手不应比放线更差");
            Assert.Ok(c.tension < b.tension || c.tension == 0f, $"放线 {c.tension:F2} < 停手 {b.tension:F2}");
            Assert.Equal(c.done, null, "放线不应断/收");
        }

        // ══ 测试 04 ══
        static void Test04_Envelop()
        {
            var g = new Game(2); g.phase = "play";
            Assert.Equal(g.envelop, 0f);

            int CatchOne(string id)
            {
                g.rod.bait = "dough"; g.rod.state = "fight";
                g.rod.visitor = new Visitor { fish=FISH_BY_ID[id], sizeK=0.5f };
                g.Land();
                int u = g.rod.showUid.Value; g.GrabFish(u); return u;
            }

            var u0 = CatchOne("bellcarp"); g.PutFish(u0, "scale");
            Assert.Equal(g.envelop, 0f, "卖掉的鱼不推天空（只看房间里养的鱼）");
            var u1 = CatchOne("bellcarp"); g.PutFish(u1, "room", new Vector3(0.8f,1.5f,-1.2f));
            float e1 = g.envelop;
            Assert.Ok(e1 > 0.1f && e1 < 0.2f, $"第一条放进房间：{e1}");

            foreach (var id in new[]{"candy","willow","copper","fantail"})
            { var u = CatchOne(id); g.PutFish(u, "room", new Vector3(0.8f,1.5f,-1.2f)); }
            float e2 = g.envelop;
            Assert.Ok(e2 > e1 + 0.3f, $"每多一条鱼天空都长一点：{e1} → {e2}");

            var u3 = CatchOne("moonwhale"); g.PutFish(u3, "room");
            Assert.Ok(g.envelop > e2 + 0.09f, $"传说推得多一点，当前 {g.envelop}");

            float before = g.envelop;
            var ru = g.room[0]; g.GrabFish(ru); g.PutFish(ru, "scale");
            Assert.Equal(g.envelop, before, "卖掉养的鱼不应倒退");

            foreach (var id in new[]{"thundereel","lantern","starcod","bellcarp","candy","willow","copper"})
            { var u = CatchOne(id); g.PutFish(u, "room", new Vector3(0.8f,1.5f,-1.2f)); }
            Assert.Ok(g.envelop >= 0.999f, $"养满（8 普通 + 3 传说）应全包：{g.envelop}");
        }

        // ══ 测试 05 ══
        static void Test05_FightFrozen()
        {
            var F = new Fight(FISH_BY_ID["copper"], 0.5f, 1.0f, new Rng(2));
            for (int i = 0; i < 120; i++) F.Update(DT, true, 0.003f);
            var snap = $"{F.tension},{F.remain},{F.state},{F.stateT}";
            for (int i = 0; i < 600; i++) F.Update(DT, true, 0.01f, frozen: true);
            Assert.Equal($"{F.tension},{F.remain},{F.state},{F.stateT}", snap, "冻结后状态变了");
        }

        // ══ 测试 06 ══
        static void Test06_CastDepth()
        {
            var r = new Rig(); r.StartPlay();
            r.Cast(0, -0.2f);
            Assert.Equal(r.g.rod.state, "sinking");
            Assert.Equal(r.g.rod.bait, "dough");
            float shallow = r.g.rod.target;
            Assert.Ok(shallow < 10f, $"近处应是浅水：{shallow:F1}");
            r.g.Roll = () => {};
            r.Run(4f);
            Assert.Equal(r.g.rod.state, "stopped");
            Assert.Ok(Mathf.Abs(r.g.rod.depth - shallow) < 1e-5f, "停止深度不匹配");

            // 线只有 10 m：投到深渊圈也只沉 10 m
            r.Cast(0, -0.55f);
            Assert.Ok(r.L.DepthAt(r.g.rod.at.Value.x, r.g.rod.at.Value.z) > 60f, "落点应在深渊圈");
            r.Run(5f);
            Assert.Ok(Mathf.Abs(r.g.rod.depth - 10f) < 1e-5f, $"深度应为 10，实际 {r.g.rod.depth}");
            Assert.Equal(r.g.rod.limited, true);

            // 升到最长线：同样位置沉得更深
            r.g.invLen = 3; r.Cast(0, -0.55f); r.Run(12f);
            Assert.Ok(r.g.rod.depth > 60f, $"升线后深度 {r.g.rod.depth:F1}");
        }

        // ══ 测试 07 ══
        static void Test07_BaitReturn()
        {
            var r = new Rig(); r.StartPlay();
            int n = r.g.baitInv.TryGetValue("shrimp", out int sv) ? sv : 0;

            // 在饵盒附近松手 = 放回去
            r.MoveTo(r.L.BaitSlot(1)); r.Pinch(true);
            Assert.Equal(r.g.baitInv.TryGetValue("shrimp",out int sv2)?sv2:0, n - 1, "拿起后数量应减1");
            r.MoveTo(r.L.BaitSlot(1) + new Vector3(0f, 0.05f, 0f)); r.Pinch(false);
            Assert.Equal(r.g.rod.state, "empty");
            Assert.Equal(r.g.baitInv.TryGetValue("shrimp",out int sv3)?sv3:0, n, "放回后数量应恢复");

            // 往偏远处松手 = 饵回饵盒
            r.MoveTo(r.L.BaitSlot(1)); r.Pinch(true);
            r.MoveTo(new Vector3(0.6f, 1.2f, 0.25f)); r.Pinch(false);
            Assert.Equal(r.g.rod.state, "empty");
            Assert.Equal(r.g.baitInv.TryGetValue("shrimp",out int sv4)?sv4:0, n, "偏远松手饵应回来");
        }

        // ══ 测试 08 ══
        static void Test08_HookAndReel()
        {
            var r = new Rig(11); r.StartPlay();
            r.g.Roll = () => {};
            int n = r.g.baitInv.TryGetValue("shrimp", out int sv) ? sv : 0;

            // 拉 6 cm 不收（防误触）
            r.Cast(1, -0.3f); r.Run(3f);
            Assert.Equal(r.g.rod.state, "stopped");
            r.Pull(0.06f);
            Assert.Equal(r.g.rod.state, "stopped", "拉 6 cm 不算收回");
            r.Pull(0.16f);
            Assert.Equal(r.g.rod.state, "reeling");
            r.Run(2.5f);
            Assert.Equal(r.g.rod.state, "empty");
            Assert.Equal(r.g.baitInv.TryGetValue("shrimp",out int sv2)?sv2:0, n, "收回的饵回饵盒");

            // 咬钩后拉 8 cm = 提钩 → fight
            r.Cast(0, -0.3f); r.Run(3f);
            r.g.rod.visitor = new Visitor { fish=FISH_BY_ID["bellcarp"], sizeK=0.5f, phase="approach", t=0.1f };
            r.Run(0.3f);
            Assert.Equal(r.g.rod.state, "bite");
            r.Pull(0.08f, 0.15f);
            Assert.Equal(r.g.rod.state, "fight");
        }

        // ══ 测试 09 ══
        static void Test09_GracePeriod()
        {
            var r = new Rig(6); r.StartPlay();
            r.g.Roll = () => {};
            r.Cast(0, -0.3f); r.Run(3f);
            r.g.rod.visitor = new Visitor { fish=FISH_BY_ID["copper"], sizeK=0.5f, phase="approach", t=0.05f };
            r.Run(0.2f);
            var front = r.Front();
            r.MoveTo(front); r.Pinch(true);
            // Unity 坐标：往身体方向（-z）拉 → front.z - 0.08
            r.MoveTo(new Vector3(front.x, front.y + 0.03f, front.z - 0.08f), 0.15f);
            Assert.Equal(r.g.rod.state, "fight");

            // 短暂断开（< 0.3 s）不算松手
            r.SetPinch(false); r.Run(0.25f); r.SetPinch(true); r.Run(0.1f);
            Assert.Equal(r.Right.state, "line", "短暂断开不算松手");

            // 断开 1 秒算松手
            r.SetPinch(false); r.Run(1f);
            Assert.Equal(r.Right.state, "free", "断开 1 秒应松手");
            Assert.Equal(r.g.rod.state, "fight", "松手后鱼不马上丢");
        }

        // ══ 测试 10 ══
        static void Test10_MissedBite()
        {
            var r = new Rig(4); r.StartPlay();
            r.Cast(0, -0.3f); r.Run(3f);
            r.g.Roll = () => {};
            r.g.rod.visitor = new Visitor { fish=FISH_BY_ID["bellcarp"], sizeK=0.5f, phase="approach", t=0.05f };
            r.Run(0.2f);
            Assert.Equal(r.g.rod.state, "bite");
            r.Run(1.6f);
            Assert.Equal(r.g.rod.state, "stopped");
            Assert.Equal(r.g.total.missed, 1);
        }

        // ══ 测试 11 ══
        static void Test11_LostFreeze()
        {
            var r = new Rig(8); r.StartPlay();
            r.Cast(0, -0.3f); r.Run(3f);
            r.g.Roll = () => {};
            r.g.rod.visitor = new Visitor { fish=FISH_BY_ID["copper"], sizeK=0.5f, phase="approach", t=0.05f };
            r.Run(0.2f); r.Pull(0.08f, 0.15f);
            Assert.Equal(r.g.rod.state, "fight");

            r.MoveTo(r.Front()); r.Pinch(true);
            var F = r.g.rod.fight;
            r.SetPresent(false); r.Run(0.3f);
            var snap = $"{F.tension},{F.remain},{F.state}";
            r.Run(5f);
            Assert.Equal($"{F.tension},{F.remain},{F.state}", snap, "跟丢后应冻结");
            Assert.Equal(r.g.rod.state, "fight", "跟丢不丢鱼");
        }

        // ══ 测试 12 ══
        static void Test12_ShowFish()
        {
            var r = new Rig(9); r.StartPlay();
            var L = r.L; var g = r.g;

            void Fake()
            {
                g.rod.bait = "dough"; g.rod.state = "fight";
                g.rod.visitor = new Visitor { fish=FISH_BY_ID["copper"], sizeK=0.4f };
                g.Land(); r.Run(1.5f);
                Assert.Equal(g.rod.state, "show");
            }

            // 放进鱼篓
            Fake();
            r.MoveTo(L.show + new Vector3(-0.1f, 0f, 0f)); r.Pinch(true);
            Assert.Equal(g.rod.state, "empty");
            r.MoveTo(L.basket.c + new Vector3(0f, 0.08f, 0f)); r.Pinch(false);
            Assert.Equal(g.basket.Count, 1);

            // 放上秤
            Fake();
            float c0 = g.coins;
            r.MoveTo(L.show + new Vector3(-0.1f, 0f, 0f)); r.Pinch(true);
            r.MoveTo(L.scalePan + new Vector3(0f, 0.05f, 0f)); r.Pinch(false);
            Assert.Ok(g.coins > c0, $"卖到钱，c0={c0} → {g.coins}");

            // 空中放生 → 进 room
            Fake();
            r.MoveTo(L.show + new Vector3(-0.1f, 0f, 0f)); r.Pinch(true);
            r.MoveTo(new Vector3(0.7f, 1.5f, -1.3f)); r.Pinch(false);
            Assert.Equal(g.room.Count, 1);

            // 超时自动进鱼篓
            Fake();
            r.Run(8.3f);
            Assert.Equal(g.basket.Count, 2, "超时自动入鱼篓");
        }

        // ══ 测试 13 ══
        static void Test13_Orders()
        {
            var r = new Rig(12); r.StartPlay();
            var g = r.g; var L = r.L;
            g.orders = new List<Order>{ new Order { id=1, kind="minLen", cm=50, reward=30, item="shrimp", done=false } };

            void Put(string id, float k)
            {
                g.rod.bait = "dough"; g.rod.state = "fight";
                g.rod.visitor = new Visitor { fish=FISH_BY_ID[id], sizeK=k };
                g.Land(); r.Run(1.5f);
                r.MoveTo(L.show + new Vector3(-0.05f, 0f, 0f)); r.Pinch(true);
                r.MoveTo(L.orderBox + new Vector3(0f, 0.06f, 0f)); r.Pinch(false);
            }

            Put("bellcarp", 0.2f);
            Assert.Equal(g.orders[0].done, false, "小鱼不符合条件");
            Assert.Equal(g.basket.Count, 1, "退进鱼篓");

            float c0 = g.coins;
            Put("copper", 0.9f);
            Assert.Equal(g.orders[0].done, true, "大铜鱼符合条件");
            Assert.Ok(g.coins >= c0 + 30f, $"奖励 {g.coins - c0}");
        }

        // ══ 测试 14 ══
        static void Test14_Shop()
        {
            var r = new Rig(2); r.StartPlay();
            var g = r.g; var L = r.L;
            g.coins = 100f;

            // 买线 (slot 0)
            r.MoveTo(L.ShelfSlot(0)); r.Pinch(true);
            r.MoveTo(new Vector3(-0.55f, L.counter.h + 0.1f, -0.2f)); r.Pinch(false);
            Assert.Equal(g.invLen, 1, "买线后 invLen 应为 1");
            Assert.Equal(g.coins, 60f, $"买后剩 {g.coins}");

            // 退货：捏起柜台物品，放回货架
            Vector3 counterSpot = new Vector3((L.counter.minX + L.counter.maxX) / 2f + 0.04f, L.counter.h + 0.04f, -0.2f);
            r.MoveTo(counterSpot); r.Pinch(true);
            r.MoveTo(L.ShelfSlot(0)); r.Pinch(false);
            Assert.Equal(g.invLen, 0, "退货后 invLen 应为 0");
            Assert.Equal(g.coins, 100f, $"退货后应还钱 {g.coins}");

            // 从货架拿下来带到身边（不放柜台）也是买
            r.MoveTo(L.ShelfSlot(0)); r.Pinch(true);
            r.MoveTo(new Vector3(-0.1f, 1.3f, 0.05f)); r.Pinch(false);
            Assert.Equal(g.invLen, 1, "拿下来带走也应算买");
            r.MoveTo(counterSpot); r.Pinch(true); r.MoveTo(L.ShelfSlot(0)); r.Pinch(false);   // 再退掉
            Assert.Equal(g.invLen, 0, "退货");

            // 钱不够买不了
            g.coins = 10f;
            r.MoveTo(L.ShelfSlot(0)); r.Pinch(true);
            r.MoveTo(new Vector3(-0.55f, L.counter.h + 0.1f, -0.2f)); r.Pinch(false);
            Assert.Equal(g.invLen, 0, "钱不够买不了");
        }

        // ══ 测试 15 ══
        static void Test15_Room()
        {
            var g = new Game(5); g.phase = "play";
            var ids = new[]{"bellcarp","candy","kiteray","amber","glowmack","starcod","galaxy","coralcrown","moonwhale"};
            foreach (var id in ids)
            {
                g.rod.visitor = new Visitor { fish=FISH_BY_ID[id], sizeK=0.8f };
                g.rod.state = "fight"; g.rod.bait = "dough"; g.Land();
                int uid = g.rod.showUid.Value; g.GrabFish(uid);
                g.PutFish(uid, "room", new Vector3(0.8f, 1.6f, -1.2f));
            }
            Assert.Equal(g.room.Count, 9);

            // 第 10 条普通鱼放不进去 → 退到鱼篓
            g.rod.visitor = new Visitor { fish=FISH_BY_ID["willow"], sizeK=0.5f };
            g.rod.state = "fight"; g.rod.bait = "dough"; g.Land();
            int u9 = g.rod.showUid.Value; g.GrabFish(u9);
            var r9 = g.PutFish(u9, "room", new Vector3(0.8f, 1.6f, -1.2f));
            Assert.Equal(r9.where, "basket", "房间满了，新普通鱼进鱼篓");

            var S = g.L.swim;
            for (int i = 0; i < 180 * 60; i++)
            {
                g.Tick(DT, null);
                if (i < 120) continue; // 刚放进去的前 2 秒允许往外游
                var list = g.room.Select(u => g.fishes[u]).ToList();
                foreach (var fi in list)
                {
                    var s = fi.swim;
                    Assert.Ok(g.BodyDist(s.pos) >= g.HeadClear(s) - 1e-3f || g.IsOverHead(s), $"{fi.id} 贴着玩家 {g.BodyDist(s.pos):F2}");   // 11-29：离玩家身体（地面到头顶的竖柱子）够远；传说可以在头顶上空
                    Assert.Ok(s.pos.x >= S.minX - 1e-5f && s.pos.x <= S.maxX + 1e-5f &&
                              s.pos.z >= S.minZ - 1e-5f && s.pos.z <= S.maxZ + 1e-5f, $"{fi.id} 出边界");
                    Assert.Ok(s.pos.y - s.size * 0.2f >= g.L.swim.minY - 0.05f, $"{fi.id} 太靠近地面 {s.pos.y:F2}");   // 11-29：所有鱼不靠近地面
                    if (i > 600)
                    {
                        var ob = g.InsideObstacle(s.pos, 0f);
                        Assert.Ok(!ob.HasValue, $"{fi.id} 钻进 {(ob.HasValue ? ob.Value.name : "")}");
                    }
                }
                // 检查两两不重叠（只在最后帧检）
                if (i == 180 * 60 - 1)
                {
                    var lst2 = g.room.Select(u => g.fishes[u]).ToList();
                    for (int a = 0; a < lst2.Count; a++)
                        for (int b = a + 1; b < lst2.Count; b++)
                        {
                            var sa = lst2[a].swim; var sb = lst2[b].swim;
                            float gap = Vector3.Distance(sa.pos, sb.pos) - (sa.size + sb.size) * 0.25f;
                            Assert.Ok(gap > 0f, $"鱼和鱼重叠：{lst2[a].id}×{lst2[b].id} {gap:F3}");
                        }
                }
            }
        }

        // ══ 测试 16 ══
        static void Test16_DailyOrder()
        {
            var g = new Game(9); g.Begin(); g.phaseT = 8f; g.Tick(0.01f);
            var mt = g.orders[0];
            Assert.Ok(mt.main && mt.kind == "species", $"第一张应为 species，实际 {mt.kind}");
            var f = FISH_BY_ID[mt.fish];
            Assert.Ok(!f.legend && f.d[0] < g.LineLen, $"{f.zh} 超出线长");
            Assert.Ok(mt.how != null && mt.how.layer != null && mt.how.bait != null, "how 应包含层和饵");
            if (mt.how.bait != "dough")
                Assert.Ok(g.baitInv.TryGetValue(mt.how.bait, out int nb) && nb >= BAITS[mt.how.bait].pack, $"应送一包 {mt.how.bait}");

            // 完成委托
            g.rod.bait = "dough"; g.rod.state = "fight";
            g.rod.visitor = new Visitor { fish=f, sizeK=0.5f };
            g.Land();
            int u = g.rod.showUid.Value; g.GrabFish(u); g.PutFish(u, "order");
            Assert.Equal(mt.done, true);

            // 收集到 8 种 + 雷雨天 → 委托变雷鳗
            foreach (var id in new[]{"bellcarp","candy","willow","kiteray","raindrop","dawnstar","copper","fantail"})
                g.dex[id] = new DexEntry { count=1, maxLen=20 };
            g.weather = "thunder"; g.MakeOrders();
            Assert.Equal(g.orders[0].fish, "thundereel", "雷雨 8 种后应委托雷鳗");
        }

        // ══ 测试 17 ══
        static void Test17_SaveLoad()
        {
            var mem = new DictStorage();
            var g = new Game(4, mem); g.Begin(); g.tut = "done"; g.phaseT = 8f; g.Tick(0.01f);   // 不带第一天教学

            void CatchTo(string id, string where)
            {
                g.rod.bait = "dough"; g.rod.state = "fight";
                g.rod.visitor = new Visitor { fish=FISH_BY_ID[id], sizeK=0.5f };
                g.Land(); int u = g.rod.showUid.Value; g.GrabFish(u);
                g.PutFish(u, where, new Vector3(0.8f, 1.5f, -1.2f));
                g.rod.state = "empty";
            }

            CatchTo("bellcarp", "basket"); CatchTo("glowmack", "room"); CatchTo("moonwhale", "room");

            for (int d = 0; d < 8; d++)
            {
                g.dayT = 239.99f; g.Tick(0.02f); for (int w = 0; w < 140 && g.phase == "play"; w++) g.Tick(0.02f);   // 天亮先“时钟走一圈”2.4 秒再结算
                Assert.Equal(g.phase, "dayEnd", $"第 {d} 次应为 dayEnd");
                g.NextDay();
            }
            Assert.Equal(g.day, 9); Assert.Equal(g.phase, "play");
            g.dayT = 239.99f; g.Tick(0.02f); for (int w = 0; w < 140 && g.phase == "play"; w++) g.Tick(0.02f);
            float env = g.envelop;

            var g2 = new Game(5, mem);
            Assert.Ok(g2.HasSave(), "应有存档");
            g2.Begin(true);
            Assert.Equal(g2.day, 10, $"读档后 day 应为 10，实际 {g2.day}");
            Assert.Equal(g2.basket.Count, 1, "读档后鱼篓应有 1 条");
            Assert.Equal(g2.room.Count, 2, "读档后房间应有 2 条");
            Assert.Ok(g2.legends.Contains("moonwhale"), "读档后应有月鲸");
            Assert.Equal(g2.envelop, env, $"读档后天空进度应一致 {env}");
        }

        // ══ 测试 23 ══
        static void Test23_TutorialBot()
        {
            foreach (var lv in new[] { "skilled", "novice" })
            {
                var g = new Game(41); var it = new Interaction(g); var bot = new Bot(g, lv, 5);
                var seen = new List<string>(); int n = 0;
                while (g.tut != "done" || g.phase != "play")
                {
                    if (n++ > 60 * 300) break;
                    bot.Step(DT); it.Update(bot.Frame(), DT);
                    if (g.phase == "play" && (seen.Count == 0 || seen[seen.Count - 1] != g.tut)) seen.Add(g.tut);
                }
                var first = seen.Distinct().ToList();
                Debug.Log($"玩中学（{lv}）：{n / 60f:F0} 秒，步骤 {string.Join("→", seen)}");
                Assert.Equal(g.tut, "done", $"{lv} 5 分钟内没学完，停在 {g.tut}");
                Assert.Ok(string.Join(",", first).StartsWith("bait,cast,wait,hookset,fight,choose,") && first.Contains("shop") && first.Contains("again") && first.Contains("deliver") && first[first.Count - 1] == "done", $"{lv} 步骤顺序不对：{string.Join(",", first)}");
                Assert.Ok(g.total.orders >= 1 && g.lastBuy != null || g.total.orders >= 1, $"{lv} 教学里应交过一张订单");
                Assert.Ok(g.total.broke == 0, $"{lv} 教学中断线 {g.total.broke} 次");
                Assert.Ok(g.dayT < 0.05f, $"{lv} 教学期间天在走：{g.dayT:F2}");
                Assert.Ok(g.hints.Contains("tut"), $"{lv} 教完应记 tut");
            }
        }

        // ══ 测试 24 ══
        static void Test24_TutorialRetry()
        {
            var r = new Rig(); r.StartPlay(true);
            Assert.Equal(r.g.tut, "bait", "新游戏应从捏饵教起");
            r.MoveTo(r.L.BaitSlot(1)); r.Pinch(true);
            Assert.Equal(r.g.tut, "cast", "捏起饵后应教抛饵");
            r.MoveTo(new Vector3(0.6f, 1.2f, 0.25f)); r.Pinch(false);
            Assert.Equal(r.g.tut, "bait", "饵没抛进池子应退回捏饵");
            Assert.Ok(r.it.tutorial.again, "退回时应换成“再来一次”的口气");
            r.Cast(0, -0.2f);
            Assert.Equal(r.g.tut, "wait", $"抛进池子后应教等待，实际 {r.g.tut}（鱼竿 {r.g.rod.state}）");
            Assert.Ok(!r.it.tutorial.again, "做对了口气应恢复正常");
            // 等它咬钩、提钩、收上来；捏着鱼的时候还不算教完，放进鱼篓才算
            int n = 0; while (r.g.rod.state != "bite" && n++ < 60 * 20) r.Run(1f / 60f);
            Assert.Equal(r.g.rod.state, "bite", "教学的第一条鱼应很快咬钩");
            r.MoveTo(r.Front()); r.Pinch(true); r.MoveTo(r.Front() + new Vector3(0, 0.05f, -0.25f), 0.3f);
            n = 0; while (r.g.rod.state == "fight" && n++ < 600) { r.MoveTo(r.Front() + new Vector3(0, 0, 0.1f), 0.2f); r.MoveTo(r.Front() + new Vector3(0, 0.05f, -0.2f), 0.4f); }
            r.Pinch(false); n = 0; while (r.g.rod.state != "show" && n++ < 60 * 10) r.Run(1f / 60f);
            Assert.Equal(r.g.tut, "choose", $"鱼出水后应教放鱼，实际 {r.g.tut}（鱼竿 {r.g.rod.state}）");
            r.MoveTo(r.L.show); r.Pinch(true);
            Assert.Equal(r.g.tut, "choose", "捏在手里还不算教完");
            r.MoveTo(r.L.basket.c + Vector3.up * (r.L.basket.h + 0.05f)); r.Pinch(false);
            Assert.Equal(r.g.tut, "sell", "放进鱼篓后应教卖鱼");
            Assert.Ok(r.g.basket.Count == 1, $"鱼应在鱼篓里：鱼篓 {r.g.basket.Count} 房间 {r.g.room.Count} 卖了 {r.g.total.coins} 委托 {r.g.total.orders} 钓到 {r.g.total.caught}");
            // 卖鱼：从鱼篓拿出来放到秤上
            r.MoveTo(r.L.BasketFishPos(0, 1) + Vector3.up * 0.02f); r.Pinch(true); r.MoveTo(r.L.scalePan + new Vector3(0.02f, 0.06f, 0)); r.Pinch(false);
            Assert.Equal(r.g.tut, "shop", $"卖掉后应教买东西（铜钱 {r.g.coins}）");
            // 买东西：从货架拿下来带走
            int slot = System.Array.FindIndex(SHOP, s => s.id == "shrimp");
            r.MoveTo(r.L.ShelfSlot(slot)); r.Pinch(true); r.MoveTo(new Vector3(-0.2f, 1.25f, 0.05f)); r.Pinch(false);
            Assert.Equal(r.g.tut, "again", "买完应教交订单（再钓一条）");
        }

        // ══ 测试 25 ══
        static void Test25_MRAlign()
        {
            var rnd = new System.Random(5);
            for (int k = 0; k < 200; k++)
            {
                var lp = new Vector3((float)rnd.NextDouble() * 4 - 2, 1.2f + (float)rnd.NextDouble() * 0.6f, (float)rnd.NextDouble() * 4 - 2);
                float pitch = k % 10 == 0 ? 89.5f : (float)rnd.NextDouble() * 120 - 60;   // 每十次有一次几乎正低头
                var lq = Quaternion.Euler(pitch, (float)rnd.NextDouble() * 360, (float)rnd.NextDouble() * 20 - 10);
                foreach (bool floor in new[] { true, false })
                {
                    MRRig.Align(lp, lq, floor, 1.6f, out var op, out var oq);
                    var head = op + oq * lp; var fwd = oq * lq * (Mathf.Abs(pitch) > 89f ? Vector3.up : Vector3.forward); fwd.y = 0;
                    Assert.Ok(new Vector2(head.x, head.z).magnitude < 1e-3f, $"头没到原点：{head}（第 {k} 组）");
                    Assert.Ok(Vector3.Angle(fwd, Vector3.forward) < 0.5f, $"没朝前：{fwd}（第 {k} 组）");
                    Assert.Ok(Mathf.Abs(head.y - (floor ? lp.y : 1.6f)) < 1e-3f, $"高度不对：{head.y}（第 {k} 组 地面原点={floor}）");
                }
            }
        }

        // ══ 测试 26 ══
        static void Test26_BasketTake()
        {
            var r = new Rig(); r.StartPlay(); var g = r.g;
            int Catch(string id)
            {
                g.rod.bait = "dough"; g.rod.state = "fight"; g.rod.visitor = new Visitor { fish = FISH_BY_ID[id], sizeK = 0.5f };
                g.Land(); int u = g.rod.showUid.Value; g.GrabFish(u); g.PutFish(u, "basket", r.L.basket.c); g.rod.state = "empty"; return u;
            }
            var ids = new[] { "bellcarp", "candy", "copper", "willow", "raindrop" }; var uids = ids.Select(Catch).ToList();
            Assert.Equal(g.basket.Count, 5, "应有 5 条在鱼篓");
            // 在篓口上方捏 → 拿到一条；拿走后在空中松手 → 放进房间
            var top = r.L.basket.c + Vector3.up * 0.06f; r.MoveTo(top); r.Pinch(true);
            Assert.Ok(r.it.hands.Any(h => h.state == "fish"), $"篓口上方捏没拿到鱼（手 {top}）");
            r.MoveTo(new Vector3(0.1f, 1.45f, -0.55f), 0.4f); r.Pinch(false);
            Assert.Equal(g.basket.Count, 4, "拿出来一条后鱼篓应剩 4 条");
            Assert.Ok(g.room.Count == 1, "在空中松手应放进房间");
            // 鱼多时：捏离手最近的那条（每条鱼在篓里有自己的位置）
            for (int k = 0; k < g.basket.Count; k++)
            {
                int u = g.basket[k]; var at = r.L.BasketFishPos(k, g.basket.Count);
                var pt = r.it.PickTarget(at + Vector3.up * 0.03f);
                Assert.Ok(pt != null && pt.kind == "basketFish" && pt.uid == u, $"第 {k} 条（{g.fishes[u].id}）在 {at} 捏不到它，拿到的是 {(pt == null ? "空" : pt.kind + " " + pt.uid)}");
            }
        }

        // ══ 测试 27 ══
        static void Test27_DawnWait()
        {
            var r = new Rig(); r.StartPlay(); var g = r.g;
            g.rod.bait = "dough"; g.rod.state = "stopped"; g.dayT = 239.99f; r.Run(0.1f);   // 线在水里时到点（搏鱼时天本来就不走）
            Assert.Ok(g.phase == "play" && g.dawnWait, $"线还在水里时到点应先等着，实际 phase={g.phase} dawnWait={g.dawnWait}");
            g.rod.state = "fight"; g.rod.visitor = new Visitor { fish = FISH_BY_ID["bellcarp"], sizeK = 0.5f }; g.rod.fight = new Fight(FISH_BY_ID["bellcarp"], 0.5f, g.LineStr, new Rng(3)); r.Run(3f);
            Assert.Ok(g.phase == "play" && g.dawnWait, $"搏鱼时到点应先等着，实际 phase={g.phase} dawnWait={g.dawnWait}");
            Assert.Ok(!g.CanAttach, "等天亮时不能再挂饵抛竿");
            g.rod.state = "empty"; g.rod.bait = null; g.rod.visitor = null; g.rod.fight = null; r.Run(1.0f);
            Assert.Equal(g.phase, "play", "收完竿后先有约 2.4 秒的过程，不能马上结算");
            r.Run(2.0f);
            Assert.Equal(g.phase, "dayEnd", "过程走完应进结算");
            // 线在水里没鱼咬：天亮后自己收回来，再进结算
            var r2 = new Rig(); r2.StartPlay(); var g2 = r2.g; g2.Roll = () => {};
            g2.rod.bait = "dough"; g2.rod.state = "stopped"; g2.rod.depth = 3; g2.dayT = 239.99f; r2.Run(8f);
            Assert.Equal(g2.phase, "dayEnd", $"没鱼咬时应自己收竿后结算，实际 {g2.phase}（鱼竿 {g2.rod.state}）");
        }

        // ══ 测试 28 ══
        static void Test28_Teru()
        {
            var r = new Rig(); r.StartPlay(); var g = r.g;
            var f0 = g.Forecast(); r.Tap(r.L.TeruBody); var f1 = g.Forecast();
            Assert.Ok(f1 != f0, $"捏晴天娃娃应换明天的天气：{f0} → {f1}");
            for (int i = 0; i < 6 && g.Forecast() != "rain"; i++) r.Tap(r.L.TeruBody);
            Assert.Equal(g.Forecast(), "rain", "多捏几下应能换到雨");
            g.dayT = 239.99f; r.Run(4f); Assert.Equal(g.phase, "dayEnd", "应到天亮");
            Assert.Equal(g.nextWeather, "rain", "天亮时明日天气应保持求的雨");
            g.NextDay(); Assert.Equal(g.weather, "rain", "第二天应真的下雨");
        }

        // ══ 测试 29 ══
        static void Test29_CatMenu()
        {
            var mem = new DictStorage(); var g = new Game(7, mem); var it = new Interaction(g); var L = g.L;
            g.Begin(); g.tut = "done"; g.phaseT = 8f; g.Tick(0.01f); g.coins = 77;
            void Tap(Vector3 p) { var f = new HandFrame { hasHead = true, headPos = new Vector3(0, L.headY, 0), right = new HandIn { present = true, pinch = false, pos = p } }; it.Update(f, 1f / 60); f.right.pinch = true; it.Update(f, 1f / 60); f.right.pinch = false; it.Update(f, 1f / 60); }
            Tap(L.CatTouch); Assert.Ok(it.menuCat, "捏猫应打开菜单");
            Tap(L.CatMenu(0)); Assert.Ok(!it.menuCat, "捏“继续钓”应收起菜单");
            Tap(L.CatTouch); Tap(L.CatMenu(1));
            Assert.Equal(g.phase, "title", "捏“回到封面”应回到封面");
            g.Begin(true); Assert.Equal(g.coins, 77f, $"回封面再继续应读回存档（铜钱 {g.coins}）");
        }

        // ══ 测试 30 ══
        static void Test30_ClockIntro()
        {
            var r = new Rig(); r.StartPlay(true); var g = r.g;
            Assert.Ok(!g.SkipTime(), "教学中钟拨不动");
            g.tut = "done"; g.dayT = 10f;
            r.Tap(r.L.BoardClock); Assert.Equal(g.TimeName, "noon", $"捏钟应拨到午，实际 {g.TimeName}（{g.Clock:F2}）");
            r.Tap(r.L.BoardClock); r.Tap(r.L.BoardClock); Assert.Equal(g.TimeName, "night", "再拨两下应到夜");
            r.Tap(r.L.BoardClock); r.Run(4f); Assert.Equal(g.phase, "dayEnd", "夜里再拨应到天亮");
            // 教完以后逐个介绍：钟已经用过就不再介绍它
            g.NextDay(); r.Run(0.5f);
            Assert.Ok(r.it.tutorial.Intro != null && r.it.tutorial.Intro != "clock", $"应在介绍别的功能（用过的钟不再介绍），实际 {r.it.tutorial.Intro}");
            var cur = r.it.tutorial.Intro; g.Used(cur); r.Run(0.5f);
            Assert.Ok(r.it.tutorial.Intro != cur, "用过一次就换下一个");
        }

        static void Test31_GazeGrab()
        {
            var r = new Rig(); r.StartPlay(true); var g = r.g; g.tut = "done"; g.coins = 999;
            int slot = 0; while (slot < SHOP.Length && !g.ShopPrice(SHOP[slot].id).HasValue) slot++;
            var at = r.L.ShelfSlot(slot); var toMe = (new Vector3(0, at.y, 0) - at).normalized;
            // 手停在离货品 0.3 m（够不着、超过 grabItem），眼睛看着它 → 捏 = 抓到
            r.gazeAt = at; r.MoveTo(at + toMe * 0.3f); r.Run(0.3f);
            Assert.Ok(r.it.gaze != null && r.it.gaze.kind == "item", $"视线应落在货品上，实际 {r.it.gaze?.kind}");
            r.Pinch(true); Assert.Equal(r.it.right.state, "item", "看着货品、手在 0.3 m 内捏，应该抓到");
            Assert.Ok(r.it.right.grabFrom.HasValue, "远处抓的要记下起点（手里的东西从那里飞过来）");
            r.MoveTo(at); r.Pinch(false); r.Run(0.3f);   // 放回货架 = 不买
            // 手 0.6 m 外：不抓
            r.MoveTo(at + toMe * 0.6f); r.Run(0.3f); r.Pinch(true);
            Assert.Equal(r.it.right.state, "free", "手离太远（0.6 m）不该抓");
            r.Pinch(false); r.gazeAt = null; r.Run(0.2f);
            // 钟：看着、手 0.35 m 内捏 → 拨钟
            float t0 = g.dayT; r.gazeAt = r.L.BoardClock; r.MoveTo(r.L.BoardClock + Vector3.down * 0.35f); r.Run(0.3f); r.Pinch(true); r.Run(0.1f); r.Pinch(false); r.Run(0.3f);
            Assert.Ok(g.dayT > t0 + 1f, $"看着钟捏应拨到下一个时段（{t0:F1} → {g.dayT:F1}）");
        }

        static void Test32_TutDeliverBasket()
        {
            var r = new Rig(); r.StartPlay(true); var g = r.g;
            var o = g.orders.First(x => !x.done); var f = FISH.First(x => !x.legend && g.OrderMatches(o, new FishInstance { id = x.id, sizeK = 0.9f, stars = 3 }));
            g.rod.bait = "dough"; g.rod.state = "fight"; g.rod.visitor = new Visitor { fish = f, sizeK = 0.9f }; g.Land(); int u = g.rod.showUid.Value;
            g.tut = "deliver"; r.Run(0.1f);   // 鱼钓上来、正在展示时进入交差这一步（和真实流程一样）
            Assert.Equal(g.tut, "deliver", "鱼在展示中应停在交差这一步");
            g.GrabFish(u); g.PutFish(u, "basket"); g.rod.state = "empty"; r.Run(0.3f);
            Assert.Equal(g.tut, "deliver", "委托的鱼在鱼篓里：应留在交差这一步（提示从鱼篓拿出来）");
            Assert.Ok(r.it.tutorial.Text != null && r.it.tutorial.Text.Contains("鱼篓"), $"交差这一步应提示从鱼篓拿出来，实际 {r.it.tutorial.Text}");
            g.GrabFish(u); g.PutFish(u, "scale"); r.Run(0.3f);
            Assert.Equal(g.tut, "again", "卖掉了才让再钓一条");
        }

        static void Test33_OrderBoxDrop()
        {
            var r = new Rig(); var L = r.L; var it = r.it;
            Assert.Equal(it.DropTarget(L.orderBox + new Vector3(0.15f, 0.3f, 0)), "order", "箱口上方 30 cm、偏 15 cm 应进订单箱");
            Assert.Equal(it.DropTarget(L.orderBox + new Vector3(0, 0.45f, 0.1f)), "order", "箱口上方 45 cm 应进订单箱");
            Assert.Equal(it.DropTarget(L.scalePan + new Vector3(0.1f, 0.25f, 0)), "scale", "秤盘上方 25 cm 应上秤");
            Assert.Ok(it.DropTarget(L.orderBox + new Vector3(0.5f, 0.3f, 0)) != "order", "离箱子 0.5 m 不该进箱");
            // 看着箱子、手在 35 cm 外（在箱子和人之间）松手
            r.StartPlay(true); r.gazeAt = L.orderBox + Vector3.up * 0.05f; r.Run(0.1f);
            var toMe = (new Vector3(0, L.orderBox.y, 0) - L.orderBox).normalized;
            Assert.Equal(it.DropTarget(L.orderBox + toMe * 0.35f + Vector3.up * 0.1f), "order", "看着箱子、手 35 cm 内松手应进箱");
        }

        static void Test34_TitleFestival()
        {
            Assert.Equal(Game.TitleIdx(0), 0); Assert.Equal(Game.TitleIdx(4), 0); Assert.Equal(Game.TitleIdx(5), 1); Assert.Equal(Game.TitleIdx(16), 2); Assert.Equal(Game.TitleIdx(17), 3); Assert.Equal(Game.TitleIdx(23), 4);
            var st = new DictStorage(); var g = new Game(5, st); g.Begin(); g.StartDay(); g.tut = "done";
            for (int i = 0; i < 6; i++) g.dex[FISH[i].id] = new DexEntry { count = 1 };
            g.EndDay(); var de = g.DrainEvents().First(e => e.type == "dayEnd");
            Assert.Equal((string)de.data["title"], "池边常客", "6 种 = 池边常客"); Assert.Ok((bool)de.data["titleUp"], "第一次升级要标出来");
            g.NextDay(); g.EndDay(); de = g.DrainEvents().First(e => e.type == "dayEnd"); Assert.Ok(!(bool)de.data["titleUp"], "没再升级就不标");
            g.NextDay(); g.tut = "done";
            foreach (var f in FISH) g.dex[f.id] = new DexEntry { count = 1 };
            Assert.Ok(g.AllDex && g.FestivalPending, "23 种全齐 → 等着演满堂祭");
            g.BeginFestival(); Assert.Ok(g.festival && !g.ClockRunning && !g.CanAttach, "满堂祭期间天不走、不能抛竿");
            Assert.Equal(g.envelop, 1f, "满堂祭时天空全开");
            g.EndFestival(); Assert.Ok(!g.festival && g.festivalDone && !g.FestivalPending, "演完不再演");
            Assert.Ok(g.CanAttach, "之后照样能钓");
            var g2 = new Game(5, st); Assert.Ok(g2.Load() && g2.festivalDone && g2.envelop >= 0.999f, "读档后满堂祭已演过、天空保持全开");
        }

        static void Test35_LocKeys()
        {
            var src = System.IO.File.ReadAllText("Assets/_AbyssAngler/Scripts/Runtime/Logic/Loc.cs");
            var keys = System.Text.RegularExpressions.Regex.Matches(src, "\\{\"((?:[^\"\\\\]|\\\\.)*)\",\\s*\"").Select(m => m.Groups[1].Value).ToList();
            var dup = keys.GroupBy(k => k).Where(gp => gp.Count() > 1).Select(gp => gp.Key).ToList();
            Assert.Ok(dup.Count == 0, "翻译表重复键：" + string.Join("、", dup));
            Assert.Ok(Loc.T("鱼满堂") != null, "翻译表能初始化");
        }

        static void Test37_NoStuck()
        {
            foreach (int seed in new[] { 5, 11, 23 })
            {
                var g = new Game(seed); g.phase = "play";
                foreach (var id in new[] { "moonwhale", "thundereel", "lantern", "bellcarp", "kiteray", "amber", "glasswing" })
                {
                    g.rod.visitor = new Visitor { fish = FISH_BY_ID[id], sizeK = 0.8f };
                    g.rod.state = "fight"; g.rod.bait = "dough"; g.Land();
                    int uid = g.rod.showUid.Value; g.GrabFish(uid);
                    g.PutFish(uid, "room", new Vector3(0.6f, 1.7f, 1.0f));
                }
                var hist = g.room.ToDictionary(u => u, u => new List<Vector3>());
                for (int i = 0; i < 180 * 60; i++)
                {
                    g.Tick(DT, null);
                    if (i % 60 == 0) foreach (var u in g.room) hist[u].Add(g.fishes[u].swim.pos);
                }
                foreach (var kv in hist)
                {
                    var ps = kv.Value; int worst = 0, run = 0;
                    for (int k = 1; k < ps.Count; k++) { if (Vector3.Distance(ps[k], ps[k - 1]) < 0.03f) run++; else run = 0; worst = Math.Max(worst, run); }
                    Assert.Ok(worst < 5, $"seed {seed} {g.fishes[kv.Key].id} 连续 {worst} 秒几乎不动");
                }
            }
        }

        static void Test36_Glyphs()
        {
            // 源码里所有字符串常量（去掉注释）里出现的字 —— 翻译表、鱼名、提示、收尾卷……都在里面
            var dir = System.IO.Path.GetDirectoryName("Assets/_AbyssAngler/Scripts/Runtime/Logic/Loc.cs");
            dir = System.IO.Path.GetDirectoryName(dir);
            var chars = new HashSet<char>();
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.cs", System.IO.SearchOption.AllDirectories))
            {
                var src = System.IO.File.ReadAllText(f);
                src = System.Text.RegularExpressions.Regex.Replace(src, "//[^\n]*", ""); src = System.Text.RegularExpressions.Regex.Replace(src, "/\\*.*?\\*/", "", System.Text.RegularExpressions.RegexOptions.Singleline);
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(src, "\"((?:[^\"\\\\]|\\\\.)*)\"")) foreach (var ch in m.Groups[1].Value) if (ch >= 0x20) chars.Add(ch);
            }
            Assert.Ok(chars.Count > 300, "扫到的字太少：" + chars.Count);
            foreach (var (name, fa) in new[] { ("霞鹜文楷", TextKit.Body), ("毛笔（含后备）", TextKit.Brush) })
            {
                var miss = chars.Where(ch => !fa.HasCharacter(ch, true, true)).ToList();
                Assert.Ok(miss.Count == 0, name + " 缺字：" + new string(miss.Take(40).ToArray()));
            }
        }

        // ══ 测试 18 ══
        static void Test18_BotDay1()
        {
            var g = new Game(21);
            var it = new Interaction(g);
            var bot = new Bot(g, "skilled", 3);
            int n = 0;
            while (g.phase != "dayEnd" && n++ < 60 * 1200)
            { bot.Step(1f/60f); it.Update(bot.Frame(), 1f/60f); }
            Debug.Log($"第 1 天：{n/60} 秒，钓到 {g.total.caught} 条，挣 {g.total.coins}，断线 {g.total.broke}，错过 {g.total.missed}");
            Assert.Equal(g.phase, "dayEnd", $"应该到 dayEnd，实际 {g.phase}");
            Assert.Ok(g.total.caught >= 6, $"只钓到 {g.total.caught} 条");
            Assert.Ok(g.total.coins > 30f, $"只挣 {g.total.coins}");
        }

        // ══ 测试 19 ══
        static void Test19_BotAllFish()
        {
            var durs = new Dictionary<string, float>();
            foreach (var f in FISH)
            {
                var g = new Game(31);
                var it = new Interaction(g);
                var bot = new Bot(g, "skilled", 9);
                g.Begin(); g.StartDay();
                g.invLen = 3; g.invStr = 3; g.invLamp = true;
                foreach (var b in BAITS.Keys) if (b != "dough") g.baitInv[b] = 9;
                var timeNames = new[]{"morning","noon","dusk","night"};
                int tIdx = f.times.Length > 0 ? Array.IndexOf(timeNames, f.times[0]) : 1;
                g.dayT = tIdx * TIME_LEN + 5f;
                g.weather = f.weather.Length > 0 ? f.weather[0] : "sun";
                g.rod.bait = f.baits.Keys.First();
                g.rod.depth = (f.d[0] + Mathf.Min(f.d[1], 120f)) / 2f;
                g.rod.state = "stopped";
                Assert.Ok(g.Candidates().list.Any(c => c.fish.id == f.id), $"{f.zh} 在它的条件下不出现");
                g.Roll = () => {};
                g.rod.visitor = new Visitor { fish=f, sizeK=0.5f, phase="approach", t=0.5f, nibbles=1 };
                bot.shopT = 1e9f;
                bot.cur = (f.baits.Keys.First(), g.rod.depth, 0f, g.TimeName, g.time);
                int n = 0, t0 = -1;
                while (g.rod.state != "show" && n++ < 60 * 400)
                {
                    bot.Step(DT); it.Update(bot.Frame(), DT);
                    if (g.rod.state == "fight" && t0 < 0) t0 = n;
                    if (g.rod.state == "empty" && t0 >= 0) break;
                }
                Assert.Equal(g.rod.state, "show", $"{f.zh} 没钓起来（{g.rod.state}，断线 {g.total.broke}）");
                durs[f.zh] = t0 >= 0 ? (float)Mathf.RoundToInt((n - t0) / 6f) / 10f : 0f;
            }
            Debug.Log("搏鱼时长（秒）" + string.Join(", ", durs.Select(kv => $"{kv.Key}:{kv.Value}")));
        }

        // ══ 测试 20 ══
        static void Test20_LayoutGapDefault() => CheckLayoutGap(LayoutFactory.Make());

        // ══ 测试 21 ══
        static void Test21_LayoutGapSmall()
        {
            // 对应 JS: { bounds: { minX:-1.6, maxX:1.6, minZ:-1.7, maxZ:1.2, h:2.5 } }
            var L = LayoutFactory.Make(bMinX: -1.6f, bMaxX: 1.6f, bMinZ: -1.7f, bMaxZ: 1.2f, bH: 2.5f);
            CheckLayoutGap(L);
        }

        static void CheckLayoutGap(Layout L)
        {
            const float GAP = 0.03f;
            var F = L.footprints; var names = F.Keys.ToList();
            var bad = new List<string>();
            for (int i = 0; i < names.Count; i++)
                for (int j = i + 1; j < names.Count; j++)
                {
                    float g2 = LayoutFactory.FootprintGap(F[names[i]], F[names[j]]);
                    if (g2 < GAP) bad.Add($"{names[i]} × {names[j]}: {g2*100:F1} cm");
                }
            Assert.DeepEqual(bad, new List<string>());

            // 竿梢在水面上方
            var tip = L.holder.tip; var c = L.holeC;
            float horiz = Mathf.Sqrt((tip.x-c.x)*(tip.x-c.x) + (tip.z-c.z)*(tip.z-c.z));
            Assert.Ok(horiz < L.holeR * 0.95f, $"竿梢应在水面上方，horiz={horiz:F3} holeR={L.holeR}");
        }

        // ══ 测试 22 ══
        static void Test22_CounterItems()
        {
            var L = LayoutFactory.Make();
            var I = L.counterItems; var c = L.counter;
            var names = I.Keys.ToList(); var bad = new List<string>();
            for (int i = 0; i < names.Count; i++)
                for (int j = i + 1; j < names.Count; j++)
                {
                    if (names[i].StartsWith("post") && names[j].StartsWith("post")) continue;
                    float g2 = LayoutFactory.FootprintGap(I[names[i]], I[names[j]]);
                    if (g2 < 0.01f) bad.Add($"{names[i]} × {names[j]}: {g2*100:F1} cm");
                }
            foreach (var kv in I)
            {
                if (kv.Key.StartsWith("post")) continue;
                var o = kv.Value;
                float oMinX = o.isCircle ? o.x - o.r : o.minX;
                float oMaxX = o.isCircle ? o.x + o.r : o.maxX;
                float oMinZ = o.isCircle ? o.z - o.r : o.minZ;
                float oMaxZ = o.isCircle ? o.z + o.r : o.maxZ;
                if (oMinX < c.minX || oMaxX > c.maxX + 0.02f || oMinZ < c.minZ || oMaxZ > c.maxZ)
                    bad.Add($"{kv.Key} 超出台面");
            }
            Assert.DeepEqual(bad, new List<string>());
        }

        // ══ Sim ══
        public static string Sim(int n = 6)
        {
            const float DT = 1f / 30f;
            const float CAP = 120f * 60f;
            var sb = new System.Text.StringBuilder();
            foreach (var level in new[]{"skilled", "novice"})
            {
                var res = new List<(float? doneT, Dictionary<int,string> envAt, Dictionary<int,int> spAt, int mainDone, int mainTotal, int days, int broke, int species)>();
                for (int k = 0; k < n; k++)
                {
                    var g = new Game(1000 + k);
                    var it = new Interaction(g);
                    var bot = new Bot(g, level, 50 + k);
                    int steps = 0; int mainDone = 0; int mainTotal = 0; float? doneT = null;
                    var envAt = new Dictionary<int,string>(); var spAt = new Dictionary<int,int>();
                    while (steps * DT < CAP)
                    {
                        steps++;
                        bot.Step(DT); it.Update(bot.Frame(), DT);
                        foreach (var e in g.DrainEvents())
                        {
                            if (e.type == "orders") mainTotal++;
                            if (e.type == "orderDone" && e.data.TryGetValue("main", out var mv) && mv is bool mb && mb) mainDone++;
                        }
                        float t = steps * DT;
                        int m = Mathf.RoundToInt(t / 60f);
                        if (Mathf.Abs(t % 900f) < DT) { envAt[m] = g.envelop.ToString("F2"); spAt[m] = g.dex.Count; }
                        if (g.legends.Count >= 3 && doneT == null) { doneT = t; break; }
                    }
                    res.Add((doneT, envAt, spAt, mainDone, mainTotal, g.day, g.total.broke, g.dex.Count));
                }
                var done = res.Where(r => r.doneT != null).ToList();
                float Avg(IEnumerable<float> s) { var l = s.ToList(); return l.Count == 0 ? 0 : l.Average(); }

                sb.AppendLine($"\n== {level}（{n} 局，最多玩 120 分钟）");
                if (done.Count > 0)
                    sb.AppendLine($"钓齐三条传说：{done.Count}/{n} 局，平均 {Avg(done.Select(r=>r.doneT.Value/60f)):F0} 分钟（最快 {done.Min(r=>r.doneT.Value/60f):F0}、最慢 {done.Max(r=>r.doneT.Value/60f):F0}），平均用了 {Avg(done.Select(r=>(float)r.days)):F1} 天");
                else
                    sb.AppendLine($"钓齐三条传说：0/{n} 局");
                foreach (var m in new[]{15, 30, 45, 60})
                {
                    float avgE = Avg(res.Select(r => float.TryParse(r.envAt.TryGetValue(m,out var ev)?ev:"1", out float ef) ? ef : 1f));
                    float avgS = Avg(res.Select(r => (float)(r.spAt.TryGetValue(m,out var sv)?sv:r.species)));
                    sb.AppendLine($"  第 {m} 分钟：天空包裹 {avgE:F2}，收集 {avgS:F1} 种");
                }
                float orderRate = Avg(res.Select(r => r.mainTotal > 0 ? (float)r.mainDone / r.mainTotal : 0f)) * 100f;
                float avgBroke = Avg(res.Select(r => (float)r.broke));
                sb.AppendLine($"今日委托完成率 {orderRate:F0}% · 断线 {avgBroke:F1} 次");
            }
            var result = sb.ToString();
            Debug.Log(result);
            return result;
        }
    }
}
