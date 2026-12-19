using System.Collections.Generic;
using HarmonyLib;

namespace LethalFantasyVR
{
    /// <summary>Lets individual Altos sky passes be skipped in VR (perf), by type name.</summary>
    internal static class AltosPasses
    {
        internal static readonly HashSet<string> Skip = new HashSet<string>();
        internal static readonly string[] Names = { "ScreenShadowsPass", "CloudShadowsRenderPass", "AtmosphereBlendingPass", "SkyRenderPass" };

        internal static void Patch(Harmony h)
        {
            var prefix = new HarmonyMethod(typeof(AltosPasses), nameof(Prefix));
            foreach (var n in Names)
            {
                var t = AccessTools.TypeByName("OccaSoftware.Altos.Runtime." + n);
                var m = t != null ? AccessTools.Method(t, "Execute") : null;
                if (m != null) h.Patch(m, prefix: prefix); else Plugin.Log.LogWarning("Altos pass not found: " + n);
            }
        }

        static bool Prefix(object __instance) => !(Plugin.VrActive && Skip.Contains(__instance.GetType().Name));
    }
}

namespace LethalFantasyVR
{
    /// <summary>
    /// The Altos sky pass asks URP for depth + normals, which forces a full depth-normals prepass (the whole
    /// scene drawn again, per eye in multipass VR). The sky draws first, behind everything, and does not need
    /// it. The atmosphere (aerial fog) blend does need it, so it is optional in VR (Graphics.Atmosphere).
    /// </summary>
    internal static class AltosLite
    {
        internal static void Patch(HarmonyLib.Harmony h)
        {
            var feat = HarmonyLib.AccessTools.TypeByName("OccaSoftware.Altos.Runtime.AltosRenderFeature");
            var setup = feat != null ? HarmonyLib.AccessTools.Method(feat, "SetupRenderPasses") : null;
            if (setup != null) h.Patch(setup, postfix: new HarmonyLib.HarmonyMethod(typeof(AltosLite), nameof(SetupPostfix)));
            var val = HarmonyLib.AccessTools.TypeByName("OccaSoftware.Altos.Runtime.AltosRenderFeature+PassValidator");
            var atm = val != null ? HarmonyLib.AccessTools.Method(val, "IsValidAtmospherePass") : null;
            if (atm != null) h.Patch(atm, postfix: new HarmonyLib.HarmonyMethod(typeof(AltosLite), nameof(AtmospherePostfix)));
            if (setup == null || atm == null) Plugin.Log.LogWarning("AltosLite: hooks not found.");
        }

        static void SetupPostfix(object __instance)
        {
            if (!Plugin.VrActive) return;
            var sky = HarmonyLib.Traverse.Create(__instance).Field("skyRenderPass").GetValue<UnityEngine.Rendering.Universal.ScriptableRenderPass>();
            sky?.ConfigureInput(UnityEngine.Rendering.Universal.ScriptableRenderPassInput.None);
        }

        static void AtmospherePostfix(ref bool __result)
        {
            if (Plugin.VrActive && !Plugin.Atmosphere.Value) __result = false;
        }
    }
}
