using System.Collections;
using UnityEngine;
using UnityEngine.XR;

namespace LethalFantasyVR
{
    /// <summary>
    /// Seated VR camera. The game keeps driving body position and yaw (mouse / stick); the headset
    /// adds head rotation and lean on top. Mouse pitch is ignored: looking up and down is the head's job.
    ///
    /// Player camera: the game parents Camera.main to PlayerDriver.cameraTransform. Just before
    /// rendering we point cameraTransform where the head looks, so the game's own aiming and
    /// interaction raycasts (which use cameraTransform.forward) follow your gaze. Head lean becomes
    /// the camera's local offset. Player scale (shrinking) comes for free: the rig inherits it.
    ///
    /// Any other camera (menus, cutscenes): head pose is layered on the game's pose for the frame and
    /// removed again after rendering, so the game never sees our change.
    /// </summary>
    internal class VRRig : MonoBehaviour
    {
        static Quaternion recenterRot = Quaternion.identity;   // static: survives host recreation
        static Vector3 recenterPos;
        static bool centered;
        Camera lastCam;
        bool lastPlayerCam;
        static Transform trackedParent; static Quaternion trackedBase;

        // generic-camera restore
        Transform restoreT;
        Vector3 restorePos;
        Quaternion restoreRot;

        void OnEnable()
        {
            Application.onBeforeRender += Apply;
            StartCoroutine(RestoreAfterRender());
            StartCoroutine(ReportSession());
            if (Plugin.CycleCloudModes.Value) CloudsXR.Mode = 0;
        }

        IEnumerator ReportSession()
        {
            if (!Plugin.VrActive) yield break;
            for (int i = 0; i < 30; i++)
            {
                yield return new WaitForSecondsRealtime(1f);
                var d = XRBoot.Display;
                if (d != null && d.running)
                {
                    Plugin.Log.LogInfo($"VR session running after {i + 1}s: device '{XRSettings.loadedDeviceName}', eye texture {XRSettings.eyeTextureWidth}x{XRSettings.eyeTextureHeight}, refresh {(d.TryGetDisplayRefreshRate(out var hz) ? hz : 0f)} Hz.");
                    yield break;
                }
            }
            Plugin.Log.LogWarning("VR session did not start within 30 s (headset asleep, or runtime waiting for setup?).");
        }

        void OnDisable() => Application.onBeforeRender -= Apply;

        void Update()
        {
            if (Plugin.VrActive && Time.frameCount % 30 == 0) SkyXR.ApplyEndlessGround();
            if (Input.GetKeyDown(Plugin.RecenterKey.Value)) Recenter();
            float auto = Plugin.AutoCapture.Value;
            if (Input.GetKeyDown(Plugin.CaptureKey.Value) || (auto > 0f && Time.unscaledTime >= nextCapture))
            {
                nextCapture = Time.unscaledTime + Mathf.Max(auto, 1f);
                string path = System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath, $"LFVR_capture_{captureNo++ % 10}.png");
                if (Plugin.VrActive) ScreenCapture.CaptureScreenshot(path, ScreenCapture.StereoScreenCaptureMode.BothEyes);
                else ScreenCapture.CaptureScreenshot(path);
                Plugin.Log.LogInfo($"Capture: {path}" + (Plugin.CycleCloudModes.Value ? $" (clouds: {CloudsXR.ModeNames[CloudsXR.Mode]})" : ""));
                if (Plugin.CycleCloudModes.Value) StartCoroutine(NextCloudMode());
            }
        }

        IEnumerator NextCloudMode()
        {
            yield return null; yield return null;   // let the capture finish first
            CloudsXR.Mode = (CloudsXR.Mode + 1) % CloudsXR.ModeNames.Length;
        }

        float nextCapture = 10f;
        int captureNo;

        internal void Recenter() => centered = false;

        static float nextPoseLog;

        // The head pose Unity actually submits this frame (display subsystem render parameters). Rendering
        // with exactly this pose avoids reprojection judder on head turns (distant objects stutter otherwise).
        static bool TryRenderPose(Camera cam, out Vector3 pos, out Quaternion rot)
        {
            pos = default; rot = Quaternion.identity;
            var d = XRBoot.Display;
            if (d == null || cam == null || d.GetRenderPassCount() == 0) return false;
            d.GetRenderPass(0, out var pass);
            int n = pass.GetRenderParameterCount();
            if (n == 0) return false;
            Vector3 sum = Vector3.zero; Quaternion r0 = Quaternion.identity;
            for (int i = 0; i < n; i++)
            {
                pass.GetRenderParameter(cam, i, out var p);
                Matrix4x4 c2w = p.view.inverse * Matrix4x4.Scale(new Vector3(1f, 1f, -1f));   // view looks down -Z
                sum += (Vector3)c2w.GetColumn(3);
                if (i == 0) r0 = c2w.rotation;
            }
            if (n == 1 && d.GetRenderPassCount() > 1)
            {
                // Multipass: one eye per pass; average the eye positions over both passes.
                d.GetRenderPass(1, out var pass2);
                if (pass2.GetRenderParameterCount() > 0)
                {
                    pass2.GetRenderParameter(cam, 0, out var p2);
                    Matrix4x4 c2 = p2.view.inverse * Matrix4x4.Scale(new Vector3(1f, 1f, -1f));
                    sum += (Vector3)c2.GetColumn(3); n = 2;
                }
            }
            pos = sum / n; rot = r0;
            return !float.IsNaN(rot.x);
        }

        static bool TryHead(out Vector3 pos, out Quaternion rot)
        {
            if (Plugin.UseRenderPose.Value && TryRenderPose(Camera.main, out pos, out rot))
            {
                if (Time.unscaledTime > nextPoseLog && TryInputHead(out _, out var inRot))
                {
                    nextPoseLog = Time.unscaledTime + 5f;
                    Plugin.Log.LogInfo($"Pose check: render pose vs input pose differ by {Quaternion.Angle(rot, inRot):F2} deg.");
                }
                return true;
            }
            return TryInputHead(out pos, out rot);
        }

        static bool TryInputHead(out Vector3 pos, out Quaternion rot)
        {
            var eye = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            if (eye.isValid && eye.TryGetFeatureValue(CommonUsages.centerEyeRotation, out rot)
                && eye.TryGetFeatureValue(CommonUsages.centerEyePosition, out pos)) return true;
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            pos = default; rot = Quaternion.identity;
            return head.isValid && head.TryGetFeatureValue(CommonUsages.deviceRotation, out rot)
                && head.TryGetFeatureValue(CommonUsages.devicePosition, out pos);
        }

        /// <summary>Recentered head rotation from the latest render (read by game-logic patches).</summary>
        internal static Quaternion LastHeadRot = Quaternion.identity;
        internal static bool HasHead;

        static bool IsPlayerCam(Camera cam)
        {
            var p = PlayerDriver.LocalPlayer;
            return p != null && p.cameraTransform != null && cam.transform.parent == p.cameraTransform;
        }

        [BeforeRenderOrder(-1000)]   // final head + arms pose before other mods (e.g. 3D hands) read it
        void Apply()
        {
            if (!Plugin.VrActive) return;
            var cam = Camera.main;
            if (cam == null || !TryHead(out var pos, out var rot)) return;

            // Player camera: Unity's own XR tracking drives the camera's local pose, so the image is rendered
            // with exactly the pose the compositor reprojects with (no head-turn judder). Generic cameras keep
            // manual placement.
            bool playerCam = IsPlayerCam(cam);
            if (playerCam != lastPlayerCam || cam != lastCam) { XRDevice.DisableAutoXRCameraTracking(cam, true); lastPlayerCam = playerCam; }
            if (cam != lastCam)
            {
                // We place the camera ourselves; Unity must not add the head pose a second time.
                cam.stereoTargetEye = StereoTargetEyeMask.Both;
                lastCam = cam;
                Plugin.Log.LogInfo($"VR camera: {cam.name} clear={cam.clearFlags} bg={cam.backgroundColor} far={cam.farClipPlane} near={cam.nearClipPlane} scale={cam.transform.lossyScale.x}");
            }

            if (!centered)
            {
                recenterRot = Quaternion.Euler(0f, -rot.eulerAngles.y, 0f);
                recenterPos = pos;
                centered = true;
                Plugin.Log.LogInfo("View recentered.");
            }
            Quaternion headRot = recenterRot * rot;
            LastHeadRot = headRot; HasHead = true;
            // 6DoF (untested: PSVR/iVRy is rotation only): head movement relative to the recenter point,
            // capped so leaning cannot carry the view far from the body (or deep into walls).
            Vector3 headPos = Plugin.PositionalTracking.Value
                ? Vector3.ClampMagnitude(recenterRot * (pos - recenterPos), Plugin.PositionalLimit.Value)
                : Vector3.zero;

            var player = PlayerDriver.LocalPlayer;
            Transform ct = player != null ? player.cameraTransform : null;
            if (ct != null && cam.transform.parent == ct)
            {
                Transform body = ct.parent != null ? ct.parent : ct;
                Quaternion baseRot = Plugin.LockHorizon.Value ? Yaw(body.rotation) : body.rotation;
                ct.rotation = baseRot * headRot;
                ArmsFix.Apply(player, baseRot, headRot);
                cam.transform.localRotation = Quaternion.identity;
                cam.transform.localPosition = Quaternion.Inverse(headRot) * headPos;   // local units: player scale applies
                float dolly = HwcCompat.ZoomDolly(cam, Mathf.Max(ct.lossyScale.x, 1e-4f));
                if (dolly > 0f) cam.transform.localPosition += Vector3.forward * dolly;   // other mods' FOV zoom: move along the gaze
                LogMode(true);
                return;
            }

            LogMode(false);
            // Generic camera: layer the head on top for this frame only.
            Transform t = cam.transform;
            restoreT = t; restorePos = t.position; restoreRot = t.rotation;
            Quaternion b = Plugin.LockHorizon.Value ? Yaw(t.rotation) : t.rotation;
            t.SetPositionAndRotation(t.position + b * headPos, b * headRot);
        }

        IEnumerator RestoreAfterRender()
        {
            var eof = new WaitForEndOfFrame();
            while (true)
            {
                yield return eof;
                if (restoreT != null) restoreT.SetPositionAndRotation(restorePos, restoreRot);
                // After rendering, give the game's camera transform the head direction again, so game logic
                // (aim, throw, interaction) during the next Update follows the head.
                if (trackedParent != null) trackedParent.rotation = trackedBase * LastHeadRot;
                trackedParent = null;
                restoreT = null;
            }
        }

        static int lastMode = -1;
        static void LogMode(bool player)
        {
            int m = player ? 1 : 0;
            if (m == lastMode) return;
            lastMode = m;
            Plugin.Log.LogInfo(player ? "Rig: player camera (head drives gaze, body yaw from the game)." : "Rig: generic camera (head layered per frame).");
        }

        static Quaternion Yaw(Quaternion q) => Quaternion.Euler(0f, q.eulerAngles.y, 0f);
    }
}
