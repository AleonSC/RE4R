using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Endless zombies, in two kinds:
/// - <b>Hordes</b>: a pack comes up together out of your sight, 26–46 m away, knows where you are and marches on you in step.
///   Sprinters in it break ranks and charge once they're close. Each wave brings bigger ones, sooner; wipe one out and the
///   next sets off after a short breather.
/// - <b>Stragglers</b>: loners scattered in a ring around you, 14–40 m out. They don't know you're there: they shuffle
///   about until they see or hear you. The ring moves with you.
/// Nobody ever pops up (or vanishes) in view. The "Max zombies" slider in the pause menu (1–500, saved) counts everyone,
/// corpses included: a quarter are stragglers (40 at most), the rest is for hordes.
///
/// Kept cheap: places are looked up in ZombieNav's grid rather than probed with physics; bodies are built ahead of time, one
/// at a time on quiet frames, and pooled; a horde comes up two a frame; anyone left far behind goes back to the pool
/// instead of trudging after you; and far-off ones think less often (RE4Target.StepEvery).
/// Shows alive / kills / wave in the top-right corner.
/// </summary>
public class RE4ZombieSpawner : MonoBehaviour
{
    public const int MaxZombiesLimit = 500, DefaultMaxZombies = 24;
    const string MaxZombiesKey = "RE4R.MaxZombies";
    static int maxZombies = -1;

    /// <summary>How many spawned zombies there may be at once. Set from the pause menu; saved to PlayerPrefs.</summary>
    public static int MaxZombies
    {
        get { if (maxZombies < 0) maxZombies = Mathf.Clamp(PlayerPrefs.GetInt(MaxZombiesKey, DefaultMaxZombies), 1, MaxZombiesLimit); return maxZombies; }
        set { maxZombies = Mathf.Clamp(value, 1, MaxZombiesLimit); PlayerPrefs.SetInt(MaxZombiesKey, maxZombies); }
    }

    [Header("Waves")]
    [Tooltip("Seconds per wave (hordes get bigger and closer together, and sprinters likelier, each wave).")]
    public float waveLength = 30f;
    [Tooltip("Sprinters start showing up on this wave...")]
    public int sprinterFromWave = 2;
    [Tooltip("...at this chance per spawn, rising each wave up to sprinterChanceMax.")]
    public float sprinterChance = 0.1f, sprinterChancePerWave = 0.05f, sprinterChanceMax = 0.35f;
    [Tooltip("Fliers start showing up on this wave, at this chance per spawn, rising each wave up to flierChanceMax.")]
    public int flierFromWave = 3;
    public float flierChance = 0.08f, flierChancePerWave = 0.04f, flierChanceMax = 0.25f;

    [Header("Hordes")]
    [Tooltip("How many come in a horde on wave 1, how many more each wave adds, and the most there can be. " +
             "These go with the default max zombies; a higher max brings bigger hordes, more often.")]
    public int hordeSize = 8;
    public int hordeGrowth = 2, hordeSizeMax = 40;
    [Tooltip("Seconds until the first horde, between hordes on wave 1, and between them at the least (10% less each wave).")]
    public float firstHorde = 5f;
    public float hordeInterval = 40f, hordeIntervalMin = 18f;
    [Tooltip("Down to a fifth of the last horde: the next one sets off this many seconds later, if it wasn't due sooner.")]
    public float breather = 8f;
    [Tooltip("How far off they gather, and how far they may have to walk from there.")]
    public float hordeMinDistance = 26f;
    public float hordeMaxDistance = 46f, hordeMaxWalk = 75f;
    [Tooltip("Metres between them, and their pace on the way (m/s) until they're close.")]
    public float packGap = 1.1f;
    public float packPace = 1.6f;

    [Header("Stragglers")]
    [Tooltip("This much of the max zombies are stragglers, up to stragglersMax.")]
    [Range(0f, 1f)] public float stragglerShare = 0.25f;
    public int stragglersMax = 40;
    [Tooltip("The ring around you that they're scattered over, and how far they keep from other zombies when they turn up.")]
    public float stragglerMinDistance = 14f;
    public float stragglerRadius = 40f, stragglerGap = 5f;
    [Tooltip("Seconds before a killed one is replaced. (One you left behind is replaced right away.)")]
    public float stragglerInterval = 3f;
    [Tooltip("How far they can see you.")]
    public float stragglerSight = 18f;

    [Header("Clearing up")]
    [Tooltip("How long a dead spawned zombie lies there before it's removed.")]
    public float corpseTime = 6f;
    [Tooltip("Further from you than this, and out of sight, they go back to the pool: hordes, and stragglers.")]
    public float hordeLeash = 75f;
    public float stragglerLeash = 55f;

    public int Alive => horde + stragglers;
    public int Kills { get; private set; }
    public int Wave => 1 + Mathf.FloorToInt((Time.time - startTime) / waveLength);

    const int SpawnsPerFrame = 2;          // a horde comes up over a few frames
    const int TriesPerFrame = 6;           // places looked at in a frame when one is wanted
    const int ClearsPerCensus = 5;         // left-behind ones checked and taken off at a time
    const float CensusEvery = 0.2f;
    const int Solid = ~(1 << 2);

    readonly List<RE4Target> bodies = new List<RE4Target>();   // everything spawned that's still in the scene (alive + corpses)
    readonly Stack<RE4Target> walkerPool = new Stack<RE4Target>(), flierPool = new Stack<RE4Target>();
    System.Action<RE4Target> onDied, onExpired;
    RE4Player player;
    float startTime, nextCensus;
    int variant = 100;

    int horde, stragglers;                 // alive, of each kind
    float nextHorde, hordeDueAt = -1f;     // when the next one is due; since when a place for it has been looked for
    int lastHorde;                         // how many the last one was
    bool thinned;                          // ...and there's next to nothing left of it
    readonly List<Vector3> pack = new List<Vector3>(); // where the horde that's coming up right now goes
    int packNext, toCome, wanted;
    float nextStraggler;
    bool scattered;                        // the first lot of stragglers is out

    // the view, for telling what's out of sight
    Vector3 eye, look;
    float cosView;
    int viewFrame = -1;

    void Start()
    {
#if UNITY_2023_1_OR_NEWER
        player = FindAnyObjectByType<RE4Player>();
#else
        player = FindObjectOfType<RE4Player>();
#endif
        onDied = z => { Kills++; if (z.huntsPlayer) horde--; else stragglers--; };
        onExpired = z => { bodies.Remove(z); (z.flier ? flierPool : walkerPool).Push(z); };
        startTime = Time.time;
        nextHorde = startTime + firstHorde;
        // Now, while everything is loading, not when the first ones show up
        ZombieBuilder.Prewarm();
        for (int n = Mathf.Min(MaxZombies, StragglerCount + HordeSize); n > 0; n--) walkerPool.Push(Build(false));
    }

    // ------------------------------------------------------------------ how many, how often

    int StragglerCount => Mathf.Min(stragglersMax, Mathf.RoundToInt(MaxZombies * stragglerShare));
    /// <summary>How much bigger than the defaults were made for.</summary>
    static float Crowd => (float)MaxZombies / DefaultMaxZombies;
    int HordeSize => Mathf.Clamp(Mathf.RoundToInt((hordeSize + hordeGrowth * (Wave - 1)) * Mathf.Sqrt(Crowd)), 1,
                                 Mathf.Max(1, Mathf.Min(hordeSizeMax, MaxZombies - StragglerCount)));
    // Bigger crowds fill up proportionally faster, so 500 doesn't take ten minutes to reach.
    float HordeInterval => Mathf.Max(3f, Mathf.Max(hordeIntervalMin, hordeInterval * Mathf.Pow(0.9f, Wave - 1)) / Mathf.Max(1f, Crowd));

    void Update()
    {
        if (!player || Time.deltaTime <= 0f) return;
        ZombieNav.Tick(player.transform.position); // (the ones far off don't call it every frame)
        float now = Time.time;
        if (now >= nextCensus) { nextCensus = now + CensusEvery; Census(now); }

        // One job a frame
        if (toCome > 0) ComeUp();
        else if (!ZombieNav.Ready || !HordeSetsOff(now) && !StragglerTurnsUp(now)) StockUp();
    }

    /// <summary>Who's left, and back to the pool with anyone who got left behind (or is over the max, if that went down).</summary>
    void Census(float now)
    {
        horde = stragglers = 0;
        int clears = ClearsPerCensus;
        Vector3 center = player.transform.position;
        for (int i = bodies.Count - 1; i >= 0; i--)
        {
            var z = bodies[i];
            if (!z) { bodies.RemoveAt(i); continue; }
            if (!z.IsAlive) continue;
            if (clears > 0)
            {
                Vector3 p = z.transform.position;
                float leash = z.huntsPlayer ? hordeLeash : stragglerLeash;
                if ((bodies.Count > MaxZombies || SqrFlat(p - center) > leash * leash) && clears-- > 0 && Hidden(p))
                {
                    if (!z.huntsPlayer) nextStraggler = now; // turns up ahead of you instead
                    z.Recycle();
                    continue;
                }
            }
            if (z.huntsPlayer) horde++; else stragglers++;
        }
        if (thinned || toCome > 0 || horde > lastHorde / 5) return;
        thinned = true;
        if (lastHorde > 0) nextHorde = Mathf.Min(nextHorde, now + breather);
    }

    /// <summary>Builds a body for later: that's the slow part, so it's done ahead, one on each frame with nothing else to do.</summary>
    void StockUp()
    {
        int want = Mathf.Min(HordeSize + 2, MaxZombies - bodies.Count);
        if (walkerPool.Count < want) walkerPool.Push(Build(false));
    }

    // ------------------------------------------------------------------ hordes

    /// <summary>If a horde is due, there's room for it and a place turned up: it starts coming up next frame.</summary>
    bool HordeSetsOff(float now)
    {
        if (now < nextHorde) return false;
        int size = HordeSize, room = MaxZombies - bodies.Count - Mathf.Max(0, StragglerCount - stragglers);
        if (room < Mathf.CeilToInt(size * 0.6f)) { hordeDueAt = -1f; return false; } // not in dribs and drabs: when there's room for a proper one
        if (hordeDueAt < 0f) hordeDueAt = now;
        size = Mathf.Min(size, room);
        if (!FindHordePlace(size, now - hordeDueAt > 2f)) return false; // (looks again next frame)

        hordeDueAt = -1f;
        packNext = 0;
        toCome = wanted = size;
        lastHorde = 0;
        thinned = false;
        nextHorde = now + HordeInterval;
        return true;
    }

    /// <summary>Somewhere out of sight with room for all of them, and not too long a walk from you (<paramref name="anyWalk"/>: however long).</summary>
    bool FindHordePlace(int size, bool anyWalk)
    {
        for (int i = 0; i < TriesPerFrame; i++)
        {
            if (!Somewhere(hordeMinDistance, hordeMaxDistance, out Vector3 at)) continue;
            if (!anyWalk && ZombieNav.PathDistance(at) > hordeMaxWalk) continue;
            if (!Hidden(at)) continue;
            // (some to spare, for the spots that turn out to be taken)
            ZombieNav.Gather(at, size + size / 2 + 2, packGap, pack);
            if (pack.Count < size) return false;
            for (int k = pack.Count - 1; k > 0; k -= Mathf.Max(1, pack.Count / 8))
                if (!Hidden(pack[k])) return false;
            return true;
        }
        return false;
    }

    /// <summary>The next few of the horde.</summary>
    void ComeUp()
    {
        for (int n = 0, tries = 0; n < SpawnsPerFrame && toCome > 0 && packNext < pack.Count && tries < TriesPerFrame; tries++)
        {
            Vector2 off = Random.insideUnitCircle * (packGap * 0.2f); // a crowd, not a parade
            Vector3 p = pack[packNext++] + new Vector3(off.x, 0f, off.y);
            if (!Hidden(p) || !Free(ref p)) continue;
            Spawn(p, true);
            n++;
            toCome--;
            lastHorde++;
        }
        if (packNext >= pack.Count || bodies.Count >= MaxZombies) toCome = 0;
        if (toCome == 0 && lastHorde * 2 < wanted) nextHorde = Time.time + 2f; // you turned round and saw the place: that's not a horde
    }

    // ------------------------------------------------------------------ stragglers

    /// <summary>If there should be more stragglers, and a place turned up: one more.</summary>
    bool StragglerTurnsUp(float now)
    {
        if (stragglers >= StragglerCount) { scattered = true; return false; }
        if (now < nextStraggler || bodies.Count >= MaxZombies) return false;
        for (int i = 0; i < TriesPerFrame; i++)
        {
            if (!Somewhere(stragglerMinDistance, stragglerRadius, out Vector3 p) || !Alone(p) || !Hidden(p) || !Free(ref p)) continue;
            Spawn(p, false);
            nextStraggler = scattered ? now + stragglerInterval / Mathf.Max(1f, Crowd) : now;
            return true;
        }
        return false;
    }

    bool Alone(Vector3 p)
    {
        for (int i = 0; i < bodies.Count; i++)
            if (bodies[i] && SqrFlat(bodies[i].transform.position - p) < stragglerGap * stragglerGap) return false;
        return true;
    }

    // ------------------------------------------------------------------ places

    /// <summary>A random spot this far from the player, if it happens to be on the open street.</summary>
    bool Somewhere(float min, float max, out Vector3 spot)
    {
        float a = Random.value * Mathf.PI * 2f, r = Mathf.Sqrt(Mathf.Lerp(min * min, max * max, Random.value)); // (evenly over the ring)
        return ZombieNav.StreetAt(player.transform.position + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), out spot);
    }

    /// <summary>Someone standing at p wouldn't be seen: behind you, or with something solid in between (at both shoulders, as a lamp post won't do, and at the feet, which show under an awning or a truck).</summary>
    bool Hidden(Vector3 p)
    {
        if (viewFrame != Time.frameCount)
        {
            viewFrame = Time.frameCount;
            var cam = player.Cam;
            var t = cam ? cam.transform : player.transform;
            eye = t.position;
            look = t.forward;
            float up = Mathf.Tan((cam ? cam.fieldOfView : 70f) * 0.5f * Mathf.Deg2Rad), wide = cam ? cam.aspect : 1.78f;
            cosView = Mathf.Cos(Mathf.Min(Mathf.Atan(up * Mathf.Sqrt(1f + wide * wide)) + 6f * Mathf.Deg2Rad, 1.5f)); // out to the corners of the screen, and a bit
        }
        Vector3 to = p + Vector3.up - eye;
        if (Vector3.Dot(to, look) < cosView * to.magnitude) return true;
        Vector3 side = Vector3.Cross(Vector3.up, to).normalized * 0.35f;
        return RE4Target.Occluded(eye, p + side + Vector3.up * 1.7f) && RE4Target.Occluded(eye, p - side + Vector3.up * 1.2f)
            && RE4Target.Occluded(eye, p + Vector3.up * 0.35f);
    }

    /// <summary>Nothing stands there that the grid doesn't know of (another zombie, the trader, something you built), nor hangs over it. Puts p on the ground.</summary>
    static bool Free(ref Vector3 p)
    {
        if (RE4CityBlock.Built && !RE4CityBlock.InsideWalls(p, 1f)) return false; // never outside the walls
        // from above the spire (a ray from inside a solid wouldn't see it)
        if (!Physics.Raycast(new Vector3(p.x, 180f, p.z), Vector3.down, out var hit, 200f, Solid, QueryTriggerInteraction.Ignore) || hit.point.y > 0.5f) return false;
        p = hit.point; // on the pavement, not sunk to road level
        return !Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.6f, 0.4f, Solid, QueryTriggerInteraction.Ignore);
    }

    static float SqrFlat(Vector3 v) => v.x * v.x + v.z * v.z;

    // ------------------------------------------------------------------ bodies

    /// <summary>A new body, put away until it's needed.</summary>
    RE4Target Build(bool flier)
    {
        var z = RE4Target.CreateZombie(Vector3.zero, 0f, variant, false, flier);
        z.Died += onDied;
        z.Expired = onExpired;
        z.gameObject.SetActive(false);
        return z;
    }

    void Spawn(Vector3 pos, bool inHorde)
    {
        int wave = Wave;
        bool flier = RE4Target.FliersEnabled && wave >= flierFromWave &&
            Random.value < Mathf.Min(flierChanceMax, flierChance + flierChancePerWave * (wave - flierFromWave));
        bool sprinter = !flier && wave >= sprinterFromWave &&
            Random.value < Mathf.Min(sprinterChanceMax, sprinterChance + sprinterChancePerWave * (wave - sprinterFromWave));
        var pool = flier ? flierPool : walkerPool; // a pooled body keeps its wings (or lack of them)
        RE4Target z = null;
        while (pool.Count > 0 && !z) z = pool.Pop();
        if (!z) z = Build(flier);

        z.huntsPlayer = inHorde; // they know where you are; a straggler has to find out
        z.packPace = inHorde ? packPace * Random.Range(0.95f, 1.05f) : 0f;
        z.aggroRange = inHorde ? hordeMaxDistance + 16f : stragglerSight;
        z.respawnOnDeath = false;
        z.respawnDelay = corpseTime;
        Vector3 toPlayer = player.transform.position - pos;
        z.ReviveAsZombie(pos, inHorde ? Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg : Random.Range(0f, 360f), variant++, sprinter);
        bodies.Add(z);
        if (inHorde) horde++; else stragglers++;
    }

    // ------------------------------------------------------------------ HUD

    string waveText, countText;
    int shownWave = -1, shownAlive = -1, shownMax = -1, shownKills = -1;

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        int wave = Wave;
        if (wave != shownWave) { shownWave = wave; waveText = $"WAVE {wave}"; } // (new strings only when something changed)
        if (Alive != shownAlive || MaxZombies != shownMax || Kills != shownKills)
        {
            shownAlive = Alive; shownMax = MaxZombies; shownKills = Kills;
            countText = $"{shownAlive} / {shownMax} infected   ·   {shownKills} killed";
        }
        float s = RE4Hud.Scale, right = Screen.width - 44f * s, y = 34f * s;
        RE4Hud.Backing(new Rect(right - 260f * s, y - 40f * s, 350f * s, 150f * s), 0.45f);
        RE4Hud.Text(new Rect(right - 300f * s, y, 300f * s, 30f * s), waveText, 24f, RE4Hud.Bone, TextAnchor.UpperRight, true);
        RE4Hud.Text(new Rect(right - 300f * s, y + 32f * s, 300f * s, 22f * s), countText, 15f, RE4Hud.Dim, TextAnchor.UpperRight);
    }
}
