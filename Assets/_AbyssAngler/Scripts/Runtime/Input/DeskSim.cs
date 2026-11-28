// 编辑器模拟手（没有头显时）：输出和真手一样的 HandFrame。移植自原型 input/desktop.js。
//   鼠标光标 = 这只手；手自动停在光标下够得着（≤ 0.85 m）的东西那里，够不着停在 0.5 m 处
//   左键按住 = 捏；捏着时移动鼠标 = 手跟着移动（拉线：捏住后往下 / 往回拖）；滚轮 = 手的远近
//   R = 抽竿一次（捏住 → 往回拉 16 cm → 送回去）；Tab = 换手；G = 模拟手跟丢；右键拖 = 转头；WASD = 走动（≤ 1 m）
// 自动测试：给 scripted 赋值就绕过鼠标。
using UnityEngine;
using UnityEngine.InputSystem;

namespace AbyssAngler
{
    public class DeskSim : MonoBehaviour
    {
        public Camera cam; public AAApp app;
        public float yaw, pitch = -0.38f;
        public string active = "right";
        public bool hidden;
        public HandFrame? scripted;
        public Vector3 body = new(0, 1.6f, 0);
        const float Reach = 0.75f;   // 11-28：鼠标够取距离 = 真人从眼睛到手能伸到的距离（原 0.85 比真人远，电脑上够得着、头显里够不着）；更远的东西靠“看着它捏”（手到 0.42 m 内）
        float carry = 0.5f, autoT = -1; Vector3 autoFrom; Vector2 lastMouse; bool wasPinch;
        Vector3 handL = new(-0.2f, 1.1f, 0.2f), handR = new(0.2f, 1.1f, 0.2f);

        Game G => app.game;
        Vector3 Fwd => new(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
        Vector3 Rgt => new(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));

        Ray CursorRay() { var m = Mouse.current; var p = m != null ? m.position.ReadValue() : new Vector2(Screen.width / 2f, Screen.height / 2f); return cam.ScreenPointToRay(p); }

        /// <summary>光标下够得着的东西有多远（按逻辑数据里的可捏物体算）</summary>
        float PickDist(Ray r)
        {
            var L = G.L; float best = float.MaxValue;
            void Test(Vector3 p, float tol) { float t = Vector3.Dot(p - r.origin, r.direction); if (t > 0.1f && Vector3.Distance(r.origin + r.direction * t, p) < tol && t < best) best = t; }
            if (G.phase == "title") Test(L.titleSign, 0.15f);
            Test(L.globe, 0.06f);
            for (int i = 0; i < Defs.BAIT_ORDER.Length; i++) Test(L.BaitSlot(i), 0.035f);
            var h = active == "right" ? app.interaction.right : app.interaction.left;
            if (h.state == "bait" && r.direction.y < 0) { float t = (L.headY - 0.5f - r.origin.y) / r.direction.y; if (t > 0.2f && t < best) best = t; }   // 拿着饵：手停在池子上方，方便瞄
            if (G.rod.state == "show") Test(G.ShowPos(), 0.15f);
            Test(L.basket.c, 0.16f); Test(L.scalePan, 0.1f); Test(L.orderBox, 0.12f); Test(L.book, 0.12f);
            for (int i = 0; i < Defs.SHOP.Length; i++) Test(L.ShelfSlot(i), 0.05f);
            foreach (var u in G.room) Test(G.fishes[u].swim.pos, 0.12f);
            if (G.phase == "dayEnd") Test(L.show, 0.25f);
            if (G.phase == "title") { Test(L.menuSettings, 0.06f); Test(L.menuQuit, 0.06f); if (app.interaction.menuSettings) Test(L.menuLang, 0.06f); }
            if (G.phase is "play" or "dayEnd")
            {
                Test(L.CatTouch, 0.1f);   // 猫掌柜 + 它的三张短冊（以前漏了：鼠标点短冊手伸不过去，像是“退出”坏了）
                if (app.interaction.menuCat) for (int i = 0; i < 3; i++) Test(L.CatMenu(i), 0.06f);
                Test(L.BoardClock, 0.06f); Test(L.TeruBody, 0.07f); Test(L.showSign, 0.12f);
            }
            return best;
        }

        public HandFrame Read(float dt)
        {
            if (MRRig.XRMode) return new HandFrame();   // 头显里绝不碰相机（《摘星》真机视角锁死就是桌面模拟每帧改了相机）
            var kb = Keyboard.current; var ms = Mouse.current;
            if (kb != null)
            {
                var mv = Vector3.zero;
                if (kb.wKey.isPressed) mv += Fwd; if (kb.sKey.isPressed) mv -= Fwd; if (kb.dKey.isPressed) mv += Rgt; if (kb.aKey.isPressed) mv -= Rgt;
                body += mv * (0.8f * dt); var o = new Vector2(body.x, body.z); if (o.magnitude > 1) { o = o.normalized; body.x = o.x; body.z = o.y; }
                if (kb.tabKey.wasPressedThisFrame) active = active == "right" ? "left" : "right";
                if (kb.gKey.wasPressedThisFrame) hidden = !hidden;
                if (kb.rKey.wasPressedThisFrame && autoT < 0) { autoT = 0; autoFrom = active == "right" ? handR : handL; }
            }
            if (ms != null)
            {
                var p = ms.position.ReadValue();
                if (ms.rightButton.isPressed) { var d = p - lastMouse; yaw += d.x * 0.004f; pitch = Mathf.Clamp(pitch + d.y * 0.004f, -1.3f, 1f); }
                lastMouse = p; carry = Mathf.Clamp(carry + ms.scroll.ReadValue().y * 0.0005f, 0.2f, 0.85f);
            }
            cam.transform.SetPositionAndRotation(body, Quaternion.Euler(-pitch * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 0));
            if (scripted.HasValue) { var s = scripted.Value; s.hasHead = true; s.headPos = body; return s; }

            ref Vector3 act = ref (active == "right" ? ref handR : ref handL);
            bool lmb = ms != null && ms.leftButton.isPressed;
            bool pinchNow;
            if (autoT >= 0)
            {
                // 0~0.1 s 捏住，0.1~0.4 s 往回拉，0.4~0.6 s 送回，松开
                autoT += dt; var back = (body + Vector3.down * 0.3f - autoFrom).normalized;
                float k = autoT < 0.1f ? 0 : autoT < 0.4f ? Mathf.SmoothStep(0, 1, (autoT - 0.1f) / 0.3f) : 1 - Mathf.SmoothStep(0, 1, (autoT - 0.4f) / 0.2f);
                act = autoFrom + (back + Vector3.up * 0.3f).normalized * (0.16f * k); pinchNow = autoT < 0.6f; if (autoT > 0.65f) autoT = -1;
            }
            else
            {
                var ray = CursorRay(); float dist;
                if (lmb && wasPinch) dist = carry;
                else { float pd = PickDist(ray); dist = pd <= Reach ? Mathf.Max(0.2f, pd) : 0.5f; carry = Mathf.Clamp(dist, 0.25f, 0.85f); }
                act = Vector3.Lerp(act, ray.origin + ray.direction * dist, Mathf.Min(1, dt * 25)); pinchNow = lmb;
            }
            wasPinch = pinchNow;
            ref Vector3 other = ref (active == "right" ? ref handL : ref handR);
            other = body + Rgt * (active == "right" ? -0.22f : 0.22f) + Vector3.down * 0.5f + Fwd * 0.2f;
            var f = new HandFrame { hasHead = true, headPos = body };
            var ha = new HandIn { present = !hidden, pinch = pinchNow && !hidden, pos = act }; var ho = new HandIn { present = !hidden, pinch = false, pos = other };
            if (active == "right") { f.right = ha; f.left = ho; } else { f.left = ha; f.right = ho; }
            f.hasGaze = true; f.gazeDir = cam.transform.forward;   // 编辑器里视线 = 镜头朝向（右键拖动看哪就是看哪）
            return f;
        }
    }
}
