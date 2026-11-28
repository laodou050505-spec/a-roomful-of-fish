// 特效：水花 / 水滴（一个粒子系统打点）、星星纸屑（新鱼）、铜钱弧线、雨丝、落水溅点。画风统一：平涂小圆点 / 小方片，不发光不拖尾。
using System.Collections.Generic;
using UnityEngine;

namespace AbyssAngler
{
    public class Fx : MonoBehaviour
    {
        AAApp app; ParticleSystem drops, confetti; Transform rain; ParticleSystem rainPs;
        class Coin { public Transform t; public Vector3 a, b; public float k, delay; }
        readonly List<Coin> coins = new(); Transform coinRoot;

        ParticleSystem Make(string n, string mat, float size, float life, float grav, int max)
        {
            var go = AA.Node(transform, n).gameObject; var ps = go.AddComponent<ParticleSystem>(); ps.Stop();
            var m = ps.main; m.startSize = size; m.startLifetime = life; m.gravityModifier = grav; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = max; m.playOnAwake = false; m.startSpeed = 0;
            var e = ps.emission; e.enabled = false; var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) }); col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.material = AA.Mat(mat); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        public void Init(AAApp a)
        {
            app = a; drops = Make("Drops", "fx_drop", 0.012f, 0.7f, 1f, 400); confetti = Make("Confetti", "fx_paper", 0.018f, 1.6f, 0.25f, 200);
            rainPs = Make("Rain", "fx_drop", 0.006f, 0.9f, 1f, 300); coinRoot = AA.Node(transform, "Coins");
            { var rr = rainPs.GetComponent<ParticleSystemRenderer>(); rr.renderMode = ParticleSystemRenderMode.Stretch; rr.velocityScale = 0.035f; rr.lengthScale = 1f; }   // 11-27：雨是细长的雨丝（原来是 5 mm 圆点，在头显透视里像灰尘）
        }

        void Emit(ParticleSystem ps, Vector3 p, Vector3 v, Color c, float size, float life) { var e = new ParticleSystem.EmitParams { position = p, velocity = v, startColor = c, startSize = size, startLifetime = life }; ps.Emit(e, 1); }
        static readonly Color Water = new(0.82f, 0.95f, 0.98f);

        public void Splash(Vector3 p, float k)
        {
            int n = Mathf.RoundToInt(26 * k);
            for (int i = 0; i < n; i++) { float a = Random.value * 6.28f, r = Random.Range(0.2f, 1f) * (0.5f + 0.4f * k); Emit(drops, p + Vector3.up * 0.01f, new Vector3(Mathf.Cos(a) * r, Random.Range(1.0f, 2.4f) * Mathf.Sqrt(k), Mathf.Sin(a) * r), Water, Random.Range(0.008f, 0.02f) * Mathf.Sqrt(k), Random.Range(0.5f, 0.9f)); }
        }
        public void Spray(Vector3 p, float k) { for (int i = 0; i < Mathf.RoundToInt(10 * k); i++) { float a = Random.value * 6.28f; Emit(drops, p, new Vector3(Mathf.Cos(a) * 0.35f, Random.Range(0.6f, 1.3f), Mathf.Sin(a) * 0.35f), Water, Random.Range(0.006f, 0.011f), 0.5f); } }
        public void Drop(Vector3 p, float size) => Emit(drops, p + Random.insideUnitSphere * size * 0.15f, new Vector3(0, -0.2f, 0), Water, Random.Range(0.005f, 0.01f), 0.6f);
        public void Sparkle(Vector3 p, float k)
        {
            var cols = new[] { new Color(0.95f, 0.75f, 0.3f), new Color(0.9f, 0.4f, 0.3f), new Color(0.4f, 0.7f, 0.75f), new Color(0.98f, 0.95f, 0.85f) };
            for (int i = 0; i < Mathf.RoundToInt(24 * k); i++) { var d = Random.insideUnitSphere; Emit(confetti, p + d * 0.1f, d * 0.7f + Vector3.up * 0.4f, cols[i % 4], Random.Range(0.01f, 0.022f), Random.Range(1f, 1.8f)); }
        }
        public void Coins(Vector3 from, Vector3 to, int n)
        {
            for (int i = 0; i < n; i++) { var o = AA.Child(coinRoot, "Coin", PrimitiveType.Cylinder, AA.Mat("coin"), Vector3.zero, new Vector3(0.022f, 0.0015f, 0.022f)); o.SetActive(false); coins.Add(new Coin { t = o.transform, a = from, b = to, delay = i * 0.09f }); }
        }
        public void Tick(float dt)
        {
            for (int i = coins.Count - 1; i >= 0; i--)
            {
                var c = coins[i]; c.delay -= dt; if (c.delay > 0) continue; c.t.gameObject.SetActive(true); c.k += dt / 0.6f;
                var p = Vector3.Lerp(c.a, c.b, c.k); p.y += Mathf.Sin(Mathf.Min(1, c.k) * Mathf.PI) * 0.18f; c.t.position = p; c.t.rotation = Quaternion.Euler(c.k * 500, 40, 0);
                if (c.k >= 1) { Destroy(c.t.gameObject); coins.RemoveAt(i); app.sfx.Play("coin", c.b); }
            }
            if (app.game.phase == "play" && (app.game.weather == "rain" || app.game.weather == "thunder"))
            {
                var pc = AALayout.PondC; float R = AALayout.PondR;
                for (int i = 0; i < Mathf.CeilToInt(dt * (app.game.weather == "thunder" ? 90 : 60)); i++) { float a = Random.value * 6.28f, q = Mathf.Sqrt(Random.value) * R; Emit(rainPs, new Vector3(pc.x + Mathf.Cos(a) * q, pc.y + 1.6f, pc.z + Mathf.Sin(a) * q), new Vector3(0.12f, -2.4f, 0), new Color(0.86f, 0.94f, 1f, 0.42f), 0.0022f, 0.66f); }   // 雨只下在池子上方一小片，不淋玩家
            }
        }
    }
}
