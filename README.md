# RE4R-style FPS controller (Unity)

First-person controller + handgun with RE4 Remake–style movement and aiming, on a flat test plane.

## Run
1. Open this folder in Unity Hub with **Unity 6000.7.1f1** (6.7 LTS). Older versions from 2022.3 should still work.
2. Open any empty scene and press **Play**. `RE4DemoBootstrap` builds the level, player, gun and targets in code.

To use in your own scene: add a GameObject with `CharacterController` + `RE4Player`, then add `RE4Gun` (one per weapon, pick a Kind), `RE4WeaponSwitcher` and `RE4Knife` to its camera.

## Controls
| Input | Action |
|---|---|
| WASD | Move |
| Shift | Sprint |
| Alt Alt (double-tap) | 180° quick turn |
| RMB (hold) | Aim (slow walk, zoom, laser) |
| LMB | Fire (only while aiming; hold for the TMP) |
| R | Reload (bolt thrower, loaded: swap bolt / mine bolt) |
| 1 / 2 / 3 / 5 / 6 / 7 / 8 / 9 / 0 / - / = / 4 / mouse wheel | Switch pistol / shotgun / sniper / TMP / bolt thrower / rocket launcher / grenade / flash grenade / incendiary grenade / magnum / semi-auto rifle / knife (wheel zooms while scoped) |
| LMB (knife equipped) | Knife slash (tap up to 3× for a combo) |
| RMB (hold, knife equipped) | Knife guard / parry |
| V (hold) | Knife guard / parry with any weapon |
| Space | Jump / climb / vault (parkour); hold it to grab ledges, poles and bars |
| E (hold) | Grappling hook |
| F | Stab a stunned (yellow) enemy in the head: instant kill / drop kick while sprinting |
| C / Ctrl | Crouch (hold) / dodge (tap) |
| Left Alt | Dash (RE3R-style) |
| T | Flashlight on / off |
| Tab / I | Open the case (inventory) |
| G | Take a weapon from a weapon case / trade with the trader |
| B | Barricade the door or window in front of you / take the barricade down |
| X | Stormglass suit (once you've claimed it at the top of the spire): call it. While wearing it, tap to disarm or arm, hold to send it away |
| Esc | Pause menu (rebind keys, mouse sensitivity, invert Y) |
| Click | Recapture mouse (e.g. after alt-tab) |

Defaults listed; every key except Esc can be rebound.

## Stormglass Spire & suit
- **Spire:** a 92 m glass tower (142 m to the tip) through the market hall's roof. **On foot:** from the hall roof, seven legs of 12 m wind up the outside, each about a different move: ledges, wall run and pole, swing bars, zipline and wall climbs, paraglider in an updraft, leaps between holds, wall to wall. **Inside:** from the lobby, seven rooms one above the other round the glass lift shaft, each climbed its own way: hanging garden, archive, engine hall, turbine shaft, cistern, hall of columns, suit workshop. The way up is the hole in each ceiling. Every room has a door to the deck outside, so you can swap between the two climbs. Anything to hold on to has a violet edge. **Lift:** in the lobby on the hall floor, **G** to ride.
- **Suit:** on its stand in the glass room at the top. **G** puts it on (hold **Space** to skip the show). From then on **X** calls it down anywhere, even while you're falling; hold **X** to send it away. Dying takes it off.
- **Disarm:** tap **X** while wearing it and the helmet, arms and legs fold back. The chest stays on and still takes 40% of each hit, and you move, climb, shoot and hook as normal. Tap again to arm, on the ground or in mid-air. The charge refills either way.

| In the suit | |
|---|---|
| WASD | Walk; in the air, fly where you look |
| Space / C | Take off, up / down, land |
| Shift | Run; boost (~150 km/h). Fly through zombies to send them flying |
| LMB (hold) | Lightning: aims itself a little, jumps to up to 3 more zombies |
| RMB (hold, let go) | Lightning strike from the sky where the ring is |
| F | Shock everyone round you; from more than 4 m up, dive and slam |
| V | Third person / from inside |

- Attacks use charge (bottom right), which comes back by itself. Hits do 30%, falls nothing. No weapons, hook or case unless it's disarmed.
- **Skyscrapers:** a dozen towers (58–150 m) stand beyond the walls, with roofs to land on and supplies on each. The walls open upwards only for the suit. Out there you can disarm it on a roof but not send it away, and if you fall it closes round you by itself. The storm turns you back about 330 m out and 230 m up.
- Code: `RE4Spire` (tower and climb), `RE4SpireInside` (the rooms you climb), `RE4SpireLooks` (furniture and detail), `RE4Lift`, `RE4SuitStand`, `RE4Suit` (flight, attacks, camera, HUD; numbers to tune at the top), `RE4SuitFigure` (looks), `RE4Lightning`, `RE4Skyscrapers`, `SfxStorm`.

## Case (inventory) & weapon cases
- **Start**: handgun (200 spare rounds), knife, 3 frag, 3 flash and 3 incendiary grenades. Every other weapon lies in a **weapon case** (glowing hard case) with a box of its ammo: TMP on Mill Lane, shotgun in the plaza, bolt thrower in the market hall, magnum on the warehouse dock, rifle on tenement B3's roof, sniper on the clock tower roof, rocket launcher on top of the container stack.
- **G** at a weapon case takes the weapon. No room: the case screen opens with it beside the grid; close without placing it and it stays on the ground.
- **Tab / I** opens the case (game pauses): 10 x 7 grid, items take fixed blocks (handgun 3x2, shotgun 6x2, rifles 7x2, bolt thrower 4x3, rocket launcher 8x2, ammo 1x1 / 1x2). Click to pick up and put down (or drag), R / right-click turns, drop ammo on the same ammo to merge, **Equip**, **Drop on the ground**, **Auto-sort** (biggest first).
- Every item shows its picture, with a big one in the side panel for the one you've picked (at the trader's too). They're drawn from the real models the first time you open the case (`RE4ItemIcons`), so they follow if a model changes.
- Only weapons in the case can be equipped; pickups only take what fits ("No room in the case"). Dropped weapons go back in a weapon case at your feet. The knife stays on the belt; medkits heal on pickup as before.
- Code: `RE4Inventory` (grid, UI, follows each gun's ammo), `RE4ItemIcons` (pictures), `RE4WeaponCase`, loadout + placements in `RE4DemoBootstrap`.

## Trader & money
- **Coins**: every enemy drops some; walk over them. Zombies 50–150 ptas, sprinters 100–200, fliers 150–300. The total is top right, under the wave.
- **Trader**: a hooded man with a blue lantern. Every 5 minutes of play he turns up in another random area (streets, plaza, market hall, service yard, construction site, back streets, outer districts), at least 20 m from you, and stays until he moves on. A **TRADER** marker shows the way. Shots and zombies leave him alone.
- **G** next to him opens the trade screen (game pauses), with two tabs. Pick something, then one or a whole stack.
  - **Buy**: every weapon you don't carry (7,000–20,000 ptas), ammo for those you do, grenades, and first aid (600 ptas, heals 50 on the spot). He asks twice what he pays and never runs out. It has to fit in the case; if it doesn't, he offers to sort it. Weapons lying in the city stay there.
  - **Sell**: everything in the case. Weapons ask twice. The knife isn't in the case, so it can't be sold.
- Code: `RE4Trader` (areas, `interval`, marker), `RE4TraderBody` (looks), wares and prices in `RE4Inventory` (`Restock`, `WeaponPrice`, `AmmoPrice`, `Asks`), coins in `RE4AmmoBox` (`MoneyFor`).

## Pause menu & keybinds
- **Esc** pauses (time and audio freeze) and frees the mouse; the game also pauses when the window loses focus.
- **Controls**: each action has a primary and secondary slot. Click a slot, then press a key or mouse button (Backspace clears, Esc cancels). A key already used elsewhere is moved, with a notice.
- Look sensitivity slider, invert Y and **Attack markers** on/off; **Reset to defaults** restores everything.
- Saved in PlayerPrefs. HUD prompts (`[F] STAB`, the control list) show your current keys. The control list is up for the first few seconds; **F1** brings it back.
- Code: `KeyBindings` (map + save), `GameInput` (reads it), `RE4PauseMenu` (UI, auto-added to the player).

## Night
- Night is the default; tick **Daytime** in the pause menu (Controls → GAME) for the sun and sky. Saved.
- Moonlit and hazy: a low moon behind drifting cloud (`RE4Sky` shader), dark blue fog that matches the horizon, lit windows and clock faces, lamp cones, puddles. Day has a low warm sun and broken cloud; street lamps and the flashlight go off.
- **Film look** (`RE4PostFx`, Built-in render pipeline only): bloom, contact shadows, filmic tonemapping, colour grade, vignette, grain. **Film effects** on/off and **Brightness** are in the pause menu (Controls → GAME), saved.
- Looks right in both Gamma and Linear colour space; Linear (Project Settings → Player) has the richer light.
- A small light around the player (~7 m, `PlayerLight` in `RE4DemoBootstrap`) — zombies walk out of the darkness into it.
- **Flashlight** (T): a shadow-casting beam ~32 m long with a bright middle and soft edge that trails your aim slightly. It eases off when something is close so walls and faces don't burn out. On at start (at night).
- Street lamps cast a pool of light under the head, and a few flicker; interior lamps light a few metres. Muzzle flashes and glowing zombie eyes show in the dark.

## Map editor (build mode)
- Turn on in **Esc → Controls → GAME → Map editor** (saved). While it's on, weapons are holstered and every gameplay action is off (fire, aim, reload, guard, stab, grapple, crouch / dodge, dash, case, interact, weapon keys), and nothing can hurt you. The flashlight still works.
- **Fly** (default): noclip camera — WASD along where you look, Space up, C down, Shift fast. **F** switches to walking (Space jumps / parkour) and back.
- **Ghost placement**: a see-through copy of the mesh follows the crosshair and sits flush on any surface (floors, walls, roofs, other built meshes).
- **Meshes**: Cube, Sphere, Cylinder, Capsule, Wedge, Pyramid, Cone, Stairs, Hex prism, Arch.

| Input | Action |
|---|---|
| LMB | Place (the new mesh becomes selected) |
| RMB | Select a built mesh / deselect |
| Wheel / 1–0 | Pick mesh |
| Q / Z | Rotate 15° |
| [ / ] | Smaller / bigger |
| X | Align to surface on/off |
| O | Snap to built meshes on/off (default on): a mesh you place or drag along an arrow lines its edges / faces / centre up with nearby built meshes (within 0.3 m; snapped-to meshes outline in cyan). Near a rotated mesh the ghost turns (about the surface it's on) to the nearest 90° step of that mesh's rotation so they meet face to face; aiming at a flat face of a built mesh turns it to match too. Arrow drags snap along the drag direction against any mesh, rotated or not |
| N | Grid snap on/off (0.5 m place, 0.25 m move, 15° rotation sliders) |
| B | Build menu: mesh, size X/Y/Z, rotation, colour, and the same for the selected mesh (resizing / reshaping it keeps its bottom in place) (duplicate, delete, change shape) |
| M | Move / rotate / scale selected: drag the X / Y / Z arrows to move, the rings to rotate, the small boxes to stretch along the mesh's own X / Y / Z, or the centre box to scale evenly; the bottom stays where it is, so it grows upward from the floor (grid snap: 0.25 m / 15° / 0.25 m sizes; L = local / world axes; M, RMB, Enter or Esc = done) |
| Del / Backspace | Delete selected |
| Ctrl+C / Ctrl+X | Copy / cut the selected mesh (shape, size, colour, rotation) |
| Ctrl+V | Paste: the ghost becomes the copied mesh; LMB places copies (repeat), Q / Z turn, [ ] size, RMB / Esc / picking a mesh stops. Copy / Cut / Paste buttons in the build menu too |
| Ctrl+Z / Ctrl+Y (or Ctrl+Shift+Z) | Undo / redo (also buttons in the build menu): place, duplicate, delete, clear all, axis moves, ring rotations, gizmo scaling and the selected mesh's size / rotation / colour / shape edits (one drag = one step; 200 steps) |

- The game freezes while the build menu or axis move is open.
- Built meshes are solid (mesh colliders), saved to `persistentDataPath/RE4R_map_edits.json` automatically and loaded on start. **Clear all built** in the build menu removes them.
- Code: `RE4MapEditor` (auto-added by `RE4Player`).

## RE4R feel
- Can only shoot while aiming; gun sits at low-ready otherwise.
- Aiming slows you to a crawl and lowers look sensitivity.
- Reticle starts wide and **focuses** while you hold still; moving, turning and firing widen it. Shots land randomly inside the circle. It turns red when fully focused.
- Laser sight with a wobbling dot, camera recoil, 10-round mag.
- **Blender models** (`RE4Models`, `Assets/Resources/Models`): every weapon, grenade and round, your arms and legs, and the full body in the Stormglass suit. Slides, bolts, pumps and cylinders move with the shot and the reload (`RE4GunParts`). [`Art/Blender`](Art/Blender/README.md) builds them. If a model is missing, the old code-built one is used.
- Headshots stagger targets; body shots flinch.
- **Leg shots**: two hits to the legs (one from the sniper) drop an enemy to one knee for 2.2 s, open for a head stab. Leg shots don't break a windup's super armor.

## Shotgun (W-870 style)
- Pump action (~1 shot/s), 5 shells, reloads one shell at a time — aim to interrupt the reload.
- 9 pellets land inside the wide reticle; damage falls off hard past ~4 m.
- Point-blank (5+ pellets within 4.5 m) **knocks enemies down**. 2+ pellets **staggers them open** for a head stab, even mid-windup.
- No laser; reticle is centered.

## Sniper rifle (SR M1903 style)
- Aim = look through the scope. Two zoom levels (mouse wheel). You can't move while scoped.
- Bolt action (~1.4 s between shots), 5 rounds, 2.6 s reload.
- Slow scope sway; the spread ring shrinks to nothing when you hold steady.
- Headshot kills a zombie outright, body shot staggers. The bullet **pierces up to 3 enemies** in a line.

## Semi-auto rifle
- **Key =** (after -). Scoped like the sniper (aim = look through the scope, mouse wheel for 2 zoom levels), but semi-auto: fires as fast as you click (~3.5/s), 10-round magazine, 30 spare, 2.2 s reload.
- 3 body / 9 head (a headshot kills a walker); the bullet **pierces 2 enemies**. Lighter recoil and less scope sway than the sniper, and no bolt to work between shots.
- You can **walk slowly while scoped** (the sniper locks you in place); moving widens the spread.
- Loud: heard 70 m away, like the sniper.

## TMP (machine pistol)
- **Key 5.** Full auto: hold fire while aiming, ~13 rounds/s, 30-round mag, 120 reserve, 1.8 s reload.
- Weak bullets (0.5 body / 1.5 head, a bit less past 20 m), banked per enemy so two body hits = 1 HP. A walker takes about a second of sustained body fire.
- Spread blooms with every shot; fire in short bursts to keep the reticle tight. Light recoil that climbs over a long burst. No laser.
- Headshots still stagger, every limb hit can still shoot a limb off.

## Magnum
- **Key -** (the key after 0). Six-shot revolver: 0.75 s between shots, 12 spare rounds, 2.4 s reload (cylinder out, cases rain down, speed loader, snap shut).
- 6 body / 18 head: a body shot nearly drops a walker, a headshot kills anything. Every hit **staggers** (open for a head stab, even mid-windup), and the bullet **pierces 2 enemies**.
- Heavy recoil and bloom: wait for the reticle to settle between shots. No laser. Heard 60 m away.
- Ammo is rare: magnum boxes drop less than half as often as regular ammo (rockets are rarer still).

## Bolt thrower
- **Key 6.** One bolt on the rail, re-cocked after every shot (1.1 s). Laser sight. 10 bolts + 3 mine bolts.
- Bolts are real projectiles: fast (60 m/s) with a little drop, so lead and hold high at range.
- 4 body / 12 head (a headshot kills a walker). A bolt **pierces 2 enemies** and staggers them open for a head stab, even mid-windup.
- **Near silent**: only zombies within ~8 m hear the shot (guns pull them in from 45 m).
- **Pick bolts back up**: walk over bolts stuck in walls, floors or corpses (not living zombies). Quiver holds 20.
- **Mine bolts**: press **R** with a bolt loaded to swap types. A mine sticks to whatever it hits, arms after 0.6 s and blinks red. A zombie within 2.6 m sets it off (fast beep, 0.3 s): knockdown within 3 m, stagger out to 4.5 m, corpses thrown. It hurts you too if you're within 3 m. Up to 6 armed at once.
- Code: `RE4Gun` (`Kind.BoltThrower`) and `RE4Bolt` (flight, sticking, pickup, mines).

## Rocket launcher
- **Key 7.** One rocket loaded, 2 in reserve, 2.6 s reload. Carried on the shoulder; no laser.
- The rocket leaves the tube at 20 m/s and the motor pushes it to 50 m/s. It flies dead straight (no drop) with a flame, light, smoke trail and a 3D roar.
- Explodes on the first thing it touches, or after 5 s in the air. A direct hit adds 20 damage.
- Blast: 20 damage at the centre falling to 5 at 6.5 m. Everything within 4.5 m is **knocked down**, the rest staggered; corpses and loose props are thrown. Zombies within 80 m hear it.
- **It will hurt you**: up to 60 damage within 5 m. Don't fire at a zombie in your face.
- Sound: backblast crack and the rocket roaring away; a crackling motor that spools up in pitch as it speeds up; a huge blast (sub-bass, fireball, debris raining down, echoes rolling off the buildings), bigger than a mine's; your ears ring if you're caught near one. The reload is timed to the rocket going into the tube.
- Code: `RE4Gun` (`Kind.RocketLauncher`), `RE4Rocket` (flight), `RE4Explosion` (the blast, shared with the mine bolt).

## Hand grenade
- **Key 8.** 1 in hand, 4 on the belt. Aim to raise it: a yellow **arc** shows the throw and an orange ring marks where it lands. Fire to throw (16 m/s, a little above your aim line).
- It bounces and rolls (with clunks), and goes off **2.5 s after the throw**, not on impact; the fuse cap flickers faster near the end. The next one is drawn automatically (pin pull, 0.7 s).
- Blast: 15 damage at the centre falling to 4 at 5.5 m, **knockdown within 3.5 m**, stagger further out, corpses thrown, heard 70 m away. Up to 45 damage to you within 4 m.
- Code: `RE4Gun` (`Kind.Grenade`, arc preview) and `RE4Grenade` (physics, fuse).


## Flash grenade
- **Key 9.** 1 in hand, 3 on the belt. Thrown exactly like the hand grenade (arc preview, bounces, 2.5 s fuse). Grey canister with a pale band.
- **No damage.** Every zombie within 12 m that has a clear line to the flash is **stunned for 2.5–4.5 s** (longer the closer) and left open for a head stab, even mid-windup. Fliers drop out of the sky.
- **Don't look at it**: within 15 m with a clear line, your screen whites out, up to ~3.5 s when you're close and facing it, much less if it's behind you. Your ears ring up close.
- Quieter than a frag (zombies within 40 m come to look).
- Drops: loose flash grenades share the grenade drop (about 1 in 3 when you carry both).
- Code: `RE4Grenade` (`flash` variant, white-out), `RE4Target.Blind`, `RE4Gun` (`Kind.FlashGrenade`).


## Incendiary grenade
- **Key 0.** 1 in hand, 3 on the belt. Thrown like the hand grenade (arc preview), but it **bursts on its first hard impact** (or after 2.5 s in the air). Dark-red canister with an orange band.
- Leaves a **pool of fire** 3.2 m across for 8 s (flames, light, crackle). If it bursts on a wall, the fire drops to the ground below.
- Zombies that stand or walk in it **catch fire**: 1 HP and a flinch every 0.5 s, still burning for 3 s after they leave. Fliers overhead are out of reach. Death puts the flames out.
- **Don't stand in it**: 5 damage every 0.5 s.
- Drops: loose incendiaries share the grenade drop (frag 2 : flash 1 : incendiary 1, among the kinds you carry).
- Code: `RE4Fire` (pool + `RE4Fire.Burning`), `RE4Grenade` (`fire` variant), `RE4Gun` (`Kind.IncendiaryGrenade`).

## Dash (RE3R-style)
- **Left Alt** bursts ~2.6 m in your movement direction (backwards with no input). Can't aim mid-dash; 0.6 s cooldown.
- **Double-tap Alt** (within 0.3 s) for a 180° quick turn; the second tap cuts the dash short.
- **Perfect dodge:** if an attack (any kind, even a grab) lands within 0.2 s of starting the dash, it misses, time slows, and your reticle snaps to full focus for 1.5 s — line up the counter-headshot.
- A mistimed dash only helps if it carries you out of reach.

## Upgrade syringes
- 8 glowing syringes sit at street level around the map (never within 15 m of you). Walk into one to inject it.
- Colour = upgrade: **cyan** move speed +8%, **yellow** reload speed +10%, **orange** fire rate +8%, **red** max HP +15 (and full heal), **green** magazine size +20% (not the bolt thrower), **purple** steady aim (faster focus, tighter reticle).
- Each stacks to level 5; a maxed type heals 25 HP instead. Levels show above the health bar.
- A new syringe appears elsewhere 25 s after each pickup. Code: `RE4Syringes`.

## Endless zombies
`RE4ZombieSpawner` keeps zombies coming forever, in two kinds. Both turn up on the open street, always out of your sight.
- **Hordes**: a pack gathers 26–46 m away, knows where you are, and marches on you together at 1.6 m/s. Within 18 m they break ranks and each moves at its own speed. The first (8 strong) sets off after 5 s. Each wave (30 s) adds 2 more and brings them 10% closer together: from 40 s apart down to 18 s. Wipe one out and the next sets off 8 s later.
- **Stragglers**: loners scattered 14–40 m around you. They don't know you're there, and shuffle about until they see or hear you. The ring moves with you.
- **Max zombies** (pause menu, 1–500, default 24) counts everyone. A quarter are stragglers (40 at most), the rest is room for hordes. A higher max brings bigger hordes (up to 40), more often.
- **Sprinters** join from wave 2 (10% of spawns, +5% a wave, up to 35%). They keep step with their horde until it breaks ranks. Gaunt, red eyes, a shriek when they come for you, then a full sprint at ~5 m/s, just under your own sprint. Only 5 HP and a quicker swing (0.6 s windup), so drop them before they close or parry the swing. Spawn one yourself with `RE4Target.CreateZombie(pos, yaw, variant, sprinter: true)`.
- **Fliers** join from wave 3 (8% of spawns, +4% a wave, up to 25%); two also perch on the clock tower. Bat-winged, they take off with a shriek and circle ~6 m above you. When one hovers and glows **orange** it's about to dive-bomb (25 dmg). **Parry** it (RMB with the knife, or V) to knock it out of the air, or **dodge/dash** late so it misses and slams into the ground, stunned and open for a head stab. Any stagger in the air (headshot, shotgun) drops it too. 6 HP. Spawn one with `RE4Target.CreateZombie(pos, yaw, variant, flier: true)`.
- Spawned bodies disappear 6 s after death and are pooled for reuse; corpses count toward the max, so the scene never holds more bodies than the slider allows. Anyone you leave far behind (75 m, stragglers 55 m) goes back to the pool while you aren't looking, and turns up nearer to you. The hand-placed zombies still respawn where they started.
- Top-right shows wave, zombies alive / max, and kills. All numbers are tunable on the spawner.
- **Ammo drops**: any enemy has a 40% chance to drop an ammo box for a random gun you carry (colour-coded: brass pistol, red shotgun, green sniper, blue TMP, grey bolts, olive rocket — rockets are 5× rarer than the rest). Walk over it to pick it up; it blinks then vanishes after 60 s. Code: `RE4AmmoBox` (hooks `RE4Target.AnyDied`).
- **Coins**: every enemy drops some, see [Trader & money](#trader--money).
- **Health drops**: separately, a 20% chance of a first-aid kit (white, red cross) that heals 20–35 HP. It stays on the ground while you're at full health.
- **Grenade drops**: separately, a 12% chance of 1 hand grenade (25% of the time 2), lying on the ground as the real grenade model.
- **Barricade drops**: separately, a 22% chance of a bundle of boards: one barricade (see **Windows, doors and barricades**).

## City block: "Block 01 — Market Quarter"
The middle of the map, built from the level design mockup, 125 × 90 m. You spawn at its south-west corner (Canal Road / Mill Lane) facing north. Round it runs the outer ring, and beyond that the [outer districts](#outer-districts).
- **Outer ring:** 21 more buildings (5–18 m) line the far side of every street, with 6 m cross-streets through to the outer districts. Fire escapes on the street faces of the taller ones; every cross-street has a way over it, so you can run the whole ring without touching the ground (see **Rooftop loop** below). Water tanks on 12 m+ roofs are grapple points.
- **Rooftop loop** (`RE4Rooftops`): clockwise from the north-west corner, scaffold decks → footbridge with a billboard to wall-run → swing bar → stair tower → steel stairs → boards → decks → swing bar → long drop onto mattresses → fire escape → swing bar → steel stairs → stair tower → swing bar → decks → swing bar → decks → stair tower → swing bar → footbridge and billboard → swing bar. Four extra ziplines run back down from the tall roofs. Roofs carry low ducts to vault, raised ducts to slide under, stair heads, chimneys, solar panels, washing lines and aerials.
- **Slide loop** (`RE4Slopes`): the street edge of the ring is a slide lane. Clockwise or not, sheet-metal chutes (yellow hoops and arrows mark the top) run down from every tall roof to the next lower one, plank ramps fly you up to the higher ones, slate humps are there to pump over, and a ski jump goes from the west row's 16 m roof across to the 11 m one. More chutes drop from tenement B2 over the market hall to the shops, from the warehouse into the construction site, down to Canal Road's corner, and over the bus. Sprint onto a chute and you slide by yourself. You can run up them; zombies can't (`RE4Slick`).
- **Street crossings:** a broken truss bridge over Mill Lane (jump the gap), a signal gantry over the north street (bar → catwalk → bar), a pipe bridge over the east street (vault the valve chest, slide under the pipe) and a pedestrian overpass with stairs over Canal Road. Scaffold decks climb from the market hall to tenement B2, and stone ledges climb the clock tower's east wall from B1's roof.
- **Street props** (`RE4StreetProps`): cars, vans and a stranded bus to climb and vault, concrete barriers, sandbags, trees, benches, bus shelters, phone boxes, a kiosk, crates, pallets, barrels, skips and board fences. The ring road isn't a plain square: three of its corners have islands (a clock, a tree, a field gun) and 15 kerb build-outs make you weave.
- **Blender models** (`RE4CityModels`, `Assets/Resources/City`): the vehicles, trees, benches, phone boxes, market stalls, crates, dumpsters, rubbish and furniture come from the Model-Storage collection; [`Art/City`](Art/City/README.md) brings them in. They are looks only: what you bump into and climb is unchanged. If a model is missing, the old code-built one is used.
- **Left behind** (`RE4LeftBehind`): traffic lights, stop signs, gas lamps, bicycles, motorbikes, vending and cash machines, trolleys, suitcases, skips, quarantine notices and an ambulance at the checkpoint; a playground and picnic tables in Beacon Park, a well and churchyard in the Old Lanes, a rowing boat in the canal, and six drum fires (`RE4DrumFire`) that light their corner at night.
- **Interiors:** 9 outer-ring buildings are enterable (front door on the street, back door on the alley, and smashed windows on the front, back and one end). Inside: a floor every ~4 m, lamps, tables/shelves/counters as cover, a zombie on the ground floor, and switchback ramps up the back wall to a roof hatch. The space under each ramp is walled in, so nothing gets stuck beneath it.
- **Walls:** a quarantine wall stands behind the outer districts, 86 m out from the block, with the rest of the city over the top. You see 15 m of it, but it stops you up to 260 m. Too tall to climb, and you can't grapple or wall-run on them, so only the Stormglass suit gets you out. Zombies never spawn outside them.
- **Combat route (beats 1–4):** zombies on Mill Lane (west street) → zombie ambush in the plaza (fountain + barricades for cover) → market hall interior through the west arches (stalls as cover) → service yard crates. Enemies only wake when you get within 14 m, so each beat triggers in turn.
- **Up top (beats 5–7):** climb the fire-escape stack in the 4 m wall-run alley to the tenement roofs (12 m, 3 m gaps), then grapple the clock tower lip (24 m) for a sniper perch over the plaza.
- **Shortcut:** from Canal Road climb dumpster → crate → shop roofs, grapple the market hall lantern (G3, on the west end of the roof), then the B2 water tower (G2).
- **Construction site:** container stairs (2.2 / 4.4 / 6.6 m) and a crane jib (G4) to swing from.
  Detail (`RE4ConstructionSite`): containers drawn as stacked corrugated units with rails, corner castings and door bars; a lattice tower crane with ladder, cab, apex ties, counterweights, trolley, hook and red warning lights; a half-built concrete frame (climb brick pallet → formwork stack → 3.9 m slab) with props, rebar and starter bars; scaffolding; site cabin with a door light, portable toilet, skip, sand and gravel heaps, brick and cement pallets, rebar, pipes, planks, cable drum, wheelbarrow, cones, barriers, puddles, a mesh fence with warning signs, and two floodlight towers with real spotlights. The original colliders (container stairs, crane, fence) are unchanged, so climbing and grapple G4 work as before.
- **Streets:** procedural textures at real-world scale (cracked asphalt, 60 cm paving slabs, a cobbled plaza, concrete service yard and hall floor, a dirt construction site). Kerbstones, gutters with storm drains, worn lane paint (double yellow / dashed white), zebra crossings with stop lines, manholes, asphalt repair patches, lamp posts every 20 m, corner bollards, hydrants and bins. Code: `RE4Streets`.
- **Buildings:** brick and weathered-render textures, framed windows (plain, curtained or with blinds) with stone sills and lintels, the odd AC unit or flower box, plinths, floor bands and cornices, panelled doors, tar-and-gravel roofs, a roller door and clerestory windows on the warehouse. Windows are set back into the walls, with quoins, brick arches, pediments, glazed shopfronts, awnings, painted adverts and iron balconies. Sills, lintels, AC units, flower boxes, balconies, bands and cornices are solid from 1.8 m up as free-climb handholds, and **drainpipes can be climbed** from street to roof. Code: `RE4Buildings`, `RE4Facades`; all scenery is merged into shared meshes by `RE4Kit`.
- **Interiors:** the ground floor of each enterable building is a shop/bar (counter, back bar of bottles, stools, café tables, fridge); each upper storey is a flat (sofa, TV, rug, dining chairs, bed, wardrobe, bookcase), an office (desks with monitors under the windows, filing cabinets, whiteboard, water cooler, fluorescent panels) or a storeroom (racking, a pallet of boxes, drums). Wallpaper/paint with skirting boards, floorboards/lino/concrete floors, ceilings, pendant lights, daylit windows, and handrails on the ramps. Large furniture is solid cover; small pieces are decor. Code: `RE4Interiors`, `RE4InteriorModels`.
- Grapple: aim at a ledge, or the wall or cornice up to 2.5 m below it (yellow marker), and tap **E** to zip up and mantle over it. Aim at a beam, underside or wall you'd pass alongside (green marker) and hold **E** to swing; release to fly off, **Space** to jump off. No marker means there's nothing to stand on and no room to swing.
- Paraglider: in the air (2.5 m+ up), press **Shift** to open it, or **Space** again when it's a long way down. Look to steer: turning costs no speed. Look down to dive and pick up speed, look up to turn that speed back into height. **W** flies a little faster, **S** brakes and sinks slowest, **A/D** drift. It keeps the speed you bring to it, off the grapple say. Updraft vents (a faint shaft of mist, with wisps and litter blowing up it) lift you: hold **S** to stay in one, **W** to fly out. One is at the clock tower's foot, one in the plaza by the market hall's west arches. **Space** / crouch stows it. Into a wall it stays open and you sink beside it; push forward into a ledge to grab it.
- Enemies slide around walls instead of walking through them.

## Outer districts
Eight districts fill the ground between the outer ring and the wall, nearly three times the old playable area: curved and slanting streets, 66 buildings (many of them not square) and some forty gangways, planks and ziplines from roof to roof. Zombies are about, and the trader visits.

| Plaques | District | Where | What's there |
|---|---|---|---|
| K | Kings Circus | NW | A roundabout with a 13 m column in the middle you can climb by its bronze bands |
| H | Harrow Crescent | N | A curved terrace round a railed green, a passage through the middle |
| N | Needle Corner | NE | A slanting avenue with a derelict tram, ending at a gate in the wall |
| W | Lantern Wharf | E | A drained canal you can walk along, with ladders, a slipway each end, three bridges, lock gates, barges and cranes |
| G | Gasworks | SE | A gasholder and a 22 m chimney, both with ladders to the top |
| V | Viaduct Row | S | A railway on brick arches with a stranded train. Steps up in two places. One span has come down: jump it or walk the rails |
| P | Beacon Park | SW | A hill with a bandstand on top |
| L | Old Lanes | W | Narrow bending lanes, a market square, and a church whose bell tower climbs by its ledges |

- Code: `RE4Districts` (streets and buildings; `House` takes any four corners), `RE4DistrictSights` (canal, gasworks, railway, park, square, roof links).
- To keep the frame rate up, fine details (bars, railings, bolts) aren't drawn beyond 80 m and small odds and ends beyond 150 m: `RE4Kit.FineSeen`, `SmallSeen`. Lower them if the city runs slowly.

## Parkour (Dying Light 2 style)
Use the city's roofs, alleys, fire escapes and containers.
- **Jump** (Space) with coyote time and input buffering; sprint-jumps carry momentum, air control is low.
- **Lunge:** press **Space** while moving forward with an edge less than ~1.4 m ahead (a drop of 1 m or more) and the jump becomes a lunge: about 5.5 m at a sprint (a sprint-jump goes 4 m), 3.5 m from a walk or standing (instead of 2 m). Let go of forward in the air to come down shorter. No lunge while aiming or crouching, or when a plain jump would reach a swing bar or cable.
- **Climb / mantle:** jump at a ledge up to ~2.3 m above your feet. Holding Space in the air grabs ledges as they come into reach. **Ledge assist:** in the air, ledges and holds a little further/higher (+0.4 m / +0.35 m) still count, and falling while pushing forward at a ledge you came up short of pulls you up anyway. A running climb is quicker, reaches further the faster you go, and comes over the top still moving. Every scripted move starts at your current speed and hands its end speed back to your run.
- **Vault:** sprint + Space at a low, thin wall to hop over without losing speed. **Holding Space** while sprinting vaults low obstacles by itself as you reach them. With something taller standing behind the ledge (a wall, a post) you climb onto it instead, if there's room. **Space again during (or right after) the vault** for a **vault launch**: a high leap about 5.5 m forward (and it can chain into a wall run). Climbs and mantles don't launch, so tapping Space to get up a wall doesn't throw you off the roof.
- **Vertical wall run:** jump at a tall wall you're roughly facing (within 35°, `wallClimbFacing`) holding Space + forward to run up it (once per jump), then mantle the top or grab the highest handhold in reach. Hold **Shift** too so it runs past low holds instead of grabbing them. Another Space mid-run does nothing unless you look away (see **Aimed leap**) or hold **S** (kicks you straight back off the wall). **Shift + Space while hanging** pulls you up into a shorter run to the next hold or ledge above.
- **Free climb (Assassin's Creed style):** jump at a wall holding Space + forward (or fall pushing into it) to grab any handhold: window sills, lintels, AC units, flower boxes, balconies, drainpipe brackets, floor bands, cornices, crate lips, wall tops (anything sticking out ~5 cm). While hanging: **W** climb up to the next hold (or mantle onto the top; with nothing straight above, it goes to the nearest one up to 1.2 m to the side, or the side you hold with A/D), **S** climb down (sideways too, like W), **A/D** shimmy (wraps round inside and outside corners, turning the view with the wall), **Space** leap to the hold you're looking at, else further up (or sideways with A/D), **Space while looking away** jump to what you're looking at, **crouch** let go (with W still held you keep falling: hold Space, or press W again, to catch something). Shimmy eases in and out. **Hold crouch and walk off an edge** to drop, turn round and hang from it. Facade ledges are solid from 1.8 m up (street level is unchanged).
- **Your body** (`RE4ClimbBody`): detailed hands in fingerless gloves, jacket sleeves, jeans and boots, posed by `RE4ArmRig`. They're Blender models; without the files `RE4BodyMesh` builds simpler ones at startup.
  - *Weapons:* fingers are fitted to each grip when it's built (`RE4Grip`). The trigger finger pulls, and the left hand swaps magazines, loads shells and works the pump. Wrists stay nearly straight: the forearm lines up behind the hand (`RE4ArmRig.Place`, `holding`).
  - *Climbing:* fingers hook over the hold and move along it one hand at a time, the lead hand reaches first on a hop, feet step along the wall or dangle, palms push down when you mantle, and one hand plants on a vault.
  - *Everything else:* hands hold the zipline trolley, swing bar, paraglider handles and grapple launcher, skim or slap the wall on wall runs, and boots lead slides and drop kicks. The gun is put away whenever its hand is needed.
- **Aimed leap:** hanging, running up or along a wall, or sliding down one, look away from it and press **Space** to jump to what you're looking at: a ledge or hold (you catch it by yourself), a wall, a roof, the ground. A pale blue diamond marks where you'll end up. No diamond means it's out of reach, and you jump as far as you can that way.
  - Reaches about 6 m across, or 1.4 m up (`leapSpeed`, `leapUp`).
  - Look round while running up a wall and you cling to it for 0.7 s at the top of the run (`wallClingTime`), so there's time to pick a jump. Turning round on a wall slide holds on as long. A quick turn (double-tap **Q**) works on walls too.
  - Hold **Space + forward** and you run straight up the wall you land on, so you can go up between two walls. The wall you left doesn't give you a second run.
  - While you look away from a ledge, **W** doesn't climb and **A/D** go by your view.
- **Wall run:** hold **Shift** + forward and jump at a wall at an angle (holding Space while facing it within 35° runs you up it instead). **Space** to wall-jump off (looking away from the wall: an aimed leap). **Chaining:** catch another wall within 1.2 s of a wall jump (no cooldown, not the one you left) — each link is a bit faster (up to 11 m/s) and gets some lift, so you can zig-zag up a 3–4 m alley ("WALL RUN x3").
- **Wall slide:** falling, push against a smooth wall (any direction, even backwards) to brake and slide slowly down it (2 m/s). Ledges and handholds still win if you're facing them. You can shoot on the way down; **hold crouch** or stop pushing to drop.
- **Vault over zombies:** run at a standing zombie and press **Space** to spring off its shoulders over its head; it's knocked down behind you and you land just past it. (Space again mid-vault for a vault launch.)
- **Slide tackle:** slide into zombies to sweep their legs: they topple over as ragdolls and get back up.
- **Ziplines:** cables from the clock tower to the market hall, from B3 to the hall, from the warehouse to shop E4, and four on the outer ring. The posts stand to one side, so run straight at the cable. Jump at the cable to grab it; you ride it the way you're looking (faster downhill). **Space** jumps off with your speed, **C** drops.
- **Poles and bars** (`RE4Pipe`, `RE4ParkourPipes`): scaffold poles, level bars, braces, handrails, trestle legs, billboard and gantry legs, lamp posts, floodlight masts, the crane mast and the water tank ladder can all be climbed. Jump at one holding **Space** to grab it (a prompt shows when one's in front of you).
  - *Poles:* **W/S** climb, with **Shift** faster up and sliding down, **A/D** go round. If a deck is in the way you swing round to a clear side. At the top, or with **Space** beside a deck, you climb onto it; at the top of a swing bar's pole you go out onto the bar, and on a lamp post up onto the lamp.
  - *Level bars:* you hang from them. **A/D** shimmy (round corners too), **W** pulls up onto what's behind, else to the next bar up, else onto a pole; **S** goes down.
  - **Space** leaps the way you look (with A/D, to a pole on that side); **Crouch** lets go.
  - Jumping off a wall at the blue marker, a quick press takes you to it past any poles; keep **Space** held to grab one on the way.
  - They have no colliders, so they don't block walking, bullets or zombies. To make another tube climbable, add `RE4Pipe.Add(a, b, radius)` where it's built (`Strip.Bar` draws and registers in one go).
- **Swing bars:** scaffold bars over the tenement gaps from shop E3 up to the market hall roof, over seven of the outer ring's side streets and on the north street's gantry. Jump at a bar to grab it, **W** pumps the swing, **Space** lets go and flings you forward and up, **C** drops.
- **Feel:** the view widens at high speed and kicks on launches; hits, hard landings and drop kicks shake the camera.
- **Drop kick:** **F while sprinting**. You leap feet-first; zombies you hit fly off as ragdolls and get back up where they land (unless it killed them). A flying body **bowls over the zombies it hits**: they ragdoll and fly on into the next ones, until the speed is gone (no damage, just knocked flying). Corpses and loose props get booted too. You land on your back and spring up.
- **Slide:** C/Ctrl while sprinting, or **hold it in the air** (or through a vault, climb or roll) to **land sliding**.
  - *Boosts:* landing in a slide and jumping out of one (Space) each add a little speed, so slide → jump → slide keeps building up to 10.5 m/s (you run at 5.5). Sliding again and again without a jump between gives less.
  - *Slopes:* downhill you speed up (to 15 m/s); ramps throw you into the air off their lip, higher if you jump there. Holding crouch, a drop onto a slope turns into speed instead of a hard landing.
  - *Steering:* look where you want to go, A/D carve, S brakes. Tap crouch and you're back up at running speed; hold it to slide to a stop. You stay down until there's room to stand.
  - `RE4SlideFx` adds the scrape (concrete, metal, wood, gravel) and dust.
- **Momentum:** in the air, speed above run speed is kept (bleeding off slowly) while you push that way. Landing, vaults, climbs, slides and safety rolls hand their extra speed to your run, easing back to normal while you keep pushing forward. Let go of **Shift** to shed it quickly.
- **Grab blending:** grabbing a zipline, bar or handhold eases you into the hang instead of snapping.
- **Landing:** falls over ~9 m/s are a hard landing (slowdown); over ~14 m/s also hurt. Press **C just before landing** for a **safety roll** that cancels both and sends you off with a burst of run speed (eases off while you keep pushing forward) — try it off a 12 m tenement roof. **Mattresses, rubbish heaps and awnings** break any fall.
- **Grappling hook (E):** a marker appears when the crosshair is on something within 28 m that you can use. **Yellow:** tap E to zip up onto that roof or ledge. **Green:** hold E to swing, from the ground too: the rope lifts you off and reels in until your feet clear the ground. Steer with WASD, let go of E to fly off with your momentum, or press Space to jump off with a boost. Press E again straight away to chain swings (0.2 s apart). The rope only lets go by itself if a building gets between you and the anchor; pausing mid-swing is fine, just hold E again within 0.75 s. Rooftops, the water tower, the lantern and the crane all work; the boundary walls don't. Hook a street lamp anywhere on its pole to zip up and stand on its cap, or hook its arm / lamp head to swing out over the road.
- Rooftops aren't automatically safe: zombies climb the interior stairs (and use the footbridges, stair towers and the Canal Road overpass) to reach any roof those connect to. Roofs with no stairs — tenements, the market hall, the clock tower — are still out of reach, and they wait below.

## Knife & parry
- **Reading a swing:** a growl and an **orange** glow as the arm goes up, a shaking hold, then a **white flash** as the arm comes at you. White = press now.
- Hold **RMB** (knife equipped) or **V** (any weapon) when the swing lands = **parry** (pushes you back, costs knife durability).
- Press it during the white flash (the last **0.2 s**) = **perfect parry**: slow-mo, little durability lost, and the enemy is left wide open. The knife's edge gleams while a perfect parry would count.
- **Attack markers** (`RE4AttackCues`): an orange circle over each attacker with a ring closing on it, white when it's time; a red diamond for a grab. Attackers off screen get one at the edge with an arrow; grey means the knife is broken. Turn them off in the pause menu (Controls → GAME).
- Body shots won't interrupt a windup.
- **Head stab:** stunned enemies (after a perfect parry, a headshot, leg shots, a flash...) glow yellow and show **[F] STAB**. You step in and drive the knife into their head: an **instant kill**, whatever health they had left. Works with any weapon out and costs no durability, but not while the knife is broken.
- The knife bar turns amber, then blinks red before it breaks at 0 durability. In this demo it repairs itself after 10 s.

## Crouch dodge
- ~35% of villager attacks are **grabs**: arms reach out low with a **red** glow. Grabs can't be parried.
- When the red marker lights up with **DODGE**, tap C (or Ctrl) to duck under it, or just be crouching when it lands. The villager whiffs and is off balance for a moment.
- Orange = parry it. Red = dodge it. Normal swings still hit you if you're crouched.
- Getting grabbed costs 30 HP.

- Getting hit costs 20 HP; at 0 you respawn.

All tuning values are public fields on `RE4Player`, `RE4Gun`, `RE4Knife` and `RE4Target`.

## Zombies
The villagers wear zombie bodies generated entirely in code: `ZombieBuilder` sculpts four of them (average, bloated with its gut burst open, gaunt in an open shirt, and one with half its scalp gone), each with its own face, wounds, hair, torn clothes and boots; `ZombieSkins` paints the skin, faces, cloth and flesh. Shirts, trousers and hair colours mix, so a horde doesn't look cloned. Everything is built once at startup, on several cores, and shared. Each body also has a simpler mesh for further away.

`ZombieBody` animates it from the `RE4Target` AI (same combat rules as above):
- **Planted feet** (`ZombieLegs`): each foot is put down on the ground under it, slopes and kerbs included, and stays there until its next step; stride and pace follow the actual speed.
- **Four ways to walk**: a dragger with a dead leg, a stiff-armed reacher, a lurcher always about to fall, and a jerky twitcher, each with small differences per zombie. Unaware ones slump; arms come up as they notice you and get close. Sprinters run flat out, clawing ahead.
- Loose, spring-driven joints: limbs lag, overshoot and settle; it leans into turns with the head trailing. Head and eyes follow you once it has noticed you, and scan around while it searches.
- Hits push the body the way the shot was going and twist it to the side that was hit; leg shots buckle the hips.
- Swing windup: rears back with both arms overhead, or draws one claw back to rake from the left or right (the same timing, damage and parry for all three); eyes and body glow **orange**. The arm strains, coils, then travels during the perfect-parry window (glowing **white**, claws trailing a streak) and lands with the damage. Grab windup: hunches and reaches out low, glowing **red**, then lunges, and stumbles on past if it misses.
- Leg shots: drops to one knee, hunched forward, glowing **yellow** (open for a head stab).
- Parried: the attacking arm is flung back the way it came, harder on a perfect parry.
- Stagger: thrown the way it was hit, then reels, wide open; glows **yellow** when open for a head stab.
- Knockdown (drop kick / point-blank shotgun / blast): a live **ragdoll**. It flies, flails and lands by physics, knocks others off balance if it hits them (off a drop kick it takes them along: `BowlOver` in `ZombieBody`), then gets up from where it lies: sits up if it's on its back, pushes itself up if it's on its front. Still shootable while down.
- **Dismemberment** (`ZombieGore`): damage is tracked per limb segment. One hit from any gun shoots it off (toughness is set in `ZombieGore.Init`). The piece flies off as a physics gib, leaving a stump that pumps blood. Losing a leg drops the zombie into a slow **belly crawl** (it rears up and claws at you). Losing an arm stops its grabs, and with both arms gone it can't attack. A flier's wings grow from its arms, so shooting off an arm brings it down: it tumbles out of the sky and fights on foot. Corpses can be dismembered too. Respawning zombies grow their limbs back.
- Death: **ragdoll** (`ZombieRagdoll`). Physics bodies and joints are built at spawn and stay kinematic until needed. The dying body keeps its momentum, is pushed at the exact spot the shot landed, and its strength drains away so the knees buckle and it crumples; headshots drop it on the spot, kicks and blasts launch it. Some twitch. Shooting or slashing a corpse shoves the limb you hit; you walk through corpses.
- Blood (`ZombieBlood`): drops that stretch as they fly and splat on floors and walls, bullet holes where you hit, torn stumps with bone, and a pool spreading under corpses. Synthesised groans (no audio assets).

Spawn more with `RE4Target.CreateZombie(position, yaw, variant)`; `variant` picks the body, clothes, walk, speed and size.

## Windows, doors and barricades
- **Windows:** the enterable buildings and the market hall have 77 open windows (no glass, shutters thrown back), 40 of them at street level. Walls all round the city have more windows too.
- **Vault in or out:** face an open window and press **Space**, running or standing still. From an upstairs window you come out into thin air. Hanging from an open window's sill, Space or W climbs in.
- **Barricades** (`RE4Barricade`): carry up to 10. Face a door, arch or open window and press **B** to board it up from either side. You can't walk or vault through it, and zombies can't hit you through it. Press B again to take it down; you get it back if it's at least half intact.
- **Zombies use them all:** they take the shortest open way to you, through a door or by climbing in at a window (about 2 s for a walker, 1 s for a sprinter). Board one up and they go round to the next.
- **Nothing left open?** They go for the nearest barricade, up to 4 at a time. It takes 24 blows, losing boards as it goes: about 45 s for one walker, 15 s for four. Explosions damage it too.
- Code: `RE4Opening` (every way in), `RE4BarricadeKit` (what you carry). Tuning: `RE4Barricade.Strength`, `RE4AmmoBox.BarricadeDropChance`, `ZombieNav.Barred` (how far they'll walk round rather than break in).

## Zombie AI
- **Senses**: they see in a 130° cone with line of sight (walls and cover block it), out to their sight range; **crouching** roughly halves how far away they can spot you. Bumping into one always gets noticed.
- **Hearing**: every gunshot pulls in zombies within 45 m (70 m for the sniper) to investigate; sprinting near them is heard too. Hurting one always gives you away.
- **Memory**: lose them and they keep hunting for ~7 s, then walk to where they last saw you, search around, and eventually give up and loiter there. Unaware zombies shuffle around their spot.
- **Horde calls**: when one spots you it groans, and unaware zombies within 14 m come to look.
- **Pathfinding**: they route around buildings, through doorways and windows and up stairs (`ZombieNav`: a multi-level 0.5 m grid of the city scanned at startup — every floor, stair ramp and roof with standing room, joined where you could step between them — plus a shared flow field toward you). They only cut a corner if they can walk the whole way straight, so they go round to the foot of the stairs, and on the stairs they queue instead of circling. On a roof with stairs up to it, they come up after you; on one without, they crowd the street below and stare up.
- **Tactics**: only 2 attack at once; the rest hover at arm's length and circle, so they **surround** you instead of queueing. In the open they **flank**, curving in from your sides.
- **Aim dodge**: aim at a walker's head from 5–30 m and it may juke sideways (sprinters don't bother).
- The endless spawner's horde always knows where you are. Tuning: `RE4Target` (Senses / Tactics), `RE4Target.MaxAttackers`.

Spawning is cheap too: places come from the `ZombieNav` grid instead of physics probes, bodies are built ahead of time (one at a time, on quiet frames), and a horde comes up two a frame. Zombies think and move every frame only when close or in view within 15 m; the rest do it 30 or 15 times a second, and each remembers the ground and the way ahead for a few centimetres (`RE4Target`, "how often").

Horde performance: each zombie is one skinned mesh (one renderer); its bone hitboxes ride the ragdoll's kinematic bodies, so moving them is cheap. Pooled zombies come back with the ragdoll switched off. Zombies push apart via a per-frame spatial hash. Animation runs every frame only when close and on screen (every 2nd/4th/8th frame further out or off screen), settled corpses stop animating, and beyond ~15 m they switch to the simpler mesh; bullet holes and shadows drop with distance too. Telegraph lights (4 at a time), idle groans (~6/s horde-wide, only within earshot) and blood drops (ring of 400) are budgeted. You get 0.4 s of invulnerability after an enemy hit.

## Audio
All sounds are synthesised at startup in `Sfx.cs` (no audio assets): layered crack / body / thump, mechanical clicks and metal rings, a small reverb and distant echoes, then soft-clipped and normalised. Each sound has 2–4 variants so repeats don't sound identical. Loudness is set in one table, `Sfx.Level` (shots loudest, then melee and zombie voices, then gun handling, then UI clicks). Bullet impacts play in 3D at the hit point; zombie groans and shrieks use formant-shaped voices with inverse-distance falloff.
- **Footsteps** (`RE4Footsteps`, auto-added to the player) land on the head-bob's low point and change with the surface underfoot: concrete, metal (containers, steel), wood (boards, pallets) or gravel/dirt. Tag your own materials with `Sfx.SetSurface`. Crouching is quiet, sprinting loud; jumps, landings (by fall speed) and ledge grabs have their own sounds.
- **Ambience** (`RE4Ambience`, on the demo player): gusting wind that gets stronger on rooftops, crickets at night, wind rushing past at speed, and every 9–22 s a far-off event from a random direction (night: gunfire, a slamming door, a siren, collapsing debris, an owl; day: birds, crows). Under a roof the outside is muffled. Follows the Daytime toggle.
- **Zombie footsteps** (3D, within 18 m): shamblers plant one foot and drag the other, sprinters pound the ground, legless crawlers slap it hand over hand. Same surface-aware steps as the player; a shared budget (~24/s) keeps a big horde cheap.
- **Fights**: a rising growl warns of a swing, a deeper one of a grab; the whoosh plays as the arm comes, before the hit; landed blows thud and grabs bite, with your own pain grunt (fall damage too). Bodies thump to the ground on death/knockdown, and shot-off limbs crack and splat.
- **Weapon switching**: a holster rustle for the weapon going away, then a draw sound for the new one: handguns clear the holster and click off safe (the TMP also taps its mag), shotgun/sniper swing off the sling with a rattle, the bolt thrower creaks and latches, the knife scrapes out of its sheath.
- **Grenades**: the spoon pings off as one leaves your hand; frags clunk when they bounce, flash canisters tink. A flashbang cracks, then fizzes as the charge burns out. Caught close to any blast, your ears ring and everything else goes muffled for a few seconds before your hearing comes back.
- **Lamp posts (perches)**: hooking one rings the hollow pole; landing on its cap booms and the pole sways and groans. Every street lamp hums and buzzes (you hear it walking underneath, plainly from on top). Lamp caps, bins and hydrants count as metal for footsteps, and landings now carry the surface sound too.
- **Grappling hook**: launcher thunk and line paying out, a steel bite heard from the anchor, the rope snapping taut, a winch ratchet while reeling/zipping, and a release click.

## Building names
Every building has a plaque at eye height on its street side (the outer ring's are numbered **R1–R21 clockwise from the north-west corner**; the outer districts use their own letters, see [Outer districts](#outer-districts)). Refer to buildings by ID or name. Code: `RE4Plaques`.

| ID | Name | Where |
|---|---|---|
| A | Clock Tower | Inner block, north-west |
| B1 | Ashby Tenement | Inner block, north (west) |
| B2 | Corbett Tenement | Inner block, north (middle) |
| B3 | Dunmore Tenement | Inner block, north (east) |
| C | Market Hall | Inner block, centre |
| — | Stormglass Spire | Up through the market hall |
| D | Kessler Warehouse | Inner block, east |
| E1 | Rosa Bakery | Inner block, south (west) |
| E2 | Pike Hardware | Inner block, south |
| E3 | Lark Books | Inner block, south |
| E4 | Vale Pharmacy | Inner block, south (east) |
| F | Construction Site | Inner block, south-east |
| R1 | Granger House | Outer ring, NW corner |
| R2 | Fenwick Flats | Outer ring, north row |
| R3 | Holloway Court | Outer ring, north row (enterable) |
| R4 | Ivory Lofts | Outer ring, north row (enterable) |
| R5 | Juniper House | Outer ring, north row |
| R6 | Kingsley Tower | Outer ring, NE corner |
| R7 | Larch Building | Outer ring, east row |
| R8 | Marlow Court | Outer ring, east row (enterable) |
| R9 | Nettle House | Outer ring, east row (enterable) |
| R10 | Orchard Works | Outer ring, east row |
| R11 | Pemberton Hall | Outer ring, SE corner |
| R12 | Quill House | Outer ring, south row (Canal Road) |
| R13 | Raven Court | Outer ring, south row (Canal Road) |
| R14 | Sable Lofts | Outer ring, south row (Canal Road) (enterable) |
| R15 | Thorne House | Outer ring, south row (Canal Road) (enterable) |
| R16 | Umber Works | Outer ring, south row (Canal Road) |
| R17 | Vesper House | Outer ring, SW corner |
| R18 | Willow Court | Outer ring, west row (Mill Lane) |
| R19 | Yardley Flats | Outer ring, west row (Mill Lane) |
| R20 | Zephyr House | Outer ring, west row (Mill Lane) |
| R21 | Abbott Works | Outer ring, west row (Mill Lane) (enterable) |
