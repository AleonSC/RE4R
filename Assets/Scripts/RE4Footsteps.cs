using UnityEngine;

/// <summary>
/// Player footsteps, jumps and landings. Steps land on the head-bob's low point so sound and camera
/// agree; the surface underfoot (see <see cref="Sfx.SetSurface"/>) picks concrete, metal, wood or gravel.
/// Added automatically by RE4Player.
/// </summary>
[RequireComponent(typeof(RE4Player))]
public class RE4Footsteps : MonoBehaviour
{
    public float sprintVolume = 0.8f, walkVolume = 0.45f, aimVolume = 0.3f, crouchVolume = 0.2f;

    RE4Player player;
    CharacterController cc;
    AudioSource src;
    Sfx.Bank[] steps;
    Sfx.Bank land, scuff;
    int lastStep;
    bool wasGrounded = true, footLeft;
    float airSince, minVy;
    RE4Parkour.Move lastMove;

    void Awake()
    {
        player = GetComponent<RE4Player>();
        cc = GetComponent<CharacterController>();
        src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.priority = 24;

        var kinds = (Sfx.Surface[])System.Enum.GetValues(typeof(Sfx.Surface));
        steps = new Sfx.Bank[kinds.Length];
        foreach (var k in kinds) steps[(int)k] = Sfx.SharedFootstep(k); // zombies use the same banks
        land = Sfx.Land();
        scuff = Sfx.Scuff();
    }

    void LateUpdate()
    {
        if (RE4PauseMenu.IsPaused || !cc.enabled) return;
        var parkour = player.Parkour;
        var move = parkour ? parkour.State : RE4Parkour.Move.None;
        bool grounded = player.IsGrounded;
        Vector3 v = cc.velocity;

        // Jumps and landings
        if (grounded && !wasGrounded)
        {
            float impact = -minVy, air = Time.time - airSince;
            if (air > 0.15f && impact > 2.5f)
            {
                float k = Mathf.InverseLerp(2.5f, 14f, impact);
                src.PlayOneShot(land.Next(), Mathf.Lerp(0.35f, 1f, k));
                src.PlayOneShot(steps[(int)SurfaceUnderfoot(false)].Next(), Mathf.Lerp(0.5f, 1f, k)); // what you landed on: metal rings, gravel crunches
            }
            lastStep = Step(); // next footfall comes a full stride after landing
        }
        else if (!grounded && wasGrounded)
        {
            airSince = Time.time;
            minVy = 0f;
            if (v.y > 2f) src.PlayOneShot(scuff.Next(), 0.8f);
        }
        if (!grounded) minVy = parkour && parkour.WallSliding ? v.y : Mathf.Min(minVy, v.y); // a wall slide takes the fall out of it
        wasGrounded = grounded;

        // Grabbing a ledge / vaulting: hands and clothes
        if (move != lastMove && (move == RE4Parkour.Move.Climbing || move == RE4Parkour.Move.Vaulting
                                 || move == RE4Parkour.Move.Hanging || move == RE4Parkour.Move.WallClimbing))
            src.PlayOneShot(scuff.Next(), 1f);
        lastMove = move;

        // Footfalls: one each time the head bob passes its low point
        int step = Step();
        if (step == lastStep) return;
        lastStep = step;

        bool wallRun = move == RE4Parkour.Move.WallRunning;
        if (!(grounded || wallRun) || player.Parkour && player.Parkour.LowStance) return;
        float speed = new Vector3(v.x, 0f, v.z).magnitude;
        if (speed < 0.4f) return;

        float vol = player.IsCrouching ? crouchVolume
                  : player.IsAiming ? aimVolume
                  : player.IsSprinting || wallRun ? sprintVolume
                  : walkVolume;
        vol *= Mathf.Lerp(0.85f, 1.1f, Mathf.InverseLerp(1f, 6f, speed));
        footLeft = !footLeft;
        src.panStereo = footLeft ? -0.06f : 0.06f; // the faintest left/right alternation
        src.PlayOneShot(steps[(int)SurfaceUnderfoot(wallRun)].Next(), vol);
    }

    int Step() => Mathf.FloorToInt(player.StridePhase / Mathf.PI);

    Sfx.Surface SurfaceUnderfoot(bool wallRun)
    {
        Vector3 o = transform.position + Vector3.up * 0.3f;
        if (Physics.Raycast(o, Vector3.down, out var h, 0.8f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            return Sfx.SurfaceOf(h.collider, h.point);
        if (wallRun && (Physics.Raycast(o + Vector3.up * 0.6f, transform.right, out h, 1f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                        || Physics.Raycast(o + Vector3.up * 0.6f, -transform.right, out h, 1f, ~(1 << 2), QueryTriggerInteraction.Ignore)))
            return Sfx.SurfaceOf(h.collider, h.point);
        return Sfx.Surface.Concrete;
    }
}
