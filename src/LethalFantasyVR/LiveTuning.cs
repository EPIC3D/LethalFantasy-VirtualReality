using System;
using System.IO;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace LethalFantasyVR
{
    /// <summary>
    /// Performance switches that apply while the game runs. The config file is re-read when it changes,
    /// so settings can be tried with the headset on (edit the .cfg, watch the Perf log lines).
    /// </summary>
    internal class LiveTuning : MonoBehaviour
    {
        DateTime lastWrite;
        float next;
        float appliedScale = -1f;
        int appliedClouds = -1, appliedFog = -1, appliedGrass = -1;
        float appliedShadow = -2f, gameShadow = -1f, gameFar = -1f;
        Camera farCam; bool capped; float lastCap;

        void Update()
        {
            if (!Plugin.VrActive || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            try
            {
                var path = Plugin.ConfigFile.ConfigFilePath;
                var w = File.GetLastWriteTimeUtc(path);
                if (w != lastWrite) { if (lastWrite != default) { Plugin.ConfigFile.Reload(); Plugin.Log.LogInfo("Config reloaded."); } lastWrite = w; }
                Apply();
            }
            catch (Exception e) { Plugin.Log.LogError("LiveTuning: " + e.Message); }
        }

        int gameCascades = -1, gameRes; bool gameAddl; string appliedMode = "";
        UniversalRenderPipelineAsset shadowAsset;

        void Apply()
        {
            float s = Plugin.RenderScale.Value;
            if (!Mathf.Approximately(s, appliedScale))
            {
                XRSettings.eyeTextureResolutionScale = s;
                // eyeTextureResolutionScale alone does not change URP's XR targets at runtime: also drive URP's
                // render scale (applies to XR eye buffers) and the dynamic viewport scale.
                // At 1.0 leave URP's render scale to the game's own setting.
                if (!Mathf.Approximately(s, 1f) && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urpAsset)
                    urpAsset.renderScale = s;
                XRSettings.renderViewportScale = Mathf.Clamp01(s);
                appliedScale = s;
                Plugin.Log.LogInfo($"Render scale {s:F2} (eye texture {XRSettings.eyeTextureWidth}x{XRSettings.eyeTextureHeight}, viewport {XRSettings.renderViewportScale:F2}).");
            }

            int clouds = Plugin.VolumetricClouds.Value ? 1 : 0;
            var sky = OccaSoftware.Altos.Runtime.AltosSkyDirector.Instance;
            if (clouds != appliedClouds && sky != null)
            {
                // Through the game's switch; our prefix forces false when the setting is off.
                sky.UpdateCloudsRender(SettingsPref.GetRenderCloudPref());
                appliedClouds = clouds;
                Plugin.Log.LogInfo($"Volumetric clouds {(clouds == 1 ? "on" : "off")}.");
            }

            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null && (urp != shadowAsset || (appliedMode != "Full" && urp.shadowCascadeCount != 1) || (appliedShadow >= 0f && !Mathf.Approximately(urp.shadowDistance, appliedShadow))))
            {
                // A new pipeline asset or the game reset the values (quality change, level load): start over.
                if (urp != shadowAsset) { gameShadow = -1f; gameCascades = -1; }
                shadowAsset = urp; appliedMode = ""; appliedShadow = -2f;
            }
            if (urp != null)
            {
                if (gameShadow < 0f) gameShadow = urp.shadowDistance;
                float sd = Plugin.ShadowDistance.Value > 0f ? Plugin.ShadowDistance.Value : gameShadow;
                string mode = Plugin.Shadows.Value.ToString();
                if (gameCascades < 0) { gameCascades = urp.shadowCascadeCount; gameRes = urp.mainLightShadowmapResolution; gameAddl = HarmonyLib.Traverse.Create(urp).Field("m_AdditionalLightShadowsSupported").GetValue<bool>();
                    Plugin.Log.LogInfo($"Game shadows: distance {gameShadow}, cascades {gameCascades}, map {gameRes}, extra-light shadows {gameAddl}."); }
                if (mode == "Off") sd = 0f;
                else if (mode == "Reduced") sd = Mathf.Min(sd, 40f);
                if (mode != appliedMode)
                {
                    bool full = mode == "Full";
                    urp.shadowCascadeCount = full ? gameCascades : 1;
                    HarmonyLib.Traverse.Create(urp).Field("m_MainLightShadowmapResolution").SetValue((UnityEngine.Rendering.Universal.ShadowResolution)(full ? gameRes : Mathf.Min(gameRes, 1024)));
                    HarmonyLib.Traverse.Create(urp).Field("m_AdditionalLightShadowsSupported").SetValue(full && gameAddl);
                    appliedMode = mode; appliedShadow = -2f;
                    Plugin.Log.LogInfo($"Shadows {mode}.");
                }
                if (!Mathf.Approximately(sd, appliedShadow)) { urp.shadowDistance = sd; appliedShadow = sd; Plugin.Log.LogInfo($"Shadow distance {sd} (game: {gameShadow})."); }
            }

            int fog = Plugin.VolumetricFog.Value ? 1 : 0;
            if (fog != appliedFog && SetFeature("VolumetricFogFeature", fog == 1)) { appliedFog = fog; Plugin.Log.LogInfo($"Volumetric fog {(fog == 1 ? "on" : "off")}."); }

            int grass = Plugin.Grass.Value ? 1 : 0;
            if (grass != appliedGrass)
            {
                GrassRenderer.renderGrass = grass == 1 && SettingsPref.GetRenderGrassPref();
                appliedGrass = grass;
                Plugin.Log.LogInfo($"Grass {(grass == 1 ? "on (game setting decides)" : "off")}.");
            }
        }

        void LateUpdate()
        {
            // View distance: the game sets the camera far plane (100000); cap it in VR when asked.
            if (!Plugin.VrActive) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (cam != farCam) { farCam = cam; gameFar = cam.farClipPlane; capped = false; }
            if (Plugin.ViewDistance.Value <= 0f)
            {
                // Not capping: leave the far plane to the game (it raises it for giant events); undo our cap once.
                if (capped) { cam.farClipPlane = gameFar; capped = false; }
                return;
            }
            if (!capped || cam.farClipPlane > lastCap + 0.01f) gameFar = cam.farClipPlane;   // game changed it: follow
            float want = Mathf.Min(gameFar, Plugin.ViewDistance.Value * Mathf.Max(cam.transform.lossyScale.x, 1e-4f));
            if (!Mathf.Approximately(cam.farClipPlane, want)) cam.farClipPlane = want;
            lastCap = want; capped = true;
        }

        internal static bool SetFeature(string typeName, bool on)
        {
            var asset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            var list = asset == null ? null : AccessTools.Field(asset.GetType(), "m_RendererDataList")?.GetValue(asset) as ScriptableRendererData[];
            if (list == null) return false;
            bool found = false;
            foreach (var d in list)
                if (d != null)
                    foreach (var f in d.rendererFeatures)
                        if (f != null && f.GetType().Name == typeName) { f.SetActive(on); found = true; }
            return found;
        }
    }
}
