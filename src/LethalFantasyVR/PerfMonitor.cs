using System.Collections.Generic;
using System.Linq;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.XR;

namespace LethalFantasyVR
{
    /// <summary>Logs frame rate, worst frame and (when the runtime reports them) GPU time and dropped frames.</summary>
    internal class PerfMonitor : MonoBehaviour
    {
        float t0, worst;
        ProfilerRecorder mainRec, renderRec, loopRec;
        double mainSum, renderSum, loopSum;

        void OnEnable()
        {
            mainRec = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            renderRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Render Thread", 15);
            loopRec = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "PlayerLoop", 15);
            // Every wait / XR marker the runtime exposes: main-thread time minus waits = real CPU cost.
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            foreach (var h in handles)
            {
                var desc = ProfilerRecorderHandle.GetDescription(h);
                string n = desc.Name;
                if (desc.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue;
                if (!(n.Contains("Wait") || n.StartsWith("XR") || n.Contains("Present") || n == "Gfx.ProcessCommands" || n == "Camera.Render" || n == "Inl_RenderCameraStack" || n == "Update.ScriptRunBehaviourUpdate" || n == "PreLateUpdate.ScriptRunBehaviourLateUpdate" || n == "FixedUpdate.PhysicsFixedUpdate")) continue;
                if (extra.Count >= 40) break;
                extra.Add(n, (ProfilerRecorder.StartNew(desc.Category, n, 15), 0));
            }
        }

        readonly Dictionary<string, (ProfilerRecorder rec, double sum)> extra = new Dictionary<string, (ProfilerRecorder, double)>();

        void OnDisable() { mainRec.Dispose(); renderRec.Dispose(); loopRec.Dispose(); foreach (var e in extra.Values) e.rec.Dispose(); extra.Clear(); }

        static double Ms(ProfilerRecorder r) => r.Valid && r.Count > 0 ? r.LastValue / 1e6 : 0;
        int frames, droppedStart = -1;

        void Update()
        {
            if (Plugin.PerfLogSeconds.Value <= 0f) return;
            float dt = Time.unscaledDeltaTime;
            frames++;
            mainSum += Ms(mainRec); renderSum += Ms(renderRec); loopSum += Ms(loopRec);
            foreach (var k in extra.Keys.ToList()) { var e = extra[k]; extra[k] = (e.rec, e.sum + Ms(e.rec)); }
            if (dt > worst) worst = dt;
            float span = Time.unscaledTime - t0;
            if (span < Plugin.PerfLogSeconds.Value) return;

            var d = XRBoot.Display;
            string gpu = d != null && XRStats.TryGetGPUTimeLastFrame(out float g) ? $", GPU {g:F1} ms" : "";
            string drop = "";
            if (d != null && XRStats.TryGetDroppedFrameCount(out int dc))
            {
                if (droppedStart >= 0) drop = $", dropped {dc - droppedStart}";
                droppedStart = dc;
            }
            Plugin.Log.LogInfo($"Perf: {frames / span:F1} fps, worst {worst * 1000f:F1} ms{gpu}{drop}, CPU main {mainSum / frames:F1} / loop {loopSum / frames:F1} / render {renderSum / frames:F1} ms{(mainRec.Valid ? "" : " (main n/a)")}{(renderRec.Valid ? "" : " (render n/a)")}, clouds {(Plugin.VolumetricClouds.Value ? "on" : "off")}");
            var top = extra.Where(e => e.Value.sum / frames >= 0.3).OrderByDescending(e => e.Value.sum).Select(e => $"{e.Key} {e.Value.sum / frames:F1}");
            Plugin.Log.LogInfo("Perf " + FrameTimer.Report());
            foreach (var k in extra.Keys.ToList()) extra[k] = (extra[k].rec, 0);
            t0 = Time.unscaledTime; frames = 0; worst = 0f; mainSum = renderSum = loopSum = 0;
        }
    }
}
