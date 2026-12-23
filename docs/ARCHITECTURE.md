# Architecture

How LethalFantasy VR fits into the game and what else it needs on the PC. Diagrams are Mermaid (GitHub renders them).

## 1. The whole picture

```mermaid
flowchart TB
    subgraph PC["Windows PC"]
        subgraph Game["Lethal Fantasy (Unity 2022.3, URP, Mono) — built without XR"]
            BepInEx["BepInEx 5<br/>(doorstop + Harmony)"]
            Pre["LFVR.Preloader.dll<br/>(BepInEx patcher)"]
            Plugin["LFVR.dll<br/>(the VR plugin)"]
            UXR["Unity.XR.OpenXR.dll<br/>Unity.XR.Management.dll<br/>(shipped with the mod)"]
            Native["UnityOpenXR.dll<br/>openxr_loader.dll<br/>UnitySubsystems manifests"]
            GameCode["Game code<br/>PlayerDriver, Camera.main,<br/>URP renderer features, Altos sky/clouds, UI canvases"]
        end

        subgraph Optional["Optional mods (soft links, reflection only)"]
            HWC["Handle With Care<br/>(LFPoke.dll)"]
            Pad["LethalFantasy Gamepad<br/>(LFGamepad.dll)"]
        end

        Runtime["Active OpenXR runtime<br/>SteamVR · Meta (Link / Air Link) · Virtual Desktop · WMR"]
        Driver["Headset driver<br/>e.g. iVRy (PSVR) under SteamVR"]
    end

    HMD["Headset<br/>Quest 3/3S · PSVR · any OpenXR HMD"]

    BepInEx -->|"before Unity scans subsystems"| Pre
    Pre -->|"copies RuntimeDeps into LethalFantasy_Data"| Native
    BepInEx -->|"loads"| Plugin
    Plugin -->|"starts XR at runtime (XRBoot)"| UXR
    UXR --> Native
    Native -->|"OpenXR API"| Runtime
    Runtime --> Driver --> HMD
    Plugin -->|"Harmony patches, camera, UI, render fixes"| GameCode
    Plugin -.->|"compat patches"| HWC
    Plugin -.->|"reads stick / button state"| Pad
```

What has to be installed:

| Piece | Where it comes from | Needed |
|---|---|---|
| BepInEx 5 (x64) | bepinex.dev | yes |
| `LFVR.dll`, `LFVR.Preloader.dll`, `RuntimeDeps/` | this repo (`pack.sh` → `dist/`) | yes |
| Unity OpenXR / XR Management DLLs and native plugins | harvested from the empty `unity/` project (OpenXR 1.14.3), shipped in the mod | yes |
| An OpenXR runtime (SteamVR, Meta, Virtual Desktop…) | the headset vendor | yes, for VR |
| Handle With Care | its own release | no (compat when present) |
| LethalFantasy Gamepad | its own release | no (recommended for VR) |

Without a headset or runtime the plugin stays out of the way: the game runs flat (`-novr` forces that).

## 2. Startup

```mermaid
sequenceDiagram
    autonumber
    participant D as BepInEx doorstop
    participant P as LFVR.Preloader
    participant U as Unity engine
    participant L as LFVR plugin (Plugin.Awake)
    participant X as XRBoot
    participant R as OpenXR runtime

    D->>P: patcher stage (before the game assemblies load)
    P->>U: copy UnityOpenXR / loader / subsystem manifests into LethalFantasy_Data
    U->>U: scans subsystems (now finds OpenXR)
    D->>L: load plugin
    L->>L: bind config, Harmony patches, Host.Ensure()
    L->>X: start XR (unless -novr)
    X->>X: create XRGeneralSettings + OpenXRLoader by reflection<br/>(add to m_RegisteredLoaders first), MultiPass
    X->>R: InitializeLoader → xrCreateInstance / session
    R-->>X: session runs ~1 s later
    X->>L: VrActive = true → VR rig, UI, render fixes switch on
```

## 3. Inside the plugin

```mermaid
flowchart LR
    subgraph Core
        Plugin["Plugin<br/>config, patches, VrActive"]
        Host["Host<br/>recreates LFVR_Host after the game<br/>destroys DontDestroyOnLoad objects"]
        XRBoot["XRBoot<br/>runtime OpenXR start"]
    end

    subgraph View["Camera & comfort"]
        VRRig["VRRig<br/>seated rig: game body + head pose<br/>(onBeforeRender)"]
        Comfort["Comfort<br/>no camera shake / forced turns"]
        Vignette["ComfortVignette"]
        PostFx["VrPostFx<br/>blur, DOF, grain off"]
    end

    subgraph Render["Stereo rendering fixes"]
        SkyXR["SkyXR<br/>EndlessGround off, sky sphere"]
        CloudsXR["CloudsXR<br/>per-eye proxy camera for Altos clouds"]
        Altos["AltosPasses"]
    end

    subgraph UI["UI"]
        Canvas["CanvasFixer<br/>overlay canvases → texture → floating panel"]
        AimHud["AimHud<br/>crosshair / prompts head-locked"]
        Fixes["VrFixes<br/>UI depth, arms mode"]
        MouseRay["MouseRay<br/>mouse ray through the panel"]
    end

    subgraph Compat["Other mods"]
        HwcCompat["HwcCompat<br/>Handle With Care camera tricks → VR"]
        PadInfo["PadInfo<br/>Gamepad mod link"]
    end

    subgraph Diag["Diagnostics"]
        Perf["PerfMonitor · FrameTimer · LiveTuning"]
    end

    Plugin --> Host --> View & Render & UI & Compat & Diag
    Plugin --> XRBoot
```

## 4. One VR frame

```mermaid
sequenceDiagram
    participant G as Game (Update / LateUpdate)
    participant V as VRRig (onBeforeRender)
    participant URP as URP (MultiPass, left eye then right eye)
    participant F as Render fixes (SkyXR, CloudsXR)
    participant UI as CanvasFixer UI camera
    participant R as OpenXR runtime

    G->>G: PlayerDriver moves body + yaw (mouse / stick)
    G->>G: PreLateUpdate_UpdateCamera writes pitch to cameraTransform
    V->>V: overwrite camera: body pose + headset rotation/lean
    UI->>UI: render overlay canvases into a texture (non-XR camera)
    URP->>F: per eye: renderer features
    F-->>URP: stereo-correct sky and clouds
    URP->>R: submit both eyes
    R->>R: compositor / reprojection → headset
```

## 5. Experimental, shelved (not in releases)

Hand tracking (`Hands.Enabled`, off by default): Leap Motion via LeapC or OpenXR
`XR_EXT_hand_tracking` → `HandTracking` / `LeapHands` → `HandPointer` (cursor + pinch), `HandVisual`,
`ArmsWear` (game arms follow your hands), `HandTouch` + `HwcInput` (touches drive Handle With Care).
Needs the Ultraleap Tracking Service.
