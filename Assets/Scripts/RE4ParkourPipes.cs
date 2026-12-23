using UnityEngine;

/// <summary>
/// Climbing poles and bars (<see cref="RE4Pipe"/>): scaffolding, handrails, lattice, trestles, lamp posts, ladders.
/// - Get on: jump at one and keep Space held.
/// - Upright ones: W / S climb, with Shift faster up and sliding down. A/D go round. At the top (or with Space, at a deck
///   beside you) you climb on.
/// - Level ones: you hang from them. A/D shimmy, round corners too. W pulls up onto what's behind, else to the next bar up,
///   else onto a pole. S goes down.
/// - Space leaps the way you look; with A/D to a pole on that side if there is one. Crouch lets go.
/// </summary>
public partial class RE4Parkour
{
    [Header("Poles And Bars")]
    public float poleClimbSpeed = 2.3f;
    [Tooltip("Holding Shift: up, and sliding down.")]
    public float poleFastSpeed = 3.6f, poleSlideSpeed = 7f;
    public float poleAccel = 14f;
    [Tooltip("Going round a pole (deg/s).")]
    public float poleTurnSpeed = 150f;
    [Tooltip("Poles and bars this far ahead of you can be grabbed from the air.")]
    public float pipeReach = 1f;
    [Tooltip("Space + A/D leaps to a pole up to this far to the side.")]
    public float pipeLeapReach = 2.8f;

    /// <summary>Hands above your feet on a pole.</summary>
    public const float PoleHands = 1.6f;
    /// <summary>From the pipe to the middle of your body, on top of the pipe's own thickness.</summary>
    const float PoleGap = 0.45f;

    RE4Pipe pipe, leftPipe;
    float pipeS, pipeV, pipeGap, pipeTurn, pipeLeftAt = -10f, pipeReachUntil = -10f, nextPipeTry, pipeClank;
    Vector3 pipeOut;                        // from the pipe to your body, level
    bool pipeAhead;
    Sfx.Bank pipeSfx;

    // ---- For the body you see (RE4ClimbBody) ----
    /// <summary>The pole or bar in your hands, how far up (along) it they are, and how fast that's changing.</summary>
    public RE4Pipe Pipe => pipe;
    public float PipeS => pipeS;
    public float PipeSpeed => pipeV;
    bool OnPipe => State == Move.PoleClimbing || State == Move.BarHanging;

    // ------------------------------------------------------------------ where the body goes

    static Vector3 PolePose(RE4Pipe p, float s, Vector3 outward) => p.At(s) + outward * (p.R + PoleGap) - Vector3.up * PoleHands;

    Vector3 PipePose() => pipe.Upright ? PolePose(pipe, pipeS, pipeOut) : pipe.At(pipeS) + pipeOut * pipeGap - Vector3.up * hangHandHeight;

    static readonly Collider[] fitHits = new Collider[16];

    /// <summary>Room for your body with its feet here (zombies don't count).</summary>
    static bool BodyFits(Vector3 feet)
    {
        const float r = 0.32f;
        int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (r + 0.05f), feet + Vector3.up * (1.78f - r), r, fitHits, Mask,
                                               QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!IsEnemy(fitHits[i])) return false;
        return true;
    }

    /// <summary>Nothing between your chest here and your chest there.</summary>
    static bool ClearWay(Vector3 feet, Vector3 to) => ClearOfScenery(feet + Vector3.up * 1.1f, to + Vector3.up * 1.1f);

    /// <summary>A side of the pole with room for you, as near as can be to <paramref name="want"/>.</summary>
    static bool FindPoleSide(RE4Pipe p, float s, Vector3 want, out Vector3 outward)
    {
        if (p.Half > 0f)
        {
            outward = p.Out;
            return Vector3.Dot(want, p.Out) > 0.3f && BodyFits(PolePose(p, s, outward));
        }
        if (!p.Round)
        {   // a leaning one crosses in front of you
            outward = Vector3.Dot(p.Across, want) >= 0f ? p.Across : -p.Across;
            return BodyFits(PolePose(p, s, outward));
        }
        for (float a = 0f; a <= 180f; a += 30f)
            for (int k = -1; k <= 1; k += 2)
            {
                outward = Quaternion.AngleAxis(a * k, Vector3.up) * want;
                if (BodyFits(PolePose(p, s, outward))) return true;
            }
        outward = want;
        return false;
    }

    /// <summary>How far out from a level bar you hang: at arm's length, further if something sticks out.</summary>
    bool FindBarGap(RE4Pipe p, float s, Vector3 outward, out float gap)
    {
        for (gap = 0.43f; gap < 0.8f; gap += 0.1f)
            if (BodyFits(p.At(s) + outward * gap - Vector3.up * hangHandHeight)) return true;
        return false;
    }

    // ------------------------------------------------------------------ getting on

    /// <summary>The pole or bar straight ahead, near enough to grab with your feet where they are.</summary>
    bool FindPipe(Vector3 fwd, out RE4Pipe pick, out float at, out Vector3 outward, out float gap)
    {
        pick = null;
        at = gap = 0f;
        outward = -fwd;
        Vector3 feet = transform.position;
        float best = float.MaxValue;
        foreach (var p in RE4Pipe.All)
        {
            if (p == leftPipe && Time.time - pipeLeftAt < 0.6f || !p.Near(feet, 3.2f)) continue;
            float s, ahead, g = 0f;
            Vector3 o;
            if (p.Upright)
            {
                float y = p.AtHeight(feet.y + PoleHands);
                s = Mathf.Clamp(y, Mathf.Min(0.3f, p.Length), p.Length - 0.06f);
                if (Mathf.Abs(s - y) > 0.45f) continue;                         // starts too high, or ends too low
                Vector3 to = p.At(s) - feet;
                to.y = 0f;
                ahead = Vector3.Dot(to, fwd);
                if (ahead < -0.1f || ahead > pipeReach || (to - fwd * ahead).magnitude > 0.38f) continue;
                if (ahead >= best) continue;
                if (!FindPoleSide(p, s, to.sqrMagnitude > 0.04f ? -to.normalized : -fwd, out o)) continue;
            }
            else
            {
                Vector3 n = p.Across;
                float square = Vector3.Dot(n, fwd);
                if (square < 0f) { n = -n; square = -square; }
                if (square < 0.6f) continue;                                    // running along it
                ahead = Vector3.Dot(p.A - feet, n) / square;
                if (ahead < -0.2f || ahead > pipeReach || ahead + 0.3f >= best) continue;
                s = Vector3.Dot(feet + fwd * ahead - p.A, new Vector3(p.Dir.x, 0f, p.Dir.z)) / Mathf.Max(1f - p.Dir.y * p.Dir.y, 0.1f);
                if (s < 0f || s > p.Length) continue;
                s = Mathf.Clamp(s, 0.12f, p.Length - 0.12f);
                float up = p.At(s).y - feet.y;
                if (up < 1.3f || up > hangHandHeight + 0.5f) continue;
                o = -n;
                if (!FindBarGap(p, s, o, out g)) continue;
                ahead += 0.3f;                                                  // a pole that close in front is what you're after
            }
            Vector3 pose = p.Upright ? PolePose(p, s, o) : p.At(s) + o * g - Vector3.up * hangHandHeight;
            if (!ClearWay(feet, pose)) continue;
            best = ahead;
            pick = p; at = s; outward = o; gap = g;
        }
        return pick != null;
    }

    bool TryGrabPipe()
    {
        if (!FindPipe(Flat(transform.forward), out var p, out float s, out Vector3 o, out float gap)) return false;
        float up = entryVel.y;
        HoldPipe(p, s, o, gap, 0.2f);
        if (p.Upright) pipeV = Mathf.Clamp(up * 0.6f, -poleSlideSpeed, poleFastSpeed);   // a jump carries you on up it
        Punch(2f, 0.15f + Mathf.InverseLerp(-6f, -14f, up) * 0.4f);
        return true;
    }

    /// <summary>Hands on a pipe, from the air or from whatever we're hanging on; <paramref name="dur"/> seconds to get there.</summary>
    void HoldPipe(RE4Pipe p, float s, Vector3 outward, float gap, float dur)
    {
        bool swap = OnPipe || State == Move.Hanging;
        GripPrev = swap ? holdPoint : p.At(s);
        GripPrevInward = swap ? holdInward : -outward;
        hopYaw = swap ? Vector3.SignedAngle(holdInward, -outward, Vector3.up) : 0f;     // round a corner: turn the view too
        hopYawDone = 0f;
        pipe = p;
        pipeS = s;
        pipeOut = outward;
        pipeGap = gap;
        pipeV = pipeTurn = shimmyV = 0f;
        holdPoint = p.At(s);
        holdInward = -outward;
        nextPipeTry = 0f;
        State = p.Upright ? Move.PoleClimbing : Move.BarHanging;
        cc.enabled = false;
        launching = false;
        leapTo.hang = false;                    // never mind the hold you were leaping for
        leaptFrom = Vector3.zero;
        wallClimbUsed = false;
        carrySpeed = 0f;
        jumpPressedAt = -10f;
        hopStart = Time.time - Time.deltaTime;
        hopDur = dur;
        hopping = true;
        StartGrabBlend(PipePose(), Vector3.zero, dur, 3f);
        Clank(0.5f);
    }

    void Clank(float volume)
    {
        pipeClank = 0f;
        pipeSfx ??= Sfx.SharedFootstep(Sfx.Surface.Metal);
        hookSfx.PlayOneShot(pipeSfx.Next(), volume);
    }

    // ------------------------------------------------------------------ on it

    Control TickPipe(Vector2 move, bool jumpBuffered, ref Vector3 planarVel, ref float vy, float dt)
    {
        planarVel = Vector3.zero;
        vy = 0f;
        if (hopping)
        {
            float p = Mathf.Clamp01((Time.time - hopStart) / hopDur), turn = hopYaw * Mathf.SmoothStep(0f, 1f, p);
            player.AddYaw(turn - hopYawDone);
            hopYawDone = turn;
            if (p >= 1f) hopping = false;
        }

        bool act = !hopping && player.InputLocked;
        if (act && GameInput.CrouchPressed)
        {
            LeavePipe(pipeOut * 0.5f, Mathf.Min(pipeV, 0f), ref planarVel, ref vy);
            return Control.Normal;
        }
        if (act && jumpBuffered)
        {
            jumpPressedAt = -10f;
            LeapOffPipe(move, ref planarVel, ref vy);
            if (!OnPipe) return State == Move.None ? Control.Normal : Control.Override;
        }
        else if (pipe.Upright) TickPole(act ? move : Vector2.zero, act && GameInput.Sprint, dt);
        else if (act && TickBarHang(move, dt))
        {   // down to the ground
            LeavePipe(pipeOut * 0.3f, 0f, ref planarVel, ref vy);
            return Control.Normal;
        }

        if (!OnPipe)
        {
            if (State == Move.None) vy = -2f;                                    // stepped off at the bottom
            return State == Move.None ? Control.Normal : Control.Override;
        }
        holdPoint = pipe.At(pipeS);
        holdInward = -pipeOut;
        transform.position = PipePose() + GrabBlend();
        return Control.Override;
    }

    void TickPole(Vector2 move, bool fast, float dt)
    {
        float want = move.y > 0.1f ? (fast ? poleFastSpeed : poleClimbSpeed) : move.y < -0.1f ? -(fast ? poleSlideSpeed : poleClimbSpeed * 1.2f) : 0f;
        pipeV = Mathf.MoveTowards(pipeV, want, poleAccel * dt);

        // Round it
        if (pipeTurn != 0f)
        {
            float step = Mathf.MoveTowards(0f, pipeTurn, poleTurnSpeed * 1.6f * dt);
            pipeTurn -= step;
            TurnRound(step);
        }
        else if (Mathf.Abs(move.x) > 0.1f && pipe.Round)
        {
            float step = -move.x * poleTurnSpeed * dt;
            if (BodyFits(PolePose(pipe, pipeS, Quaternion.AngleAxis(step, Vector3.up) * pipeOut))) TurnRound(step);
        }

        // Up and down it
        if (pipeV == 0f) return;
        float next = pipeS + pipeV * dt, top = pipe.Length - 0.06f, low = Mathf.Min(0.3f, top);
        if (pipeV < 0f && StepOff(pipeS - next)) return;
        bool end = next > top || next < low;
        next = Mathf.Clamp(next, low, top);
        if (end)
        {
            bool up = pipeV > 0f;
            pipeV = 0f;
            if (up && move.y > 0.5f && !hopping && ClimbOffTop()) return;
            if (!up && move.y < -0.5f && !hopping && TryPipeDown()) return;
        }
        if (next == pipeS) return;
        if (!BodyFits(PolePose(pipe, next, pipeOut)))
        {
            // Something in the way: onto it, or round to a side where there's room to go on.
            bool up = next > pipeS;
            pipeV = 0f;
            if (pipeTurn != 0f || Mathf.Abs(move.y) < 0.5f || hopping) return;
            if (up && pipe.Cap.HasValue && ClimbOffTop()) return;
            if (!FindWayRound(up ? 1f : -1f) && up) ClimbOffTop();
            return;
        }
        pipeClank += Mathf.Abs(next - pipeS);
        pipeS = next;
        if (pipeClank > 0.46f && Mathf.Abs(pipeV) < poleSlideSpeed * 0.8f) Clank(0.16f);
    }

    void TurnRound(float degrees)
    {
        pipeOut = Quaternion.AngleAxis(degrees, Vector3.up) * pipeOut;
        player.AddYaw(degrees);
    }

    /// <summary>Blocked: the shorter way round the pole to where you can carry on. False if there's none.</summary>
    bool FindWayRound(float way)
    {
        if (!pipe.Round) return false;
        float best = 0f, top = pipe.Length - 0.06f;
        float s1 = Mathf.Clamp(pipeS + way * 0.25f, 0f, top), s2 = Mathf.Clamp(pipeS + way * 0.7f, 0f, top);
        for (int k = -1; k <= 1; k += 2)
            for (float a = 15f; a <= 180f; a += 15f)
            {
                Vector3 o = Quaternion.AngleAxis(a * k, Vector3.up) * pipeOut;
                if (!BodyFits(PolePose(pipe, pipeS, o))) break;                  // can't get past here
                if (!BodyFits(PolePose(pipe, s1, o)) || !BodyFits(PolePose(pipe, s2, o))) continue;
                if (best == 0f || a < Mathf.Abs(best)) best = a * k;
                break;
            }
        pipeTurn = best;
        return best != 0f;
    }

    /// <summary>Climbing down: feet on something? Stand on it.</summary>
    bool StepOff(float down)
    {
        Vector3 feet = transform.position;
        if (!Physics.Raycast(feet + Vector3.up * 0.4f, Vector3.down, out var h, 0.45f + down, Mask, QueryTriggerInteraction.Ignore)
            || h.normal.y < 0.6f || IsEnemy(h.collider))
            return false;
        transform.position = new Vector3(feet.x, h.point.y + cc.skinWidth, feet.z);
        Vector3 none = Vector3.zero;
        float vy = 0f;
        LeavePipe(Vector3.zero, 0f, ref none, ref vy);
        prevGrounded = true;
        return true;
    }

    /// <summary>At the top of a pole: onto its cap, onto whatever is next to it (swinging round to that side first), up to a bar above, or out onto a swing bar.</summary>
    bool ClimbOffTop()
    {
        if (pipeTurn != 0f || Time.time < nextPipeTry) return false;
        if (pipe.Cap is Vector3 cap && cap.y - transform.position.y < 2.7f && HasHeadroom(cap + Vector3.up * 0.02f))
        {
            SetGrip(cap + pipeOut * 0.3f, -pipeOut);
            State = Move.Climbing;
            BeginPath(cap, -pipeOut * 0.2f, cap.y, 0.65f);
            Clank(0.4f);
            return true;
        }
        Vector3 look = Flat(player.Cam.transform.forward), right = Vector3.Cross(Vector3.up, look);
        if (TryPullOnto(look) || TryPullOnto(-pipeOut) || TryPullOnto((look + right).normalized) || TryPullOnto((look - right).normalized)
            || TryPullOnto(right) || TryPullOnto(-right) || TryPipeUp(climbReachUp)) return true;
        nextPipeTry = Time.time + 0.2f;
        if (!pipe.Round) return false;

        // One of a swing bar's two poles: out onto the bar
        foreach (var b in RE4Bar.All)
        {
            Vector3 end = b.Closest(holdPoint), mid = (b.A + b.B) * 0.5f;
            if ((end - holdPoint).sqrMagnitude > 0.6f * 0.6f) continue;
            float off = Vector3.SignedAngle(pipeOut, Flat(mid - end), Vector3.up);
            if (Mathf.Abs(off) > 30f) { pipeTurn = off; nextPipeTry = 0f; return false; }
            leftPipe = pipe;
            pipeLeftAt = Time.time;
            HoldBar(b, Vector3.MoveTowards(end, mid, 0.8f), Vector3.zero);
            return true;
        }
        for (int k = -1; k <= 1; k += 2)
            for (float a = 30f; a <= 180f; a += 30f)
            {
                if (pipeTurn != 0f && a >= Mathf.Abs(pipeTurn)) break;
                Vector3 o = Quaternion.AngleAxis(a * k, Vector3.up) * pipeOut, feet = PolePose(pipe, pipeS, o);
                if (!BodyFits(feet)) break;                                     // can't get past here
                if (FindFloor(feet, -o, out _, out _)) pipeTurn = a * k;
            }
        return false;
    }

    /// <summary>
    /// A floor beside someone up a pole or a bar with their feet at <paramref name="feet"/>: anything from knee height to just
    /// over the hands. Up a pole, one level with the feet or a little lower will do as well, if it's not where they climbed up from.
    /// </summary>
    bool FindFloor(Vector3 feet, Vector3 dir, out Vector3 stand, out Vector3 edge)
    {
        Vector3 up = Vector3.up;
        stand = edge = default;
        float lowest = pipe.Upright ? -1.3f : 0.3f;
        if (pipe.Upright && Physics.Raycast(feet + up * 0.3f, Vector3.down, out var under, 2.7f, Mask, QueryTriggerInteraction.Ignore))
            lowest = Mathf.Clamp(under.point.y + 1f - feet.y, -1.3f, 0.3f);
        for (float d = 0.6f; d <= 1.2f; d += 0.15f)
            for (float from = 3f; from > 0.8f; from -= 0.7f)
            {
                Vector3 o = feet + dir * d + up * from;
                if (Physics.CheckSphere(o, 0.05f, Mask, QueryTriggerInteraction.Ignore)
                    || !Physics.Raycast(o, Vector3.down, out var floor, from - lowest, Mask, QueryTriggerInteraction.Ignore)
                    || floor.normal.y < 0.7f || IsEnemy(floor.collider) || floor.point.y > feet.y + 2.8f)
                    continue;
                // A little further on if we can, not right on the edge
                stand = floor.point;
                for (float more = 0.3f; more > 0.05f; more -= 0.1f)
                    if (Physics.Raycast(floor.point + dir * more + up * 0.3f, Vector3.down, out var on, 0.6f, Mask, QueryTriggerInteraction.Ignore)
                        && on.normal.y > 0.7f && HasHeadroom(on.point + up * 0.02f)) { stand = on.point; break; }
                if (!HasHeadroom(stand + up * 0.02f)) continue;
                Vector3 chest = feet + up * 1.1f, above = new Vector3(feet.x, Mathf.Max(stand.y + 0.9f, chest.y), feet.z);
                if (!ClearOfScenery(chest, above) || !ClearOfScenery(above, stand + up * 0.9f)) continue;

                // The edge the palms go on
                Vector3 lipAt = new Vector3(feet.x, stand.y - 0.05f, feet.z);
                edge = Physics.Raycast(lipAt, dir, out var side, d + 0.3f, Mask, QueryTriggerInteraction.Ignore) ? side.point : lipAt + dir * (d - 0.25f);
                return true;
            }
        return false;
    }

    /// <summary>Climb onto a floor beside us, that way. Over a rail if need be.</summary>
    bool TryPullOnto(Vector3 dir)
    {
        Vector3 feet = transform.position;
        if (!FindFloor(feet, dir, out Vector3 stand, out Vector3 edge)) return false;
        float over = Mathf.Max(feet.y, stand.y);
        if (State == Move.BarHanging && Vector3.Dot(dir, holdInward) > 0.5f) over = Mathf.Max(over, holdPoint.y + 0.12f);
        bool drop = stand.y < over - 0.35f;                                     // over the bar, and down behind it
        if (stand.y < feet.y + 0.5f) SetGrip(holdPoint, dir);                   // push off from the pole
        else SetGrip(new Vector3(edge.x, stand.y, edge.z), dir);
        hopping = false;
        State = Move.Climbing;
        float rise = over - feet.y;
        BeginPath(stand, dir * 1.5f, over, 0.28f + 0.14f * rise, drop ? 0.2f + 0.1f * rise : 0f, drop);
        return true;
    }

    // ------------------------------------------------------------------ hanging from a bar

    /// <summary>True to let go.</summary>
    bool TickBarHang(Vector2 move, float dt)
    {
        if (Mathf.Abs(move.y) > 0.5f && Time.time >= nextPipeTry)
        {
            if (move.y > 0f ? TryPullOnto(-pipeOut) || TryPipeUp(climbReachUp + 0.3f) : TryPipeDown()) return false;
            nextPipeTry = Time.time + 0.1f;
            // S with the ground just below your feet: down onto it
            if (move.y < 0f && Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, 1.6f, Mask, QueryTriggerInteraction.Ignore)) return true;
        }

        Vector3 right = Vector3.Cross(Vector3.up, -pipeOut);
        float along = Vector3.Dot(pipe.Dir, right) >= 0f ? 1f : -1f;
        shimmyV = Mathf.MoveTowards(shimmyV, Mathf.Abs(move.x) > 0.1f ? move.x * shimmySpeed : 0f, shimmyAccel * dt);
        if (Mathf.Abs(shimmyV) < 0.01f) return false;
        float s = pipeS + shimmyV * along * dt;
        if (s > 0.12f && s < pipe.Length - 0.12f && FindBarGap(pipe, s, pipeOut, out float gap))
        {
            pipeS = s;
            pipeGap = Mathf.MoveTowards(pipeGap, gap, 1.5f * dt);
            return false;
        }
        shimmyV = 0f;
        if (Mathf.Abs(move.x) < 0.5f || Time.time < nextCornerTry) return false;
        nextCornerTry = Time.time + 0.25f;
        TryBarEnd(right * Mathf.Sign(move.x));
        return false;
    }

    /// <summary>End of the bar: on along the next one, round the corner, or onto the pole there.</summary>
    bool TryBarEnd(Vector3 way)
    {
        Vector3 hold = holdPoint, inward = -pipeOut;
        foreach (var p in RE4Pipe.All)
        {
            if (p == pipe || p.Upright || !p.Near(hold, 1f)) continue;
            bool same = Mathf.Abs(Vector3.Dot(p.Across, inward)) > 0.9f;
            if (!same && Mathf.Abs(Vector3.Dot(p.Across, way)) < 0.9f) continue;
            for (int k = 0; k < (same ? 1 : 2); k++)
            {
                // Outside corner: the next side runs away from us. Inside one: it comes back toward us.
                Vector3 want = same ? hold + way * 0.45f : hold + way * 0.2f + inward * (k == 0 ? 0.35f : -0.35f);
                Vector3 o = same ? pipeOut : k == 0 ? way : -way;
                float s = Mathf.Clamp(p.Along(want), 0.12f, p.Length - 0.12f);
                Vector3 at = p.At(s);
                if ((at - want).sqrMagnitude > 0.35f * 0.35f || !FindBarGap(p, s, o, out float gap)) continue;
                HoldPipe(p, s, o, gap, same ? 0.25f : cornerTime);
                return true;
            }
        }
        foreach (var p in RE4Pipe.All)
        {
            if (!p.Upright || !p.Near(hold, 1f)) continue;
            float s = p.AtHeight(hold.y - 0.1f);
            if (s < 0.3f || s > p.Length - 0.06f) continue;
            Vector3 to = p.At(s) - hold;
            to.y = 0f;
            if (Vector3.Dot(to, way) < -0.15f || to.magnitude > 0.55f || !FindPoleSide(p, s, pipeOut, out Vector3 o)) continue;
            HoldPipe(p, s, o, 0f, 0.25f);
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ from one to another

    bool TryPipeUp(float reach) => TryPipeOver(1f, reach);
    bool TryPipeDown() => TryPipeOver(-1f, climbReachUp + 0.3f);

    /// <summary>From what we're hanging on to the next bar straight up (or down), or else a pole that goes on that way.</summary>
    bool TryPipeOver(float way, float reach)
    {
        Vector3 hold = holdPoint, outward = -holdInward;
        RE4Pipe pick = null;
        float at = 0f, best = float.MaxValue, gap = 0f;
        Vector3 side = outward;
        foreach (var p in RE4Pipe.All)
        {
            if (p == pipe || !p.Near(hold, reach + 0.8f)) continue;
            float s, g = 0f, score;
            Vector3 o;
            if (p.Upright)
            {
                float y = hold.y + (way > 0f ? 0.2f : -0.3f);
                s = Mathf.Clamp(p.AtHeight(y), Mathf.Min(0.3f, p.Length), p.Length - 0.06f);
                Vector3 to = p.At(s) - hold;
                float far = new Vector2(to.x, to.z).magnitude;
                if (far > 0.7f || Mathf.Abs(to.y) > 0.8f || (way > 0f ? p.B.y < hold.y + 0.7f : p.A.y > hold.y - 1f)) continue;
                score = 3f + far;
                if (score >= best || !FindPoleSide(p, s, outward, out o)) continue;
            }
            else
            {
                s = Mathf.Clamp(p.Along(hold + Vector3.up * (way * 1.5f)), 0.12f, p.Length - 0.12f);
                Vector3 to = p.At(s) - hold;
                float rise = to.y * way, square = Vector3.Dot(p.Across, outward), far = new Vector2(to.x, to.z).magnitude;
                if (rise < 0.35f || rise > reach || far > 0.6f || Mathf.Abs(square) < 0.7f) continue;
                score = rise + far;
                o = square > 0f ? p.Across : -p.Across;
                if (score >= best || !FindBarGap(p, s, o, out g)) continue;
            }
            Vector3 pose = p.Upright ? PolePose(p, s, o) : p.At(s) + o * g - Vector3.up * hangHandHeight;
            if (!ClearWay(transform.position, pose)) continue;
            best = score;
            pick = p; at = s; side = o; gap = g;
        }
        if (pick == null) return false;
        HoldPipe(pick, at, side, gap, climbHopTime * (0.7f + 0.4f * Vector3.Distance(hold, pick.At(at))));
        return true;
    }

    /// <summary>Leap to a pole on that side.</summary>
    bool TryPipeAside(Vector3 dir)
    {
        RE4Pipe pick = null;
        float at = 0f, best = float.MaxValue;
        Vector3 side = default;
        foreach (var p in RE4Pipe.All)
        {
            if (p == pipe || !p.Upright || p.Half > 0f || !p.Near(holdPoint, pipeLeapReach + 0.5f)) continue;
            float s = Mathf.Clamp(p.AtHeight(holdPoint.y), Mathf.Min(0.3f, p.Length), p.Length - 0.06f);
            Vector3 to = p.At(s) - holdPoint;
            if (Mathf.Abs(to.y) > 0.6f) continue;
            to.y = 0f;
            float far = to.magnitude;
            if (far < 0.6f || far > pipeLeapReach || Vector3.Dot(to, dir) < far * 0.8f || far >= best) continue;
            if (!FindPoleSide(p, s, pipeOut, out Vector3 o) || !ClearWay(transform.position, PolePose(p, s, o))) continue;
            best = far;
            pick = p; at = s; side = o;
        }
        if (pick == null) return false;
        HoldPipe(pick, at, side, 0f, climbHopTime * (0.8f + 0.5f * best));
        return true;
    }

    /// <summary>Space: onto something close by, else off, the way you look (or straight back holding S).</summary>
    void LeapOffPipe(Vector2 move, ref Vector3 planarVel, ref float vy)
    {
        Vector3 look = Flat(player.Cam.transform.forward), inward = -pipeOut;
        bool pole = pipe.Upright;
        float facing = Vector3.Dot(look, inward);
        Vector3 dir = look;
        if (move.y < -0.5f) dir = pipeOut;
        else if (Mathf.Abs(move.x) > 0.3f)
        {
            dir = Vector3.Cross(Vector3.up, facing > 0.3f ? inward : look) * Mathf.Sign(move.x);
            if (TryPipeAside(dir)) return;
        }
        else if (facing > (pole ? 0.5f : -0.25f))
        {
            if (TryPullOnto(look) || TryPullOnto(inward) || TryPipeUp(climbLeapReach)) return;
            if (pole && pipeS > pipe.Length - 0.1f && (ClimbOffTop() || pipeTurn != 0f)) return;
            if (pole && pipeS < pipe.Length - 0.5f) { pipeV = 5.5f; return; }    // a big pull up it
        }
        if (!ClearOfScenery(transform.position + Vector3.up * 1.1f, transform.position + Vector3.up * 1.1f + dir * 0.7f)) return;   // into a wall
        LeavePipe(dir * wallEjectSpeed, wallEjectUp, ref planarVel, ref vy);
        jumpedThisAir = true;
        ShowPopup("LEAP");
        Punch(5f, 0.2f);
    }

    void LeavePipe(Vector3 vel, float up, ref Vector3 planarVel, ref float vy)
    {
        leftPipe = pipe;
        pipeLeftAt = Time.time;
        pipe = null;
        EndRide(vel, up, ref planarVel, ref vy);
        hopping = false;
        zipRegrabAt = Time.time + 0.2f;
        lastGroundY = transform.position.y;
    }
}
