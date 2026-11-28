// 对应原型 interact.js：手势识别层（纯逻辑）
// 输入 HandFrame（表现层约定类型），每帧调用 Update()。
// 手部状态 Hand.state：free / bait / line / fish / item / page
using System;
using System.Collections.Generic;
using UnityEngine;
using static AbyssAngler.Defs;

namespace AbyssAngler
{
    // ── 表现层约定的帧结构 ──

    /// <summary>单手输入（表现层传入）</summary>
    public struct HandIn
    {
        public bool present;
        public bool pinch;
        public Vector3 pos;
    }

    /// <summary>完整帧（bot.Frame() 也用这个格式）</summary>
    public struct HandFrame
    {
        public bool hasHead;
        public Vector3 headPos;
        public bool hasGaze;        // 视线（眼动；没有就是头的朝向）
        public Vector3 gazeDir;
        public HandIn left, right;
    }

    // ── 内部状态类型 ──

    /// <summary>pickTarget 返回：捏到的目标</summary>
    public class PickTarget
    {
        public string kind;        // start / globe / nextDay / bait / line / fish / basketFish / item / page
        public string bait;
        public int uid;
        public string item;
        public bool fromCounter;
    }

    /// <summary>手部持有的数据</summary>
    public class HandData
    {
        public string bait;
        public int uid;
        public string item;
        public bool bought;
        public Vector3 start;
        public Vector3 sp;        // 平滑位置（往回算拉力）
        public float total;
        public float t;
        public float? grace;      // 搏鱼时短暂松手的宽限秒数（null=没在搏）
        public float dx;          // page 拖动量
    }

    /// <summary>手部内部状态</summary>
    public class Hand
    {
        public string side;      // "left" / "right"
        public string state = "free";
        public bool pinch;
        public bool present;
        public float lostT;
        public Vector3 pos;
        public bool frozen;
        public HandData data;
        public PickTarget hover;
        public Vector3? aim;
        /// <summary>这次抓的东西原来在哪（“看着它捏”从远处抓的，手里的东西从这里飞到手上，不瞬移）；近处直接抓 = null</summary>
        public Vector3? grabFrom; public float grabT;
        public Vector3? hoverFar;
        /// <summary>拿着鱼时：现在松手会放到哪（订单箱 / 秤 / 鱼篓提前给反馈）</summary>
        public string dropHover;
    }

    // ── 主类 ──

    public class Interaction
    {
        public Hand left, right;
        public Hand[] hands;
        public bool prompt;
        /// <summary>视线落在哪个能交互的东西上（眼睛看到就给反馈；不影响捏合判定）</summary>
        public PickTarget gaze; float gazeHold; PickTarget gazeCand;
        public readonly Tutorial tutorial;   // 第一天玩中学
        /// <summary>封面上“设置”是否展开（展开时垂下“切换语言”小牌）</summary>
        public bool menuSettings;
        public bool menuCat;   // 猫掌柜菜单开着
        float allLostT;

        public Game g;

        // 读布局
        Layout L => g.L;

        public Interaction(Game game)
        {
            g = game;
            left  = new Hand { side = "left"  };
            right = new Hand { side = "right" };
            hands = new[] { left, right };
            tutorial = new Tutorial(game, this);
        }

        // ── 辅助查询 ──

        static readonly string[] LiveStates = { "sinking", "stopped", "bite", "fight", "reeling" };
        bool LineLive => g.rod.bait != null && System.Array.IndexOf(LiveStates, g.rod.state) >= 0;   // 不每次 new 数组

        static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a; var ap = p - a;
            float L2 = ab.sqrMagnitude; if (L2 < 1e-8f) return Vector3.Distance(p, a);
            float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / L2);
            return Vector3.Distance(p, a + ab * t);
        }

        int FishAt(Vector3 p)
        {
            int best = -1; float bd = float.MaxValue;
            void Test(int uid, Vector3 center, float halfLen)
            {
                var a = center + Vector3.left * halfLen; var b = center + Vector3.right * halfLen;
                float d = Mathf.Min(SegDist(p, a, b), Vector3.Distance(p, center));
                float grab = TUNING.grabFish + Mathf.Min(0.12f, halfLen * 0.3f);
                if (d < grab && d < bd) { bd = d; best = uid; }
            }
            if (g.rod.state == "show" && g.rod.showUid.HasValue)
            {
                g.fishes.TryGetValue(g.rod.showUid.Value, out var sfi);
                if (sfi != null) Test(sfi.uid, g.ShowPos(), g.ShowHalf(sfi));
            }
            foreach (var uid in g.room)
            {
                if (!g.fishes.TryGetValue(uid, out var fi)) continue;
                Test(uid, fi.swim.pos, fi.swim.size * 0.5f);
            }
            return best;
        }

        Vector3 CounterSpot()
        {
            var c = L.counter;
            return new Vector3((c.minX + c.maxX) / 2f + 0.04f, c.h + 0.04f, -0.2f);
        }

        /// <summary>拿着货架上的东西离开了货架（离它的格子 18 cm 以上、而且在货架前面）= 带走了</summary>
        bool OffShelf(Vector3 p, string item)
        {
            int slot = Array.FindIndex(SHOP, x => x.id == item); if (slot < 0) return false;
            return Vector3.Distance(p, L.ShelfSlot(slot)) > 0.18f && p.x > L.counter.minX - 0.02f;
        }
        bool OnCounter(Vector3 p)
        {
            var c = L.counter;
            return p.x > c.minX - 0.05f && p.x < c.maxX + 0.12f &&
                   p.z > c.minZ && p.z < c.maxZ &&
                   p.y > c.h - 0.05f && p.y < c.h + 0.3f;
        }

        Vector3? CastAim(Hand h)
        {
            if (Vector3.Distance(h.pos, L.baitBox.c) < TUNING.baitHome + 0.05f) return null;
            if (L.TryCastPoint(g.head, h.pos, out var r)) return r;
            return null;
        }

        // ── pick target ──

        public PickTarget PickTarget(Vector3 p)
        {
            if (g.phase == "title")
            {
                // 封面四个挂签：离谁最近选谁（挂签之间只隔十几厘米，按最近的判，不按先后）
                var opts = new List<(string k, Vector3 at)> { ("start", L.titleSign), ("settings", L.menuSettings), ("quit", L.menuQuit) };
                if (menuSettings) opts.Add(("globe", L.menuLang));
                string best = null; float bd = 0.11f;
                foreach (var (k, at) in opts) { float d = Vector3.Distance(p, at); if (d < bd) { bd = d; best = k; } }
                return best != null ? new PickTarget { kind = best } : null;
            }
            if (g.festival)   // 11-28 满堂祭：只认最后那张长卷（捏一下收起），别的都不能碰
            {
                if (g.festivalCardAt.HasValue && Vector3.Distance(p, g.festivalCardAt.Value) < 0.32f) return new PickTarget { kind = "festCard" };
                return null;
            }
            if (g.phase == "dayEnd")
            {
                if (Vector3.Distance(p, L.showSign) < 0.25f || Vector3.Distance(p, L.show) < 0.3f)
                    return new PickTarget { kind="nextDay" };
            }
            if (g.phase is "play" or "dayEnd")
            {
                if (menuCat) { string[] ks = { "catBack", "catTitle", "catQuit" }; int bi = -1; float bd0 = 0.09f; for (int i = 0; i < 3; i++) { float dd = Vector3.Distance(p, L.CatMenu(i)); if (dd < bd0) { bd0 = dd; bi = i; } } if (bi >= 0) return new PickTarget { kind = ks[bi] }; }   // 三张里离手最近的那张（9 cm 内），中间没有死区
                if (Vector3.Distance(p, L.CatTouch) < 0.12f) return new PickTarget { kind="cat" };
            }
            if (Vector3.Distance(p, L.globe) < TUNING.grabItem * 1.4f) return new PickTarget { kind="globe" };
            if (g.phase != "play") return null;

            int fish = FishAt(p);
            if (fish >= 0 && g.fishes.TryGetValue(fish, out var showFi) && showFi.where == "show")
                return new PickTarget { kind="fish", uid=fish };

            if (g.rod.state == "bite" || g.rod.state == "fight") return new PickTarget { kind="line" };

            // 饵盒
            PickTarget bb = null; float bd2 = TUNING.grabBait;
            for (int i = 0; i < BAIT_ORDER.Length; i++)
            {
                float d2 = Vector3.Distance(p, L.BaitSlot(i));
                if (d2 < bd2 && g.CanTakeBait(BAIT_ORDER[i])) { bd2 = d2; bb = new PickTarget { kind="bait", bait=BAIT_ORDER[i] }; }
            }
            if (bb != null) return bb;

            if (g.basket.Count > 0 && Vector3.Distance(p, L.basket.c) < L.basket.r + 0.14f)
            {
                // 捏离手最近的那条（看得见的最上面 6 条，各有各的位置）；都不够近就给最新那条
                int n = g.basket.Count, best = n - 1; float bd = 0.09f;
                for (int k = Mathf.Max(0, n - Layout.BasketShown); k < n; k++) { float d = Vector3.Distance(p, L.BasketFishPos(k, n)); if (d < bd) { bd = d; best = k; } }
                return new PickTarget { kind="basketFish", uid=g.basket[best] };
            }

            if (fish >= 0) return new PickTarget { kind="fish", uid=fish };

            // 货架
            PickTarget it = null; float id2 = TUNING.grabItem;
            for (int i = 0; i < SHOP.Length; i++)
            {
                float d2 = Vector3.Distance(p, L.ShelfSlot(i));
                if (d2 < id2 && g.ShopPrice(SHOP[i].id).HasValue) { id2 = d2; it = new PickTarget { kind="item", item=SHOP[i].id }; }
            }
            if (it != null) return it;

            if (g.lastBuy != null && g.time - g.lastBuy.t < 6f && Vector3.Distance(p, CounterSpot()) < 0.12f)
                return new PickTarget { kind="item", item=g.lastBuy.item, fromCounter=true };

            if (Vector3.Distance(p, L.BoardClock) < 0.08f) return new PickTarget { kind="clock" };   // 告示板上的钟：捏一下拨到下一个时段
            if (Vector3.Distance(p, L.TeruBody) < 0.09f) return new PickTarget { kind="teru" };   // 晴天娃娃：捏一下换明天的天气
            if (Vector3.Distance(p, L.book) < 0.16f) return new PickTarget { kind="page" };
            if (LineLive) return new PickTarget { kind="line" };
            return null;
        }

        /// <summary>手里拿着鱼、在 p 松手会放到哪：basket / order / scale / room（拿着鱼的时候每帧也算，箱子 / 秤先给反馈）</summary>
        public string DropTarget(Vector3 p)
        {
            bool near(Vector3 c) => Vector3.Distance(p, c) <= TUNING.snap;
            bool overBasket = new Vector2(p.x - L.basket.c.x, p.z - L.basket.c.z).magnitude < L.basket.r + 0.08f && p.y > L.basket.c.y - 0.05f && p.y < L.basket.c.y + L.basket.h + 0.22f;   // 篓口上方一段柱子都算：在口上方随手一松就进篓
            // 11-28 用户：订单箱判定要大，别让玩家以为扔进去了其实没进 → 箱口上方 45 cm 高、半径 22 cm 的一段柱子都算（秤盘同样处理）
            bool overBox = new Vector2(p.x - L.orderBox.x, p.z - L.orderBox.z).magnitude < 0.22f && p.y > L.orderBox.y - 0.05f && p.y < L.orderBox.y + 0.5f;
            bool overPan = new Vector2(p.x - L.scalePan.x, p.z - L.scalePan.z).magnitude < 0.18f && p.y > L.scalePan.y - 0.08f && p.y < L.scalePan.y + 0.4f;
            // 眼睛看着它、手在 0.4 m 内松手也算（头显里手离柜台远、又看得清箱子时）
            string gazeDrop = DropByGaze(p);
            return (near(L.basket.c) || Vector3.Distance(p, L.basket.c) < L.basket.r + 0.1f || overBasket) ? "basket"
                          : overBox || near(L.orderBox) ? "order"
                          : overPan || near(L.scalePan) ? "scale"
                          : gazeDrop ?? "room";
        }
        Vector3 gazeO, gazeD; bool gazeOn;
        /// <summary>松手时视线正对着哪个放鱼的地方（视线离它中心 15 cm 内、手离它 0.4 m 内）</summary>
        string DropByGaze(Vector3 hand)
        {
            if (!gazeOn) return null;
            string best = null; float bd = 0.15f;
            void Try(string k, Vector3 c) { var v = c - gazeO; float t = Vector3.Dot(v, gazeD); if (t < 0.2f || Vector3.Distance(hand, c) > 0.4f) return; float off = (v - gazeD * t).magnitude; if (off < bd) { bd = off; best = k; } }
            Try("order", L.orderBox + Vector3.up * 0.05f); Try("scale", L.scalePan); Try("basket", L.basket.c + Vector3.up * 0.05f);
            return best;
        }
        public const float GazeReach = 0.42f;
        static readonly HashSet<string> GazeKinds = new() { "festCard", "item", "bait", "basketFish", "fish", "clock", "teru", "cat", "catBack", "catTitle", "catQuit", "globe", "nextDay", "start", "settings", "quit" };
        /// <summary>“看着它捏”能不能抓：这类东西可以、手离它不超过 GazeReach</summary>
        bool GazeOk(PickTarget t, Vector3 hand, out Vector3 at)
        {
            at = default; if (!GazeKinds.Contains(t.kind)) return false;
            var p = TargetPos(t); if (!p.HasValue) return false; at = p.Value;
            return Vector3.Distance(hand, at) < GazeReach;
        }
        /// <summary>拾取目标在世界里的位置（手持物飞过来的起点 / 看着捏的距离判定）</summary>
        public Vector3? TargetPos(PickTarget t)
        {
            switch (t.kind)
            {
                case "item": if (t.fromCounter) return CounterSpot(); for (int i = 0; i < SHOP.Length; i++) if (SHOP[i].id == t.item) return L.ShelfSlot(i); return null;
                case "bait": for (int i = 0; i < BAIT_ORDER.Length; i++) if (BAIT_ORDER[i] == t.bait) return L.BaitSlot(i); return null;
                case "basketFish": { int k = g.basket.IndexOf(t.uid); return k >= 0 ? L.BasketFishPos(k, g.basket.Count) : L.basket.c; }
                case "fish": return g.fishes.TryGetValue(t.uid, out var fi) ? (fi.where == "show" ? g.ShowPos() : fi.swim?.pos) : null;
                case "clock": return L.BoardClock;
                case "teru": return L.TeruBody;
                case "cat": return L.CatTouch;
                case "catBack": return L.CatMenu(0);
                case "catTitle": return L.CatMenu(1);
                case "catQuit": return L.CatMenu(2);
                case "globe": return L.globe;
                case "nextDay": return L.showSign;
                case "start": return L.titleSign;
                case "settings": return L.menuSettings;
                case "quit": return L.menuQuit;
                case "page": return L.book;
                case "festCard": return g.festivalCardAt;
                case "lang": return L.menuLang;
            }
            return null;
        }

        /// <summary>眼睛正看着这个东西</summary>
        public bool Looked(string kind, string id = null, int uid = -1) => gaze != null && gaze.kind == kind && (id == null || gaze.bait == id || gaze.item == id) && (uid < 0 || gaze.uid == uid);
        public static bool Same(PickTarget a, PickTarget b) => a == null ? b == null : b != null && a.kind == b.kind && a.uid == b.uid && a.bait == b.bait && a.item == b.item;

        // ── grab / release ──

        public void Grab(Hand h, PickTarget t)
        {
            if (t == null) return;
            switch (t.kind)
            {
                case "festCard":
                    g.festivalCardAt = null; g.Emit("button"); g.Emit("festCardDone"); break;
                case "start":
                    menuSettings = false; g.Begin(g.HasSave()); g.Emit("button"); break;
                case "settings":
                    menuSettings = !menuSettings; g.Emit("button"); g.Emit(menuSettings ? "settingsOpen" : "settingsClose"); break;
                case "quit":
                    g.Emit("button"); g.Emit("quit"); break;
                case "globe":
                    g.Emit("lang"); break;
                case "cat":
                    menuCat = !menuCat; g.Used("cat"); g.Emit("button"); g.Emit(menuCat ? "catMenuOpen" : "catMenuClose"); break;
                case "catBack":
                    menuCat = false; g.Emit("button"); g.Emit("catMenuClose"); break;
                case "catTitle":
                    menuCat = false; g.Emit("button"); g.ToTitle(); break;
                case "catQuit":
                    menuCat = false; g.Emit("button"); g.Save(); g.Emit("quit"); break;
                case "nextDay":
                    g.NextDay(); g.Emit("button"); break;
                case "bait":
                    if (g.TakeBait(t.bait))
                    {
                        h.state = "bait";
                        h.data = new HandData { bait=t.bait };
                        g.Emit("takeBait", new(){{"bait",t.bait},{"side",h.side}});
                    }
                    break;
                case "line":
                    h.state = "line";
                    h.data = new HandData { start=h.pos, sp=h.pos, total=0f, t=0f, grace=null };
                    g.Emit("grabLine", new(){{"side",h.side}});
                    break;
                case "clock":
                    if (!g.SkipTime()) g.Emit("skipNo");
                    break;
                case "teru":
                    g.WishNext();   // 点一下就换（手不进入“拿着”的状态）
                    break;
                case "fish":
                case "basketFish":
                    if (g.GrabFish(t.uid)) { h.state = "fish"; h.data = new HandData { uid=t.uid }; }
                    break;
                case "item":
                    h.state = "item";
                    h.data = new HandData { item=t.item, bought=t.fromCounter };
                    g.Emit("grabItem", new(){{"item",t.item}});
                    break;
                case "page":
                    h.state = "page";
                    h.data = new HandData { start=h.pos, dx=0f };
                    break;
            }
        }

        public void Release(Hand h)
        {
            var s = h.state; var d = h.data; var p = h.pos;
            h.state = "free"; h.data = null;
            if (s == "bait")
            {
                var aim = Vector3.Distance(p, L.baitBox.c) < TUNING.baitHome ? (Vector3?)null : CastAim(h);
                if (aim.HasValue && g.CanAttach) g.CastBait(d.bait, aim.Value);
                else { g.ReturnBait(d.bait); if (!aim.HasValue && Vector3.Distance(p, L.baitBox.c) >= TUNING.baitHome) g.Emit("castMiss"); }
            }
            else if (s == "line")
            {
                g.LineRelease();
                g.Emit("releaseLine", new(){{"side",h.side}});
            }
            else if (s == "fish")
            {
                string target = DropTarget(p);
                g.PutFish(d.uid, target, p);
            }
            else if (s == "item")
            {
                if (d.bought)
                {
                    int slot = Array.FindIndex(SHOP, x => x.id == d.item);
                    if (slot >= 0 && (Vector3.Distance(p, L.ShelfSlot(slot)) < 0.25f || p.x < L.counter.minX - 0.02f))
                        g.Refund(d.item);
                }
                else if (OnCounter(p) || OffShelf(p, d.item)) { if (!g.Buy(d.item)) g.Emit("itemBack", new(){{"item",d.item}}); }   // 11-27 用户：买东西不直观 → 从货架拿下来带走就是买了（放柜台上也算）；放回货架 = 不买
                else g.Emit("itemBack", new(){{"item",d.item}});
            }
            else if (s == "page")
            {
                if (d.dx > TUNING.pageDrag) { g.bookPage += 1; g.Used("book"); g.Emit("page", new(){{"dir",1}}); }
                else if (d.dx < -TUNING.pageDrag) { g.bookPage = Mathf.Max(0, g.bookPage - 1); g.Emit("page", new(){{"dir",-1}}); }
            }
        }

        // ── 主更新 ──

        public void Update(HandFrame frame, float dt)
        {
            if (frame.hasHead) g.SetHead(frame.headPos);

            bool anyPresent = false, linePinched = false, lineFrozen = false;
            float pull = 0f, give = 0f;
            var at = g.rod.at;

            // 处理每只手
            foreach (var h in hands)
            {
                var hf = h.side == "left" ? frame.left : frame.right;
                if (!hf.present)
                {
                    h.lostT += dt; h.present = false;
                    h.frozen = h.lostT > TUNING.lostFreeze;
                    if (h.state == "line") { linePinched = true; if (h.frozen) lineFrozen = true; }
                    continue;
                }
                anyPresent = true;
                h.present = true; h.lostT = 0f; h.frozen = false;
                h.pos = hf.pos;

                bool down = hf.pinch && !h.pinch;
                bool up   = !hf.pinch && h.pinch;
                h.pinch = hf.pinch;

                // 搏鱼时短暂松手不算（0.3 秒宽限）
                if (h.state == "line")
                {
                    if (up) { h.data.grace = TUNING.releaseGrace; up = false; }
                    if (h.data.grace.HasValue)
                    {
                        if (hf.pinch) h.data.grace = null;
                        else
                        {
                            h.data.grace -= dt;
                            if (h.data.grace <= 0f) { h.data.grace = null; up = true; }
                        }
                    }
                }

                if (h.state != "bait") h.aim = null;
                if (h.state != "fish") h.dropHover = null;

                if (h.state == "free")
                {
                    h.hover = PickTarget(h.pos); h.hoverFar = null;
                    // 11-28 头显加固：看着它、手伸到附近（GazeReach 以内）捏 → 也算抓到它。
                    //   编辑器里鼠标多远都点得到，头显里要真把手伸过去 —— 屋台 / 货架 / 鱼篓在一臂之外时靠这个；手本来就碰得到的照旧按手的位置判
                    if (h.hover == null && gaze != null && GazeOk(gaze, h.pos, out var gp)) { h.hover = gaze; h.hoverFar = gp; }
                    if (down) { h.grabFrom = h.hoverFar; h.grabT = g.time; Grab(h, h.hover); }
                }
                else
                {
                    h.hover = null;
                    if (h.state == "line")
                    {
                        // 手就是竿梢：分解移动为拉/送
                        float k = 1f - Mathf.Exp(-dt / 0.05f);
                        var sp = h.data.sp;
                        var nsp = new Vector3(sp.x + (h.pos.x - sp.x) * k, sp.y + (h.pos.y - sp.y) * k, sp.z + (h.pos.z - sp.z) * k);
                        var refP = at.HasValue ? at.Value : L.holeC;
                        float hx = nsp.x - refP.x, hz = nsp.z - refP.z;
                        float hl = Mathf.Sqrt(hx * hx + hz * hz); if (hl < 1e-4f) hl = 1f;
                        float along = ((nsp.x - sp.x) * hx + (nsp.z - sp.z) * hz) / hl + (nsp.y - sp.y);
                        h.data.sp = nsp;
                        if (h.data.grace == null)
                        {
                            if (along > TUNING.pullDead) { pull += along; h.data.total += along; }
                            else if (along < -TUNING.pullDead) give += -along;
                        }
                        h.data.t += dt;
                        linePinched = true;
                    }
                    else if (h.state == "bait")
                    {
                        h.aim = CastAim(h);
                    }
                    else if (h.state == "fish") h.dropHover = DropTarget(h.pos);
                    else if (h.state == "page")
                    {
                        h.data.dx = h.data.start.z - h.pos.z;   // 原型 z 取反：往左拖（Unity −z）为正 = 下一页，和真书一样
                    }
                    if (up) Release(h);
                }
            }

            // 两只手都不在超 lostFreeze 也冻结
            if (!anyPresent) allLostT += dt; else allLostT = 0f;
            if (allLostT > TUNING.lostFreeze) lineFrozen = true;

            bool holding = left.state != "free" || right.state != "free";
            prompt = (allLostT > TUNING.lostPrompt && g.phase == "play") ||
                     (left.lostT  > TUNING.lostPrompt && left.state  != "free") ||
                     (right.lostT > TUNING.lostPrompt && right.state != "free") ||
                     (holding && allLostT > TUNING.lostPrompt);

            // 把线的输入喂给 Game
            if (g.rod.state == "fight") g.FightInput(dt, linePinched, pull, give, lineFrozen);
            else if (pull > 0f) g.LinePull(pull);

            // 视线：沿视线每 2 cm 取一个点，第一个碰到的能交互的东西（拉线 / 翻书除外）；要停留 0.12 秒才算（扫过去不闪）
            gazeOn = frame.hasGaze && frame.gazeDir.sqrMagnitude > 0.5f; if (gazeOn) { gazeO = frame.headPos; gazeD = frame.gazeDir.normalized; }
            if (frame.hasGaze && frame.gazeDir.sqrMagnitude > 0.5f && g.phase is "play" or "title" or "dayEnd")
            {
                PickTarget hit = null; var o = frame.headPos; var d = frame.gazeDir.normalized;
                for (float s = 0.2f; s < 1.8f && hit == null; s += 0.02f) { var pt = PickTarget(o + d * s); if (pt != null && pt.kind != "line") hit = pt; }
                if (Same(hit, gazeCand)) gazeHold += dt; else { gazeCand = hit; gazeHold = 0; }
                if (gazeHold > 0.12f || hit == null) gaze = gazeCand;
            }
            else gaze = null;
            g.Busy = left.state != "free" || right.state != "free";
            g.Tick(dt, null);
            tutorial.Tick(dt);
        }
    }
}
