using UnityEngine;
using UnityEngine.SceneManagement;

namespace LethalFantasyVR
{
    /// <summary>
    /// The game destroys DontDestroyOnLoad objects on scene changes (known from the sibling mods),
    /// so our components live on a host that is recreated whenever it is gone.
    /// Never use ?. on Unity objects here: destroyed objects only compare equal to null with ==.
    /// </summary>
    internal static class Host
    {
        static GameObject go;

        public static void Init()
        {
            SceneManager.sceneLoaded += (_, __) => { Ensure(); if (Plugin.VrActive) HwcCompat.TryPatch(); };
            Application.onBeforeRender += Ensure;   // cheap null check; catches any other teardown
            Ensure();
        }

        static void Ensure()
        {
            if (go != null) return;
            go = new GameObject("LFVR_Host");
            Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<VRRig>();
            go.AddComponent<CanvasFixer>();
            if (Plugin.PerfLogSeconds.Value > 0f)   // diagnostics only when perf logging is on
            {
                go.AddComponent<PerfMonitor>();
                go.AddComponent<FrameTimer>();
                go.AddComponent<FrameTimerLate>();
                go.AddComponent<FrameTimerEarlyLate>();
            }
            go.AddComponent<LiveTuning>();
            go.AddComponent<VrPostFx>();
            go.AddComponent<AimHud>();
            go.AddComponent<ComfortVignette>();
            Plugin.Log.LogInfo("VR host (re)created.");
        }
    }
}
