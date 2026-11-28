// 对应原型 rng.js：mulberry32 可复现随机数
using System;

namespace AbyssAngler
{
    /// <summary>mulberry32 随机数，保证与 JS 版同种子同序列</summary>
    public class Rng
    {
        private uint a;

        public Rng(int seed = 1)
        {
            a = (uint)seed;
        }

        /// 返回 [0, 1)
        public float Next()
        {
            a = (a + 0x6d2b79f5u);
            uint t = a;
            t = Imul(t ^ (t >> 15), t | 1u);
            t ^= t + Imul(t ^ (t >> 7), t | 61u);
            return (float)((t ^ (t >> 14)) / 4294967296.0);
        }

        private static uint Imul(uint a, uint b)
        {
            // JS Math.imul = C unsigned 32-bit multiply (low 32 bits)
            return unchecked(a * b);
        }

        /// [lo, hi)
        public float Range(float lo, float hi) => lo + (hi - lo) * Next();

        /// [lo, hi] 整数
        public int Int(int lo, int hi) => lo + (int)(Next() * (hi - lo + 1));

        /// 从数组里随机取一个
        public T Pick<T>(T[] arr) => arr[(int)(Next() * arr.Length)];
    }
}
