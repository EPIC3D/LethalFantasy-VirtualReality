using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LethalFantasyVR
{
    /// <summary>
    /// Screen-space overlay canvases are not drawn in the headset. They are redirected to a hidden,
    /// non-XR UI camera that renders them into a texture the size of the game window; that texture is
    /// shown on a panel floating in front of the player. The panel follows the body (position and yaw),
    /// not the head, so you can look around it. Because the UI camera has exactly the window's size, the
    /// game's normal mouse input lands on the right buttons; a cursor dot is drawn on the panel.
    /// </summary>
    internal class CanvasFixer : MonoBehaviour
    {
        static readonly HashSet<Canvas> ours = new HashSet<Canvas>();
        float next;
        static Camera uiCam;
        static Quaternion hudRot;
        static bool hudInit, catchUp;
        internal static Camera UiCamera => uiCam;
        static RectTransform calib;
        internal static RectTransform CalibrationRect => calib;
        internal static RenderTexture rt;
        Transform panel, cursor;
        static readonly HashSet<Canvas> behind = new HashSet<Canvas>();
        Material panelMat;

        void Update()
        {
            if (!Plugin.VrActive || Plugin.Ui.Value == UiMode.Off) return;
            EnsureRig();
            if (Time.unscaledTime >= next)
            {
                next = Time.unscaledTime + 0.5f;
                Redirect();
            }
        }

        // Placed just before rendering, after VRRig has applied the head pose (VRRig is added first, so its
        // onBeforeRender handler runs first). In LateUpdate the camera still has the mouse-only rotation.
        void OnEnable() => Application.onBeforeRender += BeforeRender;
        void OnDisable() => Application.onBeforeRender -= BeforeRender;
        void BeforeRender()
        {
            if (!Plugin.VrActive || panel == null) return;
            PlacePanel();
        }

        void EnsureRig()
        {
            int w = Mathf.Max(Screen.width, 64), h = Mathf.Max(Screen.height, 64);
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null) rt.Release();
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "LFVR_UI" };
                rt.Create();
                if (uiCam != null) uiCam.targetTexture = rt;
                if (panelMat != null) panelMat.mainTexture = rt;
            }
            if (uiCam == null)
            {
                var go = new GameObject("LFVR_UICamera") { hideFlags = HideFlags.HideAndDontSave };
                DontDestroyOnLoad(go);
                go.transform.position = new Vector3(0f, -50000f, 0f);   // far from the world: renders only UI
                uiCam = go.AddComponent<Camera>();
                uiCam.stereoTargetEye = StereoTargetEyeMask.None;
                uiCam.clearFlags = CameraClearFlags.SolidColor;
                uiCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                uiCam.cullingMask = 1 << 5;   // UI layer; widened in Redirect() to the canvases' layers
                uiCam.nearClipPlane = 0.01f;
                uiCam.farClipPlane = 1000f;
                uiCam.depth = -100f;
                uiCam.targetTexture = rt;
                go.AddComponent<OccaSoftware.Altos.Runtime.DisableAltosRendering>();   // no sky in the UI texture
                var data = uiCam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = false;
                data.renderShadows = false;
                data.requiresDepthOption = CameraOverrideOption.Off;
                data.requiresColorOption = CameraOverrideOption.Off;
            }
            if (cursor == null)
            {
                // The cursor lives on a canvas rendered by the UI camera itself, so it sits exactly where uGUI raycasts.
                var cgo = new GameObject("LFVR_CursorCanvas") { hideFlags = HideFlags.HideAndDontSave };
                DontDestroyOnLoad(cgo);
                cgo.layer = 5;
                var cc = cgo.AddComponent<Canvas>();
                cc.renderMode = RenderMode.ScreenSpaceCamera;
                cc.worldCamera = uiCam;
                cc.planeDistance = 1f;
                cc.sortingOrder = 32767;
                var img = new GameObject("LFVR_Cursor", typeof(RectTransform)).AddComponent<UnityEngine.UI.Image>();
                img.raycastTarget = false;
                img.sprite = ArrowSprite();
                img.color = Color.white;
                cursor = img.transform;
                calib = (RectTransform)cgo.transform;   // full-screen canvas rect: reference for UiMouseRemap
                cursor.SetParent(cgo.transform, false);
                var r = (RectTransform)cursor;
                r.anchorMin = r.anchorMax = Vector2.zero;
                r.pivot = new Vector2(0f, 1f);   // hotspot = arrow tip

                // One-line gamepad help at the bottom of the panel (menus only).
                hint = new GameObject("LFVR_PadHint", typeof(RectTransform)).AddComponent<UnityEngine.UI.Text>();
                hint.raycastTarget = false;
                hint.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                hint.alignment = TextAnchor.MiddleCenter;
                hint.color = new Color(1f, 1f, 1f, 0.9f);
                hint.gameObject.AddComponent<UnityEngine.UI.Outline>().effectColor = Color.black;
                hint.transform.SetParent(cgo.transform, false);
                var hr = hint.rectTransform;
                hr.anchorMin = new Vector2(0f, 0f); hr.anchorMax = new Vector2(1f, 0f);
                hr.pivot = new Vector2(0.5f, 0f);
                hr.anchoredPosition = new Vector2(0f, rt.height * 0.02f);
                hr.sizeDelta = new Vector2(0f, rt.height * 0.05f);
                hint.fontSize = Mathf.RoundToInt(rt.height * 0.028f);
            }
            if (panel == null)
            {
                var shader = Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default");
                panelMat = new Material(shader) { mainTexture = rt, renderQueue = 4000 };
                panelMat.SetInt("unity_GUIZTestMode", (int)UiDepth.ZTest());
                panel = MakeQuad("LFVR_UIPanel", panelMat).transform;
            }
        }

        static GameObject MakeQuad(string name, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(go);
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        void Redirect()
        {
            ours.RemoveWhere(c => c == null);
            behind.RemoveWhere(c => c == null);
            int mask = uiCam.cullingMask;
            foreach (var c in FindObjectsOfType<Canvas>())
            {
                if (!c.isRootCanvas) continue;
                if (EffectOverlays.Is(c)) { ours.Remove(c); if (c.worldCamera != Camera.main || c.renderMode != RenderMode.ScreenSpaceCamera) EffectOverlays.Attach(c, Camera.main); continue; }
                if (c.renderMode == RenderMode.ScreenSpaceOverlay) ours.Add(c);
                // Camera-space canvases on the game camera stay there: they hold 3D content (held items in the
                // hand, Bag/Crucible) that must move with the view, not sit on the flat panel.
                else if (!ours.Contains(c)) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = uiCam;
                // Overlay canvases were drawn (and hit-tested) above every camera canvas: keep that order by
                // putting former camera canvases farther from the UI camera (uGUI sorts hits by distance first).
                c.planeDistance = behind.Contains(c) ? 2f : 1f;
                mask |= 1 << c.gameObject.layer;
            }
            uiCam.cullingMask = mask;
        }

        /// <summary>In front of the player at the recentered forward direction, following body yaw only.</summary>
        float meshW, meshH, meshD, panelFit;
        static CanvasFixer live;

        /// Screen point (mouse pixels) -> the world point where it shows on the curved panel, as a ray from
        /// the eye. Lets flat-screen mouse code (e.g. other mods' pokes) hit what the panel cursor points at.
        internal static bool PanelRay(Vector3 screen, out Ray ray)
        {
            ray = default;
            var f = live;
            if (f == null || f.panel == null || f.meshD <= 0f || Screen.width <= 0 || Screen.height <= 0) return false;
            float t = screen.x / Screen.width, v = screen.y / Screen.height;
            float a = (t - 0.5f) * (f.meshW / f.meshD);
            var local = new Vector3(Mathf.Sin(a) * f.meshD, (v - 0.5f) * f.meshH, Mathf.Cos(a) * f.meshD);
            Vector3 eye = f.panel.position, p = f.panel.TransformPoint(local);
            if ((p - eye).sqrMagnitude < 1e-10f) return false;
            ray = new Ray(eye, (p - eye).normalized);
            return true;
        }
        Mesh curve;

        void BuildCurve(float w, float h, float d)
        {
            meshW = w; meshH = h; meshD = d;
            const int n = 32;
            float arc = w / d;   // radians, arc length = panel width
            var v = new Vector3[(n + 1) * 2]; var uv = new Vector2[v.Length]; var tri = new int[n * 6];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, a = (t - 0.5f) * arc;
                float x = Mathf.Sin(a) * d, z = Mathf.Cos(a) * d;
                v[i * 2] = new Vector3(x, -h * 0.5f, z); v[i * 2 + 1] = new Vector3(x, h * 0.5f, z);
                uv[i * 2] = new Vector2(t, 0f); uv[i * 2 + 1] = new Vector2(t, 1f);
                if (i < n) { int k = i * 6, b = i * 2; tri[k] = b; tri[k + 1] = b + 1; tri[k + 2] = b + 2; tri[k + 3] = b + 2; tri[k + 4] = b + 1; tri[k + 5] = b + 3; }
            }
            if (curve == null) { curve = new Mesh { name = "LFVR_UICurve" }; curve.hideFlags = HideFlags.HideAndDontSave; }
            curve.Clear(); curve.vertices = v; curve.uv = uv; curve.triangles = tri;
            curve.RecalculateNormals(); curve.bounds = new Bounds(Vector3.forward * d, new Vector3(w * 2f, h * 2f, d * 2f));
            panel.GetComponent<MeshFilter>().sharedMesh = curve;
        }

        void PlacePanel()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (panelMat != null)
            {
                panelMat.SetInt("unity_GUIZTestMode", (int)UiDepth.ZTest());   // live toggle
                UiDepth.UpdateFade(cam);
                panelMat.color = new Color(1f, 1f, 1f, UiDepth.Fade);
            }
            float scale = Mathf.Max(cam.transform.lossyScale.x, 1e-4f);
            Transform body = cam.transform.parent != null ? cam.transform.parent : cam.transform;
            var player = PlayerDriver.LocalPlayer;
            if (player != null && player.cameraTransform != null && player.cameraTransform.parent != null)
                body = player.cameraTransform.parent;   // rotationTransform: body yaw from mouse / stick
            Quaternion yaw = Quaternion.Euler(0f, body.eulerAngles.y, 0f);
            float dist = Plugin.UiDistance.Value * scale;
            float width = Plugin.UiWidth.Value * scale;
            float height = width * rt.height / rt.width;
            Vector3 eye = body == cam.transform ? cam.transform.position : body.position + Vector3.up * (cam.transform.position.y - body.position.y);
            // Gameplay (cursor locked): follow the gaze closely so HUD and "Press E" prompts stay centred.
            // Menus / dialogue (cursor visible): stay put, level, while the gaze is anywhere on the panel; only
            // catch up once the gaze leaves it past its edge.
            eye = cam.transform.position;
            bool locked = Cursor.lockState == CursorLockMode.Locked && !AimHud.Active;   // split HUD: panel floats calmly
            Vector3 fwd = cam.transform.forward;
            Quaternion target = locked ? Quaternion.LookRotation(fwd, Vector3.up) : Quaternion.Euler(0f, Quaternion.LookRotation(fwd, Vector3.up).eulerAngles.y, 0f);
            if (!hudInit) { hudRot = target; hudInit = true; }
            if (locked) catchUp = true;
            else
            {
                float halfW = Mathf.Rad2Deg * width / dist * 0.5f, halfH = Mathf.Rad2Deg * Mathf.Atan2(height * 0.5f, dist);
                Vector3 local = Quaternion.Inverse(hudRot) * fwd;
                float dYaw = Mathf.Abs(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg);
                if (dYaw > halfW + 8f || Mathf.Abs(Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg) > halfH + 25f) catchUp = true;
            }
            if (catchUp)
            {
                hudRot = Quaternion.Slerp(hudRot, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * (locked ? 25f : 3f)));
                if (!locked && Quaternion.Angle(hudRot, target) < 2f) catchUp = false;
            }
            // Curved panel: a cylinder segment around the eye, so the edges face the viewer.
            if (!Mathf.Approximately(width, meshW) || !Mathf.Approximately(height, meshH) || !Mathf.Approximately(dist, meshD)) BuildCurve(width, height, dist);
            panel.SetPositionAndRotation(eye, hudRot);
            live = this;
            // Closer than a wall in front of it (the cylinder scales around the eye: same angular size).
            float fit = UiDepth.Smooth(ref panelFit, UiDepth.Fit(eye, hudRot * Vector3.forward, dist, scale));
            panel.localScale = Vector3.one * Mathf.Clamp01(fit / dist);

            Vector2 m = Input.mousePosition;
            bool show = HideOsCursor.GameWants && Cursor.lockState != CursorLockMode.Locked && m.x >= 0 && m.y >= 0 && m.x <= Screen.width && m.y <= Screen.height;
            cursor.gameObject.SetActive(show);
            if (show)
            {
                var r = (RectTransform)cursor;
                float k = rt.width / (float)Screen.width;   // canvas pixels per screen pixel
                r.anchoredPosition = m * k;
                r.sizeDelta = Vector2.one * (rt.height * 0.035f);
            }
            bool pad = PadInfo.Connected(out bool xbox) && Cursor.lockState != CursorLockMode.Locked;
            hint.gameObject.SetActive(pad);
            if (pad)
                hint.text = xbox
                    ? "Stick / D-pad: cursor     A: select     B: back     Right stick: scroll     Start: pause"
                    : "Stick / D-pad: cursor     Cross: select     Circle: back     Right stick: scroll     Options: pause";
        }

        UnityEngine.UI.Text hint;

        // White arrow with a black border, tip at the top-left corner.
        static Sprite ArrowSprite()
        {
            const int S = 64;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[S * S];
            // Arrow polygon in "down from the tip" coordinates (x right, y down), 0..1.
            var poly = new[] { new Vector2(0f, 0f), new Vector2(0f, 0.85f), new Vector2(0.22f, 0.65f), new Vector2(0.38f, 1f),
                               new Vector2(0.52f, 0.94f), new Vector2(0.37f, 0.6f), new Vector2(0.65f, 0.6f) };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    var p = new Vector2((x + 0.5f) / S, 1f - (y + 0.5f) / S);
                    float d = Inside(poly, p) ? -EdgeDist(poly, p) : EdgeDist(poly, p);
                    Color32 c = new Color32(0, 0, 0, 0);
                    if (d < -0.045f) c = new Color32(255, 255, 255, 255);
                    else if (d < 0.01f) c = new Color32(0, 0, 0, 255);
                    else if (d < 0.025f) c = new Color32(0, 0, 0, 120);
                    px[y * S + x] = c;
                }
            t.SetPixels32(px); t.Apply();
            return Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0f, 1f));
        }

        static bool Inside(Vector2[] v, Vector2 p)
        {
            bool c = false;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
                if ((v[i].y > p.y) != (v[j].y > p.y) && p.x < (v[j].x - v[i].x) * (p.y - v[i].y) / (v[j].y - v[i].y) + v[i].x) c = !c;
            return c;
        }

        static float EdgeDist(Vector2[] v, Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
            {
                Vector2 a = v[j], b = v[i], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }
    }
}
