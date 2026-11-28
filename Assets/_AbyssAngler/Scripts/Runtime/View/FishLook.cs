// 每条鱼的表现参数：会发光的颜色、展示 / 房间里的身长（和原型 defs.js 的 showSize / roomSize 一致）
using System.Collections.Generic;
using UnityEngine;

namespace AbyssAngler
{
    public static class FishLook
    {
        static readonly Dictionary<string, Color> glow = new()
        {
            ["glowmack"] = Hex(0x6affd0), ["starcod"] = Hex(0xa8c8ff), ["glasswing"] = Hex(0x8ae8ff), ["wick"] = Hex(0xffc060), ["storm"] = Hex(0x9ab8ff), ["nightray"] = Hex(0xb0b8ff),
            ["galaxy"] = Hex(0xc8a0ff), ["oldbell"] = Hex(0xffd88a), ["coralcrown"] = Hex(0xff9ab0), ["thundereel"] = Hex(0x8ab8ff), ["moonwhale"] = Hex(0xdce4ff), ["lantern"] = Hex(0xffb050),
        };
        public static Color Hex(int h) => new(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);
        public static Color? Glow(string id) => glow.TryGetValue(id, out var c) ? c : null;
        public static float ShowSize(FishDef f, float lenCm) => f.legend ? f.id switch { "thundereel" => 2.8f, "moonwhale" => 3.0f, _ => 1.9f } : lenCm / 100f;
        public static float RoomSize(FishDef f, float lenCm) => f.legend ? f.id switch { "thundereel" => 1.5f, "moonwhale" => 1.7f, _ => 1.0f } : lenCm / 100f;
    }
}
