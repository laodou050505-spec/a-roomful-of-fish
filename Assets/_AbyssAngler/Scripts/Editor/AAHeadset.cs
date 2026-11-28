// 头显准备：打包流程（照《摘星》StarstrungBuild，同事 11-26 头显实测通过）+ 头显自查（把以前各款游戏在头显上踩过的坑做成可重复的检查）。
//   打包：cs.py 里调 AAHeadset.BuildApkNow()（同步跑；delayCall 在编辑器后台不触发）。结果写 Logs/android_build.txt。
//   自查：AAHeadset.Check() → 一行一项，✓ / ✗ / ⚠。打包前自动跑一遍，有 ✗ 就不打。
// 踩过的坑（出处）：视角锁死 / 透视透明度 / 手眼设置（摘星）、启动卡死 = 旧数据分片（万圣节）、Shader.Find 被剔除（双偶）、
//   实例化变体被剔除（霓虹巨兽）、没 AudioListener 没声音（梦境玩具战）、叠加材质在透视上留黑点（琴村 / 天底）、受光材质变色（梦境玩具战）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using AbyssAngler;

namespace AbyssAngler.EditorTools
{
    public static class AAHeadset
    {
        public const string PackageId = "com.abyssangler.game", ProductName = "鱼满堂", Scene = "Assets/_AbyssAngler/Scenes/Main.unity";
        const string Report = "Logs/android_build.txt";
        static readonly string[] EditorOnlyRoots = { "RoomStandIn", "Sky" };   // 编辑器里代替真实房间 / 天空的替身：打包时整个剔掉

        // ── 设置 ──
        [MenuItem("鱼满堂/头显设置（PICO 手势 / 透视 / 横屏 / 环境光锁定）")]
        public static string ApplySettings()
        {
            var c = AssetDatabase.LoadAssetAtPath<ByteDance.PICO.XR.PXR_ProjectSetting>("Assets/Resources/PXR_ProjectSetting.asset");
            if (c) { c.handTracking = true; c.videoSeeThrough = true; c.eyeTracking = true; c.handTrackingSupportType = ByteDance.PICO.XR.HandTrackingSupport.ControllersAndHands; EditorUtility.SetDirty(c); }   // 11-27 用户要眼动辅助（看到能交互的东西有反馈）；读不到眼动时用头的朝向（摘星同事开了眼动，真机实测通过）
            ApplyIcon();
            var t = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(t, PackageId);
            PlayerSettings.productName = ProductName;
            PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)29;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;   // PICO SDK 校验：不能用 GameActivity
            foreach (var path in new[] { "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/Mobile_RPAsset.asset" })   // 万一开了后处理也不破坏透视的透明度
            {
                var a = AssetDatabase.LoadMainAssetAtPath(path); if (!a) continue;
                var so = new SerializedObject(a); var pr = so.FindProperty("m_AllowPostProcessAlphaOutput"); if (pr != null && !pr.boolValue) { pr.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
            var gs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]); var inst = gs.FindProperty("m_InstancingStripping");
            if (inst != null && inst.intValue != 2) { inst.intValue = 2; gs.ApplyModifiedPropertiesWithoutUndo(); }   // Keep All：运行时建的材质用到实例化变体也不被剔
            AABuild.ApplySplash();
            // 环境光：把编辑器里算好的环境光抄进 AAApp（头显里原样用）
            var app = UnityEngine.Object.FindAnyObjectByType<AAApp>();
            if (app)
            {
                var sh = RenderSettings.ambientProbe; var arr = new float[27]; for (int ch = 0; ch < 3; ch++) for (int k = 0; k < 9; k++) arr[ch * 9 + k] = sh[ch, k];
                app.ambientSH = arr; app.auto = false; app.fresh = false; EditorUtility.SetDirty(app);   // 自动玩家 / 免存档只给编辑器自测用，打包一律关
            }
            foreach (var n in EditorOnlyRoots) { var go = GameObject.Find(n); if (go && go.tag != "EditorOnly") { go.tag = "EditorOnly"; EditorUtility.SetDirty(go); } }
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            return "头显设置已写入";
        }

        public const string IconPath = "Assets/_AbyssAngler/Art/Brand/app_icon.png";
        /// <summary>应用图标（11-28：金鱼跃出小池子，Tripo banana_pro 插画）：默认图标 + 安卓普通 / 圆形图标。不压缩、不开 mipmap（图标边缘不糊）</summary>
        public static string ApplyIcon()
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(IconPath); if (ti == null) return "没找到图标 " + IconPath;
            if (ti.textureCompression != TextureImporterCompression.Uncompressed || ti.mipmapEnabled) { ti.textureCompression = TextureImporterCompression.Uncompressed; ti.mipmapEnabled = false; ti.npotScale = TextureImporterNPOTScale.None; ti.SaveAndReimport(); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { tex });
            var nt = NamedBuildTarget.Android;
            foreach (var kind in new[] { UnityEditor.Android.AndroidPlatformIconKind.Legacy, UnityEditor.Android.AndroidPlatformIconKind.Round })
            { var icons = PlayerSettings.GetPlatformIcons(nt, kind); foreach (var ic in icons) ic.SetTextures(tex); PlayerSettings.SetPlatformIcons(nt, kind, icons); }
            AssetDatabase.SaveAssets(); return "图标已设置";
        }

        // ── 自查 ──
        public static List<string> Check()
        {
            var r = new List<string>();
            void Ok(bool cond, string ok, string bad, bool warnOnly = false) => r.Add(cond ? "✓ " + ok : (warnOnly ? "⚠ " : "✗ ") + bad);
            var c = AssetDatabase.LoadAssetAtPath<ByteDance.PICO.XR.PXR_ProjectSetting>("Assets/Resources/PXR_ProjectSetting.asset");
            Ok(c && c.handTracking, "PICO 手势追踪已开", "PICO 手势追踪没开（头显里手不出来）");
            Ok(c && c.videoSeeThrough, "PICO 视频透视已开", "PICO 视频透视没开（头显里是黑的）");
            Ok(PlayerSettings.defaultInterfaceOrientation == UIOrientation.LandscapeLeft, "横屏固定", "屏幕方向不是横屏固定");
            Ok(PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) == ScriptingImplementation.IL2CPP && PlayerSettings.Android.targetArchitectures == AndroidArchitecture.ARM64, "IL2CPP + ARM64", "脚本后端 / 架构不对");
            Ok(PlayerSettings.Android.applicationEntry == AndroidApplicationEntry.Activity, "入口 Activity（PICO 要求）", "入口不是 Activity");
            Ok(Path.GetFullPath(".").All(ch => ch < 128), "工程路径全是英文", "工程路径含中文（安卓打包会卡死）");
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            Ok(ps.FindProperty("m_VirtualRealitySplashScreen")?.objectReferenceValue != null && !PlayerSettings.SplashScreen.showUnityLogo, "启动画面 MADE WITH TRIPO（含头显专用图）", "启动画面没设好");
            // 场景
            var app = UnityEngine.Object.FindAnyObjectByType<AAApp>();
            Ok(app && !app.auto && !app.fresh, "AAApp 自动玩家 / 免存档都关着", "AAApp 的 auto / fresh 开着（打包后会自己玩、不存档）");
            var globs = UnityEngine.Object.FindAnyObjectByType<AAGlobals>();
            Ok(globs && globs.skyBakeMat && globs.skyBakeMat.shader && globs.skyBakeMat.shader.name == "Hidden/AA/SkyBake" && globs.noiseTex && globs.puffTex, "天空全景图烘焙材质 + 噪声查找图已挂在 AAGlobals 上", "AAGlobals 缺天空烘焙材质或噪声查找图（头显里天空是黑的、云边不动）—— 跑 AALookDev.SetupGlobals");
            if (globs && globs.noiseTex) { var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(globs.noiseTex)); var ap = ti.GetPlatformTextureSettings("Android"); Ok(ap.overridden && ap.format == TextureImporterFormat.RGBA32 && !ti.sRGBTexture && !ti.mipmapEnabled, "噪声查找图安卓不压缩、线性、无 mipmap（和编辑器同一份数据）", "噪声查找图安卓导入设置不对（压缩会让云边一块块）"); }
            Ok(MRRig.PremultipliedComposite && File.ReadAllText("Assets/_AbyssAngler/Scripts/Runtime/Input/MRRig.cs").Contains("UPxr_EnablePremultipliedAlpha(PremultipliedComposite)"), "透视合成用预乘（物体边缘 / 玻璃 / 萤火虫不发暗，和编辑器头显预览 AAShots.LiveHeadset 一致；未经真机验证，装机第一件看）", "MRRig 没把预乘合成设给系统（半透明处颜色被乘两次 α：物体边缘一圈暗边、玻璃 / 萤火虫发暗）");
            { double mb = TextureBudgetMB(out int nTex); Ok(mb <= 120, $"贴图显存按格式估算 {mb:0} MB / {nTex} 张（+ 天空全景图 26 MB，规范上限 150 MB）", $"贴图显存估算 {mb:0} MB 超了（加天空全景图 26 MB 会超过规范 150 MB）—— 大图安卓改 ASTC 5×5（不要降分辨率）"); }
            { var di = PlayerSettings.GetIconsForTargetGroup(BuildTargetGroup.Unknown); Ok(di != null && di.Length > 0 && di[0] && AssetDatabase.GetAssetPath(di[0]) == IconPath, "应用图标已设置（金鱼跃出池子）", "应用图标没设置（头显应用列表里是 Unity 默认图标）—— 跑 AAHeadset.ApplyIcon"); }
            Ok(app && app.ambientSH != null && app.ambientSH.Length == 27, "环境光已锁定进 AAApp", "环境光没锁定（先跑 ApplySettings）");
            Ok(app && app.cam && app.origin && app.cam.transform.parent == app.origin, "相机挂在 XROrigin 下（对准靠移 XROrigin）", "相机不在 XROrigin 下");
            Ok(UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 1, "场景里恰好一个 AudioListener", "AudioListener 数量不对（没有就没声音）");
            Ok(app && app.cam && app.cam.nearClipPlane <= 0.05f, "近裁剪 " + (app ? app.cam.nearClipPlane : 0) + " m（手里的鱼不被切）", "近裁剪太大");
            foreach (var n in EditorOnlyRoots) { var go = GameObject.Find(n); Ok(!go || go.CompareTag("EditorOnly"), n + " 标为 EditorOnly（不进包）", n + " 没标 EditorOnly（编辑器替身会被打进包）"); }
            int missing = 0; foreach (var go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None)) missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            Ok(missing == 0, "场景没有丢失的脚本", missing + " 个丢失脚本");
            Ok(RenderSettings.ambientMode != UnityEngine.Rendering.AmbientMode.Skybox, "环境光不依赖天空盒（" + RenderSettings.ambientMode + "）", "环境光用天空盒（头显里没有天空盒，颜色会变）");
            // 渲染管线
            var rp = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            Ok(rp && !rp.supportsHDR, "管线 HDR 关", "管线 HDR 开着（一体机吃不消）");
            Ok(rp && rp.msaaSampleCount == 4, "MSAA 4×", "MSAA 不是 4×", true);
            Ok(rp && !rp.supportsCameraDepthTexture && !rp.supportsCameraOpaqueTexture, "不要深度图 / 不透明图", "开了深度图或不透明图（多一次拷贝）");
            Ok(rp && rp.shadowDistance <= 5f, "阴影距离 " + (rp ? rp.shadowDistance : 0) + " m", "阴影距离太远");
            Ok(QualitySettings.names.Length == 1, "只有一个质量档（头显用的就是它）", "有多个质量档，要确认安卓用哪个", true);
            var camData = app && app.cam ? app.cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() : null;
            Ok(camData && !camData.renderPostProcessing, "相机不开后处理（透视下后处理会破坏透明度）", "相机开着后处理");
            // 着色器：透明的必须单独混合透明度（只叠加），否则透视下会把后面的实物“擦透”或留黑块
            foreach (var f in Directory.GetFiles("Assets/_AbyssAngler/Shaders", "*.shader"))
            {
                var s = File.ReadAllText(f);
                foreach (Match m in Regex.Matches(s, @"Blend\s+(\w+)\s+(\w+)(\s*,\s*(\w+)\s+(\w+))?"))
                    if (!m.Groups[3].Success && m.Groups[1].Value == "SrcAlpha") r.Add("✗ " + Path.GetFileName(f) + "：" + m.Value + " 没单独写透明度混合");   // 预乘（One OneMinusSrcAlpha）和叠加（One One）透明度只增不减，没问题；SrcAlpha 开头的会把透明度算成 a²、把后面的实物擦透
                if (!s.Contains("UNITY_VERTEX_OUTPUT_STEREO") && !s.Contains("ColorMask 0") && !s.Contains("非相机渲染")) r.Add("✗ " + Path.GetFileName(f) + " 没做双目单通道（头显里只有一只眼看得到）");
            }
            // 代码：Shader.Find 会被打包剔除；运行时 EnableKeyword 用 shader_feature 变体会被剔除
            foreach (var f in Directory.GetFiles("Assets/_AbyssAngler/Scripts/Runtime", "*.cs", SearchOption.AllDirectories))
            {
                var s = File.ReadAllText(f);
                if (s.Contains("Shader.Find(")) r.Add("✗ " + Path.GetFileName(f) + " 用了 Shader.Find（打包会被剔除，改用 Resources 里的材质）");
                if (s.Contains("EnableKeyword(")) r.Add("⚠ " + Path.GetFileName(f) + " 运行时开关关键字（确认这个变体有材质资产在用）");
                if (s.Contains("using UnityEditor") && !s.Contains("#if UNITY_EDITOR")) r.Add("✗ " + Path.GetFileName(f) + " 运行时代码引用了 UnityEditor（打包编译不过）");
            }
            // 运行时按名字找的物体：GameObject.Find 找不到关着的（11-27 天窗在头显里永远不出来）；AA.Root 要能在场景根上找到
            var rootNames = new HashSet<string>(EditorSceneManager.GetActiveScene().GetRootGameObjects().Select(g => g.name));
            foreach (var f in Directory.GetFiles("Assets/_AbyssAngler/Scripts/Runtime", "*.cs", SearchOption.AllDirectories))
            {
                var s = File.ReadAllText(f);
                if (s.Contains("GameObject.Find(")) r.Add("✗ " + Path.GetFileName(f) + " 用了 GameObject.Find（找不到关着的物体，改用 AA.Root）");
                foreach (Match m in Regex.Matches(s, @"AA\.Root\(""([^""]+)""\)")) if (!rootNames.Contains(m.Groups[1].Value)) r.Add("✗ " + Path.GetFileName(f) + " 要找的 " + m.Groups[1].Value + " 不在场景根上");
            }
            // 资源里的材质：着色器都在、不是洋红
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_AbyssAngler/Resources" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (!m.shader || m.shader.name == "Hidden/InternalErrorShader") r.Add("✗ 材质 " + m.name + " 着色器丢了");
            }
            Ok(!Directory.Exists("Library/Bee/Android/Prj/IL2CPP/Gradle/unityLibrary/src/main/assets"), "没有旧的数据分片残留", "有旧数据分片（打包前会自动删）", true);
            return r;
        }

        /// <summary>游戏实际用到的贴图（场景所有渲染器含关着的 + Resources 材质 / 模型 / 贴图）按安卓格式估算显存（编辑器的内存统计会多算一份副本，不准）</summary>
        public static double TextureBudgetMB(out int count)
        {
            var mats = new HashSet<Material>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include)) foreach (var m in r.sharedMaterials) if (m) mats.Add(m);
            foreach (var m in Resources.LoadAll<Material>("")) if (m) mats.Add(m);
            foreach (var g in Resources.LoadAll<GameObject>("Models")) foreach (var r in g.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m) mats.Add(m);
            var texs = new HashSet<Texture2D>();
            foreach (var m in mats) foreach (var id in m.GetTexturePropertyNameIDs()) if (m.GetTexture(id) is Texture2D t) texs.Add(t);
            foreach (var t in Resources.LoadAll<Texture2D>("")) texs.Add(t);
            double sum = 0;
            foreach (var t in texs)
            {
                var ti = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) as TextureImporter; string f = ti ? ti.GetAutomaticFormat("Android").ToString() : t.format.ToString();
                var ap = ti ? ti.GetPlatformTextureSettings("Android") : null; if (ap != null && ap.overridden) f = ap.format.ToString();
                double bpp = f.Contains("4x4") ? 8 : f.Contains("5x5") ? 5.12 : f.Contains("6x6") ? 3.56 : f.Contains("8x8") ? 2 : f.Contains("RGBA32") || f.Contains("ARGB32") ? 32 : f.Contains("RGB24") ? 24 : f.Contains("Alpha8") || f.Contains("R8") ? 8 : 16;
                int w = t.width, h = t.height; if (ap != null && ap.overridden && ap.maxTextureSize < Mathf.Max(w, h)) { float k = ap.maxTextureSize / (float)Mathf.Max(w, h); w = Mathf.RoundToInt(w * k); h = Mathf.RoundToInt(h * k); }
                sum += (double)w * h * bpp / 8 * (t.mipmapCount > 1 ? 1.333 : 1) * (ti && ti.isReadable ? 2 : 1);
            }
            count = texs.Count; return sum / 1048576;
        }

        // ── 打包 ──
        /// <summary>
        /// 导出 Android Gradle 工程（Vibe Lab 投稿用：打包机只认导出工程）。和 BuildApkNow 同一套设置和自查，只是不出 APK、导出到 dir、不导出调试符号。
        /// 之后用 AndroidExportFix/_tools5 的 finish5.sh → vibelab_apply.sh → push5.sh 整理成官方格式、终验并推送。
        /// cs.py 'result.Log(AAHeadset.ExportAndroid("/绝对路径/a-roomful-of-fish-android"));'
        /// </summary>
        public static string ExportAndroid(string dir)
        {
            if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any()) return "Failed 导出目录不是空的：" + dir;
            var oldSym = UnityEditor.Android.UserBuildSettings.DebugSymbols.level;
            try { UnityEditor.Android.UserBuildSettings.DebugSymbols.level = Unity.Android.Types.DebugSymbolLevel.None; return BuildApkNow(dir); }
            finally { UnityEditor.Android.UserBuildSettings.DebugSymbols.level = oldSym; EditorUserBuildSettings.exportAsGoogleAndroidProject = false; }
        }

        /// <summary>同步打包（cs.py 里直接调；要先切到 Android 平台）。exportDir 不为空 = 导出 Gradle 工程到这个目录。</summary>
        public static string BuildApkNow(string exportDir = null)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) return "先切到 Android：EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android)（要重新压贴图）";
            string msg;
            try
            {
                ApplySettings();
                var bad = Check().Where(x => x.StartsWith("✗")).ToList();
                if (bad.Count > 0) return "自查没过，不打包：\n" + string.Join("\n", bad);
                int vc = Math.Max(PlayerSettings.Android.bundleVersionCode + 1, (int)((DateTime.Now - new DateTime(2026, 1, 1)).TotalMinutes));   // 按打包时间：只增不减，头显不会当成降级拒装
                PlayerSettings.Android.bundleVersionCode = vc; PlayerSettings.bundleVersion = "0.1." + DateTime.Now.ToString("MMdd");   // 版本名 V0.1.月日（和其他几款一致）；版本号按分钟只增不减
                string ks = Path.GetFullPath("Keystore/abyssangler.keystore"), pw = "Keystore/keystore_pass.txt";
                if (File.Exists(ks) && File.Exists(pw)) { string pass = File.ReadAllText(pw).Trim(); PlayerSettings.Android.useCustomKeystore = true; PlayerSettings.Android.keystoreName = ks; PlayerSettings.Android.keystorePass = pass; PlayerSettings.Android.keyaliasName = "abyssangler"; PlayerSettings.Android.keyaliasPass = pass; }
                else PlayerSettings.Android.useCustomKeystore = false;   // 没有正式签名就用调试签名
                EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle; EditorUserBuildSettings.buildAppBundle = false; EditorUserBuildSettings.exportAsGoogleAndroidProject = exportDir != null;
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
                foreach (var d in new[] { "Library/Bee/Android/Prj/IL2CPP/Gradle/unityLibrary/src/main/assets", "Library/Bee/Android/Prj/Mono2x/Gradle/unityLibrary/src/main/assets" })   // 旧数据分片混进新包会启动卡死（万圣节）
                    if (Directory.Exists(d)) Directory.Delete(d, true);
                Directory.CreateDirectory("Builds");
                var path = exportDir ?? Path.GetFullPath($"Builds/RoomfulOfFish_{DateTime.Now:MMdd_HHmm}.apk");
                var rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = path, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None });
                var s = rep.summary; long bytes = File.Exists(path) ? new FileInfo(path).Length : 0;
                msg = exportDir != null ? $"{s.result} 用时 {s.totalTime.TotalMinutes:0.0} 分钟 导出工程 错误 {s.totalErrors} 版本 {PlayerSettings.bundleVersion} / {PlayerSettings.Android.bundleVersionCode} → {path}" : $"{s.result} 用时 {s.totalTime.TotalMinutes:0.0} 分钟 安装包 {bytes / 1048576f:0.0} MB 错误 {s.totalErrors} 版本 {PlayerSettings.bundleVersion} → {path}";
            }
            catch (Exception e) { msg = "失败 " + e.Message; }
            Directory.CreateDirectory("Logs"); File.AppendAllText(Report, DateTime.Now.ToString("MM-dd HH:mm ") + msg + "\n");
            return msg;
        }
    }
}
