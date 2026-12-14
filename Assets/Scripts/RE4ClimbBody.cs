using UnityEngine;

/// <summary>
/// First-person arms and legs while climbing (see <see cref="RE4Parkour"/>). Built from boxes, posed every frame
/// with two-bone IK:
/// - Hanging: both hands grip the hold (fingers over the lip); shimmying walks them hand over hand; hops reach the
///   lead hand to the new hold first and the other follows. Feet brace on the wall below, or dangle and sway
///   where there is nothing to brace on, and kick up during a hop.
/// - Mantling: hands plant on the lip and push down as you rise past them.
/// - Vaulting: one hand plants on top of the obstacle.
/// The weapon is stowed meanwhile (RE4Gun watches <see cref="RE4Parkour.HandsBusy"/>).
/// </summary>
[RequireComponent(typeof(RE4Parkour))]
public class RE4ClimbBody : MonoBehaviour
{
    const float UpperArm = 0.31f, Forearm = 0.3f, Thigh = 0.46f, Shin = 0.46f;
    const float GripSpread = 0.22f;

    class Limb
    {
        public Transform upper, lower, end;
        public Vector3 upperSize, lowerSize;
        public float l1, l2;
        public Vector3 pos;          // smoothed end target (world)
        public bool on;
    }

    RE4Parkour parkour;
    Limb armL, armR, legL, legR;
    Transform root;
    Vector3 lastGrip, lastGripPrev;
    float shimmyPhase, shimmyAmount;
    int hopCount;
    bool leadRight, wasHopping;

    void Awake()
    {
        parkour = GetComponent<RE4Parkour>();
        root = new GameObject("ClimbBody").transform; // world space: posed explicitly every frame

        var sleeve = Prims.Lit(new Color(0.23f, 0.22f, 0.17f));
        var glove = Prims.Lit(new Color(0.11f, 0.08f, 0.06f));
        var pants = Prims.Lit(new Color(0.18f, 0.2f, 0.26f));
        var boot = Prims.Lit(new Color(0.12f, 0.09f, 0.06f));

        armL = BuildArm(sleeve, glove);
        armR = BuildArm(sleeve, glove);
        legL = BuildLeg(pants, boot);
        legR = BuildLeg(pants, boot);
        Show(armL, false); Show(armR, false); Show(legL, false); Show(legR, false);
    }

    Transform Seg(Material m, Vector3 size, Transform parent = null)
    {
        var go = Prims.Make(PrimitiveType.Cube, parent ? parent : root, Vector3.zero, size, m, false);
        var r = go.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.layer = 2;
        return go.transform;
    }

    Limb BuildArm(Material sleeve, Material glove)
    {
        var l = new Limb { l1 = UpperArm, l2 = Forearm, upperSize = new Vector3(0.1f, 0.1f, 1f), lowerSize = new Vector3(0.08f, 0.08f, 1f) };
        l.upper = Seg(sleeve, l.upperSize);
        l.lower = Seg(sleeve, l.lowerSize);
        // Hand: z = fingers' direction (into the wall), y = back of the hand.
        l.end = new GameObject("Hand").transform;
        l.end.SetParent(root, false);
        Seg(glove, new Vector3(0.085f, 0.035f, 0.1f), l.end).localPosition = new Vector3(0f, 0f, -0.01f);   // palm
        var fingers = Seg(glove, new Vector3(0.082f, 0.03f, 0.05f), l.end);                               // curled over the lip
        fingers.localPosition = new Vector3(0f, -0.022f, 0.05f);
        fingers.localRotation = Quaternion.Euler(55f, 0f, 0f);
        var thumb = Seg(glove, new Vector3(0.025f, 0.025f, 0.05f), l.end);
        thumb.localPosition = new Vector3(0.045f, -0.01f, 0.02f);
        thumb.localRotation = Quaternion.Euler(20f, -25f, 0f);
        return l;
    }

    Limb BuildLeg(Material pants, Material boot)
    {
        var l = new Limb { l1 = Thigh, l2 = Shin, upperSize = new Vector3(0.15f, 0.15f, 1f), lowerSize = new Vector3(0.12f, 0.12f, 1f) };
        l.upper = Seg(pants, l.upperSize);
        l.lower = Seg(pants, l.lowerSize);
        // Foot: z = toes (towards the wall), origin at the ankle.
        l.end = new GameObject("Foot").transform;
        l.end.SetParent(root, false);
        Seg(boot, new Vector3(0.12f, 0.11f, 0.26f), l.end).localPosition = new Vector3(0f, -0.04f, 0.06f);
        return l;
    }

    static void Show(Limb l, bool on)
    {
        if (l.on == on && l.upper.gameObject.activeSelf == on) return;
        l.on = on;
        l.upper.gameObject.SetActive(on);
        l.lower.gameObject.SetActive(on);
        l.end.gameObject.SetActive(on);
    }

    // ------------------------------------------------------------------ posing

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        var st = parkour.State;
        float p = parkour.MoveProgress;
        bool hang = st == RE4Parkour.Move.Hanging;
        bool mantle = st == RE4Parkour.Move.Climbing && p < 0.85f;
        bool vault = st == RE4Parkour.Move.Vaulting && p < 0.6f;

        bool armsWereOn = armL.on || armR.on;
        Show(armL, hang || mantle || vault);
        Show(armR, hang || mantle);
        Show(legL, hang);
        Show(legR, hang);
        if (!(hang || mantle || vault)) { wasHopping = false; return; }

        Vector3 up = Vector3.up;
        Vector3 inward = parkour.GripInward;
        if (inward.sqrMagnitude < 0.5f) inward = transform.forward;
        Vector3 right = Vector3.Cross(up, inward);
        Vector3 feet = transform.position;

        // Body frame: shoulders just below the eyes, turned square to the wall.
        Vector3 chest = feet + up * 1.4f + inward * 0.08f;
        Vector3 shL = chest - right * 0.2f, shR = chest + right * 0.2f;
        Vector3 hipL = feet + up * 0.95f - right * 0.11f, hipR = feet + up * 0.95f + right * 0.11f;

        // Arms reach out from the shoulders when they first appear.
        if (!armsWereOn)
        {
            armL.pos = shL + up * 0.25f - inward * 0.05f;
            armR.pos = shR + up * 0.25f - inward * 0.05f;
            legL.pos = hipL - up * 0.85f;
            legR.pos = hipR - up * 0.85f;
        }

        Vector3 tL, tR;
        Vector3 handInL = inward, handInR = inward;
        if (hang)
        {
            Vector3 grip = parkour.GripPoint;

            // Shimmy: hands step along the hold in turn.
            float lat = Vector3.Dot(grip - lastGrip, right);
            if (Mathf.Abs(lat) < 0.2f) shimmyPhase += lat / 0.3f * Mathf.PI;
            shimmyAmount = Mathf.MoveTowards(shimmyAmount, Mathf.Abs(lat) > 1e-4f ? 1f : 0f, dt * 6f);
            float s = Mathf.Sin(shimmyPhase) * shimmyAmount, c = Mathf.Cos(shimmyPhase);

            tL = OnHold(grip, inward, right, -GripSpread + s * 0.08f) + up * (Mathf.Max(0f, c) * 0.06f * shimmyAmount);
            tR = OnHold(grip, inward, right, GripSpread - s * 0.08f) + up * (Mathf.Max(0f, -c) * 0.06f * shimmyAmount);

            if (parkour.Hopping)
            {
                if (!wasHopping)
                {
                    // Lead with the hand on the side we're going; alternate going straight up / down.
                    float side = Vector3.Dot(grip - parkour.GripPrev, right);
                    leadRight = Mathf.Abs(side) > 0.1f ? side > 0f : (hopCount++ % 2 == 0);
                }
                Vector3 prevIn = parkour.GripPrevInward.sqrMagnitude > 0.5f ? parkour.GripPrevInward : inward;
                Vector3 prevRight = Vector3.Cross(up, prevIn);
                Vector3 fromL = OnHold(parkour.GripPrev, prevIn, prevRight, -GripSpread);
                Vector3 fromR = OnHold(parkour.GripPrev, prevIn, prevRight, GripSpread);
                float lead = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.6f, p));
                float trail = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, p));
                tR = Reach(fromR, tR, leadRight ? lead : trail, inward);
                tL = Reach(fromL, tL, leadRight ? trail : lead, inward);
                handInL = Vector3.Slerp(prevIn, inward, leadRight ? trail : lead);
                handInR = Vector3.Slerp(prevIn, inward, leadRight ? lead : trail);
            }
            wasHopping = parkour.Hopping;
            lastGrip = grip;
        }
        else
        {
            // Mantle / vault: palms flat on top of the lip, pushing down as the body rises past.
            Vector3 lip = parkour.GripPoint;
            if (vault)
            {
                tL = lip + inward * 0.25f - right * 0.08f + up * 0.03f;
                tR = tL;
            }
            else
            {
                tL = lip + inward * 0.12f - right * 0.25f + up * 0.03f;
                tR = lip + inward * 0.12f + right * 0.25f + up * 0.03f;
            }
            wasHopping = false;
        }

        // Hands: follow fast (hops are already animated), but never further than the arm reaches.
        float kh = 1f - Mathf.Exp(-35f * dt);
        armL.pos = Vector3.Lerp(armL.pos, tL, kh);
        armR.pos = Vector3.Lerp(armR.pos, tR, kh);
        bool pressing = !hang; // palms down on top vs fingers hooked over the lip
        PoseArm(armL, shL, handInL, up, right, -1f, pressing);
        PoseArm(armR, shR, handInR, up, right, 1f, pressing);

        if (hang) PoseLegs(feet, inward, right, hipL, hipR, p, dt);
    }

    /// <summary>A hand's grip on the hold at a sideways offset, settled onto the hold's actual top if it's there.</summary>
    static Vector3 OnHold(Vector3 grip, Vector3 inward, Vector3 right, float offset)
    {
        Vector3 t = grip + right * offset + inward * 0.04f + Vector3.up * 0.02f;
        if (Physics.Raycast(t + Vector3.up * 0.15f, Vector3.down, out var h, 0.3f, ~(1 << 2), QueryTriggerInteraction.Ignore)
            && h.normal.y > 0.6f)
            t.y = h.point.y + 0.02f;
        return t;
    }

    /// <summary>Hand path from one hold to the next: lifts off, swings out a little, lands.</summary>
    static Vector3 Reach(Vector3 from, Vector3 to, float t, Vector3 inward)
    {
        float arc = Mathf.Sin(t * Mathf.PI);
        return Vector3.Lerp(from, to, t) + Vector3.up * (arc * 0.12f) - inward * (arc * 0.12f);
    }

    void PoseArm(Limb a, Vector3 shoulder, Vector3 inward, Vector3 up, Vector3 right, float side, bool pressing)
    {
        // Keep the hand within reach: a trailing hand lets go rather than stretching.
        Vector3 hand = shoulder + Vector3.ClampMagnitude(a.pos - shoulder, a.l1 + a.l2 + 0.03f);
        Vector3 pole = -up * 0.6f + right * (side * 0.8f) - inward * 0.3f; // elbows out and down
        Vector3 elbow = Elbow(shoulder, hand, a.l1, a.l2, pole);
        Vector3 wrist = hand - inward * 0.06f;

        Place(a.upper, a.upperSize, shoulder, elbow, up);
        Place(a.lower, a.lowerSize, elbow, wrist, up);

        a.end.position = hand;
        Quaternion grip = Quaternion.LookRotation(inward, up);
        a.end.rotation = pressing ? grip * Quaternion.Euler(10f, 0f, 0f) : grip;
    }

    void PoseLegs(Vector3 feet, Vector3 inward, Vector3 right, Vector3 hipL, Vector3 hipR, float p, float dt)
    {
        bool hop = parkour.Hopping;
        float kick = hop ? Mathf.Sin(p * Mathf.PI) : 0f;
        for (int i = 0; i < 2; i++)
        {
            var leg = i == 0 ? legL : legR;
            float side = i == 0 ? -1f : 1f;
            Vector3 hip = i == 0 ? hipL : hipR;

            // Brace on the wall if there's one in reach, else dangle and sway.
            Vector3 probe = feet + Vector3.up * 0.3f + right * (side * 0.16f) - inward * 0.25f;
            Vector3 target;
            if (Physics.Raycast(probe, inward, out var h, 0.85f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                && Mathf.Abs(h.normal.y) < 0.5f)
                target = h.point - inward * 0.12f;
            else
            {
                float sway = Mathf.Sin(Time.time * 2.1f + side) * 0.05f;
                target = feet + Vector3.up * 0.08f + right * (side * 0.15f) + inward * (0.12f + sway);
            }
            // One foot pushes up during a hop, the other trails a moment later.
            bool pushing = leadRight ? i == 0 : i == 1;
            target += Vector3.up * ((pushing ? 0.3f : 0.15f) * kick) - inward * (0.08f * kick);

            leg.pos = Vector3.Lerp(leg.pos, target, 1f - Mathf.Exp(-(hop ? 9f : 14f) * dt));
            Vector3 foot = hip + Vector3.ClampMagnitude(leg.pos - hip, leg.l1 + leg.l2 - 0.01f);
            Vector3 knee = Elbow(hip, foot, leg.l1, leg.l2, inward + Vector3.up * 0.3f + right * (side * 0.25f));

            Place(leg.upper, leg.upperSize, hip, knee, inward);
            Place(leg.lower, leg.lowerSize, knee, foot, inward);
            leg.end.position = foot;
            leg.end.rotation = Quaternion.LookRotation(inward, Vector3.up);
        }
    }

    /// <summary>Two-bone IK: the middle joint for a chain of lengths l1, l2 from a to t, bending towards pole.</summary>
    static Vector3 Elbow(Vector3 a, Vector3 t, float l1, float l2, Vector3 pole)
    {
        Vector3 d = t - a;
        float dist = d.magnitude;
        Vector3 dir = dist > 1e-4f ? d / dist : Vector3.down;
        dist = Mathf.Clamp(dist, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-3f);
        float cosA = Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f);
        Vector3 bend = Vector3.ProjectOnPlane(pole, dir);
        if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(Vector3.forward, dir);
        return a + dir * (l1 * cosA) + bend.normalized * (l1 * Mathf.Sqrt(1f - cosA * cosA));
    }

    /// <summary>Stretch a box between two points.</summary>
    static void Place(Transform seg, Vector3 size, Vector3 a, Vector3 b, Vector3 upHint)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 1e-4f) return;
        seg.position = (a + b) * 0.5f;
        seg.rotation = Quaternion.LookRotation(d / len, Mathf.Abs(Vector3.Dot(d / len, upHint.normalized)) > 0.98f ? Vector3.forward : upHint);
        seg.localScale = new Vector3(size.x, size.y, len);
    }

    void OnDisable()
    {
        if (!root) return;
        Show(armL, false); Show(armR, false); Show(legL, false); Show(legR, false);
    }

    void OnDestroy()
    {
        if (root) Destroy(root.gameObject);
    }
}
