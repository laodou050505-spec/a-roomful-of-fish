// 对应原型 game.js：《钓渊》玩法（纯逻辑，不依赖 three）
// 大流程 phase：title → intro → play → dayEnd → play …
// 钓鱼 rod.state：empty / sinking / stopped / reeling / bite / fight / landing / show
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static AbyssAngler.Defs;

namespace AbyssAngler
{
    /// <summary>存档接口</summary>
    public interface IStorage
    {
        object Get(string key);
        void Set(string key, object value);
    }

    /// <summary>游戏事件</summary>
    public class GameEvent
    {
        public string type;
        public Dictionary<string, object> data = new();
    }

    public class FishInstance
    {
        public int uid;
        public string id;
        public float len;
        public float sizeK;
        public int stars;
        public string where;  // show / hand / basket / room
        public string from;
        public bool isNew;
        public int day;
        public SwimState swim;
    }

    public class SwimState
    {
        public Vector3 pos;
        public Vector3 vel;
        public Vector3? target;
        public float retarget;
        public float size;
        public float speed;
        public float slow;
        public bool legend;   // 传说（离玩家更远）
        public Vector3 stuckFrom; public float stuckT;   // 卡住检测（11-28：鱼卡在屋台立柱和暖帘之间过不去）
        public float grow;
    }

    public class DexEntry
    {
        public int count;
        public float maxLen;
        public List<string> conds = new();
    }

    public class Order
    {
        public int id;
        public string kind;    // species / minLen / glow / count / stars
        public string fish;    // kind==species
        public float cm;       // kind==minLen
        public string layer;   // kind==count
        public int need, got;
        public int stars;      // kind==stars
        public int reward;
        public string item;    // 完成奖励的饵
        public bool done;
        public bool main;
        public HowTo how;
    }

    public class HowTo
    {
        public string time;    // null=不限
        public string weather;
        public string layer;
        public string bait;
        public float needLen;
        public bool lamp;
    }

    public class Visitor
    {
        public FishDef fish;
        public float sizeK;
        public string phase;   // approach / nibble / bite
        public float t;
        public int nibbles;
        public bool returned;
        public bool tut;       // 教学的第一条鱼
    }

    public class RodState
    {
        public string state = "empty";
        public string bait;
        public float depth;
        public float target;
        public Vector3? at;
        public Visitor visitor;
        public Fight fight;
        public float t;
        public float lastRoll;
        public float reelFrom;
        public int? showUid;
        public float hookPull;
        public bool limited;
    }

    public class DayStats
    {
        public float income;
        public int orders;
        public List<string> newSpecies = new();
        public int caught;
    }

    public class TotalStats
    {
        public float coins;
        public int caught;
        public int orders;
        public int broke;
        public int missed;
    }

    public class Game
    {
        // ── 状态 ──
        public int seed;
        public IStorage storage;
        public Layout L;
        public Rng rng;

        public string phase;   // title / intro / play / dayEnd
        public float phaseT;
        public float time;
        public int day;
        public float dayT;
        public string weather;
        public float coins;

        public Dictionary<string, int> baitInv;   // "dough" → 数量（-1 表示 Infinity）
        public int invLen, invStr;
        public bool invLamp, invFloat;

        public List<int> basket = new();
        public List<int> room = new();
        public Dictionary<int, FishInstance> fishes = new();
        public Dictionary<string, DexEntry> dex = new();
        public HashSet<string> legends = new();
        public List<Order> orders = new();
        public RodState rod = new();
        public float envelop;
        public Vector3 head;
        public DayStats dayStats;
        public TotalStats total = new();
        public Order lastBuy_order;  // 不用（商店 undo 另存）
        public UndoBuy lastBuy;
        public float flash;
        public float nextThunder;
        public int? lastThunder;
        public bool won, finalShown;
        // ── 11-28 称号（按收集种数五档）+ 满堂祭（23 种全齐）──
        public static readonly int[] TITLE_AT = { 0, 5, 11, 17, 23 };
        public static readonly string[] TITLES = { "初来乍到", "池边常客", "钓鱼好手", "深水名手", "满堂主人" };
        public static int TitleIdx(int species) { int k = 0; for (int i = 0; i < TITLE_AT.Length; i++) if (species >= TITLE_AT[i]) k = i; return k; }
        public string Title => TITLES[TitleIdx(dex.Count)];
        /// <summary>天亮挂轴上一次写的称号档（升级那天挂轴特别提一句）</summary>
        public int titleShown;
        public bool AllDex => dex.Count >= FISH.Length;
        /// <summary>满堂祭：23 种全齐后（手头没事时）演一次；演过记在存档里</summary>
        public bool festivalDone;
        public bool FestivalPending => AllDex && !festivalDone;
        /// <summary>满堂祭进行中（表现层开始 / 结束）：天不走、不能抛竿、房间里的鱼由表现层带着游</summary>
        public bool festival;
        /// <summary>满堂祭最后垂下的金边长卷在哪（表现层写；null = 还没垂下 / 已收起）。捏它 = 收起，演出收尾</summary>
        public Vector3? festivalCardAt;
        public void BeginFestival() { festival = true; Emit("festival"); UpdateEnvelop(); }
        public void EndFestival() { festival = false; festivalDone = true; Save(); Emit("festivalEnd"); }
        public List<GameEvent> events = new();
        public HashSet<string> hints = new();
        // 第一天玩中学（步骤由 Tutorial.cs 推进）：从封面开新游戏才有；"done" = 没有教学
        public string tut = "done";
        public bool InTut => tut != "done";
        public void FinishTutorial() { tut = "done"; hints.Add("tut"); Emit("tutDone"); }   // 之后的功能介绍由 Tutorial.TickIntro 一个个来
        public int bookPage;

        static int UID = 1;

        public class UndoBuy { public string item; public int price; public float t; public Action undo; }

        public Game(int seed = 1, IStorage storage = null, Layout layout = null)
        {
            this.seed = seed; this.storage = storage;
            L = layout ?? LayoutFactory.Make();
            Reset();
        }

        public void Reset()
        {
            rng = new Rng(seed);
            phase = "title"; phaseT = 0f; time = 0f;
            day = 1; dayT = 0f; weather = "sun";
            coins = 20f;
            baitInv = new Dictionary<string, int>
            {
                {"dough",-1},{"shrimp",5},{"glow",0},{"sweet",0},{"thunder",0},{"moon",0}
            };
            invLen = 0; invStr = 0; invLamp = false; invFloat = false;
            basket.Clear(); room.Clear(); fishes.Clear();
            dex = new(); legends = new(); orders = new();
            rod = new RodState();
            envelop = 0f;
            head = new Vector3(0, L.headY, 0);
            dayStats = NewDayStats();
            total = new TotalStats();
            lastBuy = null;
            flash = 0f; nextThunder = 0f; lastThunder = null; nextWeather = null; wished = false; dawnWait = false;
            won = false; finalShown = false; titleShown = 0; festivalDone = false; festival = false;
            events = new(); hints = new(); bookPage = 0; tut = "done";
        }

        DayStats NewDayStats() => new DayStats();

        // ─────── 事件 ───────
        public void Emit(string type, Dictionary<string, object> extra = null)
        {
            var e = new GameEvent { type=type };
            if (extra != null) foreach (var kv in extra) e.data[kv.Key] = kv.Value;
            events.Add(e);
        }
        List<GameEvent> drained = new();
        /// <summary>取走这一帧的事件（两个列表轮流用，不每帧 new）。处理事件时新发的事件进另一个列表，下一帧再处理</summary>
        public List<GameEvent> DrainEvents() { (drained, events) = (events, drained); events.Clear(); return drained; }

        // ─────── 查询 ───────
        public int TimeIdx => Mathf.Min(3, (int)(dayT / TIME_LEN));
        public string TimeName => TIMES[TimeIdx];
        public float Clock => dayT / TIME_LEN;
        public float LineLen => LINE_LEN[invLen];
        public float LineStr => LINE_STR[invStr];
        public bool ClockRunning => phase == "play" && !InTut && !festival && System.Array.IndexOf(new string[]{"fight","landing","show"}, rod.state) < 0;   // 教学时天不走

        public Vector3 ShowPos()
        {
            if (rod.showUid.HasValue)
            {
                var fi = fishes[rod.showUid.Value];
                if (FISH_BY_ID[fi.id].legend) return LegendShowAt(fi.id);
            }
            return L.show;
        }
        public float ShowHalf(FishInstance fi) => ShowSize(FISH_BY_ID[fi.id], fi.len) * 0.5f;
        public string LayerOf(float d) => d < 10 ? "shallow" : d < 30 ? "mid" : d < 60 ? "deep" : "abyss";

        // ─────── 大流程 ───────
        public void Begin(bool cont = false)
        {
            if (phase != "title") return;
            if (cont) Load(); else tut = "bait";
            phase = "intro"; phaseT = 0f;
            Emit("intro");
        }

        // 11-27 用户：天气要能提前知道 / 能改（有的鱼只在特定天气出现）→ 天亮结算时就定好明天的天气（挂轴上写“明日天气”），
        // 白天可以捏屋檐下的晴天娃娃求明天的天气（一天一次）
        public string nextWeather; public bool wished;
        public string RollWeather(int d)
        {
            if (d <= 2) return rng.Pick(new[]{"sun","sun","rain","fog"});
            if (d - (lastThunder ?? 0) >= THUNDER_EVERY) return "thunder";
            return rng.Pick(WEATHERS);
        }
        /// <summary>晴天娃娃：求明天的天气（明天就照这个来）</summary>
        public bool WishWeather(string w)
        {
            if (phase != "play" || System.Array.IndexOf(WEATHERS, w) < 0) return false;   // 一天里可以改好几次（捏一下换一种）
            nextWeather = w; wished = true; Used("teru"); Emit("wish", new(){{"weather",w}}); return true;
        }
        /// <summary>明天的天气（白天就看得到：不求的话按规律掷，掷过就定了）</summary>
        /// <summary>捏一下晴天娃娃：明天的天气换成下一种（晴 → 雨 → 雾 → 雷雨 → 晴）</summary>
        public string WishNext() { var cur = Forecast(); int i = System.Array.IndexOf(WEATHER_CYCLE, cur); var w = WEATHER_CYCLE[(i + 1) % WEATHER_CYCLE.Length]; return WishWeather(w) ? w : cur; }
        static readonly string[] WEATHER_CYCLE = { "sun", "rain", "fog", "thunder" };
        public string Forecast() { if (nextWeather == null) nextWeather = RollWeather(day + 1); return nextWeather; }

        /// <summary>回到封面：先存档，再清空回到封面（封面上“继续游戏”读回来）</summary>
        public void ToTitle()
        {
            if (phase is not ("play" or "dayEnd")) return;
            Save(); Reset(); Emit("toTitle");
        }

        /// <summary>玩家用过这个功能了（教完以后的“介绍”就不再提它）：clock / teru / room / book / cat / orders</summary>
        public void Used(string k) { hints.Add("used:" + k); }
        public bool WasUsed(string k) => hints.Contains("used:" + k);

        /// <summary>捏告示板上的钟：拨到下一个时段的开头（晨 → 午 → 黄昏 → 夜 → 天亮）。教学中 / 等天亮时不能拨。</summary>
        public bool SkipTime()
        {
            if (phase != "play" || InTut || dawnWait) return false;
            float q = TIME_LEN, next = (Mathf.Floor(dayT / q + 1e-4f) + 1) * q;
            dayT = Mathf.Min(next, 4 * q - 0.001f); Used("clock"); Emit("skip", new(){{"time", TimeName}}); return true;
        }

        public void StartDay()
        {
            phase = "play"; dayT = 0f;
            weather = nextWeather ?? RollWeather(day); nextWeather = null; wished = false;
            if (weather == "thunder") lastThunder = day;
            dayStats = NewDayStats();
            MakeOrders();
            nextThunder = 6f + rng.Range(0f, 6f);
            Emit("day", new(){{"day",day},{"weather",weather}});
        }

        /// <summary>天亮了，在等手头这竿收完（UI 显示“天快亮了”，不再让抛竿）</summary>
        public bool dawnWait; float dawnT, dawnReelT; public const float DawnLead = 2.4f;
        /// <summary>手里拿着东西（表现层每帧写；逻辑测试里没有手 → false）</summary>
        public bool Busy;
        /// <summary>传说出水展示的时长：破水 2 s → 头顶绕一大圈（含专属动作）4 s → 落到面前 1.5 s</summary>
        /// <summary>传说出水绕圈要几秒（11-28 用户：鱼转身别一下子掉头 → 大鱼绕得慢，月鲸最慢）</summary>
        public static float LegendCircleT(string id) => id == "moonwhale" ? 7.5f : id == "thundereel" ? 5.5f : 6.5f;
        /// <summary>传说出水全程：破水 2 s + 绕圈 + 落到面前 1.5 s</summary>
        public float LegendLandT => 3.5f + LegendCircleT(rod.showUid.HasValue && fishes.TryGetValue(rod.showUid.Value, out var lfi) ? lfi.id : "");
        public float DawnK => dawnWait ? Mathf.Clamp01(dawnT / DawnLead) : 0;

        public void EndDay()
        {
            phase = "dayEnd"; phaseT = 0f; dawnWait = false; Forecast();
            int ti = TitleIdx(dex.Count); bool up = ti > titleShown; titleShown = ti;   // 11-28：结局挂轴并进满堂祭；天亮挂轴写当前称号，升级那天提一句
            Emit("dayEnd", new(){{"day",day},{"stats",dayStats},{"final",false},{"rating",null},{"title",TITLES[ti]},{"titleUp",up}});
            Save();
        }

        // ─────── 存档 ───────
        // 快照只用 字典 / 列表 / 数字 / 字符串 / 布尔（能直接写成 JSON 再读回来），每天天亮自动存
        public void Save()
        {
            if (storage == null) return;
            try
            {
                var snap = Snapshot();
                storage.Set("aa.save", snap);
            }
            catch { /* 存不了就算了 */ }
        }

        public bool HasSave() => storage != null && storage.Get("aa.save") != null;

        public Dictionary<string, object> Snapshot()
        {
            var fishList = new List<Dictionary<string, object>>();
            foreach (var fi in fishes.Values)
            {
                if (fi.where != "basket" && fi.where != "room") continue;
                var fd = new Dictionary<string, object>
                {
                    {"uid",fi.uid},{"id",fi.id},{"len",fi.len},{"sizeK",fi.sizeK},
                    {"stars",fi.stars},{"where",fi.where},{"isNew",fi.isNew},{"day",fi.day},
                    {"swim", fi.swim != null ? new Dictionary<string,object>{{"pos",new[]{fi.swim.pos.x,fi.swim.pos.y,fi.swim.pos.z}}} : null}
                };
                fishList.Add(fd);
            }
            var baitSnap = new Dictionary<string, object>();
            foreach (var kv in baitInv) baitSnap[kv.Key] = kv.Value;
            return new Dictionary<string, object>
            {
                {"v",1},{"day",day},{"coins",coins},
                {"inv", new Dictionary<string,object>{{"baits",baitSnap},{"len",invLen},{"str",invStr},{"lamp",invLamp},{"float_",invFloat}}},
                {"dex",dex.ToDictionary(kv => kv.Key, kv => (object)new Dictionary<string,object>{{"count",kv.Value.count},{"maxLen",kv.Value.maxLen},{"conds",kv.Value.conds.ToList()}})},
                {"legends",legends.ToList()},{"fish",fishList},
                {"envelop",envelop},{"total",new Dictionary<string,object>{{"coins",total.coins},{"caught",total.caught},{"orders",total.orders},{"broke",total.broke},{"missed",total.missed}}},{"won",won},{"finalShown",finalShown},{"titleShown",titleShown},{"festivalDone",festivalDone},
                {"lastThunder",lastThunder??0},{"hints",hints.ToList()},{"nextWeather",nextWeather??""},{"wished",wished}
            };
        }

        static int I(object o) => Convert.ToInt32(o); static float F(object o) => Convert.ToSingle(o, System.Globalization.CultureInfo.InvariantCulture);
        static Dictionary<string, object> D(object o) => o as Dictionary<string, object>;
        static IEnumerable<object> Ls(object o) => o is System.Collections.IEnumerable e && o is not string ? e.Cast<object>() : Enumerable.Empty<object>();

        /// <summary>读档：恢复到存档那天之后的早上（内存对象、JSON 读回来的字典都认）</summary>
        public bool Load()
        {
            var s = storage == null ? null : D(storage.Get("aa.save"));
            if (s == null || !s.TryGetValue("v", out var ver) || I(ver) != 1) return false;
            day = I(s["day"]); coins = F(s["coins"]); envelop = F(s["envelop"]); won = Convert.ToBoolean(s["won"]); finalShown = Convert.ToBoolean(s["finalShown"]); titleShown = s.TryGetValue("titleShown", out var tso) ? I(tso) : 0; festivalDone = s.TryGetValue("festivalDone", out var fdo) && Convert.ToBoolean(fdo);
            int lt = I(s["lastThunder"]); lastThunder = lt > 0 ? lt : (int?)null;
            nextWeather = s.TryGetValue("nextWeather", out var nw) && nw is string nws && nws != "" ? nws : null; wished = s.TryGetValue("wished", out var ws) && Convert.ToBoolean(ws);
            var inv = D(s["inv"]); invLen = I(inv["len"]); invStr = I(inv["str"]); invLamp = Convert.ToBoolean(inv["lamp"]); invFloat = Convert.ToBoolean(inv["float_"]);
            foreach (var kv in D(inv["baits"])) baitInv[kv.Key] = I(kv.Value);
            dex = new(); foreach (var kv in D(s["dex"])) { var d = D(kv.Value); dex[kv.Key] = new DexEntry { count = I(d["count"]), maxLen = F(d["maxLen"]), conds = Ls(d["conds"]).Select(x => x.ToString()).ToList() }; }
            legends = new HashSet<string>(Ls(s["legends"]).Select(x => x.ToString())); hints = new HashSet<string>(Ls(s["hints"]).Select(x => x.ToString()));
            var t = D(s["total"]); total = new TotalStats { coins = F(t["coins"]), caught = I(t["caught"]), orders = I(t["orders"]), broke = I(t["broke"]), missed = I(t["missed"]) };
            tut = hints.Contains("tut") || total.caught > 0 || day > 1 ? "done" : "bait";   // 老存档钓过鱼就不再教
            fishes = new(); basket = new(); room = new();
            foreach (var o in Ls(s["fish"]))
            {
                var fd = D(o);
                var fi = new FishInstance { uid = I(fd["uid"]), id = (string)fd["id"], len = F(fd["len"]), sizeK = F(fd["sizeK"]), stars = I(fd["stars"]), where = (string)fd["where"], isNew = Convert.ToBoolean(fd["isNew"]), day = I(fd["day"]) };
                fishes[fi.uid] = fi; if (UID <= fi.uid) UID = fi.uid + 1;
                if (fi.where == "basket") { basket.Add(fi.uid); continue; }
                room.Add(fi.uid); var pos = L.show; var sw = fd.TryGetValue("swim", out var so) ? D(so) : null;
                if (sw != null) { var pa = Ls(sw["pos"]).Select(F).ToArray(); if (pa.Length == 3) pos = new Vector3(pa[0], pa[1], pa[2]); }
                fi.swim = NewSwimmer(fi, pos); fi.swim.grow = 1f;
            }
            day += 1; return true;
        }

        public void NextDay()
        {
            if (phase != "dayEnd") return;
            day += 1; StartDay();
        }

        public Dictionary<string, object> Rating()
        {
            int species = dex.Count, lg = legends.Count;
            int score = lg * 6 + species;
            string title = TITLES[TitleIdx(species)];
            return new(){{"species",species},{"legends",lg},{"coins",total.coins},{"title",title}};
        }

        // ─────── 订单 ───────
        HowTo HowToFish(FishDef f)
        {
            string bait = f.baits.OrderByDescending(kv => kv.Value).First().Key;
            float needLen = LINE_LEN.FirstOrDefault(l => l > f.d[0] + 1);
            if (needLen == 0f) needLen = 120f;
            return new HowTo { time = f.times.Length > 0 ? f.times[0] : null, weather = f.weather.Length > 0 ? f.weather[0] : null, layer = f.layer, bait = bait, needLen = needLen, lamp = f.needLamp };
        }

        FishDef PickMainTask()
        {
            int sp = dex.Count; string w = weather;
            if (sp >= 8)
            {
                if (!legends.Contains("thundereel") && w == "thunder") return FISH_BY_ID["thundereel"];
                if (!legends.Contains("moonwhale") && (w == "sun" || w == "fog") && invLen >= 3) return FISH_BY_ID["moonwhale"];
                if (!legends.Contains("lantern") && invLen >= 3) return FISH_BY_ID["lantern"];
            }
            bool today(FishDef f) => f.weather.Length == 0 || System.Array.IndexOf(f.weather, w) >= 0;
            var fresh = FISH.Where(f => !f.legend && !dex.ContainsKey(f.id) && today(f)).ToList();
            var reachable = fresh.Where(f => f.d[0] < LineLen).OrderBy(f => f.rarity).ThenBy(f => f.d[0]).ToList();
            if (reachable.Count > 0) return reachable[(int)(rng.Next() * Mathf.Min(3, reachable.Count))];
            var next = fresh.OrderBy(f => f.d[0]).FirstOrDefault();
            if (next != null) return next;
            var any = FISH.Where(f => !f.legend && today(f) && f.d[0] < LineLen).ToList();
            return any.Count > 0 ? rng.Pick(any.ToArray()) : FISH_BY_ID["bellcarp"];
        }

        public void MakeOrders()
        {
            float reach = LineLen;
            var list = new List<Order>();

            // 第一张：今日委托
            var tf = PickMainTask();
            var how = HowToFish(tf);
            var main = new Order
            {
                kind="species", fish=tf.id, main=true, how=how,
                reward = tf.legend ? 300 : Mathf.RoundToInt(tf.price * 3f + 20f),
                item = how.bait == "dough" ? "shrimp" : how.bait,
                done=false, id=UID++
            };
            list.Add(main);
            if (how.bait != "dough")
            {
                int n = BAITS[how.bait].pack;
                InvBait(how.bait, n);
                Emit("gift", new(){{"bait",how.bait},{"n",n}});
            }

            var pool = FISH.Where(f => !f.legend && f.d[0] < reach).ToArray();
            var kinds = new[]{"species","minLen","glow","count","stars"};
            var used = new HashSet<string>();

            while (list.Count < 3)
            {
                string k = rng.Pick(kinds);
                if (k == "species") continue;
                if (used.Contains(k)) continue;
                used.Add(k);

                Order o = null;
                if (k == "minLen")
                {
                    float top = pool.Length > 0 ? pool.Max(f => f.len[1]) : 50f;
                    int cm = Mathf.Max(20, Mathf.RoundToInt(Mathf.Min(top * 0.6f, 20f + day * 8f) / 5f) * 5);
                    o = new Order { kind=k, cm=cm, reward=Mathf.RoundToInt(10f + cm * 0.6f) };
                }
                else if (k == "glow")
                {
                    if (reach < 30f && day < 2) continue;
                    o = new Order { kind=k, reward=34 };
                }
                else if (k == "count")
                {
                    string layer = reach >= 30f && rng.Next() < 0.5f ? "mid" : "shallow";
                    o = new Order { kind=k, layer=layer, need=2, got=0, reward=layer=="mid"?40:18 };
                }
                else // stars
                {
                    int s = reach >= 30f ? 3 : 2;
                    o = new Order { kind=k, stars=s, reward=s*14 };
                }
                o.reward = Mathf.RoundToInt(o.reward);
                o.item = rng.Pick(new[]{"shrimp","shrimp","sweet","glow"});
                o.done = false; o.id = UID++;
                list.Add(o);
            }
            orders = list;
            Emit("orders");
        }

        public bool OrderMatches(Order o, FishInstance fi)
        {
            if (o.done) return false;
            var f = FISH_BY_ID[fi.id];
            if (f.legend) return false;
            switch (o.kind)
            {
                case "species": return fi.id == o.fish;
                case "minLen":  return fi.len >= o.cm;
                case "glow":    return HasGlow(f);
                case "count":   return f.layer == o.layer;
                case "stars":   return fi.stars >= o.stars;
                default:        return false;
            }
        }

        public float RoomBonus
        {
            get
            {
                float k = 0f;
                foreach (var uid in room) k += FISH_BY_ID[fishes[uid].id].legend ? PACE.roomBonus * 2f : PACE.roomBonus;
                return k;
            }
        }

        // ─────── 饵和线 ───────
        int BaitCount(string type) => baitInv.TryGetValue(type, out int n) ? n : 0;
        void InvBait(string type, int delta) { if (baitInv.ContainsKey(type) && !IsInfinite(type)) baitInv[type] += delta; }
        bool IsInfinite(string type) => BaitCount(type) < 0;

        public bool CanTakeBait(string type) => phase == "play" && (IsInfinite(type) || BaitCount(type) > 0);

        public bool TakeBait(string type)
        {
            if (!CanTakeBait(type)) return false;
            if (!IsInfinite(type)) InvBait(type, -1);
            Hint("cast");
            return true;
        }

        public void ReturnBait(string type)
        {
            if (!IsInfinite(type)) InvBait(type, 1);
            Emit("baitBack", new(){{"bait",type}});
        }

        public bool CanAttach => phase == "play" && !dawnWait && !festival && System.Array.IndexOf(new string[]{"empty","stopped","sinking","reeling"}, rod.state) >= 0 && rod.visitor == null;

        public bool CastBait(string type, Vector3 point)
        {
            if (!CanAttach) return false;
            var R = rod;
            if (R.bait != null) ReturnBait(R.bait);
            float want = L.DepthAt(point.x, point.z);
            R.bait = type; R.state = "sinking"; R.depth = 0f; R.visitor = null; R.lastRoll = 0f;
            R.at = point; R.target = Mathf.Max(0.5f, Mathf.Min(want, LineLen));
            R.limited = want > LineLen + 0.5f;
            Emit("cast", new(){{"bait",type},{"at",point},{"depth",R.target},{"limited",R.limited}});
            Hint("wait");
            return true;
        }

        // 兼容旧接口
        public bool AttachBait(string type)
        {
            float rof = L.RadiusOf(LineLen);
            return CastBait(type, new Vector3(L.holeC.x, L.waterY, L.holeC.z + rof + 0.02f));
        }

        public void LinePull(float amount)
        {
            var R = rod;
            if (amount <= 0f) return;
            if (R.state == "bite")
            {
                R.hookPull += amount;
                if (R.hookPull >= TUNING.hookPull) HookSet(R.hookPull - TUNING.hookPull);
                return;
            }
            if ((R.state == "sinking" || R.state == "stopped") && !InTut)   // 教学时第一条鱼正在来：没咬钩时随手一捏不把钩提上来，免得新手来回重来
            {
                R.hookPull += amount;
                if (R.hookPull >= TUNING.retrievePull) Retrieve();
            }
        }

        public void LineRelease() { rod.hookPull = 0f; }

        void Retrieve()
        {
            var R = rod;
            if (R.visitor != null) { Emit("spook", new(){{"fish",R.visitor.fish.id}}); R.visitor = null; }
            R.state = "reeling"; R.reelFrom = R.depth; R.t = 0f; R.hookPull = 0f;
            Hint("bait");
            Emit("retrieve");
        }

        void HookSet(float extraPull)
        {
            var R = rod; var v = R.visitor;
            R.state = "fight"; R.hookPull = 0f;
            R.fight = new Fight(v.fish, v.sizeK, LineStr, rng) { gentle = InTut };
            if (extraPull > 0f) R.fight.Update(0f, true, extraPull);
            Emit("hook", new(){{"fish",v.fish.id},{"legend",v.fish.legend}});
            Hint("fight");
        }

        // ─────── 谁会来咬 ───────
        public struct CandidateResult
        {
            public List<(FishDef fish, float w, bool legend)> list;
            public float boost;
        }

        public CandidateResult Candidates(float depth = -1f, string bait = null)
        {
            if (depth < 0f) depth = rod.depth;
            if (bait == null) bait = rod.bait;
            var list = new List<(FishDef, float, bool)>();
            if (bait == null) return new CandidateResult { list=list, boost=0f };
            string t = TimeName, w = weather;
            bool night = t == "night";
            float glowBoost = 0f;
            if (night) foreach (var uid in room) if (HasGlow(FISH_BY_ID[fishes[uid].id])) glowBoost += 0.04f;

            foreach (var f in FISH)
            {
                if (depth < f.d[0] || depth > f.d[1] + 0.5f) continue;
                if (f.times.Length > 0 && System.Array.IndexOf(f.times, t) < 0) continue;
                if (f.weather.Length > 0 && System.Array.IndexOf(f.weather, w) < 0) continue;
                if (!f.baits.TryGetValue(bait, out int bw) || bw == 0) continue;
                if (f.needLamp && !invLamp) continue;
                if (f.legend) { list.Add((f, 0f, true)); continue; }
                list.Add((f, (float)bw / (0.6f + 0.5f * f.rarity), false));
            }
            return new CandidateResult { list=list, boost=glowBoost };
        }

        // 注意：roll() 可以被测试替换（g.roll = () => {}）—— C# 里用 Action 委托
        public Action Roll;

        // 教学的第一条鱼：这一层里力气最小的普通鱼，很快游过来、只试探一下就咬、咬钩窗口放长
        void TutRoll()
        {
            var normal = Candidates().list.Where(c => !c.legend).Select(c => c.fish).ToList();
            if (normal.Count == 0) { DefaultRoll(); return; }
            var pick = normal.OrderBy(f => f.power).First();
            if (tut == "again")   // 教交订单：来一条委托要的鱼（这一层里有就挑它；没有就挑能满足某张订单的）
            {
                var want = orders.Where(o => !o.done).Select(o => normal.FirstOrDefault(f => OrderMatches(o, new FishInstance { id = f.id, len = (f.len[0] + f.len[1]) / 2, stars = f.rarity, sizeK = 0.5f }))).FirstOrDefault(f => f != null);
                if (want == null) { var mo = orders.FirstOrDefault(o => !o.done && o.kind == "species" && !FISH_BY_ID[o.fish].legend); if (mo != null) want = FISH_BY_ID[mo.fish]; }   // 这一层没有：教学里直接让委托要的那条来（保证教得完）
                if (want != null) pick = want;
            }
            rod.visitor = new Visitor { fish = pick, sizeK = 0.2f + 0.3f * rng.Next(), phase = "approach", t = rng.Range(1.2f, 2f), nibbles = 1, returned = false, tut = true };
            Emit("approach", new(){{"fish",pick.id},{"legend",false}});
        }

        void DefaultRoll()
        {
            var R = rod; var r = rng;
            var cands = Candidates();
            var allLeg = cands.list.Where(c => c.legend).ToList();
            var normal = cands.list.Where(c => !c.legend).ToList();
            FishDef pick = null;

            foreach (var c in allLeg)
            {
                bool asked = orders.Any(o => o.main && !o.done && o.fish == c.fish.id);
                float ch = PACE.legendChance * (legends.Contains(c.fish.id) ? 0.3f : 1f) * (asked ? 2.5f : 1f);
                if (r.Next() < ch) { pick = c.fish; break; }
            }
            if (pick == null)
            {
                if (normal.Count == 0 || r.Next() > PACE.biteChance + cands.boost) return;
                float sum = normal.Sum(c => c.w); float x = r.Next() * sum;
                foreach (var c in normal) { x -= c.w; if (x <= 0f) { pick = c.fish; break; } }
                if (pick == null) pick = normal[normal.Count - 1].fish;
            }
            R.visitor = new Visitor
            {
                fish = pick, sizeK = r.Next(), phase = "approach",
                t = r.Range(PACE.approach[0], PACE.approach[1]) * (pick.legend ? 1.6f : 1f),
                nibbles = r.Int(PACE.nibbles[0], PACE.nibbles[1]),
                returned = false
            };
            Emit("approach", new(){{"fish",pick.id},{"legend",pick.legend}});
        }

        void TickVisitor(float dt)
        {
            var R = rod; var v = R.visitor;
            if (v == null) return;
            v.t -= dt;
            if (v.t > 0f) return;
            if (v.phase == "approach" || v.phase == "nibble")
            {
                if (v.nibbles > 0)
                {
                    v.nibbles -= 1; v.phase = "nibble"; v.t = rng.Range(PACE.nibbleGap[0], PACE.nibbleGap[1]);
                    Emit("nibble", new(){{"fish",v.fish.id},{"reveal",invFloat}});
                    return;
                }
                v.phase = "bite"; R.state = "bite"; R.hookPull = 0f;
                v.t = v.fish.bite * (v.tut ? 2.5f : 1f);
                Emit("bite", new(){{"fish",v.fish.id},{"legend",v.fish.legend}});
                Hint("hookset");
                return;
            }
            if (v.phase == "bite")
            {
                total.missed += 1;
                R.state = "stopped";
                if ((!v.returned && rng.Next() < PACE.missReturn) || InTut)   // 教学时没提住一定回来
                {
                    v.returned = true; v.phase = "approach"; v.nibbles = 0; v.t = rng.Range(2f, 4f);
                    Emit("miss", new(){{"fish",v.fish.id},{"back",true}});
                }
                else { R.visitor = null; Emit("miss", new(){{"fish",v.fish.id},{"back",false}}); }
            }
        }

        // ─────── 搏鱼 ───────
        public void FightInput(float dt, bool pinched, float pull, float give, bool frozen)
        {
            var R = rod; var F = R.fight;
            if (R.state != "fight" || F == null) return;
            F.Update(dt, pinched, pull, give, frozen);
            foreach (var e in F.Drain())
            {
                var extra = new Dictionary<string, object> { {"fish", F.fish.id} };
                if (e.type == "state") extra["state"] = e.state;
                if (e.type == "reel") extra["amount"] = e.amount;
                if (e.type == "phase") extra["phase"] = e.phase;
                Emit("fight_" + e.type, extra);
                if (e.type == "warn") Hint("give");
                if (e.type == "phase") Hint("breath");
            }
            if (F.done == "broke")
            {
                total.broke += 1;
                R.state = "empty"; R.bait = null; R.fight = null; R.visitor = null;
                Emit("broke", new(){{"fish",F.fish.id}});
            }
            else if (F.done == "landed") Land();
        }

        public void Land()
        {
            var R = rod; var v = R.visitor; var f = v.fish;
            int lenCm = Mathf.RoundToInt(f.len[0] + (f.len[1] - f.len[0]) * v.sizeK);
            int stars = Mathf.Min(5, f.rarity + (v.sizeK > 0.9f && !f.legend ? 1 : 0));
            var fi = new FishInstance { uid=UID++, id=f.id, len=lenCm, sizeK=v.sizeK, stars=stars, where="show", isNew=!dex.ContainsKey(f.id), day=day };
            fishes[fi.uid] = fi;

            var d = dex.TryGetValue(f.id, out var de) ? de : (dex[f.id] = new DexEntry());
            d.count += 1; d.maxLen = Mathf.Max(d.maxLen, lenCm);
            string cond = $"{TimeName}|{weather}|{R.bait}";
            if (!d.conds.Contains(cond)) d.conds.Add(cond);
            if (fi.isNew) dayStats.newSpecies.Add(f.id);
            dayStats.caught += 1; total.caught += 1;

            // 传说委托完成
            var mt = orders.FirstOrDefault(o => o.main && !o.done && o.fish == f.id && f.legend);
            if (mt != null)
            {
                mt.done = true;
                int pay = Mathf.RoundToInt(mt.reward * (1f + RoomBonus));
                coins += pay; total.coins += pay; dayStats.income += pay; dayStats.orders += 1; total.orders += 1;
                Emit("orderDone", new(){{"order",mt.id},{"pay",pay},{"item",(object)null},{"main",true}});
            }

            if (f.legend)
            {
                legends.Add(f.id);
                if (legends.Count >= 3 && !won) { won = true; Emit("allLegends"); }
            }

            R.state = "landing"; R.t = 0f; R.showUid = fi.uid; R.fight = null; R.visitor = null; R.bait = null;
            UpdateEnvelop();
            Emit("landing", new(){{"uid",fi.uid},{"fish",f.id},{"legend",f.legend},{"isNew",fi.isNew}});
        }

        // ─────── 天空包裹 ───────
        float EnvelopTarget()
        {
            // 11-28 用户：天空只跟着“房间里养了几条鱼”一点点长（不再按收集、不再分天花板 / 墙两段）。
            //   第一条放进房间就在池子正上方开一小块；普通鱼每条 +0.08（最多 8 条），传说每条 +0.1（3 条）；养满 = 1（天空一直盖到墙脚上面一点）。只增不减（UpdateEnvelop 里取大）。
            int normal = room.Count(u => !FISH_BY_ID[fishes[u].id].legend), lg = room.Count - normal;
            if (AllDex && (festival || festivalDone)) return 1f;   // 11-28：23 种全齐 → 满堂祭时天空全开，之后一直全开（不再看房间里养了几条）
            if (room.Count == 0) return 0f;
            return Mathf.Min(1f, 0.06f + Mathf.Min(PACE.roomMax, normal) * 0.08f + Mathf.Min(3, lg) * 0.1f);
        }

        void UpdateEnvelop()
        {
            float t = EnvelopTarget();
            if (t > envelop + 1e-6f)
            {
                float from = envelop; envelop = t;
                Emit("envelop", new(){{"from",from},{"to",t}});
            }
        }

        // ─────── 鱼的去向 ───────
        public int FishValue(FishInstance fi)
        {
            var f = FISH_BY_ID[fi.id];
            return Mathf.RoundToInt(f.price * (0.7f + 0.6f * fi.sizeK) * (1f + 0.3f * (fi.stars - f.rarity)));
        }

        public bool GrabFish(int uid)
        {
            if (!fishes.TryGetValue(uid, out var fi)) return false;
            if (fi.where == "basket") basket.Remove(uid);
            if (fi.where == "room") room.Remove(uid);
            if (fi.where == "show") { rod.state = "empty"; rod.showUid = null; Hint("choose"); }
            fi.from = fi.where; fi.where = "hand";
            Emit("grabFish", new(){{"uid",uid}});
            return true;
        }

        public struct PutResult { public bool ok; public string where; public string why; }

        public PutResult PutFish(int uid, string target, Vector3? pos = null)
        {
            if (!fishes.TryGetValue(uid, out var fi)) return new PutResult { ok=false };
            var f = FISH_BY_ID[fi.id];

            PutResult toBasket(string why)
            {
                if (basket.Count >= PACE.basketMax) return toRoom(why ?? "basketFull", true);
                fi.where = "basket"; basket.Add(uid);
                Emit("toBasket", new(){{"uid",uid},{"why",(object)why}});
                if (!InTut) { if (orders.Any(o => !o.done && OrderMatches(o, fi))) Hint("deliver"); else if (basket.Count >= 3) Hint("sell"); }   // 第一次碰到才提
                return new PutResult { ok=why==null, where="basket", why=why };
            }

            PutResult toRoom(string why, bool fallback)
            {
                int normalCnt = room.Count(u => !FISH_BY_ID[fishes[u].id].legend);
                if (!f.legend && normalCnt >= PACE.roomMax)
                {
                    if (fallback) { Sell(fi, true); return new PutResult { ok=false, where="sold", why="full" }; }
                    return toBasket("roomFull");
                }
                fi.where = "room"; room.Add(uid);
                fi.swim = NewSwimmer(fi, pos ?? L.show);
                if (!fallback) Used("room"); Emit("toRoom", new(){{"uid",uid},{"legend",f.legend},{"why",(object)why}});   // why = basketFull：鱼篓满了自动游进房间（提示要说原因）
                UpdateEnvelop();
                return new PutResult { ok=true, where="room", why=why };
            }

            if (f.legend) return toRoom(null, false);
            if (target == "basket") return toBasket(null);
            if (target == "room") return toRoom(null, false);
            if (target == "scale") { Sell(fi); return new PutResult { ok=true, where="sold" }; }
            if (target == "order")
            {
                var o = orders.FirstOrDefault(x => OrderMatches(x, fi));
                if (o == null) { Emit("orderReject", new(){{"uid",uid}}); return toBasket("noOrder"); }
                fishes.Remove(uid);
                if (o.kind == "count") { o.got += 1; if (o.got < o.need) { Emit("orderProgress", new(){{"order",o.id}}); return new PutResult { ok=true, where="order" }; } }
                o.done = true;
                int pay = Mathf.RoundToInt(o.reward * (1f + RoomBonus));
                coins += pay; total.coins += pay; dayStats.income += pay; dayStats.orders += 1; total.orders += 1;
                if (o.item != null) InvBait(o.item, BAITS[o.item].pack);
                Used("orders"); Emit("orderDone", new(){{"order",o.id},{"pay",pay},{"item",(object)o.item},{"main",o.main}});
                return new PutResult { ok=true, where="order" };
            }
            return toBasket(null);
        }

        public int Sell(FishInstance fi, bool auto = false)
        {
            int v = FishValue(fi);
            fishes.Remove(fi.uid);
            coins += v; total.coins += v; dayStats.income += v;
            Emit("sold", new(){{"uid",fi.uid},{"fish",fi.id},{"coins",v},{"auto",auto}});
            return v;
        }

        // ─────── 房间里的鱼（简化 boids）───────
        public SwimState NewSwimmer(FishInstance fi, Vector3 pos)
        {
            var f = FISH_BY_ID[fi.id];
            float size = RoomSize(f, fi.len);
            var s = new SwimState
            {
                pos = pos, vel = new Vector3(rng.Range(-0.1f, 0.1f), 0f, rng.Range(-0.1f, 0.1f)),
                target = null, retarget = 0f, size = size, legend = f.legend,
                speed = f.legend ? 0.22f : 0.16f + 0.12f * rng.Next(),
                slow = 0f, grow = f.legend ? 0f : 1f
            };
            s.pos = ClampSwim(s.pos, s);
            return s;
        }

        /// <summary>按这条鱼夹进游动范围：传说可以游得更高（离天花板 10 cm，11-29 用户：传说在头顶上方绕着游）</summary>
        public Vector3 ClampSwim(Vector3 p, SwimState s)
        {
            var c = ClampSwim(p, s.size); if (!s.legend) return c;
            var S = L.swim; c.y = Mathf.Clamp(p.y, S.minY + s.size * 0.2f, S.maxY + 0.2f - s.size * 0.2f); return c;
        }
        public Vector3 ClampSwim(Vector3 p, float size)
        {
            var S = L.swim; float m = size * 0.5f;
            return new Vector3(
                Mathf.Clamp(p.x, S.minX + m, S.maxX - m),
                Mathf.Clamp(p.y, S.minY + m * 0.4f, S.maxY - m * 0.4f),
                Mathf.Clamp(p.z, S.minZ + m, S.maxZ - m));
        }

        /// <summary>
        /// 玩家的身体 = 一根竖柱子（地面 → 头顶，11-29 用户：鱼不许穿过玩家身体、也不许贴着玩家游过去）。
        /// 鱼到这根柱子的距离：比头顶低就是水平距离；比头顶高就是到头顶那一点的距离。
        /// </summary>
        float HeadTop => head.y + 0.12f;
        Vector3 BodyPoint(Vector3 p) => new Vector3(head.x, Mathf.Clamp(p.y, 0f, HeadTop), head.z);
        public float BodyDist(Vector3 p) => Vector3.Distance(p, BodyPoint(p));
        /// <summary>传说在头顶上方：鱼身下沿比头顶再高 30 cm 以上（这一层传说可以从头顶上空绕过去）</summary>
        public bool IsOverHead(SwimState s) => OverHead(s.pos, s);
        bool OverHead(Vector3 p, SwimState s) => s.legend && p.y - s.size * 0.15f > HeadTop + 0.3f;
        /// <summary>离玩家太近（头顶上方那一层的传说除外）</summary>
        bool NearHead(Vector3 p, SwimState s, float need) => BodyDist(p) < need && !OverHead(p, s);
        /// <summary>一段路线会不会从玩家身边擦过（沿线取 9 个点）</summary>
        bool PathNearBody(Vector3 a, Vector3 b, SwimState s, float need) { for (int k = 0; k <= 8; k++) if (NearHead(Vector3.Lerp(a, b, k / 8f), s, need)) return true; return false; }

        public float HeadClear(SwimState s)
        {
            float want = TUNING.headClear + s.size * 0.5f + Mathf.Max(0f, s.size - 0.6f) * 0.35f + (s.legend ? 0.6f : 0f);   // 传说再远 60 cm（11-29 用户：这么大一条，现在太近了）
            // 不超过这条鱼的中心实际能到的范围：ClampSwim 按身长往里收之后，最远那个角离头的 75%（不然大鱼被“离头远点”和“别出房间”两头顶住，
            //   卡着不动 —— 11-28 自查：月鲸中心最远只能到 1.69 m，要求 1.74 m 就一个目标都选不出来）；但不低于原来的基础距离
            var S = L.swim; float m = s.size * 0.5f, far = 0;
            foreach (var x in new[] { S.minX + m, S.maxX - m }) foreach (var z in new[] { S.minZ + m, S.maxZ - m }) far = Mathf.Max(far, new Vector2(x - head.x, z - head.z).magnitude);   // 身体是竖柱子 → 按水平距离算能走多远
            return Mathf.Min(want, Mathf.Max(TUNING.headClear + s.size * 0.5f, far * 0.75f));
        }
        /// <summary>点 p 到线段 ab 的距离</summary>
        static float SegDist(Vector3 a, Vector3 b, Vector3 p) { var ab = b - a; float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f; return Vector3.Distance(a + ab * t, p); }
        /// <summary>传说的展示位：按体型往外放（月鲸 3 m 长，原来摆在 1.6 m 外就是糊在脸上）</summary>
        public Vector3 LegendShowAt(string id)
        {
            var d = L.legendShow - head; d.y = 0; d = d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
            float back = id == "moonwhale" ? 1.0f : id == "thundereel" ? 0.8f : 0.6f;   // 11-29：再往外放一些（用户：太近）
            return L.legendShow + d * back + Vector3.up * (id == "moonwhale" ? 0.25f : 0f);
        }

        bool Crowded(Vector3 c, SwimState s)
        {
            foreach (var u in room)
            {
                if (!fishes.TryGetValue(u, out var f) || f.swim == null || f.swim == s) continue; var o = f.swim; float need = (s.size + o.size) * 0.6f;
                if (Vector3.Distance(c, o.pos) < need || (o.target.HasValue && Vector3.Distance(c, o.target.Value) < need)) return true;
            }
            return false;
        }

        bool BlocksLegend(Vector3 p, float sz)
        {
            var lg = LegendCapsule(); if (!lg.HasValue) return false;
            var toL = lg.Value.c - head; float distL = toL.magnitude; if (distL < 0.3f) return false;
            var v = p - head; float d = v.magnitude; if (d < 0.2f || d > distL) return false;
            return Vector3.Angle(v, toL) * Mathf.Deg2Rad < Mathf.Atan((lg.Value.half + lg.Value.r) / distL) + 4f * Mathf.Deg2Rad + Mathf.Atan(sz * 0.5f / d);
        }

        Vector3 PickSwimTarget(SwimState s)
        {
            var S = L.swim; float need = HeadClear(s); bool big = s.size > 0.9f;
            Vector3 best = default; float bestScore = float.MinValue; bool any = false;
            for (int k = 0; k < 24; k++)
            {
                float yHi = s.legend ? S.maxY + 0.2f : S.maxY;
                float yLo = s.legend ? Mathf.Max(S.minY + 0.3f, HeadTop + 0.2f) : big ? Mathf.Max(S.minY + 0.3f, S.maxY - 0.5f) : S.minY + 0.3f;   // 传说在头顶以上那一层游；大鱼偏高处
                var p = new Vector3(rng.Range(S.minX, S.maxX), rng.Range(yLo, yHi), rng.Range(S.minZ, S.maxZ));
                if (s.legend && k < 12) { float ang0 = rng.Range(0f, 6.28f), r0 = rng.Range(0.2f, 0.9f); p.x = head.x + Mathf.Cos(ang0) * r0; p.z = head.z + Mathf.Sin(ang0) * r0; p.y = yHi; }   // 一半的机会试试头顶正上空
                var c = ClampSwim(p, s);
                if (BlocksLegend(c, s.size)) continue;   // 11-29：传说展示时不选挡在它前面的目标
                if (NearHead(c, s, need + (big ? 0.15f : 0.3f))) continue;   // 按收进房间之后的位置算（原来先判断后收，收完可能又贴回脸前）；传说可以选在头顶上方
                if (L.InsideSwimObstacle(c, s.size * 0.5f + 0.1f, out _)) continue;
                { var dd = c - s.pos; if (Mathf.Abs(dd.y) > 0.6f * new Vector2(dd.x, dd.z).magnitude + 0.1f) continue; }   // 11-28：目标不能在正上 / 正下方（游动坡度限 25°，正上方的目标永远游不到，鱼就原地卡住）
                if (PathNearBody(s.pos, c, s, need)) continue;   // 11-29：所有鱼的路线都不从玩家身边擦过（传说从头顶上空过可以）
                if (big && k < 16 && Crowded(c, s)) continue;   // 11-29 自查：几条传说都爱“又高又远”的同一个角，挤在一起互相顶住不动 → 别选别的鱼占着 / 正要去的地方
                if (!big) return c;
                float score = (OverHead(c, s) ? 2.2f : BodyDist(c)) + rng.Range(0f, 0.8f);   // 大鱼偏爱离玩家远的地方；传说在头顶上空也算好位置（带点随机）
                if (score > bestScore) { bestScore = score; best = c; any = true; }
            }
            if (any) return best;
            if (big)
            {
                // 找不到：沿着离头的那一圈往旁边绕 50°（绕着玩家游，不穿过面前）
                var d = s.pos - head; d.y = 0; float r = Mathf.Max(d.magnitude, need + 0.2f); float ang = Mathf.Atan2(d.z, d.x) + (rng.Next() < 0.5f ? 0.9f : -0.9f);
                return ClampSwim(new Vector3(head.x + Mathf.Cos(ang) * r, s.legend ? S.maxY + 0.1f : Mathf.Clamp(s.pos.y, S.minY + 0.3f, S.maxY), head.z + Mathf.Sin(ang) * r), s);
            }
            return ClampSwim(new Vector3(0f, S.maxY - 0.2f, S.minZ + 0.5f), s);
        }

        bool ShowLegend()
        {
            return rod.showUid.HasValue && fishes.TryGetValue(rod.showUid.Value, out var fi) && FISH_BY_ID[fi.id].legend;
        }

        (Vector3 c, float half, float r)? LegendCapsule()
        {
            if (rod.state != "landing" && rod.state != "show") return null;
            if (!rod.showUid.HasValue || !fishes.TryGetValue(rod.showUid.Value, out var fi)) return null;
            if (!FISH_BY_ID[fi.id].legend) return null;
            float half = ShowSize(FISH_BY_ID[fi.id], fi.len) * 0.5f;
            return (LegendShowAt(fi.id), half * 0.85f, half * (fi.id == "moonwhale" ? 0.5f : 0.38f));   // 11-28 截图自查：原来半径只有身长的 15%，月鲸身子厚、胸鳍长，小鱼会从它胸口穿过去
        }

        public void TickRoom(float dt, List<(bool present, Vector3 pos)> hands = null)
        {
            if (festival) return;   // 满堂祭：房间里的鱼加入鱼群，由表现层带着游（结束后从当时的位置接着游）
            var list = room.Select(u => fishes[u]).ToList();
            foreach (var fi in list)
            {
                var s = fi.swim;
                s.grow = Mathf.Min(1f, s.grow + dt / 1.6f);
                s.retarget -= dt;
                // 卡住检测：1.5 秒里离目标没近 10 cm（被道具、别的鱼挡住）就换一个目标
                s.stuckT += dt;
                if (s.stuckT > 1.5f)
                {
                    bool noProgress = s.target.HasValue && Vector3.Distance(s.pos, s.target.Value) > Vector3.Distance(s.stuckFrom, s.target.Value) - 0.1f;
                    if (noProgress) s.retarget = 0f;
                    if (Vector3.Distance(s.pos, s.stuckFrom) < 0.08f)
                    {
                        // 几乎没动（被墙角 / 别的鱼 / 离头距离顶住）：往房间中间、绕开玩家的方向轻推一下，保证一定游得起来
                        var S1 = L.swim; var c1 = new Vector3((S1.minX + S1.maxX) * 0.5f, (S1.minY + S1.maxY) * 0.5f, (S1.minZ + S1.maxZ) * 0.5f) - s.pos;
                        var aw = s.pos - head; aw.y = 0; var tan = Vector3.Cross(Vector3.up, VNorm(aw)); if (Vector3.Dot(tan, c1) < 0) tan = -tan;
                        s.vel = VNorm(VNorm(c1) * 0.5f + tan) * Mathf.Max(0.12f, s.speed * 0.6f);
                    }
                    s.stuckT = 0f; s.stuckFrom = s.pos;
                }
                if (s.target == null || s.retarget <= 0f || Vector3.Distance(s.pos, s.target.Value) < 0.25f)
                {
                    s.target = PickSwimTarget(s);
                    s.retarget = 5f + rng.Range(0f, 6f);
                }

                float slowTarget = 0f;
                if (hands != null) foreach (var h in hands) if (h.present && Vector3.Distance(h.pos, s.pos) < TUNING.roomSlow + s.size * 0.4f) slowTarget = 1f;
                s.slow += (slowTarget - s.slow) * Mathf.Min(1f, dt * 4f);

                Vector3 want = VNorm(s.target.Value - s.pos) * s.speed * (1f - 0.85f * s.slow);
                Vector3 steer = want - s.vel;

                // 分离：别的鱼
                foreach (var o in list)
                {
                    if (o == fi) continue;
                    Vector3 dv = s.pos - o.swim.pos; float lv = dv.magnitude;
                    float need = (s.size + o.swim.size) * 0.5f + 0.12f;
                    if (lv < need && lv > 1e-4f) steer += dv * ((need - lv) / lv * 2.5f);
                }

                // 头保持距离
                Vector3 dh = s.pos - BodyPoint(s.pos); float lh = dh.magnitude;   // 11-29：离身体（竖柱子）的距离
                float needH = HeadClear(s);
                if (lh < needH + 0.25f && !OverHead(s.pos, s)) steer += VNorm(dh) * ((needH + 0.25f - lh) * 4f);   // 头顶上方的传说不推

                // 传说避让
                var lg = LegendCapsule();
                if (lg.HasValue)
                {
                    float qx = Mathf.Clamp(s.pos.x, lg.Value.c.x - lg.Value.half, lg.Value.c.x + lg.Value.half);
                    Vector3 q = new Vector3(qx, lg.Value.c.y, lg.Value.c.z);
                    Vector3 dd = s.pos - q; float ll = dd.magnitude; float need2 = lg.Value.r + s.size * 0.5f + 0.15f;
                    if (ll < need2)
                    {
                        steer += (ll > 1e-4f ? dd.normalized : Vector3.up) * ((need2 - ll) * 5f);
                        if (ll < need2 * 0.8f) s.pos = q + (ll > 1e-4f ? dd.normalized : Vector3.up) * (need2 * 0.8f);
                    }
                }

                // 11-29：传说在面前展示时，别挡在玩家眼睛和它之间 —— 按“视角”判断：从眼睛看过去，鱼落在传说占据的那一圈视角里（传说的角半径 + 这条鱼的角半径 + 4°）
                //   并且比传说近，就往两侧横着让（不往上推：往上会停在传说背上那一圈，照样挡着）；游动目标落在这圈里也马上换一个
                if (lg.HasValue)
                {
                    var toL = lg.Value.c - head; float distL = toL.magnitude;
                    if (distL > 0.3f)
                    {
                        var dirL = toL / distL; float coneL = Mathf.Atan((lg.Value.half + lg.Value.r) / distL) + 4f * Mathf.Deg2Rad;
                        bool InCone(Vector3 p, float sz) { var v = p - head; float d = v.magnitude; if (d < 0.2f || d > distL) return false; return Vector3.Angle(v, dirL) * Mathf.Deg2Rad < coneL + Mathf.Atan(sz * 0.5f / d); }
                        var vf = s.pos - head; float dF = vf.magnitude;
                        if (InCone(s.pos, s.size))
                        {
                            var lat = vf - dirL * Vector3.Dot(vf, dirL); lat.y *= 0.3f;   // 主要横着让
                            if (lat.sqrMagnitude < 1e-6f) lat = Vector3.Cross(Vector3.up, dirL) * (s.vel.x >= 0 ? 1f : -1f);
                            float over = coneL + Mathf.Atan(s.size * 0.5f / Mathf.Max(dF, 0.2f)) - Vector3.Angle(vf, dirL) * Mathf.Deg2Rad;
                            steer += VNorm(lat) * (over * dF * 6f + 0.3f);
                            if (s.target.HasValue && InCone(s.target.Value, s.size)) s.retarget = 0f;
                        }
                        else if (s.target.HasValue && InCone(s.target.Value, s.size)) s.retarget = 0f;
                    }
                }

                // 11-29：离地面远一点 —— 鱼身下沿离最低高度不到 20 cm 就往上抬
                { float low = L.swim.minY + s.size * 0.2f; if (s.pos.y < low + 0.2f) steer += Vector3.up * ((low + 0.2f - s.pos.y) * 3f); }

                // 虚拟物体推开
                if (L.InsideSwimObstacle(s.pos, s.size * 0.5f + 0.08f, out var ob))
                {
                    Vector3 c = new Vector3((ob.minX + ob.maxX) / 2f, (ob.minY + ob.maxY) / 2f, (ob.minZ + ob.maxZ) / 2f);
                    Vector3 away = s.pos - c; away.y = Mathf.Max(away.y, 0.3f);
                    steer += VNorm(away) * 0.8f;
                }

                Vector3 nv = s.vel + steer * Mathf.Min(1f, dt * 1.6f);
                // 11-27 用户：空中的鱼转弯别僵 → 鱼不会横着滑、不会原地掉头：速度方向每秒最多转 60°，上下最多抬 / 低 25°（真鱼是顺着身子划弧线转弯）
                float nsp = nv.magnitude, osp = s.vel.magnitude;
                if (osp > 1e-4f && nsp > 1e-5f)
                {
                    var want2 = nv / nsp;
                    // 要掉头（夹角 > 120°）时往远离玩家的一侧拐（绕着玩家外圈掉头）：不然转弯路线经过“朝墙 / 朝玩家”的方向，那份速度被约束吃掉，弯永远转不完（11-28 月鲸贴墙爬）
                    if (Vector3.Dot(s.vel / osp, want2) < -0.5f) { var sideD = Vector3.Cross(Vector3.up, s.vel / osp); var away = s.pos - head; away.y = 0; if (Vector3.Dot(sideD, away) < 0) sideD = -sideD; want2 = VNorm(want2 + VNorm(sideD) * 1.2f); if (want2 == Vector3.zero) want2 = VNorm(sideD); }
                    nv = Vector3.RotateTowards(s.vel / osp, want2, Mathf.Lerp(150f, 60f, osp / 0.15f) * Mathf.Deg2Rad * dt, 0f) * nsp;
                }   // 游得慢时能拧得快一点（真鱼慢下来能原地拧身），游得快时每秒最多 60°   // 11-28 用户：鱼转身不能一下子掉头 → 慢下来时也照样限速转（原来速度 < 3 cm/s 就不限，手伸近鱼减速时会一下子翻过去）
                if (osp > 1e-4f && nv.magnitude < 0.04f) nv = (nv.sqrMagnitude > 1e-8f ? nv.normalized : s.vel / osp) * 0.04f;   // 留一点往前游的速度：方向一直有，不会原地打转
                float hz = new Vector2(nv.x, nv.z).magnitude; nv.y = Mathf.Clamp(nv.y, -hz * 0.47f, hz * 0.47f);
                s.vel = nv;
                float sp = s.vel.magnitude;
                float maxSp = s.speed * 1.4f * (1f - 0.8f * s.slow) + 0.02f;
                if (sp > maxSp) s.vel = s.vel * (maxSp / sp);
                var free = s.pos + s.vel * dt; s.pos = ClampSwim(free, s);
                // 11-28 自查：碰到房间边界时，速度里朝墙的那一份去掉、大小不变（顺着墙滑）—— 不然“离头远点”的推力正好朝墙，鱼一直往墙里顶、原地不动
                float sp0 = s.vel.magnitude; if (Mathf.Abs(free.x - s.pos.x) > 1e-5f) s.vel.x = 0f; if (Mathf.Abs(free.y - s.pos.y) > 1e-5f) s.vel.y = 0f; if (Mathf.Abs(free.z - s.pos.z) > 1e-5f) s.vel.z = 0f; if (s.vel.sqrMagnitude > 1e-8f) s.vel = s.vel.normalized * sp0;   // 去掉朝墙的那份、速度大小不变（顺着墙滑）

                // 硬约束：不重叠
                foreach (var o in list)
                {
                    if (o == fi) continue;
                    Vector3 dv = s.pos - o.swim.pos; float lv = dv.magnitude;
                    float minD = (s.size + o.swim.size) * 0.3f + 0.08f;
                    if (lv < minD && lv > 1e-4f) { s.pos += dv * ((minD - lv) / lv * 0.5f); var nf = dv / lv; float vin3 = Vector3.Dot(s.vel, nf); if (vin3 < 0f) { float sp3 = s.vel.magnitude; s.vel -= nf * vin3; if (s.vel.sqrMagnitude > 1e-8f) s.vel = s.vel.normalized * sp3; } }   // 顶着别的鱼时顺着它滑开
                }
                s.pos = ClampSwim(s.pos, s);

                // 硬约束：不钻进虚拟物体（屋台、石灯笼……）—— 碰进去就从最近的一面（不往下）推出去
                if (L.InsideSwimObstacle(s.pos, s.size * 0.3f, out var hob))
                {
                    float pad = s.size * 0.3f + 0.01f;
                    float up = hob.maxY + pad - s.pos.y, xn = s.pos.x - (hob.minX - pad), xp = hob.maxX + pad - s.pos.x, zn = s.pos.z - (hob.minZ - pad), zp = hob.maxZ + pad - s.pos.z;
                    float m = Mathf.Min(up, Mathf.Min(Mathf.Min(xn, xp), Mathf.Min(zn, zp)));
                    Vector3 on = m == up ? Vector3.up : m == xn ? Vector3.left : m == xp ? Vector3.right : m == zn ? Vector3.back : Vector3.forward;
                    if (m == up) s.pos.y += up; else if (m == xn) s.pos.x -= xn; else if (m == xp) s.pos.x += xp; else if (m == zn) s.pos.z -= zn; else s.pos.z += zp;
                    float vin2 = Vector3.Dot(s.vel, on); if (vin2 < 0f) { float sp2 = s.vel.magnitude; s.vel -= on * vin2; if (s.vel.sqrMagnitude > 1e-8f) s.vel = s.vel.normalized * sp2; }   // 朝道具里的那份速度去掉、大小不变（顺着表面滑开，不会顶着不动）
                    s.pos = ClampSwim(s.pos, s);
                }

                // 头安全距离
                var bp2 = BodyPoint(s.pos); Vector3 dh2 = s.pos - bp2; float lh2 = dh2.magnitude;
                if (lh2 < needH && !OverHead(s.pos, s)) { s.pos = ClampSwim(bp2 + (lh2 > 1e-4f ? dh2 / lh2 : Vector3.forward) * needH, s); if (s.legend && BodyDist(s.pos) < needH - 1e-3f) { s.pos.y = L.swim.maxY + 0.2f; s.pos = ClampSwim(s.pos, s); }   /* 推到房间边上还不够远（房间小）→ 传说抬到头顶上空那一层 */ var nh = VNorm(dh2); float vin = Vector3.Dot(s.vel, nh); if (vin < 0f) { float sp1 = s.vel.magnitude; s.vel -= nh * vin; if (s.vel.sqrMagnitude > 1e-8f) s.vel = s.vel.normalized * sp1; } }   // 顶在“离头距离”球面上：同样顺着球面滑
            }
        }

        static Vector3 VNorm(Vector3 v)
        {
            float l = v.magnitude;
            return l > 1e-4f ? v / l : Vector3.zero;
        }

        // ─────── 商店 ───────
        public int? ShopPrice(string item)
        {
            var it = Array.Find(SHOP, s => s.id == item);
            if (it == null) return null;
            if (it.kind == "lineLen") return invLen < 3 ? LINE_LEN_PRICE[invLen + 1] : (int?)null;
            if (it.kind == "lineStr") return invStr < 3 ? LINE_STR_PRICE[invStr + 1] : (int?)null;
            if (it.kind == "lamp") return !invLamp ? it.price : (int?)null;
            if (it.kind == "float") return !invFloat ? it.price : (int?)null;
            if (it.kind == "bait") return BAITS[it.bait].price;
            return null;
        }

        public bool Buy(string item)
        {
            var price = ShopPrice(item);
            if (!price.HasValue) { Emit("buyFail", new(){{"item",item},{"why","soldOut"}}); return false; }
            if (coins < price.Value) { Emit("buyFail", new(){{"item",item},{"why","coins"}}); return false; }
            var it = Array.Find(SHOP, s => s.id == item);
            coins -= price.Value;
            var undo = new UndoBuy { item=item, price=price.Value, t=time };
            if (it.kind == "lineLen") { invLen += 1; undo.undo = () => invLen -= 1; }
            else if (it.kind == "lineStr") { invStr += 1; undo.undo = () => invStr -= 1; }
            else if (it.kind == "lamp") { invLamp = true; undo.undo = () => invLamp = false; }
            else if (it.kind == "float") { invFloat = true; undo.undo = () => invFloat = false; }
            else if (it.kind == "bait") { int n = BAITS[it.bait].pack; InvBait(it.bait, n); undo.undo = () => InvBait(it.bait, -n); }
            lastBuy = undo;
            Emit("bought", new(){{"item",item},{"price",price.Value}});
            return true;
        }

        public bool Refund(string item)
        {
            var u = lastBuy;
            if (u == null || u.item != item || time - u.t > 6f) return false;
            var it = Array.Find(SHOP, s => s.id == item);
            if (it.kind == "bait" && BaitCount(it.bait) < BAITS[it.bait].pack) return false;
            u.undo?.Invoke(); coins += u.price; lastBuy = null;
            Emit("refund", new(){{"item",item}});
            return true;
        }

        // ─────── 提示 ───────
        void Hint(string k) { if (hints.Contains(k)) return; hints.Add(k); Emit("hint", new(){{"key",k}}); }

        // ─────── 每帧 ───────
        public void SetHead(Vector3 p) { head = p; }

        public void Tick(float dt, List<(bool present, Vector3 pos)> hands = null)
        {
            time += dt; phaseT += dt;
            if (phase == "intro" && phaseT > 7f) { StartDay(); Hint("bait"); }
            if (phase == "dayEnd" && phaseT > 12f) NextDay();
            if (phase == "play")
            {
                if (ClockRunning)
                {
                    dayT += dt;
                    if (dayT >= TIME_LEN * 4f) { dayT = TIME_LEN * 4f; if (!dawnWait) { dawnWait = true; Emit("dawnWait"); } }
                }
                // 11-27 用户：别在玩家钓鱼时弹结算 → 天亮的时刻到了，先等手头这竿收完（鱼竿空着、手里没东西）再进结算；
                // 进结算前先有“时钟走一圈”的过程（表现层 2.4 秒），这段时间内不能再抛竿
                if (dawnWait && rod.visitor == null && (rod.state == "sinking" || rod.state == "stopped")) { dawnReelT += dt; if (dawnReelT > 1.5f) { dawnReelT = 0; Retrieve(); Emit("dawnReel"); } }   // 线在水里、没鱼咬：天亮了慢慢自己收回来（有鱼在咬就等它）
                else dawnReelT = 0;
                if (dawnWait && rod.state == "empty" && !Busy) { dawnT += dt; if (dawnT >= DawnLead) { dawnWait = false; dawnT = 0; EndDay(); } }
                else dawnT = 0;
                TickRod(dt);
                TickWeather(dt);
            }
            TickRoom(dt, hands);
        }

        void TickRod(float dt)
        {
            var R = rod; R.t += dt;
            if (R.state == "sinking")
            {
                R.depth += (4f + 0.14f * R.depth) * dt;  // sinkBase + sinkK × depth（原型是这个公式）
                if (R.depth >= R.target) { R.depth = R.target; R.state = "stopped"; R.lastRoll = 0f; Emit("stop", new(){{"depth",R.depth},{"max",R.limited}}); }
            }
            else if (R.state == "stopped")
            {
                if (R.visitor == null) { R.lastRoll += dt; if (R.lastRoll >= (InTut ? 1.2f : PACE.biteRoll)) { R.lastRoll = 0f; if (InTut && Roll == null) TutRoll(); else (Roll ?? DefaultRoll)(); } }
                TickVisitor(dt);
            }
            else if (R.state == "bite") TickVisitor(dt);
            else if (R.state == "reeling")
            {
                R.depth = Mathf.Max(0f, R.reelFrom * (1f - R.t / PACE.reelUp));
                if (R.t >= PACE.reelUp) { R.depth = 0f; R.state = "empty"; if (R.bait != null) ReturnBait(R.bait); R.bait = null; R.at = null; Emit("reeled"); }
            }
            else if (R.state == "landing")
            {
                if (R.t >= (ShowLegend() ? LegendLandT : PACE.landing)) { R.state = "show"; R.t = 0f; Emit("show", new(){{"uid",R.showUid}}); }
            }
            else if (R.state == "show")
            {
                FishInstance fi = null;
                if (rod.showUid.HasValue) fishes.TryGetValue(rod.showUid.Value, out fi);
                float extra = fi != null && FISH_BY_ID[fi.id].legend ? 4f : 0f;
                if (R.t >= (PACE.showAuto + extra) * (InTut ? 3f : 1f))   // 教学时多等等玩家自己放
                {
                    int uid = R.showUid.Value; R.state = "empty"; R.showUid = null;
                    fi.where = "hand";
                    PutFish(uid, "basket", L.show);
                }
            }
        }

        void TickWeather(float dt)
        {
            flash = Mathf.Max(0f, flash - dt * 3f);
            if (weather != "thunder") return;
            nextThunder -= dt;
            if (nextThunder <= 0f)
            {
                nextThunder = rng.Range(10f, 22f);
                flash = 1f;
                Emit("thunder", new(){{"double",rng.Next()<0.4f}});
            }
        }

        // ── 供测试使用的公共辅助接口 ──

        /// <summary>position 是否在某个障碍物内（返回该障碍物，否则 null）</summary>
        public Obstacle? InsideObstacle(Vector3 pos, float margin = 0f)
        {
            if (L.InsideSwimObstacle(pos, margin, out var ob)) return ob;
            return null;
        }

        /// <summary>头部安全距离（供 boid 和测试用）</summary>
        public float HeadClearPublic(SwimState s) => HeadClear(s);
    }
}
