# Lessons learned

Things that cost time on this project, and the shortcut for next time. Newest first.

## 2026-12-19 – "Green clouds" were the endless-ground effect

**Symptom:** green blotches in the VR sky between the clouds; with clouds off the whole sky was green.

**What went wrong:** I trusted the first plausible story (Altos clouds are not stereo aware, which is
true) and spent several rounds fixing the clouds before checking whether the clouds caused the green
at all. Then I chased more theories one by one (sky sphere clipped by the far plane, ambient ground
colour, grass, out-of-bounds terrain, camera clear colour). Each cost a full game run.

**What found it in one run:** bisection. List the active URP renderer features and switch them off
one at a time, one stereo capture per state (`Debug.CycleCloudModes` + auto capture). The sky turned
blue exactly when `EndlessGroundRendererFeature` was off.

**Rules for next time**
1. **Get a flat reference first.** Same scene, `-novr`, captured with the same tool (`null-test.ps1 -Flat`).
   Without it you cannot tell a VR bug from the game's look.
2. **Remove things before fixing things.** For a wrong-looking pixel, first find *who draws it*:
   bisect renderer features / passes / big systems (grass, terrain, clouds) in one cycling run.
   Only then read and patch that one piece.
3. **Sample pixel colours, don't eyeball.** A fixed RGB value (78,109,58) that never changed across
   variants proved early that none of the toggled systems were the source.
4. **One run, many variants.** Cycle variants every N seconds inside a single game run and label each
   capture in the log. A game start costs ~1 minute; a variant costs 10-15 s.
5. **Suspect full-screen effects in VR.** Any custom post effect or renderer feature that rebuilds view
   rays in its shader (horizon, fog, ground, sky) is likely to use non-stereo camera data. They are the
   first candidates when a whole region of the screen is wrong in both eyes.
6. **Listen to odd observations.** The user noticed SteamVR's backdrop had the same green. That was a
   real clue (SteamVR takes its backdrop colour from the game's last frame), not a coincidence.

## 2026-12-19 – Getting OpenXR into a non-VR Unity build

- XR Management 4.x `TryAddLoader` silently refuses loaders that are not in the Editor-filled
  "registered" set → add to `m_RegisteredLoaders` by reflection first.
- `XRDisplaySubsystem.running` is false right after `StartSubsystems`; the session starts ~1 s later.
  Do not treat that as a failure.
- Use **multi-pass**: the game's shaders were built without single-pass-instanced variants.
- The game destroys DontDestroyOnLoad objects, **including the BepInEx plugin's own object** → a host
  object that recreates itself (`Host.Ensure`), with state kept in statics.
- Desktop screenshots are useless for VR checks (SteamVR overlays, windows on top). Capture the eye
  textures from inside the game: `ScreenCapture.CaptureScreenshot(path, StereoScreenCaptureMode.BothEyes)`.
- SteamVR null driver for headset-less tests: never disable the dashboard (the session then never
  starts), stop SteamVR before editing `steamvr.vrsettings` (it rewrites the file on exit), and
  remove only our keys afterwards: the file also holds SteamVR's own data.

## UI and input in VR (Dec 2026)
- Overlay canvases -> ScreenSpaceCamera on a hidden non-XR UI camera rendering to a screen-sized RT, shown on a quad.
  Rendering was right but clicks hit the wrong buttons: with XR running, Unity's native screen->ray
  (`Camera.ScreenPointToRay`, `RectTransformUtility` PointInRectangle) for that camera is vertically wrong,
  while `WorldToScreenPoint` is right. Fix (`UiHitFix`): hit-test against the rect corners projected forward.
  Mouse-remap attempts failed because they reused the broken native inverse. Lesson: when render and hit
  test disagree, compare the forward and inverse projection directly before inventing remaps.
- Do not move ScreenSpaceCamera canvases that sit on the game camera: they carry 3D content (held items).
- Place the panel in `onBeforeRender` after VRRig, not LateUpdate (the camera still has the mouse pose there).
- Best practice confirmed: write the head rotation into the game's own `cameraTransform`
  (postfix `PlayerDriver.UpdateAimRealRotation`), so throws, held items and aiming follow the head.
- The desktop window shows one eye: the OS pointer there never matches the panel; hide it in VR.
- The game's menus have no keyboard navigation even flat (only Escape).
- Start SteamVR first, then the game: `tools/vr-run.ps1`. Starting the game alone often runs flat.

## PSVR / iVRy frame pacing (2026-12-19)
- iVRy at 60 or 90 Hz does not block the game (xrWaitFrame): it ran 100+ fps unpaced = judder on head turns (mouse fine).
- iVRy at **120 Hz**: SteamVR paces the game to a steady half rate (~60 fps), each frame shown twice. No judder,
  only mild ghosting on head turns (frame doubling). Best setting for PSVR so far.
- Do not throttle in the mod: Application.targetFrameRate is ignored under XR, and a manual end-of-frame wait
  (plus vSyncCount=0) gave 18 fps and made the main monitor blink. Removed (FrameLimiter is a no-op).
- iVRy at 60 Hz made the main monitor switch off (Windows re-arranging displays). Win+Ctrl+Shift+B recovers.
