using UnityEngine;

/// <summary>Spins its transform about local Y (fans and the like).</summary>
public class RE4Spin : MonoBehaviour
{
    public float degreesPerSecond = 360f;

    void Update() => transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.Self);
}
