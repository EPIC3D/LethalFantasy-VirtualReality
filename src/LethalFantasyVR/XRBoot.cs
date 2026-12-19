using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace LethalFantasyVR
{
    /// <summary>
    /// Starts OpenXR at runtime in a game that was built without XR. Vendor neutral: it talks to
    /// whatever OpenXR runtime is active on the PC (SteamVR, Meta, WMR...). No runtime or no
    /// headset = returns false and the game stays flat.
    /// </summary>
    internal static class XRBoot
    {
        static XRManagerSettings manager;

        public static bool Start()
        {
            // Multi-pass: the game's shaders were built without single-pass-instanced stereo variants.
            var settings = OpenXRSettings.Instance;
            if (settings == null) settings = ScriptableObject.CreateInstance<OpenXRSettings>();
            settings.renderMode = OpenXRSettings.RenderMode.MultiPass;

            manager = ScriptableObject.CreateInstance<XRManagerSettings>();
            var loader = ScriptableObject.CreateInstance<OpenXRLoader>();
            // XR Management only accepts loaders from its "registered" set, which the Editor fills at
            // build time. This game was never built with XR, so register ours by hand.
            var registered = HarmonyLib.AccessTools.Field(typeof(XRManagerSettings), "m_RegisteredLoaders")?.GetValue(manager)
                as System.Collections.Generic.HashSet<XRLoader>;
            registered?.Add(loader);
            if (!manager.TryAddLoader(loader))
            {
                Plugin.Log.LogError("Could not register the OpenXR loader.");
                return false;
            }

            manager.InitializeLoaderSync();
            if (manager.activeLoader == null)
            {
                Plugin.Log.LogWarning("No OpenXR runtime/headset available (is SteamVR or Meta Link running and set as OpenXR runtime?). Running flat.");
                return false;
            }
            manager.StartSubsystems();

            var display = manager.activeLoader.GetLoadedSubsystem<XRDisplaySubsystem>();
            if (display == null)
            {
                Plugin.Log.LogWarning("OpenXR display did not start. Running flat.");
                manager.DeinitializeLoader();
                return false;
            }

            XRSettings.gameViewRenderMode = GameViewRenderMode.LeftEye;
            // The session itself begins a few frames later (IDLE -> READY -> SYNCHRONIZED); VRRig reports it.
            Plugin.Log.LogInfo($"OpenXR started: runtime '{OpenXRRuntime.name}' {OpenXRRuntime.version}, device '{XRSettings.loadedDeviceName}', eye texture {XRSettings.eyeTextureWidth}x{XRSettings.eyeTextureHeight}.");
            return true;
        }

        public static XRDisplaySubsystem Display => manager?.activeLoader?.GetLoadedSubsystem<XRDisplaySubsystem>();

        public static void Stop()
        {
            if (manager == null || manager.activeLoader == null) return;
            manager.StopSubsystems();
            manager.DeinitializeLoader();
        }
    }
}
