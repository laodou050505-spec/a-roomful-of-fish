// 打包相关：启动画面（MADE WITH + TRIPO，照 Unity 那张横排）。
// 头显（XR）里 Unity 不画“标志列表”，只认 Virtual Reality Splash Image 这一张贴图，所以两处都要填（做法照霓虹巨兽 MonsterBuild.ApplySplash）。
// 两张图沿用霓虹巨兽 11-17 用户定稿的那套（Art/Brand/made_with_tripo*.png）；标志原样，不改色、不拉伸。
using UnityEditor;
using UnityEngine;

namespace AbyssAngler.EditorTools
{
    public static class AABuild
    {
        const string SplashPath = "Assets/_AbyssAngler/Art/Brand/made_with_tripo.png";
        const string VrSplashPath = "Assets/_AbyssAngler/Art/Brand/made_with_tripo_vr.png";

        [MenuItem("鱼满堂/设置启动画面（MADE WITH TRIPO）")]
        public static string ApplySplash()
        {
            var ti = AssetImporter.GetAtPath(SplashPath) as TextureImporter;
            if (ti == null) return "没找到启动画面图 " + SplashPath;
            if (ti.textureType != TextureImporterType.Sprite || ti.mipmapEnabled || ti.textureCompression != TextureImporterCompression.Uncompressed)
            { ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.mipmapEnabled = false; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.alphaIsTransparency = true; ti.SaveAndReimport(); }
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(SplashPath);
            if (!sp) return "启动画面图导入失败 " + SplashPath;
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
            PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2f, sp) };

            var vi = AssetImporter.GetAtPath(VrSplashPath) as TextureImporter;
            if (vi == null) return "没找到头显启动图 " + VrSplashPath;
            if (vi.textureType != TextureImporterType.Default || vi.mipmapEnabled || vi.textureCompression != TextureImporterCompression.Uncompressed || vi.npotScale != TextureImporterNPOTScale.None)
            { vi.textureType = TextureImporterType.Default; vi.mipmapEnabled = false; vi.textureCompression = TextureImporterCompression.Uncompressed; vi.npotScale = TextureImporterNPOTScale.None; vi.wrapMode = TextureWrapMode.Clamp; vi.sRGBTexture = true; vi.SaveAndReimport(); }
            var vt = AssetDatabase.LoadAssetAtPath<Texture2D>(VrSplashPath);
            var all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (!vt || all == null || all.Length == 0) return "头显启动图没设上";
            var so = new SerializedObject(all[0]); var prop = so.FindProperty("m_VirtualRealitySplashScreen");
            if (prop == null) return "这个版本的 Unity 没有 m_VirtualRealitySplashScreen";
            if (prop.objectReferenceValue != vt) { prop.objectReferenceValue = vt; so.ApplyModifiedPropertiesWithoutUndo(); }
            AssetDatabase.SaveAssets();
            return "启动画面：标志列表 = MADE WITH TRIPO（2 秒），Unity 标志已关；头显启动图 = " + vt.name + " " + vt.width + "×" + vt.height;
        }
    }
}
