// 晴天娃娃（11-27 用户：天气要能提前知道、或让玩家改天气 —— 有的鱼只在特定天气出现）
//   挂在屋檐前沿右端，旁边吊一张小纸签写“明天：晴”。捏一下 → 明天的天气换一种（晴 → 雨 → 雾 → 雷雨）。
//   捏一下娃娃转一圈、猛地一荡，纸签翻过来换成新的天气（纸签翻转是过程，不是瞬间换字）。
//   平时被风吹着轻轻荡；手靠近时往手这边偏一点、转过脸来（“看得到就能捏”的反馈）；捏一下猛地一荡。封面阶段不出现。
using TMPro;
using UnityEngine;

namespace AbyssAngler
{
    public class TeruView : MonoBehaviour
    {
        AAApp app; Game G => app.game; Layout L => app.game.L;
        Transform pivot, doll, tag, pegT; TextMeshPro tagText; float swing, swingV, twist, twistV, flip, lean, show; string shown;

        public void Init(AAApp a)
        {
            app = a; pivot = AA.Node(transform, "Teru", L.teru);
            // 屋檐前沿伸出一根小木钉，娃娃的绳系在钉头上
            var peg = new GameObject("Peg"); peg.transform.SetParent(transform, false); pegT = peg.transform; peg.transform.position = L.teru + new Vector3(-0.035f, 0.006f, 0); peg.transform.rotation = Quaternion.Euler(0, 90, 0);   // 11-28：木钉原来没跟娃娃一起藏，封面阶段也挂在那里
            peg.AddComponent<MeshFilter>().sharedMesh = PaperKit.Plank(0.011f, 0.011f, 0.095f, 0.005f, 0.002f); peg.AddComponent<MeshRenderer>().sharedMaterial = AA.Mat("toon_wood_dark");
            doll = AA.Node(pivot, "Doll"); var pf = AA.Model("ab_teru"); if (pf) { var o = Instantiate(pf, doll); o.transform.localPosition = Vector3.zero; o.transform.localRotation = Quaternion.identity; }
            // 纸签：吊在娃娃旁边（玩家那一侧），一根细绳挂在屋檐上
            tag = AA.Node(pivot, "TeruTag", new Vector3(0, -0.21f, 0));   // 纸签用一根短绳串在娃娃下摆下面，跟着娃娃一起荡
            var sh = PaperKit.Paper(0.058f, 0.08f, null, 503);
            var pg = new GameObject("Paper"); pg.transform.SetParent(tag, false); pg.AddComponent<MeshFilter>().sharedMesh = sh.mesh; pg.AddComponent<MeshRenderer>().sharedMaterial = AA.Mat("washi");
            tagText = TextKit.Text(tag, "", 0.014f, new Color(0.13f, 0.06f, 0.03f), new Vector3(sh.content.center.x, sh.content.center.y, -0.0005f), sh.content.width, sh.content.height);
            var cord = new GameObject("Cord"); cord.transform.SetParent(tag, false); cord.AddComponent<MeshFilter>().sharedMesh = PaperKit.String(new Vector3(0, 0.036f, 0), new Vector3(0, 0.13f, 0))   /* 绳穿过纸签的孔，往上一直伸进裙子里系在脖子上（不悬空） */; cord.AddComponent<MeshRenderer>().sharedMaterial = AA.Mat("string");
            pivot.gameObject.SetActive(false);
        }

        public void OnWish() { swingV += 3.5f; twistV += 140f; app.sfx.Play("bell", L.TeruBody, 0.4f, 1.3f); }

        public void Tick(float dt)
        {
            bool on = G.phase is "play" or "dayEnd"; show = Mathf.MoveTowards(show, on ? 1 : 0, dt * 1.5f);
            bool vis = show > 0.001f; if (pivot.gameObject.activeSelf != vis) { pivot.gameObject.SetActive(vis); pegT.gameObject.SetActive(vis); } pegT.localScale = Vector3.one * Mathf.Max(0.001f, AA.Ease(show)); if (!vis) return;
            string w = G.phase == "play" ? G.Forecast() : G.nextWeather ?? G.weather;
            if (w != shown && flip <= 0) flip = 1;   // 天气变了：纸签翻一下（翻到侧面那一刻换字）
            flip = Mathf.Max(0, flip - dt * 2.2f);
            // 手靠近：往手那边偏、转过脸来
            Vector3? near = null; float nd = 0.25f; foreach (var h in app.interaction.hands) if (h.present) { float d = Vector3.Distance(h.pos, L.TeruBody); if (d < nd) { nd = d; near = h.pos; } }
            if (!near.HasValue && app.interaction.Looked("teru")) near = app.cam.transform.position;   // 眼睛看着它：转过来朝你
            lean = Mathf.MoveTowards(lean, near.HasValue ? 1 : 0, dt * 3);
            float wind = Mathf.Sin(Time.time * 0.9f) * 0.03f + Mathf.Sin(Time.time * 2.3f + 1.7f) * 0.012f;
            swingV += (-swing * 18f - swingV * 1.6f) * dt + wind * dt * 8f; swing += swingV * dt;
            twistV += (-twist * 10f - twistV * 2f) * dt; twist += twistV * dt;
            var camDir = app.cam.transform.position - L.TeruBody; camDir.y = 0; float face = Mathf.Atan2(-camDir.x, -camDir.z) * Mathf.Rad2Deg;   // 脸（模型 −z）朝玩家
            var toward = near.HasValue ? (near.Value - L.TeruBody) : Vector3.zero; toward.y = 0;
            float leanX = Mathf.Clamp(toward.z * 60f, -12, 12) * lean, leanZ = Mathf.Clamp(-toward.x * 60f, -12, 12) * lean;
            pivot.position = L.teru; pivot.localScale = Vector3.one * Mathf.Max(0.001f, AA.Ease(show));
            pivot.rotation = Quaternion.Euler(swing * 14f + leanX, 0, swing * 6f + leanZ) * Quaternion.Euler(0, face + twist, 0);
            // 纸签：翻到一半（侧面）时换字
            if (w != shown && flip < 0.5f) { shown = w; tagText.text = Loc.T("明天") + "\n" + Loc.T(w switch { "rain" => "雨", "thunder" => "雷雨", "fog" => "雾", _ => "晴" }); }
            tag.localRotation = Quaternion.Euler(0, Mathf.Sin(flip * Mathf.PI) * 90f, Mathf.Sin(Time.time * 1.1f) * 3f);   // 翻一下换字
        }
    }
}
