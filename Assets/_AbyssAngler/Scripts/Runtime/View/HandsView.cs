// 编辑器里的虚拟手（真机上是透视画面里的真手，不画）：半透明手掌 + 四指 + 拇指，两种手型；当前手的捏合点一颗小白点。
using UnityEngine;

namespace AbyssAngler
{
    public class HandsView : MonoBehaviour
    {
        class H { public Transform root, thumb; public readonly Transform[] f = new Transform[4]; }
        AAApp app; H l, r; Transform tip;
        public void Init(AAApp a)
        {
            app = a; if (app.Headset) { enabled = false; return; }
            l = Build(-1); r = Build(1); tip = AA.Child(transform, "Tip", PrimitiveType.Sphere, AA.Mat("line_air"), Vector3.zero, Vector3.one * 0.01f).transform;
        }
        H Build(int s)
        {
            var h = new H { root = AA.Node(transform, s < 0 ? "HandL" : "HandR") }; var m = AA.Mat("hand_ghost");
            AA.Child(h.root, "Palm", PrimitiveType.Sphere, m, Vector3.zero, new Vector3(0.08f, 0.026f, 0.088f));
            float[,] bx = { { -0.028f, 0.04f }, { -0.009f, 0.044f }, { 0.01f, 0.043f }, { 0.027f, 0.038f } };
            for (int i = 0; i < 4; i++) { var f = AA.Node(h.root, "F" + i, new Vector3(bx[i, 0] * s, 0, bx[i, 1])); AA.Child(f, "Seg", PrimitiveType.Capsule, m, new Vector3(0, 0, 0.03f), new Vector3(0.015f, 0.03f, 0.015f), Quaternion.Euler(90, 0, 0)); h.f[i] = f; }
            h.thumb = AA.Node(h.root, "Thumb", new Vector3(0.04f * s, 0, 0)); AA.Child(h.thumb, "Seg", PrimitiveType.Capsule, m, new Vector3(0, 0, 0.025f), new Vector3(0.018f, 0.025f, 0.018f), Quaternion.Euler(90, 0, 0));
            return h;
        }
        void Pose(H h, HandIn hi, int s)
        {
            h.root.gameObject.SetActive(hi.present); if (!hi.present) return; float yaw = app.desk.yaw * Mathf.Rad2Deg;
            h.root.rotation = Quaternion.Euler(20, yaw, 0); h.root.position = hi.pos + Vector3.up * 0.03f - h.root.forward * 0.075f - h.root.right * 0.018f * s;
            float c = hi.pinch ? 1 : 0; for (int i = 0; i < 4; i++) h.f[i].localRotation = Quaternion.Euler((i == 0 ? 52 : 29 + i * 14) * c + 6, 0, 0); h.thumb.localRotation = Quaternion.Euler(0, -s * (17 + 32 * c), 0);
        }
        public void Tick()
        {
            if (l == null || !enabled) return; var f = app.frame; Pose(l, f.left, -1); Pose(r, f.right, 1);
            var act = app.desk.active == "left" ? f.left : f.right; tip.gameObject.SetActive(act.present); tip.position = act.pos;
        }
    }
}
