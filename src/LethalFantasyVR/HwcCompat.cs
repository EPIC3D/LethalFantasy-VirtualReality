using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LethalFantasyVR
{
    /// Soft compatibility with Handle With Care (HandleWithCare.dll, before 0.11.0 LFPoke.dll), patched from this side only (no change to that
    /// mod). It steers the flat-screen camera in two ways that do not work in a headset:
    ///  - it overwrites the camera rotation before rendering (glances, the nest view), which wiped out your
    ///    head rotation. In VR the glances are skipped (forced camera turns are uncomfortable) and the nest
    ///    view becomes the base your head looks around from. The same for its scenes that move your eyes
    ///    elsewhere (lying in bed, on her chest, under her foot; 0.11.0): the scene's direction, kept level.
    ///  - it zooms with the field of view (vore tease), which a headset ignores: moved the view forward instead.
    static class HwcCompat
    {
        static Type Runner;
        static FieldInfo nestW, zoom, bedW, bedRot;   // bed*: 0.11.0 and later, null before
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
            if (Runner.Assembly.GetName().Name != "LFPoke") { bedW = AccessTools.Field(Runner, "_bsW"); bedRot = AccessTools.Field(Runner, "_bsRot"); }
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
            {
                string n = a.GetName().Name;
                if (n != "HandleWithCare" && n != "LFPoke") continue;   // renamed in 0.11.0; the type kept its name
                var t = a.GetType("LFPoke.PokeRunner", false);
                if (t == null) continue;
                Plugin.Log.LogInfo($"Handle With Care found ({n} {a.GetName().Version}): VR camera compatibility on.");
                return t;
            }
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

        static void ViewTurnPostfix(object __instance, Camera __0, ref Quaternion rot, ref bool __result)
        {
            if (__instance is UnityEngine.Object o) inst = o;   // its runner may be hidden from FindObjectOfType
            if (!Plugin.VrActive || !__result) return;
            float bed = Get(bedW, __instance);
            if (bed <= 0f) hasBedYaw = false;
            if (Get(nestW, __instance) > 0f && VRRig.HasHead) rot = rot * VRRig.LastHeadRot;   // nest: her view + your head
            else if (bed > 0f && VRRig.HasHead && BedBase(__instance, __0, bed, out var b)) rot = b * VRRig.LastHeadRot;
            else { __result = false; rot = __0.transform.rotation; }   // glances: leave the view (and that mod's mouse ray) to your head
        }

        static bool hasBedYaw;
        static float bedYaw;

        /// The base your head looks around from while that mod has your eyes elsewhere: from your body's
        /// direction to the scene's as it fades in. Only its yaw (level horizon), and held: the scene's
        /// rocking and shaking stay out of your view; a real change of direction is taken over at once.
        static bool BedBase(object runner, Camera cam, float w, out Quaternion b)
        {
            b = Quaternion.identity;
            var ct = cam.transform.parent;
            if (bedRot == null || ct == null) return false;
            Quaternion scene;
            try { scene = (Quaternion)bedRot.GetValue(runner); } catch { return false; }
            Vector3 f = scene * Vector3.forward;
            if (Mathf.Abs(f.y) > 0.9f) f = scene * (f.y > 0f ? Vector3.down : Vector3.up);   // looking straight up / down: where the top of the head points away from
            float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            if (!hasBedYaw || Mathf.Abs(Mathf.DeltaAngle(bedYaw, yaw)) > 40f) { bedYaw = yaw; hasBedYaw = true; }
            Quaternion body = ct.rotation * Quaternion.Inverse(VRRig.LastHeadRot);   // as VRRig set it this frame
            b = Quaternion.Slerp(body, Quaternion.Euler(0f, bedYaw, 0f), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(w)));
            return true;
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
