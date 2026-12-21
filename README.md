# H6J-Mistel

Built for Nuclear Option 0.35 (Unity 6). For the previous game build, use v0.3.35.

A single-player mod for **Nuclear Option** that mounts a full **H-6J** on the back of the **KR-67 Ifrit** using the historical *Mistel* composite-aircraft scheme. Take off on the H-6J's landing gear, fly the pair, and fire the **Explosive Bolts** to release the H-6J — which becomes a nuclear cruise missile with the H-6J's own airframe, aerodynamics, engines and damage model.

> Chinese documentation: [README.zh-CN.md](README.zh-CN.md)

![KR-67 carrying the H-6J](docs/images/mounted.png)

## Features

- **Mistel loadout for KR-67 only** — a single weapon station, `Explosive Bolts (爆炸螺栓)`, replaces the KR-67's hardpoints when the option is enabled.
- **Full mounted physics** — the H-6J's mass, drag, wing area and twin-jet thrust are applied to the KR-67 while mounted; the H-6J's landing gear carries the pair on the ground.
- **Normal hangar spawn** — no forced runway spawn. The composite is collision-isolated from the hangar until the tail clears the configured distance (80 m by default), then all colliders are restored.
- **Native controls** — `G` toggles the H-6J gear while mounted, `Q/E` steers the nose wheel on the ground, the stock fire key releases the bolts.
- **Release as a real missile unit** — the H-6J is spawned as the game's native **ALND-4** cruise missile (`INS / Opt.` seeker, terrain following, impact fuse, nuclear warhead). Guidance and detonation use the game's own `Missile` logic; the H-6J supplies its own model, 44 colliders, mass, distributed lifting-surface aerodynamics and 155 kN jet thrust.
- **500 kt default warhead**, configurable (`YieldKt`, 1–10000).
- **Damage model** — five damage zones (left wing, right wing, tail, nose, body) with deformation, part detachment and real aerodynamic consequences. Impacts and incoming fire damage the airframe instead of instantly deleting it.
- **F10 data panel** — live telemetry for every released H-6J: target, speed (ktn), altitude AGL (ft), distance (nm), angle of attack, control demand, integrity and per-zone damage.
- **Single-file release** — model, textures, animations and the asset bundle are embedded in `H6JMistel.dll`; install Blueprinter separately.

![H-6J released](docs/images/released.png)

## Requirements

- **Nuclear Option** (Steam, Windows, Mono build) — single-player only. The mod disables itself when the session is not a single-player host.
- **BepInEx 5** (x64, 5.4.23.5 tested). BepInEx already ships Harmony, which this mod uses.
- **Blueprinter 2.2.1**. Install once in BepInEx/plugins before launching. Builds default to Blueprinter_2.2.1.dll. Override with `-p:BlueprinterPath="full path to DLL"` if necessary.

## Installation (players)

1. Install BepInEx 5 into your Nuclear Option folder and run the game once so BepInEx creates its folders.
2. Download the latest `H6JMistel.dll` from [Releases](https://github.com/NOname23314/H6J-Mistel/releases/latest).
3. Copy `H6JMistel.dll` to:

   ```
   <Nuclear Option>\BepInEx\plugins\H6JMistel.dll
   ```

   (A subfolder is fine as well. If you used an older version that required a separate `mistel3a` file, you can delete it — 0.35 embeds everything in the DLL.)
4. Start the game. BepInEx's log (`BepInEx\LogOutput.log`) should show:

   ```
   Loading [H6J Mistel 0.35.2]
   ...
   [Info   :H6J Mistel] Blueprinter Mistel 0.35.2 ready
   ```

## Usage

1. Start a **single-player** mission and open the hangar loadout screen.
2. Select the **KR-67 Ifrit**. A button appears in the lower-left corner:
   - `KR-67 | Select Mistel` — click once to switch to the composite loadout. The weapon list is reduced to a single **`Explosive Bolts`** station.
3. Spawn and taxi normally. The H-6J is below and its gear carries the aircraft; the KR-67's gear is retracted.
   - Use `G` to retract/extend the H-6J gear.
   - Use `Q/E` (yaw input) to steer the nose wheel on the ground.
   - Keep the aircraft clear of the hangar: collisions return after the tail passes the configured distance (80 m by default).
4. Take off and fly. The pair handles like a heavy aircraft; use normal pitch/roll/yaw input.
5. **Fire the `Explosive Bolts` station** with the stock weapon-fire key. The KR-67 drops the brackets and returns to a normal KR-67 (with a separation plate). The H-6J becomes an **ALND-4 (500kt)** cruise missile, flying to the first unit in your current target list.
6. Press **F10** at any time to toggle the released-airframe data panel.

### Controls

| Key | Action |
|---|---|
| `G` | Landing gear (forwarded to the H-6J while mounted) |
| `Q` / `E` | Yaw / nose-wheel steering |
| Stock weapon-fire key | Release the Explosive Bolts |
| `F10` | Toggle the released H-6J data panel |
| `Alt+L` / `Alt+T` | Fallback flight only (used if the ALND-4 definition cannot be found): descend and roll out / take off and cruise |

### Warnings

- **Do not release near the ground or your own base.** The released body is an armed nuclear missile: hitting the ground or a target within 600 m detonates it (default 500 kt).
- With no target selected, the released body cruises forward and detonates on a hard impact.
- The released H-6J is physically large (33 m long, 34 m wingspan). Its collision set is the full H-6J set, including all wings and tail surfaces.

## Configuration

The config file is created on first launch:

```
BepInEx\config\nomod.h6j.mistel.cfg
```

| Section | Key | Default | Meaning |
|---|---|---|---|
| `Display` | `ShowFlight` | `true` | Show the mounted H-6J fuel/engine HUD |
| `Loadout` | `Enabled` | `true` | Master switch for the mod |
| `Loadout` | `Mistel` | `false` | Use the Mistel loadout on the next KR-67 hangar spawn (toggled by the in-game button) |
| `Hangar` | `ClearanceMetres` | `80` | Distance the aircraft must travel after spawning before collisions are restored |
| `Payload` | `MassKg` | `34100` | H-6J mass while mounted / released |
| `Payload` | `WingArea` | `129.37` | H-6J wing area in m² |
| `Payload` | `DragArea` | `5.03` | Extra drag area of the mounted H-6J |
| `Payload` | `YieldKt` | `500` | Warhead yield of the released body in kilotons (1–10000) |

## Gameplay notes

- **Targeting**: the released body uses the native ALND-4 seeker and terrain-following logic. On release it targets the first unit in the current target list; select a target with the stock radar/targeting controls before firing.
- **Damage**: the released H-6J takes damage from collisions, bullets, fragments and blast through the same five-zone airframe rig used while mounted. Lost wings remove lift from that side, a destroyed tail removes pitch/yaw stability, and a destroyed airframe loses thrust and control. Parts can detach as physical debris.
- **Detonation conditions**: the warhead fires when the body is within 600 m of its target, below 20 m above sea/terrain, or when its integrity falls to 25%. Crashes elsewhere damage the airframe instead of deleting it.
- **Collision with the carrier**: immediately after release the body ignores collisions with the KR-67; collisions are restored about 2 seconds later once the two are clear of each other.
- **Single-player only**: multiplayer/host-with-more-than-one-player sessions are intentionally disabled.

## Known limitations

- Developed against the current Steam build of Nuclear Option. Game updates that change `Assembly-CSharp` can break Harmony patches or API calls.
- The released body uses the native ALND-4 unit definition and is renamed to `ALND-4 (<yield>kt)`; its radar/unit classification is still the game's missile classification.
- No automatic target acquisition on release — pick a target before firing.
- Multiplayer is not supported.
- The workspace contains historical development documents (`docs/handover.md`, `docs/flight_handover.md`, `docs/phase3c.md`) written mid-development; the README and the source are authoritative.

## Building from source

### Requirements

- .NET SDK 9 (see `global.json`) and the Nuclear Option 0.35 game assemblies.
- Nuclear Option installed, with BepInEx 5 extracted into it (for `Assembly-CSharp.dll`, `Mirage.dll`, UnityEngine modules and BepInEx core DLLs — the project references them but never redistributes them).
- Optional: Unity **2022.3.62f2** to rebuild the asset bundle from `unity3a/`.

### Build the plugin

```powershell
dotnet build flight-test/H6JMistel.csproj -c Release -p:GameRoot="D:\Program Files (x86)\steam\steamapps\common\Nuclear Option"
```

Output: `flight-test/bin/Release/H6JMistel.dll` (about 16 MB because the asset bundle and visual frame data are embedded as resources).

Copy the DLL into `BepInEx\plugins\` to test it.

### Optional: rebuild the asset bundle

The Unity project lives in `unity3a/`. With Unity 2022.3.62f2 installed at the default path, the full pipeline script is:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\build_flight_test.ps1
```

It copies the shared runtime scripts into the Unity project, runs the batch-mode `PilotCheck` regression, then builds the DLL. Add `-Deploy` to copy the result into your game's `BepInEx\plugins\H6JNukeMissile\` folder. The script has Windows paths specific to the original development machine; adjust `$game` and the Unity executable path for your setup.

To repack the bundle manually: open `unity3a/` in Unity 2022.3.62f2 and run the editor method `Pack.Run`. The result is `bundle/mistel3a`, which the `.csproj` embeds.

### Repository layout

```
flight-test/        Current plugin source (compile entry: flight-test/H6JMistel.csproj)
  Plugin.cs         BepInEx entry point, config, F10 panel, Harmony patches
  Mounted.cs        KR-67/H-6J composite: loadout, spawn, physics, release
  H6JMissileBody.cs Released body: physics, gear/collision takeover, damage binding
  H6JAero.cs        Distributed lifting-surface aerodynamics
  H6JDamageProxy.cs IDamageable proxy so incoming fire reaches the airframe rig
  FlightModel.cs    Jet/thrust and mounted flight model
  FreeFlight.cs     Fallback flight when ALND-4 is unavailable
src/                Shared code compiled into the current plugin
  AirframeRig.cs    Control surfaces, five-zone damage, part detachment
  VisualDamage.cs   Visual deformation / damage pass
  Bolt.cs           Custom Explosive Bolts weapon
  MountedGear.cs    Mounted gear state, steering and suspension
  CarrierGuard.cs   Collider protection on spawn
  ExitGate.cs       Hangar clearance check
  DamageRegion.cs   Damage binding helpers
  (Plugin.cs, Mounted.cs, FreeFlight.cs, FlightModel.cs, H6JMistel.csproj here are the
   older 0.3.16 branch; they are not used by the current build)
unity3a/            Unity project: asset bundle packaging and offline editor checks
assets/             Models, FBX, textures and visual frame data
bundle/             Packed AssetBundle embedded into the DLL
docs/               Development notes and screenshots
tools/              Build, Blender and verification scripts
```

`assets/` contains only the final asset set used by the current build; older Blender iterations and preview renders are not part of the repository.

## Credits

- Mod, code and H-6J model assembly by **NOname23314**.
- Nuclear Option and its original units (KR-67 Ifrit, ALND-4) belong to **Shockfront Studios**.
- Built with BepInEx 5 and Harmony.

## License

Source code is released under the MIT License — see [LICENSE](LICENSE). Included 3D models and textures are distributed as part of this mod for use with Nuclear Option; all rights remain with their original authors.
