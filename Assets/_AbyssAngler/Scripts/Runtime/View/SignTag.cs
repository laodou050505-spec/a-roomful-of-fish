// 小木牌 / 纸签：一块有厚度的薄板 + TMP 字（字永远有载体，不漂在空中）。所有文字从 Loc 取。
using TMPro;
using UnityEngine;

namespace AbyssAngler
{
    public static class TextKit
    {
        static TMP_FontAsset body, brush;
        static TMP_FontAsset Make(string res, int size)
        {
            var f = Resources.Load<Font>(res); var a = TMP_FontAsset.CreateFontAsset(f, size, 8, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic); a.name = res; return a;
        }
        /// <summary>正文：霞鹜文楷</summary>
        public static TMP_FontAsset Body => body ? body : body = Make("Fonts/LXGWWenKai-Regular", 64);
        /// <summary>大字：毛笔</summary>
        public static TMP_FontAsset Brush
        {
            get
            {
                if (brush) return brush;
                brush = Make("Fonts/MaShanZheng", 80);
                // 11-28 用户：字里不能出现方块 —— 毛笔字体只覆盖常用字（缺 鮟 鲀 · → ∞ ★），缺的字自动用霞鹜文楷补（测试 36 逐字巡检）
                brush.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { Body };
                return brush;
            }
        }

        /// <summary>size = 字高（米）；width / height = 文字框（米，超出自动缩小）</summary>
        public static TextMeshPro Text(Transform parent, string s, float size, Color c, Vector3 pos, float width, float height, bool brushFont = false, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var g = new GameObject("Text"); g.transform.SetParent(parent, false); g.transform.localPosition = pos;
            var t = g.AddComponent<TextMeshPro>(); t.font = brushFont && !Loc.IsEn ? Brush : Body; t.text = s; t.color = c; t.alignment = align;
            t.rectTransform.sizeDelta = new Vector2(width, height); t.enableAutoSizing = true; t.fontSizeMax = size * 10; t.fontSizeMin = size * 3; t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Truncate;
            return t;
        }
    }

    public class SignTag
    {
        public readonly Transform t; public readonly TextMeshPro label; readonly GameObject go; float w, h;
        SignTag(Transform tr, TextMeshPro l, float w, float h) { t = tr; go = tr.gameObject; label = l; this.w = w; this.h = h; }
        public static readonly Color Sumi = new(0.13f, 0.09f, 0.07f);   // 墨色（纸、木牌上的字都用它，不用纯黑）
        static Transform MeshNode(Transform parent, string name, Mesh mesh, Material m)
        {
            var root = AA.Node(parent, name); var g = new GameObject("Board"); g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return root;
        }
        /// <summary>小木牌：圆角倒角木板（4 mm 厚），字排在留了边距的版心里</summary>
        public static SignTag Wood(Transform parent, string name, float w, float h)
        {
            const float t = 0.004f; var r = MeshNode(parent, name, PaperKit.Plank(w, h, t), AA.Mat("sign_wood"));
            float mg = Mathf.Min(w, h) * 0.16f; var l = TextKit.Text(r, "", h * 0.6f, Sumi, new Vector3(0, 0, -t / 2 - 0.0003f), w - 2 * mg, h - 2 * mg); return new SignTag(r, l, w, h);
        }
        /// <summary>和纸签：真纸原件九宫格（毛边不变形），字只排在扣掉毛边的版心里；kind = "scrap" 用撕下来的小纸片</summary>
        public static SignTag Paper(Transform parent, string name, float w, float h, string kind = null)
        {
            var sh = PaperKit.Paper(w, h, kind, name.GetHashCode()); var r = MeshNode(parent, name, sh.mesh, AA.Mat("washi"));
            var c = sh.content; var l = TextKit.Text(r, "", c.height * 0.62f, Sumi, new Vector3(c.center.x, c.center.y, -0.0004f), c.width, c.height); return new SignTag(r, l, w, h);
        }
        public void Set(string s, Color? c = null) { label.text = s; if (c.HasValue) label.color = c.Value; }
        public void Show(bool on) { if (go.activeSelf != on) go.SetActive(on); }
        public void FaceCam(Camera cam) { var d = t.position - cam.transform.position; if (d.sqrMagnitude > 1e-6f) t.rotation = Quaternion.LookRotation(d, Vector3.up); }
    }
}
