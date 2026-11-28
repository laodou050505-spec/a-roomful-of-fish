// 头显输入：PICO 手部追踪 → HandFrame（读法照《灯阵》PicoHands / 《霓虹巨兽》，真机验证过的那套）。
// 只认捏合：拇指尖 ↔ 食指尖距离 < pinchOn 按下、> pinchOff 松开（滞回）。捏合点 = 两指尖中点（线和鱼都跟着它走）。
// 丢一两帧保持上一帧 0.15 秒；更久交给 Interaction（冻结、提示“把手放回视野”）。
using ByteDance.PICO.XR;
using UnityEngine;
using UnityEngine.XR;

namespace AbyssAngler
{
    public class PicoHands : MonoBehaviour
    {
        public Camera cam;
        public Transform origin;
        /// <summary>11-28 头显加固：安卓包里永远读（原来要求 XRSettings.isDeviceActive，XR 起得晚 / 报错时整局收不到输入 = “进去以后点不了”，《摘星》真机同款坑）</summary>
        public bool Active => cam && (XRSettings.isDeviceActive || !Application.isEditor);
        /// <summary>每只手 26 个关节的世界坐标（手部遮挡用；没追踪到时为 null）</summary>
        public Vector3[] jointsL, jointsR; public readonly float[] radL = new float[26], radR = new float[26];

        HandJointLocations locs = new() { jointLocations = new HandJointLocation[(int)HandJoint.JointMax] };
        readonly bool[] pinch = new bool[2]; readonly float[] lostT = { -9, -9 };
        readonly Vector3[] smooth = new Vector3[2]; readonly bool[] had = new bool[2];
        HandIn L, R; float diagT;

        Vector3 W(Vector3 p) => origin ? origin.TransformPoint(p) : p;

        bool ReadHand(HandType type, int side, ref HandIn h, ref Vector3[] joints)
        {
            if (!PXR_HandTracking.GetJointLocations(type, ref locs) || locs.isActive == 0 || locs.jointLocations == null) return false;
            const ulong need = (ulong)HandLocationStatus.PositionValid;
            bool Ok(HandJoint j) => ((ulong)locs.jointLocations[(int)j].locationStatus & need) != 0;
            if (!(Ok(HandJoint.JointWrist) && Ok(HandJoint.JointThumbTip) && Ok(HandJoint.JointIndexTip))) return false;
            joints ??= new Vector3[(int)HandJoint.JointMax];
            var rad = side == 0 ? radL : radR;
            for (int i = 0; i < joints.Length; i++) { joints[i] = W(locs.jointLocations[i].pose.Position.ToVector3()); rad[i] = locs.jointLocations[i].radius; }
            var thumb = joints[(int)HandJoint.JointThumbTip]; var index = joints[(int)HandJoint.JointIndexTip];
            var t = InputTuning.Load();
            float d = Vector3.Distance(thumb, index);
            pinch[side] = pinch[side] ? d < t.pinchOff : d < t.pinchOn;
            var p = (thumb + index) * 0.5f;
            // 轻平滑（30 ms）：捏着线时手的微抖会变成一拉一送；太大又会觉得线跟不上手
            if (had[side] && t.smooth > 0) p = Vector3.Lerp(smooth[side], p, 1 - Mathf.Exp(-Time.unscaledDeltaTime / t.smooth));
            smooth[side] = p; had[side] = true;
            h.present = true; h.pinch = pinch[side]; h.pos = p;
            return true;
        }

        void Track(HandType type, int side, ref HandIn h, ref Vector3[] joints, bool on)
        {
            if (on && ReadHand(type, side, ref h, ref joints)) { lostT[side] = Time.time; return; }
            if (Time.time - lostT[side] < InputTuning.Load().lostGrace) return;
            h.present = false; h.pinch = false; pinch[side] = false; had[side] = false; joints = null;
        }

        // ── 视线（11-27 用户：眼睛作为辅助，看到能交互的东西要有反馈）── 照《摘星》同事真机验证的读法：
        //   眼动起得来就用眼（以相机中心为原点、眨眼 0.22 秒内保持、超过 50° 的异常帧丢掉），起不来就用头的朝向
        EyeTrackingData eye = new() { eyeDatas = new PerEyeData[(int)PerEyeUsage.EyeCount] };
        bool eyeStarted; float eyeNextTry, lastEyeOkT = -9f; Vector3 gazeDir;
        public bool EyeTracked { get; private set; }
        public Ray Gaze { get; private set; }
        bool ReadEye(out Vector3 dir)
        {
            dir = default;
            if (!eyeStarted)
            {
                if (Time.time < eyeNextTry) return false; eyeNextTry = Time.time + 3f;
                var start = new EyeTrackingStartInfo { needCalibration = 0, mode = EyeTrackingMode.PXR_ETM_BOTH };
                eyeStarted = PXR_MotionTracking.StartEyeTracking(ref start) == 0; if (!eyeStarted) return false;
            }
            for (int i = 0; i < eye.eyeDatas.Length; i++) eye.eyeDatas[i].SetVersion(PXR_MotionTracking.PXR_EYE_TRACKING_API_VERSION);
            var info = new EyeTrackingDataGetInfo { displayTime = 0, flags = EyeTrackingDataGetFlags.PXR_EYE_POSITION | EyeTrackingDataGetFlags.PXR_EYE_ORIENTATION };
            if (PXR_MotionTracking.GetEyeTrackingData(ref info, ref eye) != 0 || eye.eyeDatas == null) return false;
            var cmb = eye.eyeDatas[(int)PerEyeUsage.Combined];
            if (cmb.isPoseValid == 0 || (cmb.isOpennessValid != 0 && cmb.openness < 0.22f)) return false;
            var qq = new Quaternion(cmb.pose.orientation.x, cmb.pose.orientation.y, -cmb.pose.orientation.z, -cmb.pose.orientation.w);
            dir = ((origin ? origin.rotation * qq : qq) * Vector3.forward).normalized;
            return dir.sqrMagnitude > 0.5f && Vector3.Angle(dir, cam.transform.forward) < 50f;
        }
        void TickGaze()
        {
            var t = cam.transform; float now = Time.time;
            if (ReadEye(out var e)) { lastEyeOkT = now; EyeTracked = true; float ang = gazeDir == Vector3.zero ? 99 : Vector3.Angle(gazeDir, e); gazeDir = gazeDir == Vector3.zero ? e : Vector3.Slerp(gazeDir, e, 1 - Mathf.Exp(-Time.unscaledDeltaTime / Mathf.Lerp(0.06f, 0.01f, Mathf.Clamp01(ang / 6f)))).normalized; }
            else if (now - lastEyeOkT < 0.22f && gazeDir != Vector3.zero) EyeTracked = true;
            else { EyeTracked = false; gazeDir = gazeDir == Vector3.zero ? t.forward : Vector3.Slerp(gazeDir, t.forward, 1 - Mathf.Exp(-Time.unscaledDeltaTime / 0.08f)).normalized; }
            Gaze = new Ray(t.position, gazeDir);
        }

        // ── 手柄兜底（11-28）：玩家拿着手柄 / 系统处在手柄模式时，扳机或握把 = 捏，手柄前端 6 cm = 捏合点。原来只认手势，拿着手柄进来整局点不了 ──
        public bool UsingControllers { get; private set; }
        bool ReadController(XRNode node, ref HandIn h)
        {
            var d = InputDevices.GetDeviceAtXRNode(node); if (!d.isValid) return false;
            if (!d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out Vector3 p)) return false;
            d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out Quaternion q);
            bool trig = (d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool tb) && tb) || (d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out bool gb) && gb);
            h.present = true; h.pinch = trig; h.pos = W(p + q * (Vector3.forward * 0.06f)); return true;
        }

        public HandFrame Read()
        {
            var f = new HandFrame();
            if (!Active) return f;
            var dev = PXR_HandTracking.GetActiveInputDevice();
            bool on = dev == ActiveInputDevice.HandTrackingActive;
            Track(HandType.HandLeft, 0, ref L, ref jointsL, on);
            Track(HandType.HandRight, 1, ref R, ref jointsR, on);
            UsingControllers = false;
            if (!on)   // 不是手势模式：试手柄
            {
                var cl = new HandIn(); var cr = new HandIn();
                bool a = ReadController(XRNode.LeftHand, ref cl), b = ReadController(XRNode.RightHand, ref cr);
                if (a || b) { UsingControllers = true; if (a) L = cl; if (b) R = cr; jointsL = jointsR = null; }
            }
            TickGaze();
            f.left = L; f.right = R; f.hasHead = true; f.headPos = cam.transform.position; f.hasGaze = true; f.gazeDir = Gaze.direction;
            if (Time.time - diagT > 5f) { diagT = Time.time; Debug.Log($"[鱼满堂][输入] {(UsingControllers ? "手柄" : "手势")} 左={(L.present ? (L.pinch ? "捏" : "开") : "无")} 右={(R.present ? (R.pinch ? "捏" : "开") : "无")}"); }
            return f;
        }
    }
}
