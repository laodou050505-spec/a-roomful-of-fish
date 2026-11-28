// 第一天玩中学（11-26 用户：开始时候的玩中学教程要做好）
// 一条龙：捏饵 → 伸到池子上方松手 → 手放下等 → 浮漂沉了捏一下往回带 → 一直捏着收线（线红了停手 / 往前送，喘气时可歇）→ 捏住鱼放进鱼篓。
// 规则：这一步做完才走下一步（不会过几秒就自己消失）；失手退回去重来（again = true，纸签换成“再来一次”的口气）。
// 教学期间 Game 里有几处宽限（第一条鱼很快咬钩、咬钩窗口长、没提住一定回来、线不会断、时钟不走），见 Game.InTut。
// 教完记在存档 hints 里（"tut"），老存档已经钓过鱼的直接跳过。纯逻辑，不碰场景；Interaction.Update 每帧调 Tick。
using System.Linq;

namespace AbyssAngler
{
    public class Tutorial
    {
        public static readonly string[] STEPS = { "bait", "cast", "wait", "hookset", "fight", "choose", "sell", "shop", "again", "deliver" };   // 11-27 用户：卖鱼、买东西等所有系统前面都要有强制的玩中学
        float coins0; Game.UndoBuy buy0; int orders0;
        readonly Game g; readonly Interaction it;
        public bool again;        // 这一步是失手后重来的
        public float stepT;       // 在这一步待了多久（示范手：玩家愣着才出来）
        public int changes;       // 步骤变过几次（表现层用来判断“换步了”）
        public Tutorial(Game game, Interaction inter) { g = game; it = inter; }

        public string Step => g.tut;
        public bool Active => g.tut != "done" && g.phase == "play";
        public int Index => System.Array.IndexOf(STEPS, g.tut);

        /// <summary>fight 这一步里的小步：reel 收线 / give 线红了 / breath 喘气</summary>
        public string Sub
        {
            get
            {
                var F = g.rod.fight; if (g.tut != "fight" || F == null) return "reel";
                if (F.state == "breath") return "breath";
                if (F.state == "run" || F.warn) return "give";
                return "reel";
            }
        }

        /// <summary>当前纸签上的那一句（中文原文，Loc.T 翻译）</summary>
        public string Text => g.tut switch
        {
            "bait" => again ? "饵回到盒里了，再捏一个" : "捏起一个饵",
            "cast" => "手伸到池子上方，松开",
            "wait" => again ? "没提住，它还会回来，等下一次往下沉" : "手放下，等浮漂往下一沉",
            "hookset" => "沉了！在面前捏一下，往回一带",
            "fight" => Sub switch { "give" => "线红了！停手，或者往池子那边送一送", "breath" => "它累了，可以松手歇一下", _ => "一直捏着，往回拉" },
            "choose" => "捏住鱼，放进鱼篓",
            "sell" => "从鱼篓里捏出一条鱼，放到秤上 —— 换成铜钱",
            "shop" => "货架上捏一件东西（比如虾饵），拿下来就买好了",   // 11-28：过关条件是“买任意一件”，提示原来写死虾饵
            "again" => again ? "它没进订单箱 —— 再钓一条，放进订单箱才算交差" : "告示板上有今日委托：再钓一条它要的鱼",
            "deliver" => again ? "它在鱼篓里 —— 捏出来，放进订单箱" : "把这条鱼放进订单箱，交差",
            _ => null
        };

        // ── 教完以后：每个功能都介绍一遍（11-27 用户：交互都要有提示和教程，不然玩家不知道这个东西存在）──
        // 一次介绍一个：引路锦鲤游过去 + 纸签（+ 示范手点一下），玩家用过一次就不再提；没理它 40 秒就先换下一个，过两分钟再回来。
        // 只在手头没事时介绍（鱼竿空着 / 线在水里等鱼），搏鱼、展示鱼时不打扰；“放进房间”只在手里有鱼展示时介绍。
        public static readonly string[] INTROS = { "orders", "clock", "teru", "room", "book", "cat" };
        public string Intro; float introT; public float stepTIntro => introT; readonly System.Collections.Generic.Dictionary<string, float> introRest = new();
        public string IntroText => Intro switch
        {
            "orders" => "告示板上是今日委托：照着钓，鱼放进订单箱就交差",
            "clock" => "告示板上的钟在走：捏一下，拨到下一个时段",
            "teru" => "晴天娃娃：捏一下，求明天的天气（有的鱼只在某种天气出来）",
            "room" => "在空中松手，鱼就放进房间里游着（养着的鱼会让订单多给钱）",
            "book" => "钓到的鱼都记在图鉴里：捏住书页往左拖，翻页看看",
            "cat" => "想歇会儿或者退出：捏一下猫掌柜",
            _ => null
        };
        void TickIntro(float dt)
        {
            var R = g.rod; bool calm = g.phase == "play" && !g.dawnWait && !g.festival && R.state is "empty" or "sinking" or "stopped";   // 满堂祭时不插功能介绍
            bool showing = R.state == "show";
            if (Intro != null && g.WasUsed(Intro)) { Intro = null; changes++; }
            if (Intro != null) { introT += dt; bool ok = Intro == "room" ? showing : calm; if (!ok || introT > 40f) { introRest[Intro] = g.time + 120f; Intro = null; changes++; } return; }
            foreach (var k in INTROS)
            {
                if (g.WasUsed(k) || (introRest.TryGetValue(k, out var until) && g.time < until)) continue;
                if (k == "room" ? !showing : !calm) continue;
                if (k == "book" && g.dex.Count < 2) continue;   // 图鉴：有两种鱼以后再介绍
                Intro = k; introT = 0; changes++; break;
            }
        }

        public void Tick(float dt)
        {
            if (g.tut == "done") { TickIntro(dt); return; }
            if (!Active) return;
            stepT += dt;
            var R = g.rod; bool holdBait = it.hands.Any(h => h.state == "bait");
            bool lineOut = R.state is "sinking" or "stopped";
            switch (g.tut)
            {
                case "bait":
                    if (holdBait) Go("cast");
                    else if (lineOut) Go("wait");
                    break;
                case "cast":
                    if (lineOut) Go("wait");
                    else if (!holdBait && R.state == "empty") Go("bait", true);   // 没抛进池子，饵回盒里了
                    break;
                case "wait":
                    if (R.state == "bite") Go("hookset");
                    else if (R.state == "fight") Go("fight");
                    else if (R.state is "empty" or "reeling" && !holdBait) Go("bait", true);   // 自己把钩提上来了
                    break;
                case "hookset":
                    if (R.state == "fight") Go("fight");
                    else if (lineOut) Go("wait", true);   // 没提住
                    else if (R.state is "empty" or "reeling") Go("bait", true);
                    break;
                case "fight":
                    if (R.state is "landing" or "show") Go("choose");
                    else if (R.state == "empty") Go("bait", true);
                    break;
                case "choose":
                    if (R.state is not ("landing" or "show") && !it.hands.Any(h => h.state == "fish")) { coins0 = g.total.coins; Go(g.basket.Count > 0 ? "sell" : "shop"); }   // 鱼放下了才算（捏在手里还不算）；放生了没鱼可卖就直接教买东西
                    break;
                case "sell":
                    if (g.total.coins > coins0) { buy0 = g.lastBuy; Go("shop"); }
                    else if (g.basket.Count == 0 && !it.hands.Any(h => h.state == "fish")) { buy0 = g.lastBuy; Go("shop"); }   // 鱼篓空了（放生了）：跳过
                    break;
                case "shop":
                    if (g.lastBuy != null && g.lastBuy != buy0) { orders0 = g.total.orders; Go("again"); }
                    break;
                case "again":
                    if (R.state is "landing" or "show") Go("deliver");
                    break;
                case "deliver":
                    if (g.total.orders > orders0) { g.FinishTutorial(); changes++; stepT = 0; again = false; }
                    else if (R.state is not ("landing" or "show") && !it.hands.Any(h => h.state == "fish"))
                    {
                        // 11-28：委托要的鱼放进了鱼篓 → 留在这一步，提示从鱼篓里拿出来（原来一律说“这条不是委托要的”，不对）；真的没了（卖了 / 放进房间）才再钓一条
                        bool inBasket = g.orders.Any(o => !o.done && g.basket.Any(u => g.OrderMatches(o, g.fishes[u])));
                        if (inBasket) { if (!again) { again = true; changes++; } }
                        else Go("again", true);
                    }
                    break;
            }
        }

        void Go(string step, bool againFlag = false) { g.tut = step; again = againFlag; stepT = 0f; changes++; }
    }
}
