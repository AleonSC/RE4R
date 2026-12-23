using UnityEngine;

/// <summary>
/// Something to land on: rubbish bags, mattresses, stacked cardboard, a stretched awning. Falling onto it from any
/// height does no harm (see RE4Parkour).
/// </summary>
public class RE4Soft : MonoBehaviour { }

/// <summary>
/// Smooth sheet metal: sprint down it and you slide whether you meant to or not (see RE4Parkour). Zombies can't get
/// a foothold on it, so <see cref="ZombieNav"/> doesn't lead them up.
/// </summary>
public class RE4Slick : MonoBehaviour { }
