# Changelog

## 0.35.2

- Requires Blueprinter 2.2.1. Register the shared bolt mount once after Blueprinter is ready and verify lookup and uniqueness. Keep ammo and ownership per aircraft.
- Include the 0.35.1 fix for missing impact damage data on auxiliary wings that interrupted the game physics job during taxi.

## 0.35

- Target Nuclear Option 0.35 and Unity 6. Updated physics, loadout and part damage bindings.
- Kept the embedded model and damage frames from v0.3.35. In-game testing is pending.

## 0.3.35

- First public release package.
- Single-file `H6JMistel.dll`: covers model, textures, animations, the packed asset bundle and the visual damage frame data as embedded resources; no separate `mistel3a` file is required.
- Asset load verified in Unity.

## 0.3.34

- Released H-6J airframe now uses distributed lifting-surface aerodynamics: left/right wing halves (64.7 m² each), left/right tailplanes (16 m² each) and the fin each evaluate local airflow, angle of attack, lift, induced drag and stall; forces are applied at each panel's centre of pressure.
- Damage scales panel area, so missing surfaces change the real force balance.

## 0.3.33

- Damage now affects flight directly: a lost tail removes control authority and adds pitch divergence; a destroyed airframe loses thrust and control, decays lift and rolls.
- Detonation conditions: within 600 m of the target, below 20 m above sea/terrain, or integrity at 25%.

## 0.3.32

- Released unit name displayed as `ALND-4 (<yield>kt)`.

## 0.3.31

- Warhead yield changed to **500 kt** by default (`Payload/YieldKt`, configurable).

## 0.3.30

- Release-time collision ignore between the released body and the carrier is restored ~2 s after separation once they are clear.
- Every H-6J skin collider gets an `IDamageable` proxy so bullets, fragments and shockwave damage reach the five-zone airframe model.

## 0.3.29

- `F10` toggles a live data panel for released H-6J bodies (target, speed, AGL, distance, AoA, control demand, integrity, per-zone damage).

## 0.3.28

- Released body gains the same five-zone damage system as the mounted airframe: deformation, part detachment and damage-dependent lift/roll/control/drag.
- Impacts away from the target damage the airframe instead of destroying the body.

## 0.3.27

- Released body tuned to bomber-like handling (speed governor ~420 ktn, pitch 12°/s, roll 35°/s, rate damping).
- Control surfaces (ailerons, elevators, rudder, flaps) follow guidance demand.
- All 44 H-6J colliders enabled.

## 0.3.26

- Released body cruise altitude raised to at least 150 m (the stock sea-skimming altitude is sized for a 6 m missile).
- Added forward impact probe (25–90 m) and sea/terrain detonation check.

## 0.3.25

- Fixed released body not guiding: `Missile.torque` is a `float` (angular acceleration), previously misread as `Vector3` and throwing every frame.
- Explosive Bolts station now carries missile data so the HUD shows range instead of always "OUT OF RANGE".

## 0.3.24

- Released body uses the H-6J airframe: 39 hull colliders, 34,100 kg, 129.37 m² wing area and 155 kN jet thrust; the native ALND-4 supplies guidance, terrain following, fusing and the nuclear warhead.

## 0.3.23

- Composite takeoff: removed the reversed elevator load sign, low-speed nose-up assistance only when pulling.
- Added pitch-sign and trim regression checks.

## 0.3.22

- Release diagnostics (missile definition count, yield, seeker type).

## 0.3.21

- On release the H-6J is spawned as the game's native ALND-4 cruise missile unit with the H-6J skin; `FreeFlight` becomes the fallback.

## 0.3.20

- Removed the AShM-300 appearance replacement entirely.

## 0.3.19

- `flight-test` branch: unified `FlightModel` + `AirframeRig`, offline takeoff and control-surface checks.

## 0.3.3 – 0.3.18 (development history)

- 0.3.3: fixed spawn collision, gear toggle hook, ground steering, weapon station/pylon registration.
- 0.3.4: five-zone damage, seven control surfaces, mothership mass restored after release.
- 0.3.5: 44 colliders, reversed elevator fixed, crash bounce and spawn stability.
- 0.3.6: stronger joints, spawn mass reset fixed, suspension springs, brakes.
- 0.3.7: suspension compression animation, exit-clearance measured at the tail.
- 0.3.8: composite isolated from hangar collisions, bogie pitch animation.
- 0.3.9: Q/E radome drift fix.
- 0.3.10: twin engines, fuel tanks, three-axis control moments, linkage solve.
- 0.3.11: radome constraint, soft-then-hard handling fix, damage as deformation.
- 0.3.12: permanent wing collision boxes.
- 0.3.13: brake nose-dive limit.
- 0.3.14: no crash bounce, physical part detachment, no colour-change damage.
- 0.3.15: config switches and flight HUD.
- 0.3.16: practice circuit / waypoint cruise.
- 0.3.17: flight performance tuning.
- 0.3.18: AShM-300 appearance replacement (later removed).
