// 竿梢到浮漂的线（手就是竿梢）+ 深度签。移植自原型 rodView.js。
//   没捏线：竿梢 → 浮漂一条下垂的线；捏住线：浮漂 → 手 绷紧（张力越大越红、颤得越厉害），手 → 竿梢 一段松线
using System.Linq;
using UnityEngine;

namespace AbyssAngler
{
    public class RodView : MonoBehaviour
    {
        AAApp app; Game G => app.game;
        LineRenderer taut, slack; Material mTaut, mSlack; SignTag depthTag; string depthKey; Vector3 tip; public Vector3 Tip => tip;
        static readonly Color[] LineCol = { FishLook.Hex(0xf2ede2), FishLook.Hex(0x9ad89a), FishLook.Hex(0x8ab8ff), FishLook.Hex(0xffd27a) };
        const int N = 16;

        public void Init(AAApp a)
        {
            app = a; tip = G.L.holder.tip;
            LineRenderer Mk(string n, out Material m) { var l = AA.Node(transform, n).gameObject.AddComponent<LineRenderer>(); l.positionCount = N; l.useWorldSpace = true; l.numCapVertices = 3; m = new Material(AA.Mat("line_air")); l.material = m; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return l; }
            taut = Mk("LineTaut", out mTaut); slack = Mk("LineSlack", out mSlack);
            depthTag = SignTag.Wood(transform, "DepthTag", 0.07f, 0.03f); depthTag.Show(false);
        }

        void Draw(LineRenderer l, Vector3 a, Vector3 b, float sag, float wob, float w)
        {
            l.startWidth = l.endWidth = w; var t = Time.time;
            for (int i = 0; i < N; i++) { float k = i / (N - 1f); var p = Vector3.Lerp(a, b, k); p.y -= sag * 4 * k * (1 - k); if (wob > 0) p.x += Mathf.Sin(t * 70 + i) * wob * Mathf.Sin(k * Mathf.PI); l.SetPosition(i, p); }
        }

        public void Tick(float dt)
        {
            var R = G.rod; var F = R.fight; float ten = F?.tension ?? 0; bool warn = F != null && (F.warn || F.state == "run");
            float w = 0.0032f + G.invStr * 0.0007f;
            var bas = LineCol[Mathf.Clamp(G.invStr, 0, 3)];
            mTaut.SetColor("_BaseColor", Color.Lerp(bas, new Color(1f, 0.19f, 0.13f), Mathf.Min(1, ten * 1.1f + (warn ? 0.25f : 0)))); mSlack.SetColor("_BaseColor", bas);
            if (R.state == "landing" && app.show.Mouth is { } mouth) { taut.enabled = true; slack.enabled = false; depthTag.Show(false); Draw(taut, tip, mouth, 0.01f, 0, w); return; }   // 出水：线拴在鱼嘴上，跟着鱼走（鱼是被线拽出来的）
            var e = app.pond.lineEntry; taut.enabled = e.HasValue; slack.enabled = false;
            bool tag = e.HasValue && (R.state is "sinking" or "stopped" or "bite"); depthTag.Show(tag);
            if (!e.HasValue) return;
            var top = e.Value + Vector3.up * 0.05f; var h = app.interaction.hands.FirstOrDefault(x => x.state == "line");
            if (h != null)
            {
                Draw(taut, top, h.pos, 0.01f * (1 - ten), warn || ten > 0.4f ? 0.003f * (0.5f + ten) : 0, w);
                slack.enabled = true; Draw(slack, h.pos, tip, 0.12f, 0, w * 0.9f);
            }
            else Draw(taut, tip, top, R.state == "fight" ? 0.02f : 0.05f, warn ? 0.003f : 0, w);
            if (tag)
            {
                string key = $"{Mathf.RoundToInt(R.depth)}"; if (key != depthKey) { depthKey = key; depthTag.Set(key + " m", new Color(0.14f, 0.07f, 0.04f)); }
                depthTag.t.position = e.Value + Vector3.up * 0.12f; depthTag.FaceCam(app.cam);
            }
        }
    }
}
