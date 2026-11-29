// 道具避让（11-28 逐帧自查：灯笼巨鮟绕圈时鱼身穿过屋台的暖帘和屋檐；满堂祭鱼群也会从屋台边擦过）
//   障碍 = 屋台、石灯笼、竿架、柜台上的道具（和 CoverView 长出来的那几组一样）各个渲染器的世界包围盒，2 秒刷新一次。
//   NeedLift：一条直的鱼身（沿前进方向取 5 个点、各带半个身厚）要抬多高才能从所有障碍上方掠过 —— 传说鱼绕圈用；
//   Push：一个球（半径 r）离障碍不够远时要挪多少（在里面就往上 / 往外推出去）—— 满堂祭鱼群逐帧用。
using System.Collections.Generic;
using UnityEngine;

namespace AbyssAngler
{
    public static class AAObstacles
    {
        static readonly List<Bounds> boxes = new();
        static float builtAt = -99;

        public static List<Bounds> Boxes(AAApp app)
        {
            if (Time.time - builtAt < 2f && boxes.Count > 0) return boxes;
            builtAt = Time.time; boxes.Clear();
            var roots = new[] { AA.Root("Stall")?.transform, AA.Root("StoneLantern")?.transform, AA.Root("RodStand")?.transform, app.props ? app.props.transform : null, app.teru ? app.teru.transform : null, app.clock ? app.clock.transform : null };
            foreach (var root in roots)
            {
                if (!root) continue;
                bool stall = root.name == "Stall" || root == app.props?.transform;
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue;
                    var b = r.bounds; if (b.max.y < 0.45f || b.size.sqrMagnitude < 1e-4f || b.size.magnitude > 6f) continue;
                    if (stall && b.min.y < Layout.StallSolidFrom - 0.05f) continue;   // 屋台下半截（柜台、货架、柜台上的道具）鱼可以穿过   // 地上的矮东西鱼游不到；大于 6 m 的是房间替身之类
                    boxes.Add(b);
                }
            }
            // 再加逻辑里的整块障碍（屋台整块、饵盒、鱼篓、池边、竿架、石灯笼、房间家具）—— 11-28 用户：鱼卡在屋台立柱和暖帘之间过不去：
            //   只用零件各自的小盒子时，立柱左右两边的推力互相抵消、鱼就楔在缝里；整块屋台是实心的，没有缝可钻
            if (app.game != null) foreach (var o in app.game.L.obstacles)
            {
                var b = new Bounds(); b.SetMinMax(new Vector3(o.minX, o.name == "stall" ? Mathf.Max(o.minY, Layout.StallSolidFrom) : o.minY, o.minZ), new Vector3(o.maxX, o.maxY, o.maxZ));   // 屋台只算暖帘 / 屋檐（柜台、货架鱼可以穿过）
                if (b.max.y >= 0.45f) boxes.Add(b);
            }
            return boxes;
        }

        /// <summary>鱼身中心 c、朝向 fwd、半长 half、半宽 rw（水平外扩）、半厚 ry（竖直）：要往上抬多少（0 = 不用抬）才能离所有障碍顶面 margin 以上</summary>
        public static float NeedLift(AAApp app, Vector3 c, Vector3 fwd, float half, float rw, float ry, float margin)
        {
            float need = 0; var bs = Boxes(app); fwd.y = 0; fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
            for (int k = 0; k < 5; k++)
            {
                var p = c + fwd * (half * (k / 2f - 1f));
                foreach (var b in bs)
                {
                    if (p.x < b.min.x - rw || p.x > b.max.x + rw || p.z < b.min.z - rw || p.z > b.max.z + rw) continue;
                    if (p.y + ry < b.min.y - margin) continue;   // 整个从下面过（不会发生，留着稳妥）
                    need = Mathf.Max(need, b.max.y + margin + ry - p.y);
                }
            }
            return need;
        }

        /// <summary>球心 p、半径 r：离障碍不够 r 时要挪的位移（在障碍里面就从最近的面推出去，优先往上）</summary>
        public static Vector3 Push(AAApp app, Vector3 p, float r)
        {
            var push = Vector3.zero;
            foreach (var b in Boxes(app))
            {
                if (p.x < b.min.x - r || p.x > b.max.x + r || p.y < b.min.y - r || p.y > b.max.y + r || p.z < b.min.z - r || p.z > b.max.z + r) continue;
                var q = b.ClosestPoint(p); var d = p - q; float dist = d.magnitude;
                if (dist > 1e-4f) { if (dist < r) push += d / dist * (r - dist); }
                else
                {
                    // 在里面：挑最近的一面出去（地面那一面不算）
                    float up = b.max.y - p.y, xn = p.x - b.min.x, xp = b.max.x - p.x, zn = p.z - b.min.z, zp = b.max.z - p.z;
                    float m = Mathf.Min(up, Mathf.Min(Mathf.Min(xn, xp), Mathf.Min(zn, zp)));
                    if (m == up) push += Vector3.up * (up + r); else if (m == xn) push += Vector3.left * (xn + r); else if (m == xp) push += Vector3.right * (xp + r); else if (m == zn) push += Vector3.back * (zn + r); else push += Vector3.forward * (zp + r);
                }
            }
            return push;
        }
    }
}
