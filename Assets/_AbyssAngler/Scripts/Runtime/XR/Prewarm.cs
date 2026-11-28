// 开机预热（11-28 头显加固，照《木垒》XR/Prewarm.cs）。
// 头显（Vulkan / GLES）第一次画某种“着色器 + 关键字 + 渲染状态”组合时驱动要现编译管线，会顿几十毫秒（第一次出水花、第一次天亮挂轴垂下……）。
// 做法：封面出现之前，把游戏里会出现的每一种东西在相机正前方 1.2 米、缩到 1 毫米各真实地画一帧：
//   ① Resources 里所有材质 + 场景里所有渲染器（包括现在关着的：天亮挂轴、猫菜单、池边草……）用到的材质；
//   ② Resources/Models 里每个模型（强制最高细节级，不然缩到 1 毫米时 LOD 直接把它剔掉 = 没画）；
//   ③ 每种粒子特效（水花、亮点、铜钱）。
// 每帧最多新加 10 种（一帧里编译太多也会被系统判定无响应），全部在封面出现前的黑场里完成；CoverView 等它做完才开始演出场。
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AbyssAngler
{
    public static class Prewarm
    {
        public static bool Done { get; private set; }
        public static float Seconds { get; private set; }

        public static IEnumerator Run(AAApp app)
        {
            if (Done) yield break;
            var cam = app.cam; float t0 = Time.realtimeSinceStartup;
            yield return null;   // 等 MRRig 把相机摆好
            var ct = cam.transform; var root = new GameObject("Prewarm").transform;
            root.position = ct.position + ct.forward * 1.2f; root.rotation = ct.rotation;

            var mats = new HashSet<Material>();
            foreach (var m in Resources.LoadAll<Material>("Mats")) if (m && m.shader) mats.Add(m);
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include)) foreach (var m in r.sharedMaterials) if (m && m.shader) mats.Add(m);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); var cubeMesh = cube.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(cube);
            int i = 0;
            foreach (var m in mats)
            {
                if (i > 0 && i % 10 == 0) yield return null;
                var g = new GameObject("pw_" + m.name); g.transform.SetParent(root, false);
                g.transform.localPosition = new Vector3((i % 12) * 0.0012f, (i / 12) * 0.0012f, 0); g.transform.localScale = Vector3.one * 0.001f;
                g.AddComponent<MeshFilter>().sharedMesh = cubeMesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                i++;
            }
            int nModels = 0;
            foreach (var pf in Resources.LoadAll<GameObject>("Models"))
            {
                if (nModels > 0 && nModels % 6 == 0) yield return null;
                try   // 某个模型出错只跳过它，不卡住预热（预热不完封面要等 8 秒兜底）
                {
                    var o = Object.Instantiate(pf, root); o.transform.localPosition = new Vector3(-0.004f - (nModels % 8) * 0.0012f, (nModels / 8) * 0.0012f, 0); o.transform.localRotation = Quaternion.identity;
                    var b = AA.BoundsOf(o); float s = b.size.magnitude; o.transform.localScale *= s > 1e-5f ? 0.001f / s : 1f;
                    foreach (var lg in o.GetComponentsInChildren<LODGroup>()) lg.ForceLOD(0);
                }
                catch (System.Exception ex) { Debug.LogWarning("[鱼满堂][预热] 跳过 " + pf.name + "：" + ex.Message); }
                nModels++;
            }
            yield return null;
            var p0 = root.position; try { app.fx.Splash(p0, 0.01f); app.fx.Sparkle(p0, 0.01f); app.fx.Coins(p0, p0 + ct.right * 0.001f, 1); } catch (System.Exception ex) { Debug.LogWarning("[鱼满堂][预热] 特效：" + ex.Message); }
            for (int f = 0; f < 4; f++) yield return null;
            Object.Destroy(root.gameObject);
            Done = true; Seconds = Time.realtimeSinceStartup - t0;
            Debug.Log($"[鱼满堂][预热] 材质 {mats.Count} 种、模型 {nModels} 个、特效 3 种，共 {Seconds:0.00}s");
        }
    }
}
