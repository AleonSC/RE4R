using UnityEngine;

/// <summary>
/// Leathery bat wings for flier zombies (RE4Target.flier). Built from primitives on the zombie's visual root,
/// no colliders (shoot the body). Flap while flying, beat hard during the dive windup, sweep back in the dive,
/// and fold down when grounded, falling or dead.
/// </summary>
public class ZombieWings : MonoBehaviour
{
    RE4Target target;
    readonly Transform[] pivots = new Transform[2];
    readonly float[] sides = { -1f, 1f };
    float phase, fold = 1f, sweep;
    static Material boneMat, skinMat;

    public void Init(RE4Target owner)
    {
        target = owner;
        if (!boneMat) boneMat = Prims.Lit(new Color(0.2f, 0.15f, 0.13f));
        if (!skinMat) skinMat = Prims.Lit(new Color(0.33f, 0.13f, 0.12f));

        for (int i = 0; i < 2; i++)
        {
            float side = sides[i];
            var p = new GameObject(side < 0f ? "WingL" : "WingR").transform;
            var vis = owner.transform.Find("Visual");
            p.SetParent(vis ? vis : owner.transform, false);
            p.localPosition = new Vector3(side * 0.12f, 1.42f, -0.16f);
            pivots[i] = p;

            // Leading-edge bone (two segments) and a membrane trailing behind it
            Prims.Make(PrimitiveType.Cube, p, new Vector3(side * 0.4f, 0f, 0f), new Vector3(0.8f, 0.05f, 0.05f), boneMat, false);
            Prims.Make(PrimitiveType.Cube, p, new Vector3(side * 1.05f, 0f, -0.12f), new Vector3(0.55f, 0.04f, 0.04f), boneMat, false,
                       Quaternion.Euler(0f, side * 25f, 0f));
            Prims.Make(PrimitiveType.Cube, p, new Vector3(side * 0.45f, 0f, -0.32f), new Vector3(0.85f, 0.015f, 0.6f), skinMat, false);
            Prims.Make(PrimitiveType.Cube, p, new Vector3(side * 1f, 0f, -0.36f), new Vector3(0.45f, 0.015f, 0.45f), skinMat, false,
                       Quaternion.Euler(0f, side * 25f, 0f));
        }
    }

    void Update()
    {
        if (!target) return;
        float dt = Time.deltaTime;
        var st = target.CurrentState;
        bool windup = st == RE4Target.State.Windup;
        bool flying = target.IsFlying || windup;

        fold = Mathf.MoveTowards(fold, flying ? 0f : 1f, dt * 2.5f);
        sweep = Mathf.MoveTowards(sweep, target.IsDiving ? 1f : 0f, dt * 4f);
        phase += dt * (windup ? 16f : 9f);

        float flap = Mathf.Sin(phase) * (windup ? 55f : 40f) + 10f;
        for (int i = 0; i < 2; i++)
        {
            float side = sides[i];
            // +Z rotation lifts the right wing (+x) and drops the left: mirror by side.
            var spread = Quaternion.Euler(0f, side * 60f * sweep, side * flap * (1f - sweep));
            var folded = Quaternion.Euler(0f, side * 80f, side * -30f);
            pivots[i].localRotation = Quaternion.Slerp(spread, folded, fold);
        }
    }
}
