# RE4R-style FPS controller (Unity)

First-person controller + handgun with RE4 Remake–style movement and aiming, on a flat test plane.

## Run
1. Open this folder in Unity Hub (made for Unity 6; 2022.3+ should work).
2. Open any empty scene and press **Play**. `RE4DemoBootstrap` builds the level, player, gun and targets in code.

To use in your own scene: add a GameObject with `CharacterController` + `RE4Player`, then add `RE4Pistol` and `RE4Knife` to its camera.

## Controls
| Input | Action |
|---|---|
| WASD | Move |
| Shift | Sprint |
| S + Shift | 180° quick turn |
| RMB (hold) | Aim (slow walk, zoom, laser) |
| LMB | Fire (only while aiming) |
| R | Reload |
| LMB (not aiming) | Knife slash (tap up to 3× for a combo) |
| Space (hold) | Knife guard / parry |
| F | Melee kick (when prompted) |
| C / Ctrl | Crouch (hold) / dodge (tap) |
| Esc / Click | Release / capture mouse |

## RE4R feel
- Can only shoot while aiming; gun sits at low-ready otherwise.
- Aiming slows you to a crawl and lowers look sensitivity.
- Reticle starts wide and **focuses** while you hold still; moving, turning and firing widen it. Shots land randomly inside the circle. It turns red when fully focused.
- Laser sight with a wobbling dot, camera recoil, 10-round mag.
- Headshots stagger targets; body shots flinch.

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

All tuning values are public fields on `RE4Player`, `RE4Pistol`, `RE4Knife` and `RE4Target`.
