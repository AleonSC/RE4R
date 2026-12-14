using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Thin input wrapper so the scripts work with either the legacy Input Manager
/// or the new Input System package.
/// Mouse look is in "legacy axis units" (~0.1 per pixel).
/// </summary>
public static class GameInput
{
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
    static Keyboard K => Keyboard.current;
    static Mouse M => Mouse.current;

    public static Vector2 Move
    {
        get
        {
            if (K == null) return Vector2.zero;
            float x = (K.dKey.isPressed ? 1f : 0f) - (K.aKey.isPressed ? 1f : 0f);
            float y = (K.wKey.isPressed ? 1f : 0f) - (K.sKey.isPressed ? 1f : 0f);
            return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
        }
    }
    public static Vector2 Look => M == null ? Vector2.zero : M.delta.ReadValue() * 0.1f;
    public static bool Aim => M != null && M.rightButton.isPressed;
    public static bool FirePressed => M != null && M.leftButton.wasPressedThisFrame;
    public static bool ReloadPressed => K != null && K.rKey.wasPressedThisFrame;
    public static bool Sprint => K != null && K.leftShiftKey.isPressed;
    public static bool SprintPressed => K != null && K.leftShiftKey.wasPressedThisFrame;
    public static bool EscapePressed => K != null && K.escapeKey.wasPressedThisFrame;
    public static bool Guard => K != null && K.vKey.isPressed;
    public static bool Jump => K != null && K.spaceKey.isPressed;
    public static bool JumpPressed => K != null && K.spaceKey.wasPressedThisFrame;
    public static bool Grapple => K != null && K.eKey.isPressed;
    public static bool GrapplePressed => K != null && K.eKey.wasPressedThisFrame;
    public static bool MeleePressed => K != null && K.fKey.wasPressedThisFrame;
    public static bool Crouch => K != null && (K.cKey.isPressed || K.leftCtrlKey.isPressed);
    /// <summary>0-based slot of a number key pressed this frame, or -1.</summary>
    public static int WeaponSlotPressed =>
        K == null ? -1 : K.digit1Key.wasPressedThisFrame ? 0 : K.digit2Key.wasPressedThisFrame ? 1 : K.digit3Key.wasPressedThisFrame ? 2 : K.digit4Key.wasPressedThisFrame ? 3 : -1;
    public static float Scroll => M == null ? 0f : M.scroll.ReadValue().y;
    public static bool DashPressed => K != null && K.qKey.wasPressedThisFrame;
    public static bool CrouchPressed => K != null && (K.cKey.wasPressedThisFrame || K.leftCtrlKey.wasPressedThisFrame);
#else
    public static Vector2 Move
    {
        get
        {
            float x = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            float y = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
        }
    }
    public static Vector2 Look => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
    public static bool Aim => Input.GetMouseButton(1);
    public static bool FirePressed => Input.GetMouseButtonDown(0);
    public static bool ReloadPressed => Input.GetKeyDown(KeyCode.R);
    public static bool Sprint => Input.GetKey(KeyCode.LeftShift);
    public static bool SprintPressed => Input.GetKeyDown(KeyCode.LeftShift);
    public static bool EscapePressed => Input.GetKeyDown(KeyCode.Escape);
    public static bool Guard => Input.GetKey(KeyCode.V);
    public static bool Jump => Input.GetKey(KeyCode.Space);
    public static bool JumpPressed => Input.GetKeyDown(KeyCode.Space);
    public static bool Grapple => Input.GetKey(KeyCode.E);
    public static bool GrapplePressed => Input.GetKeyDown(KeyCode.E);
    public static bool MeleePressed => Input.GetKeyDown(KeyCode.F);
    public static bool Crouch => Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl);
    /// <summary>0-based slot of a number key pressed this frame, or -1.</summary>
    public static int WeaponSlotPressed =>
        Input.GetKeyDown(KeyCode.Alpha1) ? 0 : Input.GetKeyDown(KeyCode.Alpha2) ? 1 : Input.GetKeyDown(KeyCode.Alpha3) ? 2 : Input.GetKeyDown(KeyCode.Alpha4) ? 3 : -1;
    public static float Scroll => Input.mouseScrollDelta.y;
    public static bool DashPressed => Input.GetKeyDown(KeyCode.Q);
    public static bool CrouchPressed => Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.LeftControl);
#endif
}
