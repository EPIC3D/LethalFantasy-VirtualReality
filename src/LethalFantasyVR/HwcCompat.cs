using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LethalFantasyVR
{
    /// Soft compatibility with Handle With Care (LFPoke), patched from this side only (no change to that
    /// mod). It steers the flat-screen camera in two ways that do not work in a headset:
    ///  - it overwrites the camera rotation before rendering (glances, the nest view), which wiped out your
    ///    head rotation. In VR the glances are skipped (forced camera turns are uncomfortable) and the nest
    ///    view becomes the base your head looks around from.
    ///  - it zooms with the field of view (vore tease), which a headset ignores: moved the view forward instead.
    static class HwcCompat
    {
        static Type Runner;
        static FieldInfo nestW, zoom;
        static MethodInfo ease;
        static bool done;

        /// That mod may load after this one: called on every scene load until it is found (then patched once).
        internal static void TryPatch()
        {
            if (done) return;
            Runner = Find();
            if (Runner == null) return;
            done = true;
            nestW = AccessTools.Field(Runner, "_nestW"); zoom = AccessTools.Field(Runner, "_zoom"); ease = AccessTools.Method(Runner, "ZoomEase");
            var vt = AccessTools.Method(Runner, "ViewTurn");
            if (vt != null)
                try { new Harmony(Plugin.Guid + ".hwc").Patch(vt, postfix: new HarmonyMethod(typeof(HwcCompat), nameof(ViewTurnPostfix))); }
                catch (Exception e) { Plugin.Log.LogWarning("Handle With Care camera patch failed: " + e.Message); }
        }
        static Type Find()
        {
            // Only that mod's own assembly: AccessTools.TypeByName scans everything and trips over
            // assemblies with missing references (log noise).
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                if (a.GetName().Name == "LFPoke") { var t = a.GetType("LFPoke.PokeRunner", false); if (t != null) Plugin.Log.LogInfo("Handle With Care found: VR camera compatibility on."); return t; }
            return null;
        }
        static UnityEngine.Object inst;
        static float nextFind;
        static readonly RaycastHit[] hits = new RaycastHit[16];

        static UnityEngine.Object Instance()
        {
            if (inst == null && Runner != null && Time.unscaledTime >= nextFind)
            {
                nextFind = Time.unscaledTime + 2f;
                inst = UnityEngine.Object.FindObjectOfType(Runner);
            }
            return inst;
        }

        static float Get(FieldInfo f, object o) { try { return f != null && o != null ? (float)f.GetValue(o) : 0f; } catch { return 0f; } }

        static void ViewTurnPostfix(object __instance, ref Quaternion rot, ref bool __result)
        {
            if (__instance is UnityEngine.Object o) inst = o;   // its runner may be hidden from FindObjectOfType
            if (!Plugin.VrActive || !__result) return;
            if (Get(nestW, __instance) > 0f && VRRig.HasHead) rot = rot * VRRig.LastHeadRot;   // nest: her view + your head
            else __result = false;   // glances: leave the view to your head
        }

        /// Forward offset (camera-local units) standing in for the mod's FOV zoom.
        internal static float ZoomDolly(Camera cam, float scale)
        {
            if (zoom == null || ease == null) return 0f;
            var o = Instance();
            float z = Get(zoom, o);
            if (z <= 0f) return 0f;
            float e;
            try { e = (float)ease.Invoke(null, new object[] { z }); } catch { return 0f; }
            float k = Mathf.Clamp01(0.9f * e);   // the mod's FOV goes down to (1 - 0.9 * ease) of normal
            if (k <= 0f) return 0f;
            // Getting as much closer as the zoom would magnify: what you look at fills the same part of the view.
            Transform player = PlayerDriver.LocalPlayer != null ? PlayerDriver.LocalPlayer.transform : null;
            Vector3 from = cam.transform.parent != null ? cam.transform.parent.position : cam.transform.position;
            Vector3 dir = cam.transform.parent != null ? cam.transform.parent.forward : cam.transform.forward;
            float d = 1.5f * scale;
            int n = Physics.RaycastNonAlloc(from, dir, hits, 4f * scale, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null || hits[i].distance <= 0f || (player != null && c.transform.IsChildOf(player))) continue;
                d = Mathf.Min(d, hits[i].distance);
            }
            float move = Mathf.Min(d * k, d - 0.12f * scale);
            return Mathf.Max(0f, move) / scale;
        }
    }
}
