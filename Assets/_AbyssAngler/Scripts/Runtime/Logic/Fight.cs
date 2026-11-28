// 对应原型 fight.js：搏鱼状态机（纯逻辑，方便单元测试 / 调数值）
// 状态：rest（歇）/ run（冲）/ breath（传说段间喘息）
// 输入每帧：pinched / pull / give / frozen
// 输出：remain / tension / done: "landed" | "broke" | null
using System;
using System.Collections.Generic;
using UnityEngine;
using static AbyssAngler.Defs;

namespace AbyssAngler
{
    public class FightEvent
    {
        public string type;
        public float amount;
        public string state;
        public int phase;
    }

    public class Fight
    {
        public FishDef fish;
        public Rng rng;
        public float strength;

        public int total;
        public float remain;
        public float tension;
        public string state;    // "rest" | "run" | "breath"
        public float stateT;
        public bool warn;
        public string next;     // 下一个切换到的状态
        public string done;     // "landed" | "broke" | null
        public bool gentle;     // 教学：线会红（学会停手 / 送线），但不会断
        public float time;
        public int phases;      // 传说 = 3
        public int phase;
        public int side;        // -1 / 0 / 1
        public float sideT;
        public float lostLine;
        public int runs;
        public List<FightEvent> events = new();

        /// 0~1 收线进度
        public float progress => total > 0 ? 1f - remain / total : 1f;
        /// 冲时张力每秒涨速（捏着线时）
        public float runRate => fish.power / strength;

        public Fight(FishDef fish, float sizeK, float strength, Rng rng)
        {
            this.fish = fish; this.rng = rng; this.strength = strength;
            total = Mathf.RoundToInt(fish.pulls * (0.85f + 0.3f * sizeK));
            remain = total;
            tension = 0f;
            state = "rest"; stateT = FIGHT.firstRest; warn = false;
            next = "run"; done = null; time = 0f;
            phases = fish.legend ? 3 : 1;
            phase = 0; side = 0; sideT = 0f; lostLine = 0f; runs = 0;
        }

        void Emit(string type, float amount = 0f, string st = null, int ph = 0)
        {
            events.Add(new FightEvent { type=type, amount=amount, state=st, phase=ph });
        }

        public void Enter(string newState)
        {
            float tired = progress;
            state = newState; warn = false;
            if (newState == "rest")
            {
                stateT = rng.Range(fish.rest[0], fish.rest[1]) * (1f + 0.5f * tired);
                next = "run";
            }
            else if (newState == "run")
            {
                runs += 1;
                stateT = rng.Range(fish.run[0], fish.run[1]) * (1f - 0.35f * tired);
                next = "rest";
                if (rng.Next() < 0.5f) { side = rng.Next() < 0.5f ? -1 : 1; sideT = stateT; }
            }
            else if (newState == "breath")
            {
                stateT = FIGHT.breath; next = "rest";
            }
            Emit("state", st: newState);
        }

        public void Update(float dt, bool pinched = false, float pull = 0f, float give = 0f, bool frozen = false)
        {
            if (done != null) return;
            if (frozen) return;  // 手跟丢：张力、状态、进度全部冻结
            time += dt;
            stateT -= dt;
            if (sideT > 0f) { sideT -= dt; if (sideT <= 0f) side = 0; }

            // 预警：下一个是"冲"时提前 0.4 秒
            bool w = stateT <= FIGHT.warn && next == "run";
            if (w && !warn) Emit("warn");
            warn = w;

            if (state == "rest" || state == "breath")
            {
                if (pinched && pull > 0f)
                {
                    remain -= pull / FIGHT.unit;
                    tension = Mathf.Min(0.3f, tension + pull * FIGHT.pullTension);
                    Emit("reel", amount: pull / FIGHT.unit);
                }
                tension = Mathf.Max(0f, tension - FIGHT.restDecay * dt);
            }
            else if (state == "run")
            {
                if (pinched)
                {
                    float ratio = runRate, over = Mathf.Pow(Mathf.Max(1f, ratio), 2.2f);
                    float baseTens = ratio * FIGHT.runRate;
                    tension += baseTens * (pull > 0f ? 1f : FIGHT.holdK * over) * dt + pull * FIGHT.runPullTension - give * FIGHT.giveRelief;
                    if (give > 0f)
                    {
                        float before = remain;
                        remain = Mathf.Min(total, remain + give / FIGHT.unit * FIGHT.giveOut);
                        lostLine += remain - before;
                    }
                    tension = Mathf.Max(0f, tension);
                }
                else
                {
                    float out_ = fish.runOut * Mathf.Max(0.25f, 1f - 0.08f * runs) * (1f - 0.4f * progress) * dt;
                    float before = remain;
                    remain = Mathf.Min(total, remain + out_);
                    lostLine += remain - before;
                    tension = Mathf.Max(0f, tension - FIGHT.runDecay * dt);
                }
                if (gentle && tension > 0.97f) tension = 0.97f;
                if (tension >= 1f) { tension = 1f; done = "broke"; Emit("broke"); return; }
            }

            if (remain <= 0f)
            {
                remain = 0f; done = "landed"; Emit("landed"); return;
            }

            // 传说：收到 1/3、2/3 时进入喘息
            if (phases > 1)
            {
                int ph = Mathf.Min(phases - 1, (int)(progress * phases));
                if (ph > phase) { phase = ph; Enter("breath"); Emit("phase", ph: ph); return; }
            }

            if (stateT <= 0f) Enter(next);
        }

        public List<FightEvent> Drain() { var e = events; events = new List<FightEvent>(); return e; }
    }
}
