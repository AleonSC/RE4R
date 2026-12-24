using UnityEngine;

/// <summary>
/// The world's background sound, built around the listener:
/// - a looping wind bed whose level drifts in gusts and grows with height (rooftops are windy);
/// - crickets at night (fading as you climb away from the ground);
/// - wind rushing past your ears when moving fast (grapple swings, falls, glides);
/// - now and then a far-off event, placed in a random direction: gunfire, a slamming door, a siren,
///   collapsing debris, an owl at night; birds and crows by day.
/// Indoors (a roof overhead) the outside is muffled. Day/night follows <see cref="RE4TimeOfDay"/>.
/// </summary>
public class RE4Ambience : MonoBehaviour
{
    public float windVolume = 1f, cricketVolume = 1f, rushVolume = 1f, eventVolume = 1f;
    public Vector2 eventInterval = new Vector2(9f, 22f);

    AudioSource windDay, windNight, crickets, rush, events;
    AudioLowPassFilter[] muffles;
    AudioClip[][] nightEvents, dayEvents;
    CharacterController cc;
    RE4Parkour parkour;
    float nextEvent, dayBlend = -1f, indoor, gustSeed;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        parkour = GetComponent<RE4Parkour>();
        windDay = Bed("WindDay", Sfx.Wind(true));
        windNight = Bed("WindNight", Sfx.Wind(false));
        crickets = Bed("Crickets", Sfx.Crickets());
        rush = Bed("WindRush", Sfx.WindRush());
        muffles = new[] { windDay.GetComponent<AudioLowPassFilter>(), windNight.GetComponent<AudioLowPassFilter>(),
                          crickets.GetComponent<AudioLowPassFilter>() };

        System.Func<Sfx.Distant, AudioClip[]> two = k => new[] { Sfx.DistantEvent(k, 0), Sfx.DistantEvent(k, 1) };
        nightEvents = new[] { two(Sfx.Distant.Gunshot), two(Sfx.Distant.Bang), two(Sfx.Distant.Siren), two(Sfx.Distant.Debris), two(Sfx.Distant.Owl) };
        dayEvents = new[] { two(Sfx.Distant.Birds), two(Sfx.Distant.Birds), two(Sfx.Distant.Crow), two(Sfx.Distant.Bang), two(Sfx.Distant.Gunshot) };

        var ev = new GameObject("AmbientEvent");
        ev.transform.SetParent(transform, false);
        events = ev.AddComponent<AudioSource>();
        events.playOnAwake = false;
        events.spatialBlend = 0.8f;             // mostly 2D: it's already distant, the 3D part only gives direction
        events.rolloffMode = AudioRolloffMode.Linear;
        events.minDistance = 500f; events.maxDistance = 1000f; // no distance attenuation
        events.dopplerLevel = 0f;
        events.priority = 160;
        muffles = new[] { muffles[0], muffles[1], muffles[2], ev.AddComponent<AudioLowPassFilter>() };

        gustSeed = Random.value * 100f;
        nextEvent = Time.time + Random.Range(4f, 10f);
    }

    AudioSource Bed(string name, AudioClip clip)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.priority = 200;
        s.volume = 0f;
        s.time = Random.Range(0f, clip.length * 0.9f);
        s.Play();
        go.AddComponent<AudioLowPassFilter>().cutoffFrequency = 22000f;
        return s;
    }

    static bool Roof(Vector3 p) =>
        Physics.Raycast(p + Vector3.up * 2f, Vector3.up, 12f, ~(1 << 2), QueryTriggerInteraction.Ignore);

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        Vector3 pos = transform.position;

        // Day / night crossfade (the toggle lives in the pause menu)
        float dayTarget = RE4TimeOfDay.Daytime ? 1f : 0f;
        dayBlend = dayBlend < 0f ? dayTarget : Mathf.MoveTowards(dayBlend, dayTarget, dt / 2f);

        // Indoors: something solid not far overhead muffles the outside
        bool roofed = Roof(pos) && Roof(pos + transform.right * 1.5f) && Roof(pos - transform.right * 1.5f); // not just under a lamp
        indoor = Mathf.MoveTowards(indoor, roofed ? 1f : 0f, dt * 1.5f);
        float cutoff = Mathf.Lerp(22000f, 700f, indoor);
        foreach (var m in muffles) m.cutoffFrequency = cutoff;
        float inside = Mathf.Lerp(1f, 0.45f, indoor);

        // Wind: gusting level, stronger up high
        float height = Mathf.InverseLerp(3f, 30f, pos.y);
        float gust = 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 0.07f, gustSeed);
        float wind = windVolume * gust * Mathf.Lerp(1f, 2.2f, height) * inside;
        windDay.volume = wind * dayBlend;
        windNight.volume = wind * (1f - dayBlend);
        crickets.volume = cricketVolume * (1f - dayBlend) * Mathf.Lerp(1f, 0.3f, height) * inside;

        // Speed rush
        float speed = cc && cc.enabled ? cc.velocity.magnitude : 0f;
        bool gliding = parkour && parkour.State == RE4Parkour.Move.Gliding; // nothing but wind up there: you hear it sooner
        float r = Mathf.Clamp01(gliding ? (speed - 3f) / 15f : (speed - 7f) / 15f);
        rush.volume = Mathf.MoveTowards(rush.volume, rushVolume * r * r * 1.2f, dt * 3f);
        rush.pitch = Mathf.Lerp(0.85f, 1.35f, r);

        // Distant events
        if (Time.time >= nextEvent)
        {
            nextEvent = Time.time + Random.Range(eventInterval.x, eventInterval.y);
            var set = Random.value < dayBlend ? dayEvents : nightEvents;
            var pick = set[Random.Range(0, set.Length)];
            Vector2 dir = Random.insideUnitCircle.normalized;
            events.transform.position = pos + new Vector3(dir.x, 0.2f, dir.y) * 60f;
            events.volume = eventVolume * Random.Range(0.6f, 1f) * Mathf.Lerp(1f, 0.6f, indoor);
            events.PlayOneShot(pick[Random.Range(0, pick.Length)]);
        }
    }
}
