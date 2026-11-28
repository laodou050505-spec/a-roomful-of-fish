// P2 模型导入（照灯阵 LWArt）：ArtSource/ModelsP2/<名>/final/lod0..2.fbx + albedo.png（没有 final 就用根目录的）
// → Assets/_AbyssAngler/Art/Models/<名>/ → AA/Toon 材质（绘本感卡通光照）→ 带 LODGroup 的预制体 Resources/Models/<名>.prefab
// 方向：P2 模型正面朝 −X → 转 90° 让正面朝 +Z（和灯阵一致）。鱼另算：鱼头朝 +Z，摆尾参数按网格包围盒填（_SwimDir / _SwimCenter / _SwimLen）。
// 预制体底面中心为原点，按 Height 表缩放到真实尺寸（米）。贴图：≤2048、Kaiser mip、各向异性 8、安卓 ASTC 5x5（11-28 起，原 4x4）。
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AbyssAngler.EditorTools
{
    public static class AAArt
    {
        static string Src => Path.GetFullPath(Path.Combine(Application.dataPath, "../ArtSource/ModelsP2"));
        const string Dst = "Assets/_AbyssAngler/Art/Models", PrefabDir = "Assets/_AbyssAngler/Resources/Models";
        static readonly float[] LodH = { 0.25f, 0.08f, 0.0005f };
        /// 真实尺寸（米，高度）。鱼按身长另算（FishLen）
        static readonly Dictionary<string, float> Height = new() { ["ab_cat"] = 0.3f, ["ab_stone_a"] = 0.07f, ["ab_stone_b"] = 0.09f };
        static bool IsFish(string n) => n.StartsWith("ab_fish_");
        /// 饵瓶 / 饵的自发光色（遮罩只在萤石 / 雷饵 / 月光饵的贴图格上是白的，其余格子是黑的，所以同一张贴图上软木塞不会亮）
        /// 程序道具里按 Unity 局部坐标建的那几件：原点有含义（灯笼 = 中心、竹筒 = 转轴、竿架 = holder.base），导入时原样保留
        static readonly HashSet<string> KeepOrigin = new() { "ab_shishi_frame", "ab_shishi_tube", "ab_rodstand", "ab_lantern", "ab_toro", "ab_baitbox", "ab_stool", "ab_book", "ab_ema", "ab_tack", "ab_globe_ball", "ab_teru" };
        static Color EmisColor(string n) => n == "ab_lantern" ? new Color(1.6f, 0.62f, 0.22f) : n == "ab_toro" ? new Color(1.2f, 0.7f, 0.3f) : n.EndsWith("glow") ? new Color(0.18f, 0.55f, 0.46f) : n.EndsWith("thunder") ? new Color(0.14f, 0.22f, 0.45f) : n.EndsWith("moon") ? new Color(0.12f, 0.12f, 0.17f) : Color.black;
        /// 玻璃（饵瓶 / 铜钱罐的第二个材质槽）：Resources/Mats/glass_prop.mat，AA/Glass
        /// 按内容哈希把贴图放进 Art/Models/_shared，同样内容只存一份；返回资产路径
        static string Shared(string srcFile, string kind, bool srgb)
        {
            var bytes = File.ReadAllBytes(srcFile);
            string h; using (var md5 = System.Security.Cryptography.MD5.Create()) h = System.BitConverter.ToString(md5.ComputeHash(bytes)).Replace("-", "").Substring(0, 12).ToLowerInvariant();
            var dir = $"{Dst}/_shared"; Directory.CreateDirectory(dir); var p = $"{dir}/{kind}_{h}.png";
            if (!File.Exists(p))
            {
                File.WriteAllBytes(p, bytes); AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceSynchronousImport);
                if (AssetImporter.GetAtPath(p) is TextureImporter ti)
                {
                    ti.sRGBTexture = srgb; ti.maxTextureSize = 2048; ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter; ti.anisoLevel = 8;
                    ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = srgb ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_8x8 });   // 11-28：4×4 → 5×5（2048 贴图 24 张合计 137 → 87 MB，头显贴图总量回到 150 MB 内；近景对比纸纹 / 笔触仍在，6×6 会发平所以不用）
                    ti.SaveAndReimport();
                }
            }
            return p;
        }

        public static Material GlassMat()
        {
            const string p = "Assets/_AbyssAngler/Resources/Mats/glass_prop.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("AA/Glass")); m.enableInstancing = true; AssetDatabase.CreateAsset(m, p); }
            return m;
        } static bool IsRay(string n) => n is "ab_fish_kiteray" or "ab_fish_nightray";
        /// 鱼的材质参数：珠光强弱、珠光两色、鳍透光；发光：贴图里发光花纹的底色 + 容差（发光色取 FishLook）
        class FishMat { public float pearl = 0.35f, fin = 0.5f; public Color a = new(0.75f, 0.95f, 0.95f), b = new(0.98f, 0.8f, 0.85f); public Color? key; public float tol = 0.2f; public float glow = 0.9f; }
        static Color H(int h) => AbyssAngler.FishLook.Hex(h);
        static readonly Dictionary<string, FishMat> FM = new()
        {
            ["bellcarp"] = new FishMat { pearl = 0.3f, a = H(0xf6e0a0), b = H(0xe8c890) }, ["copper"] = new FishMat { pearl = 0.35f, a = H(0xffe0b0), b = H(0xffc0a0) }, ["candy"] = new FishMat { pearl = 0.45f, a = H(0xd8f0ff), b = H(0xffd8f0) }, ["willow"] = new FishMat { pearl = 0.5f, a = H(0xe8fff0), b = H(0xd8f0c0) },
            ["raindrop"] = new FishMat { pearl = 0.35f, a = H(0xc8e8ff), b = H(0xd8d8ff) }, ["dawnstar"] = new FishMat { pearl = 0.5f, a = H(0xfff0e0), b = H(0xffd0e0) }, ["fantail"] = new FishMat { pearl = 0.55f, fin = 0.75f, a = H(0xf0e8ff), b = H(0xffe8f8) }, ["mistveil"] = new FishMat { pearl = 0.5f, fin = 0.8f, a = H(0xd8f0f8), b = H(0xe8e0ff) },
            ["amber"] = new FishMat { pearl = 0.15f, a = H(0xffe0a0), b = H(0xffd090) }, ["kiteray"] = new FishMat { pearl = 0.1f, fin = 0.2f }, ["glowmack"] = new FishMat { pearl = 0.6f, a = H(0xc0fff0), b = H(0xd0e8ff), key = H(0x8fdcb8), tol = 0.2f }, ["sunpuff"] = new FishMat { pearl = 0.12f },
            ["starcod"] = new FishMat { pearl = 0.3f, a = H(0xc8d8ff), b = H(0xe0e8ff), key = H(0xe8e0c8), tol = 0.18f, glow = 0.6f }, ["glasswing"] = new FishMat { pearl = 0.7f, fin = 0.9f, a = H(0xd8ffff), b = H(0xe8e0ff), key = H(0xc8e8f6), tol = 0.12f, glow = 0.35f }, ["wick"] = new FishMat { pearl = 0.15f, fin = 0.8f, key = H(0xf0a060), tol = 0.22f }, ["storm"] = new FishMat { pearl = 0.45f, a = H(0xd0e0ff), b = H(0xe0e8f8), key = H(0xd2dcd6), tol = 0.09f, glow = 0.8f },
            ["nightray"] = new FishMat { pearl = 0.1f, fin = 0.2f, key = H(0xc6c2f2), tol = 0.22f, glow = 0.5f }, ["galaxy"] = new FishMat { pearl = 0.55f, a = H(0xe0c0ff), b = H(0xffc8f0), key = H(0xb878c8), tol = 0.2f, glow = 0.7f }, ["oldbell"] = new FishMat { pearl = 0.2f, a = H(0xffe8b0), b = H(0xc8f0d8), key = H(0x8fd0c0), tol = 0.2f, glow = 0.5f }, ["coralcrown"] = new FishMat { pearl = 0.2f, fin = 0.5f, key = H(0xf6a89c), tol = 0.14f, glow = 0.3f },
            ["thundereel"] = new FishMat { pearl = 0.4f, fin = 0.7f, a = H(0xc8e8ff), b = H(0xd8d8ff), key = H(0xb8d0e0), tol = 0.18f }, ["moonwhale"] = new FishMat { pearl = 0.1f, fin = 0.1f, key = H(0xe8e4d8), tol = 0.16f, glow = 0.6f }, ["lantern"] = new FishMat { pearl = 0.08f, fin = 0.5f, key = H(0xe89a3a), tol = 0.24f, glow = 1.3f },
        };
        const float FishLen0 = 0.4f;   // 预制体统一 0.4 m 长，运行时按真实体长缩放

        [MenuItem("鱼满堂/导入全部 P2 模型")]
        public static string ImportAll()
        {
            var done = new List<string>();
            foreach (var d in Directory.GetDirectories(Src)) { var n = Path.GetFileName(d); if (SrcDir(n) != null && Import(n)) done.Add(n); }
            return "导入 " + done.Count + "：" + string.Join(", ", done);
        }

        static string SrcDir(string name)
        {
            var f = Path.Combine(Src, name, "final"); if (File.Exists(Path.Combine(f, "lod0.fbx")) && File.Exists(Path.Combine(f, "albedo.png"))) return f;
            var r = Path.Combine(Src, name); if (File.Exists(Path.Combine(r, "lod0.fbx")) && File.Exists(Path.Combine(r, "albedo.png"))) return r;
            return null;
        }

        public static bool Import(string name)
        {
            var src = SrcDir(name); if (src == null) return false;
            var dst = $"{Dst}/{name}"; Directory.CreateDirectory(dst);
            // 程序道具（有 emis.png）：二十几件共用同一张图集，按内容哈希只存一份到 _shared（否则每件一份，白占几十 MB）
            bool proc = File.Exists(Path.Combine(src, "emis.png"));
            string texPath = $"{dst}/albedo.png", emisPath = null;
            if (proc)
            {
                texPath = Shared(Path.Combine(src, "albedo.png"), "albedo", true); emisPath = Shared(Path.Combine(src, "emis.png"), "emis", false);
                foreach (var f in new[] { "albedo.png", "emis.png" }) if (File.Exists(Path.Combine(dst, f))) AssetDatabase.DeleteAsset($"{dst}/{f}");
            }
            foreach (var f in proc ? new[] { "lod0.fbx", "lod1.fbx", "lod2.fbx" } : new[] { "lod0.fbx", "lod1.fbx", "lod2.fbx", "albedo.png" })
            {
                var s = Path.Combine(src, f); var d = Path.Combine(dst, f);
                if (File.Exists(s)) { if (!File.Exists(d) || File.GetLastWriteTimeUtc(s) > File.GetLastWriteTimeUtc(d)) { File.Copy(s, d, true); AssetDatabase.ImportAsset($"{dst}/{f}", ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate); } }
                else if (File.Exists(d)) AssetDatabase.DeleteAsset(d);
            }
            AssetDatabase.Refresh();
            if (AssetImporter.GetAtPath($"{dst}/albedo.png") is TextureImporter ti)
            {
                ti.sRGBTexture = true; ti.maxTextureSize = 2048; ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter; ti.anisoLevel = 8;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_5x5 });   // 11-28：同上
                ti.SaveAndReimport();
            }
            foreach (var f in new[] { "lod0.fbx", "lod1.fbx", "lod2.fbx" })
                if (AssetImporter.GetAtPath($"{dst}/{f}") is ModelImporter mi) { mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = false; mi.isReadable = true; mi.SaveAndReimport(); }

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            bool fish = IsFish(name);
            var matPath = $"{dst}/M_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("AA/Toon")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.shader = Shader.Find(fish ? "AA/Fish" : "AA/Toon"); mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", Color.white);
            mat.enableInstancing = true;
            // 程序道具（Tools/props_proc.py）：emis.png = 自发光遮罩（萤石 / 雷饵 / 月光饵所在的贴图格），颜色按名字给
            var emisTex = emisPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(emisPath) : null;
            if (emisTex) { mat.SetTexture("_EmissionMap", emisTex); mat.SetColor("_Emission", EmisColor(name)); bool lamp = name is "ab_lantern" or "ab_toro"; mat.SetFloat("_LampEmis", lamp ? 1 : 0); mat.SetFloat("_EmisRim", name == "ab_lantern" ? 0.85f : 0); }   // 灯笼 / 石灯笼：天黑才亮（跟全局 _AALamp）
            else if (!fish && mat.HasProperty("_Emission")) { mat.SetColor("_Emission", Color.black); mat.SetTexture("_EmissionMap", null); }
            // 第二个材质槽：线轴 = 线（单独一个材质，游戏里按档位染色）；其余 = 玻璃
            Material slot1 = GlassMat();
            if (name == "ab_spool")
            {
                var tp = $"{dst}/M_{name}_thread.mat"; slot1 = AssetDatabase.LoadAssetAtPath<Material>(tp);
                if (!slot1) { slot1 = new Material(mat); AssetDatabase.CreateAsset(slot1, tp); } else slot1.CopyPropertiesFromMaterial(mat); EditorUtility.SetDirty(slot1);   // 不标脏，改动只在内存里，磁盘上的 .mat 还引用旧贴图
            }
            if (name == "ab_board")
            {   // 告示板：槽 1 = 软木正面（细颗粒软木平铺图，Tools/ui/cork_tile.py）
                var cp = $"{dst}/M_{name}_cork.mat"; slot1 = AssetDatabase.LoadAssetAtPath<Material>(cp);
                if (!slot1) { slot1 = new Material(Shader.Find("AA/Toon")); AssetDatabase.CreateAsset(slot1, cp); }
                slot1.shader = Shader.Find("AA/Toon"); slot1.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_AbyssAngler/Art/Generated/cork_board.png")); slot1.SetColor("_BaseColor", Color.white); slot1.enableInstancing = true; EditorUtility.SetDirty(slot1);
            }
            var glassMat = slot1;

            var root = new GameObject(name); var lods = new List<LOD>(); Bounds b = default; bool hasB = false; Bounds meshB = default;
            var rot = fish ? Quaternion.identity : Quaternion.Euler(0, 90, 0);   // 鱼：头朝 +Z（p2_fish_sym / 蝠鲼投影脚本里已转正放平）
            for (int i = 0; i < 3; i++)
            {
                var m = AssetDatabase.LoadAssetAtPath<GameObject>($"{dst}/lod{i}.fbx"); if (!m) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(m); PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                inst.name = "LOD" + i; inst.transform.SetParent(root.transform, false);
                inst.transform.localRotation = rot * inst.transform.localRotation; inst.transform.localPosition = rot * inst.transform.localPosition;
                var rs = inst.GetComponentsInChildren<Renderer>();
                foreach (var r in rs) { var smc = (r.GetComponent<MeshFilter>()?.sharedMesh?.subMeshCount) ?? 1; if (smc > 1) r.sharedMaterials = new[] { mat, glassMat }; else r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (i == 0) { if (!hasB) { b = r.bounds; hasB = true; } else b.Encapsulate(r.bounds); } }
                if (i == 0) { var mf = inst.GetComponentInChildren<MeshFilter>(); if (mf) meshB = mf.sharedMesh.bounds; }
                lods.Add(new LOD(LodH[i], rs));
            }
            if (!hasB) { Object.DestroyImmediate(root); return false; }
            // 石头：最薄的方向一定朝上（趴在地上）。P2 的轴向不一定对（ab_stone_a 导入后立成了薄饼）
            if (name.StartsWith("ab_stone"))
            {
                var e = b.size; Quaternion fix = Quaternion.identity;
                if (e.x < e.y && e.x <= e.z) fix = Quaternion.Euler(0, 0, 90); else if (e.z < e.y && e.z < e.x) fix = Quaternion.Euler(90, 0, 0);
                if (fix != Quaternion.identity)
                {
                    foreach (Transform c in root.transform) { c.localRotation = fix * c.localRotation; c.localPosition = fix * c.localPosition; }
                    hasB = false; foreach (var r in root.transform.Find("LOD0").GetComponentsInChildren<Renderer>()) { if (!hasB) { b = r.bounds; hasB = true; } else b.Encapsulate(r.bounds); }
                }
                if (name == "ab_stone_a") mat.SetColor("_BaseColor", new Color(0.78f, 0.8f, 0.74f));   // 太白像糯米团：压一层灰绿
            }
            // 程序建模的道具（有 emis.png）本来就是按米建的真实尺寸，不再按默认高度缩放（铜钱只有 2 mm 厚，按 0.3 m 高度一缩就成了 4.7 m 宽）
            float s0 = emisTex ? 1f : fish ? FishLen0 / Mathf.Max(b.size.z, 1e-4f) : (Height.TryGetValue(name, out var hh) ? hh : 0.3f) / Mathf.Max(b.size.y, 1e-4f);
            var pivot = fish ? b.center : KeepOrigin.Contains(name) ? Vector3.zero : emisTex ? new Vector3(0, b.min.y, 0) : new Vector3(b.center.x, b.min.y, b.center.z);   // 程序道具保留建模原点（告示板的原点 = 板中心正下方的地面）
            foreach (Transform c in root.transform) { c.localScale *= s0; c.localPosition = (c.localPosition - pivot) * s0; }
            var lg = root.AddComponent<LODGroup>(); lg.SetLODs(lods.ToArray()); lg.RecalculateBounds();
            if (fish)
            {
                // 网格空间：身长沿 z、头在 +z；蝠鲼放平后翼展沿 x（_SwimAxis 2 = 翼尖上下扇）
                var id = name.Substring(8); var fm = FM.TryGetValue(id, out var f0) ? f0 : new FishMat();
                mat.SetFloat("_SwimAxis", IsRay(name) ? 2 : 1); mat.SetFloat("_SwimLen", meshB.size.z); mat.SetFloat("_SwimCenter", meshB.center.z); mat.SetFloat("_SwimDir", 1); mat.SetFloat("_SwimSpan", meshB.size.x);
                mat.SetFloat("_SwimAmp", id is "amber" or "thundereel" ? 0.14f : id is "moonwhale" ? 0.05f : id is "sunpuff" or "lantern" ? 0.08f : 0.11f); mat.SetFloat("_SwimFreq", 5);   // 活鱼的尾摆要看得出来（11-24 用户：要动起来）
                mat.SetFloat("_Pearl", fm.pearl); mat.SetFloat("_Fin", fm.fin); mat.SetColor("_PearlA", fm.a); mat.SetColor("_PearlB", fm.b); mat.SetFloat("_Wet", 0); mat.SetFloat("_ShadowSoft", 0.13f);
                var gc = AbyssAngler.FishLook.Glow(id); mat.SetColor("_GlowCol", fm.key.HasValue && gc.HasValue ? gc.Value * fm.glow : Color.black); mat.SetColor("_GlowKey", (fm.key ?? Color.white).linear); mat.SetFloat("_GlowTol", fm.tol);
            }
            EditorUtility.SetDirty(mat);
            Directory.CreateDirectory(PrefabDir);
            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{name}.prefab"); Object.DestroyImmediate(root);
            return true;
        }
    }
}
