// 对应原型 bot.js：单手自动玩家（脚本手）
// 使用栈式 IEnumerator 协程（yield return <子IEnumerator> = 进入子程序）
// level: "skilled"（反应 0.18s）/ "novice"（反应 0.45s）
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static AbyssAngler.Defs;

namespace AbyssAngler
{
    /// <summary>栈式协程运行器：yield return null = 等一帧；yield return <IEnumerator> = 进入子程序</summary>
    class CoroutineRunner
    {
        readonly Stack<IEnumerator> stack = new();
        public bool Running => stack.Count > 0;
        public void Push(IEnumerator e) { if (e != null) stack.Push(e); }

        /// <summary>推进一帧。返回 true = 还有更多帧要执行；false = 完毕</summary>
        public bool Step()
        {
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                var curr = top.Current;
                if (curr is IEnumerator sub) { stack.Push(sub); continue; }
                return true;    // yield return null
            }
            return false;
        }
    }

    public class Bot
    {
        public Game g;
        public string level;
        public Rng rng;
        public float react;

        // 右手（工作手）
        HandIn _hand;
        public HandIn hand => _hand;
        Vector3 _handPos;

        float wait;
        float speed = 1.1f;
        Vector3? target;
        public float hide;        // >0 模拟手跟丢
        public List<string> log = new();
        public float shopT = -99f;
        public float currentDt = 1 / 60f;

        // 策略记忆
        public (string bait, float depth, float v, string time, float at)? cur;

        CoroutineRunner co;

        public Bot(Game game, string level = "skilled", int seed = 7)
        {
            g = game; this.level = level; rng = new Rng(seed);
            react = level == "skilled" ? 0.18f : 0.45f;
            _handPos = new Vector3(0.22f, game.L.headY - 0.55f, -0.2f);
            _hand = new HandIn { present = true, pinch = false, pos = _handPos };
            co = new CoroutineRunner();
        }

        public HandFrame Frame()
        {
            return new HandFrame
            {
                hasHead = true,
                headPos = new Vector3(0f, g.L.headY, 0f),
                right = new HandIn { present = hide <= 0f, pinch = _hand.pinch, pos = _handPos },
                left  = new HandIn { present = false },
            };
        }

        public void Step(float dt)
        {
            currentDt = dt;
            if (hide > 0f) hide -= dt;

            // 移向 target
            if (target.HasValue)
            {
                Vector3 d = target.Value - _handPos;
                float l = d.magnitude, s = speed * dt;
                _handPos = l <= s ? target.Value : _handPos + d * (s / l);
                _hand = new HandIn { present = _hand.present, pinch = _hand.pinch, pos = _handPos };
            }

            if (wait > 0f) { wait -= dt; return; }

            if (!co.Running)
            {
                co = new CoroutineRunner();
                co.Push(Main());
            }
            co.Step();
        }

        // ── 脚本原语 ──

        IEnumerator Sleep(float t)         { wait = t; yield return null; }
        IEnumerator MoveTo(Vector3 p, float tol = 0.01f)
        {
            target = p;
            int n = 0;
            while ((_handPos - p).magnitude > tol && n++ < 600) yield return null;
        }
        IEnumerator Pinch(bool on)
        {
            _hand = new HandIn { present = _hand.present, pinch = on, pos = _handPos };
            yield return null; yield return null;
        }
        IEnumerator Tap(Vector3 p)
        {
            yield return MoveTo(p);
            yield return Pinch(true);
            yield return Sleep(0.12f);
            yield return Pinch(false);
        }

        Vector3 Rest => g.L.restHand;

        /// <summary>往回拉 d 米（往身体 / 往上），用时 t 秒；遇到危险就停</summary>
        // Unity 坐标：池子在 +z，往身体方向 = -z。JS 原型用 z=+1（面向 -z），Unity 取反。
        IEnumerator Pump(float d = 0.16f, float t = 0.28f)
        {
            Vector3 from = _handPos;
            Vector3 dir = new Vector3(0.05f, 0.35f, -1f); dir.Normalize();
            Vector3 to = from + dir * d;
            float savedSpeed = speed; speed = d / t; target = to;
            float dangerT = 0f; int n = 0;
            while ((_handPos - to).magnitude > 0.004f && n++ < 300)
            {
                var F = g.rod.fight;
                if (F != null && (F.state == "run" || F.warn)) { dangerT += currentDt; if (dangerT >= react) break; }
                yield return null;
            }
            target = _handPos; speed = savedSpeed;
        }

        /// <summary>往池子方向送回去（放线 / 还原）</summary>
        // Unity 坐标：池子在 +z，送线方向 = +z。JS 原型用 z=-1，Unity 取反。
        IEnumerator Reach(float d = 0.16f, float t = 0.35f)
        {
            Vector3 dir = new Vector3(-0.05f, -0.35f, 1f); dir.Normalize();
            Vector3 to = _handPos + dir * d;
            float savedSpeed = speed; speed = d / t;
            yield return MoveTo(to, 0.004f);
            speed = savedSpeed;
        }

        Vector3 CastHand(float depth)
        {
            var L = g.L; var c = L.holeC;
            float z = c.z + Mathf.Max(0.02f, L.RadiusOf(depth) - 0.02f);
            return new Vector3(L.holeC.x * 0.5f, L.headY - 0.45f, z / 2.0f);
        }

        // ── 策略 ──

        (string bait, float depth, float v) Plan()
        {
            float maxD = g.LineLen;
            bool Have(string b) => g.baitInv.TryGetValue(b, out int n) && (n != 0) || g.rod.bait == b;

            // 传说条件满足 → 钓传说
            foreach (var id in new[]{"thundereel", "moonwhale", "lantern"})
            {
                if (g.legends.Contains(id)) continue;
                var f = FISH_BY_ID[id];
                if (maxD < f.d[0] + 2f) continue;
                if (f.times.Length > 0 && !f.times.Contains(g.TimeName)) continue;
                if (f.weather.Length > 0 && !f.weather.Contains(g.weather)) continue;
                if (f.needLamp && !g.invLamp) continue;
                string b2 = f.baits.Keys.FirstOrDefault(Have);
                if (b2 != null && g.LineStr >= 1.8f) return (b2, Mathf.Min(maxD - 1f, (f.d[0] + Mathf.Min(f.d[1], maxD)) / 2f), 1000f);
            }
            // 今日委托
            var mt = g.orders.FirstOrDefault(o => o.main && !o.done);
            if (mt != null && !FISH_BY_ID[mt.fish].legend)
            {
                var f = FISH_BY_ID[mt.fish];
                bool okT = f.times.Length == 0 || f.times.Contains(g.TimeName);
                bool okW = f.weather.Length == 0 || f.weather.Contains(g.weather);
                string b2 = f.baits.Keys.OrderByDescending(k => f.baits[k]).FirstOrDefault(Have);
                if (okT && okW && b2 != null && f.d[0] < maxD - 0.5f)
                    return (b2, Mathf.Min(maxD - 0.5f, (f.d[0] + Mathf.Min(f.d[1], maxD)) / 2f), 500f);
            }
            // 期望收益最高
            var best = (bait: "dough", depth: Mathf.Min(maxD - 1f, 5f), v: 0f);
            var layers = new[]{(0f,10f),(10f,30f),(30f,60f),(60f,120f)};
            foreach (var (lo, hi) in layers)
            {
                if (lo >= maxD) continue;
                float depth = Mathf.Min(maxD - 1f, (lo + Mathf.Min(hi, maxD)) / 2f);
                foreach (var b2 in BAIT_ORDER)
                {
                    if (!Have(b2)) continue;
                    var cands = g.Candidates(depth, b2);
                    float v2 = 0f, w = 0f;
                    foreach (var c in cands.list)
                    {
                        if (c.legend) continue;
                        v2 += c.w * c.fish.price * (c.fish.power / g.LineStr > 0.8f ? 0.3f : 1f);
                        w += c.w;
                    }
                    if (w < 1e-6f) continue;
                    v2 = (v2 / w) * Mathf.Min(1f, w) - (BAITS[b2].price > 0 ? (float)BAITS[b2].price / BAITS[b2].pack : 0f);
                    if (v2 > best.v) best = (b2, depth, v2);
                }
            }
            return best;
        }

        List<string> WishList()
        {
            var list = new List<string>();
            if (g.invLen < 1) list.Add("len");
            if (g.invStr < 1) list.Add("str");
            if (g.invLen < 2) list.Add("len");
            if (g.invStr < 2) list.Add("str");
            if (g.day >= 3 && g.baitInv.GetValueOrDefault("thunder",0) < 1 && !g.legends.Contains("thundereel") && g.weather == "thunder") list.Add("thunder");
            if (g.invLen < 3) list.Add("len");
            if (!g.invLamp) list.Add("lamp");
            if (g.invStr < 3) list.Add("str");
            if (g.invLen >= 3 && g.baitInv.GetValueOrDefault("moon",0) < 1 && !g.legends.Contains("moonwhale")) list.Add("moon");
            if (g.baitInv.GetValueOrDefault("shrimp",0) < 3) list.Add("shrimp");
            if (g.baitInv.GetValueOrDefault("glow",0) < 3 && g.invLen >= 1) list.Add("glow");
            return list;
        }

        IEnumerator Shop()
        {
            for (int k = 0; k < 6; k++)
            {
                string want = WishList().FirstOrDefault(id => { var p = g.ShopPrice(id); return p.HasValue && g.coins >= p.Value + 4f; });
                if (want == null) yield break;
                int slot = Array.FindIndex(SHOP, s => s.id == want);
                yield return MoveTo(g.L.ShelfSlot(slot));
                yield return Pinch(true);
                yield return MoveTo(new Vector3(-0.55f, g.L.counter.h + 0.1f, -0.2f));
                yield return Pinch(false);
                log.Add($"D{g.day} 买 {want}");
                yield return Sleep(0.2f);
            }
        }

        IEnumerator HandleShow()
        {
            if (!g.rod.showUid.HasValue || !g.fishes.TryGetValue(g.rod.showUid.Value, out var fi)) yield break;
            var f = FISH_BY_ID[fi.id];
            yield return Sleep(0.6f);
            if (f.legend) { while (g.rod.state == "show") yield return null; yield break; }
            yield return MoveTo(g.ShowPos() + Vector3.left * g.ShowHalf(fi) * 0.6f);
            yield return Pinch(true);
            bool order = g.orders.Any(o => g.OrderMatches(o, fi));
            bool keep  = HasGlow(f) && g.room.Count < 5;
            if (order) yield return MoveTo(g.L.orderBox + new Vector3(0.02f, 0.08f, 0f));
            else if (keep) yield return MoveTo(new Vector3(0.9f + rng.Range(-0.2f, 0.2f), 1.5f, -1.2f));
            else yield return MoveTo(g.L.scalePan + new Vector3(0.02f, 0.06f, 0f));
            yield return Pinch(false);
        }

        bool Replan()
        {
            var R = g.rod;
            if (R.visitor != null || cur == null) return false;
            if (cur.Value.time == g.TimeName && g.time - cur.Value.at < 25f) return false;
            var p = Plan(); bool changed = p.bait != cur.Value.bait || Mathf.Abs(p.depth - R.depth) > 8f;
            cur = (cur.Value.bait, cur.Value.depth, cur.Value.v, g.TimeName, g.time);
            int cnt = g.baitInv.TryGetValue(p.bait, out int n) ? n : 0;
            return changed && (cnt != 0);
        }

        IEnumerator Main()
        {
            var R = g.rod;
            if (g.phase == "title") { yield return Tap(g.L.titleSign); yield return Sleep(0.5f); yield break; }
            if (g.phase == "intro") { yield return Sleep(0.3f); yield break; }
            if (g.phase == "dayEnd") { yield return Sleep(1.5f); yield return Tap(g.L.showSign); yield break; }
            if (g.phase != "play") { yield return null; yield break; }

            if (R.state == "show") { yield return HandleShow(); yield break; }
            if (R.state == "landing") { yield return Sleep(0.2f); yield break; }

            if (R.state == "empty" && g.time - shopT > 20f && WishList().Any(id => { var p = g.ShopPrice(id); return p.HasValue && g.coins >= p.Value + 4f; }))
            {
                shopT = g.time; yield return Shop(); yield break;
            }

            // 第一天玩中学：照纸签做（卖鱼 → 买虾饵）
            if (g.tut == "sell" && R.state == "empty" && g.basket.Count > 0)
            {
                yield return MoveTo(g.L.BasketFishPos(g.basket.Count - 1, g.basket.Count) + Vector3.up * 0.02f); yield return Pinch(true);
                yield return MoveTo(g.L.scalePan + new Vector3(0.02f, 0.06f, 0f)); yield return Pinch(false); yield break;
            }
            if (g.tut == "shop" && R.state == "empty")
            {
                int slot = Array.FindIndex(SHOP, s => s.id == "shrimp");
                yield return MoveTo(g.L.ShelfSlot(slot)); yield return Pinch(true);
                yield return MoveTo(new Vector3(-0.2f, 1.25f, 0.05f)); yield return Pinch(false); yield return MoveTo(Rest); yield break;
            }
            if (g.dawnWait && R.state == "empty") { yield return MoveTo(Rest); yield return Sleep(0.3f); yield break; }   // 天快亮了：不再抛
            if (R.state == "empty" || (R.state == "stopped" && Replan()))
            {
                var p = Plan();
                cur = (p.bait, p.depth, p.v, g.TimeName, g.time);
                int idx = Array.IndexOf(BAIT_ORDER, p.bait); if (idx < 0) idx = 0;
                yield return MoveTo(g.L.BaitSlot(idx));
                yield return Pinch(true);
                yield return MoveTo(CastHand(p.depth));
                yield return Pinch(false);
                yield return MoveTo(Rest);
                yield break;
            }
            if (R.state == "sinking" || R.state == "stopped" || R.state == "bite")
            {
                yield return MoveTo(Rest);
                while (R.state == "sinking" || R.state == "stopped") yield return null;
                if (R.state != "bite") yield break;
                yield return Sleep(react + rng.Range(0f, 0.25f));
                if (level == "novice" && rng.Next() < 0.15f) { yield return Sleep(1.6f); yield break; }
                if (R.state != "bite") yield break;
                yield return Pinch(true);
                yield return Pump(0.1f, 0.18f);
                if (R.state != "fight") yield return Pinch(false);
                yield break;
            }
            if (R.state == "fight") { yield return FightLoop(); yield break; }
            if (R.state == "reeling") { yield return Sleep(0.2f); yield break; }
            yield return null;
        }

        IEnumerator FightLoop()
        {
            var R = g.rod;
            if (!_hand.pinch) yield return Pinch(true);
            bool seen = false; float flipAt = g.time; bool belief = false;
            while (R.state == "fight" && R.fight != null)
            {
                var F = R.fight;
                bool danger = F.state == "run" || F.warn;
                if (danger != seen) { seen = danger; flipAt = g.time; }
                if (g.time - flipAt >= react) belief = seen;
                if (!belief)
                {
                    yield return Pump(rng.Range(0.13f, 0.19f), 0.26f);
                    if (R.state != "fight") break;
                    yield return Reach(rng.Range(0.12f, 0.17f), 0.3f);
                }
                else
                {
                    if (level == "novice" && rng.Next() < 0.004f) { yield return Pump(0.08f, 0.2f); }
                    else if (F.tension > 0.55f && _handPos.z > -0.62f) yield return Reach(0.05f, 0.15f);
                    else yield return null;
                }
            }
            yield return Pinch(false);
        }
    }
}
