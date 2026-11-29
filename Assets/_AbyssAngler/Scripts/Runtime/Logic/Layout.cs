// 对应原型 layout.js：场景布局，所有位置相对玩家（面朝 +z，右手 +x）
// 注意：JS 原型里玩家面朝 -z，C# 版先按 JS 原型算，最后统一在 MakeLayout 末尾 z 取反。
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AbyssAngler
{
    /// <summary>AABB 障碍物</summary>
    public struct Obstacle
    {
        public string name;
        public float minX, maxX, minY, maxY, minZ, maxZ;
        public bool real;
    }

    /// <summary>圆形或矩形地面占地</summary>
    public struct Footprint
    {
        public bool isCircle;
        // 圆
        public float x, z, r;
        // 矩形
        public float minX, maxX, minZ, maxZ;
    }

    /// <summary>场景布局数据（Unity 坐标：面朝 +z，右手 +x）</summary>
    public class Layout
    {
        public float headY;

        // ── 池子 ──
        public Vector3 holeC;
        public float holeR;
        public float waterY;
        public float rimOuter;

        // ── 竹竿架 ──
        public struct HolderData { public Vector3 basePos, tip; }
        public HolderData holder;
        public Vector3 ring;      // 兼容旧名：线的上端
        public Vector3 lineTop;

        // ── 右手边 ──
        public struct BaitBoxData { public Vector3 c; public float w, d, h; }
        public BaitBoxData baitBox;
        public struct BasketData { public Vector3 c; public float r, h; }
        public BasketData basket;
        public Vector3 toro;

        // ── 左手边（柜台） ──
        public struct CounterData { public float minX, maxX, minZ, maxZ, h; }
        public CounterData counter;
        public Vector3 cat, scale, scalePan, orderBox, jar, globe, book;
        /// <summary>晴天娃娃的吊点（屋檐前沿、暖帘尽头外侧）；娃娃身子在它下面约 10 cm</summary>
        public Vector3 teru; public Vector3 TeruBody => teru + Vector3.down * 0.1f;
        /// <summary>猫掌柜菜单（11-27 用户：玩到一半怎么退出）：捏猫 → 屋檐下垂下一根竹竿挂三张短冊（继续钓 / 回到封面 / 退出游戏）。i = 0 / 1 / 2，短冊中心</summary>
        public Vector3 CatMenu(int i) => new Vector3(-0.47f, 1.36f, cat.z + (i - 1) * 0.13f);
        public Vector3 CatTouch => cat + new Vector3(0.05f, 0.1f, 0);
        /// <summary>告示板右上角的木挂钟（11-27 用户：放个钟，时针在走，让玩家知道时间；捏一下拨到下一个时段）</summary>
        public Vector3 BoardClock => orderBoard.c + new Vector3(0.03f, 0.15f, 0.27f);
        public struct OrderBoardData { public Vector3 c; public float w, h; }
        public OrderBoardData orderBoard;
        public struct ShelfData { public float x, z0, dz; public float[] rows; public int cols; }
        public ShelfData shelf;

        // ── 展示 ──
        public Vector3 show, showSign, legendShow, titleSign, restHand;
        /// <summary>封面（MR 开始界面）：标题组中心、“设置”绘马、“退出”纸片、设置展开后垂下的“切换语言”小牌（titleSign = “开始游戏”短冊）</summary>
        public Vector3 coverC, menuSettings, menuQuit, menuLang;

        // ── 房间鱼游泳区域 ──
        public struct SwimData { public float minX, maxX, minZ, maxZ, minY, maxY; }
        public SwimData swim;

        // ── 占地 / 障碍物 ──
        public Dictionary<string, Footprint> footprints;
        public Dictionary<string, Footprint> counterItems;
        public List<Obstacle> obstacles;
        public List<Obstacle> furniture;

        // ── 计算函数 ──
        // 分层环（r 比例，深度范围）：外→内 = 浅→深
        static readonly float[,] RINGS = {
            {1f, 0.75f,  0f,  10f},
            {0.75f, 0.5f, 10f, 30f},
            {0.5f, 0.25f, 30f, 60f},
            {0.25f, 0f,  60f, 120f},
        };

        public float DepthAt(float x, float z)
        {
            float r = Mathf.Min(1f, Mathf.Sqrt((x - holeC.x) * (x - holeC.x) + (z - holeC.z) * (z - holeC.z)) / holeR);
            for (int i = 0; i < 4; i++)
            {
                float r0 = RINGS[i, 0], r1 = RINGS[i, 1], d0 = RINGS[i, 2], d1 = RINGS[i, 3];
                if (r >= r1) return d0 + (d1 - d0) * (r0 - r) / (r0 - r1);
            }
            return 120f;
        }

        public float RadiusOf(float d)
        {
            for (int i = 0; i < 4; i++)
            {
                float r0 = RINGS[i, 0], r1 = RINGS[i, 1], d0 = RINGS[i, 2], d1 = RINGS[i, 3];
                if (d <= d1) return holeR * (r0 - (r0 - r1) * (d - d0) / (d1 - d0));
            }
            return 0f;
        }

        public bool TryCastPoint(Vector3 head, Vector3 hand, out Vector3 result)
        {
            float dx = hand.x - head.x, dz = hand.z - head.z;
            float px = head.x + dx * 2.0f, pz = head.z + dz * 2.0f;
            float ox = px - holeC.x, oz = pz - holeC.z, dist = Mathf.Sqrt(ox * ox + oz * oz);
            if (dist > holeR * 1.6f) { result = Vector3.zero; return false; }
            if (dist > holeR * 0.92f) { px = holeC.x + ox / dist * holeR * 0.92f; pz = holeC.z + oz / dist * holeR * 0.92f; }
            result = new Vector3(px, waterY, pz);
            return true;
        }

        public Vector3 ShelfSlot(int i)
        {
            int row = i / shelf.cols, col = i % shelf.cols;
            return new Vector3(shelf.x, shelf.rows[row], shelf.z0 + col * shelf.dz + (row == 1 ? Mathf.Sign(shelf.dz) * 0.07f : 0f));
        }

        public Vector3 BaitSlot(int i)
        {
            return new Vector3(baitBox.c.x - baitBox.w / 2f + 0.024f + i * (baitBox.w - 0.048f) / 5f,
                               baitBox.c.y + baitBox.h * 0.5f,
                               baitBox.c.z);
        }

        /// <summary>鱼篓里第 k 条（0 = 最早放进去的，共 n 条）的位置。只摆最上面 6 条（看得见、捏得到），越新的越高；
        /// 各条按黄金角错开绕篓一圈，最新那条在篓口下 2 cm（11-27 用户：鱼多时要好拿）。更早的沉在下面看不见。</summary>
        public const int BasketShown = 6;
        public Vector3 BasketFishPos(int k, int n)
        {
            int vis = Mathf.Min(n, BasketShown), rank = k - (n - vis);   // 0 = 看得见的最下面那条
            if (rank < 0) return new Vector3(basket.c.x, basket.c.y - basket.h * 0.7f, basket.c.z);
            float a = rank * 2.39996f + 0.6f, rr = basket.r * (vis <= 1 ? 0.05f : 0.25f);
            float y = basket.c.y - basket.h + 0.03f + 0.028f * rank;   // 11-27 用户：鱼要在篓底 —— 最早放进去的躺在篓底，后放的一层层叠上去（每层约 3 cm）
            return new Vector3(basket.c.x + Mathf.Cos(a) * rr, y, basket.c.z + Mathf.Sin(a) * rr);
        }
        /// <summary>鱼篓里第 k 条的朝向角（绕篓的切向，度）</summary>
        public float BasketFishYaw(int k, int n) { int vis = Mathf.Min(n, BasketShown), rank = k - (n - vis); return -(rank * 2.39996f + 0.6f) * Mathf.Rad2Deg; }

        public Vector3 BasketSlot(int i, int n)
        {
            float a = (n <= 1 ? 0f : (float)i / n) * Mathf.PI * 2f + 0.3f;
            float rr = n <= 1 ? 0f : basket.r * 0.55f;
            return new Vector3(basket.c.x + Mathf.Cos(a) * rr, basket.c.y + 0.04f, basket.c.z + Mathf.Sin(a) * rr);
        }

        /// <summary>屋台给鱼让路的那部分从这个高度往上才算（暖帘 / 屋檐）；下面的柜台、货架鱼可以穿过（11-29 用户：猫掌柜的柜台不需要碰撞体，让鱼穿过去，不然常卡住）</summary>
        public const float StallSolidFrom = 1.78f;
        /// <summary>鱼游动时要避开的障碍：屋台只算暖帘 / 屋檐那一层，其它照旧</summary>
        public bool InsideSwimObstacle(Vector3 p, float pad, out Obstacle hit)
        {
            foreach (var o in obstacles)
            {
                float minY = o.name == "stall" ? Mathf.Max(o.minY, StallSolidFrom) : o.minY;
                if (p.x > o.minX - pad && p.x < o.maxX + pad && p.y > minY - pad && p.y < o.maxY + pad && p.z > o.minZ - pad && p.z < o.maxZ + pad) { hit = o; return true; }
            }
            hit = default; return false;
        }

        public bool InsideObstacle(Vector3 p, float pad, out Obstacle hit)
        {
            foreach (var o in obstacles)
            {
                if (p.x > o.minX - pad && p.x < o.maxX + pad &&
                    p.y > o.minY - pad && p.y < o.maxY + pad &&
                    p.z > o.minZ - pad && p.z < o.maxZ + pad)
                { hit = o; return true; }
            }
            hit = default;
            return false;
        }
    }

    public static class LayoutFactory
    {
        // 默认家具（真机用空间扫描；桌面测试用这个）
        static List<Obstacle> DefaultFurniture(float minX, float maxX, float minZ, float maxZ)
        {
            return new List<Obstacle>
            {
                new Obstacle { name="sofa",  real=true, minX=0.2f-0.95f, maxX=0.2f+0.95f, minY=0, maxY=0.86f,  minZ=-(maxZ+0.43f), maxZ=-(maxZ-0.43f) },
                new Obstacle { name="shelf", real=true, minX=minX-0.28f,  maxX=minX+0.08f, minY=0, maxY=1.9f,  minZ=-(minZ+1.05f), maxZ=-(minZ+0.15f) },
                new Obstacle { name="table", real=true, minX=maxX-0.65f,  maxX=maxX+0.05f, minY=0, maxY=0.74f, minZ=-(minZ+0.75f), maxZ=-(minZ+0.25f) },
            };
        }

        /// <summary>创建布局。JS 原型计算完毕后统一将 z 取反（矩形 minZ/maxZ 也对调取反）</summary>
        public static Layout Make(float headY = 1.6f,
            float bMinX = -2.1f, float bMaxX = 2.1f, float bMinZ = -2.5f, float bMaxZ = 1.5f, float bH = 2.6f,
            List<Obstacle> furnitureOverride = null)
        {
            // ── 以下全部用 JS 原型坐标（面朝 -z）计算 ──
            float margin = 0.15f;
            bool big = -bMinZ - margin >= 0.5f + 1.3f;
            float R = big ? 0.65f : 0.5f;
            // 原型里池心在 (0.1, 0, -(0.5+R))
            float holeCx_js = 0.1f, holeCy_js = 0f, holeCz_js = -(0.5f + R);
            float waterY = 0.03f, rimOuter = R + 0.24f;
            float chest = headY - 0.42f;

            // 竹竿架（原型坐标）
            // 11-25 用户“场景别太挤”：竿架挪到池子右侧石头圈外，竿梢从侧面伸到右岸水面上方（和原型 layout.js 同一个公式）
            float hdx = 0.908f, hdz = 0.419f;
            float holderBaseX = holeCx_js + hdx * (rimOuter + 0.15f), holderBaseZ = holeCz_js + hdz * (rimOuter + 0.15f);
            float holderTipX = holeCx_js + hdx * R * 0.7f, holderTipY = 0.62f, holderTipZ = holeCz_js + hdz * R * 0.7f;

            // 饵盒（原型坐标）
            float baitCx = 0.5f, baitCy = chest - 0.2f, baitCz = -0.12f;   // 11-26 整体右移
            float baitW = 0.26f, baitD = 0.15f, baitH = 0.06f;

            // 鱼篓（原型坐标）
            float basketCx = 0.56f, basketCy = 0.82f, basketCz = 0.24f;   // 11-28 头显加固：往身边挪（原 0.7 / 0.3 右肩到篓口约 0.8 m，要侧身弯腰；现在约 0.7 m，配合“看着捏”不用弯腰）。高度跟凳子模型走不动
            float basketR = 0.17f, basketH = 0.24f;

            // 石灯笼（原型坐标）
            float torox = 0.86f, toroz = -1.9f;

            // 柜台（原型坐标）
            float ctMinX = -0.95f, ctMaxX = -0.55f, ctMinZ = -0.45f, ctMaxZ = 0.65f, ctH = 0.88f;   // 11-25 往身后加宽 20 cm

            // ── 统一 z 取反转换为 Unity 坐标 ──
            float FlipZ(float z) => -z;
            Vector3 V(float x, float y, float z) => new Vector3(x, y, FlipZ(z));
            // 矩形：minZ/maxZ 对调取反
            void FlipRect(float minZ_js, float maxZ_js, out float minZU, out float maxZU)
            { minZU = FlipZ(maxZ_js); maxZU = FlipZ(minZ_js); }

            var L = new Layout { headY = headY };

            // 池子
            L.holeC = V(holeCx_js, waterY, holeCz_js);
            L.holeR = R; L.waterY = waterY; L.rimOuter = rimOuter;

            // 竹竿架
            L.holder.basePos = V(holderBaseX, 0f, holderBaseZ);
            L.holder.tip  = V(holderTipX, holderTipY, holderTipZ);
            L.ring = L.holder.tip;
            L.lineTop = L.ring;

            // 饵盒
            L.baitBox.c = V(baitCx, baitCy, baitCz);
            L.baitBox.w = baitW; L.baitBox.d = baitD; L.baitBox.h = baitH;

            // 鱼篓
            L.basket.c = V(basketCx, basketCy, basketCz);
            L.basket.r = basketR; L.basket.h = basketH;

            // 石灯笼
            L.toro = V(torox, 0f, toroz);

            // 柜台
            FlipRect(ctMinZ, ctMaxZ, out float ctMinZU, out float ctMaxZU);
            L.counter = new Layout.CounterData { minX=ctMinX, maxX=ctMaxX, minZ=ctMinZU, maxZ=ctMaxZU, h=ctH };
            L.teru = new Vector3(-0.355f, 2.012f, -0.365f);   // 11-27：晴天娃娃挂在屋檐前沿伸出的小木钉上（第一、二块暖帘之间的前面；屋檐两头是红灯笼）

            // 柜台上各物件
            L.cat     = V(-0.81f, 0.88f, 0.1f);
            L.scale   = V(-0.64f, 0.88f, -0.27f);
            L.scalePan= V(-0.64f, 1.0f, -0.27f);
            L.orderBox= V(-0.66f, 0.88f, 0.42f);
            L.jar     = V(-0.86f, 0.88f, -0.3f);
            L.globe   = V(-0.86f, 0.88f, 0.45f);
            L.book    = V(-0.617f, 0.89f, 0.08f);
            L.orderBoard = new Layout.OrderBoardData { c=V(-1.07f,1.7f,0.1f), w=0.7f, h=0.42f };
            // 货架：x=-0.9，z0（原型）=-0.36→Unity=+0.36，dz=0.17 但方向也要取反→dz=-0.17
            // JS: z0+c*dz ; Unity: -(z0+c*dz) = (-z0)+c*(-dz)
            L.shelf = new Layout.ShelfData { x=-0.9f, z0=0.33f, dz=-0.19f, rows=new[]{1.21f,1.42f}, cols=5 };

            // 展示位置
            L.show     = V(0f,  headY,       -0.6f);
            L.showSign = V(0.34f, headY-0.12f, -0.56f);
            L.legendShow = V(0.1f, headY+0.15f, -1.6f);
            L.titleSign  = V(-0.13f, headY-0.32f, -0.58f);   // 11-26 封面：“开始游戏”短冊（和原型 layout.js 一致）
            L.coverC = V(0f, headY+0.06f, -0.92f); L.menuSettings = V(0.03f, headY-0.27f, -0.57f); L.menuQuit = V(0.17f, headY-0.36f, -0.6f); L.menuLang = V(0.03f, headY-0.39f, -0.57f);
            L.restHand   = V(0.2f, headY-0.62f, -0.28f);

            // 游泳范围
            FlipRect(bMinZ, bMaxZ, out float swimMinZ, out float swimMaxZ);
            L.swim = new Layout.SwimData
            {
                minX = bMinX + 0.3f, maxX = bMaxX - 0.3f,
                minZ = swimMinZ + 0.3f, maxZ = swimMaxZ - 0.3f,
                minY = 1.05f, maxY = bH - 0.3f   // 11-29 用户：游动的鱼不要靠近地面（所有鱼）—— 最低 1.05 m（鱼身下沿再往上收半个身厚）
            };

            // ── 地面占地 ──
            L.footprints = new Dictionary<string, Footprint>
            {
                ["pond"]     = new Footprint { isCircle=true,  x=L.holeC.x, z=L.holeC.z, r=rimOuter },
                ["stall"]    = new Footprint { isCircle=false, minX=-1.02f, maxX=-0.53f, minZ=L.counter.minZ-0.02f, maxZ=L.counter.maxZ+0.02f },
                ["holder"]   = new Footprint { isCircle=true,  x=L.holder.basePos.x, z=L.holder.basePos.z, r=0.1f },
                ["baitPost"] = new Footprint { isCircle=false, minX=L.baitBox.c.x-0.1f, maxX=L.baitBox.c.x+0.1f, minZ=L.baitBox.c.z-0.07f, maxZ=L.baitBox.c.z+0.07f },
                ["basket"]   = new Footprint { isCircle=true,  x=L.basket.c.x, z=L.basket.c.z, r=L.basket.r },
                ["toro"]     = new Footprint { isCircle=true,  x=L.toro.x, z=L.toro.z, r=0.14f },
                ["player"]   = new Footprint { isCircle=true,  x=0f, z=0f, r=0.2f },
            };

            // ── 柜台上的占地 ──
            L.counterItems = new Dictionary<string, Footprint>
            {
                ["cat"]      = new Footprint { isCircle=true,  x=L.cat.x,     z=L.cat.z,     r=0.11f },
                ["scale"]    = new Footprint { isCircle=true,  x=L.scale.x,   z=L.scale.z,   r=0.08f },
                ["orderBox"] = new Footprint { isCircle=false, minX=L.orderBox.x-0.09f, maxX=L.orderBox.x+0.09f, minZ=L.orderBox.z-0.09f, maxZ=L.orderBox.z+0.09f },
                ["jar"]      = new Footprint { isCircle=true,  x=L.jar.x,     z=L.jar.z,     r=0.07f },
                ["globe"]    = new Footprint { isCircle=true,  x=L.globe.x,   z=L.globe.z,   r=0.06f },
                ["book"]     = new Footprint { isCircle=false, minX=L.book.x-0.065f, maxX=L.book.x+0.065f, minZ=L.book.z-0.135f, maxZ=L.book.z+0.135f },
                // 前柱（JS: z=-0.42~-0.36 and 0.36~0.42）取反后 z=0.36~0.42 and -0.42~-0.36
                ["postFL"]   = new Footprint { isCircle=false, minX=-0.61f, maxX=-0.55f, minZ=L.counter.maxZ-0.09f, maxZ=L.counter.maxZ-0.03f },
                ["postFR"]   = new Footprint { isCircle=false, minX=-0.61f, maxX=-0.55f, minZ=L.counter.minZ+0.03f, maxZ=L.counter.minZ+0.09f },
            };

            // ── 障碍物 AABB（Unity 坐标）──
            // 原型里 z 是负的，取反后正负互换，同时 minZ/maxZ 对调
            L.obstacles = new List<Obstacle>
            {
                // stall：跟着柜台走（柜台两头各往外 0.21 m，屋檐 / 暖帘也算进去）
                new Obstacle { name="stall",   minX=-1.1f,  maxX=-0.38f, minY=0,    maxY=2.32f, minZ=L.counter.minZ-0.21f, maxZ=L.counter.maxZ+0.21f },
                new Obstacle { name="bait",    minX=L.baitBox.c.x-0.16f, maxX=L.baitBox.c.x+0.16f, minY=0, maxY=chest-0.1f, minZ=L.baitBox.c.z-0.1f, maxZ=L.baitBox.c.z+0.1f },
                new Obstacle { name="basket",  minX=L.basket.c.x-0.2f, maxX=L.basket.c.x+0.2f, minY=0, maxY=1.08f, minZ=L.basket.c.z-0.2f, maxZ=L.basket.c.z+0.2f },
                // pond: JS minZ=holeC.z-rimOuter = -(0.5+R)-rimOuter, maxZ=holeC.z+rimOuter
                // Unity: holeC.z=+(0.5+R), minZ=holeC.z-rimOuter, maxZ=holeC.z+rimOuter
                new Obstacle { name="pond",    minX=L.holeC.x-rimOuter, maxX=L.holeC.x+rimOuter, minY=0, maxY=0.35f, minZ=L.holeC.z-rimOuter, maxZ=L.holeC.z+rimOuter },
                new Obstacle { name="holder",  minX=Mathf.Min(L.holder.basePos.x, L.holder.tip.x)-0.09f, maxX=Mathf.Max(L.holder.basePos.x, L.holder.tip.x)+0.09f, minY=0, maxY=0.72f, minZ=Mathf.Min(L.holder.basePos.z, L.holder.tip.z)-0.09f, maxZ=Mathf.Max(L.holder.basePos.z, L.holder.tip.z)+0.09f },
                new Obstacle { name="toro",    minX=L.toro.x-0.16f, maxX=L.toro.x+0.16f, minY=0, maxY=0.7f, minZ=L.toro.z-0.16f, maxZ=L.toro.z+0.16f },
            };

            // 真实家具
            L.furniture = furnitureOverride ?? DefaultFurniture(bMinX, bMaxX, bMinZ, bMaxZ);
            foreach (var f in L.furniture) L.obstacles.Add(f);

            return L;
        }

        // ── footprint gap 计算（给测试用）──
        public static float FootprintGap(Footprint a, Footprint b)
        {
            if (a.isCircle && b.isCircle)
                return Mathf.Sqrt((a.x-b.x)*(a.x-b.x)+(a.z-b.z)*(a.z-b.z)) - a.r - b.r;
            if (!a.isCircle && !b.isCircle)
            {
                float dx = Mathf.Max(a.minX - b.maxX, b.minX - a.maxX);
                float dz = Mathf.Max(a.minZ - b.maxZ, b.minZ - a.maxZ);
                return (dx > 0 && dz > 0) ? Mathf.Sqrt(dx*dx+dz*dz) : Mathf.Max(dx, dz);
            }
            var c = a.isCircle ? a : b; var r = a.isCircle ? b : a;
            float nx = Mathf.Max(r.minX, Mathf.Min(c.x, r.maxX));
            float nz = Mathf.Max(r.minZ, Mathf.Min(c.z, r.maxZ));
            return Mathf.Sqrt((c.x-nx)*(c.x-nx)+(c.z-nz)*(c.z-nz)) - c.r;
        }
    }
}
