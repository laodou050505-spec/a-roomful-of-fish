using System.Linq;
// 逐件近拍查模型（用户硬要求：模型不能有破面、穿模、贴图错误）。
// 每件一张图：上排 = 正常材质四个方向；下排 = 查破面材质（正面贴图、背面纯红：破洞 / 漏面 / 法线反都露红）。
// 用法：AAInspect.Prefab("ab_cat") / AAInspect.All() → Docs/进度截图/<日期>_inspect/
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AbyssAngler.EditorTools
{
    public static class AAInspect
    {
        static string Dir => Path.Combine(Application.dataPath, "../Docs/进度截图/" + System.DateTime.Now.ToString("MMdd") + "_inspect");
        static readonly Vector3 Spot = new(0, 200, 0);

        public static string Prefab(string name)
        {
            var pf = Resources.Load<GameObject>("Models/" + name); if (!pf) return "没有 " + name;
            var g = Object.Instantiate(pf); return Shoot(g, name);
        }
        public static string All()
        {
            var o = new List<string>();
            foreach (var pf in Resources.LoadAll<GameObject>("Models")) o.Add(Prefab(pf.name));
            return string.Join("\n", o);
        }

        /// <summary>全部鱼的“俯视 + 正前上方”两张一组拼成一张（查背上有没有多出来的眼睛这类投影贴图问题）。</summary>
        public static string FishTops(string tag = "fishtop")
        {
            var pfs = Resources.LoadAll<GameObject>("Models").Where(p => p.name.StartsWith("ab_fish_")).OrderBy(p => p.name).ToList();
            const int S = 320; int cols = 6, rows = Mathf.CeilToInt(pfs.Count / (float)cols);
            var sheet = new Texture2D(S * 2 * cols, S * rows, TextureFormat.RGB24, false);
            var camGO = new GameObject("TopCam"); var cam = camGO.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.36f, 0.38f, 0.41f, 1); cam.orthographic = true; cam.nearClipPlane = 0.001f; cam.farClipPlane = 10;
            var rt = new RenderTexture(S, S, 24) { antiAliasing = 4 };
            for (int k = 0; k < pfs.Count; k++)
            {
                var g = Object.Instantiate(pfs[k]); g.transform.position = Spot; foreach (var lg in g.GetComponentsInChildren<LODGroup>()) lg.ForceLOD(0);
                var rs = g.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                cam.orthographicSize = Mathf.Max(b.extents.x, b.extents.z, b.extents.y) * 1.15f;
                for (int v = 0; v < 2; v++)
                {
                    var dir = v == 0 ? Vector3.up : (Quaternion.Euler(-35, 0, 0) * Vector3.forward).normalized;   // 正上方 / 头的前上方
                    if (v == 1) { var hd = b.extents.z >= b.extents.x ? Vector3.forward : Vector3.right; dir = (hd + Vector3.up * 0.7f).normalized; }
                    cam.transform.position = b.center + dir * 3f; cam.transform.LookAt(b.center, v == 0 ? Vector3.forward : Vector3.up);
                    cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                    var tmp = new Texture2D(S, S, TextureFormat.RGB24, false); tmp.ReadPixels(new Rect(0, 0, S, S), 0, 0); tmp.Apply();
                    sheet.SetPixels(((k % cols) * 2 + v) * S, (rows - 1 - k / cols) * S, S, S, tmp.GetPixels()); Object.DestroyImmediate(tmp);
                }
                Object.DestroyImmediate(g);
            }
            RenderTexture.active = null; cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(camGO);
            sheet.Apply(); Directory.CreateDirectory(Dir); var path = Path.Combine(Dir, tag + ".jpg"); File.WriteAllBytes(path, sheet.EncodeToJPG(88)); Object.DestroyImmediate(sheet);
            return Path.GetFullPath(path) + "  顺序：" + string.Join(" ", pfs.Select(p => p.name.Substring(8)));
        }

        static string Shoot(GameObject g, string name)
        {
            g.transform.position = Spot; g.transform.rotation = Quaternion.identity;
            foreach (var lg in g.GetComponentsInChildren<LODGroup>()) lg.ForceLOD(0);
            var rs = g.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var camGO = new GameObject("InspectCam"); var cam = camGO.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.36f, 0.38f, 0.41f, 1);
            cam.fieldOfView = 30; cam.nearClipPlane = 0.002f; cam.farClipPlane = 10;
            var sceneLights = new List<Light>(); foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled) { sceneLights.Add(l); l.enabled = false; }   // 只留巡检灯，免得叠亮
            var lightGO = new GameObject("InspectLight"); var lt = lightGO.AddComponent<Light>(); lt.type = LightType.Directional; lt.intensity = 1.1f; lightGO.transform.rotation = Quaternion.Euler(40, -30, 0);
            const int W = 512, H = 512; var sheet = new Texture2D(W * 4, H * 2, TextureFormat.RGB24, false);
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            float dist = b.extents.magnitude / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
            var orig = new Dictionary<Renderer, Material[]>(); foreach (var r in rs) orig[r] = r.sharedMaterials;
            var inspectMats = new Dictionary<Material, Material>();
            for (int row = 0; row < 2; row++)
            {
                foreach (var r in rs)
                {
                    if (row == 0) { r.sharedMaterials = orig[r]; continue; }
                    var ms = orig[r]; var nm = new Material[ms.Length];
                    for (int i = 0; i < ms.Length; i++)
                    {
                        var m = ms[i]; if (m == null) { nm[i] = null; continue; }
                        if (m.renderQueue >= 2450) { nm[i] = m; continue; }   // 透明 / 特效（火苗、光晕）本来就双面不剔除，保持原样不参与红色判定
                        if (!inspectMats.TryGetValue(m, out var im))
                        {
                            im = new Material(Shader.Find("AA/Inspect"));
                            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap")) im.SetTexture("_BaseMap", m.GetTexture("_BaseMap"));
                            if (m.HasProperty("_BaseColor")) im.SetColor("_BaseColor", m.GetColor("_BaseColor"));
                            inspectMats[m] = im;
                        }
                        nm[i] = im;
                    }
                    r.sharedMaterials = nm;
                }
                for (int v = 0; v < 4; v++)
                {
                    var dir = Quaternion.Euler(28, v * 90 + 20, 0) * Vector3.back;   // 从斜上方看（玩家视角）
                    cam.transform.position = b.center + dir * dist; cam.transform.LookAt(b.center);
                    cam.targetTexture = rt; cam.Render();
                    RenderTexture.active = rt; var tmp = new Texture2D(W, H, TextureFormat.RGB24, false); tmp.ReadPixels(new Rect(0, 0, W, H), 0, 0); tmp.Apply();
                    sheet.SetPixels(v * W, (1 - row) * H, W, H, tmp.GetPixels()); Object.DestroyImmediate(tmp);
                }
            }
            foreach (var r in rs) r.sharedMaterials = orig[r];
            foreach (var m in inspectMats.Values) Object.DestroyImmediate(m);
            RenderTexture.active = null; cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGO); Object.DestroyImmediate(lightGO); foreach (var l in sceneLights) if (l) l.enabled = true; Object.DestroyImmediate(g);
            sheet.Apply(); Directory.CreateDirectory(Dir); var path = Path.Combine(Dir, name + ".png");
            File.WriteAllBytes(path, sheet.EncodeToJPG(85)); Object.DestroyImmediate(sheet);
            return Path.GetFullPath(path);
        }
    }
}

