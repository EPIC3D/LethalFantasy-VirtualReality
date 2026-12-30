# Changelog

## 0.1.3 - 2026-12-30 (game beta 1.0.3)
- The settings file is now `BepInEx/config/virtualreality.cfg`. At the first start the mod renames the old
  `com.epicopy.lethalfantasyvr.cfg`, so your settings are kept.
- The mod is called "Virtual Reality" in the game's MODS tab.
- Ready for the [LethalFantasy Mod Manager](https://github.com/EPIC3D/LethalFantasy-ModManager): the release is
  signed and says which game versions it was tested with (`game-versions.txt`).

## 0.1.2 - 2026-12-27 (game beta 1.0.3)
Compatibility with Handle With Care 0.11.0.

> **Not tested in a headset or in play.** Only checked that the game starts in VR (without a headset) and that
> Handle With Care 0.8.1 and 0.11.0 are both found. The new scenes and the aiming are untested. Reports are welcome.

- Handle With Care is found again under its new file name (`HandleWithCare.dll`); older versions
  (`LFPoke.dll`) still work. Without this update the nest view, the skipped camera glances and the
  zoom replacement do not work with 0.11.0.
- Its new scenes that move your eyes elsewhere (such as lying in bed) face the right way: the scene
  sets the direction, your head looks around freely. The horizon stays level, without view shaking.
- Mouse aiming no longer follows a camera glance that is skipped in VR.

## 0.1.1 - 2026-12-20 (game beta 1.0.3)
Tested on PSVR (iVRy) with the other LethalFantasy mods installed.

- UI: objects and bodies in front of the panel and prompts now hide them (`UI.Occlude`, on). During
  gameplay the HUD fades out while something is right in front of you (`UI.HideCloserThan`, 0.7 m).
  `UI.AvoidWalls` is now off by default.
- Full-screen effect overlays of other mods (RealityCheck frost, LetItSnow snow veil) are shown over
  your eyes instead of as a frame on the UI panel (`UI.HeadLockedOverlays`).
- First-person arms: hidden in VR by default (`Body.Arms`: FollowBody / FollowHead / Hidden;
  `Body.ArmsDrop` lowers them).
- Free-cursor mouse rays go through the cursor on the UI panel, so mouse-aimed interactions of other
  mods hit what you point at.
- Handle With Care compatibility (patched from this side): the nest view keeps your head look, its
  automatic camera glances are skipped in VR, and its FOV zoom becomes a move toward what you look at
  (untested). Its 3D hands and screen overlays are still not VR compatible.
- Health and safety warning in the README.
- `tools/vr-run.ps1`: restarts SteamVR (through iVRy) for every test.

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
