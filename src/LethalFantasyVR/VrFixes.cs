using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LethalFantasyVR
{
    public enum ArmsMode { FollowBody, FollowHead, Hidden }

    /// UI depth: the panel and the aim prompts are drawn on top of everything (ZTest Always) so walls
    /// never hide them, but in stereo that reads wrong when a wall is closer than the UI: you see the text
    /// "through" the wall. Pull the UI in front of the nearest surface instead (same angular size).
    internal static class UiDepth
    {
        internal static UnityEngine.Rendering.CompareFunction ZTest() =>
            Plugin.UiOcclude.Value ? UnityEngine.Rendering.CompareFunction.LessEqual : UnityEngine.Rendering.CompareFunction.Always;

        static readonly RaycastHit[] hits = new RaycastHit[16];

        /// Distance to use along dir: `want`, or a little in front of the nearest surface.
        internal static float Fit(Vector3 eye, Vector3 dir, float want, float scale)
        {
            if (!Plugin.UiAvoidWalls.Value) return want;
            Transform player = PlayerDriver.LocalPlayer != null ? PlayerDriver.LocalPlayer.transform : null;   // not .root: the player may sit under a scene root
            int n = Physics.SphereCastNonAlloc(eye, 0.05f * scale, dir, hits, want, ~0, QueryTriggerInteraction.Ignore);
            float best = want;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.distance <= 0f) continue;
                if (player != null && h.collider.transform.IsChildOf(player)) continue;   // our own body
                if (h.distance < best) best = h.distance;
            }
            return Mathf.Max(best * 0.85f, 0.12f * scale);
        }

        /// 1 = show the HUD, 0 = hidden: something (a body, a wall) is right in front of the eyes during
        /// gameplay. A flat HUD seen "through" a close object breaks the 3D effect, so it fades out.
        internal static float Fade = 1f;
        static int fadeFrame = -1;
        static string lastHit;

        internal static void UpdateFade(Camera cam)
        {
            if (fadeFrame == Time.frameCount) return;
            fadeFrame = Time.frameCount;
            float near = Plugin.UiHideCloserThan.Value, target = 1f;
            if (near > 0f && Cursor.lockState == CursorLockMode.Locked)   // menus always stay visible
            {
                float scale = Mathf.Max(cam.transform.lossyScale.x, 1e-4f);
                Transform player = PlayerDriver.LocalPlayer != null ? PlayerDriver.LocalPlayer.transform : null;
                int n = Physics.SphereCastNonAlloc(cam.transform.position, 0.15f * scale, cam.transform.forward, hits, near * scale, ~0, QueryTriggerInteraction.Collide);
                for (int i = 0; i < n; i++)
                {
                    var c = hits[i].collider;
                    if (c == null || (player != null && c.transform.IsChildOf(player))) continue;
                    if (hits[i].distance <= 0f) continue;   // already inside it at the start (zones, volumes)
                    if (c.isTrigger && c.bounds.extents.magnitude > 3f * scale) continue;   // big trigger zones
                    if (c.name != lastHit) { lastHit = c.name; Plugin.Log.LogInfo($"HUD hidden by: {c.name} ({(c.isTrigger ? "trigger" : "solid")}, {hits[i].distance:F2} m)"); }
                    target = 0f; break;
                }
            }
            Fade = Mathf.MoveTowards(Fade, target, Time.unscaledDeltaTime * (target < Fade ? 8f : 2f));
        }

        /// Smoothed: comes in fast (a wall appears), goes back out slowly.
        internal static float Smooth(ref float current, float target)
        {
            if (current <= 0f || target < current) current = Mathf.Lerp(current <= 0f ? target : current, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 30f));
            else current = Mathf.Lerp(current, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f));
            return current;
        }
    }

    /// The game's first-person arms hang off the camera, so in VR they swing with every head turn and
    /// look like they grow from your ears. FollowBody keeps them on the body's yaw (head pitch only).
    internal static class ArmsFix
    {
        static readonly AccessTools.FieldRef<PlayerAnimator, Quaternion> BaseRot = AccessTools.FieldRefAccess<PlayerAnimator, Quaternion>("baseArmsRotation");
        static readonly AccessTools.FieldRef<PlayerAnimator, bool> Inverse = AccessTools.FieldRefAccess<PlayerAnimator, bool>("inverseRotation");
        static PlayerAnimator hiddenOn;

        internal static void Apply(PlayerDriver player, Quaternion bodyRot, Quaternion headRot)
        {
            PlayerAnimator a;
            try { a = player.animator; } catch { return; }
            if (a == null) return;
            var mode = Plugin.Arms.Value;
            if (a.armsMeshRenderer != null)
            {
                bool hide = mode == ArmsMode.Hidden;
                if (hide && a.armsMeshRenderer.enabled) { a.armsMeshRenderer.enabled = false; hiddenOn = a; }
                else if (!hide && hiddenOn == a && !a.armsMeshRenderer.enabled) { a.armsMeshRenderer.enabled = true; hiddenOn = null; }
            }
            float drop = Plugin.ArmsDrop.Value;
            if (drop > 0f && mode != ArmsMode.Hidden)
            {
                // The game rewrites localPosition every LateUpdate, so this never accumulates.
                float scale = Camera.main != null ? Mathf.Max(Camera.main.transform.lossyScale.x, 1e-4f) : 1f;
                a.transform.position -= bodyRot * Vector3.up * (drop * scale);
            }
            if (mode != ArmsMode.FollowBody || Inverse(a)) return;   // game-driven arm animation: leave it
            float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, headRot.eulerAngles.x), -40f, 60f);
            a.transform.rotation = bodyRot * Quaternion.Euler(pitch, 0f, 0f) * BaseRot(a);
        }
    }

    /// Full-screen effect overlays of other mods (frost, snow veil) belong over your eyes, not on the
    /// floating UI panel (where they showed up as a frame around the HUD).
    internal static class EffectOverlays
    {
        static string lastList;
        static readonly HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal static bool Is(Canvas c)
        {
            string list = Plugin.HeadLockedOverlays.Value ?? "";
            if (list != lastList)
            {
                lastList = list; names.Clear();
                foreach (var s in list.Split(',')) { var t = s.Trim(); if (t.Length > 0) names.Add(t); }
            }
            return names.Contains(c.gameObject.name);
        }

        internal static void Attach(Canvas c, Camera cam)
        {
            if (cam == null) return;
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = cam;
            c.planeDistance = Mathf.Max(cam.nearClipPlane * 2f, 0.03f * Mathf.Max(cam.transform.lossyScale.x, 1e-4f));
        }
    }
}
