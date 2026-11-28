// 第一天玩中学的表现（纸签在 UIView，锚点共用 UIView.Anchor）：
//   引路小锦鲤：教学开始时从池子里跃出来，游到这一步要碰的东西旁边绕圈（饵盒 → 池子上方 → 浮漂 → 鱼篓），教完先陪到告示板，再游回池子里。
//               代替箭头和发光描边：玩家跟着鱼看过去就知道该碰哪里。
//   示范手：和纸剪的一只手（张开 / 捏住两帧，按捏合点对齐，换帧时指尖不跳），玩家在这一步愣着的时候，在目标旁边比划一遍动作：
//               捏饵 = 从饵盒上方落下、捏住、提起来；抛饵 = 捏着从饵盒移到池子上方、松开；提钩 = 面前捏一下往回带；
//               收线 = 捏着往回拉、再送回去；放鱼 = 在鱼那里捏住、移到鱼篓上方、松开。出现和收起都是纸片展开 / 折起（缩放）。
using UnityEngine;

namespace AbyssAngler
{
    public class TutorialView : MonoBehaviour
    {
        AAApp app; Game G => app.game; Interaction It => app.interaction; Layout L => app.game.L; Tutorial T => It.tutorial;

        // ── 引路锦鲤 ──
        FishActor koi; Vector3 kPos, kVel, legTgt; float kScale, kBase, orbitA, byeT = -1, legFromY; bool kOut;
        // ── 示范手 ──
        Transform hand; Mesh handMesh; Vector2[] handUV; float handK, demoT; bool handPinch; int lastChanges = -1;
        const float HandSize = 0.13f, PivotU = 0.30f, PivotV = 0.62f;   // 和 Tools/ui/tut_hand.py 的 PX / 1 − PY 一致

        public void Init(AAApp a)
        {
            app = a;
            koi = new FishActor("copper", transform, false, null, 1); koi.SetSize(0.09f); kBase = koi.root.localScale.x; koi.amp = 1.1f; koi.freq = 8f; koi.Show(false); koi.root.name = "GuideKoi"; var lodN = koi.root.Find("LOD1"); if (lodN) lodN.name = "Body";   // 改名：穿模巡检会跳过 LOD1+ 的节点，引路锦鲤要参与巡检
            // 示范手：一张四边形（支点 = 捏合点），AA/Paper 和纸材质，双面、毛边裁切
            hand = new GameObject("TutHand").transform; hand.SetParent(transform, false);
            handMesh = new Mesh { name = "tut_hand" };
            float w = HandSize, x0 = -PivotU * w, y0 = -PivotV * w;
            handMesh.vertices = new[] { new Vector3(x0, y0, 0), new Vector3(x0 + w, y0, 0), new Vector3(x0, y0 + w, 0), new Vector3(x0 + w, y0 + w, 0) };
            handUV = new Vector2[4]; SetFrame(false); handMesh.triangles = new[] { 0, 2, 1, 1, 2, 3 }; handMesh.RecalculateNormals(); handMesh.RecalculateBounds();
            hand.gameObject.AddComponent<MeshFilter>().sharedMesh = handMesh;
            var mat = new Material(AA.Mat("washi")) { name = "tut_hand" }; mat.SetTexture("_BaseMap", Resources.Load<Texture2D>("UI/tut_hand")); mat.SetColor("_BaseColor", Color.white);   // AA/Paper：和纸签同一种纸（双面、毛边裁切、两档明暗）
            hand.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat; hand.gameObject.SetActive(false);
        }

        void SetFrame(bool pinch)
        {
            handPinch = pinch; float u0 = pinch ? 0.5f : 0f;
            handUV[0] = new Vector2(u0, 0); handUV[1] = new Vector2(u0 + 0.5f, 0); handUV[2] = new Vector2(u0, 1); handUV[3] = new Vector2(u0 + 0.5f, 1); handMesh.uv = handUV;
        }

        // 这一步锦鲤要去哪儿（真正要碰的东西）
        Vector3 KoiTarget()
        {
            var fl = G.rod.at ?? L.holeC;
            if (T.Intro != null) return T.Intro switch   // 教完以后的功能介绍：游到那个东西旁边绕圈
            {
                "clock" => L.BoardClock + new Vector3(0.24f, 0.04f, 0), "teru" => L.TeruBody + new Vector3(0.2f, -0.05f, 0), "room" => app.ui.Anchor("show") + new Vector3(0, 0.2f, 0),   // 绕圈半径 10 cm + 鱼身半长：离物件至少 24 cm 外
                "book" => L.book + new Vector3(0.18f, 0.2f, 0), "cat" => L.CatTouch + new Vector3(0.22f, 0.16f, 0), _ => app.ui.Anchor("board") + Vector3.up * 0.1f
            };
            if (!T.Active) return app.ui.Anchor("board") + Vector3.up * 0.12f;   // 教完：陪到告示板
            return T.Step switch
            {
                "bait" => app.ui.Anchor("baitBox") + Vector3.up * 0.1f,   // 在纸签上方绕
                "cast" => new Vector3(L.holeC.x, L.waterY + 0.5f, L.holeC.z),
                "choose" => L.basket.c + Vector3.up * (L.basket.h + 0.13f),
                "sell" => G.basket.Count > 0 && !System.Array.Exists(It.hands, h => h.state == "fish") ? L.basket.c + Vector3.up * 0.2f : L.scalePan + Vector3.up * 0.16f,   // 先到鱼篓、拿起鱼后去秤
                "shop" => System.Array.Exists(It.hands, h => h.state == "item") ? new Vector3(-0.25f, 1.25f, 0) : L.ShelfSlot(System.Array.FindIndex(Defs.SHOP, s => s.id == "shrimp")) + new Vector3(0.14f, 0.06f, 0),
                "again" => app.ui.Anchor("board") + Vector3.up * 0.1f,
                "deliver" => L.orderBox + Vector3.up * 0.22f,
                "fight" => new Vector3(fl.x, L.waterY + 0.42f, fl.z),
                _ => new Vector3(fl.x, L.waterY + 0.45f, fl.z),   // 等 / 提钩：浮漂上方（高过池边石头）
            };
        }
        public string Debug => "koi out=" + kOut + " pos=" + kPos.ToString("F2") + " 目标=" + (kOut ? KoiTarget().ToString("F2") : "-") + " bye=" + byeT.ToString("F1") + " 示范手=" + handK.ToString("F2") + (handPinch ? "捏" : "张") + " @" + hand.position.ToString("F2");   // 自检用
        Vector3 PondIn => new Vector3(L.holeC.x, L.waterY - 0.02f, L.holeC.z);

        public void Tick(float dt)
        {
            TickKoi(dt); TickHand(dt);
        }

        void TickKoi(float dt)
        {
            bool want = T.Active || T.Intro != null;
            if (!want && kOut && byeT < 0 && G.hints.Contains("tut")) byeT = 0;   // 刚教完：陪去告示板，5 秒后回池子
            if (byeT >= 0) { byeT += dt; if (byeT < 8f) want = true; }
            if (want && !kOut)   // 出场：从池子里跃出来
            {
                kOut = true; kPos = PondIn; kVel = Vector3.up * 0.9f; kScale = 0.001f; app.fx.Splash(new Vector3(L.holeC.x, L.waterY, L.holeC.z), 0.5f);
            }
            if (!kOut) return;
            Vector3 tgt; float r = 0.1f;
            bool going = !want;   // 回池子
            if (going) { tgt = PondIn + Vector3.down * 0.1f; r = 0; }
            else tgt = KoiTarget();
            // 绕着目标游一个小圈（略有上下起伏）；离得远时先抬高一点再过去（不贴着摊子上的东西穿）
            Vector3 aim = tgt;
            float dist = new Vector2(kPos.x - tgt.x, kPos.z - tgt.z).magnitude;   // 水平距离：到了目标上空就降下来绕圈
            if (r > 0 && dist < 0.3f) { orbitA += dt * 1.5f; aim = tgt + new Vector3(Mathf.Cos(orbitA) * r, 0.015f * Mathf.Sin(orbitA * 2), Mathf.Sin(orbitA) * r); }
            if ((tgt - legTgt).sqrMagnitude > 0.0025f) { legTgt = tgt; legFromY = kPos.y; }   // 换了目标：记下这一程出发的高度
            if (r > 0 && dist >= 0.3f) aim.y = Mathf.Max(aim.y, Mathf.Max(legFromY, tgt.y) + 0.12f);   // 远程先抬到“出发点和目标较高者 + 12 cm”再过去（不能用当前高度，否则越抬越高）
            var want_v = Vector3.ClampMagnitude((aim - kPos) * 2.4f, going ? 0.7f : 0.55f);
            kVel = Vector3.Lerp(kVel, want_v, 1 - Mathf.Exp(-dt * 3.2f)); kPos += kVel * dt;
            // 回到水面：一头扎进去，溅一下，收起
            if (going && kPos.y < L.waterY + 0.02f) { app.fx.Splash(new Vector3(kPos.x, L.waterY, kPos.z), 0.4f); kOut = false; byeT = -1; koi.Show(false); return; }
            kScale = Mathf.MoveTowards(kScale, 1, dt * 3f);
            koi.root.position = kPos; koi.root.localScale = Vector3.one * kBase * Mathf.Max(0.001f, Mathf.SmoothStep(0, 1, kScale));
            var dir = kVel.sqrMagnitude > 0.0004f ? kVel.normalized : koi.root.forward; koi.Face(dir, 6f, dt);
            koi.Show(true); koi.Tick(dt);
        }

        // ── 示范手：每一步一段循环动作（u 从 0 到 1），返回位置和捏没捏 ──
        bool Demo(string step, float u, out Vector3 p, out bool pinch)
        {
            p = Vector3.zero; pinch = false;
            Vector3 head = G.head, fl = G.rod.at ?? L.holeC;
            Vector3 toward(Vector3 a, float k) { var d = a - head; d.y = 0; return head + d.normalized * k; }
            static float E(float x) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(x));
            switch (step)
            {
                case "bait":
                {
                    var s = L.BaitSlot(1); var top = s + Vector3.up * 0.09f;
                    if (u < 0.35f) p = Vector3.Lerp(top, s + Vector3.up * 0.015f, E(u / 0.35f));
                    else if (u < 0.5f) { p = s + Vector3.up * 0.015f; pinch = u > 0.42f; }
                    else { p = Vector3.Lerp(s + Vector3.up * 0.015f, top, E((u - 0.5f) / 0.35f)); pinch = true; }
                    return true;
                }
                case "cast":
                {
                    var a = L.baitBox.c + Vector3.up * 0.16f; var b = new Vector3(L.holeC.x, L.waterY + 0.45f, L.holeC.z);
                    var mid = (a + b) * 0.5f + Vector3.up * 0.1f;
                    float k = E(u / 0.6f); p = Vector3.Lerp(Vector3.Lerp(a, mid, k), Vector3.Lerp(mid, b, k), k);   // 一道弧线移到池子上方
                    pinch = u < 0.66f; return true;   // 到了就松开
                }
                case "hookset":
                {
                    var f0 = toward(fl, 0.36f) + Vector3.down * 0.42f; var back = toward(fl, 0.2f) + Vector3.down * 0.36f;
                    if (u < 0.3f) p = f0; else p = Vector3.Lerp(f0, back, E((u - 0.3f) / 0.2f));
                    pinch = u > 0.22f && u < 0.85f; return true;
                }
                case "fight":
                {
                    if (T.Sub == "breath") return false;
                    var f0 = toward(fl, 0.4f) + Vector3.down * 0.42f; var back = toward(fl, 0.2f) + Vector3.down * 0.36f;
                    if (T.Sub == "give") { p = Vector3.Lerp(back, f0, E(u / 0.7f)); pinch = true; return true; }   // 线红了：往池子那边送
                    p = u < 0.5f ? Vector3.Lerp(f0, back, E(u / 0.45f)) : Vector3.Lerp(back, f0, E((u - 0.5f) / 0.45f)); pinch = true; return true;
                }
                case "intro":
                {
                    Vector3 at = T.Intro switch { "clock" => L.BoardClock, "teru" => L.TeruBody, "book" => L.book + new Vector3(0.03f, 0.03f, 0.05f), "cat" => L.CatTouch, _ => app.ui.Anchor("show") };
                    if (T.Intro == "room")   // 放进房间：在鱼那里捏住，往空中一带，松手
                    {
                        var b0 = at + new Vector3(0.25f, 0.2f, -0.1f);
                        if (u < 0.2f) { p = at; pinch = u > 0.12f; } else { p = Vector3.Lerp(at, b0, E((u - 0.2f) / 0.5f)); pinch = u < 0.75f; }
                        return true;
                    }
                    var from = at + (G.head - at).normalized * 0.14f + Vector3.down * 0.04f;   // 从人这边伸过去点一下
                    if (u < 0.45f) p = Vector3.Lerp(from, at, E(u / 0.45f)); else p = Vector3.Lerp(at, from, E((u - 0.65f) / 0.35f));
                    pinch = u > 0.42f && u < 0.62f; return true;
                }
                case "sell":
                {
                    var a0 = L.basket.c + Vector3.up * 0.06f; var b0 = L.scalePan + Vector3.up * 0.05f; var mid = (a0 + b0) * 0.5f + Vector3.up * 0.12f;
                    if (u < 0.2f) { p = a0; pinch = u > 0.12f; }
                    else { float k = E((u - 0.2f) / 0.55f); p = Vector3.Lerp(Vector3.Lerp(a0, mid, k), Vector3.Lerp(mid, b0, k), k); pinch = u < 0.8f; }
                    return true;
                }
                case "shop":
                {
                    var s = L.ShelfSlot(System.Array.FindIndex(Defs.SHOP, x => x.id == "shrimp")); var b0 = new Vector3(-0.3f, 1.25f, s.z * 0.5f);
                    if (u < 0.25f) { p = s + Vector3.right * 0.02f; pinch = u > 0.15f; }
                    else { p = Vector3.Lerp(s, b0, E((u - 0.25f) / 0.5f)); pinch = u < 0.85f; }
                    return true;
                }
                case "deliver":
                {
                    var a0 = app.ui.Anchor("show") + Vector3.down * 0.04f; var b0 = L.orderBox + Vector3.up * 0.1f; var mid = (a0 + b0) * 0.5f + Vector3.up * 0.1f;
                    if (u < 0.2f) { p = a0; pinch = u > 0.12f; }
                    else { float k = E((u - 0.2f) / 0.55f); p = Vector3.Lerp(Vector3.Lerp(a0, mid, k), Vector3.Lerp(mid, b0, k), k); pinch = u < 0.8f; }
                    return true;
                }
                case "choose":
                {
                    var a = app.ui.Anchor("show") + Vector3.down * 0.04f; var b = L.basket.c + Vector3.up * (L.basket.h + 0.04f);   // 篓口上方一点松手
                    if (u < 0.2f) { p = a; pinch = u > 0.12f; }
                    else { var mid = (a + b) * 0.5f + Vector3.up * 0.08f; float k = E((u - 0.2f) / 0.55f); p = Vector3.Lerp(Vector3.Lerp(a, mid, k), Vector3.Lerp(mid, b, k), k); pinch = u < 0.8f; }
                    return true;
                }
            }
            return false;
        }

        // 玩家愣着（这一步待了一会儿、手没在做对的事）才出来比划；提钩要快，马上出来
        bool WantDemo()
        {
            if (T.Intro != null && T.Intro != "orders") return T.stepTIntro > 3f;   // 介绍：玩家愣着 3 秒，示范手过去点一下
            if (!T.Active) return false;
            string s = T.Step; float t = T.stepT;
            if (s is "choose" or "sell" or "deliver" && System.Array.Exists(It.hands, h => h.state == "fish")) return false;   // 已经捏住鱼了
            if (s == "shop" && System.Array.Exists(It.hands, h => h.state == "item")) return false;
            if (s == "again") return false;   // 再钓一条：前面教过了，只挂纸签
            return s switch { "hookset" => t > 0.4f, "fight" => t > 1.5f, "wait" => false, _ => t > 2.5f };
        }

        void TickHand(float dt)
        {
            if (T.changes != lastChanges) { lastChanges = T.changes; demoT = 0; }
            bool show = WantDemo(); Vector3 p = hand.position; bool pinch = handPinch;
            if (show)
            {
                float period = T.Step switch { "cast" => 2.6f, "choose" or "sell" or "deliver" => 2.8f, "shop" => 2.4f, "fight" => 1.8f, "hookset" => 1.6f, _ => 2.2f };
                demoT += dt; float u = Mathf.Min(1f, (demoT % (period + 0.6f)) / period);   // 每遍做完停 0.6 秒（停在最后的姿势）
                if (!Demo(T.Active ? T.Step : "intro", u, out p, out pinch)) show = false;
            }
            handK = Mathf.MoveTowards(handK, show ? 1 : 0, dt * (show ? 4f : 6f));
            if (handK <= 0.001f) { if (hand.gameObject.activeSelf) hand.gameObject.SetActive(false); return; }
            if (!hand.gameObject.activeSelf) hand.gameObject.SetActive(true);
            if (show) { hand.position = p; if (pinch != handPinch) SetFrame(pinch); }
            var cam = app.cam.transform.position; hand.rotation = Quaternion.LookRotation(hand.position - cam, Vector3.up);   // 正对玩家
            hand.localScale = new Vector3(1, Mathf.SmoothStep(0, 1, handK), 1);   // 纸片竖着展开 / 折起
        }
    }
}
