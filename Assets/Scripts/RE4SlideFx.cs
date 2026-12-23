using UnityEngine;

/// <summary>
/// What sliding sounds and looks like (see <see cref="RE4Parkour"/>): the kick into it, a scrape that rises with speed
/// and belongs to whatever is underneath, and dust thrown up from your heels. Sliding down a wall gets the same, off the
/// wall. Added automatically by RE4Player.
/// </summary>
[RequireComponent(typeof(RE4Player))]
public class RE4SlideFx : MonoBehaviour
{
    const int Puffs = 14;
    static readonly Color[] dust =
    {
        new Color(0.62f, 0.60f, 0.56f, 0.42f),     // concrete
        new Color(0.70f, 0.74f, 0.80f, 0.12f),     // metal: next to nothing
        new Color(0.62f, 0.52f, 0.40f, 0.30f),     // wood
        new Color(0.60f, 0.54f, 0.45f, 0.50f),     // gravel
    };

    RE4Player player;
    AudioSource loop, shots;
    AudioClip[] scrape;
    Sfx.Bank scuff;
    Sfx.Surface surface;
    bool sliding;
    float nextPuff;

    Transform[] puffs;
    Material[] mats;
    Vector3[] drift;
    float[] born, size;
    Color[] tint;
    int next;

    void Awake()
    {
        player = GetComponent<RE4Player>();
        loop = gameObject.AddComponent<AudioSource>();
        shots = gameObject.AddComponent<AudioSource>();
        foreach (var a in new[] { loop, shots }) { a.playOnAwake = false; a.spatialBlend = 0f; a.priority = 22; }
        loop.loop = true;
        loop.volume = 0f;
        scuff = Sfx.SlideStart();
        scrape = new AudioClip[dust.Length];
        for (int i = 0; i < scrape.Length; i++) scrape[i] = Sfx.SlideLoop((Sfx.Surface)i);

        puffs = new Transform[Puffs];
        mats = new Material[Puffs];
        drift = new Vector3[Puffs];
        born = new float[Puffs];
        size = new float[Puffs];
        tint = new Color[Puffs];
        for (int i = 0; i < Puffs; i++)
        {
            mats[i] = RE4Surfaces.Glow(RE4Surfaces.Halo(), Color.clear);
            puffs[i] = Prims.Make(PrimitiveType.Quad, null, Vector3.zero, Vector3.one, mats[i], false).transform;
            puffs[i].name = "SlideDust";
            RE4Surfaces.NoShadows(puffs[i].GetComponent<Renderer>());
            puffs[i].gameObject.SetActive(false);
        }
    }

    void OnDestroy()
    {
        if (puffs == null) return;
        foreach (var p in puffs) if (p) Destroy(p.gameObject);
    }

    void LateUpdate()
    {
        if (RE4PauseMenu.IsPaused) { loop.Pause(); return; }
        var parkour = player.Parkour;
        bool wall = parkour && parkour.WallSliding;
        float speed = wall ? parkour.WallSlideFall : parkour ? parkour.SlideSpeed : 0f;
        bool now = wall || speed > 0f && player.IsGrounded;
        if (now)
        {
            Vector3 feet = transform.position;
            if (Physics.Raycast(feet + Vector3.up * 0.4f, wall ? -parkour.WallNormal : Vector3.down, out var h, 1f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                var on = Sfx.SurfaceOf(h.collider, h.point);
                if (on != surface || !loop.clip) { surface = on; loop.clip = scrape[(int)on]; loop.Play(); }
                if (!sliding) shots.PlayOneShot(scuff.Next(), Mathf.Lerp(0.6f, 1f, speed / 10f));
                if (Time.time >= nextPuff)
                {
                    nextPuff = Time.time + Mathf.Lerp(0.09f, 0.045f, speed / 12f) * (wall ? 2f : 1f);
                    if (wall) Puff(h.point, h.normal, Vector3.down * speed, speed);
                    else Puff(h.point + parkour.SlideDir * 0.9f, h.normal, parkour.SlideDir * speed, speed);
                }
            }
            if (!loop.isPlaying) loop.Play();
        }
        sliding = now;
        float want = now ? Mathf.InverseLerp(1.5f, 11f, speed) * 0.85f + (wall ? 0.35f : 0.15f) : 0f; // (slow, but right by your ear)
        loop.volume = Mathf.MoveTowards(loop.volume, want, Time.deltaTime * (now ? 8f : 5f));
        loop.pitch = Mathf.Lerp(0.78f, 1.28f, speed / 15f);
        if (loop.volume <= 0f && loop.isPlaying) loop.Stop();

        // Dust: swells, hangs, thins out
        Quaternion face = player.Cam.transform.rotation;
        for (int i = 0; i < Puffs; i++)
        {
            if (!puffs[i].gameObject.activeSelf) continue;
            float t = (Time.time - born[i]) / 0.7f;
            if (t >= 1f) { puffs[i].gameObject.SetActive(false); continue; }
            drift[i] *= Mathf.Exp(-2.5f * Time.deltaTime);
            puffs[i].position += drift[i] * Time.deltaTime;
            puffs[i].rotation = face;
            puffs[i].localScale = Vector3.one * (size[i] * (0.45f + 1.3f * Mathf.Sqrt(t)));
            var c = tint[i];
            c.a *= Mathf.Clamp01(t * 16f) * (1f - t) * (1f - t);
            mats[i].color = c;
        }
    }

    void Puff(Vector3 at, Vector3 normal, Vector3 along, float speed)
    {
        int i = next;
        next = (next + 1) % Puffs;
        Vector3 side = Vector3.Cross(normal, along.normalized) * Random.Range(-1f, 1f);
        puffs[i].position = at + side * 0.22f + normal * 0.06f;
        drift[i] = along * 0.85f + side * 1.6f + normal * Random.Range(0.4f, 1.1f);
        size[i] = Random.Range(0.35f, 0.7f) * Mathf.Lerp(0.7f, 1.3f, speed / 12f);
        born[i] = Time.time;
        // The dust only shows by the light on it: at night there's little of that
        var c = dust[(int)surface];
        c.a *= RE4TimeOfDay.Daytime ? 1f : 0.35f;
        tint[i] = c;
        mats[i].color = Color.clear;
        puffs[i].gameObject.SetActive(true);
    }
}
