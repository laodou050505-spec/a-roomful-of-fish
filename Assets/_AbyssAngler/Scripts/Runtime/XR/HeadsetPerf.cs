// 头显性能设置（11-28 头显加固，照《木垒》XR/HeadsetPerf.cs）。只在真机生效，编辑器里只做帧时统计。
//   1) 刷新率固定 72 Hz（每帧 13.9 ms）：稳定 72 帧比在 90 / 45 之间来回跳舒服；
//   2) CPU / GPU 性能档“持续高”（SUSTAINED_HIGH），不用 BOOST（短时超频，发热后被强制降频反而突然掉帧）；
//   3) 注视点渲染关（眼动 / 固定都关）：高清区和降分辨率区交界有一道跟着眼睛动的“截面”，看着晕（万圣节真机反馈）；
//   4) 眼睛缓冲渲染比例 1.0；
//   5) 帧时日志：真机每 5 秒一行（平均 / 最差 / 超预算帧数），adb logcat 搜“[鱼满堂][帧]”；
//      连续约 3 秒大部分帧超预算 → 降一档（天空全景图改成隔帧烘、萤火虫减半），只降不升。
using UnityEngine;
using UnityEngine.XR;
#if UNITY_ANDROID && !UNITY_EDITOR
using ByteDance.PICO.XR;
#endif

namespace AbyssAngler
{
    public class HeadsetPerf : MonoBehaviour
    {
        public const float RefreshRate = 72f;
        const float Budget = 1f / RefreshRate;
        /// <summary>开销档：0 正常；1 已降一档</summary>
        public static int Tier { get; private set; }
        float logT, worst, sum; int frames, over, overRun;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { Tier = 0; var go = new GameObject("HeadsetPerf"); DontDestroyOnLoad(go); go.AddComponent<HeadsetPerf>(); }

        void Start() => Apply();
        void OnApplicationPause(bool paused) { if (!paused) Apply(); }   // 从后台回来系统可能把性能档复位

        void Apply()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = (int)RefreshRate;
            XRSettings.eyeTextureResolutionScale = 1f;
            int rr = PXR_Plugin.System.UPxr_SetSystemDisplayFrequency(RefreshRate);
            int cpu = PXR_System.SetPerformanceLevels(PxrPerfSettings.CPU, PxrSettingsLevel.SUSTAINED_HIGH);
            int gpu = PXR_System.SetPerformanceLevels(PxrPerfSettings.GPU, PxrSettingsLevel.SUSTAINED_HIGH);
            bool etfr = PXR_FoveationRendering.SetFoveationLevel(FoveationLevel.None, true);
            bool ffr = PXR_FoveationRendering.SetFoveationLevel(FoveationLevel.None, false);
            Debug.Log($"[鱼满堂][性能] 刷新率 {RefreshRate}(r={rr}) CPU/GPU 持续高({cpu}/{gpu}) 注视点渲染关(etfr={etfr},ffr={ffr}) 渲染比例 1.0");
#endif
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || dt > 0.5f) return;   // 切后台 / 断点回来的那一帧不算
            frames++; sum += dt; worst = Mathf.Max(worst, dt);
            bool late = dt > Budget * 1.25f; if (late) over++;
            overRun = late ? overRun + 1 : Mathf.Max(0, overRun - 2);
            if (overRun > 3 * RefreshRate && Tier == 0 && XRSettings.isDeviceActive) { Tier = 1; Debug.LogWarning("[鱼满堂][性能] 连续超预算 → 降一档：天空隔帧烘、萤火虫减半"); }
            if ((logT += dt) >= 5f)
            {
                if (XRSettings.isDeviceActive || Debug.isDebugBuild) Debug.Log($"[鱼满堂][帧] 平均 {sum / frames * 1000f:0.0}ms 最差 {worst * 1000f:0.0}ms 超预算 {over}/{frames} 档 {Tier} 预热 {Prewarm.Seconds:0.00}s");
                logT = 0; worst = 0; sum = 0; frames = 0; over = 0;
            }
        }
    }
}
