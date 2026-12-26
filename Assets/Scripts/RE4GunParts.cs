using UnityEngine;

/// <summary>
/// The Blender guns (<see cref="RE4Models"/>): put together from their parts, and what moves on them when they're fired
/// and loaded. Without the files a gun is the boxes its Build...Model lays out, where only pump and string move.
/// </summary>
public partial class RE4Gun
{
    string made;                                                // the model it's built from, or null
    Transform slide, hammer, trigger, cylinder, charger, bolt, crank, stringLoose;
    Transform seated;                                           // the magazine in the gun, while your hand hasn't got it
    Vector3 slideRest, chargerRest, boltRest, cylinderRest;
    int fired;                                                  // shots so far: the cylinder has turned that often
    bool emptied;                                               // this reload began with nothing in the gun

    /// <summary>Builds the gun from the model of this name. False: there isn't one, so use boxes.</summary>
    bool FromModel(string name)
    {
        var parts = RE4Models.Parts(name);
        if (parts == null) return false;
        made = name;
        foreach (var p in parts)
        {
            var t = RE4Models.Make(p, RE4Models.Look(name), model);
            switch (p.name)
            {
                case "Slide": slide = t; slideRest = p.at; break;
                case "Charger": charger = t; chargerRest = p.at; break;
                case "Bolt": bolt = t; boltRest = p.at; break;
                case "Cylinder": cylinder = t; cylinderRest = p.at; break;
                case "Hammer": hammer = t; break;
                case "Trigger": trigger = t; break;
                case "Crank": crank = t; break;
                case "Pump": pump = t; pumpRest = p.at; break;
                case "StringCocked": bowString = t; stringCocked = p.at; break;
                case "StringLoose": stringLoose = t; t.gameObject.SetActive(false); break;
                case "Magazine":
                    // Another one like it goes in the left hand. (The rifle that's loaded by clip has none of its own to show.)
                    seated = t;
                    Loading("Magazine", p.at);
                    RE4Models.Make(p, RE4Models.Look(name), loading).localPosition = Vector3.zero;
                    if (kind == Kind.Sniper) { seated.gameObject.SetActive(false); seated = null; }
                    break;
            }
        }
        return true;
    }

    Transform Spot(string name, string mark, Vector3 at)
    {
        var t = new GameObject(name).transform;
        t.SetParent(model, false);
        t.localPosition = made != null ? RE4Models.Mark(made, mark, at) : at;
        return t;
    }

    /// <summary>Nothing comes out of it before the new rounds go in: clip, speed loader.</summary>
    bool OnlyIn => made != null && !seated;

    static float Ramp(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
    /// <summary>0 at a, up to 1 between b and c, 0 again at d.</summary>
    static float Hump(float a, float b, float c, float d, float x) => Ramp(a, b, x) * (1f - Ramp(c, d, x));

    /// <summary>Everything that moves on the gun itself, from when it last fired and how far a reload has got.</summary>
    void MoveParts()
    {
        if (made == null) return;
        float since = Time.time - lastShot, p = IsReloading ? Mathf.Clamp01((Time.time - reloadStart) / reloadTime) : 1f;
        if (trigger) trigger.localRotation = Quaternion.Euler(15f * rightGrip.pull, 0f, 0f);
        if (seated) seated.gameObject.SetActive(!loading.gameObject.activeSelf);

        if (slide)
        {
            // Back and forward again with the shot; it stays back on the last one until there's a new magazine in
            float back = Hump(0f, 0.025f, 0.035f, 0.10f, since);
            if (Ammo == 0 || IsReloading && emptied) back = Mathf.Max(Ramp(0f, 0.025f, since) * (IsReloading ? 1f - Ramp(0.74f, 0.77f, p) : 1f), 0f);
            slide.localPosition = slideRest + new Vector3(0f, 0f, -0.034f * back);
            hammer.localRotation = Quaternion.Euler(-38f * back, 0f, 0f);
        }
        if (cylinder)
        {
            // The next chamber comes round as the hammer goes back; to load, it swings out to the left
            float next = Ramp(0.18f, 0.36f, since), open = IsReloading ? Hump(0.04f, 0.16f, 0.78f, 0.90f, p) : 0f;
            hammer.localRotation = Quaternion.Euler(-34f * Hump(0.18f, 0.36f, 0.42f, 0.52f, since), 0f, 0f);
            var crane = Quaternion.Euler(0f, 0f, 85f * open);
            Vector3 hinge = cylinderRest + new Vector3(-0.010f, -0.030f, 0f);
            cylinder.localPosition = hinge + crane * (cylinderRest - hinge);
            cylinder.localRotation = crane * Quaternion.Euler(0f, 0f, -60f * ((fired + 5 + next) % 6f));
        }
        if (bolt)
        {
            // Up, back, forward, down, and the hand that does it. (Its sound is played at 0.35 of the way to the next shot)
            float k = since / fireInterval, up = Hump(0.33f, 0.41f, 0.70f, 0.78f, k), back = Hump(0.41f, 0.51f, 0.58f, 0.69f, k);
            if (IsReloading) { up = Mathf.Max(up, Hump(0.02f, 0.08f, 0.88f, 0.96f, p)); back = Mathf.Max(back, Hump(0.08f, 0.15f, 0.80f, 0.88f, p)); }
            bolt.localRotation = Quaternion.Euler(0f, 0f, 62f * up);
            bolt.localPosition = boltRest + new Vector3(0f, 0f, -0.075f * back);
            Vector3 knob = bolt.localPosition + bolt.localRotation * new Vector3(0.049f, -0.042f, -0.045f);
            float with = IsReloading ? 0f : Hump(0.20f, 0.32f, 0.78f, 0.94f, k);
            rightGrip.away = (knob - new Vector3(0f, -0.045f, -0.060f)) * with;      // (from the middle of the grip)
            rightGrip.open = 0.55f * with;
        }
        if (charger)
        {
            // Worked once the new magazine is in
            float back = IsReloading ? Hump(0.74f, 0.81f, 0.82f, 0.86f, p) : 0f;
            charger.localPosition = chargerRest + new Vector3(0f, 0f, (kind == Kind.TMP ? -0.025f : -0.045f) * back);
        }
        if (crank) crank.localRotation = Quaternion.Euler(-720f * (IsReloading ? Ramp(0.05f, 0.62f, p) : 0f), 0f, 0f);
    }

    /// <summary>The bow string <paramref name="cock"/> (0-1) of the way back to the latch, between limb tips that stay put.</summary>
    void DrawString(float cock)
    {
        if (made == null) { bowString.localPosition = stringCocked + new Vector3(0f, 0f, 0.24f * (1f - cock)); return; }
        const float tips = 0.2905f;                             // how far forward the string is tied
        bool loose = cock < 0.03f;
        bowString.gameObject.SetActive(!loose);
        stringLoose.gameObject.SetActive(loose);
        bowString.localPosition = new Vector3(stringCocked.x, stringCocked.y, tips + (stringCocked.z - tips) * cock);
        bowString.localScale = new Vector3(1f, 1f, Mathf.Max(cock, 0.03f));
    }
}
