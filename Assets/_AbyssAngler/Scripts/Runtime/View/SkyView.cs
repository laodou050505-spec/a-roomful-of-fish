using System.Linq;
// 天空一点点包裹真实房间：envelop（收集进度 0~1）→ 天花板先化开一块圆天窗、再往墙上退；时段 / 天气决定天色。
// 真机：AA/SkyWindow 画在房间盒子上（没化开的地方 alpha = 0 露出透视）；编辑器：透视替身的墙 / 天花板照样按 _AAEnv 化开。
// 金色横云（すやり霞）沿化开的边缘漂着，随圆天窗一起变大。
using System.Collections.Generic;
using UnityEngine;

namespace AbyssAngler
{
    public class SkyView : MonoBehaviour
    {
        // windowMats：天窗天花板一个材质、四面墙一个材质，都要更新（11-27 原来只更新了天花板，头显里墙上永远是早晨）
        AAApp app; AAGlobals glob; Material skyMat; readonly List<Material> windowMats = new(); float env, clockShown = 0.45f; readonly List<(Transform t, Vector3 dir, float len, float ph, Vector4 k)> gold = new(); GameObject dome, standIn;   // gold.k：离边缘的偏移 / 长短倍数 / 角度 / 出场先后（每条各不一样，不排成整齐的一圈）

        float wetS, fogS, stormS;
        /// <summary>自检截图用：天气立刻到位（平时是慢慢变的）</summary>
        static readonly int IdMoonK = Shader.PropertyToID("_AAMoonK"), IdClock = Shader.PropertyToID("_Clock"), IdWet = Shader.PropertyToID("_Wet"), IdFlash = Shader.PropertyToID("_Flash");
        public void Snap() { env = app.game.envelop; clockShown = app.Clock; glob.skyClock = clockShown; var w = app.game.weather; wetS = w is "rain" or "thunder" ? 1 : 0; fogS = w == "fog" ? 1 : 0; stormS = w == "thunder" ? 1 : 0; Shader.SetGlobalFloat("_AAFog", fogS); Shader.SetGlobalFloat("_AAStorm", stormS); Shader.SetGlobalFloat("_AAWet", wetS);   /* 11-28：边缘的云堤也跟着天气变（雨天不再是一道亮白的云） */ glob.skyWet = wetS; glob.BakeSkyNow(); }
        public bool HasWindow => windowMats.Count >= 2;   // 自检：头显天窗的材质拿到了没有（拿不到 = 头显里天空不会包裹）
        public void Init(AAApp a)
        {
            app = a; glob = FindFirstObjectByType<AAGlobals>(); standIn = AA.Root("RoomStandIn"); dome = AA.Root("Sky");
            if (dome) skyMat = dome.GetComponent<MeshRenderer>().material; var win = AA.Root("SkyWindow"); if (win) { var made = new Dictionary<Material, Material>(); foreach (var r in win.GetComponentsInChildren<MeshRenderer>(true)) { var src = r.sharedMaterial; if (!src) continue; if (!made.TryGetValue(src, out var inst)) { made[src] = inst = new Material(src); windowMats.Add(inst); } r.sharedMaterial = inst; } }   // 每种材质复制一份运行时用（不改资产文件），同材质的面共用
            bool hs = app.Headset; if (standIn) standIn.SetActive(!hs); if (dome) dome.SetActive(!hs); if (win) win.SetActive(hs);
            var gc = AA.Root("GoldClouds"); if (gc) gc.SetActive(false);   // 11-27：金色面片像筷子，改画在天空边缘里（AAEnv.hlsl aaEnvRim）
        }
        // ── 时段光（11-27 日式治愈：原来四个时段的池子 / 屋台一模一样，只有天在变）──
        // 主光（Sun）颜色 / 强度 / 仰角 + 环境光按时刻插值：晨 = 柔和偏暖的白、午 = 清亮、黄昏 = 低而暖的橙、夜 = 偏蓝的月光（灯笼成了主光）。
        // 头显里真实房间不会变暗，所以夜里只降到约六成，虚拟物件不会和房间格格不入。雨天整体压灰一点，雾天柔一点。
        Light sun; Quaternion sunBase; UnityEngine.Rendering.SphericalHarmonicsL2 shBase; bool shReady;
        static readonly (float t, Color c, float i, float elev, Color amb, float ai)[] Keys =
        {
            (0.0f, new Color(1.00f, 0.86f, 0.76f), 0.85f, 14, new Color(0.96f, 0.95f, 1.02f), 0.92f),   // 清晨
            (0.7f, new Color(1.00f, 0.93f, 0.84f), 1.00f, 28, new Color(1.00f, 0.98f, 1.00f), 1.00f),   // 上午
            (1.5f, new Color(1.00f, 0.97f, 0.92f), 1.08f, 52, new Color(1.00f, 1.00f, 1.00f), 1.02f),   // 午
            (2.2f, new Color(1.00f, 0.84f, 0.66f), 0.98f, 22, new Color(1.02f, 0.94f, 0.90f), 0.95f),   // 傍晚
            (2.6f, new Color(1.00f, 0.70f, 0.50f), 0.82f, 10, new Color(1.00f, 0.84f, 0.84f), 0.84f),   // 黄昏
            (3.1f, new Color(0.66f, 0.72f, 1.00f), 0.50f, 34, new Color(0.74f, 0.80f, 0.98f), 0.66f),   // 入夜
            (4.0f, new Color(0.62f, 0.70f, 1.00f), 0.46f, 40, new Color(0.70f, 0.77f, 0.98f), 0.62f),   // 深夜（月光）
        };
        void TickLight(float clock, float wet, float fog)
        {
            if (!sun) { var so = AA.Root("Sun"); if (so) { sun = so.GetComponent<Light>(); sunBase = so.transform.rotation; } if (!sun) return; }
            if (!shReady) { shBase = RenderSettings.ambientProbe; shReady = true; }   // AAApp.Awake 已经把锁定的环境光放进去了
            clock = Mathf.Clamp(clock, 0, 4); int k = 0; while (k < Keys.Length - 2 && clock > Keys[k + 1].t) k++;
            var A = Keys[k]; var B = Keys[k + 1]; float f = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(A.t, B.t, clock));
            var col = Color.Lerp(A.c, B.c, f); float inten = Mathf.Lerp(A.i, B.i, f), elev = Mathf.Lerp(A.elev, B.elev, f); var amb = Color.Lerp(A.amb, B.amb, f); float ai = Mathf.Lerp(A.ai, B.ai, f);
            var grey = new Color(0.86f, 0.88f, 0.92f); col = Color.Lerp(col, grey, wet * 0.45f + fog * 0.25f); inten *= 1 - 0.22f * wet - 0.1f * fog; amb = Color.Lerp(amb, grey, wet * 0.3f);
            inten *= app.lightDim; ai *= Mathf.Lerp(1, app.lightDim, 0.7f);   // 11-28：灯笼巨鮟出水时灯光暗下去
            sun.color = col; sun.intensity = inten;
            var e = sunBase.eulerAngles; sun.transform.rotation = Quaternion.Euler(elev, e.y, 0);
            var sh = shBase; sh *= ai; for (int c = 0; c < 3; c++) { float m = c == 0 ? amb.r : c == 1 ? amb.g : amb.b; for (int i = 0; i < 9; i++) sh[c, i] *= m; } RenderSettings.ambientProbe = sh;
        }

        /// <summary>天花板天窗半径（和着色器 envCeilR 一致）</summary>
        public static float CeilR(float e) => e < 0.45f ? Mathf.Pow(e / 0.45f, 1.35f) * 4.6f : 9f;

        public void Tick(float dt)
        {
            var g = app.game; bool opening = g.phase is "title" or "intro"; float envT = opening ? 0 : g.envelop; env = Mathf.MoveTowards(env, envT, dt * (envT > env ? Mathf.Max(g.festival ? 0.07f : 0.022f, (envT - env) * 0.3f) : 0.6f));   /* 满堂祭：约 10 秒退开 */   // 11-28：天空一点点往外长（一条鱼约 4 秒长完）；读档回来差得多时快一点
            glob.envelop = env; glob.night = app.Night;
            wetS = Mathf.MoveTowards(wetS, g.weather is "rain" or "thunder" ? 1 : 0, dt * 0.15f); fogS = Mathf.MoveTowards(fogS, g.weather == "fog" ? 1 : 0, dt * 0.15f); stormS = Mathf.MoveTowards(stormS, g.weather == "thunder" ? 1 : 0, dt * 0.15f);   // 换天气是慢慢变的（约 7 秒）
            float wet = wetS, fog = fogS; Shader.SetGlobalFloat("_AAFog", fogS); Shader.SetGlobalFloat("_AAStorm", stormS); Shader.SetGlobalFloat("_AAWet", wetS);   /* 11-28：边缘的云堤也跟着天气变（雨天不再是一道亮白的云） */
            float dusk = Mathf.Max(0, 1 - Mathf.Abs(app.ViewClock - 2.5f) / 0.8f), night = app.Night; Shader.SetGlobalFloat(IdMoonK, app.moonK);
            var top = Color.Lerp(FishLook.Hex(0x2a8aa0), FishLook.Hex(0x6a7a6a), dusk * 0.4f); top = Color.Lerp(top, FishLook.Hex(0x0a1a3a), night * 0.85f); top = Color.Lerp(top, FishLook.Hex(0x5a7080), fog * 0.5f) * (1 - 0.2f * wet);
            glob.fogTop = top; glob.fogDeep = Color.Lerp(FishLook.Hex(0x031220), FishLook.Hex(0x01040a), night); glob.visibility = (1 - 0.35f * night) * (g.invLamp && night > 0.5f ? 1.6f : 1) * (fog > 0 ? 0.75f : 1); glob.Push();
            clockShown = AA.Damp(clockShown, opening ? 0.4f : app.ViewClock, 0.8f, dt);
            TickLight(clockShown, wet, fog);
            glob.skyClock = clockShown; glob.skyWet = wet;   // 天空全景图按这两个烘
            if (skyMat) { skyMat.SetFloat(IdClock, clockShown); skyMat.SetFloat(IdWet, wet); skyMat.SetFloat(IdFlash, g.flash); }
            foreach (var m in windowMats) if (m) { m.SetFloat(IdClock, clockShown); m.SetFloat(IdWet, wet); m.SetFloat(IdFlash, g.flash); }   // 不用 LINQ（每帧不分配）
            Shader.SetGlobalFloat("_AAFlash", g.flash);
            float R = CeilR(env);
            foreach (var (t, dir, len, ph, k) in gold)
            {
                bool on = env > 0.02f + k.w && R < 4.5f; t.gameObject.SetActive(on); if (!on) continue;   // 出场有先有后
                float r = R + k.x + 0.06f * Mathf.Sin(Time.time * 0.2f + ph); var side = new Vector3(-dir.z, 0, dir.x);
                float slide = 0.12f * Mathf.Sin(Time.time * (0.05f + 0.02f * (ph % 1f)) + ph * 1.7f);   // 沿着云条方向慢慢横漂
                t.position = new Vector3(glob.pondCenter.x + dir.x * r, t.position.y, glob.pondCenter.z + dir.z * r) + Vector3.right * slide;
                t.rotation = Quaternion.Euler(0, k.z, 0) * Quaternion.Euler(-90, 0, 0);   // 大体横着，各自歪一点
                float L = Mathf.Min(len * k.y, (0.35f + R * 0.6f) * k.y); t.localScale = new Vector3(L, L / 8f, 1);
            }
        }
    }
}
