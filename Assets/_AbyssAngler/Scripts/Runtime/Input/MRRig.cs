// 头显 MR 启动与自愈（照《摘星》MRRig：同事 11-26 在 PICO 真机上实测通过的那套，见 Starstrung 提交 fc12d07）：
//   1. 开 PICO 视频透视（相机清屏全透明，真实房间就是背景），追踪原点设为地面（y = 0 是真实地板）；
//   2. 主相机的 6DoF TrackedPoseDriver 补全绑定（场景里原来没有这个组件 → 头显里视角不跟头动），再加 XRNode.CenterEye 兜底；
//   3. 应用从后台切回来时 PICO 会关掉透视 → 直接通知底层重新打开；
//   4. 对准（鱼满堂自己的）：整套摊子按“玩家站的位置和朝向”摆 —— 把 XROrigin 平移旋转，让头在世界 (0, *, 0)、朝 +z。
//      开机（地面原点设好后）对一次，点“开始 / 继续”时再对一次（之后不动，免得玩着玩着场景跟着人跑）。
// 编辑器里（没有头显）全部不做，桌面模拟手 DeskSim 管相机。
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

namespace AbyssAngler
{
    public class MRRig : MonoBehaviour
    {
        public Camera cam; public Transform origin; public float headY = 1.6f;   // 地面原点设不上时（原点在头显）用这个身高把场景托起来
        float retry, poseCheckT, calibrateIn = -1f;
        bool floorSet, fallbackDirectPose, everCalibrated, onlyIfOff;
        UnityEngine.XR.InputDevice centerEye;
        TrackedPoseDriver tpd;

        /// <summary>头显模式：打包出来的程序一律当头显（目标设备只有 PICO）；编辑器里只有连着 XR 设备才算。</summary>
        public static bool XRMode => !Application.isEditor || XRSettings.isDeviceActive;
        public static bool FloorSet { get; private set; }
        public bool Passthrough { get; private set; } = true;

        public void Init(Camera c, Transform o) { cam = c; origin = o; EnsureHeadTracking(); Apply(); TrySetFloorOrigin(); }
        void OnEnable() => Application.onBeforeRender += OnBeforeRenderFallback;
        void OnDisable() => Application.onBeforeRender -= OnBeforeRenderFallback;
        void OnApplicationPause(bool paused) { if (!paused) { EnsureHeadTracking(); Apply(); } }
        void OnApplicationFocus(bool focus) { if (focus) Apply(); }

        /// <summary>请求在下一个有效头部位姿时对准（点“开始 / 继续”时调用）。</summary>
        public void RequestCalibrate(bool onlyIfMoved = true) { if (XRMode) { calibrateIn = 0.05f; onlyIfOff = onlyIfMoved; } }   // 开始时：人基本没挪（< 0.5 m、< 45°）就不动，免得正在离场的封面跳一下

        void EnsureHeadTracking()
        {
            if (!cam) cam = Camera.main; if (!cam) return;
            tpd = cam.GetComponent<TrackedPoseDriver>();
            if (!XRMode) { if (tpd) tpd.enabled = false; return; }   // 编辑器桌面模式：相机归 DeskSim
            if (!tpd) tpd = cam.gameObject.AddComponent<TrackedPoseDriver>();
            if (tpd.positionInput.action == null || tpd.positionInput.action.bindings.Count == 0)
                tpd.positionInput = new InputActionProperty(new InputAction("Position", InputActionType.Value, "<XRHMD>/centerEyePosition"));
            if (tpd.rotationInput.action == null || tpd.rotationInput.action.bindings.Count == 0)
                tpd.rotationInput = new InputActionProperty(new InputAction("Rotation", InputActionType.Value, "<XRHMD>/centerEyeRotation"));
            if (tpd.trackingStateInput.action == null || tpd.trackingStateInput.action.bindings.Count == 0)
                tpd.trackingStateInput = new InputActionProperty(new InputAction("Tracking State", InputActionType.Value, "<XRHMD>/trackingState"));
            tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            tpd.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            tpd.ignoreTrackingState = false; tpd.enabled = !fallbackDirectPose;
            tpd.positionInput.action?.Enable(); tpd.rotationInput.action?.Enable(); tpd.trackingStateInput.action?.Enable();
        }

        void OnBeforeRenderFallback()
        {
            if (!fallbackDirectPose || !cam || !XRSettings.isDeviceActive) return;
            if (!centerEye.isValid) centerEye = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            if (!centerEye.isValid) return;
            if (centerEye.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyePosition, out Vector3 p)) cam.transform.localPosition = p;
            if (centerEye.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyeRotation, out Quaternion q)) cam.transform.localRotation = q;
        }

        /// <summary>透视合成方式：眼部图里存的是预乘颜色（不透明 = (c,1)、半透明叠在空处 = (c·a, a)），用预乘合成半透明处才不会再乘一次 a（物体边缘暗边、玻璃 / 萤火虫发暗）。
        /// 编辑器头显预览 AAShots.LiveHeadset 按同一个开关合成。</summary>
        public static bool PremultipliedComposite = true;

        void Apply()
        {
            if (!XRSettings.isDeviceActive) return;
            ByteDance.PICO.XR.PXR_Manager.EnableVideoSeeThrough = Passthrough;
            ByteDance.PICO.XR.PXR_Plugin.Boundary.UPxr_SetSeeThroughBackground(Passthrough);   // 只在值变化时才会调底层：从后台切回必须直接同步
            ByteDance.PICO.XR.PXR_Plugin.Render.UPxr_EnablePremultipliedAlpha(PremultipliedComposite);   // 11-28：透视合成用预乘（场景里没有 PXR_Manager，这一行就是它里面做这件事的那一行；未经真机验证，装机第一件看）
            if (cam) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Passthrough ? new Color(0, 0, 0, 0) : Color.black; }
            Debug.Log($"[鱼满堂][MR] 透视={Passthrough} 追踪={(tpd && tpd.enabled)} 兜底={fallbackDirectPose} 地面原点={floorSet}");
        }

        void TrySetFloorOrigin()
        {
            if (floorSet || !XRSettings.isDeviceActive) return;
            var subs = new List<XRInputSubsystem>(); SubsystemManager.GetSubsystems(subs);
            foreach (var s in subs)
                if ((s.GetSupportedTrackingOriginModes() & TrackingOriginModeFlags.Floor) != 0)
                    floorSet |= s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
            FloorSet = floorSet;
            if (floorSet) { Debug.Log("[鱼满堂][MR] 追踪原点 = 地面"); if (!everCalibrated) calibrateIn = 0.15f; }
        }

        /// <summary>对准：头在世界 (0, *, 0)、水平朝 +z（只转 yaw，不动高度：高度由地面原点决定）。</summary>
        bool Calibrate()
        {
            if (!cam || !origin) return false;
            var lp = cam.transform.localPosition; var lq = cam.transform.localRotation;
            if (lp.sqrMagnitude < 1e-6f && Quaternion.Angle(lq, Quaternion.identity) < 0.05f) return false;   // 还没拿到头部位姿
            float yaw = HeadYaw(lq);
            if (onlyIfOff && everCalibrated)
            {
                onlyIfOff = false; var wp = cam.transform.position; var wf = cam.transform.forward; wf.y = 0;
                if (new Vector2(wp.x, wp.z).magnitude < 0.5f && Vector3.Angle(wf, Vector3.forward) < 45f) return true;
            }
            onlyIfOff = false;
            Align(lp, lq, floorSet, headY, out var op, out var oq); origin.SetPositionAndRotation(op, oq);
            everCalibrated = true;
            Debug.Log($"[鱼满堂][MR] 对准：头 {cam.transform.position:F2} 朝向 {cam.transform.forward:F2}");
            return true;
        }

        /// <summary>头的水平朝向（低头 / 仰头时用头顶方向）。</summary>
        public static float HeadYaw(Quaternion lq) { var f = lq * Vector3.forward; f.y = 0; if (f.sqrMagnitude < 1e-4f) { f = lq * Vector3.up; f.y = 0; } return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }
        /// <summary>对准的纯计算（测试用）：头在原点空间里的位姿 → XROrigin 该放哪，使头在世界 (0, *, 0)、朝 +z。地面原点设上了地板就是 y = 0，没设上按标准身高托起。</summary>
        public static void Align(Vector3 lp, Quaternion lq, bool floor, float headY, out Vector3 pos, out Quaternion rot)
        {
            rot = Quaternion.Euler(0, -HeadYaw(lq), 0); var h = rot * new Vector3(lp.x, 0, lp.z);
            pos = new Vector3(-h.x, floor ? 0f : headY - lp.y, -h.z);
        }

        void Update()
        {
            if (!XRSettings.isDeviceActive) return;
            // 6DoF 自愈：TrackedPoseDriver 没在动相机、底层 CenterEye 却有位姿 → 改用 BeforeRender 直接同步
            if (!fallbackDirectPose && cam)
            {
                poseCheckT += Time.unscaledDeltaTime;
                if (poseCheckT >= 0.5f)
                {
                    poseCheckT = 0f;
                    bool camAtZero = cam.transform.localPosition.sqrMagnitude < 1e-6f && Quaternion.Angle(cam.transform.localRotation, Quaternion.identity) < 0.05f;
                    if (camAtZero)
                    {
                        if (!centerEye.isValid) centerEye = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
                        if (centerEye.isValid && centerEye.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyePosition, out Vector3 dp) && centerEye.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyeRotation, out Quaternion dq)
                            && (dp.sqrMagnitude > 1e-6f || Quaternion.Angle(dq, Quaternion.identity) > 0.05f))
                        {
                            fallbackDirectPose = true; if (tpd) tpd.enabled = false; cam.transform.SetLocalPositionAndRotation(dp, dq);
                            Debug.LogWarning("[鱼满堂][MR] TrackedPoseDriver 没更新相机，改用 XRNode.CenterEye 直接同步");
                        }
                    }
                }
            }
            if (fallbackDirectPose) OnBeforeRenderFallback();
            if (!everCalibrated && calibrateIn < 0f && Time.realtimeSinceStartup > 3f) calibrateIn = 0f;   // 地面原点一直设不上也要对准一次
            if (calibrateIn >= 0f) { calibrateIn -= Time.unscaledDeltaTime; if (calibrateIn < 0f && !Calibrate()) calibrateIn = 0.1f; }   // 位姿还没来就过一会儿再试
            if (floorSet) return;
            retry -= Time.unscaledDeltaTime; if (retry > 0) return; retry = 1f;
            TrySetFloorOrigin();
        }
    }
}
