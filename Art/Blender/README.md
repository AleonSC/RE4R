# Blender models

Weapons and player for the game, built by Python scripts that run Blender. Open `Weapons.blend` or `Player.blend` to look at them.

The finished files are in `Assets/Resources/Models`, and the game loads them from there (`RE4Models`). A model that's missing or can't be read is replaced by the shapes the game builds in C#.

| In the game | Uses |
|---|---|
| `RE4GunParts` | the guns' moving parts: slide, bolt, pump, cylinder, bowstring... |
| `RE4Knife`, `RE4Grenade`, `RE4Bolt`, `RE4Rocket` | what they're named after |
| `RE4ArmRig` | your arms and legs in first person |
| `RE4SuitWearer` | the full body, inside the Stormglass suit |
| `RE4ItemIcons` | the pictures in the case |

`Assets/Editor/RE4ModelImport.cs` sets the import settings.

| File | What it is |
|---|---|
| `Pistol`, `Magnum`, `TMP`, `Shotgun`, `Sniper`, `Rifle`, `BoltThrower`, `RocketLauncher`, `Knife` | Weapons. Moving parts (slide, trigger, magazine, pump...) are separate objects that pivot where they should. |
| `Grenade`, `FlashGrenade`, `FireGrenade` | Grenades, with loose pin and lever. |
| `Rocket`, `Bolt`, `BoltMine`, `ShotgunShell`, `SpeedLoader` | Ammunition. |
| `Player` | Full body, 52 bones with the usual humanoid names. |
| `PlayerArmRight/Left`, `PlayerLegRight/Left` | First-person limbs, on the rest pose `RE4BodyMesh.cs` uses. |

- Metres; z forward, y up. The origin of each weapon is the one `RE4Gun.cs` / `RE4Knife.cs` use.
- Empties mark `Muzzle`, `RightHand`, `LeftHand`, `Eject`, `Eye` and so on.
- Limb bones: `Upper`, `Fore`, `Twist`, `Hand`, then `Thumb1`-`Pinky3`; legs are `Thigh`, `Shin`, `Foot`. The joints are where the game has them, but the bones' own axes are Blender's, so use the game's bind poses (`ArmRest`, `LegRest`) and match bones by name.
- Textures: `_Color` (sRGB), `_Normal`, `_Mask` (red metal, green occlusion, alpha smoothness; import as linear), and `_Glow` where something shines. The left arm and leg share the right ones' textures.

## Rebuilding

Needs Python 3.13 with `pip install bpy==5.3.1 numpy pillow`. Run from this folder:

```
python build_weapons.py Pistol --parts PARTS     # one weapon; no name builds them all
python build_weapons.py --pack PARTS             # Weapons.blend

python clothes.py CLOTH jeans                    # hangs the clothes, a few minutes each
python clothes.py CLOTH jacket
python player.py CLOTH LIMBS jacket legs head arm leg
python player.py CLOTH LIMBS rig limbs           # Player.blend and the FBX files
```

`PARTS`, `CLOTH` and `LIMBS` are any folders for work in progress.

## Credits

The body under the clothes (`body.npz`) is blended from the MakeHuman base mesh and targets, released under CC0 (`body.py FOLDER` remakes it from MakeHuman's own data). Everything else is made by the scripts here.
