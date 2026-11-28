// 池面涟漪：最多 8 个同时存在（_Rip[i] = x, z, 开始时间, 强度）。浮漂在水里时每 2.2 秒自己起一圈（概念图里浮漂周围总有涟漪）。
using UnityEngine;

namespace AbyssAngler
{
    [ExecuteAlways]
    public class PondRipples : MonoBehaviour
    {
        public Transform floatMark;
        public float floatEvery = 2.2f;
        readonly Vector4[] rips = new Vector4[8];
        int next; float lastFloat = -99;
        static readonly int IdRip = Shader.PropertyToID("_Rip");

        public void Add(Vector3 p, float strength = 1) { rips[next++ % rips.Length] = new Vector4(p.x, p.z, AAGlobals.Now, strength); }
        /// 截图用：按固定时间 t 在浮漂处摆好三圈不同年龄的涟漪（编辑器里截图时时间是固定的）
        public void SeedAt(float t)
        {
            System.Array.Clear(rips, 0, rips.Length);
            if (floatMark) for (int i = 0; i < 3; i++) rips[i] = new Vector4(floatMark.position.x, floatMark.position.z, t - 0.3f - i * 0.75f, 0.9f);
            Shader.SetGlobalVectorArray(IdRip, rips);
        }

        void Update()
        {
            float t = AAGlobals.Now;
            if (floatMark && floatMark.gameObject.activeInHierarchy && t - lastFloat > floatEvery) { lastFloat = t; Add(floatMark.position, 0.9f); }
            Shader.SetGlobalVectorArray(IdRip, rips);
        }
    }
}
