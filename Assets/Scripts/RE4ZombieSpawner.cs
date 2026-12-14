using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Endless zombie spawner. Keeps a horde coming at the player forever:
/// zombies appear on open ground 18–32 m away, preferably behind or beside you, and head straight for you.
/// The max alive is set by the "Max zombies" slider in the pause menu (1–500, saved); spawn rate ramps up over time. Spawned bodies are cleared a few seconds after death.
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
    RE4Player player;
    float startTime, nextSpawn;
    int variant = 100;
    GUIStyle style;

    void Start()
    {
#if UNITY_2023_1_OR_NEWER
        player = FindAnyObjectByType<RE4Player>();
#else
        player = FindObjectOfType<RE4Player>();
#endif
        startTime = Time.time;
        nextSpawn = Time.time + 2f;
    }

    int MaxAlive => MaxZombies;
    // Bigger hordes fill up proportionally faster, so 500 doesn't take ten minutes to reach.
    float Interval => Mathf.Max(minInterval, startInterval * Mathf.Pow(0.9f, Wave - 1))
                      * Mathf.Min(1f, (float)DefaultMaxZombies / MaxAlive);

    void Update()
    {
        if (!player) return;
        alive.RemoveAll(z => z == null || !z.IsAlive);

        if (Time.time < nextSpawn || alive.Count >= MaxAlive) return;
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
            p.y = 40f;
            if (!Physics.Raycast(p, Vector3.down, out var hit, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            if (hit.point.y > 0.5f) continue; // landed on a roof or a box: street level only
            if (hit.collider.GetComponent<TargetHitbox>()) continue;

            Vector3 feet = hit.point;
            if (RE4CityBlock.Built && !RE4CityBlock.InsideWalls(feet, 1f)) continue; // never outside the walls
            if (Physics.CheckCapsule(feet + Vector3.up * 0.5f, feet + Vector3.up * 1.6f, 0.4f, ~(1 << 2),
                                     QueryTriggerInteraction.Ignore))
                continue; // something in the way (or another zombie)

            pos = new Vector3(feet.x, 0f, feet.z);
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

        bool flier = Wave >= flierFromWave &&
            Random.value < Mathf.Min(flierChanceMax, flierChance + flierChancePerWave * (Wave - flierFromWave));
        bool sprinter = !flier && Wave >= sprinterFromWave &&
            Random.value < Mathf.Min(sprinterChanceMax, sprinterChance + sprinterChancePerWave * (Wave - sprinterFromWave));
        var z = RE4Target.CreateZombie(pos, yaw, variant++, sprinter, flier);
        z.aggroRange = maxDistance + 30f;
        z.huntsPlayer = true; // they know where you are
        z.respawnOnDeath = false;
        z.respawnDelay = corpseTime;
        z.Died += _ => Kills++;
        alive.Add(z);
    }

    void OnGUI()
    {
        if (style == null)
            style = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
        GUI.color = new Color(1f, 1f, 1f, 0.85f);
        GUI.Label(new Rect(Screen.width - 320f, 14f, 300f, 60f),
                  $"WAVE {Wave}   ·   ZOMBIES {Alive}/{MaxAlive}\nKILLS {Kills}", style);
        GUI.color = Color.white;
    }
}
