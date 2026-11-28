// 封面（MR 开始界面，11-26 用户选定 C 方向）：浮在真实房间里的一组立体实物，不垫大面板。
//   标题：三片手撕和纸（真纸原件九宫格），各贴一段手写墨迹（Resources/UI/title_ink：中文“鱼 / 满 / 堂”，英文“A ROOMFUL / OF / FISH”），
//         前后错开约 10 cm、各自转一点角度；最后一片右下角盖朱印。
//   纸带：金色青海波镂空纸带（Resources/UI/seigaiha.png）在一个倾斜的平面里绕着标题转约 320°，沿路有起伏和扭转。
//   挂签：从纸带前沿垂下的细绳挂着按钮 —— 开始游戏（短冊）/ 设置（绘马）/ 退出游戏（撕纸片）；设置展开时再垂下一个小地球仪 +“切换语言 / Language”签；
//         左边挂署名签（TRIPO 标志 + 另起一行“Tripo XR 出品”）。手靠近时那一枚往人这边凑、荡一下；捏下去荡得更大。
//   两条锦鲤沿 8 字路线在纸片之间穿游；一盏红纸灯笼吊在纸带上。
//   过程：出现（纸片从上方飘落到位、纸带转着展开、挂签一个接一个垂下）→ 开始（整组往上飘走、缩小，鱼游上去）；
//         场景件（屋台、石灯笼、竿架、鹿威し、柜台上的东西）封面阶段藏着，开场时一件件从小长出来。
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace AbyssAngler
{
    public class CoverView : MonoBehaviour
    {
        AAApp app; Game G => app.game; Layout L => app.game.L; Interaction It => app.interaction;
        Transform root, titleRoot, ribbon; float showK, leaveT = -1, appearT; string shownLang; bool quitting; float quitT;
        class Piece { public Transform t; public Vector3 home; public Quaternion rot; public float delay; }
        class Tag { public string key; public Transform t, cord, en, tie; public GameObject zhPaper; public bool onRibbon; public Vector3 anchor, home; public float len, swing, swingV, lean, delay, open = 1; public TextMeshPro label, labelEn; }   // en：英文版横放的纸（开始 / 退出）
        readonly List<Piece> pieces = new(); readonly List<Tag> tags = new(); readonly List<FishActor> koi = new(); readonly List<float> koiBase = new();
        Mesh ribbonMesh; int[] ribbonTris; float ribbonShown = -1; Transform lantern, lanternCord; Vector3 lanternScale;
        const float RibbonGrowT = 2.8f, PieceT0 = 2.3f, TagT0 = 2.9f, KoiT0 = 3.4f;   // 11-27 用户：环形纸带先从后面伸展出来，其它东西再出现
        Tag tStart, tSettings, tQuit, tLang, tCredit;
        static readonly Color Sumi = new(0.11f, 0.08f, 0.07f);

        // ── 墨迹图集（Tools/ui/title_ink.py）──
        [System.Serializable] class InkPiece { public string name; public float[] uv; public float aspect; }
        [System.Serializable] class InkWrap { public InkPiece[] items; }
        InkPiece[] ink;
        InkPiece Ink(string n) { if (ink == null) { var ta = Resources.Load<TextAsset>("UI/title_ink"); ink = ta ? JsonUtility.FromJson<InkWrap>("{\"items\":" + ta.text + "}").items : new InkPiece[0]; } return System.Array.Find(ink, p => p.name == n); }

        static Mesh Quad(float w, float h, float[] uv)
        {
            var m = new Mesh { vertices = new[] { new Vector3(-w / 2, -h / 2), new Vector3(-w / 2, h / 2), new Vector3(w / 2, h / 2), new Vector3(w / 2, -h / 2) },
                               uv = new[] { new Vector2(uv[0], uv[1]), new Vector2(uv[0], uv[3]), new Vector2(uv[2], uv[3]), new Vector2(uv[2], uv[1]) },
                               normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            m.RecalculateBounds(); return m;
        }
        static GameObject MeshGO(Transform parent, string name, Mesh m, Material mat, Vector3 pos)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = pos;
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g;
        }
        /// 细绳：两点之间一根 6 棱的细管（局部坐标）
        static Mesh Cord(Vector3 a, Vector3 b, float r = 0.0011f)
        {
            var d = (b - a).normalized; var s = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized; var u = Vector3.Cross(s, d);
            var v = new List<Vector3>(); var t = new List<int>(); const int n = 6;
            for (int e = 0; e < 2; e++) for (int i = 0; i < n; i++) { float an = i * Mathf.PI * 2 / n; v.Add((e == 0 ? a : b) + (Mathf.Cos(an) * s + Mathf.Sin(an) * u) * r); }
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; t.AddRange(new[] { i, n + i, n + j, i, n + j, j }); }
            var m = new Mesh { vertices = v.ToArray(), triangles = t.ToArray() }; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        // 纸带的中心线（封面局部坐标，原点 = 标题组中心，+z 远离玩家）
        const float RX = 0.46f, RZ = 0.36f, TH0 = 0.35f, TH1 = 0.35f + Mathf.PI * 2 * 0.89f, BAND = 0.07f;
        static readonly Quaternion Tilt = Quaternion.Euler(-24, 0, 10);
        static readonly Quaternion KoiTilt = Quaternion.Euler(-14, 0, 10);   // 前沿压到字的下方、后沿抬到字的后上方，再往右歪一点：纸带绕着标题转，而不是拦腰横过字
        static Vector3 RibbonP(float th) => Tilt * new Vector3(RX * Mathf.Cos(th), 0.035f * Mathf.Sin(2 * th + 0.6f) - 0.02f, RZ * Mathf.Sin(th));
        static Vector3 RibbonUp(float th) { var tg = (RibbonP(th + 0.01f) - RibbonP(th - 0.01f)).normalized; return Quaternion.AngleAxis(Mathf.Sin(th * 1.5f) * 22f, tg) * (Tilt * Vector3.up); }

        Mesh RibbonMesh()
        {
            const int N = 220; var v = new List<Vector3>(); var uvs = new List<Vector2>(); var tri = new List<int>(); float s = 0; Vector3 prev = RibbonP(TH0);
            for (int i = 0; i <= N; i++)
            {
                float th = Mathf.Lerp(TH0, TH1, i / (float)N); var p = RibbonP(th); s += (p - prev).magnitude; prev = p; var up = RibbonUp(th);
                float taper = Mathf.Clamp01(Mathf.Min(i, N - i) / 10f) * 0.4f + 0.6f;   // 两头收窄一点（剪下来的纸带头）
                v.Add(p - up * BAND * 0.5f * taper); v.Add(p + up * BAND * 0.5f * taper);
                float u = s / (BAND * 16f); uvs.Add(new Vector2(u, 0)); uvs.Add(new Vector2(u, 1));   // 一张纹样贴图沿纸带铺 0.9 m（扇形约 5 cm，看得出是青海波）
                if (i > 0) { int a = (i - 1) * 2; tri.AddRange(new[] { a, a + 1, a + 3, a, a + 3, a + 2 }); }
            }
            var m = new Mesh { name = "Ribbon", vertices = v.ToArray(), uv = uvs.ToArray(), triangles = tri.ToArray() }; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        /// 纸带上离 (x, z) 最近的点（挂签从这里垂下来）
        float RibbonTheta(Vector3 local) { float best = 1e9f, bt = TH0; for (int i = 0; i <= 400; i++) { float th = Mathf.Lerp(TH0, TH1, i / 400f); var p = RibbonP(th); float d = (p - local).sqrMagnitude; if (d < best) { best = d; bt = th; } } return bt; }
        Vector3 RibbonNear(Vector3 local) { float best = 1e9f; Vector3 bp = Vector3.zero; for (int i = 0; i <= 400; i++) { var p = RibbonP(Mathf.Lerp(TH0, TH1, i / 400f)); float d = new Vector2(p.x - local.x, p.z - local.z).sqrMagnitude; if (d < best) { best = d; bp = p; } } return bp; }

        // 纸带从右后方那一端（TH0）开始，沿着自己绕过后面、左边，一路长到右前方那一端（TH1）（11-27 用户：环从后面的端头往前慢慢长）
        //   生长的那一头：顶点逐帧插值（不是一格一格冒出来），最后十几格收窄成剪开的纸带头、并往外微微翘起（像正在被抽出来）
        float ribbonK; Vector3[] rbC, rbUp, rbN, rbV; float[] rbW;
        void RevealRibbon(float k)
        {
            ribbonK = k; if (Mathf.Abs(k - ribbonShown) < 1e-4f) return; ribbonShown = k;
            const int N = 220;
            if (rbC == null)
            {
                rbC = new Vector3[N + 1]; rbUp = new Vector3[N + 1]; rbN = new Vector3[N + 1]; rbW = new float[N + 1]; rbV = new Vector3[(N + 1) * 2];
                var v0 = ribbonMesh.vertices;
                for (int i = 0; i <= N; i++) { rbC[i] = (v0[i * 2] + v0[i * 2 + 1]) * 0.5f; rbUp[i] = (v0[i * 2 + 1] - v0[i * 2]) * 0.5f; rbW[i] = 1; }
                for (int i = 0; i <= N; i++) { var tg = rbC[Mathf.Min(N, i + 1)] - rbC[Mathf.Max(0, i - 1)]; rbN[i] = Vector3.Cross(tg.normalized, rbUp[i].normalized); }
            }
            float head = k * N; int hi = Mathf.Min(N, Mathf.CeilToInt(head)); var tri = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                int j = Mathf.Min(i, hi); float f = j == hi && hi > head ? head - Mathf.Floor(head) : 0;   // 最前面那个顶点卡在 head 的位置上
                var c = j == hi && f > 0 ? Vector3.Lerp(rbC[hi - 1], rbC[hi], f) : rbC[j]; var up = rbUp[j];
                float back = head - Mathf.Min(i, head), tip = k < 0.999f ? Mathf.Clamp01(back / 14f) : 1;   // 离生长头多远（格）
                float w = Mathf.Lerp(0.3f, 1f, Mathf.SmoothStep(0, 1, tip)); var lift = rbN[j] * (1 - tip) * (1 - tip) * 0.012f;
                rbV[i * 2] = c - up * w + lift; rbV[i * 2 + 1] = c + up * w + lift;
                if (i >= 1 && i <= hi) for (int q = 0; q < 6; q++) tri.Add(ribbonTris[(i - 1) * 6 + q]);
            }
            ribbonMesh.vertices = rbV; ribbonMesh.SetTriangles(tri, 0); ribbonMesh.RecalculateBounds(); ribbon.gameObject.SetActive(tri.Count > 0 && head > 0.05f);
        }
        float LanternTheta() => Mathf.Lerp(TH0, TH1, ribbonK) - 5.45f;   // >0：纸带已经长过灯笼的位置

        public void Init(AAApp a)
        {
            app = a; root = AA.Node(transform, "Cover", L.coverC); root.rotation = Quaternion.identity;
            titleRoot = AA.Node(root, "Title");
            ribbonMesh = RibbonMesh(); ribbonTris = ribbonMesh.triangles; ribbon = MeshGO(root, "Ribbon", ribbonMesh, AA.Mat("gold_ribbon"), Vector3.zero).transform;
            // 红纸灯笼：吊在纸带右前方
            var lp = AA.Model("ab_lantern"); var lanAt = RibbonP(5.45f);   // 纸带右前方
            if (lp) { var lo = Instantiate(lp, root); lo.name = "CoverLantern"; lantern = lo.transform; lo.transform.localScale *= 0.65f; lanternScale = lo.transform.localScale; lo.transform.localPosition = lanAt + Vector3.down * (0.2f * 0.65f + 0.05f); lanternCord = MeshGO(root, "LanternCord", Cord(lanAt, lanAt + Vector3.down * 0.05f), AA.Mat("rope"), Vector3.zero).transform; }
            // 挂签（位置来自布局，换成封面局部坐标）
            tStart = MakeTag("start", L.titleSign, 0.068f, 0.2f, "strip", 0);
            tSettings = MakeTag("settings", L.menuSettings, 0, 0, "ema", 1);
            tQuit = MakeTag("quit", L.menuQuit, 0.09f, 0.12f, "scrap", 2);
            tLang = MakeTag("lang", L.menuLang, 0.1f, 0.05f, "lang", 3, L.menuSettings + Vector3.down * (0.085f * 0.5f * 0.5f)); tLang.open = 0;
            tCredit = MakeTag("credit", root.position + Tilt * new Vector3(-0.4f, 0, -0.18f) + new Vector3(0, -0.28f, 0), 0.17f, 0.125f, "credit", 4);   // 11-27 用户：署名有点小 → 放大约 40%
            // 两条锦鲤
            foreach (var id in new[] { "copper", "fantail" }) { var k = new FishActor(id, root, false); k.SetSize(id == "copper" ? 0.14f : 0.11f); k.amp = 1.15f; k.freq = 9f; koi.Add(k); koiBase.Add(k.root.localScale.x); }   // 11-26 用户：尾巴要动 —— 巡游摆尾约每秒 1.4 次（9 rad/s），慢游但尾巴一直在甩
            BuildTitle(Loc.IsEn); Relabel();
        }

        Tag MakeTag(string key, Vector3 worldHome, float w, float h, string kind, int order, Vector3? hangFrom = null)
        {
            var home = worldHome - L.coverC; var anchor = hangFrom.HasValue ? hangFrom.Value - L.coverC : RibbonNear(home);
            if (!hangFrom.HasValue) anchor += RibbonUp(RibbonTheta(anchor)) * (-BAND * 0.5f);   // 从纸带下沿垂下
            home = new Vector3(anchor.x, home.y, anchor.z);   // 绳挂重物是竖直的：牌子就在挂点正下方（和布局里的拾取点只差几厘米，拾取半径 11 cm 盖得住）   // 默认从纸带上垂下；语言小牌挂在“设置”绘马的底边
            var t = new Tag { key = key, home = home, anchor = anchor, delay = TagT0 + order * 0.18f, onRibbon = !hangFrom.HasValue };
            t.t = AA.Node(root, "Tag_" + key, home); float top;
            switch (kind)
            {
                case "ema":
                {
                    var ep = AA.Model("ab_ema"); var eo = ep ? Instantiate(ep, t.t) : new GameObject("ema"); eo.transform.localScale *= 0.5f; eo.transform.localPosition = Vector3.zero; eo.transform.localRotation = Quaternion.identity;
                    top = 0.085f * 0.5f; t.label = TextKit.Text(t.t, "", 0.026f, Sumi, new Vector3(0, -0.006f, -0.0034f), 0.1f, 0.04f, true); break;
                }
                case "lang":
                {
                    // 小地球仪（游戏里的地球仪模型，缩小）+ 下面一张和纸签“切换语言 / Language”
                    PropsView.Globe(t.t, t.t.position, 0, 0.537f);   // 球和底座分开，大小和原来一样
                    var sh = PaperKit.Paper(w, h, null, 77); MeshGO(t.t, "Paper", sh.mesh, AA.Mat("washi"), new Vector3(0, -0.035f, 0));
                    t.label = TextKit.Text(t.t, "", sh.content.height * 0.5f, Sumi, new Vector3(sh.content.center.x, -0.035f + sh.content.center.y, -0.0004f), sh.content.width, sh.content.height); top = 0.08f; break;
                }
                case "credit":
                {
                    var sh = PaperKit.Paper(w, h, "scrap", 5); MeshGO(t.t, "Paper", sh.mesh, AA.Mat("washi"), Vector3.zero);
                    float lw = sh.content.width * 0.9f; var logo = Resources.Load<Texture2D>("Brand/tripo_logo_h_800_black");
                    MeshGO(t.t, "Logo", Quad(lw, lw / 4f, new[] { 0f, 0, 1, 1 }), AA.Mat("brand_ink"), new Vector3(sh.content.center.x, sh.content.center.y + sh.content.height * 0.18f, -0.0004f));
                    t.label = TextKit.Text(t.t, "", sh.content.height * 0.24f, Sumi, new Vector3(sh.content.center.x, sh.content.center.y - sh.content.height * 0.28f, -0.0004f), sh.content.width, sh.content.height * 0.34f);
                    top = h / 2; break;
                }
                default:
                {
                    var sh = PaperKit.Paper(w, h, kind == "scrap" ? "scrap" : null, order * 13 + 3); t.zhPaper = MeshGO(t.t, "Paper", sh.mesh, AA.Mat("washi"), Vector3.zero);
                    t.label = TextKit.Text(t.t, "", 0.03f, Sumi, new Vector3(sh.content.center.x, sh.content.center.y, -0.0004f), sh.content.width, sh.content.height, true);
                    top = h / 2 * (kind == "scrap" ? 0.8f : 1);
                    // 英文版（11-27 用户：英文“开始游戏”别竖着，纸可以横过来，别死板）：同一个挂孔下面挂一张横放的纸，开始 / 退出各歪一点
                    float we = key == "start" ? 0.19f : 0.13f, he = key == "start" ? 0.07f : 0.06f;
                    t.en = AA.Node(t.t, "En", new Vector3(0, top - 0.004f, 0)); t.en.localRotation = Quaternion.Euler(0, 0, key == "start" ? -5f : 8f);
                    var she = PaperKit.Paper(we, he, kind == "scrap" ? "scrap" : null, order * 13 + 41); MeshGO(t.en, "Paper", she.mesh, AA.Mat("washi"), new Vector3(0, 0.004f - he / 2, 0));
                    t.labelEn = TextKit.Text(t.en, "", 0.03f, Sumi, new Vector3(she.content.center.x, 0.004f - he / 2 + she.content.center.y, -0.0004f), she.content.width, she.content.height); t.en.gameObject.SetActive(false);
                    break;
                }
            }
            t.len = Mathf.Max(0.02f, anchor.y - (home.y + top));
            t.cord = MeshGO(root, "Cord_" + key, PaperKit.String(Vector3.zero, Vector3.down * (t.len + 0.0075f)), AA.Mat("string"), anchor).transform;
            var loop = MeshGO(t.t, "Loop", PaperKit.Ring(0.0045f), AA.Mat("string"), new Vector3(0, top - 0.004f, 0)); loop.transform.localRotation = Quaternion.Euler(0, 65, 0);   // 绳环从牌子顶边下面的孔里穿过去（斜一点，正面看得出是个环）
            MeshGO(t.t, "Hole", PaperKit.Ring(0.0014f, 0.0009f), AA.Mat("toon_dark"), new Vector3(0, top - 0.004f, -0.0012f));   // 孔
            if (!hangFrom.HasValue) { var th = RibbonTheta(anchor); var tie = MeshGO(ribbon, "Tie_" + key, PaperKit.Ring(0.006f, 0.0009f), AA.Mat("string"), anchor + RibbonUp(th) * 0.004f); tie.transform.localRotation = Quaternion.LookRotation((RibbonP(th + 0.01f) - RibbonP(th - 0.01f)).normalized, RibbonUp(th)); t.tie = tie.transform; }   // 系结：在纸带下沿绕一圈套住（环的轴沿纸带走向）   // 挂点：在纸带下沿绕一圈系住
            tags.Add(t); return t;
        }

        void BuildTitle(bool en)
        {
            foreach (var p in pieces) Destroy(p.t.gameObject); pieces.Clear(); shownLang = en ? "en" : "zh";
            // (墨迹名, 纸宽, 纸高, 位置, 偏航, 侧倾)：前后错开、高低错落、角度各不相同（封面局部坐标）
            var spec = en
                ? new[] { ("en_0", 0.31f, 0.095f, new Vector3(-0.07f, 0.13f, -0.07f), 10f, 4f), ("en_1", 0.09f, 0.08f, new Vector3(-0.19f, 0.02f, -0.02f), 6f, -8f), ("en_2", 0.36f, 0.2f, new Vector3(0.05f, -0.035f, 0.05f), -9f, -2.5f) }   // 11-26 用户嫌英文排得难看：FISH 放大当主角，A ROOMFUL 斜在左上，OF 塞在两者之间
                : new[] { ("zh_0", 0.27f, 0.29f, new Vector3(-0.19f, 0f, -0.1f), 14f, -6f), ("zh_1", 0.2f, 0.23f, new Vector3(0.02f, 0.14f, 0.02f), -5f, 4f), ("zh_2", 0.21f, 0.24f, new Vector3(0.2f, -0.04f, 0.12f), -16f, -3f) };
            for (int i = 0; i < spec.Length; i++)
            {
                var (n, w, h, pos, yaw, roll) = spec[i]; var ip = Ink(n);
                var t = AA.Node(titleRoot, "Piece_" + n, pos); var rot = Quaternion.Euler(0, yaw, roll); t.localRotation = rot;
                var sh = PaperKit.Paper(w, h, null, 101 + i * 17); MeshGO(t, "Paper", sh.mesh, AA.Mat("washi"), Vector3.zero);
                if (ip != null)
                {
                    var c = sh.content; float iw = c.width, ih = iw / ip.aspect; if (ih > c.height) { ih = c.height; iw = ih * ip.aspect; }
                    MeshGO(t, "Ink", Quad(iw, ih, ip.uv), AA.Mat("title_ink"), new Vector3(c.center.x, c.center.y, -0.0004f));
                    if (i == spec.Length - 1) PaperKit.Seal(t, "square1", 0.028f, new Vector3(c.xMax - 0.006f, c.yMin + 0.008f, -0.0006f), -6);
                }
                pieces.Add(new Piece { t = t, home = pos, rot = rot, delay = PieceT0 + i * 0.25f });
            }
        }

        void Relabel()
        {
            bool en = Loc.IsEn;
            string V(string s) => en ? s : string.Join("\n", s.ToCharArray());   // 中文竖写（短冊、纸片），英文横写
            tStart.label.text = V(Loc.T(G.HasSave() ? "继续游戏" : "开始游戏")); tQuit.label.text = V(Loc.T("退出游戏"));
            foreach (var t in new[] { tStart, tQuit }) { t.label.lineSpacing = -18; t.en.gameObject.SetActive(en); t.zhPaper.SetActive(!en); t.label.gameObject.SetActive(!en); t.labelEn.font = TextKit.Body; }   // 中文竖写在短冊 / 纸片上，英文换成横放的纸
            tStart.labelEn.text = Loc.T(G.HasSave() ? "继续游戏" : "开始游戏"); tQuit.labelEn.text = Loc.T("退出游戏");
            tSettings.label.text = Loc.T("设置"); tLang.label.text = "切换语言 / Language"; tCredit.label.text = Loc.T("Tripo XR 出品");
            foreach (var t in tags) if (t.label) t.label.font = (t == tLang || t == tCredit || en) ? TextKit.Body : TextKit.Brush;
        }

        // ── 场景件的出现：封面阶段藏着（标题区不出现游戏场景），开场时一件件从小长出来（离玩家近的先长）──
        class Grow { public Transform t; public Vector3 s0; public float delay; }
        readonly List<Grow> grows = new(); readonly HashSet<Transform> growSet = new(); float growT = -1; bool hidden; Transform[] growRoots;
        /// <summary>把场景件登记进来（11-28 用户：回到封面货架上还留着东西 —— 原来只在第一次登记，后来才生成的东西（换了档位重做的线轴、鱼篓里的鱼……）不在名单里）。
        /// 封面阶段每帧扫一遍，新出现的一律登记并藏起来。</summary>
        void CaptureGrows(bool hideNew)
        {
            growRoots ??= new[] { AA.Root("Stall")?.transform, AA.Root("StoneLantern")?.transform, AA.Root("RodStand")?.transform, app.props ? app.props.transform : null };
            grows.RemoveAll(g => !g.t); growSet.RemoveWhere(t => !t);
            foreach (var r in growRoots)
            {
                if (!r) continue;
                foreach (Transform c in r)
                {
                    if (growSet.Contains(c)) continue; growSet.Add(c);
                    var g = new Grow { t = c, s0 = c.localScale, delay = 0.5f + 0.32f * new Vector2(c.position.x, c.position.z).magnitude }; grows.Add(g);
                    if (hideNew) c.localScale = g.s0 * 0.0001f;
                }
            }
        }
        void TickGrow(float dt, bool title)
        {
            if (grows.Count == 0) CaptureGrows(false);
            if (title) { if (!hidden) { foreach (var g in grows) if (g.t) g.t.localScale = g.s0 * 0.0001f; hidden = true; } CaptureGrows(true); growT = -1; return; }
            if (!hidden) return;
            if (growT < 0) growT = 0; growT += dt; bool done = true;
            foreach (var g in grows)
            {
                if (!g.t) continue; float x = Mathf.Clamp01((growT - g.delay) / 0.7f); if (x < 1) done = false;
                float k = x <= 0 ? 0.0001f : 1 + 2.2f * Mathf.Pow(x - 1, 3) + 1.2f * Mathf.Pow(x - 1, 2);   // 稍微冲过头再回到原大小（ease-out-back）
                g.t.localScale = g.s0 * Mathf.Max(0.0001f, k);
            }
            if (done) { foreach (var g in grows) if (g.t) g.t.localScale = g.s0; hidden = false; }
        }

        public void OnEvent(GameEvent e)
        {
            switch (e.type)
            {
                case "intro": leaveT = 0; break;
                case "button": foreach (var t in tags) if (Near(t) < 0.12f) t.swingV += 3.2f; break;
                case "quit": quitting = true; quitT = 0; break;
            }
        }
        float Near(Tag t) { float d = 9; foreach (var h in It.hands) if (h.present) d = Mathf.Min(d, Vector3.Distance(h.pos, root.TransformPoint(t.home))); if (It.Looked(t.key)) d = Mathf.Min(d, 0.1f); return d; }   // 眼睛看着的挂签也凑过来

        public void DebugReplay() { appearT = 0; leaveT = -1; ribbonShown = -1; }   // 自检：重放出现过程
        public float AppearT => appearT;
        public void Tick(float dt)
        {
            bool title = G.phase == "title";
            if (title && leaveT >= 0 && showK < 0.01f) { leaveT = -1; appearT = 0; }        // 回到封面（重开）
            if (!title && (leaveT < 0 || leaveT > 1.7f) && showK < 0.01f) { root.gameObject.SetActive(false); foreach (var k in koi) k.Show(false); TickGrow(dt, false); return; }   // 离场结束整组关掉（11-26 用户：进游戏后标题还挂在天花板上）
            root.gameObject.SetActive(true);
            if (shownLang != (Loc.IsEn ? "en" : "zh")) { BuildTitle(Loc.IsEn); Relabel(); }
            if (Prewarm.Done || Time.realtimeSinceStartup > 8f) appearT += dt; float time = Time.time;   // 预热做完才演出场；最多等到开机 8 秒（预热在头显上万一出错，封面也一定出来、能点）   // 11-28：开机预热（把所有材质 / 模型 / 特效先画一帧）做完才开始演出场
            // 出现 / 离开
            if (leaveT >= 0) { leaveT += dt; showK = Mathf.Max(0, 1 - leaveT / 1.6f); }
            else showK = Mathf.Min(1, appearT / 2.4f);
            float up = leaveT >= 0 ? AA.Ease(Mathf.Clamp01(leaveT / 1.6f)) * 0.7f : 0;
            root.position = L.coverC + Vector3.up * up;
            // 标题纸片：从上方飘落到位，平时极轻地呼吸飘动
            foreach (var p in pieces)
            {
                float k = AA.Ease(Mathf.Clamp01((appearT - p.delay) / 1.3f)); if (leaveT >= 0) k = Mathf.Min(k, showK * 1.2f);
                p.t.localPosition = p.home + new Vector3(0, (1 - k) * 0.12f + Mathf.Sin(time * 0.7f + p.delay * 5) * 0.004f, 0);
                p.t.localRotation = p.rot * Quaternion.Euler(Mathf.Sin(time * 0.5f + p.delay * 3) * 1.2f, (1 - k) * 25f, Mathf.Sin(time * 0.6f + p.delay) * 0.8f);
                p.t.localScale = Vector3.one * Mathf.Max(0.001f, k);
            }
            // 纸带：转着展开，平时极慢地转
            float rk = Mathf.SmoothStep(0, 1, Mathf.Clamp01(appearT / RibbonGrowT)); if (leaveT >= 0) rk = Mathf.Min(rk, showK);
            RevealRibbon(rk);   // 从后面那一端沿着环一路长到前面（离开时原路收回）
            ribbon.localRotation = Quaternion.Euler(0, Mathf.Sin(time * 0.2f) * 1.5f, 0); ribbon.localScale = Vector3.one;
            if (lantern) { float lk = AA.Ease(Mathf.Clamp01((LanternTheta() - 0.02f) * 6f)); lantern.localScale = lanternScale * Mathf.Max(0.001f, lk); lanternCord.gameObject.SetActive(lk > 0.01f); }   // 纸带伸到灯笼那里，灯笼才垂下来
            // 挂签：一个接一个垂下；手靠近往人这边凑、荡一下
            tLang.open = Mathf.MoveTowards(tLang.open, It.menuSettings && title ? 1 : 0, dt * 2.5f);
            foreach (var t in tags)
            {
                float k = AA.Ease(Mathf.Clamp01((appearT - t.delay) / 0.9f)) * (t == tLang ? AA.Ease(tLang.open) : 1); if (leaveT >= 0) k = Mathf.Min(k, showK);
                float near = t == tCredit ? 9 : Near(t); float lean = near < 0.12f ? 1 : 0; t.lean = Mathf.MoveTowards(t.lean, lean, dt * 4);
                t.swingV += (-t.swing * 30f - t.swingV * 2.2f) * dt + (lean > 0 && t.lean < 0.99f ? dt * 2f : 0); t.swing += t.swingV * dt;
                float len = t.len * k + 0.002f; var anc = t.onRibbon ? ribbon.localRotation * (t.anchor * ribbon.localScale.x) : t.anchor;   // 挂点跟着纸带当前的姿态走（纸带会轻轻转）
                var sw = Quaternion.Euler(t.swing * 9f - t.lean * 10f, 0, Mathf.Sin(time * 0.8f + t.delay * 4) * 1.5f + t.swing * 4f);   // 绕挂点荡；凑过来时下沿往人这边翘
                t.t.localPosition = anc + sw * (t.home - t.anchor) * (len / Mathf.Max(0.001f, t.len)) + new Vector3(0, 0, -0.015f * t.lean);
                t.t.localRotation = sw; t.t.localScale = Vector3.one * Mathf.Max(0.001f, Mathf.Min(1, k * 1.5f));
                t.cord.localPosition = anc; t.cord.localRotation = Quaternion.FromToRotation(Vector3.down, (sw * (t.home - t.anchor)).normalized + Vector3.zero); t.cord.localScale = new Vector3(1, len / Mathf.Max(0.001f, t.len), 1);
                t.t.gameObject.SetActive(k > 0.01f); t.cord.gameObject.SetActive(k > 0.01f); if (t.tie) t.tie.gameObject.SetActive(k > 0.01f);   // 绳结和签一起出现
            }
            // 锦鲤：8 字路线，从 鱼 前面 / 堂 后面、满 下面的空当穿过
            for (int i = 0; i < koi.Count; i++)
            {
                float ph = time * 0.42f + i * Mathf.PI * 0.5f; Vector3 P(float a) => KoiTilt * new Vector3(0.4f * Mathf.Cos(a), 0.14f + 0.02f * Mathf.Sin(2 * a) + i * 0.035f, 0.3f * Mathf.Sin(a));   // 贴着标题绕游的小椭圆（收在纸带圈里）；中英两套排版下鱼身离纸片 / 纸带 / 挂签区最近 5.6 cm（Tools/ui/cover_koi_clearance.py）
                var p = P(ph); var d = P(ph + 0.02f) - p; var k = koi[i];
                k.root.localPosition = p + Vector3.up * up * 0.6f; k.Face(root.TransformDirection(d.normalized), 8f, dt);   // 平滑转向 + 转弯带身子
                float kk = AA.Ease(Mathf.Clamp01((appearT - KoiT0 - i * 0.4f) / 1.0f)); if (leaveT >= 0) kk = Mathf.Min(kk, showK);
                k.root.localScale = Vector3.one * koiBase[i] * Mathf.Max(0.001f, kk); k.Show(kk > 0.01f); k.Tick(dt);
            }
            if (quitting) { quitT += dt; if (quitT > 0.6f) { quitting = false; AA.QuitApp(); } }
            TickGrow(dt, title);
        }
    }
}
