using HarmonyLib;
using UnityEngine;

namespace LethalFantasyVR
{
    /// With a free cursor, flat-screen code turns the mouse into a ray through the game camera
    /// (Camera.ScreenPointToRay). In VR the cursor is drawn on the floating UI panel instead, so that ray
    /// missed what you point at (e.g. Handle With Care pokes while picked up). Aim it through the panel.
    /// A locked cursor (screen centre = view forward) keeps the game's own ray.
    [HarmonyPatch]
    static class MouseRay
    {
        static bool Redirect(Camera cam, Vector3 pos, ref Ray result)
        {
            if (!Plugin.VrActive || Cursor.lockState == CursorLockMode.Locked || cam == null || cam != Camera.main) return true;
            if (!CanvasFixer.PanelRay(pos, out var r)) return true;
            result = r;
            return false;
        }

        [HarmonyPatch(typeof(Camera), nameof(Camera.ScreenPointToRay), typeof(Vector3))]
        [HarmonyPrefix]
        static bool One(Camera __instance, Vector3 pos, ref Ray __result) => Redirect(__instance, pos, ref __result);

        [HarmonyPatch(typeof(Camera), nameof(Camera.ScreenPointToRay), typeof(Vector3), typeof(Camera.MonoOrStereoscopicEye))]
        [HarmonyPrefix]
        static bool Two(Camera __instance, Vector3 pos, ref Ray __result) => Redirect(__instance, pos, ref __result);
    }
}
