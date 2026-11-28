// 正式场景：材质模板（Resources/Mats）+ Scenes/Main.unity。菜单「鱼满堂/搭正式场景」或 cs.py 'AAMain.Build()'。
// 静态部分沿用样板间（AALookDev.Build 搭池子 / 屋台 / 天空 / 房间替身），这里去掉样板里摆的静态鱼和静态鱼线，加上运行入口 AAApp 和真机天窗 SkyWindow。
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace AbyssAngler.EditorTools
{
    public static class AAMain
    {
        const string Root = "Assets/_AbyssAngler", Mats = Root + "/Resources/Mats";

        static Material M(string name, string shader, System.Action<Material> set)
        {
            Directory.CreateDirectory(Mats); var p = $"{Mats}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, p); }
            m.shader = Shader.Find(shader); set(m); EditorUtility.SetDirty(m); return m;
        }
        static Color C(int h) => AbyssAngler.FishLook.Hex(h);
        static void Toon(string n, Color c, System.Action<Material> x = null) => M(n, "AA/Toon", m => { m.SetColor("_BaseColor", c); x?.Invoke(m); });
        static void Unlit(string n, Color c, bool transparent, System.Action<Material> x = null) => M(n, "Universal Render Pipeline/Unlit", m =>
        {
            m.SetColor("_BaseColor", c); if (!transparent) { x?.Invoke(m); return; }
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); m.SetInt("_SrcBlendAlpha", (int)BlendMode.One); m.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); x?.Invoke(m);
        });
        static Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Art/Generated/{n}.png");
        static Texture2D SaveTex(string name, Texture2D t)
        {
            var p = $"{Root}/Art/Generated/{name}.png"; File.WriteAllBytes(p, t.EncodeToPNG()); AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceSynchronousImport); return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        [MenuItem("鱼满堂/搭材质模板")]
        public static string BuildMats()
        {
            var plank = Tex("painted_plank");
            // 牌子的木面 / 纸面：手绘笔触，边缘略深（不是整块平色）
            var wood = SaveTex("sign_wood", MeshKit.SignWood()); var paper = SaveTex("sign_paper", MeshKit.SignPaper()); var dot = SaveTex("fx_dot", MeshKit.Dot());
            Toon("sign_wood", Color.white, m => { m.SetTexture("_BaseMap", wood); m.SetColor("_ShadowTint", new Color(0.72f, 0.6f, 0.62f)); m.SetFloat("_Rim", 0); });
            Toon("sign_paper", Color.white, m => { m.SetTexture("_BaseMap", paper); m.SetColor("_ShadowTint", new Color(0.82f, 0.76f, 0.78f)); m.SetFloat("_Rim", 0); });
            // 和纸：真纸原件图集（Tools/ui/washi_atlas.py → Resources/UI/washi.png），透明度裁切、双面
            if (AssetImporter.GetAtPath($"{Root}/Resources/UI/washi.png") is TextureImporter wi && (!wi.alphaIsTransparency || wi.maxTextureSize != 2048))
            { wi.alphaIsTransparency = true; wi.mipmapEnabled = true; wi.maxTextureSize = 2048; wi.anisoLevel = 4; wi.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6 }); wi.SaveAndReimport(); }
            M("washi", "AA/Paper", m => m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Resources/UI/washi.png")));
            if (AssetImporter.GetAtPath($"{Root}/Resources/UI/seals.png") is TextureImporter si && !si.alphaIsTransparency) { si.alphaIsTransparency = true; si.mipmapEnabled = true; si.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6 }); si.SaveAndReimport(); }
            M("ink", "AA/Ink", m => m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Resources/UI/seals.png")));
            // 封面：标题墨迹（Tools/ui/title_ink.py）、TRIPO 黑字标志（原样，当墨盖在纸上）、金色青海波纸带（Tools/ui/seigaiha.py）
            foreach (var (cpath, srgb) in new[] { ($"{Root}/Resources/UI/title_ink.png", true), ($"{Root}/Resources/UI/seigaiha.png", true), ($"{Root}/Resources/Brand/tripo_logo_h_800_black.png", true) })
                if (AssetImporter.GetAtPath(cpath) is TextureImporter ci && !ci.alphaIsTransparency) { ci.alphaIsTransparency = true; ci.mipmapEnabled = true; ci.anisoLevel = 4; ci.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_4x4 }); ci.SaveAndReimport(); }
            M("title_ink", "AA/Ink", m => m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Resources/UI/title_ink.png")));
            M("brand_ink", "AA/Ink", m => m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Resources/Brand/tripo_logo_h_800_black.png")));
            M("gold_ribbon", "AA/Paper", m => { m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Resources/UI/seigaiha.png")); m.SetColor("_ShadowTint", new Color(0.8f, 0.66f, 0.6f)); m.SetColor("_BackTint", new Color(0.97f, 0.9f, 0.78f)); m.SetFloat("_Cutoff", 0.5f); });
            Toon("toon_prop", Color.white); Toon("toon_wood", Color.white, m => { m.SetTexture("_BaseMap", plank); m.SetColor("_ShadowTint", new Color(0.66f, 0.52f, 0.56f)); }); Toon("toon_wood_dark", new Color(0.62f, 0.5f, 0.42f), m => { m.SetTexture("_BaseMap", plank); m.SetColor("_ShadowTint", new Color(0.6f, 0.48f, 0.54f)); });
            Toon("toon_cork", C(0xc89a68)); Toon("toon_brass", C(0xd8a850), m => m.SetColor("_ShadowTint", new Color(0.62f, 0.48f, 0.4f))); Toon("toon_red", C(0xb83a28)); Toon("toon_dark", C(0x2a1a12)); Toon("toon_leather", C(0x7a3a26)); Toon("toon_globe", C(0x5aa0a0)); Toon("coin", C(0xd89a40)); Toon("rope", C(0xb89a6a)); Toon("string", new Color(0.66f, 0.55f, 0.4f), m => m.SetFloat("_Rim", 0.05f)); Toon("bamboo_m", new Color(0.78f, 0.68f, 0.4f)); Toon("bamboo_dark_m", new Color(0.55f, 0.45f, 0.25f));
            Unlit("line_air", C(0xf2ede2), false); Unlit("line_under", new Color(0.85f, 0.95f, 1f, 0.5f), true, m => m.renderQueue = 2970); Unlit("line_water", new Color(0.8f, 0.93f, 0.97f, 0.6f), true); Unlit("glass", new Color(0.82f, 0.93f, 0.93f, 0.22f), true); Unlit("hand_ghost", new Color(0.91f, 0.77f, 0.66f, 0.42f), true);
            M("fish_shadow", "AA/FishShadow", m => { });
            M("fx_spark", "AA/Spark", m => { });   // 11-28：空捏时指尖的一圈小涟漪（GazeCueView）
            M("fx_arc", "AA/Arc", m => { });   // 11-28：雷鳗身边的电弧（LegendView）
            M("fx_outline", "AA/Outline", m => { });   // 11-28：交互描边的外壳（GazeCueView 复制它；放在 Resources 里保证着色器打进包）
            M("fx_drop", "Universal Render Pipeline/Particles/Unlit", m => { m.SetTexture("_BaseMap", dot); m.SetFloat("_Surface", 1); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3010; m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); m.SetInt("_SrcBlendAlpha", (int)BlendMode.One); m.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); });
            M("fx_paper", "Universal Render Pipeline/Particles/Unlit", m => { m.SetColor("_BaseColor", Color.white); m.SetFloat("_Cull", 0); });
            var tp = $"{Root}/Resources/InputTuning.asset"; if (!AssetDatabase.LoadAssetAtPath<AbyssAngler.InputTuning>(tp)) AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<AbyssAngler.InputTuning>(), tp);
            AssetDatabase.SaveAssets(); return "材质模板 " + Directory.GetFiles(Mats, "*.mat").Length;
        }

        [MenuItem("鱼满堂/搭正式场景")]
        public static string Build()
        {
            var s0 = AALookDev.Build(); BuildMats();
            // 去掉样板里的静态件：空中 / 水下的鱼、静态鱼线
            var fish = GameObject.Find("Fish"); if (fish) Object.DestroyImmediate(fish);
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t && t.name.StartsWith("Line") && t.parent && t.parent.name == "RodStand").ToList()) Object.DestroyImmediate(t.gameObject);
            // 灯笼：白天灭、夜里亮（材质自发光跟 _AALamp）
            foreach (var n in new[] { "lantern_paper", "toro_fire" }) { var m = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Generated/{n}.mat"); if (m) { m.SetFloat("_LampEmis", 0.92f); EditorUtility.SetDirty(m); } }
            // 真机天窗：天花板 + 四墙（默认房间大小；有房间数据时 SkyView 按真实房间改）
            var win = new GameObject("SkyWindow").transform; float x0 = -2.4f, x1 = 2.4f, z0 = -1.8f, z1 = 2.8f, H = AALookDev.RoomH;
            void Wall(string n, Vector3 c, Vector3 e, Vector2 size, float ceil) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>()); q.name = n; q.transform.SetParent(win); q.transform.position = c; q.transform.rotation = Quaternion.Euler(e); q.transform.localScale = new Vector3(size.x, size.y, 1); var m = new Material(Shader.Find("AA/SkyWindow")); m.SetFloat("_Ceiling", ceil); m.SetFloat("_RoomH", H); var p = $"{Root}/Art/Generated/skywin_{(ceil > 0.5f ? "ceil" : "wall")}.mat"; var ex = AssetDatabase.LoadAssetAtPath<Material>(p); if (!ex) { AssetDatabase.CreateAsset(m, p); ex = m; } ex.shader = m.shader; ex.SetFloat("_Ceiling", ceil); ex.SetFloat("_RoomH", H); q.GetComponent<MeshRenderer>().sharedMaterial = ex; }
            Wall("Ceil", new Vector3(0, H, (z0 + z1) / 2), new Vector3(-90, 0, 0), new Vector2(x1 - x0, z1 - z0), 1);
            Wall("Front", new Vector3(0, H / 2, z1), Vector3.zero, new Vector2(x1 - x0, H), 0); Wall("Back", new Vector3(0, H / 2, z0), new Vector3(0, 180, 0), new Vector2(x1 - x0, H), 0); Wall("Left", new Vector3(x0, H / 2, (z0 + z1) / 2), new Vector3(0, -90, 0), new Vector2(z1 - z0, H), 0); Wall("Right", new Vector3(x1, H / 2, (z0 + z1) / 2), new Vector3(0, 90, 0), new Vector2(z1 - z0, H), 0);
            win.gameObject.SetActive(false);
            AAShore.Build();   // 池边：卵石滩 / 青苔 / 草 / 芦苇 / 睡莲（要在池边物件都摆好之后，才能避让）
            // 玩家原点 + 入口
            var cam = Camera.main; var org = new GameObject("XROrigin").transform; cam.transform.SetParent(org, true);
            var app = new GameObject("App").AddComponent<AbyssAngler.AAApp>(); app.cam = cam; app.origin = org;
            if (!cam.GetComponent<AudioListener>()) cam.gameObject.AddComponent<AudioListener>();
            var path = Root + "/Scenes/Main.unity"; EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };
            return s0 + "；正式场景 " + path;
        }
    }
}
