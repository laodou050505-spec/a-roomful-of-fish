// 暖帘随风摆（11-26 用户：暖帘应该是布，要会动）。
//   顶上包着挂杆的袖套钉死不动，越往下摆幅越大（权重 = 离杆的距离^1.5）；
//   风 = 一股慢慢起落的阵风（往外鼓）+ 两道从上往下传的波（布面起伏）+ 一点横向扭；每条帘子相位不同，各摆各的。
//   布不会被拉长：往外摆多少，下摆就跟着往上收一点（圆弧近似）。
//   手伸进帘子里会把布推开（只推正面，推多远看手离布多近），手拿开后慢慢落回去。
//   网格每帧在 CPU 上改（4 条 × 约 500 个顶点），法线跟着重算，明暗会随褶子走。
using UnityEngine;

namespace AbyssAngler
{
    [RequireComponent(typeof(MeshFilter))]
    public class ClothSway : MonoBehaviour
    {
        public float height = 0.2f, phase, amp = 0.028f;
        Mesh mesh; Vector3[] baseV, cur; float[] wgt; float push, pushZ;
        AAApp app;

        void Awake()
        {
            var mf = GetComponent<MeshFilter>(); mesh = Instantiate(mf.sharedMesh); mesh.name = mf.sharedMesh.name + "_live"; mesh.MarkDynamic(); mf.sharedMesh = mesh;
            baseV = mesh.vertices; cur = new Vector3[baseV.Length]; wgt = new float[baseV.Length];
            for (int i = 0; i < baseV.Length; i++) { var p = baseV[i]; wgt[i] = p.x > 0 && p.y < 0 ? Mathf.Pow(Mathf.Clamp01(-p.y / height), 1.5f) : 0; }
            var b = mesh.bounds; b.Expand(new Vector3(0.12f, 0.04f, 0.04f)); mesh.bounds = b;   // 摆出去也不被视锥裁掉
        }

        void LateUpdate()
        {
            if (!app) app = FindAnyObjectByType<AAApp>();
            float t = Time.time;
            float gust = 0.35f + 0.65f * Mathf.PerlinNoise(t * 0.23f + phase, phase * 3.1f);                       // 阵风：0.35~1，慢慢起落
            // 手：离帘子正面多近 → 往里推（只看帘子范围内的手）
            float want = 0, wantZ = 0;
            if (app != null && app.interaction != null)
                foreach (var h in app.interaction.hands)
                {
                    if (!h.present) continue; var lp = transform.InverseTransformPoint(h.pos);
                    if (lp.y > 0.01f || lp.y < -height - 0.03f || Mathf.Abs(lp.z) > 0.14f || lp.x < -0.05f || lp.x > 0.09f) continue;
                    float k = Mathf.Clamp01((0.09f - lp.x) / 0.09f); if (k > want) { want = k; wantZ = Mathf.Clamp(lp.z * 0.3f, -0.02f, 0.02f); }
                }
            push = Mathf.Lerp(push, want, 1 - Mathf.Exp(-Time.deltaTime * (want > push ? 14f : 2.5f))); pushZ = Mathf.Lerp(pushZ, wantZ, 1 - Mathf.Exp(-Time.deltaTime * 4f));
            for (int i = 0; i < baseV.Length; i++)
            {
                var p = baseV[i]; float w = wgt[i];
                if (w <= 0) { cur[i] = p; continue; }
                float d = -p.y;
                float wave = 0.45f * Mathf.Sin(t * 1.9f + phase - d * 11f + p.z * 9f) + 0.2f * Mathf.Sin(t * 3.3f + phase * 1.7f - d * 23f - p.z * 14f);
                float dx = amp * w * (gust * 0.9f + wave * (0.4f + 0.6f * gust)) - 0.09f * push * w;
                float dz = 0.006f * w * Mathf.Sin(t * 1.3f + phase * 2.1f) + pushZ * push * w;
                float dy = (dx * dx + dz * dz) / (2 * Mathf.Max(0.03f, d));                                       // 布长不变：摆出去下摆就往上收
                cur[i] = new Vector3(p.x + dx, p.y + dy, p.z + dz);
            }
            mesh.vertices = cur; mesh.RecalculateNormals();
        }
    }
}
