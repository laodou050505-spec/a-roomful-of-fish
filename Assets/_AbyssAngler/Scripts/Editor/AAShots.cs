// 样板间截图：从玩家视角拍，存到 Docs/进度截图/<月日>_lookdev/<名>.png（和概念图并排比较用）
//   AAShots.Shot("主视角", 0, 1.6f, -0.05f, 28, 0)     位置 + 俯仰 / 偏航（度）；玩家面朝 +z
//   AAShots.Night(0~1) / AAShots.Env(0~1)                 改夜 / 天空包裹进度再拍
using System.IO;
using UnityEditor;
using System.Collections.Generic;
using UnityEngine;
using AbyssAngler;

namespace AbyssAngler.EditorTools
{
    public static class AAShots
    {
        public static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/进度截图/" + System.DateTime.Now.ToString("MMdd") + "_lookdev"));

        public static string Shot(string name, float x, float y, float z, float pitch, float yaw, float fov = 75, int w = 1600, int h = 900, float time = 12.3f)
        {
            var cam = Camera.main; if (!cam) return "没有相机";
            var glob = Object.FindFirstObjectByType<AAGlobals>();
            if (glob) { glob.fixedTime = time; glob.Push(); }
            foreach (var r in Object.FindObjectsByType<PondRipples>(FindObjectsSortMode.None)) r.SeedAt(time);
            cam.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(pitch, yaw, 0));
            cam.fieldOfView = fov;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            cam.targetTexture = null; RenderTexture.active = null; rt.Release(); Object.DestroyImmediate(rt);
            Directory.CreateDirectory(Dir); var path = Path.Combine(Dir, name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            if (glob) glob.fixedTime = -1;
            return path;
        }

        /// Play 模式里拍（另开一台相机，不动玩家相机，也不冻结时间）：默认从玩家头的位置看向 (yaw, pitch)
        public static string Live(string name, float pitch, float yaw, float fov = 75, float x = 0, float y = 1.6f, float z = 0, int w = 1280, int h = 800)
        {
            var main = Camera.main; var go = new GameObject("ShotCam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(main); cam.targetTexture = null;
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = false;
            go.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(pitch, yaw, 0)); cam.fieldOfView = fov;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null; cam.targetTexture = null;
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/进度截图/" + System.DateTime.Now.ToString("MMdd") + "_play")); Directory.CreateDirectory(dir); var path = Path.Combine(dir, name + ".png"); File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go); return path;
        }

        /// <summary>
        /// 头显合成预览（11-28：电脑上看到的 = 头显里看到的）：
        ///   ① 关掉编辑器假房间，清屏色 (0,0,0,0) 渲一张带透明度的图 A（就是头显交给系统合成的那张眼部图）；
        ///   ② 只开假房间（天空不化开）渲一张 B 当“透视画面”；
        ///   ③ 按 PICO 的合成公式叠：预乘 = A.rgb + B·(1 − A.a)；非预乘 = A.rgb·A.a + B·(1 − A.a)（MRRig.PremultipliedComposite，真机由 MRRig 设给系统）。
        ///   半透明东西（玻璃、萤火虫、水花、物体边缘的抗锯齿）在头显里的真实亮度 / 暗边只有这样才看得出来。
        /// </summary>
        public static string LiveHeadset(string name, float pitch, float yaw, float fov = 75, float x = 0, float y = 1.6f, float z = 0, int w = 1280, int h = 800)
        {
            var main = Camera.main; var go = new GameObject("ShotCam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(main); cam.targetTexture = null;
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = false;
            go.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(pitch, yaw, 0)); cam.fieldOfView = fov;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
            var stand = AA.Root("RoomStandIn"); var dome = AA.Root("Sky"); var win = AA.Root("SkyWindow");
            bool st0 = stand && stand.activeSelf, dm0 = dome && dome.activeSelf, wn0 = win && win.activeSelf;
            Texture2D Grab()
            {
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt; var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
                cam.targetTexture = null; RenderTexture.active = null; rt.Release(); Object.DestroyImmediate(rt); return t;
            }
            // ① 眼部图
            if (stand) stand.SetActive(false); if (dome) dome.SetActive(false); if (win) win.SetActive(true);
            var A = Grab();
            // ② 透视画面替身：只留假房间（全部墙面，不化开）
            var hidden = new List<Renderer>();
            foreach (var r in Object.FindObjectsByType<Renderer>()) if (r.enabled && (!stand || !r.transform.IsChildOf(stand.transform))) { r.enabled = false; hidden.Add(r); }
            if (stand) stand.SetActive(true); float env0 = Shader.GetGlobalFloat("_AAEnv"); Shader.SetGlobalFloat("_AAEnv", 0);
            var B = Grab();
            Shader.SetGlobalFloat("_AAEnv", env0); foreach (var r in hidden) if (r) r.enabled = true;
            if (stand) stand.SetActive(st0); if (dome) dome.SetActive(dm0); if (win) win.SetActive(wn0);
            // ③ 合成
            bool premul = MRRig.PremultipliedComposite;
            var a = A.GetPixels32(); var b = B.GetPixels32(); int semi = 0;
            for (int i = 0; i < a.Length; i++)
            {
                float al = a[i].a / 255f, k = premul ? 1 : al;
                if (al > 0.02f && al < 0.98f) semi++;
                a[i] = new Color32((byte)Mathf.Min(255, a[i].r * k + b[i].r * (1 - al)), (byte)Mathf.Min(255, a[i].g * k + b[i].g * (1 - al)), (byte)Mathf.Min(255, a[i].b * k + b[i].b * (1 - al)), 255);
            }
            A.SetPixels32(a); A.Apply();
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/进度截图/" + System.DateTime.Now.ToString("MMdd") + "_play")); Directory.CreateDirectory(dir); var path = Path.Combine(dir, name + ".png"); File.WriteAllBytes(path, A.EncodeToPNG());
            Object.DestroyImmediate(A); Object.DestroyImmediate(B); Object.DestroyImmediate(go);
            return $"{path}（{(premul ? "预乘" : "非预乘")}合成，半透明像素 {semi * 100f / a.Length:0.0}%）";
        }

        /// <summary>
        /// 商店截图分层（11-28 Vibe Lab 详情截图）：同一机位导出两张 —— ① 游戏层 RGBA（关掉假房间、清屏 (0,0,0,0)，就是头显交给系统合成的眼部图，含化开的天空）；
        ///   ② 白模房间（只留假房间、天空不化开）给生图转成写实客厅。合成在 Tools/promo/compose_mr.py（按头显的预乘公式）。手的替身不入画（头显里看到的是自己的真手）。
        /// </summary>
        public static string Layers(string dir, string name, Vector3 pos, Vector3 euler, float fov = 70, int w = 2560, int h = 1440, string hide = "UI,Tutorial")
        {
            var main = Camera.main; var go = new GameObject("ShotCam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(main); cam.targetTexture = null;
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = false;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler)); cam.fieldOfView = fov; cam.farClipPlane = Mathf.Max(cam.farClipPlane, 200);
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
            var stand = AA.Root("RoomStandIn"); var dome = AA.Root("Sky"); var win = AA.Root("SkyWindow"); var hands = GameObject.Find("Hands");
            bool st0 = stand && stand.activeSelf, dm0 = dome && dome.activeSelf, wn0 = win && win.activeSelf, hd0 = hands && hands.activeSelf;
            Texture2D Grab()
            {
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 }; cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt; var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
                cam.targetTexture = null; RenderTexture.active = null; rt.Release(); Object.DestroyImmediate(rt); return t;
            }
            if (hands) hands.SetActive(false);
            var app = Object.FindAnyObjectByType<AAApp>(); var off = new List<GameObject>();   // 提示纸条 / 教学纸签不入画
            if (app) foreach (var n in hide.Split(',')) { var tr = app.transform.Find(n); if (tr && tr.gameObject.activeSelf) { tr.gameObject.SetActive(false); off.Add(tr.gameObject); } }
            if (stand) stand.SetActive(false); if (dome) dome.SetActive(false); if (win) win.SetActive(true);
            var A = Grab();
            var hidden = new List<Renderer>();
            foreach (var r in Object.FindObjectsByType<Renderer>()) if (r.enabled && (!stand || !r.transform.IsChildOf(stand.transform))) { r.enabled = false; hidden.Add(r); }
            if (stand) stand.SetActive(true); float env0 = Shader.GetGlobalFloat("_AAEnv"); Shader.SetGlobalFloat("_AAEnv", 0);
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.8f, 0.8f, 0.8f, 1);
            var B = Grab();
            Shader.SetGlobalFloat("_AAEnv", env0); foreach (var r in hidden) if (r) r.enabled = true;
            if (stand) stand.SetActive(st0); if (dome) dome.SetActive(dm0); if (win) win.SetActive(wn0); if (hands) hands.SetActive(hd0); foreach (var o in off) o.SetActive(true);
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, name + "_game.png"), A.EncodeToPNG()); File.WriteAllBytes(Path.Combine(dir, name + "_room.png"), B.EncodeToPNG());
            Object.DestroyImmediate(A); Object.DestroyImmediate(B); Object.DestroyImmediate(go);
            return name + " ok";
        }

        /// <summary>切换透视合成方式（对比用；命令通道里引用不到 PICO 程序集）</summary>
        public static bool Premul { get => MRRig.PremultipliedComposite; set => MRRig.PremultipliedComposite = value; }
        public static void Night(float k) { var g = Object.FindFirstObjectByType<AAGlobals>(); if (g) { g.night = k; g.Push(); } }
        public static void Env(float k) { var g = Object.FindFirstObjectByType<AAGlobals>(); if (g) { g.envelop = k; g.Push(); } }
    }
}
