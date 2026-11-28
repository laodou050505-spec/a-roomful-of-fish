// 样板间（look-dev）：只做池子 + 一种鱼 + 屋台 + 猫掌柜，调到和概念图并排比较不输，用户点头后再批量做。
// 菜单「鱼满堂/搭建样板间」或 cs.py 'AALookDev.Build()'。位置全部来自 Resources/layout.json（原型导出，见 AALayout），z 取反。
// 11-24 用户：模型不能互相穿插 → 屋台零件首尾相接、石头按真实网格贴着池边一块挨一块摆；搭完跑 AAClipAudit.Run() 必须 0 处。
// P2 模型做好后放在 Resources/Models/<名>.prefab（AAArt.ImportAll 生成），这里自动替换占位体。
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AbyssAngler.EditorTools
{
    public static class AALookDev
    {
        const string Root = "Assets/_AbyssAngler";
        const string Gen = Root + "/Art/Generated";
        public const float HeadY = 1.6f, RoomH = 2.6f;
        static Vector3 PondC => AALayout.PondC;
        static float PondR => AALayout.PondR;

        [MenuItem("鱼满堂/搭建样板间")]
        public static string Build()
        {
            Directory.CreateDirectory(Gen); AALayout.Reload();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // 全局
            var g = new GameObject("Globals"); var glob = g.AddComponent<AAGlobals>(); glob.pondCenter = PondC; glob.pondRadius = PondR; glob.envelop = 0.12f; SetupGlobals(glob);
            var rip = g.AddComponent<PondRipples>();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.82f, 0.9f); RenderSettings.ambientEquatorColor = new Color(0.72f, 0.68f, 0.62f); RenderSettings.ambientGroundColor = new Color(0.45f, 0.38f, 0.3f);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.05f; sun.color = new Color(1f, 0.95f, 0.88f); sun.transform.rotation = Quaternion.Euler(48, -35, 0); sun.shadows = LightShadows.None;
            // 相机（玩家的眼睛）
            var camGO = new GameObject("PlayerCam"); camGO.tag = "MainCamera"; var cam = camGO.AddComponent<Camera>();
            cam.fieldOfView = 75; cam.nearClipPlane = 0.02f; cam.farClipPlane = 100; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            camGO.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            camGO.transform.SetPositionAndRotation(new Vector3(0, HeadY, -0.05f), Quaternion.Euler(28, 0, 0));
            // 天空球
            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere); sky.name = "Sky"; Object.DestroyImmediate(sky.GetComponent<Collider>());
            sky.transform.localScale = Vector3.one * 80; sky.GetComponent<MeshRenderer>().sharedMaterial = Mat("sky", "AA/Sky", m => m.SetFloat("_Clock", 0.45f));
            BuildRoom();
            BuildPond(rip);
            BuildStall();
            BuildGold();
            PlaceFish();
            var path = Root + "/Scenes/LookDev.unity";
            EditorSceneManager.SaveScene(scene, path);
            return "样板间已搭好：" + path;
        }

        /// <summary>天空全景图的烘焙材质 + 噪声查找图（11-28 性能），挂到 AAGlobals 上（场景引用 → 一定进包，不靠 Shader.Find / Resources）</summary>
        public static void SetupGlobals(AAGlobals glob)
        {
            if (!File.Exists(AANoiseTex.Path)) AANoiseTex.Build();
            glob.noiseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AANoiseTex.Path);
            if (!File.Exists(AANoiseTex.PuffPath)) AANoiseTex.BuildPuff();
            glob.puffTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AANoiseTex.PuffPath);
            glob.skyBakeMat = Mat("sky_bake", "Hidden/AA/SkyBake");
            EditorUtility.SetDirty(glob);
        }

        // ───────── 材质 ─────────
        static Material Mat(string name, string shader, System.Action<Material> set = null)
        {
            var p = $"{Gen}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, p); }
            m.shader = Shader.Find(shader); set?.Invoke(m); EditorUtility.SetDirty(m); return m;
        }
        static Texture2D Tex(string name, System.Func<Texture2D> make)
        {
            var p = $"{Gen}/{name}.png";
            if (true) { var t = make(); File.WriteAllBytes(p, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(p); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        static Mesh SaveMesh(Mesh m, string name) { var p = $"{Gen}/{name}.asset"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p); return m; }
        static GameObject Obj(string name, Mesh mesh, Material mat, Transform parent = null)
        {
            var o = new GameObject(name); o.AddComponent<MeshFilter>().sharedMesh = mesh; o.AddComponent<MeshRenderer>().sharedMaterial = mat; if (parent) o.transform.SetParent(parent, false); return o;
        }
        static Material Toon(string name, Color c, System.Action<Material> extra = null) => Mat(name, "AA/Toon", m => { m.SetColor("_BaseColor", c); extra?.Invoke(m); });

        // ───────── 房间替身（透视画面）─────────
        static void BuildRoom()
        {
            var room = new GameObject("RoomStandIn").transform;
            float minX = -2.4f, maxX = 2.4f, minZ = -1.8f, maxZ = 2.8f, W = maxX - minX, D = maxZ - minZ;
            // 每次都把颜色设回标准值（11-24：拍夜景时乘暗过几次没恢复，累积变暗了）
            var floorM = Mat("room_floor", "AA/RoomStandIn", m => { m.SetTexture("_BaseMap", Tex("oak_floor", MeshKit.OakFloor)); m.SetFloat("_Ceiling", -1); m.SetColor("_BaseColor", Color.white); });
            var wallM = Mat("room_wall", "AA/RoomStandIn", m => { m.SetTexture("_BaseMap", Tex("plaster", MeshKit.Plaster)); m.SetFloat("_Ceiling", 0); m.SetFloat("_RoomH", RoomH); m.SetColor("_BaseColor", Color.white); });
            var ceilM = Mat("room_ceil", "AA/RoomStandIn", m => { m.SetTexture("_BaseMap", Tex("plaster", MeshKit.Plaster)); m.SetFloat("_Ceiling", 1); m.SetColor("_BaseColor", new Color(0.97f, 0.96f, 0.94f)); });
            var f = Obj("Floor", SaveMesh(MeshKit.FlatPlane(W, D, 0.9f, true), "floor"), floorM, room); f.transform.position = new Vector3(0, 0, (minZ + maxZ) / 2);
            var c = Obj("Ceiling", SaveMesh(MeshKit.FlatPlane(W, D, 0.5f, false, 0.15f), "ceiling"), ceilM, room); c.transform.position = new Vector3(0, RoomH, (minZ + maxZ) / 2);
            var wm = SaveMesh(MeshKit.WallPlane(W, RoomH, 0.5f), "wall_w"); var dm = SaveMesh(MeshKit.WallPlane(D, RoomH, 0.5f), "wall_d");
            Obj("WallFront", wm, wallM, room).transform.SetPositionAndRotation(new Vector3(0, 0, maxZ), Quaternion.Euler(0, 180, 0));
            Obj("WallBack", wm, wallM, room).transform.SetPositionAndRotation(new Vector3(0, 0, minZ), Quaternion.identity);
            Obj("WallLeft", dm, wallM, room).transform.SetPositionAndRotation(new Vector3(minX, 0, (minZ + maxZ) / 2), Quaternion.Euler(0, 90, 0));
            Obj("WallRight", dm, wallM, room).transform.SetPositionAndRotation(new Vector3(maxX, 0, (minZ + maxZ) / 2), Quaternion.Euler(0, -90, 0));
            // 窗（前墙右侧，亮）、沙发（右前）、踢脚线
            var winM = Mat("room_window", "AA/RoomStandIn", m => { m.SetColor("_BaseColor", new Color(0.86f, 0.92f, 0.97f)); m.SetFloat("_Ceiling", 0); m.SetFloat("_RoomH", RoomH); });
            Obj("Window", SaveMesh(MeshKit.ShadedBox(new Vector3(1.5f, 1.3f, 0.02f)), "window"), winM, room).transform.position = new Vector3(1.0f, 1.45f, maxZ - 0.012f);
            var sofaM = Mat("room_sofa", "AA/RoomStandIn", m => { m.SetColor("_BaseColor", new Color(0.55f, 0.56f, 0.58f)); m.SetFloat("_Ceiling", -1); });
            var sofa = new GameObject("Sofa").transform; sofa.SetParent(room); sofa.position = new Vector3(1.95f, 0, 2.0f); sofa.rotation = Quaternion.Euler(0, -90, 0);
            Obj("Seat", SaveMesh(MeshKit.ShadedBox(new Vector3(1.9f, 0.42f, 0.85f)), "sofa_seat"), sofaM, sofa).transform.localPosition = new Vector3(0, 0.21f, 0);
            Obj("Back", SaveMesh(MeshKit.ShadedBox(new Vector3(1.9f, 0.45f, 0.2f)), "sofa_back"), sofaM, sofa).transform.localPosition = new Vector3(0, 0.64f, 0.32f);
            var skM = Mat("room_skirt", "AA/RoomStandIn", m => { m.SetColor("_BaseColor", new Color(0.96f, 0.95f, 0.92f)); m.SetFloat("_Ceiling", -1); });
            var sk = SaveMesh(MeshKit.ShadedBox(new Vector3(W, 0.08f, 0.015f)), "skirt");
            Obj("SkirtFront", sk, skM, room).transform.position = new Vector3(0, 0.04f, maxZ - 0.008f);
        }

        // ───────── 和风小池 ─────────
        static void BuildPond(PondRipples rip)
        {
            var pond = new GameObject("Pond").transform; pond.position = new Vector3(PondC.x, 0, PondC.z);
            Obj("Mask", SaveMesh(MeshKit.Disc(PondR), "pond_mask"), Mat("pond_mask", "AA/PondMask"), pond).transform.localPosition = new Vector3(0, PondC.y + 0.001f, 0);
            var water = Obj("Water", SaveMesh(MeshKit.Disc(PondR * 1.02f), "pond_water"), Mat("pond_water", "AA/PondWater"), pond); water.transform.localPosition = new Vector3(0, PondC.y, 0);
            var wall = Obj("Wall", SaveMesh(MeshKit.Wall(PondR, 1.4f), "pond_wall"), Mat("pond_wall_u", "AA/Underwater", m => { m.SetFloat("_Cull", 0); m.SetColor("_Top", new Color(0.16f, 0.42f, 0.42f)); m.SetColor("_Deep", new Color(0.02f, 0.06f, 0.12f)); m.SetFloat("_Depth", 1.2f); }), pond);
            wall.transform.localPosition = new Vector3(0, PondC.y, 0);
            // 深海：大圆柱 + 底
            var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder); cyl.name = "Deep"; Object.DestroyImmediate(cyl.GetComponent<Collider>()); cyl.transform.SetParent(pond, false);
            cyl.transform.localScale = new Vector3(18, 4.6f, 18); cyl.transform.localPosition = new Vector3(0, PondC.y - 4.6f, 0);
            cyl.GetComponent<MeshRenderer>().sharedMaterial = Mat("pond_deep", "AA/Underwater");
            // 石头圈（P2 石头做好后由 PlaceStones 替换）
            var stones = new GameObject("Stones").transform; stones.SetParent(pond, false);
            PlaceStones(stones);
            // 浮漂（红白）+ 竹竿架 + 线
            var fl = new GameObject("Float").transform; fl.SetParent(pond, false); fl.localPosition = new Vector3(-0.04f, PondC.y, -0.32f);   // 靠玩家这边（竿梢正下方附近）
            var fpf = Resources.Load<GameObject>("Models/ab_float");
            if (fpf)
            {   // 程序建模的玉浮漂（漂身下白上红 + 天线 + 系线铁丝环）：原点在铁丝环底，漂身中心比原点高 22 mm → 下移，让漂身中心落在水面
                var fo = (GameObject)PrefabUtility.InstantiatePrefab(fpf); fo.transform.SetParent(fl, false); fo.transform.localPosition = new Vector3(0, -0.02215f, 0);
            }
            else {
            var red = Toon("float_red", new Color(0.82f, 0.22f, 0.14f)); var white = Toon("float_white", new Color(0.96f, 0.94f, 0.88f));
            var top = GameObject.CreatePrimitive(PrimitiveType.Sphere); top.transform.SetParent(fl, false); top.transform.localScale = Vector3.one * 0.03f; top.GetComponent<MeshRenderer>().sharedMaterial = red; Object.DestroyImmediate(top.GetComponent<Collider>());
            var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder); band.transform.SetParent(fl, false); band.transform.localScale = new Vector3(0.031f, 0.003f, 0.031f); band.transform.localPosition = new Vector3(0, -0.002f, 0); band.GetComponent<MeshRenderer>().sharedMaterial = white; Object.DestroyImmediate(band.GetComponent<Collider>());
            var stick = GameObject.CreatePrimitive(PrimitiveType.Cylinder); stick.transform.SetParent(fl, false); stick.transform.localScale = new Vector3(0.004f, 0.025f, 0.004f); stick.transform.localPosition = new Vector3(0, 0.035f, 0); stick.GetComponent<MeshRenderer>().sharedMaterial = red; Object.DestroyImmediate(stick.GetComponent<Collider>()); }
            rip.floatMark = fl;
            BuildRod(fl.position + new Vector3(0, 0.06f, 0));
            BuildToro(AALayout.V(AALayout.D.toro));
        }

        /// 石头圈：按每块石头的真实网格摆 —— 离池心最近的点刚好贴池边（+4 mm），沿圆周一块挨一块（缝 1 cm），不互相穿插、不扎进水里
        public static void PlaceStones(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--) Object.DestroyImmediate(parent.GetChild(i).gameObject);
            // 石头 A（P2 做成了一块薄透镜，苔长在边上）弃用：一圈全用石头 B，靠随机朝向 + 压扁 + 大小做变化
            var pf = Resources.Load<GameObject>("Models/ab_stone_b");
            var ph = Toon("stone_placeholder", new Color(0.62f, 0.64f, 0.58f));
            var c = new Vector2(PondC.x, PondC.z);
            var made = new List<(GameObject go, float half)>();
            float total = 0;
            for (int i = 0; i < 40 && total < Mathf.PI * 2; i++)
            {
                float s = 0.2f + 0.05f * Mathf.Abs(Mathf.Sin(i * 3.7f)) + (i % 4 == 0 ? 0.05f : 0);
                GameObject st;
                if (pf) { st = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent); FitSize(st, s); st.transform.localScale = Vector3.Scale(st.transform.localScale, new Vector3(1.15f + 0.15f * Mathf.Sin(i * 1.3f), 0.7f + 0.12f * Mathf.Sin(i * 2.9f), 1)); }
                else { st = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(st.GetComponent<Collider>()); st.transform.SetParent(parent, false); st.transform.localScale = new Vector3(s * 1.25f, s * 0.6f, s); st.GetComponent<MeshRenderer>().sharedMaterial = ph; }
                st.transform.rotation = Quaternion.Euler(0, i * 67, 0);
                // 先放在角度 0 处量它占的角宽
                PlaceAtAngle(st, 0, c); var (l, r) = AngularExtent(st, c);
                float half = Mathf.Max(-l, r);
                if (total + half * 2 + 0.01f > Mathf.PI * 2 + 0.02f && made.Count > 6) { Object.DestroyImmediate(st); break; }
                made.Add((st, half)); total += half * 2 + 0.012f;
            }
            // 剩下的角度均分到缝里
            float spare = Mathf.PI * 2 - made.Sum(m => m.half * 2), gapA = spare / made.Count, a = 0;
            foreach (var (go, half) in made) { a += half; PlaceAtAngle(go, a, c); a += half + gapA; }
            // 复查：相邻两块真的不穿（凸包），穿了就往外挪一点
            for (int k = 0; k < made.Count; k++)
            {
                var A = made[k].go; var B = made[(k + 1) % made.Count].go;
                for (int it = 0; it < 6 && Penetrates(A, B); it++) { var d = new Vector3(B.transform.position.x - c.x, 0, B.transform.position.z - c.y).normalized; B.transform.position += d * 0.01f; }
            }
        }

        /// 把石头放在角度 ang：先粗放，再让离池心最近的顶点刚好在池边外 4 mm，最后落地
        static void PlaceAtAngle(GameObject st, float ang, Vector2 c)
        {
            float edge = MeshKit.EdgeR(PondR, ang);
            st.transform.position = new Vector3(c.x + Mathf.Cos(ang) * (edge + 0.15f), 0, c.y + Mathf.Sin(ang) * (edge + 0.15f));
            float minR = float.MaxValue;
            foreach (var v in WorldVerts(st)) { var d = new Vector2(v.x - c.x, v.z - c.y); float e = MeshKit.EdgeR(PondR, Mathf.Atan2(d.y, d.x)); minR = Mathf.Min(minR, d.magnitude - e); }
            var dir = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            st.transform.position -= dir * (minR - 0.004f);
            DropToFloor(st);
        }
        static (float l, float r) AngularExtent(GameObject st, Vector2 c)
        {
            var p = st.transform.position; float a0 = Mathf.Atan2(p.z - c.y, p.x - c.x), l = 0, r = 0;
            foreach (var v in WorldVerts(st)) { float a = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, Mathf.Atan2(v.z - c.y, v.x - c.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad; l = Mathf.Min(l, a); r = Mathf.Max(r, a); }
            return (l, r);
        }
        static IEnumerable<Vector3> WorldVerts(GameObject o)
        {
            foreach (var mf in o.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.transform.parent && mf.transform.parent.name.StartsWith("LOD") && mf.transform.parent.name != "LOD0") continue;
                if (mf.name.StartsWith("LOD") && mf.name != "LOD0") continue;
                var m = mf.sharedMesh; if (!m || !m.isReadable) continue; var M = mf.transform.localToWorldMatrix; var vs = m.vertices;
                for (int i = 0; i < vs.Length; i += 3) yield return M.MultiplyPoint3x4(vs[i]);
            }
        }
        static bool Penetrates(GameObject a, GameObject b)
        {
            var ma = a.GetComponentInChildren<MeshFilter>(); var mb = b.GetComponentInChildren<MeshFilter>(); if (!ma || !mb) return false;
            var ca = ma.gameObject.AddComponent<MeshCollider>(); ca.sharedMesh = ma.sharedMesh; ca.convex = true;
            var cb = mb.gameObject.AddComponent<MeshCollider>(); cb.sharedMesh = mb.sharedMesh; cb.convex = true;
            Physics.SyncTransforms();
            bool hit = Physics.ComputePenetration(ca, ca.transform.position, ca.transform.rotation, cb, cb.transform.position, cb.transform.rotation, out _, out float d) && d > 0.002f;
            Object.DestroyImmediate(ca); Object.DestroyImmediate(cb); return hit;
        }

        /// 把物体按最大边缩放到 size
        public static void FitSize(GameObject o, float size)
        {
            var b = Bounds(o); float m = Mathf.Max(b.size.x, b.size.y, b.size.z); if (m > 1e-5f) o.transform.localScale *= size / m;
        }
        public static void DropToFloor(GameObject o, float y = 0) { var b = Bounds(o); o.transform.position += new Vector3(0, y - b.min.y, 0); }
        public static Bounds Bounds(GameObject o)
        {
            var rs = o.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return new Bounds(o.transform.position, Vector3.zero);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        static void BuildRod(Vector3 floatTop)
        {
            var rod = new GameObject("RodStand").transform;
            var bam = Toon("bamboo", new Color(0.78f, 0.68f, 0.4f)); var knot = Toon("bamboo_knot", new Color(0.55f, 0.45f, 0.25f));
            var basePos = AALayout.V(AALayout.D.holder.@base);
            var tip = AALayout.V(AALayout.D.holder.tip);
            var rpf = Resources.Load<GameObject>("Models/ab_rodstand");
            if (rpf)
            {   // 程序竿架：长卧石 + 前叉竹桩（竿子搁在叉口麻绳上）+ 后托竹桩 + 带竹节的竹竿（竿梢 = layout 的 tip）
                var ro = (GameObject)PrefabUtility.InstantiatePrefab(rpf); ro.transform.SetParent(rod, false); ro.transform.position = basePos;
            }
            else
            {
                var stone = GameObject.CreatePrimitive(PrimitiveType.Sphere); stone.transform.SetParent(rod); stone.transform.position = basePos + new Vector3(0, 0.036f, 0); stone.transform.localScale = new Vector3(0.16f, 0.07f, 0.13f);   // 底面刚好在地面上
                stone.GetComponent<MeshRenderer>().sharedMaterial = Toon("stone_placeholder", new Color(0.62f, 0.64f, 0.58f)); Object.DestroyImmediate(stone.GetComponent<Collider>());
                var toTip = new Vector3(tip.x - basePos.x, 0, tip.z - basePos.z).normalized;
                var forkTop = basePos + new Vector3(0, 0.07f, 0) + toTip * 0.03f + new Vector3(0, 0.4f, 0);
                Cyl(rod, basePos + new Vector3(0, 0.06f, 0), forkTop, 0.012f, bam);
                var butt = forkTop - toTip * 0.16f - new Vector3(0, 0.1f, 0);
                Cyl(rod, butt, tip, 0.009f, bam);
                for (int k = 1; k < 5; k++) Cyl(rod, Vector3.Lerp(butt, tip, k / 5f) - (tip - butt).normalized * 0.004f, Vector3.Lerp(butt, tip, k / 5f) + (tip - butt).normalized * 0.004f, 0.011f, knot);
            }
            // 鱼线：竿梢垂到浮漂
            var line = Toon("line", new Color(0.95f, 0.93f, 0.88f), m => m.SetFloat("_Rim", 0));
            int n = 10; var prev = tip;
            for (int i = 1; i <= n; i++) { float k = i / (float)n; var p = Vector3.Lerp(tip, floatTop, k); p.y -= 0.05f * 4 * k * (1 - k); Cyl(rod, prev, p, 0.0016f, line).name = "Line" + i; prev = p; }
        }

        static GameObject Cyl(Transform parent, Vector3 a, Vector3 b, float r, Material m)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.DestroyImmediate(c.GetComponent<Collider>()); c.transform.SetParent(parent, true);
            c.transform.position = (a + b) / 2; c.transform.up = (b - a).normalized; c.transform.localScale = new Vector3(r * 2, (b - a).magnitude / 2, r * 2);
            c.GetComponent<MeshRenderer>().sharedMaterial = m; return c;
        }

        /// 石灯笼：台座 / 柱 / 中台 / 火袋（四根小石柱围着，里面一块完全内嵌的发光纸）/ 笠 / 宝珠 —— 零件上下首尾相接，不互相插入
        static void BuildToro(Vector3 pos)
        {
            var t = new GameObject("StoneLantern").transform; t.position = pos;
            var tpf = Resources.Load<GameObject>("Models/ab_toro");
            if (tpf) { var to = (GameObject)PrefabUtility.InstantiatePrefab(tpf); to.transform.SetParent(t, false); to.transform.localPosition = Vector3.zero; return; }   // 程序春日式石灯笼（六角：基础 / 竿 / 中台 / 火袋六柱 + 内嵌发光纸 / 檐角上翘的笠 / 宝珠）
            var st = Toon("toro_stone", new Color(0.66f, 0.66f, 0.62f), m => m.SetColor("_ShadowTint", new Color(0.6f, 0.56f, 0.66f)));
            var fire = Toon("toro_fire", new Color(1, 0.8f, 0.5f), m => m.SetColor("_Emission", new Color(1.2f, 0.7f, 0.3f)));
            void Part(PrimitiveType ty, float y0, float y1, Vector3 xz, Material m, Vector3 off = default)
            {
                var o = GameObject.CreatePrimitive(ty); Object.DestroyImmediate(o.GetComponent<Collider>()); o.transform.SetParent(t, false);
                float hgt = y1 - y0; o.transform.localPosition = off + new Vector3(0, (y0 + y1) / 2, 0);
                o.transform.localScale = new Vector3(xz.x, ty == PrimitiveType.Cylinder ? hgt / 2 : hgt, xz.z); o.GetComponent<MeshRenderer>().sharedMaterial = m;
            }
            Part(PrimitiveType.Cylinder, 0, 0.06f, new Vector3(0.2f, 0, 0.2f), st);            // 台座
            Part(PrimitiveType.Cylinder, 0.06f, 0.36f, new Vector3(0.08f, 0, 0.08f), st);      // 柱
            Part(PrimitiveType.Cylinder, 0.36f, 0.41f, new Vector3(0.19f, 0, 0.19f), st);      // 中台
            foreach (var sx in new[] { -1, 1 }) foreach (var sz in new[] { -1, 1 })
                    Part(PrimitiveType.Cube, 0.41f, 0.52f, new Vector3(0.028f, 0, 0.028f), st, new Vector3(sx * 0.052f, 0, sz * 0.052f));   // 火袋四角小石柱
            Part(PrimitiveType.Cube, 0.415f, 0.515f, new Vector3(0.07f, 0, 0.07f), fire);      // 发光纸：在四根柱子围出的空间里，不碰柱子
            Part(PrimitiveType.Cube, 0.52f, 0.57f, new Vector3(0.26f, 0, 0.26f), st);          // 笠
            Part(PrimitiveType.Sphere, 0.57f, 0.63f, new Vector3(0.05f, 0, 0.05f), st);         // 宝珠（球：缩放到 0.06 高，正好坐在笠上）
        }

        // ───────── 屋台（程序建模：P2 建筑不可靠）+ 猫掌柜 + 纸灯笼 ─────────
        // 尺寸按游戏布局：柜台 x −0.84~−0.42、z −0.36~0.72、高 0.88；屋檐前沿 2.02 m，暖帘下摆约 1.8 m（高过眼睛）
        static float lanternY, lanternX; static float[] lanternZ;
        static void BuildStall()
        {
            var stall = new GameObject("Stall").transform;
            var plankTex = Tex("painted_plank", MeshKit.PaintedPlank);
            var honey = Toon("wood_honey", Color.white, m => { m.SetTexture("_BaseMap", plankTex); m.SetColor("_ShadowTint", new Color(0.66f, 0.52f, 0.56f)); });
            var dark = Toon("wood_dark", new Color(0.62f, 0.5f, 0.42f), m => { m.SetTexture("_BaseMap", plankTex); m.SetColor("_ShadowTint", new Color(0.6f, 0.48f, 0.54f)); });
            void Plank(string n, Vector3 c, Vector3 size, Material m, float rotZ = 0)
            {
                var o = Obj(n, SaveMesh(MeshKit.PlankBox(size), "plank_" + n), m, stall); o.transform.position = c; o.transform.rotation = Quaternion.Euler(0, 0, rotZ);
            }
            var (x0, x1, zA, zB, h) = AALayout.Counter;          // 柜台：x0 后沿、x1 正面；zA..zB
            float zc = (zA + zB) / 2, L = zB - zA;
            const float topT = 0.04f, post = 0.048f, bpost = 0.055f, roofT = 0.028f;
            // 屋顶下沿：后高前低的一条直线（后 x0−0.11 处 2.30，前 x1+0.13 处 2.04）
            float rb = x0 - 0.11f, rf = x1 + 0.13f, yb = 2.3f, yf = 2.04f;
            float RoofUnder(float x) => Mathf.Lerp(yb, yf, (x - rb) / (rf - rb)) - roofT / 2 / Mathf.Cos(Mathf.Atan2(yb - yf, rf - rb));
            // 柜台面：5 块板（正面挑出 2 cm）；正面竖板顶到台面下沿；两侧板夹在正面板后面
            int nt = 5; float tw = (x1 + 0.02f - x0) / nt;
            for (int i = 0; i < nt; i++) Plank("Top" + i, new Vector3(x0 + (i + 0.5f) * tw, h - topT / 2, zc), new Vector3(tw - 0.004f, topT, L), honey);
            float fh = h - topT; int nf = 7;
            for (int i = 0; i < nf; i++) { float z = zA + (i + 0.5f) * L / nf; Plank("Front" + i, new Vector3(x1 - 0.015f, fh / 2, z), new Vector3(0.03f, fh, L / nf - 0.004f), honey); }
            foreach (var z in new[] { zA + 0.015f, zB - 0.015f }) Plank("Side" + z, new Vector3((x0 + x1 - 0.03f) / 2, fh / 2, z), new Vector3(x1 - 0.03f - x0 - 0.002f, fh, 0.03f), honey);
            // 前柱：立在台面上，顶到前檐梁下；后柱：落地，顶到屋脊梁下（在柜台后沿外侧，不插进台面）
            float eaveX = x1 - post / 2, eaveH = 0.05f, ridgeX = x0 - bpost / 2, ridgeH = 0.07f;
            float eaveBot = RoofUnder(eaveX + 0.03f) - eaveH, ridgeBot = RoofUnder(ridgeX + 0.035f) - ridgeH;
            foreach (var z in new[] { zA + post / 2 + 0.03f, zB - post / 2 - 0.03f })
            {
                Plank("PostF" + z, new Vector3(eaveX, (h + eaveBot) / 2, z), new Vector3(post, eaveBot - h - 0.001f, post), dark);
                Plank("PostB" + z, new Vector3(ridgeX, ridgeBot / 2, z), new Vector3(bpost, ridgeBot - 0.001f, bpost), dark);
            }
            Plank("Eave", new Vector3(eaveX, eaveBot + eaveH / 2, zc), new Vector3(post, eaveH - 0.001f, L + 0.12f), dark);
            Plank("Ridge", new Vector3(ridgeX, ridgeBot + ridgeH / 2, zc), new Vector3(bpost, ridgeH - 0.001f, L + 0.12f), dark);
            // 屋顶：斜铺木板（板与板之间留 4 mm）
            float ang = Mathf.Atan2(yb - yf, rf - rb) * Mathf.Rad2Deg, rl = Mathf.Sqrt((rf - rb) * (rf - rb) + (yb - yf) * (yb - yf)); int nr = 9; float rw = (L + 0.24f) / nr;
            for (int i = 0; i < nr; i++) Plank("Roof" + i, new Vector3((rb + rf) / 2, (yb + yf) / 2, zA - 0.12f + (i + 0.5f) * rw), new Vector3(rl, roofT, rw - 0.004f), dark, -ang);
            // 货架：两根后柱之间，背板贴着台面后沿立起来，两层板
            float sz0 = zA + post / 2 + 0.03f + bpost / 2 + 0.002f, sz1 = zB - post / 2 - 0.03f - bpost / 2 - 0.002f;
            Plank("ShelfBack", new Vector3(x0 + 0.0125f, h + 0.31f, (sz0 + sz1) / 2), new Vector3(0.025f, 0.62f - 0.002f, sz1 - sz0), honey);
            foreach (var y in AALayout.D.shelf.rows) Plank("Shelf" + y, new Vector3(x0 + 0.025f + 0.065f, y - 0.0365f - 0.01f, (sz0 + sz1) / 2), new Vector3(0.13f, 0.02f, sz1 - sz0), honey);   // 板面 = 商品底（商品中心 − 3.65 cm）
            // 暖帘：挂杆在前檐外 0.1 m（屋檐下），4 条短帘从杆底往下垂 0.2 m（下摆 > 1.8 m，高过眼睛）
            var noren = Toon("noren", Color.white, m => { m.SetTexture("_BaseMap", Tex("noren", MeshKit.Noren)); m.SetFloat("_Cull", 0); m.SetColor("_ShadowTint", new Color(0.7f, 0.66f, 0.8f)); m.SetFloat("_ShadowSoft", 0.22f); m.SetFloat("_ShadowEdge", 0.42f); });   // 布：明暗交界放软，褶子才有过渡
            float rodX = x1 + 0.1f, rodY = RoofUnder(rodX) - 0.012f;
            var rodGo = Cyl(stall, new Vector3(rodX, rodY, zA - 0.03f), new Vector3(rodX, rodY, zB + 0.03f), 0.0075f, dark); rodGo.name = "NorenRod";   // 圆木挂杆（11-26：原来是方木条）
            int ns = 4; float sw = (L - 0.04f) / ns;
            for (int i = 0; i < ns; i++)
            {   // 每条帘子：正面从下摆垂到挂杆前沿 → 绕过杆顶 → 背面往下 2.5 cm（袖套）。上面布是平的，往下褶子才出来；ClothSway 让它随风摆
                float w = sw - 0.012f, hgt = 0.2f, rc = 0.0075f + 0.0015f, back = 0.025f; int nu = 12, nfr = 26, na = 9, nb = 3;
                var vs = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
                float ph = i * 1.7f + 0.4f;
                for (int r = 0; r <= nfr + na + nb; r++)
                    for (int c = 0; c <= nu; c++)
                    {
                        float fz = c / (float)nu, z = (fz - 0.5f) * w, u = (i + fz) / ns; Vector3 pnt; float v;
                        if (r <= nfr)
                        {
                            float fy = r / (float)nfr, y = -hgt + hgt * fy, k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(-y / 0.09f));
                            float fold = k * (0.0075f * Mathf.Sin(fz * Mathf.PI * 3.2f + ph) + 0.0026f * Mathf.Sin(fz * Mathf.PI * 7.4f + ph * 2.3f));
                            pnt = new Vector3(rc + fold, y, z * (1 + 0.025f * k)); v = fy * MeshKit.NorenFrontV;   // 往下微微张开
                        }
                        else if (r <= nfr + na)
                        {
                            float fa = (r - nfr) / (float)na, an = fa * Mathf.PI;
                            pnt = new Vector3(rc * Mathf.Cos(an), rc * Mathf.Sin(an), z); v = MeshKit.NorenFrontV + (1 - MeshKit.NorenFrontV) * fa * 0.55f;
                        }
                        else
                        {
                            float fb = (r - nfr - na) / (float)nb;
                            pnt = new Vector3(-rc, -back * fb, z); v = MeshKit.NorenFrontV + (1 - MeshKit.NorenFrontV) * (0.55f + 0.45f * fb);
                        }
                        vs.Add(pnt); uvs.Add(new Vector2(u, v));
                    }
                int rows = nfr + na + nb;
                for (int r = 0; r < rows; r++) for (int c = 0; c < nu; c++) { int a0 = r * (nu + 1) + c, a1 = a0 + 1, b0 = a0 + nu + 1, b1 = b0 + 1; tris.AddRange(new[] { a0, a1, b0, a1, b1, b0 }); }
                var q = new Mesh { name = "noren" + i }; q.SetVertices(vs); q.SetUVs(0, uvs); q.SetTriangles(tris, 0); q.RecalculateNormals(); q.RecalculateBounds();
                var o = Obj("Noren" + i, SaveMesh(q, "noren" + i), noren, stall); o.transform.position = new Vector3(rodX, rodY, zA + 0.02f + (i + 0.5f) * sw); o.transform.rotation = Quaternion.identity;
                var cs = o.AddComponent<ClothSway>(); cs.height = hgt; cs.phase = ph;
            }
            lanternY = RoofUnder(x1 + 0.12f) - 0.2f; lanternX = x1 + 0.12f; lanternZ = new[] { zA - 0.08f, zB + 0.08f };
            var cat = Resources.Load<GameObject>("Models/ab_cat");
            var catGO = cat ? (GameObject)PrefabUtility.InstantiatePrefab(cat, stall) : null;
            if (catGO)
            {
                catGO.transform.rotation = Quaternion.Euler(0, 90, 0); FitSize(catGO, 0.24f);
                var cp = AALayout.V(AALayout.D.cat); var b = Bounds(catGO);
                catGO.transform.position += new Vector3(cp.x - b.center.x, AALayout.D.counter.h - b.min.y + 0.001f, cp.z - b.center.z);
                // 猫的后背不能伸到货架板底下（货架板 x ≤ x0+0.155）
                b = Bounds(catGO); float shelfFront = AALayout.D.counter.minX + 0.155f;
                if (b.min.x < shelfFront + 0.01f && b.max.y > AALayout.D.shelf.rows[0] - 0.03f) catGO.transform.position += new Vector3(shelfFront + 0.01f - b.min.x, 0, 0);
            }
            // 纸灯笼（屋檐两角，暖光）
            var paper = Toon("lantern_paper", Color.white, m => { m.SetTexture("_BaseMap", Tex("lantern_paper", MeshKit.LanternPaper)); m.SetColor("_Emission", new Color(1.6f, 0.62f, 0.22f)); m.SetFloat("_EmisRim", 0.85f); m.SetTexture("_EmissionMap", Tex("lantern_paper", MeshKit.LanternPaper)); m.SetColor("_ShadowTint", new Color(0.9f, 0.7f, 0.6f)); });
            var capM = Toon("lantern_cap", new Color(0.12f, 0.08f, 0.06f));
            foreach (var z in lanternZ)
            {
                var lan = new GameObject("Lantern").transform; lan.SetParent(stall); lan.position = new Vector3(lanternX, lanternY, z);
                var lpf = Resources.Load<GameObject>("Models/ab_lantern");
                if (lpf) { var lo = (GameObject)PrefabUtility.InstantiatePrefab(lpf); lo.transform.SetParent(lan, false); lo.transform.localPosition = Vector3.zero; }   // 程序红纸灯笼：纸身 + 15 道竹骨 + 黑漆上下圈 + 提梁 + 吊绳（挂进屋檐 1.5 mm）
                else
                {
                    var body = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(body.GetComponent<Collider>()); body.transform.SetParent(lan, false); body.transform.localScale = new Vector3(0.15f, 0.2f, 0.15f); body.GetComponent<MeshRenderer>().sharedMaterial = paper;
                    foreach (var s in new[] { -1, 1 }) { var cp = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.DestroyImmediate(cp.GetComponent<Collider>()); cp.transform.SetParent(lan, false); cp.transform.localScale = new Vector3(0.08f, 0.01f, 0.08f); cp.transform.localPosition = new Vector3(0, s * 0.1f, 0); cp.GetComponent<MeshRenderer>().sharedMaterial = capM; }
                }
                var lt = new GameObject("Glow").AddComponent<Light>(); lt.transform.SetParent(lan, false); lt.type = LightType.Point; lt.color = new Color(1f, 0.62f, 0.36f); lt.intensity = 0.95f; lt.range = 1.9f; lt.shadows = LightShadows.None;   // 再亮会过曝（11-24 夜景柱子发白）
            }
        }

        // ───────── 金色横云（すやり霞）：天窗边上叠几条 ─────────
        static void BuildGold()
        {
            var gold = Mat("gold_bar", "Universal Render Pipeline/Unlit", m => { m.SetTexture("_BaseMap", Tex("gold_bar", MeshKit.GoldBar)); m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_AlphaClip", 0); m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent"); m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetFloat("_Cull", 0); });
            var root = new GameObject("GoldClouds").transform;
            // 天窗半径约 0.55 m（envelop 0.12）：金云条横着叠在边缘，几条一组、错落
            var bars = new (float x, float z, float len, float dy)[] { (-0.75f, 1.35f, 1.3f, 0), (-0.35f, 1.48f, 0.9f, 0.01f), (0.55f, 1.32f, 1.1f, 0), (0.9f, 1.22f, 0.7f, 0.012f), (-0.6f, 0.62f, 1.0f, 0.006f), (0.4f, 0.7f, 1.2f, 0.014f), (0.05f, 0.48f, 0.8f, 0.02f) };
            foreach (var bb in bars)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>()); q.transform.SetParent(root);
                q.transform.position = new Vector3(PondC.x + bb.x, RoomH - 0.04f - bb.dy, PondC.z + bb.z - 1.05f); q.transform.rotation = Quaternion.Euler(-90, 0, 0);
                q.transform.localScale = new Vector3(bb.len, bb.len / 8f, 1); q.GetComponent<MeshRenderer>().sharedMaterial = gold;
            }
        }

        // ───────── 鱼：一条在空中、几条在水下当鱼影 ─────────
        static void PlaceFish()
        {
            var fishPf = Resources.Load<GameObject>("Models/ab_fish_copper");
            var root = new GameObject("Fish").transform;
            GameObject Make(string name)
            {
                if (fishPf) return (GameObject)PrefabUtility.InstantiatePrefab(fishPf, root);
                var o = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(o.GetComponent<Collider>()); o.transform.SetParent(root); o.transform.localScale = new Vector3(1, 0.7f, 0.45f);
                o.GetComponent<MeshRenderer>().sharedMaterial = Toon("fish_placeholder", new Color(0.85f, 0.5f, 0.28f)); o.name = name; return o;
            }
            // 空中两条（房间里游的）
            var a = Make("AirFish1"); FitSize(a, 0.34f); a.transform.position = new Vector3(0.75f, 1.55f, 1.4f); a.transform.rotation = Quaternion.Euler(0, -20, 0);
            var b2 = Make("AirFish2"); FitSize(b2, 0.28f); b2.transform.position = new Vector3(-0.15f, 1.75f, 1.9f); b2.transform.rotation = Quaternion.Euler(0, 200, 0);
            // 水下鱼影（换成水下材质：只画在池口里、有水下雾）
            Material src0 = null; if (fishPf) src0 = fishPf.GetComponentInChildren<Renderer>().sharedMaterial;
            var under = Mat("fish_shadow", "AA/FishShadow", m => { if (src0) foreach (var k in new[] { "_SwimLen", "_SwimDir", "_SwimCenter", "_SwimAmp", "_SwimFreq" }) m.SetFloat(k, src0.GetFloat(k)); });
            var spots = new (float x, float y, float z, float s, float yaw)[] { (-0.25f, -0.35f, 0.9f, 0.3f, 150), (0.3f, -0.6f, 1.25f, 0.35f, 20), (-0.05f, -1.2f, 1.15f, 0.4f, 280), (0.2f, -0.25f, 0.75f, 0.22f, 100), (-0.4f, -0.9f, 1.35f, 0.3f, 240) };
            foreach (var s in spots)
            {
                var f = Make("UnderFish"); f.name = "UnderFish"; FitSize(f, s.s); f.transform.position = new Vector3(s.x, s.y, s.z); f.transform.rotation = Quaternion.Euler(0, s.yaw, 0);
                foreach (var r in f.GetComponentsInChildren<Renderer>()) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = under; r.sharedMaterials = ms; }
            }
        }
    }
}
