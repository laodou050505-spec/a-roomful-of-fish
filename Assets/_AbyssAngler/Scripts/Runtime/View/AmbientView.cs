// 安静的生气（11-27 日式治愈）：萤火虫 —— 黄昏开始零星几只，入夜十来只，在池边、石灯笼、竿架附近慢慢飘，一明一暗地“呼吸”。
// 下雨 / 雷雨不出来，雾天少一半；手靠近会慢慢躲开。封面阶段不出现（封面只放封面）。出现 / 消失都是慢慢亮起 / 暗下去。
// 画法：AA/Glow 柔光点（叠加、透明度跟亮度走 → 头显透视上是亮光不是黑块），面片永远正对玩家。
using System.Collections.Generic;
using UnityEngine;

namespace AbyssAngler
{
    public class AmbientView : MonoBehaviour
    {
        readonly Color[] flyCols = new Color[4];
        AAApp app; Game G => app.game; Layout L => app.game.L;
        class Fly { public Transform t; public Mesh mesh; public Vector3 home, pos, vel; public float ph, speed, k, want, order; }
        readonly List<Fly> flies = new(); Material mat; float amount;
        const int N = 14;

        public void Init(AAApp a)
        {
            app = a; mat = new Material(AA.Mat("fx_glow")) { name = "firefly" };
            var rnd = new System.Random(77);
            float R() => (float)rnd.NextDouble();
            var pc = L.holeC; float pr = AALayout.PondR;
            for (int i = 0; i < N; i++)
            {
                Vector3 home;
                if (i < 9) { float an = (i / 9f) * Mathf.PI * 2 + R() * 0.5f, rr = pr + 0.08f + 0.35f * R(); home = new Vector3(pc.x + Mathf.Cos(an) * rr, 0.18f + 0.7f * R(), pc.z + Mathf.Sin(an) * rr); }   // 池边一圈
                else if (i < 12) { float an = R() * Mathf.PI * 2, rr = 0.28f + 0.18f * R(); home = L.toro + new Vector3(Mathf.Cos(an) * rr, 0.3f + 0.5f * R(), Mathf.Sin(an) * rr); }   // 石灯笼边（离灯笼 28 cm 以外）
                else home = new Vector3(pc.x + R() * 0.6f - 0.3f, 0.35f + 0.4f * R(), pc.z + R() * 0.6f - 0.3f);                   // 水面上方
                var go = new GameObject("Firefly"); go.transform.SetParent(transform, false);
                var m = new Mesh { name = "fly" }; float s = 0.5f;
                m.vertices = new[] { new Vector3(-s, -s, 0), new Vector3(s, -s, 0), new Vector3(-s, s, 0), new Vector3(s, s, 0) };
                m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) }; m.triangles = new[] { 0, 2, 1, 1, 2, 3 }; m.colors = new Color[4]; m.bounds = new Bounds(Vector3.zero, Vector3.one);
                go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
                go.transform.localScale = Vector3.one * (0.055f + 0.02f * R());   // 光晕直径（亮核只占中间一小点）
                flies.Add(new Fly { t = go.transform, mesh = m, home = home, pos = home, ph = R() * 20, speed = 0.6f + 0.6f * R(), order = R() });
                go.SetActive(false);
            }
        }

        // 光点中心离任何物件（布局里的障碍盒）至少 4.5 cm —— 比光晕半径大，光晕不会“插”进石灯笼 / 屋台里
        void PushOut(ref Vector3 p, ref Vector3 v)
        {
            const float pad = 0.045f;
            for (int k = 0; k < 3 && L.InsideObstacle(p, pad, out var o); k++)
            {
                float[] pen = { p.x - (o.minX - pad), (o.maxX + pad) - p.x, p.y - (o.minY - pad), (o.maxY + pad) - p.y, p.z - (o.minZ - pad), (o.maxZ + pad) - p.z };
                int best = 3; for (int i = 0; i < 6; i++) if (i != 2 && pen[i] < pen[best]) best = i;   // 不往下推（地板以下没地方去）
                switch (best) { case 0: p.x = o.minX - pad; v.x = Mathf.Min(v.x, 0); break; case 1: p.x = o.maxX + pad; v.x = Mathf.Max(v.x, 0); break; case 3: p.y = o.maxY + pad; v.y = Mathf.Max(v.y, 0); break; case 4: p.z = o.minZ - pad; v.z = Mathf.Min(v.z, 0); break; case 5: p.z = o.maxZ + pad; v.z = Mathf.Max(v.z, 0); break; }
            }
        }

        public void Tick(float dt)
        {
            bool play = G.phase is "play" or "dayEnd";
            float clock = app.ViewClock, dusk = Mathf.Clamp01((clock - 2.2f) / 0.7f);   // 2.2 傍晚开始、2.9 起全出来
            float weather = G.weather is "rain" or "thunder" ? 0 : G.weather == "fog" ? 0.5f : 1;
            float target = play ? dusk * weather : 0;
            amount = Mathf.MoveTowards(amount, target, dt * 0.25f);   // 慢慢多起来 / 少下去（约 4 秒）
            var cam = app.cam.transform; float t = Time.time;
            foreach (var f in flies)
            {
                f.want = f.order < amount ? 1 : 0; f.k = Mathf.MoveTowards(f.k, f.want, dt * 0.6f);
                if (f.k <= 0.001f) { if (f.t.gameObject.activeSelf) f.t.gameObject.SetActive(false); continue; }
                if (!f.t.gameObject.activeSelf) { f.t.gameObject.SetActive(true); f.pos = f.home; f.vel = Vector3.zero; }
                // 慢慢飘：绕着家打转 + 柔和的随机推力（不会走远）
                float a = t * 0.25f * f.speed + f.ph;
                var wander = new Vector3(Mathf.PerlinNoise(a, f.ph) - 0.5f, (Mathf.PerlinNoise(f.ph, a * 0.7f) - 0.5f) * 0.6f, Mathf.PerlinNoise(a + 9.1f, f.ph + 3.3f) - 0.5f) * 0.5f;
                var goal = f.home;
                if (app.fireflyLure.HasValue && Vector3.Distance(f.home, app.fireflyLure.Value) < 2.5f) { float oa = t * 0.6f * f.speed + f.ph * 3; goal = app.fireflyLure.Value + new Vector3(Mathf.Cos(oa), Mathf.Sin(oa * 0.7f) * 0.5f, Mathf.Sin(oa)) * (0.22f + 0.1f * f.order); }   // 11-28：灯笼巨鮟的灯把附近的萤火虫引过去绕着飞
                var acc = (goal + wander * (app.fireflyLure.HasValue ? 0.3f : 1) - f.pos) * 0.9f - f.vel * 1.2f;
                foreach (var h in app.interaction.hands) if (h.present) { var d = f.pos - h.pos; float dd = d.magnitude; if (dd < 0.2f && dd > 1e-4f) acc += d / dd * (0.2f - dd) * 6f; }   // 手靠近：躲开
                f.vel += acc * dt; f.vel = Vector3.ClampMagnitude(f.vel, app.fireflyLure.HasValue ? 0.35f : 0.12f); f.pos += f.vel * dt;
                if (f.pos.y < 0.08f) f.pos.y = 0.08f;
                PushOut(ref f.pos, ref f.vel);
                // 呼吸：亮 1~2 秒、暗一会儿，各只节奏不同
                float b = Mathf.Sin(t * (0.9f + 0.5f * f.speed) + f.ph); float glow = Mathf.Pow(Mathf.Clamp01(b * 0.5f + 0.55f), 2.2f) * f.k;
                var c = new Color(1, 1, 1, glow); for (int i = 0; i < 4; i++) flyCols[i] = c; f.mesh.colors = flyCols;   // 复用同一个数组（原来每只每帧 new，一直触发 GC）
                f.t.position = f.pos; f.t.rotation = Quaternion.LookRotation(f.pos - cam.position, Vector3.up);
            }
        }
    }
}
