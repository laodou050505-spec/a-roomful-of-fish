// 告示板右上角的木挂钟（11-27 用户：这个位置放个钟，时针在走，玩家知道时间这个概念；捏一下跳到下一个时段）
//   圆木牌 + 四个刻字（晨 / 午 / 昏 / 夜，正上方是晨，顺时针）+ 一根时针（跟着游戏时间一直走）+ 中心朱红钉帽；用一颗黄铜图钉钉在软木板上。
//   捏一下：时针“唰”地转到下一个时段（有过程，边转边嗒嗒响），钟摆一下；教学中 / 等天亮时捏了就轻轻晃一下（拨不动）。
//   手靠近或眼睛看着：钟往人这边偏一点。
using TMPro;
using UnityEngine;

namespace AbyssAngler
{
    public class BoardClockView : MonoBehaviour
    {
        AAApp app; Game G => app.game; Layout L => app.game.L;
        Transform root, disc, hand; readonly TextMeshPro[] marks = new TextMeshPro[4]; int markLang = -1;
        float shownA = -1, sway, swayV, nudge, lean, lastTickA;
        static readonly Color Ink = new(0.13f, 0.06f, 0.03f);
        const float R = 0.045f;

        static GameObject MeshGO(Transform p, string n, Mesh m, Material mat, Vector3 pos)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false); g.transform.localPosition = pos;
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g;
        }

        public void Init(AAApp a)
        {
            app = a; root = AA.Node(transform, "BoardClock", L.BoardClock); root.rotation = Quaternion.Euler(0, -90, 0);   // 正面朝玩家（+x）
            disc = AA.Node(root, "Disc");
            MeshGO(disc, "Wood", PaperKit.Plank(R * 2, R * 2, 0.01f, R, 0.0025f), AA.Mat("sign_wood"), new Vector3(0, 0, 0.005f));
            for (int i = 0; i < 4; i++)
            {
                float an = (90 - i * 90) * Mathf.Deg2Rad;
                marks[i] = TextKit.Text(disc, "", 0.012f, Ink, new Vector3(Mathf.Cos(an) * R * 0.66f, Mathf.Sin(an) * R * 0.66f, -0.0008f), 0.03f, 0.016f, true);
            }
            for (int i = 0; i < 12; i++) { if (i % 3 == 0) continue; float an = i * 30 * Mathf.Deg2Rad; var dot = MeshGO(disc, "Tick", PaperKit.Plank(0.0018f, 0.005f, 0.001f, 0.0009f, 0.0003f), AA.Mat("toon_wood_dark"), new Vector3(Mathf.Sin(an) * R * 0.82f, Mathf.Cos(an) * R * 0.82f, -0.0006f)); dot.transform.localRotation = Quaternion.Euler(0, 0, -i * 30); }   // 刻度
            hand = AA.Node(disc, "Hand", new Vector3(0, 0, -0.0016f));
            MeshGO(hand, "Needle", PaperKit.Plank(0.0045f, R * 0.78f, 0.0014f, 0.0022f, 0.0004f), AA.Mat("toon_wood_dark"), new Vector3(0, R * 0.3f, 0));
            PaperKit.Seal(disc, "round1", 0.01f, new Vector3(0, 0, -0.0032f), 0);
            if (AA.Model("ab_tack") is { } tk) { var t = Instantiate(tk, root); t.transform.localPosition = new Vector3(0, R + 0.004f, -0.001f); t.transform.localRotation = Quaternion.identity; }   // 黄铜图钉钉在钟顶上
            root.gameObject.SetActive(false);
        }

        public void OnSkip(bool ok) { if (ok) swayV += 1.2f; else nudge = 1; }

        public void Tick(float dt)
        {
            bool vis = G.phase is "play" or "dayEnd"; if (root.gameObject.activeSelf != vis) root.gameObject.SetActive(vis); if (!vis) { shownA = -1; return; }
            int lang = Loc.IsEn ? 1 : 0;
            if (lang != markLang) { markLang = lang; string[] zh = { "晨", "午", "昏", "夜" }, en = { "M", "N", "D", "Ni" }; for (int i = 0; i < 4; i++) { marks[i].text = Loc.IsEn ? en[i] : zh[i]; marks[i].font = Loc.IsEn ? TextKit.Body : TextKit.Brush; marks[i].fontSizeMax = (Loc.IsEn ? 0.017f : 0.012f) * 10; marks[i].rectTransform.sizeDelta = Loc.IsEn ? new Vector2(0.036f, 0.022f) : new Vector2(0.03f, 0.016f); } }   // 11-28：英文刻字原来 1.2 cm、1 米外只有 0.65°（头显里糊）→ 1.7 cm
            // 时针：游戏时间 0~4 → 0~360°（晨在正上方）；拨钟时快速追上（过程约 0.5 秒），平时跟着走
            float want = (G.phase == "dayEnd" ? 4f : app.Clock) / 4f * 360f;
            if (shownA < 0) shownA = want;
            float diff = want - shownA; shownA += Mathf.Abs(diff) > 2f ? Mathf.Sign(diff) * Mathf.Min(Mathf.Abs(diff), dt * 220f) : diff;
            if (Mathf.Abs(Mathf.Floor(shownA / 15f) - Mathf.Floor(lastTickA / 15f)) >= 1 && Mathf.Abs(diff) > 2f) { app.sfx.Play("tock", root.position, 0.3f, 1.5f); }
            lastTickA = shownA; hand.localRotation = Quaternion.Euler(0, 0, -shownA);
            // 钟摆一下 / 拨不动时轻晃
            swayV += (-sway * 40f - swayV * 3f) * dt; sway += swayV * dt; nudge = Mathf.Max(0, nudge - dt * 3f);
            bool near = app.interaction.Looked("clock"); foreach (var h in app.interaction.hands) if (h.present && Vector3.Distance(h.pos, L.BoardClock) < 0.12f) near = true;
            lean = Mathf.MoveTowards(lean, near ? 1 : 0, dt * 4);
            disc.localRotation = Quaternion.Euler(-lean * 8f, 0, sway * 8f + Mathf.Sin(nudge * 25f) * nudge * 4f);
        }
    }
}
