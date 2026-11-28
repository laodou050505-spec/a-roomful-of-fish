// 实物化界面：标题木牌（从天花板两根绳垂下）、鱼的木牌（名字 / 长度 / 星级 / 新！印章）、教学纸签、结算木牌、跟丢提示、小纸条。移植自原型 ui.js。
// 所有牌子都有出现 / 收走的过程；文字从 Loc 取；提示步骤过了立刻收起，不挂过时的。
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace AbyssAngler
{
    public class UIView : MonoBehaviour
    {
        AAApp app; Game G => app.game; Interaction It => app.interaction; Layout L => app.game.L;
        Transform title, sign, board; TextMeshPro tMain, tSide, tSub, tHint, tCredit; readonly List<Transform> ropes = new();
        TextMeshPro sName, sSub, sLen, sStars, sNew; Transform sStamp; readonly List<GameObject> starOn = new(), starOff = new(); bool signEn, signLaid; TextMeshPro bHead; readonly List<TextMeshPro> bLines = new();
        SignTag hint, prompt, toast; string hintKey; readonly List<string> hintQ = new(); float hintT, hintK, toastT, titleK = 1, signK, boardK, promptK; int? signUid; bool lang;
        readonly List<(float t, string s, Vector3 p)> later = new();
        const float RoomH = 2.6f;

        class H { public string zh, at; public Func<Game, Interaction, bool> ok; }
        static bool Holding(Interaction it, string s) => it.hands.Any(h => h.state == s);
        static readonly Dictionary<string, H> Hints = new()
        {
            ["bait"] = new H { zh = "捏起一个饵", at = "baitBox", ok = (g, it) => g.rod.state == "empty" && !Holding(it, "bait") },
            ["cast"] = new H { zh = "手伸到池子上方松开，就抛进去了；越往里越深", at = "pond", ok = (g, it) => Holding(it, "bait") },
            ["wait"] = new H { zh = "手可以放下，等浮漂往下一沉", at = "float", ok = (g, it) => g.rod.state is "sinking" or "stopped" },
            ["hookset"] = new H { zh = "浮漂沉了！在面前一捏，往回一带", at = "float", ok = (g, it) => g.rod.state == "bite" },
            ["fight"] = new H { zh = "一直捏着：往回拉收线，手送回去接着拉", at = "float", ok = (g, it) => g.rod.state == "fight" && !(g.rod.fight != null && (g.rod.fight.state == "run" || g.rod.fight.warn)) },
            ["give"] = new H { zh = "线红了！停手，或者往池子那边送一送", at = "float", ok = (g, it) => g.rod.state == "fight" && g.rod.fight != null && (g.rod.fight.state == "run" || g.rod.fight.warn) },
            ["breath"] = new H { zh = "它在喘气，可以松手歇一下", at = "float", ok = (g, it) => g.rod.state == "fight" && g.rod.fight != null && g.rod.fight.state == "breath" },
            ["choose"] = new H { zh = "捏住鱼：放进鱼篓、放上秤，或者在空中松手放生", at = "show", ok = (g, it) => g.rod.state == "show" },
            // 教完以后：第一次碰到才提一句
            ["orders"] = new H { zh = "告示板上是今日委托：照着钓，鱼放进订单箱就交差", at = "board", ok = (g, it) => g.orders.Any(o => !o.done) },
            ["deliver"] = new H { zh = "鱼篓里的鱼能捏出来，放进订单箱交差", at = "orderBox", ok = (g, it) => g.basket.Count > 0 },
            ["sell"] = new H { zh = "用不上的鱼放上秤，就换成铜钱", at = "scale", ok = (g, it) => g.basket.Count > 0 },
            ["shop"] = new H { zh = "货架上的东西捏下来，放到柜台上就买了", at = "shelf", ok = (g, it) => true },
            ["cat"] = new H { zh = "想歇会儿或者退出：捏一下猫掌柜", at = "cat", ok = (g, it) => true },
            ["book"] = new H { zh = "新鱼记进图鉴了：捏住书页往左拖，翻页看看", at = "book", ok = (g, it) => true },
        };
        static readonly Color Ink = new(0.13f, 0.06f, 0.03f), Soft = new(0.3f, 0.17f, 0.09f);

        public void Init(AAApp a)
        {
            app = a; var wood = AA.Mat("sign_wood");
            // 标题牌：一块厚木板，两根绳通到天花板
            title = AA.Node(transform, "TitleSign", L.titleSign); AA.Child(title, "Board", PrimitiveType.Cube, wood, Vector3.zero, new Vector3(0.46f, 0.25f, 0.018f));
            foreach (var s in new[] { -1, 1 }) { float up = RoomH - L.titleSign.y - 0.125f; ropes.Add(AA.Child(title, "Rope", PrimitiveType.Cylinder, AA.Mat("rope"), new Vector3(s * 0.19f, 0.125f + up / 2, 0), new Vector3(0.006f, up / 2, 0.006f)).transform); }
            var z = -0.0105f; tMain = TextKit.Text(title, "", 0.13f, Ink, new Vector3(-0.055f, 0.042f, z), 0.2f, 0.15f, true); tSide = TextKit.Text(title, "", 0.06f, Ink, new Vector3(0.085f, 0.042f, z), 0.08f, 0.15f, true);
            tSub = TextKit.Text(title, "", 0.022f, Soft, new Vector3(0, -0.05f, z), 0.4f, 0.03f); tHint = TextKit.Text(title, "", 0.016f, Soft, new Vector3(0, -0.085f, z), 0.34f, 0.022f); tCredit = TextKit.Text(title, "", 0.0105f, Soft, new Vector3(-0.15f, -0.108f, z), 0.13f, 0.015f);
            // 鱼的名牌：绘马（五边形屋顶形桧木板，程序建模 ab_ema；原点 = 板中心，正面 −z）
            sign = AA.Node(transform, "FishSign");
            if (AA.Model("ab_ema") is { } ep) { var eo = Instantiate(ep, sign); eo.transform.localPosition = Vector3.zero; eo.transform.localRotation = Quaternion.identity; }
            else AA.Child(sign, "Board", PrimitiveType.Cube, wood, Vector3.zero, new Vector3(0.24f, 0.17f, 0.012f));
            sName = TextKit.Text(sign, "", 0.034f, Ink, Vector3.zero, 0.05f, 0.11f, true); sSub = TextKit.Text(sign, "", 0.012f, Soft, Vector3.zero, 0.14f, 0.018f, false, TextAlignmentOptions.Left);
            sLen = TextKit.Text(sign, "", 0.026f, Ink, Vector3.zero, 0.14f, 0.032f, true, TextAlignmentOptions.Left); sStars = TextKit.Text(sign, "", 0.01f, Ink, Vector3.zero, 0.01f, 0.01f); sStars.gameObject.SetActive(false);
            for (int i = 0; i < 5; i++) { starOn.Add(PaperKit.Seal(sign, "dot", 0.015f, Vector3.zero, i * 37)); starOff.Add(PaperKit.Seal(sign, "ring2", 0.015f, Vector3.zero, i * 53)); }
            sStamp = AA.Node(sign, "Stamp"); PaperKit.Seal(sStamp, "square2", 0.04f, Vector3.zero, 0); sNew = TextKit.Text(sStamp, "", 0.02f, new Color(0.80f, 0.16f, 0.10f, 0.92f), new Vector3(0, 0, -0.0002f), 0.03f, 0.03f, true);
            sign.gameObject.SetActive(false);
            // 结算牌
            board = AA.Node(transform, "DayBoard"); AA.Child(board, "Board", PrimitiveType.Cube, wood, Vector3.zero, new Vector3(0.5f, 0.36f, 0.02f)); z = -0.0115f; bHead = TextKit.Text(board, "", 0.045f, Ink, new Vector3(0, 0.125f, z), 0.44f, 0.055f);
            for (int i = 0; i < 5; i++) bLines.Add(TextKit.Text(board, "", i == 4 ? 0.018f : 0.024f, i == 4 ? Soft : Ink, new Vector3(0, 0.07f - i * 0.05f, z), 0.44f, 0.034f)); board.gameObject.SetActive(false);
            hint = SignTag.Paper(transform, "Hint", 0.34f, 0.07f); hint.Show(false); prompt = SignTag.Paper(transform, "Prompt", 0.26f, 0.06f); prompt.Show(false); toast = SignTag.Paper(transform, "Toast", 0.3f, 0.08f);   /* 11-28：20×5.5 → 30×8 cm（字在头显里原来只有约 0.8°，看不清） */ toast.Show(false);
            Relabel();
        }

        void Relabel()
        {
            lang = Loc.IsEn;
            if (Loc.IsEn) { tMain.text = "A Roomful\nof Fish"; tMain.rectTransform.sizeDelta = new Vector2(0.4f, 0.14f); tMain.transform.localPosition = new Vector3(0, 0.042f, -0.0105f); tSide.text = ""; }
            else { tMain.text = "鱼"; tMain.rectTransform.sizeDelta = new Vector2(0.2f, 0.16f); tMain.transform.localPosition = new Vector3(-0.055f, 0.042f, -0.0105f); tSide.text = "满\n堂"; }
            tSub.text = Loc.T("在家里钓深海的鱼"); tHint.text = Loc.T(G.HasSave() ? "捏一下木牌，继续" : "捏一下木牌，开始"); tCredit.text = Loc.T("Tripo XR 出品"); prompt.Set(Loc.T("把手放回视野"));
            if (signUid.HasValue) DrawSign(signUid.Value); if (hintKey != null) hint.Set(Loc.T(Hints[hintKey].zh));
        }
        void DrawSign(int uid)
        {
            if (!G.fishes.TryGetValue(uid, out var fi)) return; signUid = uid; var f = Defs.FISH_BY_ID[fi.id]; bool en = Loc.IsEn;
            if (!signLaid || signEn != en) LayoutSign(en);
            sName.text = en ? Loc.T(f.zh) : string.Join("\n", Loc.T(f.zh).ToCharArray());   // 中文竖排：一字一行
            sSub.text = en ? f.zh : f.en; sLen.text = f.legend ? Loc.T("传说") : Loc.T("{0} 厘米", fi.len);
            for (int i = 0; i < 5; i++) { starOn[i].SetActive(i < fi.stars); starOff[i].SetActive(i >= fi.stars); }
            sStamp.gameObject.SetActive(fi.isNew); sNew.text = en ? "NEW" : "新";
        }
        /// 绘马版式（板 24 × 17 cm，两侧竖边高到 y = +0.04，再往上是屋顶两坡到 +0.085）：字都排在离边 ≥ 1.5 cm 的版心里，不碰屋顶斜边
        void LayoutSign(bool en)
        {
            signEn = en; signLaid = true; const float z = -0.0066f;
            foreach (var t in new[] { sName, sSub, sLen }) { t.font = en ? TextKit.Body : (t == sSub ? TextKit.Body : TextKit.Brush); t.fontStyle = FontStyles.Normal; }
            void Put(TextMeshPro t, float cx, float cy, float w, float h, TextAlignmentOptions al) { t.transform.localPosition = new Vector3(cx, cy, z); t.rectTransform.sizeDelta = new Vector2(w, h); t.alignment = al; }
            float x0 = -0.105f;                                                  // 左版心线
            if (!en)
            {   // 中文：名字毛笔竖排靠右（日式绘马的写法）；左边从上到下：长度、星级、英文名
                Put(sName, 0.072f, -0.02f, 0.05f, 0.11f, TextAlignmentOptions.Top); sName.lineSpacing = -10; sName.fontSizeMax = 0.34f;
                Put(sLen, x0 + 0.07f, -0.008f, 0.14f, 0.032f, TextAlignmentOptions.Left); Put(sSub, x0 + 0.07f, -0.066f, 0.14f, 0.018f, TextAlignmentOptions.Left);
                for (int i = 0; i < 5; i++) foreach (var g in new[] { starOn[i], starOff[i] }) g.transform.localPosition = new Vector3(x0 + 0.0085f + i * 0.021f, -0.04f, z + 0.0002f);
                sStamp.localPosition = new Vector3(-0.074f, 0.026f, z + 0.0001f); sStamp.localRotation = Quaternion.Euler(0, 0, -10);
            }
            else
            {   // 英文：名字横排在最上，下面依次是中文名、长度、星级；NEW 章盖在右上（屋顶斜边以下）
                Put(sName, x0 + 0.1f, 0.016f, 0.2f, 0.034f, TextAlignmentOptions.Left); sName.lineSpacing = 0; sName.fontSizeMax = 0.26f;
                Put(sSub, x0 + 0.1f, -0.008f, 0.2f, 0.018f, TextAlignmentOptions.Left); Put(sLen, x0 + 0.07f, -0.033f, 0.14f, 0.028f, TextAlignmentOptions.Left);
                for (int i = 0; i < 5; i++) foreach (var g in new[] { starOn[i], starOff[i] }) g.transform.localPosition = new Vector3(x0 + 0.0085f + i * 0.021f, -0.062f, z + 0.0002f);
                sStamp.localPosition = new Vector3(0.078f, -0.045f, z + 0.0001f); sStamp.localRotation = Quaternion.Euler(0, 0, 9);
            }
        }
        void DrawBoard(GameEvent e)
        {
            for (int i = 0; i < bLines.Count; i++) bLines[i].text = ""; bool final = e.data.TryGetValue("final", out var fv) && fv is true;
            if (final && e.data["rating"] is Dictionary<string, object> r) { bHead.text = Loc.T("三条传说都钓到了！"); bLines[0].text = Loc.T(r["title"].ToString()); bLines[1].text = $"{Loc.T("收集")} {r["species"]} / 23   ·   {Loc.T("传说巨兽")} {r["legends"]} / 3"; bLines[2].text = $"{Loc.T("总收入")} {Loc.T("{0} 文", r["coins"])}   ·   {Loc.T("用了 {0} 天", e.data["day"])}"; bLines[4].text = Loc.T("捏一下，下一天") + " · " + Loc.T("继续钓"); return; }
            var s = (DayStats)e.data["stats"]; bHead.text = Loc.T("天亮了"); bLines[0].text = Loc.T("第 {0} 天", e.data["day"]); bLines[1].text = $"{Loc.T("今日收入")}  {Loc.T("{0} 文", Mathf.RoundToInt(s.income))}"; bLines[2].text = $"{Loc.T("完成订单")}  {s.orders}";
            var names = string.Join(Loc.IsEn ? ", " : "、", s.newSpecies.Select(id => Loc.T(Defs.FISH_BY_ID[id].zh))); bLines[3].text = $"{Loc.T("新收录")}  {(names.Length > 0 ? names : "—")}"; bLines[4].text = Loc.T("捏一下，下一天");
        }
        float globeLook;
        /// <summary>
        /// 11-28 用户：提示纸签落在水面上看不清 → 所有提示 / 教学纸签都收进“看得清的范围”：方向不变（还是指着那个东西），
        /// 离眼睛最远 0.75 m、最近 0.45 m，往下最多 28°（低头看浮漂时纸签在浮漂上方，不挡浮漂）、往上最多 15°。
        /// </summary>
        public Vector3 Readable(Vector3 p)
        {
            var h = app.cam.transform.position; var d = p - h; float dist = d.magnitude; if (dist < 1e-3f) return p;
            var dir = d / dist; float el = Mathf.Asin(Mathf.Clamp(dir.y, -1, 1)) * Mathf.Rad2Deg, el2 = Mathf.Clamp(el, -28f, 15f);
            if (Mathf.Abs(el2 - el) > 0.01f) { var flat = new Vector3(dir.x, 0, dir.z); flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : app.cam.transform.forward; dir = flat * Mathf.Cos(el2 * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(el2 * Mathf.Deg2Rad); }
            return h + dir * Mathf.Clamp(dist, 0.45f, 0.75f);
        }
        public void Say(string s, Vector3 p) { p = Readable(p); if (toastT > 1.4f) { later.Add((0.7f, s, p)); return; } toast.Set(s); toast.t.position = p; toast.FaceCam(app.cam); toast.Show(true); toastT = 2.4f; }   // 上一条还没看清就排队，不互相盖掉

        public void OnEvent(GameEvent e)
        {
            var fl = G.rod.at ?? L.holeC; var near = new Vector3(fl.x + 0.15f, 0.75f, fl.z - 0.1f); var shop = new Vector3(L.counter.maxX + 0.05f, 1.15f, (L.counter.minZ + L.counter.maxZ) / 2);
            switch (e.type)
            {
                case "show": DrawSign((int)e.data["uid"]); signK = 0; break;
                case "hint": hintQ.Add((string)e.data["key"]); break;
                case "dayEnd": app.dawn.Draw(e); break;   // 11-27：结算改成 DawnView（时钟 + 挂轴），旧木板不再显示
                case "buyFail": { var it = (string)e.data["item"]; var pr = G.ShopPrice(it); Say((string)e.data["why"] == "coins" && pr.HasValue ? Loc.T("铜钱不够（还差 {0} 文）", Mathf.CeilToInt(pr.Value - G.coins)) : Loc.T("已售完"), shop); break; }
                case "refund": Say(Loc.T("放回去了，钱退给你"), shop); break;
                // 11-27 用户：每做完一件事都要告诉玩家结果（不然不知道发生了什么、这个东西有什么用）
                case "bought": Say(BoughtText((string)e.data["item"]), shop); break;
                case "sold": if (!(e.data["auto"] is bool au && au)) Say(Loc.T("卖了 {0} 文", e.data["coins"]), L.scalePan + Vector3.up * 0.22f); else Say(Loc.T("鱼篓和房间都满了，自动卖了 {0} 文", e.data["coins"]), L.scalePan + Vector3.up * 0.22f); break;
                case "orderDone": { var pay = e.data["pay"]; var it = e.data["item"] as string; Say(it != null ? Loc.T("交差！+{0} 文，送你 {1}", pay, Loc.T(Defs.BAITS[it].zh)) : Loc.T("交差！+{0} 文", pay), L.orderBox + Vector3.up * 0.25f); break; }
                case "orderProgress": Say(Loc.T("收下了，还差几条"), L.orderBox + Vector3.up * 0.25f); break;
                case "toRoom": Say(e.data.TryGetValue("why", out var tw) && tw as string == "basketFull" ? Loc.T("鱼篓满了，它游进房间里了") : Loc.T("它在房间里游起来了"), L.show + Vector3.up * 0.1f); break;
                case "stop": if (e.data.TryGetValue("max", out var mx) && mx is true && !G.InTut && PlayerPrefs.GetInt("aa.hint.lineMax", 0) == 0) { PlayerPrefs.SetInt("aa.hint.lineMax", 1); PlayerPrefs.Save(); } else break; Say(Loc.T("线只放到 {0} 米就到头了 —— 换长线能钓更深的鱼", Mathf.RoundToInt(G.LineLen)), (G.rod.at ?? L.holeC) + Vector3.up * 0.25f); break;   // 11-28：线不够长，抛出去后也要说（拿着饵时的落点签只有瞄的时候看得到）
                case "wish": Say(Loc.T("求好了：明天{0}", Loc.T(WeatherWord((string)e.data["weather"]))), L.TeruBody + new Vector3(0.1f, -0.22f, 0.05f)); break;
                case "skip": Say(Loc.T("拨到{0}了", Loc.T(TimeWord((string)e.data["time"]))), L.BoardClock + new Vector3(0.12f, -0.08f, 0)); break;
                case "quit": if (G.phase != "title") Say(Loc.T("存好了，下次见"), L.CatMenu(2) + new Vector3(0.12f, -0.12f, 0)); break;   // 从猫掌柜退出：先告诉玩家存好了，1.6 秒后再退
                case "skipNo": Say(Loc.T(G.InTut ? "先把这一步做完，再拨钟" : "天快亮了，拨不动了"), L.BoardClock + new Vector3(0.12f, -0.08f, 0)); break;
                case "dawnReel": Say(Loc.T("天快亮了，收线"), near); break;
                case "toBasket": { var why = e.data["why"] as string; Say(why == "roomFull" ? Loc.T("房间满了，放进鱼篓") : why == "noOrder" ? Loc.T("订单不要它，放回鱼篓") : Loc.T("放进鱼篓了（{0} / 16）", G.basket.Count), L.basket.c + Vector3.up * 0.3f); break; }
                case "broke": Say(Loc.T("线断了"), near); break;
                case "miss": Say(Loc.T((bool)e.data["back"] ? "又回来了" : "跑了"), near); break;
                case "fight_phase": Say(Loc.T("第 {0} 段", Convert.ToInt32(e.data["phase"]) + 1), new Vector3(fl.x - 0.18f, 0.8f, fl.z)); break;
                case "gift": later.Add((1.5f, Loc.T("猫掌柜送你 {0} ×{1}", Loc.T(Defs.BAITS[(string)e.data["bait"]].zh), e.data["n"]), L.baitBox.c + Vector3.up * 0.2f)); break;
                case "castMiss": Say(Loc.T("往池子那边松手"), new Vector3(L.holeC.x, 0.7f, L.holeC.z - 0.3f)); break;
            }
        }

        static string WeatherWord(string w) => w switch { "rain" => "雨", "thunder" => "雷雨", "fog" => "雾", _ => "晴" };
        static string TimeWord(string w) => w switch { "noon" => "午", "dusk" => "黄昏", "night" => "夜", _ => "晨" };
        string BoughtText(string id)
        {
            var it = System.Array.Find(Defs.SHOP, s => s.id == id); if (it == null) return Loc.T("买好了");
            return it.kind switch
            {
                "bait" => Loc.T("{0} ×{1} 放进饵盒了", Loc.T(Defs.BAITS[it.bait].zh), Defs.BAITS[it.bait].pack),
                "lineLen" => Loc.T("线换长了：能抛到更深的地方"),
                "lineStr" => Loc.T("线换结实了：大鱼也拉得住"),
                "lamp" => Loc.T("买了夜灯：夜里看得更远"),
                "float" => Loc.T("换上好运浮漂：稀有的鱼更爱来"),
                _ => Loc.T("买好了")
            };
        }
        void Face(Transform t) { var d = t.position - app.cam.transform.position; if (d.sqrMagnitude > 1e-6f) t.rotation = Quaternion.LookRotation(d, Vector3.up); }

        public void Tick(float dt)
        {
            // 11-28：地球仪能换语言，但原来没人告诉玩家 → 第一次看着它（0.8 秒）提示一次，教过就不再提示（存档记着）
            if (G.phase == "play" && !G.InTut && app.interaction.Looked("globe")) { globeLook += dt; if (globeLook > 0.8f && PlayerPrefs.GetInt("aa.hint.globe", 0) == 0) { PlayerPrefs.SetInt("aa.hint.globe", 1); PlayerPrefs.Save(); Say(Loc.T("地球仪：捏一下，中文 / English 切换"), L.globe + new Vector3(0.12f, 0.2f, 0)); } } else globeLook = 0;
            if (lang != Loc.IsEn) Relabel();
            for (int i = later.Count - 1; i >= 0; i--) { var l = later[i]; l.t -= dt; later[i] = l; if (l.t <= 0) { Say(l.s, l.p); later.RemoveAt(i); } }
            // 标题牌：开局后往上收走（绳子一起进天花板）
            titleK = 0; title.gameObject.SetActive(false); title.position = new Vector3(L.titleSign.x, L.titleSign.y + (1 - titleK) * (RoomH - L.titleSign.y), L.titleSign.z);   // 11-26 封面改成 CoverView（浮在房间里的立体开始界面），旧标题牌不再显示
            var flat = title.position - app.cam.transform.position; flat.y = 0; title.rotation = Quaternion.LookRotation(flat.sqrMagnitude > 0.001f ? flat : Vector3.forward) * Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 0.8f) * 0.9f);
            // 鱼牌：展示时从下面升起，拿走后落下
            signK = AA.Damp(signK, G.rod.state == "show" ? 1 : 0, 4, dt); sign.gameObject.SetActive(signK > 0.02f); bool leg = signUid.HasValue && G.fishes.TryGetValue(signUid.Value, out var sf) && Defs.FISH_BY_ID[sf.id].legend;
            var sp = leg ? new Vector3(0.55f, L.headY - 0.05f, 0.9f) : L.showSign; sign.position = sp + Vector3.down * ((1 - signK) * 0.25f); Face(sign); sign.Rotate(0, 0, Mathf.Sin(Time.time) * 0.6f);
            // 教学纸签：第一天玩中学期间由 Tutorial 管（做完这一步才换句话，不会自己消失；换句话时先收起再挂上）；教完后是一次性的情境提示（最多挂 9 秒）
            var tu = It.tutorial;
            if (tu.Active || tu.Intro != null || (hintKey != null && hintKey.StartsWith("tut:")))
            {
                hintQ.RemoveAll(k => System.Array.IndexOf(Tutorial.STEPS, k) >= 0 || k is "give" or "breath");   // 教学期间旧的“每步一条”提示不排队（教完那一刻发出的情境提示要留着）
                string text = tu.Active ? tu.Text : tu.IntroText;
                string key = text != null ? "tut:" + text : null;
                if (hintKey != key)
                {
                    hintK = AA.Damp(hintK, 0, 9, dt);
                    if (hintK < 0.03f) { hintKey = key; hintK = 0; if (key != null) hint.Set(Loc.T(text)); }
                }
                else hintK = AA.Damp(hintK, 1, 5, dt);
                if (hintKey != null) { hint.t.position = Readable(Anchor(tu.Active ? TutSlipAt(tu.Step) : IntroAt(tu.Intro))) + Vector3.up * ((1 - hintK) * 0.04f); hint.FaceCam(app.cam); hint.t.localScale = Vector3.one * Mathf.Max(0.02f, hintK); }
                hint.Show(hintKey != null && hintK > 0.03f);
            }
            else
            {
                if (hintKey != null) { hintT -= dt; if (!Hints[hintKey].ok(G, It) || hintQ.Count > 0) hintT = Mathf.Min(hintT, 0); }
                if ((hintKey == null || hintK < 0.03f) && hintT <= 0)
                {
                    hintKey = null;
                    while (hintQ.Count > 0 && hintKey == null) { var k = hintQ[0]; hintQ.RemoveAt(0); if (Hints.TryGetValue(k, out var hh) && hh.ok(G, It) && hintQ.Count == 0) { hintKey = k; hint.Set(Loc.T(hh.zh)); hintT = 9; hintK = 0; } }
                }
                if (hintKey != null)
                {
                    hintK = AA.Damp(hintK, hintT > 0 ? 1 : 0, 5, dt);
                    hint.t.position = Readable(Anchor(Hints[hintKey].at)) + Vector3.up * ((1 - hintK) * 0.04f); hint.FaceCam(app.cam); hint.t.localScale = Vector3.one * Mathf.Max(0.02f, hintK); hint.Show(hintK > 0.03f);
                }
                else hint.Show(false);
            }
            // 结算牌
            boardK = 0; board.gameObject.SetActive(false); board.position = L.show + new Vector3(0, -0.08f - (1 - boardK) * 0.3f, 0.1f); Face(board);
            // 跟丢提示：挂在视线前方
            promptK = AA.Damp(promptK, It.prompt ? 1 : 0, 4, dt); prompt.Show(promptK > 0.02f); if (promptK > 0.02f) { var c = app.cam.transform; prompt.t.position = c.position + c.rotation * new Vector3(0, -0.12f, 0.7f); prompt.t.rotation = c.rotation; prompt.t.localScale = Vector3.one * promptK; }
            if (toastT > 0) { toastT -= dt; toast.t.position += Vector3.up * (dt * 0.02f); toast.t.localScale = Vector3.one * Mathf.Clamp01(toastT * 3); if (toastT <= 0) toast.Show(false); }
        }
    
        // 纸签 / 引路锦鲤 / 示范手共用的锚点：目标物件上方，往玩家那边让一点，免得插进物件里
        public Vector3 Anchor(string at)
        {
            var fl = G.rod.at ?? L.holeC;
            Vector3 Near(Vector3 c, float up, float toward = 0.12f) { var d = G.head - c; d.y = 0; return c + Vector3.up * up + (d.sqrMagnitude > 1e-4f ? d.normalized * toward : Vector3.zero); }
            return at switch
            {
                "baitBox" => L.baitBox.c + new Vector3(0, 0.2f, 0.02f),   // 纸签在上、示范手在下面比划
                "show" => new Vector3(0, L.headY - 0.25f, 0.62f),
                "pond" => new Vector3(L.holeC.x, 0.75f, L.holeC.z - 0.25f),
                "basket" => Near(L.basket.c, L.basket.h + 0.2f),
                "board" => BoardSide(),   // 告示板在货架上方，两边是柱子：挂在板子前方的空当里
                "orderBox" => Near(L.orderBox, 0.24f),
                "scale" => Near(L.scale, 0.26f),
                "shelf" => Near(L.ShelfSlot(1), 0.12f, 0.16f),
                "book" => Near(L.book, 0.16f),
                "cat" => Near(L.cat, 0.3f, 0.3f),
                "clock" => L.BoardClock + new Vector3(0.12f, -0.1f, 0.02f),
                "teru" => L.TeruBody + new Vector3(0.1f, -0.2f, 0.06f),
                "front" => G.head + Flat(fl - G.head) * 0.5f + Vector3.down * 0.28f,   // 提钩 / 收线：挂在玩家面前（示范手旁边），比看浮漂的视线高，不挡浮漂
                _ => new Vector3(fl.x, 0.62f, fl.z - 0.05f),   // 浮漂
            };
        }
        Vector3 BoardSide()
        {
            var c = L.orderBoard.c; var to = Flat(G.head - c);
            return c + to * 0.45f + Vector3.down * (L.orderBoard.h * 0.5f);   // 板子前方 45 cm 的空当里、和板子下沿齐平：在柱子前面不被挡，也不盖住委托纸
        }
        static string IntroAt(string k) => k switch { "orders" => "board", "clock" => "clock", "teru" => "teru", "room" => "show", "book" => "book", "cat" => "cat", _ => "show" };
        static string TutSlipAt(string step) => step switch { "bait" => "baitBox", "cast" => "pond", "choose" => "show", "hookset" or "fight" => "front", "sell" => "scale", "shop" => "shelf", "again" => "board", "deliver" => "orderBox", _ => "float" };
        static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }
}
}
