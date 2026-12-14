using UnityEngine;

/// <summary>
/// Keeps first-person weapon models framed on screen.
/// - FOV lock: poses are authored for <see cref="RefFov"/>; when the camera zooms (aim) or widens (sprint)
///   the model is rescaled so it keeps the same screen position and size.
/// - Wall tuck: when something is closer than the weapon's reach, the weapon pulls back and dips
///   instead of poking through the wall.
/// </summary>
public static class Viewmodel
{
    public const float RefFov = 70f;
    const int IgnoreRaycastMask = ~(1 << 2);

    /// <summary>Screen-space correction factor for the camera's current FOV.</summary>
    public static float FovScale(Camera cam)
    {
        if (!cam) return 1f;
        float k = Mathf.Tan(RefFov * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        return Mathf.Clamp(k, 0.8f, 1.6f); // scope zoom (18°) would otherwise balloon the rifle mid-raise
    }

    /// <summary>Apply a camera-space pose authored at RefFov.</summary>
    public static void Apply(Transform model, Vector3 pos, Quaternion rot, Camera cam)
    {
        float k = FovScale(cam);
        model.localPosition = new Vector3(pos.x * k, pos.y * k, pos.z);
        model.localRotation = rot;
        model.localScale = Vector3.one * k;
    }

    /// <summary>0 = clear, 1 = wall right in front. Smooth it before use.</summary>
    public static float WallAmount(Transform cam, float reach)
    {
        const float radius = 0.08f, minDist = 0.12f;
        if (Physics.SphereCast(cam.position, radius, cam.forward, out RaycastHit hit, reach, IgnoreRaycastMask, QueryTriggerInteraction.Ignore)
            && !hit.collider.GetComponentInParent<RE4Target>()) // never tuck away from a zombie in your face
            return 1f - Mathf.Clamp01((hit.distance - minDist) / Mathf.Max(0.01f, reach - minDist));
        return 0f;
    }
}
