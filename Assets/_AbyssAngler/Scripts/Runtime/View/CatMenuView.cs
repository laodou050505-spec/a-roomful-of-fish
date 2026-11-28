// 猫掌柜菜单（11-27 用户：玩家不想玩了怎么退出）：捏一下猫掌柜 → 猫点点头，屋檐下垂下一根细竹竿，挂着三张短冊：
//   继续钓（收起来）/ 回到封面（存档后回封面）/ 退出游戏（存档后退出）。再捏猫或捏“继续钓”就收回去。
// 过程：竹竿从屋檐里往下滑出来、短冊一张接一张垂下；收起时反过来。手靠近 / 眼睛看着的那张往人这边凑、荡一下。
using TMPro;
using UnityEngine;

namespace AbyssAngler
{
    public class CatMenuView : MonoBehaviour
    {
        AAApp app; Game G => app.game; Layout L => app.game.L; Interaction It => app.interaction;
        Transform root, pole; readonly Transform[] strips = new Transform[3]; readonly TextMeshPro[] labels = new TextMeshPro[3]; readonly float[] lean = new float[3], sw = new float[3], swV = new float[3];
        float k; bool lastEn = true; static readonly string[] Keys = { "catBack", "catTitle", "catQuit" }, Zh = { "继续钓", "回到封面", "退出游戏" };
        static readonly Color Ink = new(0.13f, 0.06f, 0.03f);

        static GameObject MeshGO(Transform p, string n, Mesh m, Material mat, Vector3 pos)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false); g.transform.localPosition = pos;
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g;
        }

        public void Init(AAApp a)
        {
            app = a; root = AA.Node(transform, "CatMenu");
            var c = L.CatMenu(1); pole = AA.Node(root, "Pole", new Vector3(c.x, c.y + 0.1f, c.z));
            var pm = MeshGO(pole, "Bamboo", PaperKit.Plank(0.42f, 0.012f, 0.012f, 0.006f, 0.002f), AA.Mat("toon_wood_dark"), Vector3.zero); pm.transform.localRotation = Quaternion.Euler(0, 90, 0);
            foreach (var s in new[] { -1, 1 }) MeshGO(pole, "Cord", PaperKit.String(new Vector3(0, 0, s * 0.19f), new Vector3(0, 0.566f, s * 0.19f)), AA.Mat("string"), Vector3.zero);   // 两根绳吊到屋檐
            for (int i = 0; i < 3; i++)
            {
                var t = AA.Node(root, "Strip" + i); strips[i] = t;
                var sh = PaperKit.Paper(0.05f, 0.15f, null, 601 + i * 7); MeshGO(t, "Paper", sh.mesh, AA.Mat("washi"), new Vector3(0, -0.075f, 0));
                labels[i] = TextKit.Text(t, "", 0.022f, Ink, new Vector3(sh.content.center.x, -0.075f + sh.content.center.y, -0.0005f), sh.content.width, sh.content.height, true);
                MeshGO(t, "Cord", PaperKit.String(new Vector3(0, -0.004f, 0), new Vector3(0, 0.03f, 0)), AA.Mat("string"), Vector3.zero);
            }
            Relabel(); root.gameObject.SetActive(false);
        }

        void Relabel()
        {
            lastEn = Loc.IsEn;
            for (int i = 0; i < 3; i++)
            {
                labels[i].text = Loc.IsEn ? Loc.T(Zh[i]) : string.Join("\n", Zh[i].ToCharArray());
                labels[i].font = Loc.IsEn ? TextKit.Body : TextKit.Brush; labels[i].lineSpacing = Loc.IsEn ? 0 : -18;
                labels[i].transform.localRotation = Quaternion.Euler(0, 0, Loc.IsEn ? 90 : 0); labels[i].rectTransform.sizeDelta = Loc.IsEn ? new Vector2(0.13f, 0.04f) : new Vector2(0.04f, 0.13f);
            }
        }

        public void Tick(float dt)
        {
            bool open = It.menuCat && G.phase is "play" or "dayEnd";
            k = Mathf.MoveTowards(k, open ? 1 : 0, dt * (open ? 1.6f : 2.4f));
            bool vis = k > 0.001f; if (root.gameObject.activeSelf != vis) root.gameObject.SetActive(vis); if (!vis) return;
            if (lastEn != Loc.IsEn) Relabel();
            float pk = AA.Ease(Mathf.Clamp01(k * 1.6f));   // 竹竿先滑下来
            var c = L.CatMenu(1); pole.position = new Vector3(c.x, c.y + 0.1f + (1 - pk) * 0.45f, c.z);
            var cam = app.cam.transform.position;
            for (int i = 0; i < 3; i++)
            {
                float sk = AA.Ease(Mathf.Clamp01((k - 0.35f - i * 0.12f) / 0.4f));   // 短冊一张接一张垂下
                bool near = It.Looked(Keys[i]); foreach (var h in It.hands) if (h.present && Vector3.Distance(h.pos, L.CatMenu(i)) < 0.1f) near = true;
                lean[i] = Mathf.MoveTowards(lean[i], near ? 1 : 0, dt * 4);
                swV[i] += (-sw[i] * 25f - swV[i] * 2.5f) * dt + (near && lean[i] < 0.99f ? dt * 3f : 0); sw[i] += swV[i] * dt;
                var top = L.CatMenu(i) + Vector3.up * 0.075f; strips[i].position = top + Vector3.up * (1 - pk) * 0.45f;
                var dir = cam - top; dir.y = 0; strips[i].rotation = Quaternion.LookRotation(-dir, Vector3.up) * Quaternion.Euler(sw[i] * 10f - lean[i] * 12f, 0, Mathf.Sin(Time.time * 0.9f + i) * 1.5f);
                strips[i].localScale = new Vector3(1, Mathf.Max(0.001f, sk), 1);
            }
        }
    }
}
