// 池子的运行时表现：开场漫水成池、涟漪、拿着饵时的预计落点、浮漂、水下线与饵、来咬 / 搏斗的鱼影、常驻鱼影。移植自原型 pondView.js。
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace AbyssAngler
{
    public class PondView : MonoBehaviour
    {
        AAApp app; Game G => app.game; Interaction It => app.interaction;
        Transform pond, mask, water, wall, deep, floatT, stones, moss; Vector3 floatHome;
        readonly System.Collections.Generic.List<(Transform t, Vector3 p0, float delay)> shoreList = new();
        readonly List<(Transform t, float y, float delay)> stoneList = new();
        LineRenderer subLine; Transform bait; Material baitMat;
        public Vector3? lineEntry;          // 线入水点（世界坐标）；没下水 = null
        Vector4 aim; SignTag aimTag; string aimKey;
        static readonly int IdAim = Shader.PropertyToID("_AimPos");
        class Shadow { public FishActor a; public string id; public float r, y, ang, sp; }
        readonly List<Shadow> shadows = new(); string shadowKey;
        FishActor visitor; float visitorLen; Vector3 visitorFrom; float side, bob;
        Vector3 C => G.L.holeC; float R => G.L.holeR; float Wy => AALayout.PondC.y;

        public void Init(AAApp a)
        {
            app = a; pond = AA.Root("Pond").transform;
            mask = pond.Find("Mask"); water = pond.Find("Water"); wall = pond.Find("Wall"); deep = pond.Find("Deep"); floatT = pond.Find("Float"); stones = pond.Find("Stones");
            int i = 0; foreach (Transform s in stones) stoneList.Add((s, s.localPosition.y, 3f + (i++ % 12) * 0.13f));
            // 池边（卵石滩 / 青苔 / 卵石 / 草 / 芦苇 / 睡莲）：开场跟着水面和石头一起出来；封面阶段全藏（封面只放封面）
            var shore = pond.Find("Shore"); if (shore) { int g = 0; foreach (Transform t in shore) shoreList.Add((t, t.localPosition, t.name.StartsWith("Grass") || t.name.StartsWith("Reeds") ? 4.3f + (g++ % 8) * 0.12f : 0)); }
            var lo = AA.Node(pond, "SubLine"); subLine = lo.gameObject.AddComponent<LineRenderer>(); subLine.material = AA.Mat("line_under"); subLine.positionCount = 2; subLine.startWidth = subLine.endWidth = 0.003f; subLine.useWorldSpace = true; subLine.enabled = false;
            bait = AA.Child(pond, "SubBait", PrimitiveType.Sphere, null, Vector3.zero, Vector3.one * 0.035f).transform; baitMat = new Material(AA.Mat("fish_shadow")); bait.GetComponent<MeshRenderer>().material = baitMat; baitMat.SetFloat("_SwimAmp", 0); bait.gameObject.SetActive(false);
            aimTag = SignTag.Wood(transform, "AimTag", 0.13f, 0.045f); aimTag.Show(false);
        }

        /// <summary>深度签 / 落点签上的层名</summary>
        public static string LayerName(float d) => Loc.T(d < 10 ? "浅水" : d < 30 ? "中层" : d < 60 ? "深层" : "深渊");

        public void Tick(float dt)
        {
            var ph = G.phase; float pt = G.phaseT;
            // 开场：1.2~3.6 s 水面漫开；3~4.6 s 石头一块块冒出来
            float open = 1, stoneT = 99;
            if (ph == "title") { open = 0; stoneT = 0; }
            else if (ph == "intro") { open = Mathf.Clamp01((pt - 1.2f) / 2.4f); open = 1 - (1 - open) * (1 - open); stoneT = pt; }
            float o = Mathf.Max(0.001f, open);
            mask.localScale = water.localScale = new Vector3(o, 1, o); wall.localScale = new Vector3(o, 1, o);
            deep.gameObject.SetActive(open > 0.01f); water.gameObject.SetActive(open > 0.01f); wall.gameObject.SetActive(open > 0.01f); mask.gameObject.SetActive(open > 0.01f);   // 池壁 / 遮罩也关（缩成 0.001 还是一根 1.4 m 高的线）
            foreach (var (t, p0, delay) in shoreList)
            {
                // 网格是按世界坐标建的（原点在世界原点）：绕池心缩放 = 位置 c + (p0 − c)·k、缩放 k
                string n = t.name; float k;
                if (n == "ShoreBed") k = open;                                                                     // 滩：跟水面一起漫开
                else if (n is "Moss" or "Pebbles") k = AA.Ease(Mathf.Clamp01((stoneT - 3.2f) / 1.2f));           // 青苔 / 卵石：跟石头一起冒出来
                else if (n is "LilyPads" or "Lotus") k = AA.Ease(Mathf.Clamp01((stoneT - (n == "Lotus" ? 4.6f : 3.8f)) / 0.9f));   // 睡莲：水面铺好以后漂出来，花最后开
                else k = AA.Ease(Mathf.Clamp01((stoneT - delay) / 0.9f));                                         // 草 / 芦苇：从根往上长
                t.gameObject.SetActive(k > 0.001f); if (k <= 0.001f) continue;
                var c = t.parent.InverseTransformPoint(pond.position);   // 池心（地面高度）在 Shore 坐标里的位置；头显里整个池子被对齐挪动过也照样对
                if (n.StartsWith("Grass") || n.StartsWith("Reeds")) { t.localPosition = p0 + new Vector3(0, c.y, 0) * (1 - k); t.localScale = new Vector3(1, k, 1); }
                else { t.localPosition = c + (p0 - c) * k; t.localScale = Vector3.one * k; }
            }
            foreach (var (t, y, delay) in stoneList) { float k = Mathf.Clamp01((stoneT - delay) / 0.5f); t.gameObject.SetActive(k > 0); t.localPosition = new Vector3(t.localPosition.x, y - (1 - k) * 0.12f, t.localPosition.z); }
            if (ph == "intro" && pt > 1.3f && pt < 3.6f && Random.value < dt * 10) RandomRipple(R * open, 0.6f);
            // 下雨
            if (ph == "play" && (G.weather == "rain" || G.weather == "thunder") && Random.value < dt * (G.weather == "thunder" ? 14 : 9)) RandomRipple(R, 0.35f);
            // 拿着饵：预计落点 + 深度签
            Hand h = null; foreach (var x in It.hands) if (x.state == "bait" && x.aim.HasValue) { h = x; break; }   // 不用 LINQ（每帧不分配）
            aim.w = AA.Damp(aim.w, h != null ? 1 : 0, 8, dt);
            if (h != null)
            {
                var a = h.aim.Value; aim.x = a.x; aim.y = a.z;
                float want = G.L.DepthAt(a.x, a.z), d = Mathf.Min(want, G.LineLen); bool sh = want > G.LineLen + 0.5f;
                string key = $"{Mathf.RoundToInt(d)}|{sh}|{Loc.IsEn}";
                if (key != aimKey) { aimKey = key; aimTag.Set(sh ? $"{(Loc.IsEn ? "Line too short" : "线不够长")} · {Mathf.RoundToInt(d)} m" : $"{LayerName(d)} · {Mathf.RoundToInt(d)} m", sh ? new Color(0.6f, 0.12f, 0.05f) : new Color(0.14f, 0.08f, 0.04f)); }
                aimTag.Show(true); aimTag.t.position = new Vector3(a.x, Wy + 0.09f, a.z); aimTag.FaceCam(app.cam);
            }
            else aimTag.Show(false);
            Shader.SetGlobalVector(IdAim, aim);
            SyncShadows(); TickShadows(dt, open); TickRig(dt);
        }
        void RandomRipple(float r, float s) { float a = Random.value * 6.28f, q = Mathf.Sqrt(Random.value) * r; app.ripples.Add(new Vector3(C.x + Mathf.Cos(a) * q, Wy, C.z + Mathf.Sin(a) * q), s); }

        // ── 常驻鱼影：这个时段 / 天气 / 亮度下会出现的种类（最多 14 条；夜里深层只看得见会发光的，除非有夜灯） ──
        int shadowInKey = int.MinValue;
        void SyncShadows()
        {
            bool night = app.Night > 0.5f;
            int inKey = System.HashCode.Combine(G.TimeName, G.weather, night, G.invLamp); if (inKey == shadowInKey) return; shadowInKey = inKey;   // 11-28：条件没变就不重算（原来每帧 LINQ + 拼字符串 → 每帧分配）
            var want = Defs.FISH.Where(f => !f.legend && (f.times.Length == 0 || f.times.Contains(G.TimeName)) && (f.weather.Length == 0 || f.weather.Contains(G.weather)) && !(night && f.d[0] >= 30 && FishLook.Glow(f.id) == null && !G.invLamp)).Select(f => f.id).Take(10).ToList();
            string key = string.Join(",", want); if (key == shadowKey) return; shadowKey = key;
            foreach (var s in shadows) s.a.Destroy(); shadows.Clear();
            for (int i = 0; i < want.Count; i++)
            {
                var f = Defs.FISH_BY_ID[want[i]]; var a = new FishActor(f.id, pond, true, FishLook.Glow(f.id), 2); a.SetSize(Mathf.Max(0.14f, (f.len[0] + f.len[1]) / 200f * 1.45f)); a.freq = 3.6f; a.amp = 1.0f;
                float d = (f.d[0] + Mathf.Min(f.d[1], 120)) / 2;
                shadows.Add(new Shadow { a = a, id = f.id, r = 0.15f + (i % 4) * 0.13f, y = Wy + Mathf.Max(AA.Vy(d) * 0.55f, -3.2f) + Mathf.Sin(i) * 0.15f, ang = i * 2.1f, sp = (0.15f + 0.1f * (i % 3)) * (i % 2 == 1 ? 1 : -1) });
            }
        }
        void TickShadows(float dt, float open)
        {
            foreach (var s in shadows)
            {
                s.ang += s.sp * dt; var p = new Vector3(C.x + Mathf.Cos(s.ang) * s.r, s.y + Mathf.Sin(Time.time * 0.4f + s.ang) * 0.05f, C.z + Mathf.Sin(s.ang) * s.r);
                s.a.root.position = p; s.a.root.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(s.ang), 0, Mathf.Cos(s.ang)) * Mathf.Sign(s.sp));
                s.a.Show(open > 0.5f && !(visitor != null && visitor.id == s.id)); s.a.Tick(dt);
            }
        }

        // ── 浮漂、水下线、饵、来咬 / 搏斗的鱼 ──
        void TickRig(float dt)
        {
            var Rd = G.rod; var F = Rd.fight; var v = Rd.visitor; var at = Rd.at; float t = Time.time;
            bool inW = at.HasValue && ((!string.IsNullOrEmpty(Rd.bait) && (Rd.state is "sinking" or "stopped" or "bite" or "fight" or "reeling")) || Rd.state == "fight");
            side = AA.Damp(side, F != null ? F.side * 0.12f : 0, 3, dt);
            var e = at ?? new Vector3(C.x, Wy, C.z - 0.3f);
            float by = Wy + AA.Vy(Rd.depth); if (F != null) by = Mathf.Lerp(Mathf.Max(Wy + AA.Vy(Rd.depth) * 0.45f, -2.2f), Wy - 0.3f, F.progress);
            float bx = e.x + side + (F != null && F.state == "run" ? Mathf.Sin(t * 9) * 0.04f : 0), bz = e.z + (F != null ? 0.12f * (1 - F.progress) : 0);
            float dip = 0;
            if (v != null && v.phase == "nibble") dip = Mathf.Max(0, Mathf.Sin((1 - v.t / 1.2f) * Mathf.PI * 3)) * 0.012f;
            if (Rd.state == "bite") dip = 0.03f + Mathf.Sin(t * 20) * 0.004f;
            if (F != null) dip = 0.025f + (F.state == "run" ? 0.015f : 0);
            bob += dt; floatT.gameObject.SetActive(inW);
            var fp = new Vector3(e.x + side * 0.4f, Wy - 0.002f - dip + Mathf.Sin(bob * 2.2f) * 0.002f, e.z);
            floatT.position = fp; floatT.rotation = Quaternion.Euler(F != null ? Mathf.Sin(t * 13) * 6 : 0, 0, side * 40);
            subLine.enabled = inW;
            if (inW) { subLine.SetPosition(0, fp + Vector3.down * 0.013f); subLine.SetPosition(1, new Vector3(bx, by + 0.03f, bz)); }
            bait.gameObject.SetActive(inW && F == null); bait.position = new Vector3(bx, by, bz);
            // 鱼
            string id = F != null ? F.fish.id : v?.fish.id;
            if (id != null && (visitor == null || visitor.id != id))
            {
                visitor?.Destroy(); var f = Defs.FISH_BY_ID[id]; visitor = new FishActor(id, pond, true, FishLook.Glow(id), 1);
                visitorLen = Mathf.Max(0.14f, f.legend ? id switch { "thundereel" => 2.2f, "moonwhale" => 2.6f, _ => 1.4f } : (f.len[0] + f.len[1]) / 200f); visitor.SetSize(visitorLen);
                visitorFrom = new Vector3(bx + 1.4f, by - 0.3f, bz + 1.0f); visitor.root.position = visitorFrom;
            }
            if (id == null && visitor != null) { visitor.Destroy(); visitor = null; }
            if (visitor != null)
            {
                Vector3 tg; visitor.freq = 6; visitor.amp = 1;
                var mouth = new Vector3(bx, by, bz);
                if (F != null) { tg = mouth + Vector3.left * (visitorLen * 0.45f); visitor.freq = F.state == "run" ? 16 : 5; visitor.amp = F.state == "run" ? 1.6f : 0.6f; }
                else if (v.phase == "approach") { float k = 1 - Mathf.Clamp01(v.t / 2.5f); tg = Vector3.Lerp(visitorFrom, mouth + Vector3.left * (visitorLen * 0.5f), k); }
                else { tg = mouth + Vector3.left * (visitorLen * 0.5f - (v.phase == "nibble" ? Mathf.Sin(t * 6) * 0.02f : 0.02f)); visitor.freq = 4; }
                var d = tg - visitor.root.position; visitor.root.position += d * Mathf.Min(1, dt * (F != null ? 6 : 2));
                visitor.Face(F != null ? Vector3.right : d.sqrMagnitude > 1e-4f ? new Vector3(d.x, 0, d.z) : visitor.root.forward, 3, dt); visitor.Tick(dt);
            }
            lineEntry = inW ? new Vector3(fp.x, Wy, fp.z) : null;
        }
    }
}
