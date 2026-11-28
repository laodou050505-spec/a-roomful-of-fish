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
        /// <summary>扁平的鳐（11-28 用户：身体是扁的，注意朝向 —— 不是把肚皮 / 背竖着对着玩家）：所有姿势都平着、背朝上</summary>
        public static bool Flat(string id) => id is "kiteray" or "nightray";
        public static float ShowSize(FishDef f, float lenCm) => Defs.ShowSize(f, lenCm);
        public static float RoomSize(FishDef f, float lenCm) => Defs.RoomSize(f, lenCm);   // 和逻辑同一份（11-28：原来两处各写一遍，改了一处另一处没跟上）
    }
}
