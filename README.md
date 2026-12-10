# Breach Protocol

A tactical shooter in the spirit of Siege and CS, made with **Godot 4.6 (.NET / C#)**.
Everything you see (guns, operators, maps, skins, sounds) is generated from code, so it runs with
no art assets. Every model and sound can be replaced with your own files without touching code.
The asset guide below explains how.

- **Play on Windows:** download `BreachProtocol-Windows.zip` from **Releases**, unzip it, and double-click `BreachProtocol.exe`.
  Keep the `.pck` file and the `data_BreachProtocol_windows_x86_64` folder next to the exe.
- **Android:** install `BreachProtocol-Android.apk` from **Releases** (allow "install unknown apps").
  On Android you get the full menu, and matches are 5v5 all-AI games you watch as a spectator.
  The ❚❚ button pauses the match and has a Leave option.

---

## Contents
1. [What's in the game](#whats-in-the-game)
2. [Controls](#controls)
3. [Project layout](#project-layout)
4. [Opening and running the project in VS Code](#opening-and-running-the-project-in-vs-code)
5. [Asset swap guide (models, animations, sounds, textures)](#asset-swap-guide)
6. [Adding content (weapons, skins, operators, maps)](#adding-content)
7. [Building the Windows zip and the Android APK](#building-releases)

---

## What's in the game

**Menu tabs:** PLAY · OPERATORS · SHOP · STATS · SETTINGS. The menu has a live 3D backdrop of your equipped attacker and defender. PLAY shows mode cards, map cards with layout thumbnails, and a **TEST RANGE** card.

**Every mode except Gun Game starts with a prep phase:** 30 s in Bomb and Hostage, 15 s in Capture Point. During prep nobody can be hurt, defense reinforces and places gadgets, and attack waits outside.

**Modes**
| Mode | Rules |
|---|---|
| **Bomb** | Two sites that sit close together. Attack plants and defense defuses. If every defender dies, attack wins. If every attacker dies before a plant, defense wins. If attack dies *after* the plant, defense still has to defuse. A plant only has to be **started** before the clock hits 0:00; the round keeps going while the plant finishes. A defuse has to **finish** before the bomb timer runs out. |
| **Hostage** | Each round puts the hostage in a different room. Attack grabs the hostage (hold F) and carries them out of the building to an extraction zone (the attacker spawn areas). Defense stops them. |
| **Capture Point** | Team deathmatch with respawns. A team scores every 2 s while only its players stand in the point, and more players score more points. If both teams are inside, nobody scores. If nobody is inside, nobody scores. |
| **Gun Game** | Free-for-all. Every kill moves you to the next gun. Every match picks a new random gun path, all players share it, and it always ends on the **knife**. A knife kill wins. Played on **Paintball** and **Airport**. |

**Maps:** four two-storey maps with stairs, balconies and terraces. Each map has bomb sites, hostage rooms, a capture point and spawns.
| Map | Look | Bomb sites |
|---|---|---|
| Harbor House | waterfront safehouse with shipping containers, sunny afternoon | ground floor |
| Ridge Lodge | snowy mountain cabin with balconies, sunset | upstairs |
| Night Office | corporate floor with glass walls and cubicles, at night | upstairs |
| Villa Sol | Mediterranean villa with a pool, overcast morning | ground floor |

Paintball and Airport are the Gun Game maps.

**Test range** (PLAY → TEST RANGE, desktop and Android): a shooting range with dummies to practise aiming, ADS, recoil, reloads and inspects. Every loadout weapon is on the weapon bar. On Android it has touch controls: a left stick to move, drag on the right side to look, plus buttons for FIRE (two), ADS, R (reload), ⇄ (swap weapon), ⟳ (inspect), ▼ (crouch) and ▲ (jump).

**Operators:** 15 slots per side. One generic operator is filled in on each side for now: **Vanguard** (attack) and **Bulwark** (defense).
- Attack: M4A1 / P90 / VX-12 Marksman · 1911 / Glock / MAC-10 · gadgets: Flashbang, Breach Charge, Claymore, Smoke
- Defense: AK-47 / SG-12 Pump / MP5 · Glock / Deagle / Sawed-Off · gadgets: Barbed Wire, Flashbang, Incinerator, Trip Wire

**Gunsmith:** click a weapon name in OPERATORS to edit it. There are 5 sights (3× 1x and 2× 1.5x), 4 barrels (suppressor, flash hider, compensator, muzzle brake), 3 grips, 2 rails (flashlight / laser), and a "None" choice in every slot. Each part changes recoil, spread or ADS speed. Parts that don't make sense on a gun are hidden instead of replaced: a 1911 gets no grip, and a sawed-off gets no 1.5x sight. Skins and charms are also set here.

**Shop:** 3 cases, standard unlock skins, 6 charms, and an inventory with a 3D viewer (drag to rotate, scroll to zoom).
- Each gun has 7 skins: 3 standard unlocks (buyable) and 4 case-only skins (common, rare, elite, legendary). Some skins appear on several guns. Rare skins can be animated, and there are Doppler phases.
- Case odds: Common 50% · Rare 25% · Elite 16% · Legendary 8% · Knife 1%. Every open is an independent roll.
- Knives: Hunting (Field Case, 250) · Karambit (Operator Case, 550) · Butterfly (Black Ice Case, 950).
- You earn **Ingram credits** from matches. Better K/D/A and wins pay more.

**Gameplay:** WASD, sprint, crouch, prone, lean, ADS, limited ammo with reloads, a draw animation for each gun, and inspect (1 in 10 is a rare inspect; spam inspect with a knife to get spins and flips).
- Windows have boards that break after 3 melee hits or a few bullets.
- Wooden walls and anything else made of wood can be broken. Breach charges and shotguns are fast at it, other guns are slow.
- Defense can **reinforce** walls (hold F at a wall during prep). A reinforced wall needs **2 breach charges**.
- Debris fades out on its own so it doesn't hurt frame rate.
- Headshots are one-tap. Damage is per body part, and the game shows blood, bullet holes, and dismemberment or head gibs on heavy hits (a point-blank shotgun to the head, explosions). Gore can be toggled in Settings.
- **Ragdolls:** bodies fall with physics (joint limits stop knees and elbows bending backwards) and are pushed by the hit that killed them. To protect frame rate, at most 10 ragdolls exist at once, each freezes after 4 s and sinks away after about 9 s.
- **Bot behaviour:** attackers wait at a staging point outside and push one or two at a time over the round instead of all rushing in. Defenders hold their anchors. Bots break through boarded doors and windows (melee or shotgun) and use breach charges on reinforced walls.
- Default AI: every non-player is a `BotBrain`, and the same AI works at any team size (5v5, 100v100). Set *Players per team* in PLAY.

**Settings:** sensitivity, ADS multiplier, FOV, invert Y, toggle crouch/aim, audio buses, graphics presets (Low/Medium/High/Ultra) plus individual options, render scale, FPS limit, V-Sync, fullscreen, and gore.

## Controls
| Key | Action |
|---|---|
| WASD | Move |
| Shift | Sprint |
| C / Ctrl | Crouch |
| Z | Prone |
| Q / E | Lean left / right |
| Space | Jump |
| LMB / RMB | Fire / Aim down sights |
| R | Reload |
| 1 / 2 / 3 | Primary / Secondary / Knife |
| G (or 4) | Gadget 1 (throw / place; press again to detonate a breach charge) |
| B (or 5) | Gadget 2 |
| V | Quick melee |
| T | Inspect |
| F | Interact: plant / defuse / grab hostage / reinforce |
| Tab | Scoreboard |
| Esc / P | Pause menu (sensitivity, volume, leave match) |
| Spectating | ◀ ▶ switch player · C (or the CAM button) cycles camera · 1–6 pick a camera · hold RMB to look around |

**Spectator cameras:** 1 First person · 2 Over the shoulder · 3 Chase · 4 Orbit · 5 Tactical (top-down map of the current floor) · 6 Free cam (WASD to fly, Q/E down/up, Shift for speed; desktop only).

## Project layout
```
game/
  project.godot            Godot project (open this folder in Godot)
  BreachProtocol.csproj    C# project      BreachProtocol.sln
  export_presets.cfg       Windows + Android export presets
  Maps/*.txt               ASCII map layouts (see "Maps" below)
  Shaders/skin.gdshader    procedural skin patterns (camo, fade, doppler, animated...)
  Shaders/world.gdshader   procedural concrete/wood/tiles/grass/...
  Scripts/Core/            Defs (data types), Catalog (ALL content), Profile (save), SoundBank, ModelFactory, Boot
  Scripts/Game/            MatchController (modes/rounds), Actor, PlayerController, BotBrain, ViewModel,
                           Combat, Gadgets, Destructible, Objectives, MapBuilder, Effects, Hud, SpectatorCam
  Scripts/UI/              MainMenu (+Play/Stats/Settings tabs), OperatorsTab (+Gunsmith), ShopTab (+CaseOpening), ItemViewer
  assets/                  (create it) drop-in overrides, see below
```
Your save file (credits, inventory, loadouts, settings) is `user://profile.json`:
`%APPDATA%\Godot\app_userdata\Breach Protocol\profile.json` on Windows.

## Opening and running the project in VS Code
1. Install **Godot 4.6.x .NET** (the "mono" build) and the **.NET 8 SDK**.
2. In VS Code, install the **C#** (or C# Dev Kit) extension and optionally **godot-tools**. Open the `game/` folder.
3. Build with `dotnet build`. To run, open `game/project.godot` in Godot once (it imports the project), then press F5 in Godot.
   You can also run from the command line:

```bash
godot --path game
```

Dev shortcuts (put them after `--`):

```bash
godot --path game -- --match=bomb --map=office --spectate
```

Other flags: `--range` (test range), `--specview=1..6` (starting spectator camera), `--debugbot=<botname>|atk` (prints bot movement debug), `--match=bomb|hostage|point|gungame`, `--map=harbor|lodge|office|villa|paintball|airport`, `--defense`, `--spectate`, `--verbose` (prints kills and rounds), `--rounds=N`, `--gunsmith=m4`, `--case=case_field`.

---

## Asset swap guide

All overrides are **drop-in**. Put a file at the right path under `game/assets/...` and the game uses it instead
of the procedural version. If the file is missing, the procedural model or sound is used. You don't need to change any code.

### Weapons — `assets/models/weapons/<weaponId>.glb`
Weapon ids: `m4 p90 vx12 m1911 glock mac10 ak47 pump mp5 deagle sawedoff knife_default knife_hunting knife_karambit knife_butterfly`

Blender setup for a weapon (example: the 1911):
- **Scale:** 1 unit = 1 meter. The muzzle must point to Godot's **-Z**. In Blender (Z up), that means the muzzle points along **+Y**; export glTF with the default "+Y Up" option. Put the origin at the **pistol grip** (where the right hand holds).
- **Split the model into separate objects** so each part can animate on its own. Name them like the procedural ones (these names are what the procedural animation code moves):

| Part name | What it is |
|---|---|
| `Frame` / `Body` | main body/receiver (doesn't move) |
| `Slide` (child `SlideBody`) | pistol slide: kicks back on every shot and locks back when empty |
| `Bolt` | rifle/SMG bolt or charging handle |
| `Mag` (children `MagBody`, `MagBase`) | magazine: drops out and comes back on reload |
| `Barrel`, `Hammer`, `Trigger`, `TriggerGuard`, `Stock`, `Pump`, `IronFront`, `IronRear` | everything else |
| Knives: `Blade`, `BladeTip`, `Handle`, `HandleA`, `HandleB` | butterfly knives flip `HandleA`/`HandleB` |

- **Sockets:** add Empties with these exact names: `Socket_Muzzle` (end of the barrel; flash and suppressor go here), `Socket_Sight` (top rail), `Socket_LeftHand` (where the support hand holds), `Socket_Eject` (ejection port), `Socket_Charm`, `Socket_Grip` (under the handguard), `Socket_Rail` (side rail).
- **Skins:** skin materials are applied to every mesh **except** meshes whose name starts with `noskin` (for example `noskin_Sights`), so you can keep parts like iron sights or rubber grips their own color.
- **Animations (optional):** add an AnimationPlayer/Actions with these names. Any clip you include replaces the procedural version, and anything missing falls back to it:
  `draw`, `fire`, `reload`, `reload_empty`, `inspect`, `inspect_rare`, `inspect_spam` (knife tricks), `slash` (knife).
  In Blender, make each one an **Action**, push it to an NLA track, and export as glTF 2.0 (.glb) with "Animations" enabled.
- Export → glTF 2.0 Binary → `game/assets/models/weapons/m1911.glb`. Then open Godot once so it imports the file.

### Attachments, charms, gadgets, operators
| Override path | ids |
|---|---|
| `assets/models/attachments/<id>.glb` | `reddot holo reflex acog15 prism15 suppressor flashhider compensator muzzlebrake vertical angled stubby flashlight laser`, origin = mount point |
| `assets/models/charms/<id>.glb` | `die skull star duck heart crown`, origin = ring |
| `assets/models/gadgets/<id>.glb` | `flash breach claymore smoke barbwire flash_d incendiary tripwire bomb` |
| `assets/models/operators/<opId>.glb` | `vanguard bulwark`. The rig needs **Node3D/bone names** `Hips > Torso > Head, ArmL > ForearmL, ArmR > ForearmR` and `Hips > LegL > ShinL, LegR > ShinR`. Limbs point down -Y from the pivot. Gameplay poses these nodes (aim, walk, crouch, prone, lean). Hitboxes and dismemberment are attached by name. |

### Skins
- **Texture override:** `assets/skins/<styleId>.png` replaces the procedural pattern for that skin on every gun
  (style ids are in `Catalog.cs`, e.g. `tiger`, `doppler`, `cobalt_fade`, `neon_pulse`). Use a seamless texture; it is triplanar-mapped, so you don't need UVs.
- Procedural patterns are in `Shaders/skin.gdshader` (`pattern` 0–11).

### World textures
`assets/textures/<mapId>_wall.png`, `<mapId>_floor.png`, `<mapId>_ceiling.png`, `<mapId>_ground.png`, `wood.png`, `wood_dark.png`.
These are seamless and triplanar, so any tiling image works.

### Sounds — `assets/sounds/<id>.ogg|.wav|.mp3`
- **Per-gun shots:** `shot_<weaponId>` (e.g. `shot_m1911.ogg`) and `shot_<weaponId>_suppressed`. If a gun has no file, it uses its class sound:
  `shot_rifle shot_smg shot_pistol shot_heavy shot_shotgun shot_suppressed`.
- **Weapon handling:** `dry_fire mag_out mag_in bolt pump draw knife_draw knife_swing knife_hit knife_flip`
- **Movement/impacts:** `footstep jump land impact_wood impact_concrete impact_metal impact_flesh headshot hitmarker wood_break`
- **Gadgets/objectives:** `explosion flashbang tinnitus smoke_hiss fire_loop wire barbwire beep bomb_beep plant defused throw bounce`
- **Voice:** `grunt_hurt grunt_hurt2 grunt_death grunt_jump grunt_breath`
- **UI/music:** `ui_click ui_hover ui_back purchase case_tick reveal_common reveal_rare reveal_elite reveal_legendary reveal_knife round_win round_lose music_menu`

The full list is the `Synth(...)` switch in `Scripts/Core/SoundBank.cs`. Any id you provide a file for wins over the synthesized sound.

### Icons — `assets/icons/<id>.png`
These replace the procedural UI icons for gadgets, operators and cases (the id is the item id).

---

## Adding content
Almost everything is data in **`Scripts/Core/Catalog.cs`**.

**New weapon**

```csharp
var mp7 = W("mp7", "MP7", WeaponClass.SMG, Slot.Primary, "Compact PDW.",
            new[] { "reddot", "holo", "reflex" },       // allowed sights
            new[] { "suppressor", "flashhider" },       // allowed barrels
            new[] { "vertical", "stubby" },              // allowed grips
            AllRails);                                    // allowed rails
mp7.Damage = 27; mp7.Rpm = 950; mp7.MagSize = 40; mp7.RecoilV = 0.8f; ...
```
Then add `"mp7"` to an operator's `Primaries`, add a `case "mp7":` in `ModelFactory.BuildWeapon` (or just drop `assets/models/weapons/mp7.glb`), and add a `shot_mp7` sound (or drop `assets/sounds/shot_mp7.ogg`).

**New skin:** `S("my_style", "My Style", pattern, colorA, colorB, colorC, scale, ...)`. Then make it an `Unlock(weaponId, "my_style", price)`, or put it in a case with `Spin(case, weaponId, common, rare, elite, legendary)`.

**New operator:** copy the `vanguard` block. Give it an id, a side, weapons, gadgets and colors. It fills the next free slot in the 15-slot grid automatically.

**New charm:** add to `Charms` and to `ModelFactory.BuildCharm` (or drop a .glb).

**Maps:** `Maps/<id>.txt` is an ASCII grid where every character is a 1.3 m cell:

| char | meaning | char | meaning |
|---|---|---|---|
| ` ` | outside (grass/ground) | `.` | inside floor (with ceiling) |
| `#` | concrete wall (indestructible) | `W` | wood wall (breakable/breachable) |
| `R` | wood wall that defense can reinforce | `w` | window with boards |
| `D` | doorway with breakable barricade | `/` | open doorway |
| `A` `B` | bomb sites | `H` | possible hostage spot |
| `P` | capture point | `a` / `d` / `g` | attack / defense / gun-game spawns |
| `c` `C` `t` `T` `S` `I` | crate, car, tree, table, shelf, inflatable (paintball) | `G` | glass wall (shatters, bullets pass) |
| `^` `v` `<` `>` | stairs going up in that direction (the run starts at its low end, one cell per 0.875 m rise) | `o` | opening in the floor above a staircase |
| `,` | balcony / terrace (floor with no ceiling; railings are added automatically) | `~` | water |
| `K` | shipping container | `L` | pillar |
| `U` | cubicle partition | `k` `b` | counter, sofa |

**Floors:** put each storey in the same file, separated by a line that starts with `=`. Each storey is 3.5 m tall. A stair run on floor N climbs the full 3.5 m over its length (4 cells feels right) and must end next to `o` cells on floor N+1 (the opening you arrive through). The upper floor's `.` cells get a ceiling or roof automatically. Stair runs get side walls so they can only be entered from the bottom.

Add a theme (lighting, sky, materials, which modes it supports) for the new id in `MapBuilder.Themes`. The PLAY tab lists maps from that table automatically.
Navigation for bots is baked automatically when the map loads.

---

## Building releases
Requirements: Godot 4.6.2 .NET with export templates installed.
- Windows: the .NET 8 SDK is enough.
- Android: the **.NET 9 SDK (or newer)**, a JDK 17+, the Android SDK (or at least build-tools with `apksigner`), and a keystore. Godot exports C# on Android as net9.0; the `.csproj` switches to net9.0 automatically for Android.

```bash
cd game
```

```bash
godot --headless --export-release "Windows Desktop" ../build/windows/BreachProtocol.exe
```

```bash
GODOT_ANDROID_KEYSTORE_RELEASE_PATH=/path/to/release.keystore GODOT_ANDROID_KEYSTORE_RELEASE_USER=alias GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD=pass godot --headless --export-release "Android" ../build/android/BreachProtocol.apk
```

Zip the whole `build/windows` folder for the Windows release. The exe needs the `.pck` and the `data_*` folder next to it.
