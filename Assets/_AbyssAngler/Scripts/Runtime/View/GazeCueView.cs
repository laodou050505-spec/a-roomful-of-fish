// 交互反馈（11-28 用户：眼睛看到的交互点都要有反馈，不然玩家不知道能不能交互；捏的反馈要做好）
//   全游戏统一的一套，叠在各物件自己的小动作（抬起、转过来、凑近……）上面：
//   ① 看着：能交互的东西上方出现一颗小小的四芒星光点，一闪一闪（眼睛停 0.12 秒才算，扫过去不闪），换到新目标时一声很轻的“嗒”；
//   ② 手伸到捏得到的距离（含“看着它、手在 0.42 m 内”）：光点变大变亮 —— “现在捏就拿到了”；
//   ③ 捏到了：光点炸开成一小圈散掉；④ 捏了但什么都没捏到：指尖处一圈小小的涟漪 + 轻“嗒”（玩家知道捏合被识别了，只是那里没东西）。
//   光点用 AA/Spark（金色四芒星、白芯，预乘半透明 —— 叠在奶白的猫、浅色木头上也看得清；透视画面合成正确）。拉线 / 翻书拖动时不显示（手里已经有东西）。
using UnityEngine;

namespace AbyssAngler
{
    public class GazeCueView : MonoBehaviour
    {
        AAApp app; Interaction It => app.interaction; Game G => app.game;
        Transform cue, pulse; Mesh cueMesh, pulseMesh; Material mat;
        float cueK, readyK, burstT = -1, pulseT = -1, lastTick; Vector3 cuePos, pulsePos; PickTarget shown;
        readonly bool[] prevPinch = new bool[2]; readonly string[] prevState = { "free", "free" };

        static Mesh Star()
        {
            // 两根交叉的细长光条 + 中间一颗圆点（AA/Glow 按 UV 画柔圆：细长的四边形就是一道光芒）
            var v = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var t = new System.Collections.Generic.List<int>(); var c = new System.Collections.Generic.List<Color>();
            void Q(float w, float h, float rot, float a)
            {
                int b = v.Count; var r = Quaternion.Euler(0, 0, rot);
                v.Add(r * new Vector3(-w, -h)); v.Add(r * new Vector3(w, -h)); v.Add(r * new Vector3(-w, h)); v.Add(r * new Vector3(w, h));
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1));
                for (int i = 0; i < 4; i++) c.Add(new Color(1, 1, 1, a));
                t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
            Q(0.5f, 0.07f, 0, 0.9f); Q(0.5f, 0.07f, 90, 0.9f); Q(0.3f, 0.05f, 45, 0.45f); Q(0.3f, 0.05f, -45, 0.45f); Q(0.26f, 0.26f, 0, 1f);
            var m = new Mesh { name = "gazeStar" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one); return m;
        }
        static Mesh Ring()
        {
            // 一圈 12 颗小光点（涟漪）
            var v = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var t = new System.Collections.Generic.List<int>(); var c = new System.Collections.Generic.List<Color>();
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI * 2 / 12; var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * 0.42f; float s = 0.07f; int b = v.Count;
                v.Add(o + new Vector3(-s, -s)); v.Add(o + new Vector3(s, -s)); v.Add(o + new Vector3(-s, s)); v.Add(o + new Vector3(s, s));
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1));
                for (int i = 0; i < 4; i++) c.Add(Color.white);
                t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
            var m = new Mesh { name = "pinchRing" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one); return m;
        }
        Transform MakeGO(string n, Mesh m)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            go.SetActive(false); return go.transform;
        }

        public void Init(AAApp a)
        {
            app = a; mat = AA.Mat("fx_spark") ? AA.Mat("fx_spark") : new Material(AA.Mat("fx_glow"));   // 金色小星星（AA/Spark：预乘半透明，叠在浅色东西上也看得清）
            cueMesh = Star(); pulseMesh = Ring(); cue = MakeGO("GazeCue", cueMesh); pulse = MakeGO("PinchPulse", pulseMesh);
        }

        /// <summary>光点挂在哪：目标位置往上一点、往玩家这边一点（不插进物件里）</summary>
        Vector3 CueAt(PickTarget t, Vector3 p)
        {
            float up = t.kind switch { "cat" => 0.26f, "teru" => 0.05f, "fish" => 0.06f, "basketFish" => 0.05f, "page" => 0.06f, "clock" => 0.03f, "nextDay" => 0.05f, "globe" => 0.12f, "item" => 0.07f, "bait" => 0.05f, _ => 0.04f };   // 挂在物件前方偏上（朝玩家那一侧：挂正上方会被上一层货架的价签挡住）
            var toCam = app.cam.transform.position - p; toCam.y = 0; toCam = toCam.sqrMagnitude > 1e-4f ? toCam.normalized : Vector3.zero;
            return p + Vector3.up * up + toCam * 0.09f;
        }

        public void Tick(float dt)
        {
            if (app == null || It == null) return;
            var cam = app.cam.transform;
            // ── 焦点：手伸到能捏的（含看着它的远处目标）优先，否则眼睛看着的 ──
            PickTarget focus = null; bool ready = false;
            foreach (var h in It.hands) if (h.present && h.state == "free" && h.hover != null && h.hover.kind != "line") { focus = h.hover; ready = true; break; }
            if (focus == null && It.gaze != null && It.gaze.kind != "line") focus = It.gaze;
            bool busy = false; foreach (var h in It.hands) if (h.state is "line" or "page") busy = true;
            if (busy) focus = null;
            Vector3? at = focus != null ? (focus.kind == "page" ? G.L.book : It.TargetPos(focus)) : null;
            if (!at.HasValue) focus = null;
            if (focus != null)
            {
                if (!Interaction.Same(focus, shown))
                {
                    if (shown == null || Time.time - lastTick > 0.2f) { app.sfx.Play("button", at, 0.1f, 1.8f); lastTick = Time.time; }   // 换到新目标：一声很轻的“嗒”
                    shown = focus; cueK = 0; cuePos = CueAt(focus, at.Value);
                }
                cuePos = AA.Damp(cuePos, CueAt(focus, at.Value), 18, dt);   // 目标在动（鱼）就跟着
            }
            else shown = null;
            cueK = Mathf.MoveTowards(cueK, focus != null ? 1 : 0, dt * (focus != null ? 7 : 5));
            readyK = Mathf.MoveTowards(readyK, ready ? 1 : 0, dt * 6);

            // ── 捏：捏到东西 → 光点炸开；什么都没捏到 → 指尖一圈涟漪 ──
            for (int i = 0; i < 2; i++)
            {
                var h = It.hands[i]; bool down = h.present && h.pinch && !prevPinch[i];
                if (down)
                {
                    if (prevState[i] == "free" && h.state != "free") { burstT = 0; }
                    else if (h.state == "free" && G.phase is "play" or "title" or "dayEnd") { pulseT = 0; pulsePos = h.pos; app.sfx.Play("button", h.pos, 0.12f, 0.8f); }
                }
                prevPinch[i] = h.present && h.pinch; prevState[i] = h.state;
            }

            // 光点：一闪一闪地转，捏得到时大一圈、亮一些；捏到时炸开散掉
            float tw = 0.85f + 0.15f * Mathf.Sin(Time.time * 7f);
            float size = (0.055f + 0.025f * readyK) * tw * AA.Ease(cueK);   // 5.5 cm，捏得到时 8 cm（1 米外约 3° / 4.6°，一眼看得到）
            float bright = 0.75f + 0.25f * readyK;
            if (burstT >= 0) { burstT += dt; float k = burstT / 0.35f; size = Mathf.Lerp(0.08f, 0.16f, k); bright = 1 - k; if (k >= 1) { burstT = -1; cueK = 0; } }
            bool show = size > 0.002f && bright > 0.02f;
            if (cue.gameObject.activeSelf != show) cue.gameObject.SetActive(show);
            if (show)
            {
                cue.position = cuePos; cue.rotation = Quaternion.LookRotation(cue.position - cam.position, cam.up) * Quaternion.Euler(0, 0, Time.time * 25f);
                cue.localScale = Vector3.one * size; SetAlpha(cueMesh, bright, 5);
            }
            // 空捏涟漪
            if (pulseT >= 0)
            {
                pulseT += dt; float k = pulseT / 0.4f; if (k >= 1) { pulseT = -1; pulse.gameObject.SetActive(false); }
                else { pulse.gameObject.SetActive(true); pulse.position = pulsePos; pulse.rotation = Quaternion.LookRotation(pulsePos - cam.position, cam.up); pulse.localScale = Vector3.one * Mathf.Lerp(0.015f, 0.05f, AA.Ease(k)); SetAlpha(pulseMesh, 0.8f * (1 - k), 12); }
            }
        }

        readonly Color[] buf = new Color[48];
        void SetAlpha(Mesh m, float a, int quads)
        {
            int n = quads * 4;
            for (int i = 0; i < n; i++) { float baseA = m == cueMesh ? (i < 8 ? 0.9f : i < 16 ? 0.45f : 1f) : 1f; buf[i] = new Color(1, 1, 1, baseA * a); }
            m.SetColors(buf, 0, n);
        }
    }
}
