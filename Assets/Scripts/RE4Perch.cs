using UnityEngine;

/// <summary>
/// A thin pole with a flat top you can stand on (street lamps). Grappling any part of it zips you up and
/// mantles you onto <see cref="Top"/>. Wall runs and free-climb holds ignore it.
/// </summary>
public class RE4Perch : MonoBehaviour
{
    /// <summary>World-space point on top of the cap where your feet go.</summary>
    public Vector3 Top;
}

/// <summary>
/// A thin bar you can only swing from with the grappling hook (lamp arms): never treated as a ledge to zip up to,
/// and ignored by wall runs and free-climb holds.
/// </summary>
public class RE4SwingBar : MonoBehaviour { }
