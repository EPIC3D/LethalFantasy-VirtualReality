using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LethalFantasyVR
{
    /// <summary>
    /// Altos draws the sky as a sphere scaled exactly to the camera's far clip plane, centred on the camera.
    /// In VR each eye sits a little off centre, so parts of that sphere fall behind the eye's far plane and
    /// are clipped; the camera background (a flat green) shows through. Draw it slightly inside instead.
    /// </summary>
    internal static class SkyXR
    {
        public static void Patch(Harmony h)
        {
            var pass = AccessTools.TypeByName("OccaSoftware.Altos.Runtime.SkyRenderPass");
            var m = pass == null ? null : AccessTools.Method(pass, "ExecutePass");
            if (m == null) { Plugin.Log.LogWarning("Altos sky pass not found; sky fix skipped."); return; }
            h.Patch(m, prefix: new HarmonyMethod(typeof(SkyXR), nameof(Prefix)));
            Plugin.Log.LogInfo("Sky stereo fix active.");
        }

        static ScriptableRendererFeature endlessGround;

        /// <summary>
        /// The game's EndlessGroundRendererFeature paints a ground plane up to the horizon as a full-screen
        /// effect. Its shader works out the horizon from non-stereo camera data, so in VR it paints the whole
        /// sky green. Off in VR unless the player turns it back on.
        /// </summary>
        internal static void ApplyEndlessGround()
        {
            if (endlessGround == null)
            {
                var asset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
                var list = asset == null ? null : AccessTools.Field(asset.GetType(), "m_RendererDataList")?.GetValue(asset) as ScriptableRendererData[];
                if (list == null) return;
                foreach (var d in list)
                    if (d != null)
                        foreach (var f in d.rendererFeatures)
                            if (f != null && f.GetType().Name == "EndlessGroundRendererFeature") endlessGround = f;
                if (endlessGround == null) return;
                Application.quitting += () => { if (endlessGround != null) endlessGround.SetActive(true); };   // the asset is shared: leave it as found
            }
            bool want = !Plugin.VrActive || Plugin.EndlessGround.Value;
            if (endlessGround.isActive != want) { endlessGround.SetActive(want); Plugin.Log.LogInfo($"Endless ground effect {(want ? "on" : "off")}."); }
        }

        static void Prefix(ref float farClipPlane)
        {
            if (Plugin.VrActive) farClipPlane *= 0.9f;
        }
    }
}
