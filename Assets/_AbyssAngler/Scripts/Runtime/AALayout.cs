// 场景布局：读 Resources/layout.json（由原型 ~/abyss-proto/tools/export_layout.mjs 导出，两边唯一的布局来源）。
// json 里是原型坐标（玩家面朝 -z）；这里统一 z 取反 → Unity 里玩家站原点、面朝 +z、右手 +x（左右不镜像）。
using System;
using UnityEngine;

namespace AbyssAngler
{
    [Serializable] public class AALayoutData
    {
        [Serializable] public class Pond { public float[] c; public float r, waterY, rimOuter; }
        [Serializable] public class Holder { public float[] @base, tip; }
        [Serializable] public class Box { public float[] c; public float w, d, h, r; }
        [Serializable] public class Counter { public float minX, maxX, minZ, maxZ, h; }
        [Serializable] public class Board { public float[] c; public float w, h; }
        [Serializable] public class Shelf { public float x, z0, dz; public float[] rows; public int cols; }
        public float headY; public Pond pond; public Holder holder; public Box baitBox, basket; public float[] toro;
        public Counter counter; public float[] cat, scale, jar, orderBox, book, globe, show, titleSign; public Board orderBoard; public Shelf shelf;
    }

    public static class AALayout
    {
        static AALayoutData data;
        public static AALayoutData D
        {
            get
            {
                if (data == null) { var t = Resources.Load<TextAsset>("layout"); data = JsonUtility.FromJson<AALayoutData>(t.text); }
                return data;
            }
        }
        public static void Reload() => data = null;
        /// 原型坐标 → Unity（z 取反）
        public static Vector3 V(float[] a) => new(a[0], a.Length > 1 ? a[1] : 0, -(a.Length > 2 ? a[2] : 0));
        public static Vector3 PondC => V(D.pond.c) + new Vector3(0, D.pond.waterY, 0);
        public static float PondR => D.pond.r;
        /// 柜台在 Unity 里的范围（z 取反后 min / max 互换）
        public static (float minX, float maxX, float minZ, float maxZ, float h) Counter => (D.counter.minX, D.counter.maxX, -D.counter.maxZ, -D.counter.minZ, D.counter.h);
    }
}
