// 对应原型 defs.js：全部数值表（鱼、饵、商店、一天节奏、手势阈值）
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AbyssAngler
{
    // ─────── 鱼定义 ───────
    [Serializable]
    public class FishDef
    {
        public string id;
        public string zh;
        public string en;
        public string layer;      // shallow / mid / deep / abyss
        public float[] d;         // 深度范围 [min, max]
        public int rarity;
        public float[] len;       // 体长范围 cm [min, max]
        public int price;
        public Dictionary<string, int> baits;
        public string[] times;    // 空=不限
        public string[] weather;  // 空=不限
        public int pulls;
        public float power;
        public float runOut;
        public float[] rest;
        public float[] run;
        public float bite;
        public bool legend;
        public bool needLamp;
        // shape 只是程序生成用，Unity 换成 P2 模型，不需要
    }

    // ─────── 饵定义 ───────
    [Serializable]
    public class BaitDef
    {
        public string id;
        public string zh;
        public int price;
        public int pack;    // 一包几个（面团 = 0 表示无限免费）
    }

    // ─────── 商店货架 ───────
    [Serializable]
    public class ShopItem
    {
        public string id;
        public string kind;   // lineLen / lineStr / lamp / float / bait
        public string bait;   // kind==bait 时有效
        public int price;
    }

    /// <summary>《钓渊》全部数值</summary>
    public static class Defs
    {
        // ── 时段 ──
        public static readonly string[] TIMES = { "morning", "noon", "dusk", "night" };
        public const float TIME_LEN = 60f;
        public static readonly string[] WEATHERS = { "sun", "rain", "thunder", "fog" };
        public const int THUNDER_EVERY = 4;

        // ── 线 ──
        public static readonly float[] LINE_LEN  = { 10f, 30f, 60f, 120f };
        public static readonly int[]   LINE_LEN_PRICE = { 0, 40, 130, 320 };
        public static readonly float[] LINE_STR  = { 1.0f, 1.35f, 1.8f, 2.4f };
        public static readonly int[]   LINE_STR_PRICE = { 0, 60, 170, 340 };

        // ── 饵 ──
        public static readonly Dictionary<string, BaitDef> BAITS = new()
        {
            { "dough",   new BaitDef { id="dough",   zh="面团",   price=0,  pack=0 } },
            { "shrimp",  new BaitDef { id="shrimp",  zh="虾",     price=8,  pack=5 } },
            { "glow",    new BaitDef { id="glow",    zh="萤石饵", price=20, pack=5 } },
            { "sweet",   new BaitDef { id="sweet",   zh="香饵",   price=15, pack=5 } },
            { "thunder", new BaitDef { id="thunder", zh="雷饵",   price=60, pack=3 } },
            { "moon",    new BaitDef { id="moon",    zh="月光饵", price=80, pack=3 } },
        };
        public static readonly string[] BAIT_ORDER = { "dough", "shrimp", "glow", "sweet", "thunder", "moon" };

        // ── 商店货架 ──
        public static readonly ShopItem[] SHOP =
        {
            new() { id="len",     kind="lineLen" },
            new() { id="str",     kind="lineStr" },
            new() { id="lamp",    kind="lamp",    price=120 },
            new() { id="float",   kind="float",   price=90 },
            new() { id="shrimp",  kind="bait",    bait="shrimp" },
            new() { id="sweet",   kind="bait",    bait="sweet" },
            new() { id="glow",    kind="bait",    bait="glow" },
            new() { id="thunder", kind="bait",    bait="thunder" },
            new() { id="moon",    kind="bait",    bait="moon" },
        };

        // ── 节奏 ──
        public static class PACE
        {
            public const float sinkBase    = 4.0f;   // game.js: depth += (4 + 0.14*depth)*dt
            public const float sinkK       = 0.14f;    // 原型为 0.14（对应 tickRod 里 4 + 0.14*depth）
            public const float reelUp      = 2.2f;
            public const float biteRoll    = 1.0f;
            public const float biteChance  = 0.26f;
            public static readonly float[] approach = { 1.8f, 3.2f };
            public static readonly int[]   nibbles  = { 0, 2 };
            public static readonly float[] nibbleGap = { 0.8f, 1.6f };
            public const float missReturn  = 0.5f;
            public const float legendChance = 0.18f;
            public const float landing     = 1.3f;
            public const float showAuto    = 8f;
            public const int   roomMax     = 8;
            public const int   basketMax   = 16;
            public const float roomBonus   = 0.05f;
        }

        // ── 搏鱼 ──
        public static class FIGHT
        {
            public const float unit         = 0.24f;
            public const float pullCap      = 0.32f;
            public const float warn         = 0.4f;
            public const float restDecay    = 0.9f;
            public const float runDecay     = 0.5f;
            public const float pullTension  = 0.5f;
            public const float runRate      = 2.0f;
            public const float runPullTension = 1.6f;
            public const float holdK        = 0.22f;
            public const float giveRelief   = 3.0f;
            public const float giveOut      = 0.6f;
            public const float firstRest    = 1.4f;
            public const float breath       = 6.0f;
        }

        // ── 手势阈值 ──
        public static class TUNING
        {
            public const float pinchOn      = 0.02f;
            public const float pinchOff     = 0.035f;
            public const float grabBait     = 0.08f;
            public const float hookPull     = 0.05f;
            public const float retrievePull = 0.12f;
            public const float baitHome     = 0.14f;
            public const float releaseGrace = 0.3f;
            public const float pullDead     = 0.0006f;
            public const float grabFish     = 0.15f;
            public const float roomSlow     = 0.3f;
            public const float snap         = 0.2f;
            public const float grabItem     = 0.09f;
            public const float pageDrag     = 0.07f;
            public const float lostFreeze   = 0.2f;
            public const float lostPrompt   = 2.5f;
            public const float headClear    = 0.5f;
        }

        // ── 鱼表 ──
        public static readonly FishDef[] FISH = new[]
        {
            // ── 浅水 0~10 m（6 种）──
            new FishDef { id="bellcarp",  zh="铃铛鲫",   en="Bellfin Carp",         layer="shallow", d=new[]{0f,10f},   rarity=1, len=new[]{14f,30f},  price=3,
                baits=new(){{"dough",3},{"shrimp",1}}, times=new string[0], weather=new string[0],
                pulls=8,  power=0.35f, runOut=0.3f,  rest=new[]{1.8f,3.0f}, run=new[]{0.9f,1.4f},  bite=1.5f },
            new FishDef { id="candy",     zh="糖纸鱼",   en="Candywrap Minnow",      layer="shallow", d=new[]{0f,8f},    rarity=1, len=new[]{8f,16f},   price=4,
                baits=new(){{"dough",2},{"shrimp",2},{"sweet",2}}, times=new[]{"morning","noon"}, weather=new string[0],
                pulls=7,  power=0.3f,  runOut=0.36f, rest=new[]{1.6f,2.6f}, run=new[]{0.8f,1.2f},  bite=1.5f },
            new FishDef { id="willow",    zh="柳叶鲦",   en="Willowleaf Dace",       layer="shallow", d=new[]{2f,10f},   rarity=1, len=new[]{12f,24f},  price=3,
                baits=new(){{"dough",3},{"shrimp",1}}, times=new string[0], weather=new string[0],
                pulls=8,  power=0.35f, runOut=0.36f, rest=new[]{1.6f,2.8f}, run=new[]{0.9f,1.4f},  bite=1.5f },
            new FishDef { id="kiteray",   zh="纸鸢鳐",   en="Kite Ray",              layer="shallow", d=new[]{3f,10f},   rarity=2, len=new[]{30f,60f},  price=9,
                baits=new(){{"shrimp",3}}, times=new[]{"noon"}, weather=new[]{"sun"},
                pulls=10, power=0.45f, runOut=0.36f, rest=new[]{1.8f,2.8f}, run=new[]{1.0f,1.6f},  bite=1.5f },
            new FishDef { id="raindrop",  zh="雨点鲈",   en="Raindrop Perch",        layer="shallow", d=new[]{0f,10f},   rarity=2, len=new[]{18f,36f},  price=8,
                baits=new(){{"dough",2},{"shrimp",2},{"sweet",1}}, times=new string[0], weather=new[]{"rain","thunder"},
                pulls=9,  power=0.4f,  runOut=0.36f, rest=new[]{1.8f,2.8f}, run=new[]{1.0f,1.5f},  bite=1.5f },
            new FishDef { id="dawnstar",  zh="晨星鳟",   en="Dawnstar Trout",        layer="shallow", d=new[]{4f,10f},   rarity=3, len=new[]{30f,52f},  price=18,
                baits=new(){{"sweet",3},{"shrimp",1}}, times=new[]{"morning"}, weather=new string[0],
                pulls=11, power=0.5f,  runOut=0.42f, rest=new[]{1.6f,2.6f}, run=new[]{1.1f,1.7f},  bite=1.5f },

            // ── 中层 10~30 m（6 种）──
            new FishDef { id="copper",    zh="铜鳞鲤",   en="Copperscale Carp",      layer="mid",     d=new[]{10f,30f},  rarity=1, len=new[]{30f,60f},  price=10,
                baits=new(){{"dough",2},{"shrimp",2}}, times=new string[0], weather=new string[0],
                pulls=10, power=0.5f,  runOut=0.36f, rest=new[]{1.8f,2.8f}, run=new[]{1.0f,1.6f},  bite=1.5f },
            new FishDef { id="fantail",   zh="扇尾鲷",   en="Fantail Bream",         layer="mid",     d=new[]{10f,26f},  rarity=2, len=new[]{24f,44f},  price=14,
                baits=new(){{"shrimp",3}}, times=new[]{"noon","dusk"}, weather=new string[0],
                pulls=10, power=0.5f,  runOut=0.42f, rest=new[]{1.6f,2.6f}, run=new[]{1.0f,1.6f},  bite=1.5f },
            new FishDef { id="mistveil",  zh="雾纱鱼",   en="Mistveil",              layer="mid",     d=new[]{12f,30f},  rarity=3, len=new[]{30f,50f},  price=26,
                baits=new(){{"dough",1},{"sweet",2},{"shrimp",1}}, times=new string[0], weather=new[]{"fog"},
                pulls=11, power=0.55f, runOut=0.42f, rest=new[]{1.6f,2.6f}, run=new[]{1.1f,1.7f},  bite=1.5f },
            new FishDef { id="amber",     zh="琥珀鳗",   en="Amber Eel",             layer="mid",     d=new[]{14f,30f},  rarity=2, len=new[]{50f,90f},  price=16,
                baits=new(){{"sweet",3},{"shrimp",1}}, times=new[]{"dusk","night"}, weather=new string[0],
                pulls=12, power=0.6f,  runOut=0.48f, rest=new[]{1.6f,2.4f}, run=new[]{1.2f,1.8f},  bite=1.5f },
            new FishDef { id="glowmack",  zh="萤石鲭",   en="Glowstone Mackerel",    layer="mid",     d=new[]{10f,30f},  rarity=2, len=new[]{26f,46f},  price=15,
                baits=new(){{"glow",3}}, times=new[]{"night"}, weather=new string[0],
                pulls=10, power=0.5f,  runOut=0.42f, rest=new[]{1.6f,2.6f}, run=new[]{1.0f,1.6f},  bite=1.5f },
            new FishDef { id="sunpuff",   zh="晚霞鲀",   en="Sunset Puffer",         layer="mid",     d=new[]{10f,24f},  rarity=3, len=new[]{20f,34f},  price=28,
                baits=new(){{"shrimp",2},{"sweet",2}}, times=new[]{"dusk"}, weather=new string[0],
                pulls=10, power=0.5f,  runOut=0.36f, rest=new[]{1.8f,2.8f}, run=new[]{1.0f,1.5f},  bite=1.5f },

            // ── 深层 30~60 m（5 种）──
            new FishDef { id="starcod",   zh="星斑鳕",   en="Starspeckle Cod",       layer="deep",    d=new[]{30f,60f},  rarity=2, len=new[]{40f,80f},  price=30,
                baits=new(){{"shrimp",3},{"dough",1}}, times=new string[0], weather=new string[0],
                pulls=12, power=0.75f, runOut=0.48f, rest=new[]{1.6f,2.6f}, run=new[]{1.1f,1.8f},  bite=1.5f },
            new FishDef { id="glasswing", zh="琉璃翼鱼", en="Glasswing",             layer="deep",    d=new[]{30f,56f},  rarity=3, len=new[]{30f,54f},  price=44,
                baits=new(){{"glow",2},{"sweet",2}}, times=new string[0], weather=new string[0],
                pulls=12, power=0.8f,  runOut=0.54f, rest=new[]{1.6f,2.4f}, run=new[]{1.1f,1.8f},  bite=1.5f },
            new FishDef { id="wick",      zh="灯芯鱼",   en="Wickfish",              layer="deep",    d=new[]{34f,60f},  rarity=3, len=new[]{24f,40f},  price=46,
                baits=new(){{"glow",3}}, times=new[]{"night","dusk"}, weather=new string[0],
                pulls=11, power=0.75f, runOut=0.48f, rest=new[]{1.6f,2.6f}, run=new[]{1.1f,1.7f},  bite=1.5f },
            new FishDef { id="storm",     zh="雷纹鲈",   en="Stormstripe Bass",      layer="deep",    d=new[]{30f,60f},  rarity=3, len=new[]{44f,76f},  price=52,
                baits=new(){{"thunder",3},{"shrimp",1}}, times=new string[0], weather=new[]{"rain","thunder"},
                pulls=13, power=0.9f,  runOut=0.54f, rest=new[]{1.5f,2.4f}, run=new[]{1.2f,1.9f},  bite=1.4f },
            new FishDef { id="nightray",  zh="夜纱鳐",   en="Nightveil Ray",         layer="deep",    d=new[]{36f,60f},  rarity=4, len=new[]{60f,110f}, price=80,
                baits=new(){{"moon",3},{"glow",1}}, times=new[]{"night"}, weather=new string[0],
                pulls=14, power=0.95f, runOut=0.6f,  rest=new[]{1.5f,2.4f}, run=new[]{1.3f,2.0f},  bite=1.2f },

            // ── 深渊 60 m 以下（3 种）──
            new FishDef { id="galaxy",    zh="星河龙鱼", en="Galaxy Arowana",        layer="abyss",   d=new[]{60f,120f}, rarity=3, len=new[]{70f,120f}, price=90,
                baits=new(){{"glow",2},{"shrimp",2}}, times=new string[0], weather=new string[0],
                pulls=14, power=1.05f, runOut=0.6f,  rest=new[]{1.5f,2.4f}, run=new[]{1.2f,1.9f},  bite=1.4f },
            new FishDef { id="oldbell",   zh="古钟鱼",   en="Old Bellfish",          layer="abyss",   d=new[]{70f,120f}, rarity=4, len=new[]{50f,90f},  price=120,
                baits=new(){{"sweet",2},{"moon",2}}, times=new string[0], weather=new string[0],
                pulls=14, power=1.1f,  runOut=0.6f,  rest=new[]{1.6f,2.4f}, run=new[]{1.2f,1.9f},  bite=1.2f },
            new FishDef { id="coralcrown",zh="珊瑚冠鱼", en="Coral Crown",           layer="abyss",   d=new[]{64f,120f}, rarity=4, len=new[]{40f,70f},  price=130,
                baits=new(){{"sweet",3},{"glow",1}}, times=new[]{"night","dusk"}, weather=new string[0],
                pulls=14, power=1.1f,  runOut=0.6f,  rest=new[]{1.5f,2.4f}, run=new[]{1.2f,1.9f},  bite=1.2f },

            // ── 传说巨兽（3 条）──
            new FishDef { id="thundereel",zh="雷鳗",     en="Thunder Eel",           layer="deep",    d=new[]{35f,60f},  rarity=5, len=new[]{320f,420f},price=0,  legend=true,
                baits=new(){{"thunder",1}}, times=new string[0], weather=new[]{"thunder"},
                pulls=35, power=1.55f, runOut=0.72f, rest=new[]{1.4f,2.0f}, run=new[]{1.8f,2.6f},  bite=1.2f },
            new FishDef { id="moonwhale", zh="月鲸",     en="Moon Whale",            layer="abyss",   d=new[]{70f,120f}, rarity=5, len=new[]{900f,1200f},price=0, legend=true,
                baits=new(){{"moon",1}}, times=new[]{"night"}, weather=new[]{"sun","fog"},
                pulls=35, power=1.7f,  runOut=0.66f, rest=new[]{1.5f,2.2f}, run=new[]{1.9f,2.7f},  bite=1.2f },
            new FishDef { id="lantern",   zh="灯笼巨鮟", en="Great Lantern Angler",  layer="abyss",   d=new[]{70f,120f}, rarity=5, len=new[]{260f,340f}, price=0, legend=true, needLamp=true,
                baits=new(){{"glow",1},{"shrimp",1},{"sweet",1},{"moon",1}}, times=new[]{"night"}, weather=new string[0],
                pulls=35, power=1.65f, runOut=0.66f, rest=new[]{1.5f,2.2f}, run=new[]{1.8f,2.6f},  bite=1.2f },
        };

        // 按 id 查鱼
        static Dictionary<string, FishDef> _fishById;
        public static Dictionary<string, FishDef> FISH_BY_ID
        {
            get
            {
                if (_fishById == null)
                {
                    _fishById = new Dictionary<string, FishDef>();
                    foreach (var f in FISH) _fishById[f.id] = f;
                }
                return _fishById;
            }
        }

        public static readonly string[] LEGENDS = { "thundereel", "moonwhale", "lantern" };

        // ── 鱼的显示尺寸 ──
        /// 出水时展示用（m）
        public static float ShowSize(FishDef fish, float lenCm)
        {
            if (!fish.legend) return lenCm / 100f;
            switch (fish.id)
            {
                case "thundereel": return 2.8f;
                case "moonwhale":  return 3.0f;
                case "lantern":    return 1.9f;
                default:           return lenCm / 100f;
            }
        }
        /// 放进房间后的尺寸（m）
        public static float RoomSize(FishDef fish, float lenCm)
        {
            if (!fish.legend) return lenCm / 100f;
            switch (fish.id)
            {
                case "thundereel": return 1.25f;   // 11-28 用户：大鱼别贴在脸前 → 养在屋里时小一号（出场展示仍是大的）
                case "moonwhale":  return 1.35f;
                case "lantern":    return 0.9f;
                default:           return lenCm / 100f;
            }
        }

        // ── 发光判断（用 shape.glow 的替代） ──
        static readonly HashSet<string> GlowFish = new()
        {
            "glowmack","starcod","glasswing","wick","storm","nightray","galaxy","oldbell","coralcrown","thundereel","moonwhale","lantern"
        };
        public static bool HasGlow(FishDef f) => GlowFish.Contains(f.id);
    }
}
