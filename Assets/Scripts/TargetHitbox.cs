using UnityEngine;

/// <summary>Anything the pistol can damage through a TargetHitbox.</summary>
public interface IShootable
{
    void TakeHit(int damage, TargetHitbox box, Vector3 dir, Vector3 point);
}

/// <summary>Marks a collider as part of a target.</summary>
public class TargetHitbox : MonoBehaviour
{
    public MonoBehaviour owner;   // must implement IShootable
    public bool isHead;
    public bool isLeg;
}
