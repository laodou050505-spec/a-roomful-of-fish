// 穿模巡检（11-24 用户：模型不能互相穿插）：AAClipAudit.Run() → 返回问题列表（空 = 通过），同时写 Docs/进度截图/<日期>_clip.txt
//   1. 物体两两之间：临时加凸包碰撞体，Physics.ComputePenetration 算穿入深度，> 2 mm 就报（贴合 / 刚好接触不算）
//   2. 扎进池水：水面以下、池口以内有顶点（浮漂除外；池边石头 / 水生芦苇允许在岸边 12 cm 以内浸在浅水里，但不许低于地板 —— 11-28 池边改成半浸的石头 + 浅水芦苇）
//   3. 沉到地板以下：池口外 y < −2 mm 的顶点
// 不参与：透视替身（房间）、天空、池水 / 遮罩 / 池壁 / 深海、水下鱼影、金云、鱼线、光点粒子与电弧（GlowBits / LineRenderer）、暖帘（布片，和挂杆本来就贴着）、LOD1 以下
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AbyssAngler.EditorTools
{
    public static class AAClipAudit
    {
        const float Tol = 0.002f;
        static readonly string[] SkipRoots = { "Sky", "RoomStandIn", "GoldClouds", "Globals", "PlayerCam", "Sun" };
        static readonly string[] SkipNames = { "Mask", "Water", "Wall", "Deep", "UnderFish", "Line", "Noren", "Drip", "Hand", "Tip", "_shadow", "SubBait", "SubLine", "Fish0", "Fish1", "FishActors", "PageStudio", "ShoreBed", "Moss", "Pebbles" };   // PageStudio：图鉴翻页的离屏摄影棚（地下 60 m，主相机看不到）

        /// 中空 / 有凹槽的容器（玻璃罐、鱼篓、告示板的软木凹槽、订单箱、饵盒）：凸包会把罐口里面也算成实心，装在里面的东西全被误报。
        /// 这些用真实凹网格碰撞体（PhysX 支持“凹网格 vs 凸体”求穿入），两边都是容器的配对不查
        static readonly string[] HollowPrefix = { "ab_coinjar", "ab_basket", "ab_board", "ab_crate", "ab_baitbox", "ab_jar_", "ab_scale", "Ribbon", "ab_shishi_frame" };   // 鹿威し支架：引水竹管伸出去 43 cm，凸包会把管子下面整片空间包进去   // 封面纸带：一圈带子，凸包会变成实心圆盘   // 秤：秤盘和底座都比表盘突出，凸包会把表盘前面的指针包进去
        static bool Hollow(Renderer r) { for (var p = r.transform; p; p = p.parent) if (HollowPrefix.Any(h => p.name.StartsWith(h))) return true; return false; }

        static bool Skip(Renderer r)
        {
            if (r.sharedMaterial && r.sharedMaterial.shader && r.sharedMaterial.shader.name == "AA/FishShadow") return true;
            if (r.GetComponent<GlowBits>() || r.GetComponent<LineRenderer>()) return true;   // 光点粒子 / 电弧：没有实体的发光面片（11-28）
            var t = r.transform; var root = t.root.name;
            if (SkipRoots.Contains(root)) return true;
            for (var p = t; p; p = p.parent) { if (SkipNames.Any(n => p.name.StartsWith(n))) return true; if (p.name.StartsWith("LOD") && p.name != "LOD0") return true; }
            return !r.enabled || !r.gameObject.activeInHierarchy;
        }
        /// 物体的“所属”：同一个预制体（猫、石头、鱼）或同一个拼装件（灯笼、浮漂、石灯笼、竹竿架）内部的零件不互查
        static readonly string[] Assemblies = { "Lantern", "Float", "StoneLantern", "RodStand", "Shishi", "Basket", "BasketStool", "BaitBox", "Jar", "JarCoins", "Scale", "Crate", "Globe", "Card0", "Card1", "Card2", "Book", "Teru", "CatMenu" };   // 拼装件内部零件不互查（Teru：晴天娃娃 + 下摆串着的纸签）
        static readonly string[] AsmPrefix = { "Item_", "Bait_", "Hand" };
        static Transform Owner(Renderer r)
        {
            for (var p = r.transform; p; p = p.parent) if (PrefabUtility.IsAnyPrefabInstanceRoot(p.gameObject) || Assemblies.Contains(p.name) || System.Array.Exists(AsmPrefix, a => p.name.StartsWith(a))) return p.name == "JarCoins" ? p.parent.Find("Jar") ?? p : p;
            return r.transform;
        }

        public static List<string> Run(bool write = true)
        {
            var rs = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => !Skip(r) && r.GetComponent<MeshFilter>()?.sharedMesh).ToList();
            var temp = new List<Component>(); var cols = new Dictionary<Renderer, MeshCollider>();
            var issues = new List<string>();
            foreach (var r in rs)
            {
                var m = r.GetComponent<MeshFilter>().sharedMesh; var e = Vector3.Scale(m.bounds.size, r.transform.lossyScale);
                if (Mathf.Min(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z)) < 0.001f) continue;   // 平面片（没体积）不做凸包
                var mc = r.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = m; mc.convex = !Hollow(r); temp.Add(mc); cols[r] = mc;
            }
            Physics.SyncTransforms();
            var list = cols.Keys.ToList();
            for (int i = 0; i < list.Count; i++) for (int j = i + 1; j < list.Count; j++)
                {
                    var a = list[i]; var b = list[j];
                    if (Owner(a) == Owner(b)) continue;
                    if (!a.bounds.Intersects(b.bounds)) continue;
                    var ca = cols[a]; var cb = cols[b];
                    if (!ca.convex && !cb.convex) continue;   // 两个都是凹网格：PhysX 不支持
                    { string ka = TagKey(Path(a)), kb = TagKey(Path(b)); if (ka != null && ka == kb) continue; }
                    if ((Path(a).Contains("/Tie_") && Path(b).EndsWith("/Ribbon")) || (Path(b).Contains("/Tie_") && Path(a).EndsWith("/Ribbon"))) continue;   // 系结从纸带边上的孔里穿过   // 封面同一枚挂签的牌子 / 绳 / 绳环 / 系结：绳环本来就穿过牌子上的孔
                    if ((a.name == "Loop" || b.name == "Loop") && a.transform.parent == b.transform.parent) continue;   // 挂签的绳环从牌子上打的孔里穿过去
                    if ((Path(a).Contains("ab_tack") && Path(b).Contains("ab_board")) || (Path(b).Contains("ab_tack") && Path(a).Contains("ab_board"))) continue;   // 图钉的钉身本来就扎进软木板
                    if (Physics.ComputePenetration(ca, ca.transform.position, ca.transform.rotation, cb, cb.transform.position, cb.transform.rotation, out _, out float d) && d > Tol)
                        issues.Add($"穿插 {Path(a)} × {Path(b)}：{d * 100:0.0} cm");
                }
            foreach (var c in temp) Object.DestroyImmediate(c);
            // 池水 / 地板
            var pc = AALayout.PondC; float R = AALayout.PondR;
            foreach (var r in rs)
            {
                bool isFloat = false; for (var q = r.transform; q; q = q.parent) if (q.name == "Float") isFloat = true; if (isFloat || r.name.StartsWith("Float")) continue;   // 浮漂本来就一半在水下（模型版层级更深，要看所有祖先）
                var m = r.GetComponent<MeshFilter>().sharedMesh; if (!m.isReadable) continue;
                var M = r.transform.localToWorldMatrix; int inPond = 0, below = 0; bool wade = false; for (var q = r.transform; q; q = q.parent) if (q.name is "Stones" or "Shore") wade = true;
                foreach (var v0 in m.vertices)
                {
                    var v = M.MultiplyPoint3x4(v0); var dxz = new Vector2(v.x - pc.x, v.z - pc.z);
                    float ang = Mathf.Atan2(dxz.y, dxz.x), edge = MeshKit.EdgeR(R, ang);
                    if (dxz.magnitude < edge - 0.003f) { if (v.y < pc.y - 0.002f && !(wade && dxz.magnitude > edge - 0.12f && v.y > -0.002f)) inPond++; }
                    else if (v.y < -0.002f) below++;
                }
                if (inPond > 0) issues.Add($"扎进池水 {Path(r)}：{inPond} 个顶点");
                if (below > 0) issues.Add($"沉到地板下 {Path(r)}：{below} 个顶点");
            }
            if (write)
            {
                var dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Docs/进度截图")); Directory.CreateDirectory(dir);
                File.WriteAllText(System.IO.Path.Combine(dir, System.DateTime.Now.ToString("MMdd") + "_clip.txt"), issues.Count == 0 ? "穿模巡检通过（0 处）\n" : string.Join("\n", issues));
            }
            return issues;
        }

        static string TagKey(string path) { foreach (var pre in new[] { "/Tag_", "/Cord_", "/Tie_" }) { int i = path.IndexOf(pre); if (i >= 0) { var rest = path.Substring(i + pre.Length); int j = rest.IndexOf('/'); return j < 0 ? rest : rest.Substring(0, j); } } return null; }
        static string Path(Component c) { var s = c.name; for (var p = c.transform.parent; p; p = p.parent) s = p.name + "/" + s; return s; }
    }
}
