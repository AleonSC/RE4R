using UnityEngine;

/// <summary>
/// Switches between the RE4Gun components on this object, plus the RE4Knife (last slot).
/// Number keys pick a slot, mouse wheel cycles. Only one weapon is equipped at a time.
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

    void Update()
    {
        if (guns == null || SlotCount < 2 || Cursor.lockState != CursorLockMode.Locked) return;

        int slot = GameInput.WeaponSlotPressed;
        if (slot >= 0 && slot < SlotCount && slot != current) Select(slot);

        if (!KnifeSlot(current) && guns[current].IsScoped) return; // wheel zooms the scope instead
        float wheel = GameInput.Scroll;
        if (wheel > 0.01f) Select(current - 1);
        else if (wheel < -0.01f) Select(current + 1);
    }
}
