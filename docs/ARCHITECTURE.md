# Architecture

How LethalFantasy VR fits into the game, and what else it needs on the PC.

| Colour in the diagrams | Meaning |
|---|---|
| 🟦 Blue | part of this mod |
| ⬜ Grey | the game and Unity |
| 🟩 Green | other software you install |
| 🟨 Yellow, dashed | optional |

## 1. The whole picture

```mermaid
flowchart TB
    BEP["BepInEx 5<br/>mod loader"]:::ext
    PRE["LFVR.Preloader.dll<br/>copies the OpenXR files"]:::mod
    PLUG["LFVR.dll<br/>the VR plugin"]:::mod
    UXR["Unity OpenXR files<br/>shipped with the mod"]:::mod
    GAME["Lethal Fantasy<br/>built without XR"]:::game
    OPT["Handle With Care<br/>LethalFantasy Gamepad"]:::opt
    RT["OpenXR runtime<br/>SteamVR, Meta Link..."]:::ext
    HMD["Headset"]:::ext

    BEP -->|"1. runs first"| PRE
    BEP -->|"2. loads"| PLUG
    PRE -->|"installs"| UXR
    PLUG -->|"3. starts"| UXR
    PLUG -->|"patches"| GAME
    PLUG -.->|"adapts to"| OPT
    UXR --> RT --> HMD

    classDef mod fill:#2563eb,stroke:#1e40af,color:#ffffff
    classDef game fill:#6b7280,stroke:#374151,color:#ffffff
    classDef ext fill:#15803d,stroke:#14532d,color:#ffffff
    classDef opt fill:#fde68a,stroke:#b45309,color:#1f2937,stroke-dasharray:5 4
```

| Piece | Where it comes from | Needed |
|---|---|---|
| BepInEx 5 (x64) | its own release | yes |
| `LFVR.dll`, `LFVR.Preloader.dll` | this repo, packed by `pack.sh` | yes |
| Unity OpenXR and XR Management files | built from the empty `unity/` project, shipped with the mod | yes |
| OpenXR runtime | SteamVR, or your headset's own software | yes |
| Headset driver under SteamVR (such as iVRy for PSVR) | its own release | only for headsets without native PC support |
| Handle With Care | its own release | optional: its camera effects are adapted to VR |
| LethalFantasy Gamepad | its own release | optional: menu button help is shown when a pad is connected |

The links to the two optional mods are soft: they are looked up while the game runs, and nothing breaks without them.

## 2. Startup

```mermaid
flowchart TB
    A["Preloader copies<br/>the OpenXR files"]:::mod
    B["Unity starts and finds<br/>the OpenXR subsystem"]:::game
    C["Plugin.Awake<br/>reads the config"]:::mod
    D{{"VR enabled, no -novr?"}}:::ask
    E["XRBoot starts OpenXR"]:::mod
    F{{"Runtime and headset found?"}}:::ask
    G["Patches applied,<br/>VR components added"]:::mod
    H["VR"]:::good
    I["Flat game"]:::game

    A --> B --> C --> D
    D -->|yes| E --> F
    F -->|yes| G --> H
    D -->|no| I
    F -->|no| I

    classDef mod fill:#2563eb,stroke:#1e40af,color:#ffffff
    classDef game fill:#6b7280,stroke:#374151,color:#ffffff
    classDef ask fill:#ede9fe,stroke:#6d28d9,color:#1f2937
    classDef good fill:#15803d,stroke:#14532d,color:#ffffff
```

- The preloader copies into `LethalFantasy_Data`, where Unity looks for XR subsystems at startup.
- The game has no XR settings of its own, so `XRBoot` creates them and registers the OpenXR loader by reflection.
- The headset session itself begins about a second after the subsystems start.
- Rendering is multi-pass (one pass per eye): the game's shaders have no single-pass-instanced variants.

## 3. Inside the plugin

```mermaid
flowchart TB
    P["Plugin<br/>config and startup"]:::mod
    X["XRBoot<br/>starts OpenXR"]:::mod
    H["Host<br/>keeps the components alive"]:::mod
    HP["Harmony patches<br/>change the game's code"]:::mod

    P --> X
    P --> H
    P --> HP

    H --> V["<b>View</b><br/>VRRig<br/>ComfortVignette<br/>VrPostFx"]:::part
    H --> U["<b>UI</b><br/>CanvasFixer<br/>AimHud"]:::part
    H --> T["<b>Tuning</b><br/>LiveTuning<br/>PerfMonitor<br/>FrameTimer"]:::part
    HP --> S["<b>Sky and clouds</b><br/>SkyXR<br/>CloudsXR<br/>AltosPasses"]:::part
    HP --> C["<b>Input and comfort</b><br/>Comfort<br/>MouseRay"]:::part
    HP --> O["<b>Other mods</b><br/>HwcCompat"]:::part

    classDef mod fill:#2563eb,stroke:#1e40af,color:#ffffff
    classDef part fill:#dbeafe,stroke:#1e40af,color:#1f2937
```

| Module | Job |
|---|---|
| `Host` | Recreates the mod's object whenever the game destroys it on a scene change |
| `VRRig` | Seated camera: the game moves the body, the headset adds head rotation and lean |
| `ComfortVignette` | Darkens the edges of the view while you move or turn |
| `VrPostFx` | Turns off motion blur, depth of field and similar effects |
| `CanvasFixer` | Draws the game's UI into a texture, shown on a panel floating in front of you |
| `AimHud` | Optional: crosshair and prompts on their own canvas in the centre of the view |
| `VrFixes` | UI depth and the first-person arms |
| `SkyXR`, `CloudsXR`, `AltosPasses` | Make the sky and clouds correct for each eye, and cheaper |
| `Comfort` | Removes camera shake, and other small input and comfort patches |
| `MouseRay` | Aims the mouse through the floating panel when the cursor is free |
| `HwcCompat`, `PadInfo` | Soft links to Handle With Care and LethalFantasy Gamepad |
| `LiveTuning`, `PerfMonitor`, `FrameTimer` | Settings that apply while playing; performance logs when enabled |

## 4. One frame in VR

```mermaid
flowchart TB
    A["Game moves and<br/>turns the body"]:::game
    B["VRRig adds the<br/>headset's pose"]:::mod
    C["CanvasFixer places<br/>the UI panel"]:::mod
    D["Unity draws the left eye,<br/>then the right eye"]:::game
    E["OpenXR runtime<br/>shows it in the headset"]:::ext
    S["SkyXR and CloudsXR<br/>correct each eye"]:::mod

    A --> B --> C --> D --> E
    S -.->|"during drawing"| D

    classDef mod fill:#2563eb,stroke:#1e40af,color:#ffffff
    classDef game fill:#6b7280,stroke:#374151,color:#ffffff
    classDef ext fill:#15803d,stroke:#14532d,color:#ffffff
```

`VRRig` and `CanvasFixer` run in `Application.onBeforeRender`, after the game's own camera update. This order matters:
the game writes the camera rotation in `LateUpdate`, so anything set earlier would be overwritten.
