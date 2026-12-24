using UnityEngine;

/// <summary>
/// The trader: a hooded man with a pack and a blue-flamed lantern who sells weapons, ammo and first aid and buys anything in your case.
/// Every <see cref="interval"/> seconds of play he turns up in another area of the city, picked at random, and stays
/// there until he moves on to the next. A marker shows where he is; press Interact (G) next to him to trade
/// (the case screen does the rest, see <see cref="RE4Inventory"/>). Shots and zombies leave him alone.
/// </summary>
public class RE4Trader : MonoBehaviour
{
    [Tooltip("Seconds between appearances. He stays until the next one is due.")]
    public float interval = 300f;
    [Tooltip("Never turns up closer to the player than this.")]
    public float minDistance = 20f;

    const float Reach = 2.6f, Room = 1.3f, LastMinute = 60f, NewsTime = 7f;

    static RE4Trader inst;

    /// <summary>Where he can turn up (plan coordinates, see RE4CityBlock.P): all of it at street level.</summary>
    static readonly (string name, float x, float s, float w, float d)[] Areas =
    {
        ("on Mill Lane", -8f, 9f, 14.5f, 72f),
        ("on the north street", 9f, -8f, 107f, 14.5f),
        ("on the east street", 118.5f, 9f, 14.5f, 72f),
        ("on Canal Road", 9f, 83.5f, 107f, 14.5f),
        ("in the plaza", 10f, 30f, 26f, 35f),
        ("in the market hall", 39f, 39f, 42f, 22f),
        ("in the service yard", 83f, 30f, 16f, 28f),
        ("at the construction site", 85f, 59f, 29f, 20f),
        ("on the north back street", -20f, -29f, 165f, 4.5f),
        ("on the east back street", 149.5f, -20f, 4.5f, 130f),
        ("on the south back street", -20f, 114.5f, 165f, 4.5f),
        ("on the west back street", -29f, -20f, 4.5f, 130f),
        ("at Kings Circus", -73f, -73f, 30f, 30f),
        ("by Harrow Crescent", 38f, -62f, 49f, 30f),
        ("at Needle Corner", 156f, -62f, 40f, 34f),
        ("on Lantern Wharf", 173f, -10f, 8f, 116f),
        ("by the gasworks", 160f, 126f, 48f, 38f),
        ("on Viaduct Row", 0f, 143f, 130f, 20f),
        ("in Beacon Park", -84f, 127f, 46f, 34f),
        ("in the market square", -74f, 27f, 27f, 30f),
        ("in the Old Lanes", -67f, 74f, 15f, 46f),
    };

    RE4Player player;
    Transform body, halo;
    Material haloMat;
    Light lantern;
    bool here;
    int area = -1;
    float nextMove, arrived;

    void Awake() => inst = this;
    void OnDestroy() { if (inst == this) inst = null; }

    void Start()
    {
#if UNITY_2023_1_OR_NEWER
        player = FindAnyObjectByType<RE4Player>();
#else
        player = FindObjectOfType<RE4Player>();
#endif
        body = RE4TraderBody.Build(transform, out lantern, out halo, out haloMat);
        gameObject.layer = 2; // shots pass through
        var c = gameObject.AddComponent<CapsuleCollider>();
        c.radius = 0.35f;
        c.height = 1.8f;
        c.center = new Vector3(0f, 0.9f, 0f);
        Show(false);
    }

    void Show(bool on)
    {
        here = on;
        body.gameObject.SetActive(on);
        GetComponent<Collider>().enabled = on;
    }

    void Update()
    {
        if (!player) return;
        ZombieNav.Tick(player.transform.position); // the walkable ground is scanned over the first second or two
        if (Time.time >= nextMove && FindSpot(out int to, out Vector3 at))
        {
            area = to;
            Vector3 d = player.transform.position - at;
            transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f));
            Show(true);
            arrived = Time.time;
            nextMove = Time.time + interval;
        }
        if (!here) return;

        Vector3 toP = player.transform.position - transform.position;
        toP.y = 0f;
        if (toP.sqrMagnitude > 0.01f && toP.sqrMagnitude < 15f * 15f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toP), 120f * Time.deltaTime);
    }

    void LateUpdate()
    {
        if (!here || !player) return;
        // The flame flickers, and flares up to swallow him just before he goes
        float flare = Mathf.Clamp01((Time.time - (nextMove - 0.6f)) / 0.6f);
        float k = 0.8f + 0.2f * Mathf.PerlinNoise(Time.time * 5f, 0.5f) + flare * 3f;
        lantern.intensity = RE4Surfaces.Lamp(1.5f) * k;
        halo.localScale = Vector3.one * (0.55f * k * (1f + flare));
        halo.rotation = player.Cam.transform.rotation;
        haloMat.color = new Color(0.35f, 0.55f, 1f, 0.5f + 0.5f * flare);
    }

    /// <summary>
    /// A free spot in some other area than the last one: flat street-level ground that can be walked to, with room
    /// to stand round him. False if this area has none right now: the next frame tries another.
    /// </summary>
    bool FindSpot(out int to, out Vector3 at)
    {
        at = default;
        to = Random.Range(0, area < 0 ? Areas.Length : Areas.Length - 1);
        if (area >= 0 && to >= area) to++;
        if (!ZombieNav.Ready) return false;
        var a = Areas[to];
        for (int i = 0; i < 40; i++)
        {
            // From under the market hall's roof, the pipe bridge and the like
            Vector3 p = RE4CityBlock.P(a.x + Random.value * a.w, a.s + Random.value * a.d, 2.4f);
            if (!Physics.Raycast(p, Vector3.down, out var hit, 3f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            if (hit.point.y > 0.3f || hit.normal.y < 0.98f || !ZombieNav.OnStreets(hit.point)) continue;
            if ((hit.point - player.transform.position).sqrMagnitude < minDistance * minDistance) continue;
            if (Physics.CheckCapsule(hit.point + Vector3.up * 0.85f, hit.point + Vector3.up * 1.5f, 0.75f, ~(1 << 2),
                                     QueryTriggerInteraction.Ignore)) continue;
            at = hit.point;
            return true;
        }
        return false;
    }

    /// <summary>True if the player is next to him and facing him.</summary>
    public static bool InReach(Vector3 feet, Vector3 forward)
    {
        if (!inst || !inst.here) return false;
        Vector3 d = inst.transform.position - feet;
        if (Mathf.Abs(d.y) > 1.8f) return false;
        d.y = forward.y = 0f;
        return d.sqrMagnitude < Reach * Reach && Vector3.Dot(d.normalized, forward.normalized) > 0.4f;
    }

    /// <summary>Push that keeps zombies from walking through him.</summary>
    public static Vector3 KeepOff(Vector3 p)
    {
        if (!inst || !inst.here) return Vector3.zero;
        Vector3 d = p - inst.transform.position;
        if (Mathf.Abs(d.y) > 2f) return Vector3.zero;
        d.y = 0f;
        float m = d.magnitude;
        return m < Room && m > 1e-3f ? d / m * (Room - m) : Vector3.zero;
    }

    // ------------------------------------------------------------------ HUD

    void OnGUI()
    {
        if (!here || !player || player.BuildMode || RE4PauseMenu.IsPaused || RE4Inventory.IsOpen) return;
        float s = RE4Hud.Scale;

        float news = arrived + NewsTime - Time.time;
        if (news > 0f)
        {
            var c = RE4Hud.Bone;
            c.a = Mathf.Clamp01(news);
            RE4Hud.Text(new Rect(0f, 96f * s, Screen.width, 34f * s), $"The trader is {Areas[area].name}", 24f, c, TextAnchor.UpperCenter, true);
        }

        // Marker over his head, or at the edge of the screen on the side he's on
        float dist = Vector3.Distance(player.transform.position, transform.position);
        if (player.IsAiming || dist < 5f) return;
        Vector3 at = player.Cam.WorldToScreenPoint(transform.position + Vector3.up * 2.3f);
        float x = at.x, y = Screen.height - at.y;
        if (at.z < 0f) { x = Screen.width - x; y = Screen.height; } // behind you
        x = Mathf.Clamp(x, 90f * s, Screen.width - 90f * s);
        y = Mathf.Clamp(y, 190f * s, Screen.height - 230f * s);
        float left = Mathf.Max(0f, nextMove - Time.time);
        string far = $"{Mathf.RoundToInt(dist)} m";
        if (left < LastMinute) far += $"  ·  leaves in {Mathf.CeilToInt(left)} s";
        RE4Hud.Text(new Rect(x - 100f * s, y - 40f * s, 200f * s, 20f * s), "TRADER", 15f, RE4Hud.Amber, TextAnchor.LowerCenter, true);
        RE4Hud.Text(new Rect(x - 100f * s, y - 20f * s, 200f * s, 18f * s), far, 14f, RE4Hud.Dim, TextAnchor.UpperCenter);
    }
}
