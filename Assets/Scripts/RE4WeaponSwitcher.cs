using UnityEngine;

/// <summary>
/// Switches between the RE4Gun components on this object.
/// Number keys pick a slot, mouse wheel cycles. Only one gun is enabled at a time.
/// </summary>
public class RE4WeaponSwitcher : MonoBehaviour
{
    RE4Gun[] guns;
    int current;

    void Start()
    {
        guns = GetComponents<RE4Gun>();
        Select(0);
    }

    public void Select(int index)
    {
        if (guns == null || guns.Length == 0) return;
        current = (index % guns.Length + guns.Length) % guns.Length;
        for (int i = 0; i < guns.Length; i++) guns[i].enabled = i == current;
    }

    void Update()
    {
        if (guns == null || guns.Length < 2 || Cursor.lockState != CursorLockMode.Locked) return;

        int slot = GameInput.WeaponSlotPressed;
        if (slot >= 0 && slot < guns.Length && slot != current) Select(slot);

        if (guns[current].IsScoped) return; // wheel zooms the scope instead
        float wheel = GameInput.Scroll;
        if (wheel > 0.01f) Select(current - 1);
        else if (wheel < -0.01f) Select(current + 1);
    }
}
