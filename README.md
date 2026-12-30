<p align="center">
  <img src="assets/virtualreality_banner.svg" alt="LethalFantasy Virtual Reality" width="600">
</p>

<p align="center">
  <img src="https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fraw.githubusercontent.com%2FEPIC3D%2FLethal-Fantasy-Projects%2Fmain%2Fdownloads.json&query=%24.repos.VirtualReality.total&color=green&label=Total%20Downloads" alt="Total Downloads">
  <img src="https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fraw.githubusercontent.com%2FEPIC3D%2FLethal-Fantasy-Projects%2Fmain%2Fdownloads.json&query=%24.repos.VirtualReality.latest&color=blue&label=Latest%20Release" alt="Latest Release Downloads">
</p>

<br>

# VirtualReality – OpenXR VR for LethalFantasy

A BepInEx 5 mod that runs LethalFantasy in VR through **OpenXR**: one build meant for every PC
headset whose runtime speaks OpenXR (SteamVR, Meta Quest Link / Air Link, ...). Seated play with
keyboard + mouse, or a gamepad with [LethalFantasy Gamepad](https://github.com/EPIC3D/LethalFantasy-Gamepad).

Supports **LethalFantasy beta 1.0.3**.

**LethalFantasy** is made by **LadyAlice** – support the original game on
[Patreon](https://www.patreon.com/cw/LadyAliceR18). This is an unofficial
fan-made mod and is not affiliated with or endorsed by the game's creator.

> **Early, experimental release.** Without a proper headset this project is still very basic.
> It was developed and tested **only on a PlayStation VR (PSVR1)** through the free iVRy driver
> (demo) and SteamVR – **rotation only, no positional tracking, no motion controllers**. Index,
> Steam Frame and other headsets and VR controllers are untested. Expect rough edges; reports are
> welcome.
>
> **Community tested: Quest 3 + Virtual Desktop** ("Ultra" quality) – works, about 120 fps on an
> RTX 4070 SUPER, and with the [LethalFantasy Gamepad](https://github.com/EPIC3D/LethalFantasy-Gamepad)
> mod it plays as a complete seated VR game. Thanks for the report!

> **Disclaimer:** This software is provided "as is", without warranty of any
> kind. Use it at your own risk. The author accepts no responsibility for any
> damage, data loss or game issues resulting from its use. See
> [LICENSE](LICENSE) for details.

> [!WARNING]
> **Health and safety.** This is an early, experimental VR mod of a game that was made for flat
> screens. Before use, read your headset manufacturer's health and safety warnings.
> - VR can cause **motion sickness**, eye strain, headaches, dizziness or disorientation. Stop
>   immediately if you feel unwell, and do not drive or do anything demanding until you have fully
>   recovered.
> - Play **seated**, take a break at least every 30 minutes, and keep your surroundings clear.
> - Set your **IPD** (pupil distance) correctly in your headset and VR runtime: a wrong value is a
>   common cause of eye strain and headaches.
> - Use the comfort options (vignette, snap turn, no camera shake, level horizon) if smooth movement
>   bothers you.
> - Not recommended for children, or for anyone with a history of epilepsy, seizures or other
>   conditions that VR may affect, without consulting a doctor.

## What it does

- Starts OpenXR at runtime (the game was built without VR). With no runtime or headset the game
  simply runs flat.
- Seated camera: your head looks around, mouse / stick turns your body. Aiming, interaction,
  throwing and held items follow your gaze. Player scale (shrinking / growing) carries over.
- 6DoF head position when the headset tracks it (optional, untested).
- Screen UI on a curved panel: calm in menus, follows your gaze in play; exact mouse clicks on it,
  arrow cursor. Crosshair and "Press E" prompts can stay centred in your view.
- Comfort: vignette while moving / turning, optional snap turn, no camera shake, level horizon,
  no motion blur / lens distortion / chromatic aberration / depth of field / film grain.
- Graphics fixes for stereo (green sky, per-eye volumetric clouds) and VR performance settings
  (reduced shadows, Altos aerial fog off by default, render scale, fog, grass).
- Settings appear in the game's MODS tab (LF Mod Menu) or in
  `BepInEx/config/virtualreality.cfg` (up to 0.1.2: `com.epicopy.lethalfantasyvr.cfg`; renamed at the first start).

## What we learned on PSVR (iVRy)

- **Start SteamVR first**, then the game; otherwise the game may run flat or show a grey picture.
- In the iVRy settings, **Frame Rate 120 Hz** worked best: SteamVR then paces the game to a steady
  60 fps. At 60 / 90 Hz the game ran unpaced and juddered on head turns (60 Hz also blanked the
  main monitor). Some ghosting on fast head turns remains (frame doubling; a PSVR / iVRy limit).
- The iVRy demo desaturates the picture after about 10 minutes; restarting SteamVR resets it.
- GPU load is location dependent; if it drops below the headset rate, lower `Graphics.Shadows`,
  `Graphics.RenderScale` or turn off `Graphics.VolumetricFog` / `VolumetricClouds`.
- Recenter: look straight ahead and press `F8` (`General.RecenterKey`).

## Requirements

- LethalFantasy beta 1.0.3 with [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64, 5.4.x) installed.
- An OpenXR runtime set as active: SteamVR (Settings → OpenXR → "Set SteamVR as OpenXR Runtime")
  or the Meta Quest Link app.

## Install

Unzip into the game folder ([BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64, 5.4.x) required). The files go to `BepInEx/plugins/VirtualReality/`
(`LFVR.dll`, the Unity XR / OpenXR libraries) and `BepInEx/patchers/VirtualReality/`
(`LFVR.Preloader.dll`). On first start the preloader copies three OpenXR runtime files into
`LethalFantasy_Data` (they do nothing without this mod). Command line `-novr` starts the game flat.

## Main settings

| Setting | Default | |
|---|---|---|
| General.Enabled | true | Start in VR. |
| General.RecenterKey | F8 | Look straight ahead and press to recenter. |
| Comfort.Vignette | 0.7 | Edge darkening while moving (0 = off). |
| Comfort.SnapTurnDegrees | 0 | Turn in steps (e.g. 30); 0 = smooth. |
| Comfort.DisableCameraShake / LockHorizon | true / true | |
| Tracking.Positional / PositionalLimit | true / 0.5 m | 6DoF head position (untested). |
| UI.PanelDistance / PanelWidth | 1.5 m / 2.4 m | Curved UI panel. |
| UI.SplitAimPrompts | true | Crosshair and prompts centred in your view. |
| Graphics.Shadows | Reduced | Full / Reduced / Off. |
| Graphics.RenderScale | 1.0 | Headset resolution multiplier. |
| Graphics.Atmosphere | false | Altos aerial fog (expensive in VR). |

## Uninstall

Delete `BepInEx/plugins/VirtualReality` and `BepInEx/patchers/VirtualReality`. The preloader also
copied `UnityOpenXR.dll`, `openxr_loader.dll` (in `LethalFantasy_Data/Plugins/x86_64`) and a
`UnitySubsystems` manifest into `LethalFantasy_Data`; they are inert without the mod and can be deleted.

## Building

Copy `GamePath.props.example` to `GamePath.props` and set your game path, then `./pack.sh`
(builds the plugin and the preloader, lays out `dist/` and the release zip). The Unity XR / OpenXR
libraries in `lib/` are harvested from an empty Unity 2022.3.62f1 project (`unity/`, OpenXR 1.14.3).

## Known issues

- **Handle With Care** relies on many flat-screen camera tricks (3D hands, vignettes, poke on held
  items), so it is not VR compatible yet. First-person arms are hidden in VR by default
  (`Body.Arms = Hidden`), which also hides its 3D hands.
- Support for the scenes of **Handle With Care 0.11.0** (since 0.1.2) is **untested** in a headset.
- A Handle With Care pointing-hand icon can get stuck in the centre of the view.
- The HUD fades out while something is right in front of you (`UI.HideCloserThan`), so it does not
  show through close bodies or walls.

## Notes

- This is an unofficial fan mod and is not affiliated with the LethalFantasy developers.
- No game content is included or redistributed: no game, BepInEx or Harmony binaries, no game art,
  audio or text.
- Ships Unity XR Management and Unity OpenXR Plugin 1.14.3 (Unity Companion License) and the
  Khronos OpenXR loader (Apache 2.0); see `licenses/`.

## License

[MIT](LICENSE)

## Support

If you enjoy the game, please support its author, LadyAlice, first:
<https://www.patreon.com/cw/LadyAliceR18>.

If you'd also like to support this mod:

[![ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/E6Z42AUOBQ)
