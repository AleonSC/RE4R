using UnityEngine;

/// <summary>
/// Every enemy drops a few coins, sometimes a box of ammo for a random gun the player carries, a first-aid kit, or the
/// makings of a barricade (a tied bundle of boards, see RE4BarricadeKit). Walk over a drop to pick it up. Ammo boxes are
/// colour-coded by gun; first-aid kits are white with a red cross (left on the ground while you're at full health).
/// Drops vanish after a while.
/// Self-installing: hooks RE4Target.AnyDied on load, nothing to add to the scene.
/// </summary>
public class RE4AmmoBox : MonoBehaviour
{
    public const float DropChance = 0.4f;
    public const float HealthDropChance = 0.2f;
    public const float GrenadeDropChance = 0.12f;
    public const float BarricadeDropChance = 0.22f;
    const int HealMin = 20, HealMax = 35;
    const float Lifetime = 60f, PickupRadius = 1.3f, BlinkTime = 8f;

    RE4Gun.Kind kind;
    bool isHealth, isMoney, isBarricade;
    int amount;
    Transform visual;
    float born, groundY;
    bool permanent;   // placed with a weapon case: never expires
    bool waitForLeave; // dropped from the case at the player's feet: not picked up again until they walk off

    /// <summary>Keep this drop until it's picked up (no timeout).</summary>
    public RE4AmmoBox Keep() { permanent = true; return this; }
    /// <summary>Don't pick it straight back up: wait until the player has stepped away once.</summary>
    public RE4AmmoBox HoldUntilLeft() { waitForLeave = true; return this; }

    static readonly System.Collections.Generic.Dictionary<Sfx.Pickup, Sfx.Bank> pickupSfx =
        new System.Collections.Generic.Dictionary<Sfx.Pickup, Sfx.Bank>();
    static RE4Gun[] guns;
    static Transform playerT;
    static RE4Player player;
    static string notice;
    static float noticeUntil;
    static GUIStyle noticeStyle;
    static NoticeHud hud;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        RE4Target.AnyDied -= OnEnemyDied;
        RE4Target.AnyDied += OnEnemyDied;
    }

    static void OnEnemyDied(RE4Target t)
    {
        if (!t || !FindPlayerGuns()) return;
        if (RE4Inventory.Instance) SpawnMoney(t.transform.position, MoneyFor(t));
        if (Random.value < DropChance)
        {
            var gun = PickGun();
            if (gun) Spawn(t.transform.position, gun.kind, AmountFor(gun.kind));
        }
        if (Random.value < HealthDropChance)
            SpawnHealth(t.transform.position, Random.Range(HealMin, HealMax + 1));
        if (Random.value < GrenadeDropChance && PickGrenadeKind(out var gk))
            SpawnGrenades(t.transform.position, Random.value < 0.25f ? 2 : 1, gk);
        if (Random.value < BarricadeDropChance)
            SpawnBarricade(t.transform.position);
    }

    /// <summary>What an enemy has on it, in tens: the harder it is to kill, the more.</summary>
    static int MoneyFor(RE4Target t) =>
        10 * (t.flier ? Random.Range(15, 31) : t.sprinter ? Random.Range(10, 21) : Random.Range(5, 16));

    /// <summary>Which loose grenades drop, among the kinds the player carries: frag 2 : flash 1 : incendiary 1.</summary>
    static bool PickGrenadeKind(out RE4Gun.Kind kind)
    {
        float frag = HasGun(RE4Gun.Kind.Grenade) ? 2f : 0f;
        float flash = HasGun(RE4Gun.Kind.FlashGrenade) ? 1f : 0f;
        float fire = HasGun(RE4Gun.Kind.IncendiaryGrenade) ? 1f : 0f;
        float r = Random.value * (frag + flash + fire);
        kind = r < frag ? RE4Gun.Kind.Grenade : r < frag + flash ? RE4Gun.Kind.FlashGrenade : RE4Gun.Kind.IncendiaryGrenade;
        return frag + flash + fire > 0f;
    }

    static bool IsGrenadeKind(RE4Gun.Kind k) =>
        k == RE4Gun.Kind.Grenade || k == RE4Gun.Kind.FlashGrenade || k == RE4Gun.Kind.IncendiaryGrenade;

    /// <summary>Relative odds of each gun's ammo when a box drops (rockets are rare; grenades have their own drop).</summary>
    static float WeightFor(RE4Gun g) => g && g.IsOwned ? WeightFor(g.kind) : 0f; // only ammo for guns in the case
    static float WeightFor(RE4Gun.Kind k) =>
        k == RE4Gun.Kind.RocketLauncher ? RocketWeight : k == RE4Gun.Kind.Magnum ? MagnumWeight : IsGrenadeKind(k) ? 0f : 1f;
    public const float RocketWeight = 0.2f, MagnumWeight = 0.4f;

    static bool HasGun(RE4Gun.Kind k)
    {
        foreach (var g in guns) if (g && g.kind == k) return true;
        return false;
    }

    static RE4Gun PickGun()
    {
        float total = 0f;
        foreach (var g in guns) total += WeightFor(g);
        if (total <= 0f) return null;
        float r = Random.value * total;
        foreach (var g in guns) { float w = WeightFor(g); r -= w; if (w > 0f && r <= 0f) return g; }
        return null;
    }

    static bool FindPlayerGuns()
    {
        if (playerT && guns != null && guns.Length > 0) return true;
#if UNITY_2023_1_OR_NEWER
        var p = Object.FindAnyObjectByType<RE4Player>();
#else
        var p = Object.FindObjectOfType<RE4Player>();
#endif
        if (!p) return false;
        player = p;
        playerT = p.transform;
        guns = p.GetComponentsInChildren<RE4Gun>(true);
        return guns.Length > 0;
    }

    public static int AmountFor(RE4Gun.Kind k)
    {
        switch (k)
        {
            case RE4Gun.Kind.Pistol: return Random.Range(6, 13);
            case RE4Gun.Kind.Shotgun: return Random.Range(3, 7);
            case RE4Gun.Kind.Sniper: return Random.Range(2, 5);
            case RE4Gun.Kind.TMP: return Random.Range(20, 41);
            case RE4Gun.Kind.BoltThrower: return Random.Range(2, 5);
            case RE4Gun.Kind.RocketLauncher: return 1;
            case RE4Gun.Kind.Grenade: return 1;
            case RE4Gun.Kind.FlashGrenade: return 1;
            case RE4Gun.Kind.IncendiaryGrenade: return 1;
            case RE4Gun.Kind.Magnum: return Random.Range(2, 5);
            case RE4Gun.Kind.Rifle: return Random.Range(4, 9);
        }
        return 5;
    }

    public static Color ColorFor(RE4Gun.Kind k)
    {
        switch (k)
        {
            case RE4Gun.Kind.Pistol: return new Color(0.75f, 0.62f, 0.25f);  // brass
            case RE4Gun.Kind.Shotgun: return new Color(0.7f, 0.15f, 0.12f);  // red shells
            case RE4Gun.Kind.Sniper: return new Color(0.25f, 0.45f, 0.25f);  // green
            case RE4Gun.Kind.TMP: return new Color(0.2f, 0.35f, 0.7f);       // blue
            case RE4Gun.Kind.RocketLauncher: return new Color(0.35f, 0.38f, 0.2f); // olive
            case RE4Gun.Kind.Grenade: return new Color(0.55f, 0.4f, 0.15f);        // khaki
            case RE4Gun.Kind.FlashGrenade: return new Color(0.75f, 0.77f, 0.8f);   // pale grey
            case RE4Gun.Kind.IncendiaryGrenade: return new Color(0.8f, 0.35f, 0.1f); // burnt orange
            case RE4Gun.Kind.Magnum: return new Color(0.5f, 0.12f, 0.35f);         // purple
            case RE4Gun.Kind.Rifle: return new Color(0.4f, 0.33f, 0.2f);           // tan
            default: return new Color(0.5f, 0.5f, 0.5f);                     // bolts: grey
        }
    }

    /// <summary>Box on the ground below `at` (fliers die in the air), with its spinning visual root.</summary>
    static RE4AmmoBox MakeBox(Vector3 at, string name, Color? glow)
    {
        float y = at.y;
        if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var hit, 50f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            y = hit.point.y;

        var go = new GameObject(name);
        go.layer = 2; // Ignore Raycast: shots pass through
        go.transform.position = new Vector3(at.x, y, at.z) + Vector3.ProjectOnPlane(Random.insideUnitSphere, Vector3.up) * 0.6f;
        var box = go.AddComponent<RE4AmmoBox>();
        box.groundY = y;
        box.born = Time.time;
        box.visual = new GameObject("Visual").transform;
        box.visual.SetParent(go.transform, false);

        // Small glow so drops are findable at night.
        if (glow == null) return box;
        var light = new GameObject("Glow").AddComponent<Light>();
        light.transform.SetParent(go.transform, false);
        light.transform.localPosition = new Vector3(0f, 0.4f, 0f);
        light.type = LightType.Point;
        light.color = Color.Lerp(glow.Value, Color.white, 0.5f);
        light.range = 1.6f;
        light.intensity = 1.2f;
        light.shadows = LightShadows.None;
        return box;
    }

    public static RE4AmmoBox SpawnHealth(Vector3 at, int heal)
    {
        var box = MakeBox(at, "FirstAidKit", KitRed);
        box.isHealth = true;
        box.amount = heal;
        BuildKit(box.visual);
        foreach (Transform c in box.visual) c.gameObject.layer = 2;
        return box;
    }

    static readonly Color KitRed = new Color(0.8f, 0.1f, 0.1f);

    /// <summary>A first-aid kit: a white box with a red cross.</summary>
    public static void BuildKit(Transform parent)
    {
        var redMat = Prims.Unlit(KitRed);
        Prims.Make(PrimitiveType.Cube, parent, new Vector3(0f, 0.09f, 0f), new Vector3(0.28f, 0.18f, 0.2f),
                   Prims.Lit(new Color(0.92f, 0.92f, 0.9f)), false);
        // Red cross on top and on both long sides
        foreach (var (pos, scaleA, scaleB) in new[] {
            (new Vector3(0f, 0.181f, 0f), new Vector3(0.14f, 0.005f, 0.045f), new Vector3(0.045f, 0.005f, 0.14f)),
            (new Vector3(0f, 0.09f, 0.101f), new Vector3(0.11f, 0.035f, 0.005f), new Vector3(0.035f, 0.11f, 0.005f)),
            (new Vector3(0f, 0.09f, -0.101f), new Vector3(0.11f, 0.035f, 0.005f), new Vector3(0.035f, 0.11f, 0.005f)) })
        {
            Prims.Make(PrimitiveType.Cube, parent, pos, scaleA, redMat, false);
            Prims.Make(PrimitiveType.Cube, parent, pos, scaleB, redMat, false);
        }
    }

    /// <summary>A bundle of boards tied with cord: one barricade.</summary>
    public static RE4AmmoBox SpawnBarricade(Vector3 at, int count = 1)
    {
        var box = MakeBox(at, "BarricadeDrop", new Color(0.8f, 0.55f, 0.25f));
        box.isBarricade = true;
        box.amount = count;
        var wood = RE4Buildings.Timber ? RE4Buildings.Timber : Prims.Lit(new Color(0.46f, 0.36f, 0.25f));
        var cord = Prims.Lit(new Color(0.75f, 0.68f, 0.5f));
        for (int i = 0; i < 5; i++)
            Prims.Make(PrimitiveType.Cube, box.visual, new Vector3((i % 2) * 0.03f - 0.015f, 0.03f + (i / 2) * 0.05f, (i % 2 - 0.5f) * (i == 4 ? 0f : 0.15f)),
                       new Vector3(0.78f - 0.05f * (i % 3), 0.04f, 0.14f), wood, false, Quaternion.Euler(0f, (i * 37 % 7) - 3f, 0f));
        foreach (float x in new[] { -0.22f, 0.22f })
            Prims.Make(PrimitiveType.Cube, box.visual, new Vector3(x, 0.08f, 0f), new Vector3(0.025f, 0.17f, 0.31f), cord, false);
        foreach (Transform c in box.visual) c.gameObject.layer = 2;
        return box;
    }

    static Material gold;

    /// <summary>A little heap of coins. They shine by themselves: with one a kill, a light each would be too many.</summary>
    public static RE4AmmoBox SpawnMoney(Vector3 at, int amount)
    {
        if (!gold)
        {
            gold = Prims.Lit(new Color(0.95f, 0.72f, 0.25f));
            RE4Streets.SetGloss(gold, 0.75f);
            gold.EnableKeyword("_EMISSION");
            gold.SetColor("_EmissionColor", new Color(0.5f, 0.33f, 0.08f));
        }
        var box = MakeBox(at, "Money", null);
        box.isMoney = true;
        box.amount = amount;
        int coins = Mathf.Clamp(amount / 40, 2, 6);
        for (int i = 0; i < coins; i++)
        {
            // A short stack, then the rest leaning against it
            bool stacked = i < 3;
            Vector3 p = stacked ? new Vector3(0.008f * i, 0.015f + 0.022f * i, 0f)
                                : Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0.04f, 0.1f);
            Prims.Make(PrimitiveType.Cylinder, box.visual, p, new Vector3(0.14f, 0.009f, 0.14f), gold, false,
                       stacked ? Quaternion.identity : Quaternion.Euler(0f, i * 120f, 0f) * Quaternion.Euler(-50f, 0f, 0f)).layer = 2;
        }
        return box;
    }

    /// <summary>Loose grenades (the real model) instead of a box.</summary>
    public static RE4AmmoBox SpawnGrenades(Vector3 at, int count, bool flash = false) =>
        SpawnGrenades(at, count, flash ? RE4Gun.Kind.FlashGrenade : RE4Gun.Kind.Grenade);

    public static RE4AmmoBox SpawnGrenades(Vector3 at, int count, RE4Gun.Kind kind)
    {
        bool flash = kind == RE4Gun.Kind.FlashGrenade, fire = kind == RE4Gun.Kind.IncendiaryGrenade;
        var box = MakeBox(at, kind + "Drop", ColorFor(kind));
        box.kind = kind;
        box.amount = count;
        for (int i = 0; i < count; i++)
        {
            var g = RE4Grenade.BuildMesh(box.visual, out _, live: false, flash: flash, fire: fire);
            g.localScale = Vector3.one * 1.6f; // a bit bigger than in the hand, so it reads on the ground
            g.localPosition = new Vector3(count > 1 ? (i - 0.5f) * 0.14f : 0f, 0.12f, 0f);
            g.localRotation = Quaternion.Euler(0f, i * 40f, 0f);
            foreach (Transform c in g) c.gameObject.layer = 2;
            g.gameObject.layer = 2;
        }
        return box;
    }

    public static RE4AmmoBox Spawn(Vector3 at, RE4Gun.Kind kind, int amount)
    {
        var box = MakeBox(at, "AmmoBox_" + kind, ColorFor(kind));
        box.kind = kind;
        box.amount = amount;
        var body = Prims.Make(PrimitiveType.Cube, box.visual, new Vector3(0f, 0.09f, 0f), new Vector3(0.32f, 0.18f, 0.22f),
                              Prims.Lit(ColorFor(kind)), false);
        Prims.Make(PrimitiveType.Cube, box.visual, new Vector3(0f, 0.185f, 0f), new Vector3(0.34f, 0.02f, 0.24f),
                   Prims.Lit(ColorFor(kind) * 0.6f), false);
        Prims.Make(PrimitiveType.Cube, box.visual, new Vector3(0f, 0.09f, 0.111f), new Vector3(0.2f, 0.06f, 0.005f),
                   Prims.Unlit(new Color(0.95f, 0.9f, 0.7f)), false); // label
        body.layer = 2;
        foreach (Transform c in box.visual) c.gameObject.layer = 2;
        return box;
    }

    void Update()
    {
        float age = Time.time - born;
        if (permanent) age = 0f;
        if (age > Lifetime) { Destroy(gameObject); return; }

        // Spin and bob; blink before vanishing.
        visual.localRotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
        visual.localPosition = new Vector3(0f, 0.08f + Mathf.Sin(Time.time * 3f) * 0.04f, 0f);
        bool blinkOff = age > Lifetime - BlinkTime && Mathf.Repeat(Time.time * 6f, 1f) < 0.35f;
        visual.gameObject.SetActive(!blinkOff);

        if (!FindPlayerGuns()) return;
        Vector3 d = playerT.position - transform.position;
        if (Mathf.Abs(d.y) > 2f || new Vector2(d.x, d.z).sqrMagnitude > PickupRadius * PickupRadius) { waitForLeave = false; return; }
        if (waitForLeave || RE4Inventory.IsOpen) return;
        TryPickup();
    }

    void TryPickup()
    {
        if (isMoney)
        {
            RE4Inventory.Earn(amount);
            PlayPickup(Sfx.Pickup.Money);
            Destroy(gameObject);
            return;
        }

        if (isHealth)
        {
            int healed = player ? player.Heal(amount) : 0;
            if (healed <= 0) return; // full health: leave it for later
            PlayPickup(Sfx.Pickup.Medkit);
            ShowNotice($"+{healed} HP");
            Destroy(gameObject);
            return;
        }

        if (isBarricade)
        {
            var kit = RE4BarricadeKit.Instance;
            if (!kit || !kit.Add(amount)) return; // carrying all they can: leave it for later
            PlayPickup(Sfx.Pickup.Boards);
            ShowNotice($"+{amount} barricade{(amount > 1 ? "s" : "")}  [{KeyBindings.Label(GameAction.Barricade)}] at a door or window");
            Destroy(gameObject);
            return;
        }

        RE4Gun gun = null;
        foreach (var g in guns) if (g && g.kind == kind) { gun = g; break; }
        if (!gun) { Destroy(gameObject); return; }

        int added;
        if (kind == RE4Gun.Kind.BoltThrower)
        {
            int before = gun.reserveAmmo;
            if (!gun.AddBolts(amount)) return; // quiver or case full: leave it on the ground
            added = gun.reserveAmmo - before;
        }
        else
        {
            // Only what fits in the case; the rest stays on the ground.
            added = Mathf.Min(amount, RE4Inventory.RoomFor(gun, false));
            if (added <= 0) { RE4Inventory.NoRoom(); return; }
            gun.SetCaseCount(false, gun.CaseCount(false) + added);
        }
        amount -= added;

        PlayPickup(kind == RE4Gun.Kind.Shotgun ? Sfx.Pickup.Shells
                 : kind == RE4Gun.Kind.Sniper || kind == RE4Gun.Kind.Rifle ? Sfx.Pickup.Rifle
                 : kind == RE4Gun.Kind.BoltThrower ? Sfx.Pickup.Bolts
                 : kind == RE4Gun.Kind.RocketLauncher ? Sfx.Pickup.Rocket
                 : IsGrenadeKind(kind) ? Sfx.Pickup.Grenade
                 : Sfx.Pickup.Rounds);
        ShowNotice(kind == RE4Gun.Kind.Grenade ? $"+{added} grenade{(added > 1 ? "s" : "")}"
                 : kind == RE4Gun.Kind.FlashGrenade ? $"+{added} flash grenade{(added > 1 ? "s" : "")}"
                 : kind == RE4Gun.Kind.IncendiaryGrenade ? $"+{added} incendiary grenade{(added > 1 ? "s" : "")}"
                 : $"+{added} {gun.displayName} ammo" + (amount > 0 ? " (case full)" : ""));
        if (amount <= 0) Destroy(gameObject);
        else waitForLeave = true;
    }

    static void PlayPickup(Sfx.Pickup what)
    {
        if (!pickupSfx.TryGetValue(what, out var bank)) pickupSfx[what] = bank = Sfx.PickupSound(what);
        Sfx.Play2D(bank.Next());
    }

    public static void ShowNotice(string text)
    {
        notice = text;
        noticeUntil = Time.time + 2f;
        if (!hud) hud = new GameObject("AmmoPickupHud").AddComponent<NoticeHud>();
    }

    class NoticeHud : MonoBehaviour
    {
        void OnGUI()
        {
            GUI.depth = -95; // readable over the case screen too
            float left = noticeUntil - Time.time;
            if (left <= 0f || string.IsNullOrEmpty(notice)) return;
            if (noticeStyle == null)
                noticeStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight };
            GUI.color = new Color(0.6f, 1f, 0.6f, Mathf.Clamp01(left));
            GUI.Label(new Rect(Screen.width - 420, Screen.height - 210, 390, 30), notice, noticeStyle);
            GUI.color = Color.white;
        }
    }
}
