using HarmonyLib;

namespace LethalFantasyVR
{
    /// <summary>Comfort patches: game-driven camera motion the player's head did not make.</summary>
    [HarmonyPatch(typeof(CameraShake), nameof(CameraShake.Shake))]
    internal static class NoCameraShake
    {
        static bool Prefix() => !(Plugin.VrActive && Plugin.DisableCameraShake.Value);
    }
}

namespace LethalFantasyVR
{
    /// <summary>
    /// Optional switch: volumetric clouds off in VR through the game's own switch (same as Settings, Clouds).
    /// (The "green clouds" once blamed on them were the endless-ground effect; see SkyXR.)
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(OccaSoftware.Altos.Runtime.AltosSkyDirector), nameof(OccaSoftware.Altos.Runtime.AltosSkyDirector.UpdateCloudsRender))]
    internal static class CloudsOffInVr
    {
        static void Prefix(ref bool state)
        {
            if (Plugin.VrActive && !Plugin.VolumetricClouds.Value) state = false;
        }
    }
}

namespace LethalFantasyVR
{
    /// <summary>
    /// uGUI only handles clicks and keyboard navigation while EventSystem.isFocused. In VR Unity ties
    /// application focus to the XR session state, which without the SteamVR dashboard may never become
    /// "focused"; menus then ignore mouse and keys (only Escape, read directly by the game, works).
    /// The desktop window still has the real keyboard/mouse focus, so treat the EventSystem as focused.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(UnityEngine.EventSystems.EventSystem), nameof(UnityEngine.EventSystems.EventSystem.isFocused), HarmonyLib.MethodType.Getter)]
    internal static class UiAlwaysFocused
    {
        static void Postfix(ref bool __result)
        {
            if (Plugin.VrActive) __result = true;
        }
    }
}

namespace LethalFantasyVR
{
    /// <summary>
    /// In VR the desktop window shows one eye's view, so the OS pointer there does not line up with the
    /// UI panel and only misleads. Hide it; the panel draws its own cursor where clicks really land.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(UnityEngine.Cursor), nameof(UnityEngine.Cursor.visible), HarmonyLib.MethodType.Setter)]
    internal static class HideOsCursor
    {
        internal static bool GameWants = true;
        static void Prefix(ref bool value)
        {
            GameWants = value;
            if (Plugin.VrActive) value = false;
        }
    }
}

namespace LethalFantasyVR
{
    /// <summary>
    /// uGUI's GraphicRaycaster rescales the mouse position from the system resolution to Display.main's
    /// rendering size. In VR that rendering size is the eye texture, so the mouse lands on the wrong
    /// buttons (non-uniformly). Our UI renders to a screen-sized texture: use the raw position.
    /// </summary>
    [HarmonyLib.HarmonyPatch]
    internal static class UiMouseNoDisplayScale
    {
        internal static int Calls;
        static System.Reflection.MethodBase TargetMethod() =>
            HarmonyLib.AccessTools.Method(HarmonyLib.AccessTools.TypeByName("UnityEngine.UI.MultipleDisplayUtilities"), "RelativeMouseAtScaled");

        static bool Prefix(UnityEngine.Vector2 position, ref UnityEngine.Vector3 __result)
        {
            if (!Plugin.VrActive) return true;
            Calls++;
            __result = new UnityEngine.Vector3(position.x, position.y, 0f);
            return false;
        }
    }
}

namespace LethalFantasyVR
{
    /// <summary>
    /// With XR running, the native Camera.ScreenPointToRay of our (non-XR, render-texture) UI camera does not
    /// match how it renders, so uGUI's native hit test picks the wrong buttons. Measure that distortion
    /// (screen -> native ray -> canvas plane -> correct projection) and hand uGUI the pre-distorted mouse
    /// position, so its hit test lands where the cursor is drawn.
    /// </summary>
    [HarmonyLib.HarmonyPatch]
    internal static class UiHitFix
    {
        static bool Mine(UnityEngine.Camera c) => c != null && c == CanvasFixer.UiCamera && Plugin.VrActive;

        // Test against the rect's corners projected forward (WorldToScreenPoint matches the render).
        static bool Contains(UnityEngine.RectTransform rt, UnityEngine.Vector2 sp, UnityEngine.Camera cam, UnityEngine.Vector4 pad)
        {
            var r = rt.rect;
            float ax = r.xMin + pad.x, ay = r.yMin + pad.y, bx = r.xMax - pad.z, by = r.yMax - pad.w;
            UnityEngine.Vector2 P(float x, float y) => cam.WorldToScreenPoint(rt.TransformPoint(new UnityEngine.Vector3(x, y, 0f)));
            UnityEngine.Vector2 c0 = P(ax, ay), c1 = P(ax, by), c2 = P(bx, by), c3 = P(bx, ay);
            float s0 = Cross(c1 - c0, sp - c0), s1 = Cross(c2 - c1, sp - c1), s2 = Cross(c3 - c2, sp - c2), s3 = Cross(c0 - c3, sp - c3);
            return (s0 >= 0 && s1 >= 0 && s2 >= 0 && s3 >= 0) || (s0 <= 0 && s1 <= 0 && s2 <= 0 && s3 <= 0);
        }
        static float Cross(UnityEngine.Vector2 u, UnityEngine.Vector2 v) => u.x * v.y - u.y * v.x;

        internal static UnityEngine.Ray ManualRay(UnityEngine.Camera cam, UnityEngine.Vector2 sp)
        {
            var px = cam.pixelRect;
            float nx = 2f * (sp.x - px.x) / px.width - 1f, ny = 2f * (sp.y - px.y) / px.height - 1f;
            var inv = (cam.projectionMatrix * cam.worldToCameraMatrix).inverse;
            UnityEngine.Vector3 n = inv.MultiplyPoint(new UnityEngine.Vector3(nx, ny, -1f)), f = inv.MultiplyPoint(new UnityEngine.Vector3(nx, ny, 1f));
            return new UnityEngine.Ray(n, (f - n).normalized);
        }

        [HarmonyLib.HarmonyPatch(typeof(UnityEngine.RectTransformUtility), nameof(UnityEngine.RectTransformUtility.RectangleContainsScreenPoint),
            new[] { typeof(UnityEngine.RectTransform), typeof(UnityEngine.Vector2), typeof(UnityEngine.Camera), typeof(UnityEngine.Vector4) })]
        [HarmonyLib.HarmonyPrefix]
        static bool ContainsPublic(UnityEngine.RectTransform rect, UnityEngine.Vector2 screenPoint, UnityEngine.Camera cam, UnityEngine.Vector4 offset, ref bool __result)
        { if (!Mine(cam)) return true; __result = Contains(rect, screenPoint, cam, offset); return false; }

        [HarmonyLib.HarmonyPatch(typeof(UnityEngine.RectTransformUtility), "PointInRectangle")]
        [HarmonyLib.HarmonyPrefix]
        static bool ContainsPrivate(UnityEngine.Vector2 screenPoint, UnityEngine.RectTransform rect, UnityEngine.Camera cam, UnityEngine.Vector4 offset, ref bool __result)
        { if (!Mine(cam)) return true; __result = Contains(rect, screenPoint, cam, offset); return false; }

        [HarmonyLib.HarmonyPatch(typeof(UnityEngine.RectTransformUtility), nameof(UnityEngine.RectTransformUtility.ScreenPointToRay))]
        [HarmonyLib.HarmonyPrefix]
        static bool Ray(UnityEngine.Camera cam, UnityEngine.Vector2 screenPos, ref UnityEngine.Ray __result)
        { if (!Mine(cam)) return true; __result = ManualRay(cam, screenPos); return false; }
    }
}

namespace LethalFantasyVR
{
    /// <summary>
    /// VR best practice: give the game's own camera transform the head pose, not only the rendered view.
    /// The game aims, throws (GetCameraForwardDirectionLocal) and holds items relative to cameraTransform,
    /// which it rebuilds from the mouse every frame; after that, put the head rotation there so every game
    /// system agrees with where the player looks. VRRig still refines it right before rendering.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(PlayerDriver), "UpdateAimRealRotation", new[] { typeof(UnityEngine.Vector3) })]
    internal static class HeadDrivesGameCamera
    {
        static void Postfix(PlayerDriver __instance)
        {
            if (!Plugin.VrActive || !VRRig.HasHead || __instance != PlayerDriver.LocalPlayer || __instance.cameraTransform == null) return;
            if (!Plugin.LockHorizon.Value) return;   // the non-locked mode keeps the game's pitch under the head
            __instance.cameraTransform.localRotation = VRRig.LastHeadRot;
        }
    }
}

namespace LethalFantasyVR
{
    /// <summary>
    /// Optional snap turning: the body yaw from mouse / stick moves in fixed steps instead of smoothly.
    /// The game's own yaw (realRotation.y) is snapped, so movement direction follows the snapped view.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(PlayerDriver), "UpdateAimRealRotation", new[] { typeof(UnityEngine.Vector3) })]
    internal static class SnapTurn
    {
        static readonly HarmonyLib.AccessTools.FieldRef<PlayerDriver, UnityEngine.Vector3> RealRotation =
            HarmonyLib.AccessTools.FieldRefAccess<PlayerDriver, UnityEngine.Vector3>("realRotation");
        static float written = float.NaN, acc;

        static void Prefix(PlayerDriver __instance, ref UnityEngine.Vector3 realRotation)
        {
            float step = Plugin.SnapTurnDegrees.Value;
            if (!Plugin.VrActive || step <= 0f || __instance != PlayerDriver.LocalPlayer) { written = float.NaN; return; }
            ref var rr = ref RealRotation(__instance);
            if (float.IsNaN(written)) { written = rr.y; acc = 0f; }
            acc += UnityEngine.Mathf.DeltaAngle(written, rr.y);
            if (UnityEngine.Mathf.Abs(acc) >= step) { float s = UnityEngine.Mathf.Sign(acc) * step; written += s; acc -= s; }
            else if (UnityEngine.Mathf.Abs(UnityEngine.Mathf.DeltaAngle(written, rr.y)) > 90f) { written = rr.y; acc = 0f; }   // game set the yaw (teleport, cutscene)
            rr.y = written;
            realRotation.y = written;
        }
    }
}
