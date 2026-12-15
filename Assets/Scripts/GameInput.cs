using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Thin input wrapper so the scripts work with either the legacy Input Manager
/// or the new Input System package. Buttons go through the rebindable <see cref="KeyBindings"/>.
/// Mouse look is in "legacy axis units" (~0.1 per pixel), scaled by the menu sensitivity.
/// </summary>
public static class GameInput
{
    static bool H(GameAction a) => KeyBindings.Held(a);
    static bool P(GameAction a) => KeyBindings.Pressed(a);

    public static Vector2 Move
    {
        get
        {
            float x = (H(GameAction.MoveRight) ? 1f : 0f) - (H(GameAction.MoveLeft) ? 1f : 0f);
            float y = (H(GameAction.MoveForward) ? 1f : 0f) - (H(GameAction.MoveBack) ? 1f : 0f);
            return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
        }
    }

    public static Vector2 Look
    {
        get
        {
            Vector2 raw = RawLook * KeyBindings.LookScale;
            if (KeyBindings.InvertY) raw.y = -raw.y;
            return raw;
        }
    }

    public static bool Aim => H(GameAction.Aim);
    public static bool FirePressed => P(GameAction.Fire);
    public static bool FireHeld => H(GameAction.Fire);
    public static bool ReloadPressed => P(GameAction.Reload);
    public static bool Sprint => H(GameAction.Sprint);
    public static bool SprintPressed => P(GameAction.Sprint);
    public static bool Guard => H(GameAction.Guard);
    public static bool Jump => H(GameAction.Jump);
    public static bool JumpPressed => P(GameAction.Jump);
    public static bool Grapple => H(GameAction.Grapple);
    public static bool GrapplePressed => P(GameAction.Grapple);
    public static bool MeleePressed => P(GameAction.Melee);
    public static bool Crouch => H(GameAction.Crouch);
    public static bool CrouchPressed => P(GameAction.Crouch);
    public static bool DashPressed => P(GameAction.Dash);
    public static bool FlashlightPressed => P(GameAction.Flashlight);
    public static bool InventoryPressed => P(GameAction.Inventory);
    public static bool InteractPressed => P(GameAction.Interact);
    /// <summary>0-based slot of a weapon key pressed this frame, or -1.</summary>
    public static int WeaponSlotPressed =>
        P(GameAction.Weapon1) ? 0 : P(GameAction.Weapon2) ? 1 : P(GameAction.Weapon3) ? 2 : P(GameAction.Weapon4) ? 3 :
        P(GameAction.Weapon5) ? 4 : P(GameAction.Weapon6) ? 5 : P(GameAction.Weapon7) ? 6 : P(GameAction.Weapon8) ? 7 : P(GameAction.Weapon9) ? 8 : P(GameAction.Weapon10) ? 9 : P(GameAction.Weapon11) ? 10 : P(GameAction.Weapon12) ? 11 : -1;

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
    static Vector2 RawLook => Mouse.current == null ? Vector2.zero : Mouse.current.delta.ReadValue() * 0.1f;
    public static float Scroll => Mouse.current == null ? 0f : Mouse.current.scroll.ReadValue().y;
    /// <summary>Esc is fixed (pause menu), not rebindable.</summary>
    public static bool EscapePressed => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
    /// <summary>Raw left click, used to recapture the mouse regardless of bindings.</summary>
    public static bool ClickPressed => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
    /// <summary>Mouse position in screen pixels (origin bottom-left).</summary>
    public static Vector2 MousePosition => Mouse.current == null ? Vector2.zero : Mouse.current.position.ReadValue();
#else
    static Vector2 RawLook => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
    public static float Scroll => Input.mouseScrollDelta.y;
    /// <summary>Esc is fixed (pause menu), not rebindable.</summary>
    public static bool EscapePressed => Input.GetKeyDown(KeyCode.Escape);
    /// <summary>Raw left click, used to recapture the mouse regardless of bindings.</summary>
    public static bool ClickPressed => Input.GetMouseButtonDown(0);
    /// <summary>Mouse position in screen pixels (origin bottom-left).</summary>
    public static Vector2 MousePosition => Input.mousePosition;
#endif
    /// <summary>Fixed (non-rebindable) key or mouse button, e.g. map editor keys.</summary>
    public static bool KeyDown(KeyCode k) => KeyBindings.RawDown(k);
    public static bool KeyHeld(KeyCode k) => KeyBindings.RawHeld(k);
}
