# RE4R-style FPS controller (Unity)

First-person controller + handgun with RE4 Remake–style movement and aiming, on a flat test plane.

## Run
1. Open this folder in Unity Hub (made for Unity 6; 2022.3+ should work).
2. Open any empty scene and press **Play**. `RE4DemoBootstrap` builds the level, player, gun and targets in code.

To use in your own scene: add a GameObject with `CharacterController` + `RE4Player`, then add `RE4Pistol` to its camera.

## Controls
| Input | Action |
|---|---|
| WASD | Move |
| Shift | Sprint |
| S + Shift | 180° quick turn |
| RMB (hold) | Aim (slow walk, zoom, laser) |
| LMB | Fire (only while aiming) |
| R | Reload |
| Esc / Click | Release / capture mouse |

## RE4R feel
- Can only shoot while aiming; gun sits at low-ready otherwise.
- Aiming slows you to a crawl and lowers look sensitivity.
- Reticle starts wide and **focuses** while you hold still; moving, turning and firing widen it. Shots land randomly inside the circle. It turns red when fully focused.
- Laser sight with a wobbling dot, camera recoil, 10-round mag.
- Headshots stagger targets; body shots flinch.

All tuning values are public fields on `RE4Player` and `RE4Pistol`.
