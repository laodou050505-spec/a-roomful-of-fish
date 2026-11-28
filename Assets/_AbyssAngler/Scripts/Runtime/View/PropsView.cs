// 场景里能碰的实物：饵盒、鱼篓、货架商品与价签、告示板（今日委托 + 订单）、订单箱、秤、铜钱罐、图鉴书、地球仪、日期牌、猫掌柜、鹿威し、灯笼明暗。
// 位置全部来自 Layout；P2 预制体没做好的先用程序件顶上（同样的尺寸）。移植自原型 propsView.js。
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace AbyssAngler
{
    public class PropsView : MonoBehaviour
    {
        AAApp app; Game G => app.game; Interaction It => app.interaction; Layout L => app.game.L;
        class Bait { public string id; public Transform t; public SignTag tag; public int key = int.MinValue; public float baseY; }   // 11-28：键改成整数（原来每帧拼字符串比较 → 每帧分配）
        class Item { public ShopItem s; public Transform t; public SignTag tag; public int key = int.MinValue; public Vector3 home; }
        class Card { public Transform t; public TextMeshPro head, name, how, need, reward; public GameObject stamp, band; public int key = int.MinValue; }
        readonly List<Bait> baits = new(); readonly List<Item> items = new(); readonly List<Card> cards = new(); readonly Dictionary<int, FishActor> basketFish = new();
        float globeSpin = 20f, crateHover; bool catLookPrev; Vector3 crateBase = Vector3.one;
        SignTag basketTag, jarTag, daySign, crateTag, boardTitle; int basketKey = int.MinValue, jarKey = int.MinValue, dayKey = int.MinValue; readonly List<int> showBuf = new(), dropBuf = new(); Transform crate, needle, jarCoins, globe, cat, book, pageL, pageR, shishi, drip, pour; readonly List<Transform> coins = new();
        float needleA, needleV, crateShake, nodT, waveT, shishiT, shishiAng = 14, pourRipT, pourW; int[] sideShown = { -1, -1 }; readonly Transform[] pgText = new Transform[3]; bool langShown;
        TextMeshPro[] pgName = new TextMeshPro[3], pgInfo = new TextMeshPro[3], pgNum = new TextMeshPro[3]; readonly Transform[] pgFish = new Transform[3];
        readonly FishActor[] pgAct = new FishActor[3]; Transform studio; Camera studioCam; RenderTexture inkFront, inkBack; Material leafMat; bool foldDone; readonly float[] pgStand = { 1, 1, 0 }; readonly Vector3[] pgUp = new Vector3[3], pgFlat = new Vector3[3];   // [2] = 书页摄影棚里那一套；pgStand：小鱼纸雕 0 折平 / 1 立起
        readonly Dictionary<string, (string key, string st, Transform t)> held = new();   // key = 饵 / 货品 id，st = 手的状态（虾饵和货架上的一包虾饵 id 相同，靠状态区分）
        readonly List<Light> lanternLights = new(); Material lanternMat, toroMat; Light toroLight;
        public Vector3 CatCoin => L.cat + new Vector3(0.1f, 0.14f, 0);

        // ── 外形 ──
        public static Transform BaitMesh(string id, Transform parent)
        {
            var c = id switch { "dough" => FishLook.Hex(0xf2e6c8), "shrimp" => FishLook.Hex(0xe88a78), "glow" => FishLook.Hex(0x6af0d0), "sweet" => FishLook.Hex(0xe8b84a), "thunder" => FishLook.Hex(0x9ac0ff), _ => FishLook.Hex(0xe6e8ff) };
            bool glow = id is "glow" or "thunder" or "moon"; var m = new Material(AA.Mat("toon_prop")); m.SetColor("_BaseColor", c); if (glow) m.SetColor("_Emission", c * 0.5f);
            var r = AA.Node(parent, "Bait_" + id);
            // 程序建模的饵（Tools/props_proc.py：弯成 C 形的分节虾、六棱柱萤石簇、倒角闪电晶片、月牙、捏过的面团 / 香饵团）
            if (AA.Model("ab_bait_" + id) is { } pf)
            {
                var o = Instantiate(pf, r); var b0 = AA.BoundsOf(o); float big = Mathf.Max(b0.size.x, Mathf.Max(b0.size.y, b0.size.z));
                float want = id switch { "dough" => 0.027f, "sweet" => 0.022f, "shrimp" => 0.03f, "glow" => 0.026f, "thunder" => 0.028f, _ => 0.026f };
                o.transform.localScale *= want / Mathf.Max(0.001f, big);
                var b1 = AA.BoundsOf(o); o.transform.position += r.position - b1.center;     // 中心对齐到原来的饵中心（模型原点在底面）
                return r;
            }
            switch (id)
            {
                case "shrimp": for (int i = 0; i < 6; i++) { float a = i * 0.45f; AA.Child(r, "s", PrimitiveType.Sphere, m, new Vector3(Mathf.Cos(a) * 0.011f, Mathf.Sin(a) * 0.011f, 0), Vector3.one * (0.012f - i * 0.0012f)); } break;
                case "glow": AA.Child(r, "c", PrimitiveType.Cube, m, Vector3.zero, Vector3.one * 0.016f, Quaternion.Euler(35, 45, 20)); break;
                case "thunder": AA.Child(r, "a", PrimitiveType.Cube, m, new Vector3(0.003f, 0.007f, 0), new Vector3(0.007f, 0.016f, 0.006f), Quaternion.Euler(0, 0, -25)); AA.Child(r, "b", PrimitiveType.Cube, m, new Vector3(-0.003f, -0.006f, 0), new Vector3(0.007f, 0.016f, 0.006f), Quaternion.Euler(0, 0, -25)); break;
                case "moon": for (int i = 0; i < 7; i++) { float a = -1.2f + i * 0.4f; AA.Child(r, "m", PrimitiveType.Sphere, m, new Vector3(Mathf.Cos(a) * 0.011f, Mathf.Sin(a) * 0.011f, 0), Vector3.one * (0.004f + 0.007f * Mathf.Cos(a * 0.9f))); } break;
                default: AA.Child(r, "b", PrimitiveType.Sphere, m, Vector3.zero, Vector3.one * (id == "sweet" ? 0.024f : 0.027f)); break;
            }
            return r;
        }
        static Material Tinted(Color c) { var m = new Material(AA.Mat("toon_prop")); m.SetColor("_BaseColor", c); return m; }
        Transform ItemMesh(ShopItem s, Transform parent)
        {
            var r = AA.Node(parent, "Item_" + s.id);
            if (s.kind is "lineLen" or "lineStr")
            {
                int tier = Mathf.Min(3, (s.kind == "lineLen" ? G.invLen : G.invStr) + 1); var col = new[] { FishLook.Hex(0xf2ede2), FishLook.Hex(0x9ad89a), FishLook.Hex(0x8ab8ff), FishLook.Hex(0xffd27a) }[tier];
                if (AA.Model("ab_spool") is { } pf)
                {
                    var o = Instantiate(pf, r); Fit(o, 0.05f); o.transform.localPosition = Vector3.down * 0.037f;
                    foreach (var rr in o.GetComponentsInChildren<Renderer>()) { var ms = rr.materials; if (ms.Length > 1) ms[1].SetColor("_BaseColor", col); }   // 槽 1 = 线：按档位染色（白 / 绿 / 蓝 / 金）
                    return r;
                }
                else { var q = Quaternion.Euler(0, 0, 90); AA.Child(r, "thread", PrimitiveType.Cylinder, Tinted(col), Vector3.zero, new Vector3(0.056f, 0.02f, 0.056f), q); foreach (var x in new[] { -0.023f, 0.023f }) AA.Child(r, "cap", PrimitiveType.Cylinder, Tinted(FishLook.Hex(0xb08050)), new Vector3(x, 0, 0), new Vector3(0.076f, 0.003f, 0.076f), q); }
                if (s.kind == "lineStr") AA.Child(r, "band", PrimitiveType.Cylinder, Tinted(FishLook.Hex(0xb04a2a)), Vector3.zero, new Vector3(0.0575f, 0.003f, 0.0575f), Quaternion.Euler(0, 0, 90));
            }
            else if (s.kind == "lamp" && AA.Model("ab_lamp") is { } lp) { var o = Instantiate(lp, r); Fit(o, 0.09f); o.transform.localPosition = new Vector3(0.015f, -0.037f, 0); }
            else if (s.kind == "lamp") { AA.Child(r, "paper", PrimitiveType.Cylinder, Tinted(FishLook.Hex(0xffe0a8)), new Vector3(0.015f, 0, 0), new Vector3(0.05f, 0.03f, 0.05f)); foreach (var y in new[] { -0.033f, 0.033f }) AA.Child(r, "cap", PrimitiveType.Cylinder, Tinted(FishLook.Hex(0x3a2418)), new Vector3(0.015f, y, 0), new Vector3(0.056f, 0.003f, 0.056f)); }
            else if (s.kind == "float" && AA.Model("ab_float_lucky") is { } fp)
            {
                // 好运浮漂：横躺在货架上（漂身着板，不再悬空），天线沿货架方向
                var o = Instantiate(fp, r); o.transform.localRotation = Quaternion.Euler(90, 0, 0); Fit(o, 0.032f);
                var bb = AA.BoundsOf(o); o.transform.position += new Vector3(r.position.x - bb.center.x, r.position.y - 0.037f - bb.min.y, r.position.z - bb.center.z);
            }
            else if (s.kind == "float") { AA.Child(r, "red", PrimitiveType.Sphere, Tinted(FishLook.Hex(0xd8402a)), new Vector3(0, 0.004f, 0), new Vector3(0.044f, 0.04f, 0.044f)); AA.Child(r, "white", PrimitiveType.Cylinder, Tinted(FishLook.Hex(0xf4efe4)), Vector3.zero, new Vector3(0.045f, 0.004f, 0.045f)); AA.Child(r, "stick", PrimitiveType.Cylinder, Tinted(FishLook.Hex(0xd8402a)), new Vector3(0, 0.035f, 0), new Vector3(0.006f, 0.02f, 0.006f)); for (int i = 0; i < 4; i++) AA.Child(r, "leaf", PrimitiveType.Sphere, Tinted(FishLook.Hex(0x5aa85a)), new Vector3(Mathf.Cos(i * 1.57f) * 0.006f, 0.058f, Mathf.Sin(i * 1.57f) * 0.006f), new Vector3(0.009f, 0.003f, 0.009f)); }
            else
            {
                if (AA.Model("ab_jar_" + s.bait) is { } jp) { var o = Instantiate(jp, r); Fit(o, 0.075f); o.transform.localPosition = Vector3.down * 0.037f; }
                else { AA.Child(r, "jar", PrimitiveType.Cylinder, Tinted(FishLook.Hex(0xe8dcc0)), Vector3.zero, new Vector3(0.05f, 0.022f, 0.05f)); AA.Child(r, "lid", PrimitiveType.Cylinder, Tinted(FishLook.Hex(0x8a3a2a)), new Vector3(0, 0.026f, 0), new Vector3(0.046f, 0.005f, 0.046f)); var b = BaitMesh(s.bait, r); b.localPosition = new Vector3(0, 0.051f, 0); }   // 饵样品摆在瓶盖上（盖顶 0.0285 + 饵半径 + 2 mm），不插进盖里
            }
            return r;
        }
        static void Fit(GameObject o, float h) { var b = AA.BoundsOf(o); o.transform.localScale *= h / Mathf.Max(0.001f, b.size.y); }
        /// 有 P2 模型就用它（按高度缩放、底面中心对到 pos），没有返回 null
        /// 地球仪：底座 + 子午环一个模型，球单独一个（原点 = 球心），只转球、绕倾斜 23.4° 的地轴；返回球
        public static readonly Vector3 GlobeAxis = new Vector3(-0.397f, 0.918f, 0f);
        public static Transform Globe(Transform parent, Vector3 pos, float yaw, float s)
        {
            var sp = AA.Model("ab_globe"); var bp = AA.Model("ab_globe_ball"); if (!sp || !bp) return null;
            var st = Instantiate(sp, parent); st.name = "Globe"; st.transform.localScale *= s; st.transform.SetPositionAndRotation(pos, parent.rotation * Quaternion.Euler(0, yaw, 0));
            var b = Instantiate(bp, st.transform); b.name = "Ball"; b.transform.localPosition = new Vector3(0, 0.1f, 0); b.transform.localRotation = Quaternion.identity; return b.transform;
        }
        Transform Place(string model, Vector3 pos, float h, float yaw) { var pf = AA.Model(model); if (!pf) return null; var o = Instantiate(pf, transform); o.transform.rotation = Quaternion.Euler(0, yaw, 0); Fit(o, h); o.transform.position = pos; return o.transform; }

        public void Init(AAApp a)
        {
            app = a; var wood = AA.Mat("toon_wood"); var dark = AA.Mat("toon_wood_dark");
            // 饵盒（立柱 + 盒子）
            var bb = L.baitBox; var box = AA.Node(transform, "BaitBox", bb.c);
            if (AA.Model("ab_baitbox") is { } bxp) { var bo = Instantiate(bxp, box); bo.transform.position = new Vector3(bb.c.x, 0, bb.c.z); }   // 程序饵盒：车木底座 + 立柱 + 托板 + 木盒（隔板落在两格饵之间）
            else
            {
                AA.Child(box, "Bottom", PrimitiveType.Cube, wood, new Vector3(0, -bb.h / 2, 0), new Vector3(bb.w, 0.012f, bb.d));
                foreach (var s in new[] { -1, 1 }) { AA.Child(box, "Side", PrimitiveType.Cube, wood, new Vector3(0, 0.006f, s * (bb.d / 2 - 0.006f)), new Vector3(bb.w, bb.h - 0.012f, 0.012f)); AA.Child(box, "End", PrimitiveType.Cube, wood, new Vector3(s * (bb.w / 2 - 0.006f), 0.006f, 0), new Vector3(0.012f, bb.h - 0.012f, bb.d - 0.024f)); }
                for (int i = 1; i < 6; i++) AA.Child(box, "Div", PrimitiveType.Cube, wood, new Vector3(-bb.w / 2 + i * bb.w / 6, -0.004f, 0), new Vector3(0.005f, bb.h * 0.6f, bb.d - 0.026f));
                float legH = bb.c.y - bb.h / 2 - 0.006f - 0.02f; AA.Child(box, "Leg", PrimitiveType.Cube, dark, new Vector3(0, -bb.h / 2 - 0.006f - legH / 2, 0), new Vector3(0.04f, legH, 0.04f)); AA.Child(box, "Foot", PrimitiveType.Cube, dark, new Vector3(0, -bb.c.y + 0.01f, 0), new Vector3(0.2f, 0.02f, 0.14f));
            }
            foreach (var id in Defs.BAIT_ORDER)
            {
                var p = L.BaitSlot(baits.Count); var m = BaitMesh(id, transform); float by = bb.c.y - bb.h / 2 + 0.022f; m.position = new Vector3(p.x, by, p.z);
                { var mb = AA.BoundsOf(m.gameObject); float floorY = bb.c.y - bb.h / 2 + 0.006f; m.position += Vector3.up * (floorY + 0.0008f - mb.min.y); by = m.position.y; }   // 饵的底面贴着盒底（模型高矮不一，按包围盒算）
                var tag = SignTag.Paper(transform, "Cnt_" + id, 0.036f, 0.02f); tag.t.position = new Vector3(p.x, bb.c.y + bb.h / 2 + 0.011f, p.z + bb.d / 2 - 0.006f); tag.t.rotation = Quaternion.Euler(25, 0, 0);
                baits.Add(new Bait { id = id, t = m, tag = tag, baseY = by });
            }
            // 鱼篓
            var k = L.basket; float kh = k.h; float stand = k.c.y - kh;
            if (Place("ab_basket", new Vector3(k.c.x, stand, k.c.z), kh, 0) == null)
            {
                var bk = AA.Node(transform, "Basket", k.c); int n = 14;
                for (int i = 0; i < n; i++) { float ang = i * Mathf.PI * 2 / n; AA.Child(bk, "slat", PrimitiveType.Cube, wood, new Vector3(Mathf.Cos(ang) * k.r * 0.92f, -kh / 2, Mathf.Sin(ang) * k.r * 0.92f), new Vector3(0.012f, kh, k.r * 0.38f), Quaternion.Euler(0, -ang * Mathf.Rad2Deg, 0)); }
                AA.Child(bk, "bottom", PrimitiveType.Cylinder, wood, new Vector3(0, -kh + 0.005f, 0), new Vector3(k.r * 1.8f, 0.005f, k.r * 1.8f));
            }
            var stool = AA.Node(transform, "BasketStool", new Vector3(k.c.x, 0, k.c.z));
            if (AA.Model("ab_stool") is { } stp) { var so = Instantiate(stp, stool); so.transform.localPosition = Vector3.zero; }   // 程序圆凳：车木凳面 + 三条外撇的腿（榫进凳面）+ 三根横撑
            else
            {
                AA.Child(stool, "Top", PrimitiveType.Cylinder, dark, new Vector3(0, stand - 0.016f, 0), new Vector3(k.r * 1.9f, 0.015f, k.r * 1.9f));
                for (int i = 0; i < 3; i++) { float ang = i * 2.094f; float lh = stand - 0.031f; AA.Child(stool, "Leg", PrimitiveType.Cube, dark, new Vector3(Mathf.Cos(ang) * k.r * 0.6f, lh / 2, Mathf.Sin(ang) * k.r * 0.6f), new Vector3(0.025f, lh, 0.025f)); }
            }
            basketTag = SignTag.Wood(transform, "BasketTag", 0.08f, 0.035f);
            {   // 号牌用细绳挂在篓口上，朝向玩家那一侧，贴着篓身鼓起的地方（11-26 用户：号牌和篓子分开了）
                var toP = new Vector3(-k.c.x, 0, -k.c.z).normalized; float rimR = k.r * 0.47f, bulgeR = k.r * 0.82f;
                var rim = new Vector3(k.c.x, k.c.y, k.c.z) + toP * rimR; var at = new Vector3(k.c.x, k.c.y - 0.075f, k.c.z) + toP * (bulgeR + 0.006f);
                basketTag.t.position = at; basketTag.t.rotation = Quaternion.LookRotation(-toP, Vector3.up);
                PaperKit.HangOn(transform, basketTag.t, rim, new Vector3(0, 0.0175f, 0), AA.Mat("string"));
            }
            // 货架商品 + 价签（贴在货架板前沿）
            for (int i = 0; i < Defs.SHOP.Length; i++)
            {
                var p = L.ShelfSlot(i); var it = new Item { s = Defs.SHOP[i], home = p }; it.t = ItemMesh(it.s, transform); it.t.position = p;
                it.tag = SignTag.Paper(transform, "Price_" + it.s.id, 0.13f, 0.05f); it.tag.t.position = new Vector3(L.counter.minX + 0.025f + 0.13f + 0.002f, p.y - 0.0365f - 0.028f, p.z); it.tag.t.rotation = Quaternion.Euler(0, -90, 0); items.Add(it);
            }
            // 告示板 + 三张便签
            var ob = L.orderBoard; var board = AA.Node(transform, "OrderBoard", ob.c);
            var bpf = AA.Model("ab_board"); bool boardModel = bpf != null; if (boardModel) { var bo = Instantiate(bpf, transform); bo.transform.position = new Vector3(ob.c.x, 0, ob.c.z); }   // 程序告示板（含立柱、地脚、压顶板），原点 = 板中心正下方的地面
            else { AA.Child(board, "Cork", PrimitiveType.Cube, AA.Mat("toon_cork"), Vector3.zero, new Vector3(0.02f, ob.h, ob.w)); foreach (var s in new[] { -1, 1 }) { AA.Child(board, "F", PrimitiveType.Cube, dark, new Vector3(0.002f, s * (ob.h / 2 + 0.012f), 0), new Vector3(0.03f, 0.024f, ob.w + 0.048f)); AA.Child(board, "F", PrimitiveType.Cube, dark, new Vector3(0.002f, 0, s * (ob.w / 2 + 0.012f)), new Vector3(0.03f, ob.h, 0.024f)); } }
            if (!boardModel) AA.Child(board, "Post", PrimitiveType.Cube, dark, new Vector3(-0.03f, (-ob.c.y + ob.h / 2 + 0.03f) / 2 - 0.02f, 0), new Vector3(0.03f, ob.c.y + ob.h / 2 - 0.03f, 0.03f));
            boardTitle = SignTag.Paper(board, "Title", 0.34f, 0.056f); boardTitle.t.localPosition = new Vector3(0.022f, 0.165f, 0); boardTitle.t.localRotation = Quaternion.Euler(0, -90, 0);
            for (int i = 0; i < 3; i++) cards.Add(MakeCard(board, i));
            // 订单箱
            var cpf = AA.Model("ab_crate"); if (cpf) { var co = Instantiate(cpf, transform); co.transform.position = L.orderBox; crate = co.transform; } else crate = MakeCrate();   // 程序订单箱：真实尺寸，正面朝玩家（+x）
            crateBase = crate.localScale;
            crateTag = SignTag.Wood(crate, "CrateTag", 0.1f, 0.035f); crateTag.t.localPosition = new Vector3(0.065f + 0.002f + 0.0003f, 0.04f, 0); crateTag.t.localRotation = Quaternion.Euler(0, -90, 0);   // 名牌钉在箱子正面下半（铜锁在上面），跟着箱子一起晃
            if (AA.Model("ab_tack") is { } ctk) foreach (float tx in new[] { -0.042f, 0.042f }) { var tko = Instantiate(ctk, crateTag.t); tko.transform.localPosition = new Vector3(tx, 0, -0.002f - 0.0001f); tko.transform.localRotation = Quaternion.identity; tko.transform.localScale *= 0.6f; }   // 两颗铜钉
            // 秤
            var spf = AA.Model("ab_scale"); bool scaleModel = spf != null; if (scaleModel) { var so = Instantiate(spf, transform); so.transform.position = L.scale; }   // 程序厨房秤：表盘朝 +x，盘面高 0.11~0.126（布局里放鱼点 scalePan 在台面上 0.12）
            else { var g = AA.Node(transform, "Scale", L.scale); AA.Child(g, "Base", PrimitiveType.Cube, dark, new Vector3(0, 0.015f, 0), new Vector3(0.12f, 0.03f, 0.12f)); AA.Child(g, "Post", PrimitiveType.Cylinder, AA.Mat("toon_brass"), new Vector3(0, 0.075f, 0), new Vector3(0.02f, 0.045f, 0.02f)); AA.Child(g, "Pan", PrimitiveType.Cylinder, AA.Mat("toon_brass"), new Vector3(0, L.scalePan.y - L.scale.y, 0), new Vector3(0.15f, 0.005f, 0.15f)); AA.Child(g, "Dial", PrimitiveType.Cylinder, AA.Mat("sign_paper"), new Vector3(0.062f, 0.06f, 0), new Vector3(0.09f, 0.003f, 0.09f), Quaternion.Euler(0, 0, 90)); }
            if (scaleModel && AA.Model("ab_needle") is { } npf)
            {
                // 指针转轴 = 表盘圆心（秤原点前 4.25 cm、高 4.75 cm），钢片背面离表盘 0.1 mm、轴帽离玻璃 0.3 mm；绕 X 轴转 = 在表盘平面里转
                needle = AA.Node(transform, "Needle", L.scale + new Vector3(0.0425f + 0.0001f + 0.0006f * 0.6f, 0.0475f, 0));
                var nd = Instantiate(npf, needle); nd.name = "N"; nd.transform.localScale *= 0.6f; nd.transform.localPosition = new Vector3(0, -0.0075f * 0.6f, 0);
            }
            else { needle = AA.Node(transform, "Needle", L.scale + new Vector3(0.068f, 0.06f, 0)); AA.Child(needle, "N", PrimitiveType.Cube, AA.Mat("toon_red"), new Vector3(0, 0.016f, 0), new Vector3(0.002f, 0.038f, 0.003f)); }
            // 铜钱罐
            if (Place("ab_coinjar", L.jar, 0.16f, 90) == null) { var j = AA.Node(transform, "Jar", L.jar); AA.Child(j, "Glass", PrimitiveType.Cylinder, AA.Mat("glass"), new Vector3(0, 0.07f, 0), new Vector3(0.12f, 0.07f, 0.12f)); }
            jarCoins = AA.Node(transform, "JarCoins", L.jar); jarTag = SignTag.Wood(transform, "JarTag", 0.1f, 0.038f); jarTag.t.position = L.jar + new Vector3(0.074f, 0.03f, 0); jarTag.t.rotation = Quaternion.Euler(0, -90, 0);
            // 图鉴书（摊开，面朝玩家）
            book = AA.Node(transform, "Book", L.book + new Vector3(0.012f, 0.004f, 0)); book.rotation = Quaternion.Euler(0, -90, 0);
            if (AA.Model("ab_book") is { } bkp) { var bk = Instantiate(bkp, book); bk.transform.localPosition = Vector3.zero; bk.transform.localRotation = Quaternion.identity; pageL = pageR = bk.transform; }   // 程序图鉴书：一整张皮封面 + 两叠书页（中间平、靠书脊下沉、外沿微卷）
            else { AA.Child(book, "Cover", PrimitiveType.Cube, AA.Mat("toon_leather"), new Vector3(0, -0.006f, 0), new Vector3(0.27f, 0.012f, 0.13f));
            pageL = AA.Child(book, "PageL", PrimitiveType.Cube, AA.Mat("sign_paper"), new Vector3(-0.065f, 0.004f, 0), new Vector3(0.126f, 0.008f, 0.122f)).transform; pageR = AA.Child(book, "PageR", PrimitiveType.Cube, AA.Mat("sign_paper"), new Vector3(0.065f, 0.004f, 0), new Vector3(0.126f, 0.008f, 0.122f)).transform; }
            for (int i = 0; i < 2; i++)
            {
                var pg = AA.Node(book, "Text" + i, new Vector3(i == 0 ? -0.065f : 0.065f, 0.0085f, 0)); pg.localRotation = Quaternion.Euler(90, 0, 0); pgText[i] = pg;
                pgName[i] = TextKit.Text(pg, "", 0.014f, Ink, new Vector3(0, -0.004f, 0), 0.115f, 0.02f); pgInfo[i] = TextKit.Text(pg, "", 0.0095f, InkSoft, new Vector3(0, -0.034f, 0), 0.115f, 0.036f); pgNum[i] = TextKit.Text(pg, "", 0.007f, InkSoft, new Vector3(0, -0.056f, 0), 0.05f, 0.009f);
                pgFish[i] = AA.Node(book, "Fish" + i, new Vector3(i == 0 ? -0.065f : 0.065f, 0.0115f, 0.033f));
            }
            { var lg = new GameObject("Leaf"); lg.transform.SetParent(book, false); leaf = new Mesh { name = "leaf" }; leaf.MarkDynamic(); lg.AddComponent<MeshFilter>().sharedMesh = leaf; leafR = lg.AddComponent<MeshRenderer>(); BuildLeaf(); leafR.enabled = false; BuildStudio(); }   // 翻页时那一张书页（正反两面印着两页的内容，见 BuildStudio）
            // 地球仪
            globe = Globe(transform, L.globe, 90f, 1f); if (globe == null) { var gg = AA.Node(transform, "Globe", L.globe); AA.Child(gg, "Stand", PrimitiveType.Cylinder, AA.Mat("toon_brass"), new Vector3(0, 0.012f, 0), new Vector3(0.05f, 0.012f, 0.05f)); globe = AA.Child(gg, "Ball", PrimitiveType.Sphere, AA.Mat("toon_globe"), new Vector3(0, 0.072f, 0), Vector3.one * 0.09f).transform; }
            daySign = boardTitle;   // 日期 / 时段 / 天气写在告示板的标题纸上（11-24：单挂一块牌子会挡住告示板）
            lanternMat = AA.Mat("lantern_paper"); toroMat = AA.Mat("toro_fire");
            // 场景里已有的：猫、灯笼、石灯笼
            cat = AA.Root("Stall") ? AA.Root("Stall").transform.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.StartsWith("ab_cat")) : null;
            foreach (var l in AA.Root("Stall") ? AA.Root("Stall").GetComponentsInChildren<Light>() : new Light[0]) lanternLights.Add(l);
            BuildShishi();
            Relabel();
        }
        static readonly Color Ink = new(0.2f, 0.12f, 0.07f), InkSoft = new(0.4f, 0.28f, 0.18f);
        Transform MakeCrate() { var c = AA.Node(transform, "Crate", L.orderBox); AA.Child(c, "Body", PrimitiveType.Cube, AA.Mat("toon_wood"), new Vector3(0, 0.06f, 0), new Vector3(0.2f, 0.12f, 0.2f)); AA.Child(c, "Slot", PrimitiveType.Cube, AA.Mat("toon_dark"), new Vector3(0, 0.121f, 0), new Vector3(0.06f, 0.002f, 0.14f)); return c; }

        static readonly Color Vermilion = new(0.74f, 0.16f, 0.09f);
        /// 订单：钉在软木板上的一张和纸（真纸原件九宫格）+ 黄铜图钉；字左对齐排在版心里；完成 = 右下角盖一个朱印
        Card MakeCard(Transform board, int i)
        {
            bool main = i == 0; float w = main ? 0.2f : 0.165f, h = main ? 0.2f : 0.15f; var c = new Card { t = AA.Node(board, "Card" + i, new Vector3(0.016f, -0.035f + (main ? 0 : (i == 1 ? 0.02f : -0.015f)), -0.235f + i * 0.235f)) };   // 告示板 70 cm 宽：三张之间留 3 cm 以上
            c.t.localRotation = Quaternion.Euler(0, -90, (i - 1) * 2.5f);
            const float pz = 0.0055f, tz = pz - 0.0004f;                       // 纸面离软木 0.5 mm；字再往外 0.4 mm
            var sh = PaperKit.Paper(w, h, null, 31 + i * 7); var pg = new GameObject("Paper"); pg.transform.SetParent(c.t, false); pg.transform.localPosition = new Vector3(0, 0, pz);
            pg.AddComponent<MeshFilter>().sharedMesh = sh.mesh; pg.AddComponent<MeshRenderer>().sharedMaterial = AA.Mat("washi");
            var cr = sh.content; float L = cr.xMin, cw = cr.width;
            if (AA.Model("ab_tack") is { } tk) { var to = Instantiate(tk, c.t); to.transform.localPosition = new Vector3(cr.center.x + (i - 1) * 0.012f, h / 2 - 0.013f, pz - 0.0002f); to.transform.localRotation = Quaternion.identity; }
            TextMeshPro T(float y, float hh, float size, Color col, bool brush = false) => TextKit.Text(c.t, "", size, col, new Vector3(L + cw / 2, y, tz), cw, hh, brush, TextAlignmentOptions.Left);
            float top = cr.yMax - 0.012f;                                        // 图钉下面开始排
            c.head = T(top - 0.011f, 0.022f, main ? 0.02f : 0.015f, Vermilion, true);
            c.name = T(top - 0.011f - (main ? 0.032f : 0.03f), main ? 0.036f : 0.05f, main ? 0.026f : 0.018f, Ink, main);
            c.how = T(cr.yMin + 0.06f, 0.034f, 0.0145f, InkSoft);
            c.need = T(cr.yMin + 0.034f, 0.016f, 0.012f, Vermilion);
            c.reward = T(cr.yMin + 0.012f, 0.018f, 0.0135f, InkSoft);
            // 完成章：右下角，略出版心（盖章本来就随手），转 12°
            c.stamp = AA.Node(c.t, "Stamp", new Vector3(cr.xMax - 0.022f, cr.yMin + 0.03f, tz - 0.0002f)).gameObject; c.stamp.transform.localRotation = Quaternion.Euler(0, 0, 12);
            PaperKit.Seal(c.stamp.transform, "ring1", 0.05f, Vector3.zero, 0);
            var st = TextKit.Text(c.stamp.transform, "", 0.016f, new Color(0.80f, 0.16f, 0.10f, 0.9f), new Vector3(0, 0, -0.0002f), 0.034f, 0.03f, true); st.name = "T"; c.stamp.SetActive(false);
            return c;
        }

        void BuildShishi()
        {
            // 鹿威し：池子左后方。两根竹桩 + 竹筒（灌满往下一磕“咚”，约 9 秒一轮）
            var P = AALayout.PondC; float R = AALayout.PondR; var dir = new Vector3(-0.8f, 0, 0.6f); float far = R + 0.24f + 0.08f;   // 支点在石头圈外 8 cm，竹筒（长 36 cm）口伸到池面上方 4 cm，倒出来的水落进池子（11-26 用户：水往哪流？）
            var s = AA.Node(transform, "Shishi", new Vector3(P.x, 0, P.z) + dir * far); s.rotation = Quaternion.FromToRotation(Vector3.right, -dir);   // 局部 +x = 朝池心
            var bam = AA.Mat("bamboo_m"); var dk = AA.Mat("bamboo_dark_m");
            var frp = AA.Model("ab_shishi_frame"); var tbp = AA.Model("ab_shishi_tube");
            if (frp && tbp)
            {   // 程序鹿威し：垫石 + 两根竹桩 + 木轴 + 受击石 + 引水竹桩与竹管；竹筒空心、尾端封节、前端斜切开口（原点 = 转轴）
                var fr = Instantiate(frp, s); fr.transform.localPosition = Vector3.zero; fr.transform.localRotation = Quaternion.identity;
                shishi = AA.Node(s, "Tube", new Vector3(0, 0.255f, 0)); var tb = Instantiate(tbp, shishi); tb.transform.localPosition = Vector3.zero; tb.transform.localRotation = Quaternion.identity;
            }
            else
            {
                foreach (var z in new[] { -0.045f, 0.045f }) AA.Child(s, "Post", PrimitiveType.Cylinder, dk, new Vector3(0, 0.14f, z), new Vector3(0.024f, 0.14f, 0.024f));
                AA.Child(s, "Axle", PrimitiveType.Cylinder, dk, new Vector3(0, 0.255f, 0), new Vector3(0.008f, 0.033f, 0.008f), Quaternion.Euler(90, 0, 0));
                shishi = AA.Node(s, "Tube", new Vector3(0, 0.255f, 0)); AA.Child(shishi, "T", PrimitiveType.Cylinder, bam, new Vector3(0.14f, 0, 0), new Vector3(0.044f, 0.3f, 0.044f), Quaternion.Euler(0, 0, 90)); AA.Child(shishi, "Knot", PrimitiveType.Cylinder, dk, new Vector3(0.02f, 0, 0), new Vector3(0.047f, 0.005f, 0.047f), Quaternion.Euler(0, 0, 90));
                AA.Child(s, "FeedPost", PrimitiveType.Cylinder, dk, new Vector3(-0.1f, 0.3f, 0.13f), new Vector3(0.034f, 0.3f, 0.034f)); AA.Child(s, "Feed", PrimitiveType.Cylinder, bam, new Vector3(0.08f, 0.52f, 0.065f), new Vector3(0.02f, 0.2f, 0.02f), Quaternion.Euler(0, 20, 84));
            }
            drip = AA.Child(s, "Drip", PrimitiveType.Cylinder, AA.Mat("line_water"), Vector3.zero, Vector3.one * 0.005f).transform;   // 引水竹管出水口 → 竹筒开口（每帧按竹筒角度重连）
            pour = AA.Child(s, "DripPour", PrimitiveType.Cylinder, AA.Mat("line_water"), Vector3.zero, Vector3.one * 0.005f).transform;   // 竹筒磕下去时从筒口倒进池子的那股水
        }

        public float ShishiK => (shishiT % 9) / 9;   // 截图自查用：鹿威し这一轮走到哪了
        static readonly Vector3 ShishiFeed = new(0.325f, 0.5f, 0), ShishiPivot = new(0, 0.255f, 0), ShishiLip = new(0.362f, -0.019f, 0);   // 出水口（支架局部）/ 转轴 / 筒口下沿（竹筒局部）
        static void Stream(Transform t, Vector3 a, Vector3 b, float w)
        {   // 两点之间一根细水柱（圆柱本体沿 y，长 2）
            var d = b - a; float L = d.magnitude; t.gameObject.SetActive(w > 0.0005f && L > 0.002f); if (!t.gameObject.activeSelf) return;
            t.localPosition = (a + b) * 0.5f; t.localRotation = Quaternion.FromToRotation(Vector3.up, d); t.localScale = new Vector3(w, L * 0.5f, w);
        }

        // ── 文字 ──
        static string LayerZh(string k) => Loc.T(k switch { "shallow" => "浅水", "mid" => "中层", "deep" => "深层", _ => "深渊" });
        static string TimeZh(string k) => Loc.T(k switch { "morning" => "晨", "noon" => "午", "dusk" => "黄昏", _ => "夜" });
        static string WeatherZh(string k) => Loc.T(k switch { "rain" => "雨", "thunder" => "雷雨", "fog" => "雾", _ => "晴" });
        static string BaitZh(string k) => Loc.T(Defs.BAITS[k].zh);
        string OrderText(Order o) => o.kind switch { "species" => Loc.T("一条{0}", Loc.T(Defs.FISH_BY_ID[o.fish].zh)), "minLen" => Loc.T("一条超过 {0} 厘米的鱼", o.cm), "glow" => Loc.T("一条会发光的鱼"), "count" => Loc.T("{0}的鱼两条", LayerZh(o.layer)) + $"  {o.got}/{o.need}", _ => Loc.T("一条 {0} 星以上的鱼", o.stars) };

        public void Relabel()
        {
            langShown = Loc.IsEn; foreach (var b in baits) b.key = int.MinValue; foreach (var i in items) i.key = int.MinValue; foreach (var c in cards) c.key = int.MinValue;
            basketKey = jarKey = dayKey = int.MinValue; sideShown[0] = sideShown[1] = -1; crateTag.Set(Loc.IsEn ? "Orders" : "订单箱");
        }

        public void OnEvent(GameEvent e)
        {
            switch (e.type)
            {
                case "sold": nodT = 0.9f; needleV = 180; break;
                case "orderDone": nodT = 0.9f; break;
                case "orderReject": crateShake = 0.6f; break;
                case "bought": waveT = 1.4f; break;
                case "orders": foreach (var c in cards) { c.key = int.MinValue; c.t.gameObject.SetActive(true); } break;
                case "lang": Relabel(); break;
            }
        }

        bool Hover(string kind, string id)   // 手伸过来或眼睛看着：饵 / 货品轻轻抬起来转一转（不用 LINQ 闭包：每帧每件都调，原来每次分配）
        {
            if (It.Looked(kind, id)) return true;
            foreach (var h in It.hands) if (h.hover != null && h.hover.kind == kind && (kind == "bait" ? h.hover.bait == id : h.hover.item == id)) return true;
            return false;
        }   // 手伸过来或眼睛看着：饵 / 货品轻轻抬起来转一转

        public void Tick(float dt)
        {
            if (langShown != Loc.IsEn) Relabel();
            foreach (var b in baits)
            {
                G.baitInv.TryGetValue(b.id, out int n); bool has = n != 0; b.t.gameObject.SetActive(has); bool hv = has && Hover("bait", b.id);
                b.t.position = new Vector3(b.t.position.x, AA.Damp(b.t.position.y, b.baseY + (hv ? 0.022f : 0), 10, dt), b.t.position.z); b.t.Rotate(0, dt * (hv ? 120 : 18), 0, Space.World);
                if (n != b.key) { b.key = n; b.tag.Set(n < 0 ? "∞" : n.ToString(), n == 0 ? new Color(0.6f, 0.5f, 0.4f) : Ink); }
            }
            TickBasket(dt); TickShop(dt); TickCards(); TickStall(dt); TickBook(dt); TickHeld();
        }

        void TickBasket(float dt)
        {
            // 11-27 用户：鱼竖着插在篓里很怪、拿不出来 → 鱼侧躺着一层层叠在篓里（头微微翘起、绕篓错开，最新的在最上面贴着篓口），
            // 只摆最上面 6 条；手伸过来时，离手最近、会被捏到的那条抬起来一点、甩一下尾巴（告诉玩家“捏的是这条”）
            int n = G.basket.Count, from = Mathf.Max(0, n - Layout.BasketShown);
            var show = showBuf; show.Clear(); for (int k = from; k < n; k++) show.Add(G.basket[k]);
            dropBuf.Clear(); foreach (var u in basketFish.Keys) if (!show.Contains(u)) dropBuf.Add(u);
            foreach (var u in dropBuf) { basketFish[u].Destroy(); basketFish.Remove(u); }
            int hover = -1; foreach (var h in It.hands) if (h.present && h.state == "free" && h.hover != null && h.hover.kind == "basketFish") hover = h.hover.uid; if (hover < 0 && It.gaze != null && It.gaze.kind == "basketFish") hover = It.gaze.uid;
            for (int k = from; k < n; k++)
            {
                if (!G.fishes.TryGetValue(G.basket[k], out var fi)) continue;
                float len = Mathf.Min(0.15f, fi.len / 100f);   // 篓里的鱼按篓口大小缩一点（篓口内径约 20 cm），不会探出篓外
                bool fresh = !basketFish.TryGetValue(fi.uid, out var a);
                if (fresh) { a = new FishActor(fi.id, transform, false, null, 1); a.SetSize(len); a.amp = 0.2f; a.freq = 3; a.flop = 0.25f; a.hopScale = 0.6f; a.planeMin = 0; a.planeMax = 0.3f; basketFish[fi.uid] = a; }
                bool hv = fi.uid == hover;
                var want = L.BasketFishPos(k, n) + Vector3.up * (hv ? 0.025f : 0);
                var rot = Quaternion.Euler(0, L.BasketFishYaw(k, n) + 90, 0) * Quaternion.Euler(-12, 0, 0) * Quaternion.Euler(0, 0, FishLook.Flat(fi.id) ? 0 : 78);   // 侧躺（鳐平躺、背朝上）、顺着篓壁弯（身子沿切向）、头微微翘起
                if (fresh) { a.root.position = want + Vector3.up * 0.12f; a.root.rotation = rot; }   // 新放进来的从上面落进去
                a.root.position = AA.Damp(a.root.position, want, 6, dt); a.root.rotation = Quaternion.Slerp(a.root.rotation, rot, 1 - Mathf.Exp(-dt * 6));
                a.flop = Mathf.MoveTowards(a.flop, hv ? 0.6f : 0.25f, dt * 2); a.Tick(dt);
            }
            if (G.basket.Count != basketKey) { basketKey = G.basket.Count; basketTag.Set($"{basketKey} / 16"); }
        }

        void TickShop(float dt)
        {
            foreach (var it in items)
            {
                var price = G.ShopPrice(it.s.id); bool inHand = false; foreach (var h in It.hands) if (h.state == "item" && h.data?.item == it.s.id) inHand = true;
                it.t.gameObject.SetActive(price.HasValue && !inHand); it.tag.Show(price.HasValue);
                it.t.position = AA.Damp(it.t.position, it.home + Vector3.up * (Hover("item", it.s.id) ? 0.015f : 0), 10, dt);
                bool can = price.HasValue && G.coins >= price.Value; int key = System.HashCode.Combine(price ?? -1, can, G.invLen, G.invStr); if (key == it.key) continue; it.key = key; if (!price.HasValue) continue;
                if (it.s.kind is "lineLen" or "lineStr") { Destroy(it.t.gameObject); it.t = ItemMesh(it.s, transform); it.t.position = it.home; }
                string nm = it.s.kind switch { "lineLen" => Loc.T("线长 {0} 米", Defs.LINE_LEN[Mathf.Min(3, G.invLen + 1)]), "lineStr" => Loc.T("线强 {0} 档", Mathf.Min(3, G.invStr + 1)), "lamp" => Loc.T("夜灯"), "float" => Loc.T("好运浮漂"), _ => BaitZh(it.s.bait) + " ×" + Defs.BAITS[it.s.bait].pack };
                it.tag.Set($"{nm}\n{Loc.T("{0} 文", price.Value)}", can ? Ink : new Color(0.52f, 0.45f, 0.38f));
            }
        }

        void TickCards()
        {
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i]; var o = i < G.orders.Count ? G.orders[i] : null; c.t.gameObject.SetActive(o != null); if (o == null) continue;
                int key = System.HashCode.Combine(o.id, o.done, o.got, G.LineLen, G.invLamp, G.RoomBonus); if (key == c.key) continue; c.key = key;
                string reward = $"{Loc.T("奖励")} {Mathf.RoundToInt(o.reward * (1 + G.RoomBonus))}" + (o.item != null ? $" · {BaitZh(o.item)}×{Defs.BAITS[o.item].pack}" : "");
                if (o.main && o.how != null)
                {
                    var w = o.how; if (c.head) c.head.text = Loc.T("今日委托"); c.name.text = Loc.T(Defs.FISH_BY_ID[o.fish].zh);
                    c.how.text = string.Join(" · ", new[] { w.time != null ? TimeZh(w.time) : null, w.weather != null ? WeatherZh(w.weather) : null, LayerZh(w.layer), BaitZh(w.bait) }.Where(x => x != null));
                    var need = new[] { G.LineLen < w.needLen ? Loc.T("线长 {0} 米", w.needLen) : null, w.lamp && !G.invLamp ? Loc.T("夜灯") : null }.Where(x => x != null).ToArray(); c.need.text = need.Length > 0 ? Loc.T("先备好") + " " + string.Join(" · ", need) : "";
                }
                else { if (c.head) c.head.text = Loc.T("订单"); c.name.text = OrderText(o); c.how.text = ""; c.need.text = ""; }
                c.reward.text = reward; c.stamp.SetActive(o.done); if (o.done) c.stamp.GetComponentInChildren<TextMeshPro>().text = Loc.T("完成");
            }
        }

        void TickStall(float dt)
        {
            needleV += (-needleA * 60 - needleV * 6) * dt; needleA += needleV * dt; needle.rotation = Quaternion.Euler(needleA, 0, 0);
            if (crateShake > 0) { crateShake -= dt; crate.localRotation = Quaternion.Euler(0, Mathf.Sin(crateShake * 40) * 4 * crateShake, 0); }
            // 11-28：拿着鱼伸到订单箱 / 秤上方（松手就会进去）→ 箱子轻轻鼓一下、秤针先晃起来，告诉玩家“这里能放”
            bool overBox = false, overPan = false; foreach (var h in It.hands) { if (h.dropHover == "order") overBox = true; if (h.dropHover == "scale") overPan = true; }
            if (overBox || crateHover > 0) { crateHover = Mathf.MoveTowards(crateHover, overBox ? 1 : 0, dt * 5); crate.localScale = crateBase * (1 + crateHover * (0.05f + 0.015f * Mathf.Sin(Time.time * 9))); }   // 只在悬停时写缩放（封面阶段 CoverView 靠缩放藏场景件，每帧写会把它顶出来）
            if (overPan) needleV += Mathf.Sin(Time.time * 14) * dt * 120;
            int jk = Mathf.RoundToInt(G.coins * 10); if (jk != jarKey)
            {
                jarKey = jk; jarTag.Set(Loc.T("{0} 文", Mathf.RoundToInt(G.coins))); int n = Mathf.Min(48, Mathf.CeilToInt(G.coins / 15f));
                while (coins.Count < n) { int i = coins.Count; float a = i * 2.4f, r = (i % 3) * 0.016f; var cp = new Vector3(Mathf.Cos(a) * r, 0.008f + i / 3 * 0.0062f, Mathf.Sin(a) * r); var cq = Quaternion.Euler(Mathf.Sin(i) * 9, a * 57, Mathf.Cos(i * 1.7f) * 9);
                    if (AA.Model("ab_coin") is { } cpf) { var co = Instantiate(cpf, jarCoins); co.name = "Coin"; var cb = AA.BoundsOf(co); co.transform.localPosition = cp - (cb.center - co.transform.position); co.transform.localRotation = cq; coins.Add(co.transform); }   // 方孔钱（程序建模，原点在底面 → 先对中）
                    else coins.Add(AA.Child(jarCoins, "Coin", PrimitiveType.Cylinder, AA.Mat("coin"), cp, new Vector3(0.034f, 0.0018f, 0.034f), cq).transform); }
                for (int i = 0; i < coins.Count; i++) coins[i].gameObject.SetActive(i < n);
            }
            int dk = System.HashCode.Combine(G.day, G.TimeName, G.weather); if (dk != dayKey) { dayKey = dk; daySign.Set($"{Loc.T("第 {0} 天", G.day)} · {TimeZh(G.TimeName)} · {WeatherZh(G.weather)}"); }
            // 猫：卖鱼 / 完成订单点头（整身前倾一下），有人买东西时左右晃两下
            bool catLook = It.Looked("cat"); foreach (var h in It.hands) if (h.hover != null && h.hover.kind == "cat") catLook = true; if (catLook && !catLookPrev && nodT <= 0) nodT = 0.6f; catLookPrev = catLook;   // 11-28：看着 / 手伸近猫掌柜 → 它点一下头（看得到能捏）
            nodT = Mathf.Max(0, nodT - dt); waveT = Mathf.Max(0, waveT - dt); if (cat) cat.localRotation = Quaternion.Euler(Mathf.Sin(nodT * 14) * 7 * (nodT / 0.9f), 90, Mathf.Sin(waveT * 12) * 5 * Mathf.Min(1, waveT));
            // 灯：白天不亮（11-24 待办），黄昏渐亮，夜里全亮
            float lit = (G.phase is "play" or "dayEnd" ? Mathf.Clamp01((app.ViewClock - 2.1f) / 0.8f) : G.phase == "title" ? 0.15f : 0) * Mathf.Lerp(0.2f, 1, Mathf.InverseLerp(0.25f, 1, app.lightDim));   // 11-28：跟画面时刻走；灯笼巨鮟出水时灯笼也暗下去
            foreach (var l in lanternLights) l.intensity = (l.name == "Glow" ? 0.95f : 0.5f) * lit; Shader.SetGlobalFloat("_AALamp", lit);
            if (lanternMat || toroMat) { lanternMat?.SetFloat("_LampEmis", lit); toroMat?.SetFloat("_LampEmis", lit); }
            // 鹿威し
            if (G.phase != "title")
            {
                // 一轮 9 秒：灌水（筒口朝上，越灌越沉）→ 灌满一歪倒水（约 0.7 秒）→ 倒空，尾巴重，甩回去磕在石头上“咚”→ 弹一下停稳
                float prev = (shishiT % 9) / 9; shishiT += dt; float k = (shishiT % 9) / 9; float poured = 1;
                if (k < 0.72f) shishiAng = 14 - 3 * (k / 0.72f) * (k / 0.72f);
                else if (k < 0.8f) { float u = (k - 0.72f) / 0.08f; shishiAng = Mathf.Lerp(11, -16, u * u * (3 - 2 * u)); }
                else if (k < 0.84f) { shishiAng = -16; poured = 1 - (k - 0.8f) / 0.04f * 0.7f; }
                else if (k < 0.875f) { float u = (k - 0.84f) / 0.035f; shishiAng = Mathf.Lerp(-16, 14, u * u); poured = 0.3f * (1 - u); }
                else if (k < 0.93f) shishiAng = 14 - 2.5f * Mathf.Sin(Mathf.PI * (k - 0.875f) / 0.055f);
                else shishiAng = 14;
                if (prev < 0.875f && k >= 0.875f) app.sfx.Play("tock", shishi.position);
                pourW = k > 0.72f && k < 0.875f ? Mathf.Clamp01((-3 - shishiAng) / 8) * poured : 0;
            }
            else pourW = 0;
            {   // 水路：出水口一股细水落进竹筒开口；倒水时筒口一股粗些的水落进池子，落点起涟漪
                bool on = G.phase != "title"; var rot = Quaternion.Euler(0, 0, shishiAng);
                float top = ShishiPivot.y + Mathf.Tan(shishiAng * Mathf.Deg2Rad) * ShishiFeed.x + 0.004f;   // 竹筒在出水口正下方的轴线高度（开口里）
                Stream(drip, ShishiFeed, new Vector3(ShishiFeed.x, top, 0), on ? 0.0042f + 0.0008f * Mathf.Sin(Time.time * 23) : 0);
                var lip = ShishiPivot + rot * ShishiLip; var land = new Vector3(lip.x + 0.025f, AALayout.PondC.y - 0.005f, 0);
                Stream(pour, lip, land, on ? 0.011f * pourW : 0);
                if (on && pourW > 0.3f && (pourRipT -= dt) < 0) { pourRipT = 0.14f; app.ripples.Add(shishi.parent.TransformPoint(new Vector3(land.x, AALayout.PondC.y, 0)), 0.35f + 0.4f * pourW); }
            }
            shishi.localRotation = Quaternion.Euler(0, 0, shishiAng); globeSpin = Mathf.MoveTowards(globeSpin, It.Looked("globe") || It.hands.Any(h => h.hover != null && h.hover.kind == "globe") ? 110f : 20f, dt * 160f); globe.Rotate(GlobeAxis, dt * globeSpin, Space.Self);   // 11-28：看着 / 手伸近 → 转快（看得到能捏）
        }

        // ── 图鉴书翻页（11-26 用户：书能翻吗、怎么翻）──
        // 捏住书页往左拖 = 下一页、往右拖 = 上一页（和真书一样）。拖的时候有一张书页跟着手掀起来：靠书脊的一侧慢、外沿快，所以书页是弯的；
        // 拖过书脊（逻辑里拖够 7 cm）松手，书页自己翻过去落下；没拖够就落回原处。
        // 翻动的那张纸正面印着被掀起那页的字和小鱼、背面印着下一页的（开始翻的一刻在“书页摄影棚”里各拍一张，乘在纸上），所以字是跟着纸翻过去的；
        // 小鱼像是立体书里的纸雕：要翻的那页先把纸雕绕身体长轴折倒压平（纸上印的就是折平后的侧身），纸掀起来；
        // 纸压着的那一侧不显示立体字和小鱼（免得纸穿过去），纸走开后字马上出现、纸雕从纸面上立起来。
        const int LX = 24, LZ = 3, StudioLayer = 31; const float LW = 0.1255f, LD = 0.122f, LT = 0.00025f;
        Mesh leaf; MeshRenderer leafR; Vector3[] leafV; float leafA; int turnDir, turnBase;
        void BuildLeaf()
        {
            int n = (LX + 1) * (LZ + 1); leafV = new Vector3[n * 2]; var uv = new Vector2[n * 2]; var uv2 = new Vector2[n * 2]; var tri = new List<int>();
            for (int l = 0; l < 2; l++) for (int i = 0; i <= LX; i++) for (int k = 0; k <= LZ; k++)
            {
                int id = l * n + i * (LZ + 1) + k; float s = i / (float)LX, v = k / (float)LZ;
                uv[id] = new Vector2((1.1f + 0.8f * s) / 8f, (3.1f + 0.8f * v) / 4f);   // 图集里“书页”那一格
                uv2[id] = l == 0 ? new Vector2(s, v) : new Vector2(2f + 1f - s, v);   // 墨迹：正面从书脊往外 = 页面从左到右；背面翻到左边后左右对调，u 加 2 表示背面
            }
            for (int i = 0; i < LX; i++) for (int k = 0; k < LZ; k++)
            {
                int a = i * (LZ + 1) + k, b = a + LZ + 1;
                tri.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b }); tri.AddRange(new[] { n + a, n + b + 1, n + a + 1, n + a, n + b, n + b + 1 });   // 正反两层，各朝一面
            }
            leaf.vertices = leafV; leaf.uv = uv; leaf.uv2 = uv2; leaf.SetTriangles(tri, 0);
        }

        // 书页摄影棚：场景下方 60 m 一套和书页上一样的字和小鱼 + 一台正交相机（只拍自己那一层，主相机看不到这一层），只在开始翻页时拍两张
        void BuildStudio()
        {
            studio = new GameObject("PageStudio").transform; studio.SetParent(transform, false); studio.position = new Vector3(0, -60f, 0); studio.rotation = Quaternion.identity;
            var pg = AA.Node(studio, "Text", new Vector3(0, 0.0085f, 0)); pg.localRotation = Quaternion.Euler(90, 0, 0); pgText[2] = pg;
            pgName[2] = TextKit.Text(pg, "", 0.014f, Ink, new Vector3(0, -0.004f, 0), 0.115f, 0.02f); pgInfo[2] = TextKit.Text(pg, "", 0.0095f, InkSoft, new Vector3(0, -0.034f, 0), 0.115f, 0.036f); pgNum[2] = TextKit.Text(pg, "", 0.007f, InkSoft, new Vector3(0, -0.056f, 0), 0.05f, 0.009f);
            pgFish[2] = AA.Node(studio, "Fish", new Vector3(0, 0.0115f, 0.033f));
            var cg = new GameObject("PageCam"); cg.transform.SetParent(studio, false); cg.transform.localPosition = new Vector3(0, 0.2f, 0); cg.transform.localRotation = Quaternion.Euler(90, 0, 0);   // 朝下看：画面右 = +x、上 = +z，和翻页纸的 uv2 对上
            studioCam = cg.AddComponent<Camera>(); studioCam.enabled = false; studioCam.orthographic = true; studioCam.orthographicSize = LD / 2; studioCam.aspect = LW / LD;
            studioCam.nearClipPlane = 0.02f; studioCam.farClipPlane = 0.5f; studioCam.clearFlags = CameraClearFlags.SolidColor; studioCam.backgroundColor = Color.white; studioCam.cullingMask = 1 << StudioLayer;
            studioCam.allowHDR = false; var ucd = cg.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); ucd.allowXRRendering = false; ucd.renderPostProcessing = false; ucd.renderShadows = false;   // 头显上也只渲一张普通图
            inkFront = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32) { name = "PageInkFront", antiAliasing = 4 }; inkBack = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32) { name = "PageInkBack", antiAliasing = 4 };
            var bookMat = pageL ? pageL.GetComponentInChildren<Renderer>()?.sharedMaterial : null;
            leafMat = new Material(AA.Mat("page_leaf")); if (bookMat) { leafMat.SetTexture("_BaseMap", bookMat.GetTexture("_BaseMap")); leafMat.SetColor("_BaseColor", bookMat.GetColor("_BaseColor")); }   // 底色和书页同一张图集
            leafMat.SetTexture("_InkMap", inkFront); leafMat.SetTexture("_InkBack", inkBack); leafR.sharedMaterial = leafMat;
            SetLayer(studio, StudioLayer); foreach (var c in new[] { app.cam, Camera.main }) if (c) c.cullingMask &= ~(1 << StudioLayer);
        }
        static void SetLayer(Transform t, int layer) { t.gameObject.layer = layer; foreach (Transform ch in t) SetLayer(ch, layer); }
        void InkShot(RenderTexture rt, int side, int page)
        {
            if (page < 0) { var keep = RenderTexture.active; RenderTexture.active = rt; GL.Clear(true, true, Color.white); RenderTexture.active = keep; return; }   // 第一页往回翻：背后没有页，白纸
            FillPage(2, side, page); PoseFish(2, 0); SetLayer(studio, StudioLayer); pgName[2].ForceMeshUpdate(); pgInfo[2].ForceMeshUpdate(); pgNum[2].ForceMeshUpdate();
            studioCam.targetTexture = rt; studioCam.Render(); studioCam.targetTexture = null;
        }

        static float PageTop(float x) { x = Mathf.Abs(x); if (x > 0.128f) return -1f; float y = 0.008f; if (x < 0.012f) y -= 0.005f * Mathf.Pow(1 - x / 0.012f, 2); if (x > 0.122f) y -= 0.002f * Mathf.Pow((x - 0.122f) / 0.006f, 2); return y; }   // 书页堆顶面（和建模的 top_y 一致）
        void UpdateLeaf(float th)
        {
            int n = (LX + 1) * (LZ + 1); var p = new Vector2(0.0025f, PageTop(0.0025f) + 0.0003f); float ds = LW / LX;
            for (int i = 0; i <= LX; i++)
            {
                float s = i / (float)LX, ph = Mathf.Clamp(th + turnDir * 0.55f * Mathf.Sin(th) * s * s, 0, Mathf.PI);   // 外沿领先：越往外转得越多
                if (i > 0) p += ds * new Vector2(Mathf.Cos(ph), Mathf.Sin(ph));
                var q = p; float top = PageTop(q.x) + 0.0003f + LT; if (q.y < top) q.y = top;   // 贴着书页堆走，不扎进去
                var nn = new Vector2(-Mathf.Sin(ph), Mathf.Cos(ph)) * (LT * 0.5f);
                for (int k = 0; k <= LZ; k++) { float z = -LD / 2 + LD * k / LZ; int id = i * (LZ + 1) + k; leafV[id] = new Vector3(q.x + nn.x, q.y + nn.y, z); leafV[n + id] = new Vector3(q.x - nn.x, q.y - nn.y, z); }
            }
            leaf.vertices = leafV; leaf.RecalculateNormals(); leaf.RecalculateBounds();
        }

        void TickBook(float dt)
        {
            Hand ph = null; foreach (var h in It.hands) if (h.state == "page" && h.data != null) { ph = h; break; }
            if (ph != null)
            {
                float pr = ph.data.dx / 0.14f;   // dx > 0 = 往左拖；拖 7 cm（过半）= 书页立到书脊正上方
                if (turnDir == 0 && Mathf.Abs(pr) > 0.03f)
                {
                    turnDir = pr > 0 ? 1 : -1; turnBase = G.bookPage; leafA = turnDir > 0 ? 0 : Mathf.PI; foldDone = false;
                    int a0 = turnDir > 0 ? turnBase : turnBase - 1; InkShot(inkFront, 1, a0); InkShot(inkBack, 0, a0 + 1);   // 纸正面 = 左翻前右页，背面 = 下一张的左页
                }
                if (turnDir != 0 && foldDone)
                {
                    float want = turnDir > 0 ? Mathf.Clamp01(pr) * Mathf.PI : Mathf.PI - Mathf.Clamp01(-pr) * Mathf.PI;
                    if (turnDir < 0 && turnBase == 0) want = Mathf.Max(want, Mathf.PI - 0.4f);   // 第一页往回翻：只掀起一点又落回去
                    leafA = Mathf.Lerp(leafA, want, 1 - Mathf.Exp(-dt * 14f));
                }
            }
            else if (turnDir != 0 && foldDone)
            {
                bool done = G.bookPage != turnBase; float goal = (turnDir > 0) == done ? Mathf.PI : 0;   // 翻成了就翻到底，没翻成就落回去
                leafA = Mathf.MoveTowards(leafA, goal, dt * (2.5f + 6f * Mathf.Sin(leafA)));
                if (Mathf.Abs(leafA - goal) < 1e-4f) { turnDir = 0; foldDone = false; }
            }
            // 每一侧显示哪一页、显不显示：纸压在哪一侧，那一侧就藏起立体内容（纸上印着同样的东西）
            int ts = turnDir > 0 ? 1 : 0; if (turnDir != 0 && !foldDone && pgStand[ts] < 0.01f) foldDone = true;   // 纸雕折平了才掀纸
            int A = turnDir > 0 ? turnBase : turnBase - 1;
            int[] want2 = { G.bookPage, G.bookPage }; bool[] on = { true, true }; float[] tgt = { 1, 1 };
            if (turnDir != 0 && !foldDone) { want2[0] = want2[1] = turnBase; tgt[ts] = 0; }
            else if (turnDir != 0) { want2[0] = A; on[0] = A >= 0 && leafA < Mathf.PI - 0.45f; want2[1] = A + 1; on[1] = leafA > 0.45f; }
            for (int i = 0; i < 2; i++)
            {
                if (want2[i] != sideShown[i]) ShowSide(i, want2[i]);   // 换内容只发生在藏着的时候（或换语言），所以直接换
                if (!on[i]) pgStand[i] = 0; else pgStand[i] = Mathf.MoveTowards(pgStand[i], tgt[i], dt * (tgt[i] > pgStand[i] ? 4f : 7f));   // 立起来慢一点、折倒快一点
                pgText[i].localScale = Vector3.one * (on[i] ? 1 : 0.001f);   // 字和纸上印的一模一样，直接出现
                if (on[i]) PoseFish(i, pgStand[i]); else pgFish[i].localScale = Vector3.one * 0.001f;
            }
            leafR.enabled = turnDir != 0 && foldDone; if (leafR.enabled) UpdateLeaf(leafA);
        }

        // 纸雕姿势：u = 1 立在纸上；u = 0 绕身体长轴（书页 x）倒下、压薄、平躺在纸面中间偏上，面向读者的那一面朝上
        public string BookDebug => $"dir={turnDir} fold={foldDone} leaf={leafA:F2} stand={pgStand[0]:F2}/{pgStand[1]:F2} shown={sideShown[0]}/{sideShown[1]} page={G.bookPage}";   // 自检用
        void PoseFish(int slot, float u)
        {
            var t = pgFish[slot]; float k = Mathf.SmoothStep(0, 1, u);
            t.localRotation = Quaternion.Euler(90f * (1 - k), 0, 0); t.localScale = new Vector3(1, 1, Mathf.Lerp(0.03f, 1f, k)); t.localPosition = Vector3.Lerp(pgFlat[slot], pgUp[slot], k);
        }
        // 量一下折平后鱼的包围盒，算出折平时支点该放哪（底面贴纸面 0.3 mm、中心落在页面中间偏上）
        void MeasureFlat(int slot)
        {
            var t = pgFish[slot]; var up = pgUp[slot]; t.localPosition = up; t.localRotation = Quaternion.Euler(90, 0, 0); t.localScale = new Vector3(1, 1, 0.03f);
            var rs = t.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) { pgFlat[slot] = up; return; }
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var par = t.parent; Vector3 mn = par.InverseTransformPoint(b.min), mx = par.InverseTransformPoint(b.max), c = par.InverseTransformPoint(b.center);
            float minY = Mathf.Min(mn.y, mx.y), wantZ = 0.024f;
            pgFlat[slot] = new Vector3(up.x + (up.x - c.x), up.y + (0.0083f - minY), up.z + (wantZ - (c.z - (up.z - 0.033f))));
        }

        void ShowSide(int i, int page) { sideShown[i] = page; FillPage(i, i, page); }
        void FillPage(int slot, int side, int page)
        {
            int spreads = Mathf.CeilToInt(Defs.FISH.Length / 2f), sp = ((page % spreads) + spreads) % spreads;
            if (pgAct[slot] != null) { pgAct[slot].root.gameObject.SetActive(false); pgAct[slot].Destroy(); pgAct[slot] = null; }   // 先关掉再销毁：摄影棚同一帧连拍两张
            int idx = sp * 2 + side; bool ok = idx < Defs.FISH.Length; pgName[slot].text = ""; pgInfo[slot].text = ""; pgNum[slot].text = ok ? (idx + 1).ToString() : ""; if (!ok) return;
            var f = Defs.FISH[idx]; bool got = G.dex.TryGetValue(f.id, out var d); pgName[slot].text = got ? Loc.T(f.zh) : f.legend ? Loc.T("传说") : "？？？"; string stars = new string('★', f.rarity);
            if (got) { var cd = d.conds.Count > 0 ? d.conds[0].Split('|') : null; pgInfo[slot].text = $"{stars}\n{Loc.T("最长")} {Loc.T("{0} 厘米", d.maxLen)}" + (cd != null ? $"\n{TimeZh(cd[0])} · {WeatherZh(cd[1])} · {BaitZh(cd[2])}" : ""); }
            else if (f.legend) pgInfo[slot].text = stars + "\n" + (f.id switch { "thundereel" => Loc.IsEn ? "Storm · Deep · Storm Lure" : "雷雨天 · 深层 · 雷饵", "moonwhale" => Loc.IsEn ? "Clear night · Abyss · Moonlight Lure" : "不下雨的夜 · 深渊 · 月光饵", _ => Loc.IsEn ? "Night · Abyss · carry the Night Lamp" : "夜里 · 深渊 · 带着夜灯" });
            else pgInfo[slot].text = stars + "\n" + Loc.T("还没钓到");
            // 立体小像：钓到了是真模型，没钓到是剪影
            var act = new FishActor(f.id, pgFish[slot], false, null, 2); act.SetSize(0.072f); act.root.localPosition = Vector3.zero; act.root.localRotation = Quaternion.Euler(0, -90, 0); if (!got) act.Silhouette(new Color(0.25f, 0.18f, 0.12f));
            pgAct[slot] = act; pgUp[slot] = new Vector3(slot == 0 ? -0.065f : slot == 1 ? 0.065f : 0, 0.0115f, 0.033f); MeasureFlat(slot); PoseFish(slot, pgStand[slot]);
        }

        void TickHeld()
        {
            foreach (var h in It.hands)
            {
                string want = h.state == "bait" ? h.data.bait : h.state == "item" ? h.data.item : null; held.TryGetValue(h.side, out var cur);   // 不再每帧拼 "b:" + id
                if (cur.t && (cur.key != want || cur.st != h.state)) { Destroy(cur.t.gameObject); cur = default; held.Remove(h.side); }
                if (want != null && !cur.t) { var m = h.state == "bait" ? BaitMesh(h.data.bait, transform) : ItemMesh(Defs.SHOP.First(s => s.id == h.data.item), transform); cur = (want, h.state, m); held[h.side] = cur; }
                if (cur.t)
                {
                    var to = h.pos + Vector3.down * 0.012f;   // “看着它捏”从远处抓的：0.2 秒从原处飞进手里（不瞬移）
                    float k = h.grabFrom.HasValue ? AA.Ease(Mathf.Clamp01((G.time - h.grabT) / 0.2f)) : 1;
                    cur.t.position = k < 1 ? Vector3.Lerp(h.grabFrom.Value, to, k) : to;
                }
            }
        }
    }
}
