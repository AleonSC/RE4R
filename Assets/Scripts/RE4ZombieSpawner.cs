using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Endless zombie spawner. Keeps a horde coming at the player forever:
/// zombies appear on open ground 18–32 m away, preferably behind or beside you, and head straight for you.
/// The max is set by the "Max zombies" slider in the pause menu (1–500, saved) and counts corpses still lying around,
/// so the scene never holds more bodies than that; spawn rate ramps up over time. Corpses are cleared a few seconds
/// after death and the zombie is pooled and reused for the next spawn instead of being rebuilt.
/// Shows alive / kills / wave in the top-right corner.
/// </summary>
public class RE4ZombieSpawner : MonoBehaviour
{
    public const int MaxZombiesLimit = 500, DefaultMaxZombies = 24;
    const string MaxZombiesKey = "RE4R.MaxZombies";
    static int maxZombies = -1;

    /// <summary>How many spawned zombies may be alive at once. Set from the pause menu; saved to PlayerPrefs.</summary>
    public static int MaxZombies
    {
        get { if (maxZombies < 0) maxZombies = Mathf.Clamp(PlayerPrefs.GetInt(MaxZombiesKey, DefaultMaxZombies), 1, MaxZombiesLimit); return maxZombies; }
        set { maxZombies = Mathf.Clamp(value, 1, MaxZombiesLimit); PlayerPrefs.SetInt(MaxZombiesKey, maxZombies); }
    }

    [Header("Waves")]
    [Tooltip("Seconds per wave (spawn rate and sprinter chance rise each wave).")]
    public float waveLength = 30f;
    [Tooltip("Sprinters start showing up on this wave...")]
    public int sprinterFromWave = 2;
    [Tooltip("...at this chance per spawn, rising each wave up to sprinterChanceMax.")]
    public float sprinterChance = 0.1f, sprinterChancePerWave = 0.05f, sprinterChanceMax = 0.35f;
    [Tooltip("Fliers start showing up on this wave, at this chance per spawn, rising each wave up to flierChanceMax.")]
    public int flierFromWave = 3;
    public float flierChance = 0.08f, flierChancePerWave = 0.04f, flierChanceMax = 0.25f;

    [Header("Spawn rate (seconds between spawns)")]
    public float startInterval = 3f;
    public float minInterval = 0.8f;

    [Header("Placement")]
    public float minDistance = 18f;
    public float maxDistance = 32f;
    [Tooltip("How long a dead spawned zombie lies there before it's removed.")]
    public float corpseTime = 6f;

    public int Alive => alive.Count;
    public int Kills { get; private set; }
    public int Wave => 1 + Mathf.FloorToInt((Time.time - startTime) / waveLength);

    readonly List<RE4Target> alive = new List<RE4Target>();
    readonly List<RE4Target> bodies = new List<RE4Target>();   // everything spawned that's still in the scene (alive + corpses)
    readonly Stack<RE4Target> walkerPool = new Stack<RE4Target>(), flierPool = new Stack<RE4Target>();
    System.Action<RE4Target> onDied, onExpired;
    RE4Player player;
    float startTime, nextSpawn;
    int variant = 100;

    void Start()
    {
#if UNITY_2023_1_OR_NEWER
        player = FindAnyObjectByType<RE4Player>();
#else
        player = FindObjectOfType<RE4Player>();
#endif
        ZombieBuilder.Prewarm(); // now, while everything is loading, not when the first one shows up
        startTime = Time.time;
        nextSpawn = Time.time + 2f;
        onDied = _ => Kills++;
        onExpired = z => { bodies.Remove(z); (z.flier ? flierPool : walkerPool).Push(z); };
    }

    int MaxAlive => MaxZombies;
    // Bigger hordes fill up proportionally faster, so 500 doesn't take ten minutes to reach.
    float Interval => Mathf.Max(minInterval, startInterval * Mathf.Pow(0.9f, Wave - 1))
                      * Mathf.Min(1f, (float)DefaultMaxZombies / MaxAlive);

    void Update()
    {
        if (!player) return;
        for (int i = alive.Count - 1; i >= 0; i--)
            if (alive[i] == null || !alive[i].IsAlive) alive.RemoveAt(i);
        for (int i = bodies.Count - 1; i >= 0; i--)
            if (bodies[i] == null) bodies.RemoveAt(i);

        if (Time.time < nextSpawn || bodies.Count >= MaxAlive) return;
        nextSpawn = Time.time + Interval;
        if (FindSpawnPoint(out Vector3 pos)) Spawn(pos);
    }

    bool FindSpawnPoint(out Vector3 pos)
    {
        Vector3 center = player.transform.position;
        Vector3 look = player.Cam ? player.Cam.transform.forward : player.transform.forward;
        look.y = 0f;
        look.Normalize();

        for (int attempt = 0; attempt < 12; attempt++)
        {
            float ang = Random.Range(0f, 360f);
            Vector3 dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
            // First half of the attempts: only behind or beside the player, so they don't pop in on screen.
            if (attempt < 6 && Vector3.Dot(dir, look) > 0.3f) continue;

            Vector3 p = center + dir * Random.Range(minDistance, maxDistance);
            p.y = 180f; // from above the spire (a ray from inside a solid wouldn't see it)
            if (!Physics.Raycast(p, Vector3.down, out var hit, 200f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            if (hit.point.y > 0.5f) continue; // landed on a roof or a box: street level only
            if (hit.collider.GetComponent<TargetHitbox>()) continue;

            Vector3 feet = hit.point;
            if (RE4CityBlock.Built && !RE4CityBlock.InsideWalls(feet, 1f)) continue; // never outside the walls
            if (Physics.CheckCapsule(feet + Vector3.up * 0.5f, feet + Vector3.up * 1.6f, 0.4f, ~(1 << 2),
                                     QueryTriggerInteraction.Ignore))
                continue; // something in the way (or another zombie)

            pos = feet; // on the pavement, not sunk to road level
            return true;
        }
        pos = default;
        return false;
    }

    void Spawn(Vector3 pos)
    {
        Vector3 toPlayer = player.transform.position - pos;
        toPlayer.y = 0f;
        float yaw = Quaternion.LookRotation(toPlayer.sqrMagnitude > 0.01f ? toPlayer : Vector3.forward).eulerAngles.y;

        bool flier = RE4Target.FliersEnabled && Wave >= flierFromWave &&
            Random.value < Mathf.Min(flierChanceMax, flierChance + flierChancePerWave * (Wave - flierFromWave));
        bool sprinter = !flier && Wave >= sprinterFromWave &&
            Random.value < Mathf.Min(sprinterChanceMax, sprinterChance + sprinterChancePerWave * (Wave - sprinterFromWave));
        var pool = flier ? flierPool : walkerPool; // a pooled body keeps its wings (or lack of them)
        RE4Target z = null;
        while (pool.Count > 0 && !z) z = pool.Pop();
        if (z) z.ReviveAsZombie(pos, yaw, variant++, sprinter);
        else
        {
            z = RE4Target.CreateZombie(pos, yaw, variant++, sprinter, flier);
            z.huntsPlayer = true; // they know where you are
            z.Died += onDied;
            z.Expired = onExpired;
        }
        z.aggroRange = maxDistance + 30f;
        z.respawnOnDeath = false;
        z.respawnDelay = corpseTime;
        alive.Add(z);
        bodies.Add(z);
    }

    void OnGUI()
    {
        float s = RE4Hud.Scale, right = Screen.width - 44f * s, y = 34f * s;
        RE4Hud.Backing(new Rect(right - 260f * s, y - 40f * s, 350f * s, 150f * s), 0.45f);
        RE4Hud.Text(new Rect(right - 300f * s, y, 300f * s, 30f * s), $"WAVE {Wave}", 24f, RE4Hud.Bone, TextAnchor.UpperRight, true);
        RE4Hud.Text(new Rect(right - 300f * s, y + 32f * s, 300f * s, 22f * s), $"{Alive} / {MaxAlive} infected   ·   {Kills} killed", 15f, RE4Hud.Dim, TextAnchor.UpperRight);
    }
}
