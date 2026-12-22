using UnityEngine;

/// <summary>
/// Keeps a street lamp's halo facing the camera, and makes a failing lamp stutter: long steady spells,
/// then a burst of flicker (light, haze cone, halo and hum together).
/// </summary>
public class RE4LampLife : MonoBehaviour
{
    public Renderer cone, halo;
    public bool dying;

    Light lamp;
    AudioSource hum;
    float full, volume, nextBurst, burstEnd, nextFlip;
    bool lit = true;

    void Start()
    {
        lamp = GetComponent<Light>();
        hum = GetComponent<AudioSource>();
        full = lamp.intensity;
        if (hum) volume = hum.volume;
        nextBurst = Time.time + Random.Range(1f, 6f);
    }

    void LateUpdate()
    {
        bool day = RE4TimeOfDay.Daytime;          // street lamps go off at daybreak
        if (lamp.enabled == day)
        {
            lamp.enabled = !day;
            if (hum) hum.mute = day;
        }
        if (day) return;
        var cam = Camera.main;
        if (halo && cam) halo.transform.rotation = cam.transform.rotation;
        if (!dying) return;

        float now = Time.time;
        if (now >= nextBurst)
        {
            burstEnd = now + Random.Range(0.4f, 1.6f);
            nextBurst = burstEnd + Random.Range(3f, 11f);
        }
        if (now < burstEnd)
        {
            if (now < nextFlip) return;
            nextFlip = now + Random.Range(0.03f, 0.14f);
            Set(!lit);
        }
        else if (!lit) Set(true);
    }

    void Set(bool on)
    {
        lit = on;
        lamp.intensity = on ? full : full * 0.06f;
        if (cone) cone.enabled = on;
        if (halo) halo.enabled = on;
        if (hum) hum.volume = on ? volume : volume * 0.2f;
    }
}
