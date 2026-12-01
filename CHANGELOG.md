# Changelog

## [Unreleased]

### Added

- Camera-drone flight (DJI Mavic class) with a `PositionHoldProfile`:
  - Cine / Normal / Sport speed modes and ATTI without GNSS;
  - position hold with braking, altitude hold on the throttle centre, and a slower descent near the ground;
  - return to home on the pilot's button, link loss or low battery, landing at critical battery;
  - motors stop after a touchdown.

  New API: `FlightMode.PositionCine` / `PositionNormal` / `PositionSport` / `Attitude`, `FailsafeSettings.Procedure` (Drop, Hover, Land, ReturnHome) with `FailsafeStage.Procedure`, `IGnssModel`, `RcCommand.ReturnHome`, `FpvFlightController.SetPositionHold` / `SetGnssModel` / `SetHomePoint`, `FlightBodyState.HeightAboveGround`, and assisted fields in `FlightTelemetry`. Drones without the profile fly exactly as before.
- Camera-drone camera and OSD: `FpvGimbal` (stabilised pitch from an input rate), `FpvCameraZoom` (zoom steps from a wide view), the DJI-style `CameraDroneOsd` prefab on `FpvOsdView` with the catalog's camera-drone group and its own settings (`PlayerPrefsFpvOsdSettingsStore.CameraDrone`, `ForKey`), new `FpvOsdData` fields, and the `FpvVideo_CameraDrone` profile.
- Mavic 3T drone type (`Mavic3T_Type`, prefab `CameraDroneMavic3T`) with a stand-in model, built by `FpvCameraDroneBuilder`.
- Handover of a drone in the air to another flight core, for example to another pilot over a network: `FpvFlightController.CaptureHandover` / `RestoreHandover` with `FlightHandoverState` (armed state, motor output, battery charge and used mAh, the last radio frame, a camera drone's flight and home point, the body's velocities). The drone stays armed until the new radio's arm switch is first seen on, and flies on the last frame until the new pilot's frames arrive; `RcInputReader.ContinueArmedFlight` holds the keyboard and gamepad arm switch on and starts from the old pilot's throttle. Rate loops, failsafe timers and an automatic return or landing start afresh.

- FPV video (`Video`) and the Interceptor Drones OSD (`Osd`), ported from Interceptor Drones. `FpvVideoNoSignal` draws the no-signal static into a video output.
- OSD independent of the signal: with `FpvVideoCamera.IsOsdAffectedBySignal` off (`SetOsdAffectedBySignal`), the OSD stays clean over the interference and the static instead of fading with the picture, and gets a dark edge that grows with the interference, so white text stays readable over bright static. `FpvVideoNoSignal.Render` takes an OSD texture to draw over the static, and `FpvOsdCamera.Texture` gives the last OSD picture.
- Radio channels as in Interceptor Drones' TX12 layout: payload arm (SF), detonate (SD), camera tilt (SC, 3 positions), thermal (SA), with gamepad and keyboard bindings. `RcAuxState`, press counters and `SwitchChanged`.
- Horizon flight mode; the 3-position mode switch defaults to angle / horizon / acro.
- Arming inhibits: payload armed, crashed, held after a respawn, external. Arming is blocked at 1% battery or less.
- Calibration wizard for every channel, with cancel, restart, open-existing and a live preview; `RcCalibrationService` for menu screens.
- Camera tilt (`FpvCameraTilt`), propellers (`FpvPropellers`), crash detection with landing tolerance (`FpvCrashDetector`) and `FpvFlightController.Recover`.
- `Audio`: motor sound and wind masking (DroneAudio), the onboard microphone (PortableAudio), touch and hit sounds.
- `RotorWash`: dust, grit and water mist from the propeller wash, grass-bending globals; GeoWorld 1.20+ bridge for water, ice, puddles, snow, rain, leaves and ripples.
- Drone types: strike FPV, P1-SUN, Sting, Zorelit v5 and SPYS, with models, materials, prefabs and the `FpvDroneType` asset.
- Interceptor Drones' flight model (`InterceptorFlightProfile`, `InterceptorFlightModel`) as an alternative to the Betaflight physics; the four interceptor types use it with their Interceptor presets.
- Demo: switch drone types (1-5), respawn (R), every channel routed.
- Pilot's OSD layout, after FPV Defence Simulator:
  - modes standard, own and off;
  - show, hide and move elements; bold font; opacity;
  - settings in `PlayerPrefsFpvOsdSettingsStore`, followed by every `FpvOsdView`.
- Betaflight-style OSD extras, hidden by default: throttle, flight time, current, mAh, pack voltage, charge, link quality, vertical speed, pitch and roll. `FpvOsdData` gains `Pitch` and `Roll`.
- OSD editing:
  - `FpvOsdEditorSession` and `FpvOsdSnapping` work without UI.
  - `FpvOsdEditorScreen` (`Osd.UI`) is the ready UI Toolkit editor; the demo opens it with O and cycles the mode with Shift+O.
  - `FpvOsdPreview` renders the OSD for menus without a drone.

### Changed

- Airframe presets moved from the Airframe Presets sample into `Runtime/DroneTypes`; the sample is gone.
- Gamepad throttle follows the stick position, as in Interceptor Drones.
- `FpvOsdView`:
  - the payload line and the warning now turn their text on and off, so a layout can hide them;
  - `SetSpeedVisible` is removed, because a layout does that;
  - without a camera, the horizon follows the telemetry attitude.

### Fixed

- The OSD of `FpvOsdCamera` and `FpvOsdPreview` is scaled from its texture, not from the screen: in a video smaller than the screen (a second monitor, a picture-in-picture window) it came out enlarged and showed little more than its reticle.

## [0.1.0] - 2026-11-06

### Added

- Flight core:
  - Betaflight rates (RC rate, super rate, expo).
  - Acro and angle modes on one rate loop.
  - Motor lag and idle.
  - Quadratic drag along the airflow.
  - Battery drain and voltage sag.
  - Wind and turbulence through `IWindProvider`.
- Radio link through `IRcLinkModel`: latency, packet loss and hold-last-frame.
- Betaflight-like failsafe and arming:
  - Stage 1 centers the sticks, then stage 2 drops the drone.
  - Arming happens only on the arm switch edge with throttle low.
- `RadioInput`:
  - Radiomaster TX12 and other joystick radios, with calibration profiles and per-radio stored calibration.
  - The calibration session (wizard logic) and the TX12 slider layout fix, both ported from Interceptor Drones.
  - Keyboard and gamepad debug input.
- Editor:
  - Derived values (hover throttle, top speed, climb, flight time, full-throttle sag).
  - Rates graph.
  - The FPV Flight Monitor (radio channels, telemetry, calibration wizard).
  - A GameObject ▸ UForce ▸ FPV Drone menu item.
- Samples: Basic Setup and Airframe Presets (strike FPV, two interceptors).
- EditMode tests: rates, link, failsafe and arming, battery, derived math, and Rigidbody flight checks.
