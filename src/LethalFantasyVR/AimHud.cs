using System.Collections.Generic;
using UnityEngine;

namespace LethalFantasyVR
{
    /// <summary>
    /// Optional (UI.SplitAimPrompts): the aim-related HUD pieces (crosshair, grab/point icons, "Press E"
    /// prompts, progress ring) move to a small world-space canvas locked to the centre of the view, so they
    /// line up with what the head aims at. The rest of the HUD stays on the calmer floating panel.
    /// </summary>
    internal sealed class AimHud : MonoBehaviour
    {
        static float fit;
        internal static bool Active;
        Canvas aim; CanvasGroup aimGroup;
        readonly List<(RectTransform rt, Transform parent, int index)> moved = new List<(RectTransform, Transform, int)>();
        GameUI ui;

        void LateUpdate()
        {
            bool want = Plugin.VrActive && Plugin.SplitAimPrompts.Value && GameUI.Instance != null && Camera.main != null;
            if (!want || GameUI.Instance != ui) Restore();
            Active = want;
            if (!want) return;
            ui = GameUI.Instance;
            Ensure();
            if (moved.Count == 0) Move(ui);

            // Follow the HUD's visibility (menus fade it out).
            aimGroup.alpha = ui.canvasGroup != null ? ui.canvasGroup.alpha : 1f;
            aim.enabled = ui.canvas == null || ui.canvas.enabled;
        }

        // Positioned right before rendering, after VRRig applied the head pose.
        void OnEnable() => Application.onBeforeRender += Place;
        void OnDisable() { Application.onBeforeRender -= Place; Restore(); }

        void Place()
        {
            if (!Active || aim == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            float scale = Mathf.Max(cam.transform.lossyScale.x, 1e-4f);
            // Same angular size as on the panel, but closer (fewer walls in between).
            float d = 0.6f * scale, w = Plugin.UiWidth.Value * scale * 0.6f / Mathf.Max(Plugin.UiDistance.Value, 0.1f);
            UiDepth.UpdateFade(cam);
            aimGroup.alpha = (ui.canvasGroup != null ? ui.canvasGroup.alpha : 1f) * UiDepth.Fade;
            var t = aim.transform;
            float fd = UiDepth.Smooth(ref fit, UiDepth.Fit(cam.transform.position, cam.transform.forward, d, scale));
            t.SetPositionAndRotation(cam.transform.position + cam.transform.forward * fd, cam.transform.rotation);
            t.localScale = Vector3.one * (w / 1920f * fd / d);   // same angular size when pulled in
        }

        void Ensure()
        {
            if (aim != null) return;
            var go = new GameObject("LFVR_AimCanvas") { layer = 5, hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            aim = go.AddComponent<Canvas>();
            aim.renderMode = RenderMode.WorldSpace;
            aim.sortingOrder = 32000;
            ((RectTransform)go.transform).sizeDelta = new Vector2(1920f, 1080f);
            aimGroup = go.AddComponent<CanvasGroup>();
            aimGroup.blocksRaycasts = false; aimGroup.interactable = false;
        }

        void Move(GameUI g)
        {
            var list = new List<Transform>();
            void Add(Component c) { if (c != null) list.Add(c.transform); }
            void AddGo(GameObject o) { if (o != null) list.Add(o.transform); }
            Add(g.targetItemPromptTextMesh); Add(g.heldItemPromptTextMesh);
            AddGo(g.crosshairGameObject); AddGo(g.grabGameObject); AddGo(g.pointingGameObject); AddGo(g.progressParent);
            foreach (var tr in list)
            {
                if (!(tr is RectTransform rt) || rt.parent == null) continue;
                moved.Add((rt, rt.parent, rt.GetSiblingIndex()));
                // Keep the same canvas-space placement: convert to the aim canvas (same 1920x1080 reference).
                var canvasRt = (RectTransform)g.canvas.transform;
                Vector3 local = canvasRt.InverseTransformPoint(rt.position);
                Vector3 s = rt.lossyScale; float cs = canvasRt.lossyScale.x;
                rt.SetParent(aim.transform, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = local;
                rt.localScale = cs > 0f ? s / cs : Vector3.one;
                rt.localRotation = Quaternion.identity;
            }
            Plugin.Log.LogInfo($"Aim HUD: moved {moved.Count} element(s) to the view centre.");
        }

        void Restore()
        {
            foreach (var (rt, parent, index) in moved)
                if (rt != null && parent != null) { rt.SetParent(parent, true); rt.SetSiblingIndex(index); }
            moved.Clear();
            Active = false;
        }
    }
}
