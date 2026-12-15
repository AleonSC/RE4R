using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A hard gun case lying somewhere on the map with one weapon in it. Walk up to it and press Interact (G)
/// to put the weapon in your case (<see cref="RE4Inventory"/>). No room: the case screen opens so you can
/// make some; close it without placing the weapon and it stays here.
/// Weapons dropped from the case screen are left in one of these at your feet.
/// </summary>
public class RE4WeaponCase : MonoBehaviour
{
    public const float Reach = 2.2f;
    public static readonly List<RE4WeaponCase> All = new List<RE4WeaponCase>();

    public RE4Gun.Kind kind;
    Light glow;

    static Material shellMat, trimMat, metalMat;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    /// <summary>Case on whatever surface is under `at` (searches 6 m down), turned to `yaw`.</summary>
    public static RE4WeaponCase Spawn(Vector3 at, RE4Gun.Kind kind, float yaw = 0f)
    {
        Vector3 pos = at;
        if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var hit, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            pos = hit.point;
        var go = new GameObject("WeaponCase_" + kind);
        go.layer = 2; // shots pass through
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        var c = go.AddComponent<RE4WeaponCase>();
        c.kind = kind;
        c.Build();
        return c;
    }

    /// <summary>Case length (m) by weapon: pistols short, long guns long.</summary>
    static float LengthFor(RE4Gun.Kind k)
    {
        switch (k)
        {
            case RE4Gun.Kind.Pistol: case RE4Gun.Kind.Magnum: case RE4Gun.Kind.TMP: return 0.55f;
            case RE4Gun.Kind.BoltThrower: return 0.85f;
            case RE4Gun.Kind.RocketLauncher: return 1.35f;
            default: return 1.15f;
        }
    }

    void Build()
    {
        if (shellMat == null)
        {
            shellMat = Prims.Lit(new Color(0.16f, 0.17f, 0.14f));  // dark olive polymer
            trimMat = Prims.Lit(new Color(0.08f, 0.08f, 0.08f));
            metalMat = Prims.Lit(new Color(0.55f, 0.55f, 0.52f));
        }
        float len = LengthFor(kind), dep = len < 0.6f ? 0.36f : 0.42f;
        var root = transform;

        // Base tub and the lid on top, a dark seam between them
        Prims.Make(PrimitiveType.Cube, root, new Vector3(0f, 0.055f, 0f), new Vector3(len, 0.11f, dep), shellMat, true);
        Prims.Make(PrimitiveType.Cube, root, new Vector3(0f, 0.112f, 0f), new Vector3(len + 0.01f, 0.012f, dep + 0.01f), trimMat, false);
        Prims.Make(PrimitiveType.Cube, root, new Vector3(0f, 0.15f, 0f), new Vector3(len, 0.07f, dep), shellMat, false);
        // Raised ribs on the lid
        for (int i = -1; i <= 1; i += 2)
            Prims.Make(PrimitiveType.Cube, root, new Vector3(i * len * 0.3f, 0.19f, 0f), new Vector3(0.03f, 0.012f, dep * 0.85f), trimMat, false);
        // Latches and the carry handle on the front (+z) face
        float front = dep * 0.5f + 0.008f;
        for (int i = -1; i <= 1; i += 2)
            Prims.Make(PrimitiveType.Cube, root, new Vector3(i * len * 0.32f, 0.11f, front), new Vector3(0.05f, 0.05f, 0.016f), metalMat, false);
        Prims.Make(PrimitiveType.Cube, root, new Vector3(0f, 0.1f, front + 0.02f), new Vector3(0.14f, 0.022f, 0.022f), trimMat, false);
        foreach (Transform c in root) c.gameObject.layer = 2;

        // Weak warm glow so cases are findable at night (pulses in Update)
        glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(root, false);
        glow.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.85f, 0.55f);
        glow.range = 2.2f;
        glow.intensity = 1.2f;
        glow.shadows = LightShadows.None;
    }

    void Update()
    {
        if (glow) glow.intensity = 1f + Mathf.Sin(Time.time * 2.5f) * 0.35f;
    }

    /// <summary>The case the player is at and facing (within reach), or null.</summary>
    public static RE4WeaponCase Nearest(Vector3 feet, Vector3 forward)
    {
        RE4WeaponCase best = null;
        float bestScore = float.MaxValue;
        forward.y = 0f;
        forward.Normalize();
        foreach (var c in All)
        {
            if (!c) continue;
            Vector3 d = c.transform.position - feet;
            if (Mathf.Abs(d.y) > 1.8f) continue;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist > Reach) continue;
            // Standing on it counts; otherwise it must be roughly ahead.
            float facing = dist < 0.8f ? 1f : Vector3.Dot(d / dist, forward);
            if (facing < 0.2f) continue;
            float score = dist - facing;
            if (score < bestScore) { bestScore = score; best = c; }
        }
        return best;
    }
}
