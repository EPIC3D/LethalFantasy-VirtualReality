using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LethalFantasyVR
{
    /// <summary>
    /// The game's volumetric clouds (OccaSoftware Altos) are not stereo aware:
    ///  - they build their rays from camera.worldToCameraMatrix / projection = the centre view, not the eye;
    ///  - temporal history is stored per Camera, so in multi-pass the right eye reprojects the left eye's
    ///    history (smeared, blotchy clouds).
    /// Fix: during XR rendering the pass gets a hidden proxy Camera per eye, carrying that eye's view and
    /// projection. Altos uses the camera only for matrices and as its history key, so each eye then
    /// gets correct rays and its own history. The game's code and the real camera stay untouched.
    /// </summary>
    internal static class CloudsXR
    {
        static Matrix4x4 view, proj;
        static int eye = -1;   // -1 = not an XR eye pass
        /// <summary>Debug: 0 = vanilla, 1 = per-eye matrices + history, 2 = as 1 with Y-flipped projection,
        /// 3 = per-eye history only (centre matrices). Cycled by the capture tool.</summary>
        internal static int Mode = 1;
        internal static readonly string[] ModeNames = { "vanilla", "eye-matrices+history", "eye-matrices-yflip+history", "history-only" };
        static readonly Dictionary<Camera, Camera[]> proxies = new Dictionary<Camera, Camera[]>();

        public static void Patch(Harmony h)
        {
            var pass = AccessTools.TypeByName("OccaSoftware.Altos.Runtime.VolumetricCloudsRenderPass");
            if (pass == null) { Plugin.Log.LogWarning("Altos clouds not found; cloud stereo fix skipped."); return; }
            var exec = AccessTools.Method(pass, "Execute", new[] { typeof(UnityEngine.Rendering.ScriptableRenderContext), typeof(RenderingData).MakeByRefType() });
            var execPass = AccessTools.Method(pass, "ExecutePass", new[] { typeof(UnityEngine.Rendering.CommandBuffer), typeof(UnityEngine.Rendering.RTHandle), typeof(RenderTextureDescriptor), typeof(Vector3), typeof(Camera) });
            if (exec == null || execPass == null) { Plugin.Log.LogWarning("Altos cloud pass changed; cloud stereo fix skipped."); return; }
            h.Patch(exec, prefix: new HarmonyMethod(typeof(CloudsXR), nameof(ExecutePrefix)));
            h.Patch(execPass, prefix: new HarmonyMethod(typeof(CloudsXR), nameof(ExecutePassPrefix)));
            Plugin.Log.LogInfo("Cloud stereo fix active.");
        }

        static void ExecutePrefix(ref RenderingData renderingData)
        {
            eye = -1;
            try
            {
                var cam = renderingData.cameraData.camera;
                if (!Plugin.VrActive || cam == null || !cam.stereoEnabled) return;
                view = renderingData.cameraData.GetViewMatrix();
                proj = renderingData.cameraData.GetProjectionMatrix();
                // Which eye is this pass? Compare its position with the two stereo eye positions.
                Vector3 p = view.inverse.GetColumn(3);
                Vector3 l = cam.GetStereoViewMatrix(Camera.StereoscopicEye.Left).inverse.GetColumn(3);
                Vector3 r = cam.GetStereoViewMatrix(Camera.StereoscopicEye.Right).inverse.GetColumn(3);
                eye = (p - l).sqrMagnitude <= (p - r).sqrMagnitude ? 0 : 1;
            }
            catch (Exception e) { eye = -1; Plugin.Log.LogError("CloudsXR: " + e.Message); }
        }

        static void ExecutePassPrefix(ref Vector3 worldSpaceCameraPos, ref Camera camera)
        {
            if (eye < 0 || camera == null || Mode == 0) return;
            try
            {
                if (!proxies.TryGetValue(camera, out var pair) || pair[0] == null || pair[1] == null)
                    proxies[camera] = pair = new[] { MakeProxy(camera, "L"), MakeProxy(camera, "R") };
                var proxy = pair[eye];
                if (Mode == 3)
                {
                    proxy.worldToCameraMatrix = camera.worldToCameraMatrix;
                    proxy.projectionMatrix = camera.nonJitteredProjectionMatrix;
                    proxy.nonJitteredProjectionMatrix = camera.nonJitteredProjectionMatrix;
                }
                else
                {
                    var pr = proj;
                    if (Mode == 2) pr = Matrix4x4.Scale(new Vector3(1f, -1f, 1f)) * pr;
                    proxy.worldToCameraMatrix = view;
                    proxy.projectionMatrix = pr;
                    proxy.nonJitteredProjectionMatrix = pr;
                    worldSpaceCameraPos = view.inverse.GetColumn(3);
                }
                camera = proxy;
            }
            catch (Exception e) { Plugin.Log.LogError("CloudsXR: " + e.Message); }
        }

        static Camera MakeProxy(Camera real, string side)
        {
            var go = new GameObject($"LFVR_CloudEye_{side}") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            var c = go.AddComponent<Camera>();
            c.enabled = false;   // never renders; only a matrix holder and history key
            c.name = real.name + "_" + side;
            return c;
        }
    }
}
