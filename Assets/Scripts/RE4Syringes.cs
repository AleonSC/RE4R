using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Upgrade syringes: glowing pickups scattered at street level around the map. Walk into one to inject it and
/// permanently boost one stat (each type stacks up to <see cref="MaxLevel"/>). Colour shows the type.
/// Keeps <see cref="maxActive"/> on the map; a new one appears somewhere else a while after each pickup.
/// Added to the player by <see cref="RE4DemoBootstrap"/>.
/// </summary>
public class RE4Syringes : MonoBehaviour
{
    public enum Kind { MoveSpeed, ReloadSpeed, FireRate, MaxHealth, MagSize, SteadyAim }

    public const int MaxLevel = 5;
    public int maxActive = 8;
    public float respawnDelay = 25f;
    public float minPlayerDistance = 15f;
    public float minSpacing = 12f;
    public float pickupRadius = 1.2f;

    static readonly string[] Names = { "MOVE SPEED", "RELOAD SPEED", "FIRE RATE", "MAX HEALTH", "MAGAZINE SIZE", "STEADY AIM" };
    static readonly string[] Bonus = { "+8%", "+10%", "+8%", "+15 HP", "+20%", "+15%" };
    static readonly Color[] Colors =
    {
        new Color(0.2f, 0.9f, 1f),    // move: cyan
        new Color(1f, 0.85f, 0.15f),  // reload: yellow
        new Color(1f, 0.4f, 0.1f),    // fire rate: orange
        new Color(1f, 0.15f, 0.2f),   // health: red
        new Color(0.3f, 1f, 0.35f),   // mag: green
        new Color(0.75f, 0.35f, 1f),  // aim: purple
    };

    class Pickup { public GameObject go; public Transform body; public Kind kind; public float phase; }

    readonly List<Pickup> active = new List<Pickup>();
    readonly int[] levels = new int[6];
    readonly List<float> pending = new List<float>();   // respawn times
    RE4Player player;
    AudioSource src;
    AudioClip injectSfx;
    string toast;
    Color toastColor;
    float toastUntil;
    GUIStyle toastStyle, listStyle;
    static Material glass, steel;

    public int Level(Kind k) => levels[(int)k];

    void Start()
    {
        player = GetComponent<RE4Player>();
        src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        injectSfx = MakeSfx();
        for (int i = 0; i < maxActive; i++) TrySpawn();
    }

    void Update()
    {
        if (!player) return;
        Vector3 pp = player.transform.position + Vector3.up * 0.9f;

        for (int i = active.Count - 1; i >= 0; i--)
        {
            var p = active[i];
            float t = Time.time + p.phase;
            p.body.localPosition = Vector3.up * (0.9f + Mathf.Sin(t * 2f) * 0.1f);
            p.body.localRotation = Quaternion.Euler(0f, t * 90f, 35f);

            if ((p.go.transform.position + Vector3.up * 0.9f - pp).sqrMagnitude < pickupRadius * pickupRadius)
            {
                Collect(p.kind);
                Destroy(p.go);
                active.RemoveAt(i);
                pending.Add(Time.time + respawnDelay);
            }
        }

        for (int i = pending.Count - 1; i >= 0; i--)
            if (Time.time >= pending[i] && TrySpawn()) pending.RemoveAt(i);
    }

    // ------------------------------------------------------------------ Effects

    void Collect(Kind k)
    {
        int i = (int)k;
        src.PlayOneShot(injectSfx);
        if (levels[i] >= MaxLevel)
        {
            if (player.Health < player.maxHealth) player.Heal(25);
            ShowToast($"{Names[i]} MAXED  ·  +25 HP", Colors[i]);
            return;
        }
        levels[i]++;
        Apply(k);
        ShowToast($"{Names[i]} {Bonus[i]}  (LV {levels[i]}/{MaxLevel})", Colors[i]);
    }

    void Apply(Kind k)
    {
        var guns = player.Cam.GetComponentsInChildren<RE4Gun>(true);
        switch (k)
        {
            case Kind.MoveSpeed:
                player.walkSpeed *= 1.08f; player.runSpeed *= 1.08f; player.aimMoveSpeed *= 1.08f;
                break;
            case Kind.ReloadSpeed:
                foreach (var g in guns) g.reloadTime /= 1.1f;
                break;
            case Kind.FireRate:
                foreach (var g in guns) g.fireInterval /= 1.08f;
                break;
            case Kind.MaxHealth:
                player.AddMaxHealth(15);
                break;
            case Kind.MagSize:
                foreach (var g in guns)
                    if (g.kind != RE4Gun.Kind.BoltThrower)   // single-shot: nothing to grow
                        g.magazineSize += Mathf.Max(1, Mathf.RoundToInt(g.magazineSize * 0.2f));
                break;
            case Kind.SteadyAim:
                foreach (var g in guns) { g.focusRate *= 1.15f; g.maxSpread *= 0.93f; g.moveSpreadPenalty *= 0.9f; }
                break;
        }
    }

    void ShowToast(string text, Color c)
    {
        toast = text;
        toastColor = c;
        toastUntil = Time.time + 2.5f;
    }

    // ------------------------------------------------------------------ Spawning

    bool TrySpawn()
    {
        if (active.Count >= maxActive) return false;
        Vector3 o = RE4CityBlock.Origin;
        float m = RE4CityBlock.WallMargin - 2f;
        for (int attempt = 0; attempt < 30; attempt++)
        {
            var p = new Vector3(Random.Range(o.x - m, o.x + RE4CityBlock.Width + m), 40f,
                                Random.Range(o.z - RE4CityBlock.Depth - m, o.z + m));
            if (!Physics.Raycast(p, Vector3.down, out var hit, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
            if (hit.point.y > 0.5f || hit.normal.y < 0.9f) continue;   // street level, flat ground only
            if (hit.collider.GetComponent<TargetHitbox>()) continue;
            Vector3 feet = hit.point;
            if (RE4CityBlock.Built && !RE4CityBlock.InsideWalls(feet, 2f)) continue;
            if (player && (feet - player.transform.position).sqrMagnitude < minPlayerDistance * minPlayerDistance) continue;
            if (Physics.CheckCapsule(feet + Vector3.up * 0.5f, feet + Vector3.up * 1.6f, 0.5f, ~(1 << 2),
                                     QueryTriggerInteraction.Ignore)) continue;
            bool crowded = false;
            foreach (var a in active)
                if ((a.go.transform.position - feet).sqrMagnitude < minSpacing * minSpacing) { crowded = true; break; }
            if (crowded) continue;

            active.Add(Build(feet, (Kind)Random.Range(0, Colors.Length)));
            return true;
        }
        return false;
    }

    Pickup Build(Vector3 pos, Kind k)
    {
        if (glass == null)
        {
            glass = Prims.Unlit(new Color(0.9f, 0.95f, 1f, 0.35f));
            steel = Prims.Lit(new Color(0.75f, 0.75f, 0.78f));
        }
        Color c = Colors[(int)k];
        var liquid = Prims.Unlit(c);

        var go = new GameObject("Syringe " + Names[(int)k]);
        go.transform.position = pos;
        var body = new GameObject("Body").transform;
        body.SetParent(go.transform, false);

        // Barrel (glass) with glowing fluid inside, plunger, finger flange, needle hub and needle. ~0.4 m long.
        Prims.Make(PrimitiveType.Cylinder, body, Vector3.zero, new Vector3(0.075f, 0.13f, 0.075f), glass, false);
        Prims.Make(PrimitiveType.Cylinder, body, new Vector3(0f, -0.03f, 0f), new Vector3(0.06f, 0.095f, 0.06f), liquid, false);
        Prims.Make(PrimitiveType.Cylinder, body, new Vector3(0f, 0.15f, 0f), new Vector3(0.1f, 0.008f, 0.03f), steel, false);
        Prims.Make(PrimitiveType.Cylinder, body, new Vector3(0f, 0.19f, 0f), new Vector3(0.015f, 0.05f, 0.015f), steel, false);
        Prims.Make(PrimitiveType.Cylinder, body, new Vector3(0f, 0.245f, 0f), new Vector3(0.06f, 0.006f, 0.06f), steel, false);
        Prims.Make(PrimitiveType.Cylinder, body, new Vector3(0f, -0.15f, 0f), new Vector3(0.03f, 0.02f, 0.03f), steel, false);
        Prims.Make(PrimitiveType.Cylinder, body, new Vector3(0f, -0.23f, 0f), new Vector3(0.006f, 0.07f, 0.006f), steel, false);

        // Glow so it reads in the dark, and a faint ring on the ground
        var l = new GameObject("Glow").AddComponent<Light>();
        l.transform.SetParent(body, false);
        l.type = LightType.Point;
        l.color = c;
        l.range = 3f;
        l.intensity = 1.6f;
        l.shadows = LightShadows.None;
        var ring = Prims.Unlit(new Color(c.r, c.g, c.b, 0.25f));
        Prims.Make(PrimitiveType.Cylinder, go.transform, new Vector3(0f, 0.03f, 0f), new Vector3(1.2f, 0.005f, 1.2f), ring, false);

        return new Pickup { go = go, body = body, kind = k, phase = Random.value * 10f };
    }

    // ------------------------------------------------------------------ Sound & HUD

    static AudioClip MakeSfx()
    {
        // Short hiss (the injection) + a rising two-note chime
        var r = new System.Random(77);
        var d = Sfx.New(0.7f);
        Sfx.Noise(d, r, 0f, 9f, 0.25f, 2500f, 9000f, 0.002f);
        const int rate = Sfx.Rate;
        void Tone(float start, float hz, float gain)
        {
            int s0 = Mathf.RoundToInt(start * rate);
            for (int i = s0; i < d.Length; i++)
            {
                float t = (i - s0) / (float)rate;
                d[i] += Mathf.Sin(2f * Mathf.PI * hz * t) * gain * Mathf.Exp(-t * 6f) * Mathf.Clamp01(t * 200f);
            }
        }
        Tone(0.08f, 880f, 0.5f);
        Tone(0.18f, 1320f, 0.5f);
        Sfx.Reverb(d, 0.6f, 0.2f);
        return Sfx.Finish("SyringeInject", d, Sfx.Level.Ui);
    }

    void OnGUI()
    {
        if (toastStyle == null)
        {
            toastStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            listStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
        }

        float tl = toastUntil - Time.time;
        if (tl > 0f)
        {
            Color c = toastColor;
            c.a = Mathf.Clamp01(tl * 2f);
            GUI.color = c;
            GUI.Label(new Rect(0f, Screen.height * 0.25f, Screen.width, 40f), toast, toastStyle);
        }

        // Upgrade levels, stacked above the health bar
        float y = Screen.height - 76f;
        for (int i = levels.Length - 1; i >= 0; i--)
        {
            if (levels[i] == 0) continue;
            GUI.color = Colors[i];
            GUI.Label(new Rect(20f, y, 300f, 20f), $"{Names[i]}  {new string('|', levels[i])}", listStyle);
            y -= 18f;
        }
        GUI.color = Color.white;
    }
}
