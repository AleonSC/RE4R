using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

/// <summary>Every rebindable action. Order = order shown in the pause menu.</summary>
public enum GameAction
{
    MoveForward, MoveBack, MoveLeft, MoveRight,
    Sprint, Jump, Crouch, Dash,
    Aim, Fire, Reload, Guard, Melee, Grapple,
    Weapon1, Weapon2, Weapon3, Weapon4, Weapon5, Weapon6, Weapon7, Weapon8, Weapon9, Weapon10, Weapon11, Weapon12,
    Flashlight, Inventory, Interact, Barricade, Suit,
}

/// <summary>
/// Rebindable key map. Each action has a primary and a secondary binding (KeyCode,
/// which also covers mouse buttons Mouse0-6). Saved to PlayerPrefs.
/// Esc is reserved for the pause menu and can't be bound.
/// Also stores the look settings (sensitivity scale, invert Y).
/// </summary>
public static class KeyBindings
{
    public const int Slots = 2;
    const string PrefsKey = "RE4R.Bindings.";
    const string SensKey = "RE4R.LookScale", InvertKey = "RE4R.InvertY";

    static readonly Dictionary<GameAction, KeyCode[]> defaults = new Dictionary<GameAction, KeyCode[]>
    {
        { GameAction.MoveForward, new[] { KeyCode.W, KeyCode.UpArrow } },
        { GameAction.MoveBack,    new[] { KeyCode.S, KeyCode.DownArrow } },
        { GameAction.MoveLeft,    new[] { KeyCode.A, KeyCode.LeftArrow } },
        { GameAction.MoveRight,   new[] { KeyCode.D, KeyCode.RightArrow } },
        { GameAction.Sprint,      new[] { KeyCode.LeftShift, KeyCode.None } },
        { GameAction.Jump,        new[] { KeyCode.Space, KeyCode.None } },
        { GameAction.Crouch,      new[] { KeyCode.C, KeyCode.LeftControl } },
        { GameAction.Dash,        new[] { KeyCode.LeftAlt, KeyCode.None } },
        { GameAction.Aim,         new[] { KeyCode.Mouse1, KeyCode.None } },
        { GameAction.Fire,        new[] { KeyCode.Mouse0, KeyCode.None } },
        { GameAction.Reload,      new[] { KeyCode.R, KeyCode.None } },
        { GameAction.Guard,       new[] { KeyCode.V, KeyCode.None } },
        { GameAction.Melee,       new[] { KeyCode.F, KeyCode.None } },
        { GameAction.Grapple,     new[] { KeyCode.E, KeyCode.None } },
        { GameAction.Weapon1,     new[] { KeyCode.Alpha1, KeyCode.None } },
        { GameAction.Weapon2,     new[] { KeyCode.Alpha2, KeyCode.None } },
        { GameAction.Weapon3,     new[] { KeyCode.Alpha3, KeyCode.None } },
        { GameAction.Weapon4,     new[] { KeyCode.Alpha4, KeyCode.None } },
        { GameAction.Weapon5,     new[] { KeyCode.Alpha5, KeyCode.None } },
        { GameAction.Weapon6,     new[] { KeyCode.Alpha6, KeyCode.None } },
        { GameAction.Weapon7,     new[] { KeyCode.Alpha7, KeyCode.None } },
        { GameAction.Weapon8,     new[] { KeyCode.Alpha8, KeyCode.None } },
        { GameAction.Weapon9,     new[] { KeyCode.Alpha9, KeyCode.None } },
        { GameAction.Weapon10,    new[] { KeyCode.Alpha0, KeyCode.None } },
        { GameAction.Weapon11,    new[] { KeyCode.Minus, KeyCode.None } },
        { GameAction.Weapon12,    new[] { KeyCode.Equals, KeyCode.None } },
        { GameAction.Flashlight,  new[] { KeyCode.T, KeyCode.None } },
        { GameAction.Inventory,   new[] { KeyCode.Tab, KeyCode.I } },
        { GameAction.Interact,    new[] { KeyCode.G, KeyCode.None } },
        { GameAction.Barricade,   new[] { KeyCode.B, KeyCode.None } },
        { GameAction.Suit,        new[] { KeyCode.X, KeyCode.None } },
    };

    public static readonly GameAction[] AllActions = (GameAction[])Enum.GetValues(typeof(GameAction));

    static Dictionary<GameAction, KeyCode[]> map;
    static float lookScale = 1f;
    static bool invertY;

    static Dictionary<GameAction, KeyCode[]> Map { get { if (map == null) Load(); return map; } }

    /// <summary>Multiplier on mouse look (0.1 – 3).</summary>
    public static float LookScale
    {
        get { if (map == null) Load(); return lookScale; }
        set { lookScale = Mathf.Clamp(value, 0.1f, 3f); PlayerPrefs.SetFloat(SensKey, lookScale); }
    }
    public static bool InvertY
    {
        get { if (map == null) Load(); return invertY; }
        set { invertY = value; PlayerPrefs.SetInt(InvertKey, value ? 1 : 0); }
    }

    public static KeyCode Get(GameAction a, int slot) => Map[a][slot];

    /// <summary>
    /// Binds key to action/slot. If another action already uses the key it is cleared there;
    /// returns that action (or null) so the UI can tell the player.
    /// </summary>
    public static GameAction? Set(GameAction a, int slot, KeyCode key)
    {
        GameAction? stolen = null;
        if (key != KeyCode.None)
            foreach (var kv in Map)
                for (int s = 0; s < Slots; s++)
                    if (kv.Value[s] == key && !(kv.Key == a && s == slot))
                    {
                        kv.Value[s] = KeyCode.None;
                        if (kv.Key != a) stolen = kv.Key;
                    }
        Map[a][slot] = key;
        Save();
        return stolen;
    }

    public static void ResetToDefaults()
    {
        map = new Dictionary<GameAction, KeyCode[]>();
        foreach (var kv in defaults) map[kv.Key] = (KeyCode[])kv.Value.Clone();
        lookScale = 1f;
        invertY = false;
        PlayerPrefs.SetFloat(SensKey, lookScale);
        PlayerPrefs.SetInt(InvertKey, 0);
        Save();
    }

    static void Load()
    {
        map = new Dictionary<GameAction, KeyCode[]>();
        foreach (var kv in defaults)
        {
            var keys = (KeyCode[])kv.Value.Clone();
            for (int s = 0; s < Slots; s++)
            {
                string k = PrefsKey + kv.Key + "." + s;
                if (PlayerPrefs.HasKey(k)) keys[s] = (KeyCode)PlayerPrefs.GetInt(k);
            }
            map[kv.Key] = keys;
        }
        lookScale = PlayerPrefs.GetFloat(SensKey, 1f);
        invertY = PlayerPrefs.GetInt(InvertKey, 0) == 1;
    }

    static void Save()
    {
        foreach (var kv in map)
            for (int s = 0; s < Slots; s++)
                PlayerPrefs.SetInt(PrefsKey + kv.Key + "." + s, (int)kv.Value[s]);
        PlayerPrefs.Save();
    }

    // ---------------- Queries ----------------

    public static bool RawDown(KeyCode k) => KeyDown(k);
    public static bool RawHeld(KeyCode k) => KeyHeld(k);

    public static bool Held(GameAction a)
    {
        var k = Map[a];
        for (int s = 0; s < Slots; s++) if (KeyHeld(k[s])) return true;
        return false;
    }

    public static bool Pressed(GameAction a)
    {
        var k = Map[a];
        for (int s = 0; s < Slots; s++) if (KeyDown(k[s])) return true;
        return false;
    }

    /// <summary>Short label for HUD prompts, e.g. "F", "LMB", "Ctrl".</summary>
    public static string Label(GameAction a)
    {
        var k = Map[a];
        for (int s = 0; s < Slots; s++) if (k[s] != KeyCode.None) return KeyName(k[s]);
        return "—";
    }

    public static string KeyName(KeyCode k)
    {
        switch (k)
        {
            case KeyCode.None: return "—";
            case KeyCode.Mouse0: return "LMB";
            case KeyCode.Mouse1: return "RMB";
            case KeyCode.Mouse2: return "MMB";
            case KeyCode.Mouse3: return "Mouse 4";
            case KeyCode.Mouse4: return "Mouse 5";
            case KeyCode.LeftShift: return "L Shift";
            case KeyCode.RightShift: return "R Shift";
            case KeyCode.LeftControl: return "L Ctrl";
            case KeyCode.RightControl: return "R Ctrl";
            case KeyCode.LeftAlt: return "L Alt";
            case KeyCode.RightAlt: return "R Alt";
            case KeyCode.UpArrow: return "Up";
            case KeyCode.DownArrow: return "Down";
            case KeyCode.LeftArrow: return "Left";
            case KeyCode.RightArrow: return "Right";
            case KeyCode.Return: return "Enter";
            case KeyCode.Minus: return "-";
            case KeyCode.Equals: return "=";
        }
        string n = k.ToString();
        if (n.StartsWith("Alpha")) return n.Substring(5);
        if (n.StartsWith("Keypad")) return "Num " + n.Substring(6);
        return n;
    }

    /// <summary>Key or mouse button that went down this frame (for rebinding), or None. Ignores Esc.</summary>
    public static KeyCode AnyKeyDown()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var m = Mouse.current;
        if (m != null)
        {
            if (m.leftButton.wasPressedThisFrame) return KeyCode.Mouse0;
            if (m.rightButton.wasPressedThisFrame) return KeyCode.Mouse1;
            if (m.middleButton.wasPressedThisFrame) return KeyCode.Mouse2;
            if (m.backButton.wasPressedThisFrame) return KeyCode.Mouse3;
            if (m.forwardButton.wasPressedThisFrame) return KeyCode.Mouse4;
        }
        var kb = Keyboard.current;
        if (kb == null) return KeyCode.None;
        foreach (KeyControl kc in kb.allKeys)
        {
            if (kc == null || !kc.wasPressedThisFrame || kc.keyCode == Key.Escape) continue;
            KeyCode code = ToKeyCode(kc.keyCode);
            if (code != KeyCode.None) return code;
        }
        return KeyCode.None;
#else
        if (!Input.anyKeyDown) return KeyCode.None;
        foreach (KeyCode k in allKeyCodes)
            if (k != KeyCode.Escape && Input.GetKeyDown(k)) return k;
        return KeyCode.None;
#endif
    }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
    static bool KeyHeld(KeyCode k)
    {
        var c = Control(k);
        return c != null && c.isPressed;
    }
    static bool KeyDown(KeyCode k)
    {
        var c = Control(k);
        return c != null && c.wasPressedThisFrame;
    }

    static ButtonControl Control(KeyCode k)
    {
        if (k == KeyCode.None) return null;
        if (k >= KeyCode.Mouse0 && k <= KeyCode.Mouse6)
        {
            var m = Mouse.current;
            if (m == null) return null;
            switch (k)
            {
                case KeyCode.Mouse0: return m.leftButton;
                case KeyCode.Mouse1: return m.rightButton;
                case KeyCode.Mouse2: return m.middleButton;
                case KeyCode.Mouse3: return m.backButton;
                case KeyCode.Mouse4: return m.forwardButton;
                default: return null;
            }
        }
        var kb = Keyboard.current;
        Key key = ToKey(k);
        return kb == null || key == Key.None ? null : kb[key];
    }

    static readonly Dictionary<KeyCode, Key> special = new Dictionary<KeyCode, Key>
    {
        { KeyCode.Return, Key.Enter }, { KeyCode.KeypadEnter, Key.NumpadEnter },
        { KeyCode.LeftControl, Key.LeftCtrl }, { KeyCode.RightControl, Key.RightCtrl },
        { KeyCode.LeftCommand, Key.LeftMeta }, { KeyCode.RightCommand, Key.RightMeta },
        { KeyCode.BackQuote, Key.Backquote }, { KeyCode.Print, Key.PrintScreen },
        { KeyCode.KeypadPlus, Key.NumpadPlus }, { KeyCode.KeypadMinus, Key.NumpadMinus },
        { KeyCode.KeypadMultiply, Key.NumpadMultiply }, { KeyCode.KeypadDivide, Key.NumpadDivide },
        { KeyCode.KeypadPeriod, Key.NumpadPeriod },
    };
    static Dictionary<Key, KeyCode> reverse;

    static Key ToKey(KeyCode k)
    {
        if (special.TryGetValue(k, out Key key)) return key;
        string n = k.ToString();
        if (n.StartsWith("Alpha")) n = "Digit" + n.Substring(5);
        else if (n.StartsWith("Keypad")) n = "Numpad" + n.Substring(6);
        return Enum.TryParse(n, out key) ? key : Key.None;
    }

    static KeyCode ToKeyCode(Key key)
    {
        if (reverse == null)
        {
            reverse = new Dictionary<Key, KeyCode>();
            foreach (KeyCode k in allKeyCodes)
            {
                if (k >= KeyCode.Mouse0) continue;
                Key mapped = ToKey(k);
                if (mapped != Key.None && !reverse.ContainsKey(mapped)) reverse[mapped] = k;
            }
        }
        return reverse.TryGetValue(key, out KeyCode code) ? code : KeyCode.None;
    }
#else
    static bool KeyHeld(KeyCode k) => k != KeyCode.None && Input.GetKey(k);
    static bool KeyDown(KeyCode k) => k != KeyCode.None && Input.GetKeyDown(k);
#endif

    // Keyboard + mouse only (no joystick buttons).
    static readonly KeyCode[] allKeyCodes = Array.FindAll((KeyCode[])Enum.GetValues(typeof(KeyCode)),
        k => k != KeyCode.None && k <= KeyCode.Mouse6);
}
