using UnityEngine;

/// <summary>
/// Switches between the RE4Gun components on this object, plus the RE4Knife (last slot).
/// Number keys pick a slot, mouse wheel cycles. Only one weapon is equipped at a time, and only weapons in the case (RE4Inventory).
/// Keys: 1-3 = first three guns, 4 = knife (kept there from before the 4th gun), 5 = 4th gun (TMP), 6 = 5th (bolt thrower), 7 = 6th (rocket launcher), 8 = 7th (grenade), 9 = 8th (flash grenade), 0 = 9th (incendiary grenade), - = 10th (magnum), = = 11th (semi-auto rifle).
/// </summary>
public class RE4WeaponSwitcher : MonoBehaviour
{
    RE4Gun[] guns;
    RE4Knife knife;
    int current;
    AudioSource audioSrc;
    Sfx.Bank holsterSfx;
    readonly System.Collections.Generic.Dictionary<Sfx.Draw, Sfx.Bank> equipSfx = new System.Collections.Generic.Dictionary<Sfx.Draw, Sfx.Bank>();
    AudioClip pendingEquip;
    float equipAt;

    float unusableSince = -1f;
    bool holstered;

    /// <summary>Put every weapon away (map editor build mode); false draws the current one again.</summary>
    public bool Holstered
    {
        get => holstered;
        set
        {
            if (holstered == value) return;
            holstered = value;
            if (guns == null) return;
            Select(current, silent: true);
            if (!value && audioSrc) PlaySwitch();
        }
    }

    int SlotCount => guns.Length + (knife ? 1 : 0);
    bool KnifeSlot(int i) => knife && i == guns.Length;
    /// <summary>Only weapons in the case can be equipped (throwables: while any are left). The knife is always on the belt.</summary>
    bool Usable(int i) => KnifeSlot(i) || (i >= 0 && i < guns.Length && guns[i].IsOwned);

    /// <summary>Equip this gun (the case's Equip button).</summary>
    public void SelectGun(RE4Gun g)
    {
        int i = System.Array.IndexOf(guns, g);
        if (i >= 0 && Usable(i)) Select(i);
    }

    /// <summary>Next usable slot from `from` in direction dir (±1), or `from` if none.</summary>
    int Step(int from, int dir)
    {
        int n = SlotCount;
        for (int k = 1; k <= n; k++)
        {
            int i = ((from + dir * k) % n + n) % n;
            if (Usable(i)) return i;
        }
        return from;
    }

    void Start()
    {
        guns = GetComponents<RE4Gun>();
        knife = GetComponent<RE4Knife>();
        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 0f;
        audioSrc.priority = 20;
        holsterSfx = Sfx.Holster();
        foreach (var g in guns) EquipBank(DrawOf(g));
        if (knife) EquipBank(Sfx.Draw.Knife);
        Select(Usable(0) ? 0 : Step(0, 1), silent: true);
    }

    static Sfx.Draw DrawOf(RE4Gun g) =>
        g.kind == RE4Gun.Kind.Pistol || g.kind == RE4Gun.Kind.Magnum ? Sfx.Draw.Pistol
        : g.kind == RE4Gun.Kind.TMP ? Sfx.Draw.Smg
        : g.kind == RE4Gun.Kind.BoltThrower ? Sfx.Draw.Crossbow
        : Sfx.Draw.Long;

    Sfx.Bank EquipBank(Sfx.Draw d)
    {
        if (!equipSfx.TryGetValue(d, out var b)) equipSfx[d] = b = Sfx.Equip(d);
        return b;
    }

    /// <summary>Put the old weapon away (rustle now), bring the new one up (its draw sound a beat later).
    /// Flicking through weapons cuts the previous sounds so they don't pile up.</summary>
    void PlaySwitch()
    {
        audioSrc.Stop();
        audioSrc.PlayOneShot(holsterSfx.Next());
        pendingEquip = EquipBank(KnifeSlot(current) ? Sfx.Draw.Knife : DrawOf(guns[current])).Next();
        equipAt = Time.time + 0.08f;
    }

    public void Select(int index) => Select(index, false);

    void Select(int index, bool silent)
    {
        if (guns == null || SlotCount == 0) return;
        int n = SlotCount;
        int next = (index % n + n) % n;
        bool changed = next != current;
        current = next;
        if (changed && !silent && audioSrc) PlaySwitch();
        for (int i = 0; i < guns.Length; i++) guns[i].enabled = i == current && !holstered;
        if (knife) knife.Equipped = KnifeSlot(current) && !holstered;
        if (holstered) pendingEquip = null;
    }

    /// <summary>Weapon key index (0 = key 1) to slot index. Key 4 is always the knife.</summary>
    int KeyToSlot(int key)
    {
        if (key < 0) return -1;
        if (key < 3) return key < guns.Length ? key : -1;
        if (key == 3) return knife ? guns.Length : (guns.Length > 3 ? 3 : -1);
        return key - 1 < guns.Length ? key - 1 : -1; // key 5 = 4th gun
    }

    void Update()
    {
        if (pendingEquip && Time.time >= equipAt) { audioSrc.PlayOneShot(pendingEquip); pendingEquip = null; }

        if (guns == null || SlotCount < 2 || holstered) return;

        // Weapon left the case (dropped, or the last grenade thrown): after a beat, go to the next one.
        if (Usable(current)) unusableSince = -1f;
        else if (unusableSince < 0f) unusableSince = Time.time;
        else if (Time.time - unusableSince > (!KnifeSlot(current) && guns[current].IsThrowable ? 0.6f : 0f)) { Select(Step(current, 1)); unusableSince = -1f; }

        if (Cursor.lockState != CursorLockMode.Locked) return;

        int slot = KeyToSlot(GameInput.WeaponSlotPressed);
        if (slot >= 0 && slot < SlotCount && slot != current)
        {
            if (Usable(slot)) Select(slot);
            else RE4Inventory.Notice(guns[slot].IsThrowable ? $"No {guns[slot].displayName.ToLower()}s left" : $"{guns[slot].displayName} is not in your case");
        }

        if (!KnifeSlot(current) && guns[current].IsScoped) return; // wheel zooms the scope instead
        float wheel = GameInput.Scroll;
        if (wheel > 0.01f) Select(Step(current, -1));
        else if (wheel < -0.01f) Select(Step(current, 1));
    }
}
