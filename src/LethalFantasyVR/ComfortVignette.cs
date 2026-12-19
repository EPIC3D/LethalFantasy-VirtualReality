using UnityEngine;
using UnityEngine.Rendering;

namespace LethalFantasyVR
{
    /// <summary>
    /// Comfort vignette: while the player moves or turns, the edges of the view fade to black (a head-locked
    /// ring drawn on top of everything). Peripheral motion is the main trigger of VR sickness.
    /// </summary>
    internal sealed class ComfortVignette : MonoBehaviour
    {
        Transform ring; Material mat; Mesh mesh;
        Vector3 lastPos; float lastYaw, amount; bool hasLast;

        void OnEnable() => Application.onBeforeRender += Place;
        void OnDisable() => Application.onBeforeRender -= Place;

        void Update()
        {
            float strength = Plugin.VignetteStrength.Value;
            var p = PlayerDriver.LocalPlayer;
            float target = 0f;
            if (Plugin.VrActive && strength > 0f && p != null && p.cameraTransform != null && p.cameraTransform.parent != null && Time.unscaledDeltaTime > 0f)
            {
                Transform body = p.cameraTransform.parent;
                float scale = Mathf.Max(body.lossyScale.x, 1e-4f);
                Vector3 pos = body.position; float yaw = body.eulerAngles.y;
                if (hasLast)
                {
                    Vector3 d = pos - lastPos; d.y = 0f;
                    float speed = d.magnitude / scale / Time.unscaledDeltaTime;                 // m/s at normal size
                    float turn = Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / Time.unscaledDeltaTime; // deg/s
                    if (speed < 50f) target = Mathf.Clamp01(Mathf.Max(speed / 3f, turn / 120f));   // ignore teleports
                }
                lastPos = pos; lastYaw = yaw; hasLast = true;
            }
            else hasLast = false;
            // Fade in fast, out slowly.
            float k = target > amount ? 8f : 2.5f;
            amount = Mathf.Lerp(amount, target * strength, 1f - Mathf.Exp(-Time.unscaledDeltaTime * k));
        }

        void Place()
        {
            var cam = Camera.main;
            bool show = Plugin.VrActive && amount > 0.01f && cam != null;
            if (!show) { if (ring != null) ring.gameObject.SetActive(false); return; }
            if (ring == null) Build();
            ring.gameObject.SetActive(true);
            float scale = Mathf.Max(cam.transform.lossyScale.x, 1e-4f);
            float d = 0.25f * scale;
            ring.SetPositionAndRotation(cam.transform.position + cam.transform.forward * d, cam.transform.rotation);
            // Inner radius shrinks with the amount: 0 -> clear view, 1 -> about a 60 degree window.
            float inner = Mathf.Lerp(1.4f, 0.32f, amount) * d;
            ring.localScale = new Vector3(inner, inner, inner);
        }

        void Build()
        {
            var go = new GameObject("LFVR_Vignette") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            ring = go.transform;
            // Ring in units of the inner radius: inner edge transparent at r=1, opaque from r=1.8 out to r=8.
            const int n = 48;
            float[] radii = { 1f, 1.8f, 8f };
            float[] alpha = { 0f, 1f, 1f };
            var v = new Vector3[n * 3]; var c = new Color[v.Length]; var tri = new int[n * 12];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                for (int r = 0; r < 3; r++) { v[i * 3 + r] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radii[r]; c[i * 3 + r] = new Color(0f, 0f, 0f, alpha[r]); }
                int j = (i + 1) % n, t = i * 12;
                for (int r = 0; r < 2; r++)
                {
                    int a0 = i * 3 + r, a1 = i * 3 + r + 1, b0 = j * 3 + r, b1 = j * 3 + r + 1;
                    tri[t++] = a0; tri[t++] = b0; tri[t++] = a1; tri[t++] = a1; tri[t++] = b0; tri[t++] = b1;
                }
            }
            mesh = new Mesh { name = "LFVR_VignetteMesh", vertices = v, colors = c, triangles = tri, hideFlags = HideFlags.HideAndDontSave };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 20f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mat = new Material(Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default")) { renderQueue = 5000 };
            mat.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
        }
    }
}
