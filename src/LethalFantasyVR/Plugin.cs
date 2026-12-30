using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace LethalFantasyVR
{
    public enum UiMode { HeadLocked, Off }
    public enum ShadowMode { Full, Reduced, Off }

    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        // Never change it: the Mod Manager and other mods know the mod by this ID.
        public const string Guid = "com.epicopy.lethalfantasyvr";
        public const string Name = "Virtual Reality";
        public const string Version = "0.1.3";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, DisableCameraShake, LockHorizon, VolumetricClouds, EndlessGround, VolumetricFog, Grass;
        internal static ConfigEntry<KeyCode> RecenterKey, CaptureKey;
        internal static ConfigEntry<float> AutoCapture;
        internal static ConfigEntry<bool> CycleCloudModes;
        internal static ConfigEntry<UiMode> Ui;
        internal static ConfigEntry<ShadowMode> Shadows;
        internal static ConfigEntry<bool> PositionalTracking, UiAvoidWalls, UiOcclude;
        internal static ConfigEntry<ArmsMode> Arms;
        internal static ConfigEntry<string> HeadLockedOverlays;
        internal static ConfigEntry<float> PositionalLimit, ArmsDrop, UiHideCloserThan;
        internal static ConfigEntry<bool> SplitAimPrompts, Atmosphere, UseRenderPose;
        internal static ConfigEntry<float> VignetteStrength, SnapTurnDegrees;
        internal static ConfigEntry<float> UiDistance, UiWidth, PerfLogSeconds, RenderScale, ViewDistance, ShadowDistance;
        internal static BepInEx.Configuration.ConfigFile ConfigFile;

        /// <summary>True once an OpenXR session is running; everything VR-specific checks this.</summary>
        internal static bool VrActive;

        /// <summary>Settings in BepInEx/config/virtualreality.cfg (BepInEx itself would name the file after the GUID).</summary>
        private static ConfigFile cfg;
        /// <summary>The Mod Menu reads this, as the settings are not in the plugin's own Config.</summary>
        public static System.Collections.Generic.IEnumerable<ConfigEntryBase> ModMenuEntries =>
            cfg == null ? new ConfigEntryBase[0] : System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(cfg, kv => kv.Value));

        /// <summary>Opens the settings file; the one of versions up to 0.1.2 is renamed, so its settings are kept.</summary>
        private ConfigFile OpenConfig()
        {
            string file = System.IO.Path.Combine(Paths.ConfigPath, "virtualreality.cfg");
            string old = System.IO.Path.Combine(Paths.ConfigPath, Guid + ".cfg");
            if (!System.IO.File.Exists(file) && System.IO.File.Exists(old))
            {
                try
                {
                    System.IO.File.Move(old, file);
                    Log.LogInfo("Settings moved from " + Guid + ".cfg to virtualreality.cfg");
                }
                catch (System.Exception e)
                {
                    Log.LogWarning("Settings file not renamed, using the old one: " + e.Message);
                    file = old;
                }
            }
            return cfg = new ConfigFile(file, true, Info.Metadata);
        }

        private void Awake()
        {
            Log = Logger;
            var Config = ConfigFile = OpenConfig();   // hides the plugin's own Config on purpose
            Enabled = Config.Bind("General", "Enabled", true, "Start the game in VR (OpenXR). Also skipped with the -novr command line switch.");
            RecenterKey = Config.Bind("General", "RecenterKey", KeyCode.F8, "Recenter the seated view: look straight ahead and press this.");
            DisableCameraShake = Config.Bind("Comfort", "DisableCameraShake", true, "No camera shake in VR (a common cause of motion sickness).");
            PositionalTracking = Config.Bind("Tracking", "Positional", true, "6DoF: move the view with your head position, not only its rotation (headsets with positional tracking; untested). Off = rotation only.");
            PositionalLimit = Config.Bind("Tracking", "PositionalLimit", 0.5f, new ConfigDescription("How far (m, at normal size) the view may move away from the body with head movement.", new AcceptableValueRange<float>(0.1f, 2f)));
            Arms = Config.Bind("Body", "Arms", ArmsMode.Hidden, "First-person arms in VR (Hidden by default: they, and Handle With Care's 3D hands, do not work well in VR yet): FollowBody (stay with your body, only follow head pitch), FollowHead (the game's own: swing with every head turn), Hidden.");
            ArmsDrop = Config.Bind("Body", "ArmsDrop", 0.15f, new ConfigDescription("Lower the first-person arms (and other mods' 3D hands) by this much (m at normal size) in VR. Applies live.", new AcceptableValueRange<float>(0f, 0.5f)));
            UiOcclude = Config.Bind("UI", "Occlude", true, "Objects and bodies in front of the UI panel and prompts hide them (normal depth). Off = always drawn on top.");
            UiHideCloserThan = Config.Bind("UI", "HideCloserThan", 0.7f, new ConfigDescription("During gameplay, fade out the HUD and prompts while something is closer than this in front of you (m at normal size; 0 = never). Applies live.", new AcceptableValueRange<float>(0f, 2f)));
            UiAvoidWalls = Config.Bind("UI", "AvoidWalls", false, "Pull the UI panel and prompts in front of a nearby wall or object instead of showing them through it.");
            HeadLockedOverlays = Config.Bind("UI", "HeadLockedOverlays", "RealityCheck_Frost,LetItSnow_Buried", "Names of full-screen effect canvases (other mods) shown over your eyes instead of on the UI panel. Comma separated.");
            LockHorizon = Config.Bind("Comfort", "LockHorizon", true, "Keep the horizon level: the game never tilts or pitches your view, only your head does.");
            VolumetricClouds = Config.Bind("Graphics", "VolumetricClouds", true, "The game's volumetric clouds in VR (rendered per eye by this mod). Turn off if they look wrong or cost too much.");
            EndlessGround = Config.Bind("Graphics", "EndlessGround", false, "The game's 'endless ground' horizon effect in VR. Off by default: it paints the whole sky green in stereo.");
            RenderScale = Config.Bind("Graphics", "RenderScale", 1.0f, new ConfigDescription("Headset render resolution multiplier (lower = faster, blurrier). Applies live.", new AcceptableValueRange<float>(0.4f, 1.5f)));
            ViewDistance = Config.Bind("Graphics", "ViewDistance", 0f, "Camera view distance cap in VR (m at normal size; 0 = the game's own). Lower = less CPU work. Applies live.");
            VignetteStrength = Config.Bind("Comfort", "Vignette", 0.7f, new ConfigDescription("Darken the edges of the view while moving or turning (0 = off, 1 = strongest). Applies live.", new AcceptableValueRange<float>(0f, 1f)));
            SnapTurnDegrees = Config.Bind("Comfort", "SnapTurnDegrees", 0f, new ConfigDescription("Turn in fixed steps of this many degrees instead of smoothly (0 = smooth, e.g. 30 or 45). Applies live.", new AcceptableValueRange<float>(0f, 90f)));
            Atmosphere = Config.Bind("Graphics", "Atmosphere", false, "Altos atmospheric (aerial) fog in VR. It forces an extra depth/normals pass of the whole scene per eye (~8 ms GPU). Applies live.");
            UseRenderPose = Config.Bind("Debug", "UseRenderPose", false, "Take the head pose from the frame Unity submits (exact match with reprojection) instead of the XR input device. EXPERIMENTAL: with manual camera placement this feeds back and spins the view. Applies live.");
            Shadows = Config.Bind("Graphics", "Shadows", ShadowMode.Reduced, "Shadows in VR: Full (the game's own; costs ~13 ms GPU in VR), Reduced (1 cascade, 1024 map, no extra-light shadows), Off. Applies live.");
            ShadowDistance = Config.Bind("Graphics", "ShadowDistance", 0f, "Shadow distance in VR (0 = the game's own). Lower = faster. Applies live.");
            VolumetricFog = Config.Bind("Graphics", "VolumetricFog", true, "The game's volumetric fog effect in VR. Applies live.");
            Grass = Config.Bind("Graphics", "Grass", true, "Grass in VR (the game's own grass setting still applies). Applies live.");
            Ui = Config.Bind("UI", "Mode", UiMode.HeadLocked, "HeadLocked: screen UI is shown on a floating panel in front of you (follows your body, not your head). Off: leave UI untouched (invisible in the headset).");
            UiDistance = Config.Bind("UI", "PanelDistance", 1.5f, new ConfigDescription("Distance of the floating UI panel (m, at normal player size).", new AcceptableValueRange<float>(0.5f, 5f)));
            SplitAimPrompts = Config.Bind("UI", "SplitAimPrompts", true, "Show the crosshair and \"Press E\" prompts locked to the centre of the view; the rest of the HUD floats calmly like the menu. Off = the whole HUD follows the head.");
            UiWidth = Config.Bind("UI", "PanelWidth", 2.4f, new ConfigDescription("Width of the floating UI panel (m, at normal player size).", new AcceptableValueRange<float>(0.3f, 5f)));
            PerfLogSeconds = Config.Bind("Debug", "PerfLogSeconds", 0f, "Log frame rate / GPU time every this many seconds (0 = off).");

            CaptureKey = Config.Bind("Debug", "CaptureKey", KeyCode.None, "Saves both eye images to BepInEx\\LFVR_capture_*.png (for testing without a headset).");
            CycleCloudModes = Config.Bind("Debug", "CycleCloudModes", false, "Testing aid: every auto capture switches the cloud stereo variant (see log). Leave false.");
            AutoCapture = Config.Bind("Debug", "AutoCaptureSeconds", 0f, "If above 0: take a capture every this many seconds (testing aid; leave 0).");

            if (!Enabled.Value || Array.Exists(Environment.GetCommandLineArgs(), a => a.Equals("-novr", StringComparison.OrdinalIgnoreCase)))
            {
                Log.LogInfo("VR disabled (config or -novr). Running flat.");
                if (AutoCapture.Value > 0f) Host.Init();   // flat reference captures for comparison
                return;
            }

            // XR types live in separately shipped DLLs: keep them behind this call so a broken
            // install only disables VR instead of failing the plugin load.
            try { VrActive = XRBoot.Start(); }
            catch (Exception e) { Log.LogError("OpenXR start failed, running flat: " + e); }

            if (!VrActive) return;
            var harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);
            CloudsXR.Patch(harmony);
            SkyXR.Patch(harmony);
            AltosPasses.Patch(harmony);
            AltosLite.Patch(harmony);
            Host.Init();
        }

        private void OnApplicationQuit()
        {
            if (VrActive) { try { XRBoot.Stop(); } catch { } }
        }
    }
}
