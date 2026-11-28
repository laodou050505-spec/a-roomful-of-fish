// 画面审查（Play 中用）：模拟头显显示 + 定好的场景状态 + 玩家位置几个方向的截图。
//   AAReview.Headset(true)   关掉编辑器假房间 / 天空罩、打开头显天窗、黑底当透视（头显里看到的样子）；false 恢复编辑器显示
//   AAReview.Set(env, clock, weather)   包裹进度 / 时刻（0.5 晨 1.5 午 2.5 黄昏 3.3 夜）/ 天气（sun rain fog thunder），跳过封面和教学，停掉自动玩家
//   AAReview.Shots(tag)   玩家位置：池子（前下）/ 屋台（左）/ 上方 / 右后，存 Docs/进度截图/<日期>_play/rv_<tag>_<方向>.png
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using AbyssAngler;

namespace AbyssAngler.EditorTools
{
    public static class AAReview
    {
        public static string Headset(bool on)
        {
            var app = Object.FindAnyObjectByType<AAApp>(); if (!app) return "不在 Play";
            AA.Root("RoomStandIn")?.SetActive(!on); AA.Root("Sky")?.SetActive(!on); AA.Root("SkyWindow")?.SetActive(on);
            app.cam.clearFlags = CameraClearFlags.SolidColor; app.cam.backgroundColor = on ? new Color(0, 0, 0, 0) : Color.black;   // 11-28：两种都用纯色清屏（场景默认）。原来恢复时设成 Skybox，Unity 默认天空盒在天空罩之后画、把它整个盖掉
            return "头显模拟 " + on;
        }

        public static string Set(float env, float clock, string weather)
        {
            var app = Object.FindAnyObjectByType<AAApp>(); if (!app) return "不在 Play"; var g = app.game;
            app.bot = null; app.auto = false; app.desk.scripted = null;
            if (g.phase == "title") g.Begin();
            if (g.phase == "intro") g.StartDay();   // 先进第一天（StartDay 会把时刻归零），再设时刻
            g.tut = "done"; g.envelop = env; g.weather = weather; g.dayT = clock * Defs.TIME_LEN; app.sky.Snap();
            return $"{g.phase} 包裹 {env} 时刻 {clock} {weather}";
        }

        /// <summary>
        /// 封面残留巡检（11-28 用户：回到封面时货架上还留着东西）：封面阶段应该只有封面（CoverView）—— 列出其它所有还看得见的渲染器。
        /// 看得见 = 启用、所在物体激活、世界包围盒大于 3 mm。透视替身 / 天空 / 头显天窗 / 预热 / 手不算。
        /// </summary>
        public static List<string> TitleLeftovers()
        {
            var r = new List<string>(); var app = Object.FindAnyObjectByType<AAApp>(); if (!app || app.game.phase != "title") { r.Add("不在封面阶段"); return r; }
            string[] skip = { "RoomStandIn", "Sky", "SkyWindow", "CoverView", "Prewarm", "XROrigin", "Hands", "PicoHands", "DeskSim", "ShotCam", "PageStudio" };
            var groups = new Dictionary<string, int>();
            foreach (var rd in Object.FindObjectsByType<Renderer>())
            {
                if (!rd.enabled || !rd.gameObject.activeInHierarchy) continue;
                if (rd is ParticleSystemRenderer psr && (psr.GetComponent<ParticleSystem>()?.particleCount ?? 0) == 0) continue;
                if (rd.bounds.size.magnitude < 0.003f) continue;
                var path = rd.name; var tr = rd.transform.parent; bool bad = false;
                for (var q = rd.transform; q; q = q.parent) if (System.Array.IndexOf(skip, q.name) >= 0) bad = true;
                if (bad) continue;
                for (; tr; tr = tr.parent) path = tr.name + "/" + path;
                var parts = path.Split('/'); var key = string.Join("/", parts.Take(Mathf.Min(parts.Length, 4)));
                groups[key] = groups.TryGetValue(key, out var n) ? n + 1 : 1;
            }
            foreach (var kv in groups.OrderBy(k => k.Key)) r.Add($"{kv.Key}（{kv.Value} 个）");
            return r;
        }

        // ── 菜单：在 Play 里一键看天空（养满、各种天气 / 时段），编辑器显示（假房间当透视）──
        static float skyClock = 1.3f; static string skyWeather = "sun";
        static void Sky() { if (!EditorApplication.isPlaying) { EditorApplication.isPlaying = true; Debug.Log("[鱼满堂] 先进 Play，进去后再点一次"); return; } Headset(false); Set(1f, skyClock, skyWeather); }
        [UnityEditor.MenuItem("鱼满堂/天空预览/晴")] static void SkySun() { skyWeather = "sun"; Sky(); }
        [UnityEditor.MenuItem("鱼满堂/天空预览/雨")] static void SkyRain() { skyWeather = "rain"; Sky(); }
        [UnityEditor.MenuItem("鱼满堂/天空预览/雾")] static void SkyFog() { skyWeather = "fog"; Sky(); }
        [UnityEditor.MenuItem("鱼满堂/天空预览/雷雨")] static void SkyThunder() { skyWeather = "thunder"; Sky(); }
        [UnityEditor.MenuItem("鱼满堂/天空预览/时段：晨")] static void SkyMorning() { skyClock = 0.5f; Sky(); }
        [UnityEditor.MenuItem("鱼满堂/天空预览/时段：午")] static void SkyNoon() { skyClock = 1.3f; Sky(); }
        [UnityEditor.MenuItem("鱼满堂/天空预览/时段：黄昏")] static void SkyDusk() { skyClock = 2.5f; Sky(); }
        [UnityEditor.MenuItem("鱼满堂/天空预览/时段：夜")] static void SkyNight() { skyClock = 3.4f; Sky(); }

        public static string Shots(string tag)
        {
            var app = Object.FindAnyObjectByType<AAApp>(); if (!app) return "不在 Play"; var L = app.game.L; float y = L.headY;
            return string.Join("\n", new[]
            {
                AAShots.Live($"rv_{tag}_pond", 24, 0, 85, 0, y, -0.1f, 1200, 760),
                AAShots.Live($"rv_{tag}_stall", 8, -80, 85, 0.25f, y, 0, 1200, 760),
                AAShots.Live($"rv_{tag}_up", -40, 20, 95, 0, y, -0.3f, 1200, 760),
                AAShots.Live($"rv_{tag}_back", 4, 140, 85, -0.1f, y, 0.1f, 1200, 760),
            });
        }
    }
}
