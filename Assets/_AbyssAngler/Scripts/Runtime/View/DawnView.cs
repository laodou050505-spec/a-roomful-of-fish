// 天亮结算（11-27 用户：结算面板很丑；别在钓鱼时弹；出来前要有时钟指针转动的过程）
//   时钟：一块圆木牌（晨 / 午 / 昏 / 夜 四个刻字），指针平时不出现。天亮的时刻到了：木牌从屋檐下垂下来，
//         指针停在“夜”附近轻轻抖（手头这竿还没收完时，下面挂一张小签“天快亮了，收完这一竿”）；
//         收完竿后指针“嗒、嗒”走过最后一段、转到“晨”，木牌轻轻一荡 —— 然后下面的挂轴展开。
//   挂轴：上下两根木轴夹一张和纸，从上往下慢慢展开；题字“天亮了”毛笔，下面几行：第几天、今日收入、完成订单、新收录、明日天气；
//         右下盖朱印；最下面一张小签“捏一下，下一天”。捏了以后挂轴往上卷回去、木牌收上去。
// 位置：玩家面前偏上（展示鱼的位置附近），永远正对玩家。
using System.Linq;
using TMPro;
using UnityEngine;

namespace AbyssAngler
{
    public class DawnView : MonoBehaviour
    {
        AAApp app; Game G => app.game; Layout L => app.game.L;
        Transform root, clock, hand, scroll, paper, rodBottom, content, waitTag; TextMeshPro head, waitText; readonly TextMeshPro[] lines = new TextMeshPro[6]; TextMeshPro titleText;
        float clockK, unroll, handA = 270, handV, sway, swayV, lastTickA; bool wasEnd; readonly TextMeshPro[] marks = new TextMeshPro[4]; int markLang = -1;
        static readonly Color Ink = new(0.13f, 0.06f, 0.03f), Soft = new(0.32f, 0.2f, 0.12f), Shu = new(0.78f, 0.17f, 0.1f);
        const float PW = 0.34f, PH = 0.48f, RodW = 0.4f;   // 挂轴纸宽 / 纸高 / 木轴长

        static GameObject Mesh(Transform p, string n, Mesh m, Material mat, Vector3 pos)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false); g.transform.localPosition = pos;
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g;
        }

        public void Init(AAApp a)
        {
            app = a; root = AA.Node(transform, "Dawn"); var wood = AA.Mat("sign_wood"); var dark = AA.Mat("toon_wood_dark");
            // ── 时钟木牌：圆木板 + 四个刻字 + 指针 + 铜钉，两根绳挂着 ──
            clock = AA.Node(root, "Clock", new Vector3(0, 0.08f, 0));
            Mesh(clock, "Disc", PaperKit.Plank(0.16f, 0.16f, 0.014f, 0.08f, 0.003f), wood, Vector3.zero);
            string[] marks = { "晨", "午", "昏", "夜" };
            for (int i = 0; i < 4; i++)
            {
                float an = (90 - i * 90) * Mathf.Deg2Rad; var t = TextKit.Text(clock, Loc.IsEn ? new[] { "Dawn", "Noon", "Dusk", "Night" }[i] : marks[i], Loc.IsEn ? 0.012f : 0.02f, Ink, new Vector3(Mathf.Cos(an) * 0.055f, Mathf.Sin(an) * 0.055f, -0.0078f), 0.05f, 0.03f, true);
                t.name = "Mark" + i; this.marks[i] = t;
            }
            hand = AA.Node(clock, "Hand", new Vector3(0, 0, -0.009f));
            Mesh(hand, "Needle", PaperKit.Plank(0.008f, 0.062f, 0.002f, 0.004f, 0.0006f), dark, new Vector3(0, 0.024f, 0));
            PaperKit.Seal(clock, "round1", 0.016f, new Vector3(0, 0, -0.0105f), 0);   // 中心的朱红钉帽
            foreach (var s in new[] { -1, 1 }) Mesh(clock, "Cord", PaperKit.String(new Vector3(s * 0.05f, 0.06f, 0), new Vector3(s * 0.03f, 0.5f, 0)), AA.Mat("string"), Vector3.zero);
            waitTag = AA.Node(clock, "Wait", new Vector3(0, -0.115f, 0));
            var ws = PaperKit.Paper(0.2f, 0.05f, null, 211); Mesh(waitTag, "Paper", ws.mesh, AA.Mat("washi"), Vector3.zero);
            waitText = TextKit.Text(waitTag, "", 0.016f, Ink, new Vector3(ws.content.center.x, ws.content.center.y, -0.0005f), ws.content.width, ws.content.height);
            Mesh(waitTag, "Cord", PaperKit.String(new Vector3(0, 0.022f, 0), new Vector3(0, 0.045f, 0)), AA.Mat("string"), Vector3.zero);
            // ── 挂轴 ──
            scroll = AA.Node(root, "Scroll", new Vector3(0, -0.02f, 0.01f));
            Mesh(scroll, "RodTop", PaperKit.Plank(RodW, 0.018f, 0.018f, 0.009f, 0.003f), dark, Vector3.zero);
            paper = AA.Node(scroll, "Paper"); var sh = PaperKit.Paper(PW, PH, null, 307); var pg = Mesh(paper, "Sheet", sh.mesh, AA.Mat("washi"), new Vector3(0, -PH / 2, 0.002f));
            rodBottom = AA.Node(scroll, "RodBottom"); Mesh(rodBottom, "Rod", PaperKit.Plank(RodW * 0.94f, 0.02f, 0.02f, 0.01f, 0.003f), dark, Vector3.zero);
            content = AA.Node(scroll, "Content", new Vector3(0, 0, 0.0005f));
            head = TextKit.Text(content, "", 0.05f, Ink, new Vector3(0, -0.07f, 0), PW * 0.8f, 0.07f, true);
            for (int i = 0; i < lines.Length; i++) lines[i] = TextKit.Text(content, "", i == lines.Length - 1 ? 0.016f : 0.02f, i == lines.Length - 1 ? Soft : Ink, new Vector3(0, -0.19f - i * 0.042f, 0), PW * 0.82f, 0.034f);
            // 11-28 用户：称号的字要粗一点，不然容易看漏 → 单独一行：毛笔字、加粗、朱红，前面一个小字“称号”
            titleText = TextKit.Text(content, "", 0.034f, Vermilion, new Vector3(0, -0.132f, 0), PW * 0.86f, 0.05f, true); titleText.fontStyle = FontStyles.Bold; titleText.richText = true;
            PaperKit.Seal(content, "square1", 0.034f, new Vector3(PW * 0.33f, -PH + 0.05f, -0.0003f), -8);
            root.gameObject.SetActive(false);
        }

        static readonly Color Vermilion = new(0.66f, 0.17f, 0.11f);
        /// <summary>称号行：“称号”小字墨色 + 称号大字朱红加粗（升级提示放在下一行“第 n 天”后面）</summary>
        public static string TitleLine(string title, bool up) =>
            $"<size=55%><color=#2b1d15>{Loc.T("称号")}</color></size>  {Loc.T(title)}";

        public void Draw(GameEvent e)
        {
            foreach (var l in lines) l.text = ""; titleText.text = ""; bool final = e.data.TryGetValue("final", out var fv) && fv is true;
            if (final && e.data["rating"] is System.Collections.Generic.Dictionary<string, object> r)
            {
                head.text = Loc.T("三条传说都钓到了！"); titleText.text = TitleLine(r["title"].ToString(), false); lines[1].text = $"{Loc.T("收集")} {r["species"]} / 23"; lines[2].text = $"{Loc.T("传说巨兽")} {r["legends"]} / 3";
                lines[3].text = $"{Loc.T("总收入")} {Loc.T("{0} 文", r["coins"])}"; lines[4].text = Loc.T("用了 {0} 天", e.data["day"]); lines[5].text = Loc.T("捏一下，下一天") + " · " + Loc.T("继续钓"); return;
            }
            var s = (DayStats)e.data["stats"]; head.text = Loc.T("天亮了");
            bool up = e.data.TryGetValue("titleUp", out var tu) && tu is true;
            lines[0].text = Loc.T("第 {0} 天", e.data["day"]) + (up ? "  ·  <color=#a82b1c>" + Loc.T("称号升级了！") + "</color>" : "");   // 11-29：“升级了”放在这一行（英文时称号行放不下）
            titleText.text = e.data.TryGetValue("title", out var tt) ? TitleLine((string)tt, false) : "";   // 11-28：天亮挂轴写当前称号，升级那天提一句
            lines[1].text = $"{Loc.T("今日收入")}  {Loc.T("{0} 文", Mathf.RoundToInt(s.income))}"; lines[2].text = $"{Loc.T("完成订单")}  {s.orders}";
            var names = string.Join(Loc.IsEn ? ", " : "、", s.newSpecies.Select(id => Loc.T(Defs.FISH_BY_ID[id].zh))); lines[3].text = $"{Loc.T("新收录")}  {(names.Length > 0 ? names : "—")}";
            lines[4].text = $"{Loc.T("明日天气")}  {Loc.T(G.nextWeather switch { "rain" => "雨", "thunder" => "雷雨", "fog" => "雾", _ => "晴" })}";
            lines[5].text = Loc.T("捏一下，下一天");
        }

        public void Tick(float dt)
        {
            bool end = G.phase == "dayEnd", wait = G.phase == "play" && G.dawnWait;
            int lang = Loc.IsEn ? 1 : 0;
            if (lang != markLang) { markLang = lang; string[] zh = { "晨", "午", "昏", "夜" }, en = { "Dawn", "Noon", "Dusk", "Night" }; for (int i = 0; i < 4; i++) { marks[i].text = Loc.IsEn ? en[i] : zh[i]; marks[i].font = Loc.IsEn ? TextKit.Body : TextKit.Brush; marks[i].fontSizeMax = (Loc.IsEn ? 0.012f : 0.02f) * 10; } }   // 换语言时重写刻字
            if (end && !wasEnd) unroll = 0; wasEnd = end;
            float wantClock = wait || end ? 1 : 0;
            clockK = Mathf.MoveTowards(clockK, wantClock, dt * (wantClock > clockK ? 1.4f : 1.0f));
            unroll = Mathf.MoveTowards(unroll, end ? 1 : 0, dt * (end ? 0.75f : 1.4f));   // 展开约 1.3 秒，卷回约 0.7 秒
            bool on = clockK > 0.001f || unroll > 0.001f; if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on); if (!on) { handA = 270; return; }
            // 位置：玩家面前偏上，正对玩家；木牌从上面垂下来（clockK 小时在上面）
            var cam = app.cam.transform; var fw = cam.forward; fw.y = 0; fw = fw.sqrMagnitude > 1e-4f ? fw.normalized : Vector3.forward;
            var basePos = new Vector3(cam.position.x, L.headY + 0.05f, cam.position.z) + fw * 0.62f;
            float drop = AA.Ease(clockK);
            root.position = basePos + Vector3.up * (1 - drop) * 0.45f; root.rotation = Quaternion.LookRotation(root.position - cam.position, Vector3.up);
            root.localScale = Vector3.one * Mathf.Max(0.001f, Mathf.Min(1, clockK * 2));
            // 指针：等收竿时停在夜（270°）附近轻轻抖；收完竿后（DawnK 0→1）嗒嗒走到晨（360°）；结算中停在晨
            float want = end ? 360 : wait ? 270 + 80 * Mathf.Pow(G.DawnK, 1.6f) + (G.DawnK <= 0 ? Mathf.Sin(Time.time * 9) * 1.2f : 0) : 270;
            float stepA = Mathf.Floor(want / 6f) * 6f;   // 一格一格地走（6° 一格）
            handV += ((stepA - handA) * 120f - handV * 18f) * dt; handA += handV * dt;
            hand.localRotation = Quaternion.Euler(0, 0, -handA);   // 0° = 正上方（晨），顺时针；270° = 左（夜）
            if (Mathf.Abs(stepA - lastTickA) >= 6f && wait && G.DawnK > 0) { lastTickA = stepA; app.sfx.Play("tock", clock.position, 0.35f, 1.4f); }
            if (end && Mathf.Abs(handA - 360) < 2 && sway == 0 && swayV == 0) swayV = 1.4f;   // 到了晨：轻轻一荡
            swayV += (-sway * 30f - swayV * 3f) * dt; sway += swayV * dt; if (!end) { sway = 0; swayV = 0; }
            clock.localRotation = Quaternion.Euler(0, 0, sway * 6f);
            waitText.text = Loc.T(G.rod.state == "empty" ? "天亮了" : "天快亮了，收完这一竿"); waitTag.gameObject.SetActive(wait && G.DawnK < 0.98f);
            // 挂轴：纸从上往下展开（下木轴跟着往下走），字在展开过的部分出现
            float u = AA.Ease(unroll); scroll.gameObject.SetActive(u > 0.001f);
            paper.localScale = new Vector3(1, Mathf.Max(0.001f, u), 1); rodBottom.localPosition = new Vector3(0, -PH * u - 0.01f, 0);
            float shown = PH * u; foreach (Transform c in content) { bool vis = -c.localPosition.y < shown - 0.02f; if (c.gameObject.activeSelf != vis) c.gameObject.SetActive(vis); }
        }
    }
}
