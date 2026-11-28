// 柔光粒子（11-28）：一张网格画很多颗正对玩家的柔光点（AA/Glow，叠加、透明度跟亮度走 → 透视上是亮光不是黑块）。
//   用在：雷鳗身边的火花、月鲸身上往上飘的月光点、灯笼巨鮟额前的灯、满堂祭的花火和天灯光晕。
//   每帧在 CPU 上把粒子摆成面片（几百颗以内很便宜），数组预先分配好，每帧不分配内存。
using UnityEngine;

namespace AbyssAngler
{
    public class GlowBits : MonoBehaviour
    {
        struct P { public Vector3 p, v; public Color c; public float size, life, age, grav, drag, twinkle; }
        P[] ps; int n; Mesh mesh; Vector3[] verts; Color[] cols; Camera cam;

        public static GlowBits Make(Transform parent, string name, Material mat, int max, Camera cam)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var g = go.AddComponent<GlowBits>(); g.cam = cam; g.ps = new P[max]; g.verts = new Vector3[max * 4]; g.cols = new Color[max * 4];
            var uv = new Vector2[max * 4]; var tri = new int[max * 6];
            for (int i = 0; i < max; i++)
            {
                uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(1, 0); uv[i * 4 + 2] = new Vector2(0, 1); uv[i * 4 + 3] = new Vector2(1, 1);
                int b = i * 4; tri[i * 6] = b; tri[i * 6 + 1] = b + 2; tri[i * 6 + 2] = b + 1; tri[i * 6 + 3] = b + 1; tri[i * 6 + 4] = b + 2; tri[i * 6 + 5] = b + 3;
            }
            g.mesh = new Mesh { name = name }; g.mesh.MarkDynamic(); g.mesh.vertices = g.verts; g.mesh.uv = uv; g.mesh.colors = g.cols; g.mesh.triangles = tri; g.mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 60);
            go.AddComponent<MeshFilter>().sharedMesh = g.mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return g;
        }

        /// <param name="twinkle">一闪一闪的频率（0 = 不闪）</param>
        public void Emit(Vector3 p, Vector3 v, Color c, float size, float life, float grav = 0, float drag = 0, float twinkle = 0)
        {
            if (ps == null || n >= ps.Length) return;
            ps[n++] = new P { p = p, v = v, c = c, size = size, life = life, grav = grav, drag = drag, twinkle = twinkle };
        }
        public int Count => n;

        void LateUpdate()
        {
            if (ps == null || mesh == null) return;   // 编辑器里播放中重新编译后数组会丢（真机不会）
            float dt = Time.deltaTime; var ct = cam ? cam.transform : null; if (!ct) return;
            Vector3 right = ct.right, up = ct.up;
            for (int i = 0; i < n; i++)
            {
                ref var q = ref ps[i]; q.age += dt;
                if (q.age >= q.life) { ps[i] = ps[--n]; i--; continue; }
                q.v += Vector3.down * q.grav * dt; q.v *= 1f / (1f + q.drag * dt); q.p += q.v * dt;
            }
            for (int i = 0; i < ps.Length; i++)
            {
                int b = i * 4;
                if (i >= n) { if (verts[b] != Vector3.zero || verts[b + 3] != Vector3.zero) { verts[b] = verts[b + 1] = verts[b + 2] = verts[b + 3] = Vector3.zero; } continue; }
                var q = ps[i]; float k = q.age / q.life, fade = Mathf.Clamp01(k * 8f) * (1 - k * k);
                if (q.twinkle > 0) fade *= 0.6f + 0.4f * Mathf.Sin(q.age * q.twinkle + i);
                float s = q.size * 0.5f; var rr = right * s; var uu = up * s;
                verts[b] = q.p - rr - uu; verts[b + 1] = q.p + rr - uu; verts[b + 2] = q.p - rr + uu; verts[b + 3] = q.p + rr + uu;
                var c = q.c; c.a *= fade; cols[b] = cols[b + 1] = cols[b + 2] = cols[b + 3] = c;
            }
            mesh.vertices = verts; mesh.colors = cols;
        }
    }
}
