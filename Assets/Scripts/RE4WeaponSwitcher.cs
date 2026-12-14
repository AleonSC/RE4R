using UnityEngine;

/// <summary>
/// Switches between the RE4Gun components on this object, plus the RE4Knife (last slot).
/// Number keys pick a slot, mouse wheel cycles. Only one weapon is equipped at a time.
/// Keys: 1-3 = first three guns, 4 = knife (kept there from before the 4th gun), 5 = 4th gun (TMP), 6 = 5th (bolt thrower), 7 = 6th (rocket launcher).
/// </summary>
public class RE4WeaponSwitcher : MonoBehaviour
{
    RE4Gun[] guns;
    RE4Knife knife;
    int current;

    int SlotCount => guns.Length + (knife ? 1 : 0);
    bool KnifeSlot(int i) => knife && i == guns.Length;

    void Start()
    {
        guns = GetComponents<RE4Gun>();
        knife = GetComponent<RE4Knife>();
        Select(0);
    }

    public void Select(int index)
    {
        if (guns == null || SlotCount == 0) return;
        int n = SlotCount;
        current = (index % n + n) % n;
        for (int i = 0; i < guns.Length; i++) guns[i].enabled = i == current;
        if (knife) knife.Equipped = KnifeSlot(current);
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
        if (guns == null || SlotCount < 2 || Cursor.lockState != CursorLockMode.Locked) return;

        int slot = KeyToSlot(GameInput.WeaponSlotPressed);
        if (slot >= 0 && slot < SlotCount && slot != current) Select(slot);

        if (!KnifeSlot(current) && guns[current].IsScoped) return; // wheel zooms the scope instead
        float wheel = GameInput.Scroll;
        if (wheel > 0.01f) Select(current - 1);
        else if (wheel < -0.01f) Select(current + 1);
    }
}
