# Changelog

## 0.1.0 - 2026-12-19 (game beta 1.0.3)
First release. Tested on PSVR (iVRy driver, rotation only) through SteamVR; other headsets untested.

- Foundation: OpenXR started at runtime (multi-pass stereo), vendor-neutral. No runtime / headset = flat game.
- Seated rig: the head drives the game camera, so aiming, interaction, throwing and held items follow
  your gaze; mouse / stick turns the body.
- 6DoF head position (`Tracking.Positional`, capped by `Tracking.PositionalLimit`). Untested.
- UI: screen UI on a curved panel that stays put in menus and follows the gaze in play; exact mouse
  clicks on it (fix for uGUI hit-testing under XR); arrow cursor. Crosshair and "Press E" prompts can be
  split off to the centre of the view (`UI.SplitAimPrompts`).
- Comfort: vignette while moving / turning, snap turn, no camera shake, level horizon, VR-unfriendly
  post effects off (motion blur, lens distortion, chromatic aberration, depth of field, film grain).
- Graphics: green-sky fix (EndlessGround off in VR), per-eye volumetric clouds, reduced shadows
  (`Graphics.Shadows`), Altos atmospheric fog off by default (it forced a full extra depth/normals
  pass per eye), live render scale, fog and grass toggles.
- Works with the LF Mod Menu MODS tab (settings with ranges / enums). With the LethalFantasy Gamepad
  mod installed, menus show a gamepad button help line.
- Debug: stereo capture key / auto capture for headset-less testing; `tools/null-test.ps1`, `tools/vr-run.ps1`.
