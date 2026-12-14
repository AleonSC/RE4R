# RE4R-style FPS controller (Unity)

First-person controller + handgun with RE4 Remake–style movement and aiming, on a flat test plane.

## Run
1. Open this folder in Unity Hub (made for Unity 6; 2022.3+ should work).
2. Open any empty scene and press **Play**. `RE4DemoBootstrap` builds the level, player, gun and targets in code.

To use in your own scene: add a GameObject with `CharacterController` + `RE4Player`, then add `RE4Gun` (one per weapon, pick a Kind), `RE4WeaponSwitcher` and `RE4Knife` to its camera.

## Controls
| Input | Action |
|---|---|
| WASD | Move |
| Shift | Sprint |
| S + Shift | 180° quick turn |
| RMB (hold) | Aim (slow walk, zoom, laser) |
| LMB | Fire (only while aiming) |
| R | Reload |
| 1 / 2 / 3 / mouse wheel | Switch pistol / shotgun / sniper (wheel zooms while scoped) |
| LMB (not aiming) | Knife slash (tap up to 3× for a combo) |
| Space (hold) | Knife guard / parry |
| F | Melee kick (when prompted) |
| C / Ctrl | Crouch (hold) / dodge (tap) |
| Q | Dash (RE3R-style) |
| Esc / Click | Release / capture mouse |

## RE4R feel
- Can only shoot while aiming; gun sits at low-ready otherwise.
- Aiming slows you to a crawl and lowers look sensitivity.
- Reticle starts wide and **focuses** while you hold still; moving, turning and firing widen it. Shots land randomly inside the circle. It turns red when fully focused.
- Laser sight with a wobbling dot, camera recoil, 10-round mag.
- Headshots stagger targets; body shots flinch.
- **Leg shots**: two hits to the legs (one from the sniper) drop an enemy to one knee for 2.2 s, open for a kick. Leg shots don't break a windup's super armor.

## Shotgun (W-870 style)
- Pump action (~1 shot/s), 5 shells, reloads one shell at a time — aim to interrupt the reload.
- 9 pellets land inside the wide reticle; damage falls off hard past ~4 m.
- Point-blank (5+ pellets within 4.5 m) **knocks enemies down**. 2+ pellets **staggers them open** for a kick, even mid-windup.
- No laser; reticle is centered.

## Sniper rifle (SR M1903 style)
- Aim = look through the scope. Two zoom levels (mouse wheel). You can't move while scoped.
- Bolt action (~1.4 s between shots), 5 rounds, 2.6 s reload.
- Slow scope sway; the spread ring shrinks to nothing when you hold steady.
- Headshot kills a villager outright, body shot staggers. The bullet **pierces up to 3 enemies** in a line (try the green dummies).
- Extra dummies at 45 m and 70 m for scope practice.

## Dash (RE3R-style)
- **Q** bursts ~2.6 m in your movement direction (backwards with no input). Can't aim mid-dash; 0.6 s cooldown.
- **Perfect dodge:** if an attack (any kind, even a grab) lands within 0.2 s of starting the dash, it misses, time slows, and your reticle snaps to full focus for 1.5 s — line up the counter-headshot.
- A mistimed dash only helps if it carries you out of reach.

## Knife & parry
- Villagers walk up, raise their arms (glowing orange), then swing. Body shots won't interrupt the windup.
- Hold **Space** when the swing lands = **parry** (pushes you back, costs knife durability).
- Press Space within **0.2 s** of the hit (when the glow flares) = **perfect parry**: slow-mo, little durability lost, and the enemy is left wide open.
- Open enemies (after a perfect parry or a headshot) glow yellow and show **[F] KICK**. The kick knocks down everyone in front of you.
- If the knife hits 0 durability it breaks; in this demo it repairs itself after 10 s.
## Crouch dodge
- ~35% of villager attacks are **grabs**: arms reach out low with a **red** glow. Grabs can't be parried.
- When **[C] DODGE** appears, tap C (or Ctrl) to duck under it, or just be crouching when it lands. The villager whiffs and is off balance for a moment.
- Orange = parry it. Red = dodge it. Normal swings still hit you if you're crouched.
- Getting grabbed costs 30 HP.

- Getting hit costs 20 HP; at 0 you respawn.

All tuning values are public fields on `RE4Player`, `RE4Gun`, `RE4Knife` and `RE4Target`.

## Zombies
The villagers wear a detailed zombie body that `ZombieBuilder` generates entirely in code: lathed limbs, a sculpted head with sunken clouded eyes, rotted nose, teeth, hinged jaw and patchy hair, exposed ribs and forearm bone, a torn plaid shirt with real holes in the mesh, jeans and boots, plus painted skin/cloth textures with normal maps. Meshes and materials are built once and shared.

`ZombieBody` animates it from the `RE4Target` AI (same combat rules as above):
- Loose, spring-driven joints: limbs lag, overshoot and settle; hits ripple through the body; it leans into turns with the head trailing.
- Shambling walk with a dragged leg and floppy arms, organic (noise-based) idle sway and twitches, chewing jaw.
- Swing windup: arms rear back overhead, eyes and body glow **orange**. Grab windup: hunches and reaches out low, glowing **red**.
- Leg shots: drops to one knee, hunched forward, glowing **yellow** (kickable).
- Stagger: head snaps back, arms flail; glows **yellow** when open for a kick. Knockdown / death: falls back and goes limp.
- Blood spray that splats on the ground, synthesised groans (no audio assets).

Spawn more with `RE4Target.CreateZombie(position, yaw, variant)`; `variant` changes shirt colour, speed and size.
