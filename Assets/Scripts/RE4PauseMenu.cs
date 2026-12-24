using UnityEngine;

/// <summary>
/// Esc pause menu (IMGUI) with a key rebinding screen.
/// Freezes time and audio, frees the mouse. Added automatically by RE4Player.
/// Bindings and look settings are saved via <see cref="KeyBindings"/>.
/// </summary>
public class RE4PauseMenu : MonoBehaviour
{
    public static bool IsPaused { get; private set; }

    enum Page { Main, Controls }
    Page page;

    // Rebinding state
    bool listening;
    GameAction listenAction;
    int listenSlot, listenFrame;
    bool swallowMouseUp; // the click that set a mouse binding mustn't also press a button
    string notice;
    float noticeUntil;

    Vector2 scroll;
    GUIStyle titleStyle, headerStyle, rowStyle, buttonStyle, keyStyle, keyActiveStyle, noticeStyle;
    Texture2D panelTex;

    static readonly string[] actionNames =
    {
        "Move forward", "Move back", "Move left", "Move right",
        "Sprint / open glider (in air)", "Jump / climb / glider (in air)", "Crouch / dodge / slide", "Dash (double-tap = quick turn)",
        "Aim / parry (knife equipped)", "Fire / knife slash (knife equipped)", "Reload", "Knife guard / parry (any weapon)", "Stab a stunned enemy / drop kick", "Grappling hook",
        "Pistol", "Shotgun", "Sniper rifle", "Knife", "TMP", "Bolt thrower", "Rocket launcher", "Grenade", "Flash grenade", "Incendiary grenade", "Magnum", "Semi-auto rifle",
        "Flashlight", "Open case (inventory)", "Interact / take weapon / trade", "Barricade a door or window", "Stormglass suit on / off",
    };

    void Update()
    {
        if (listening)
        {
            if (Time.frameCount == listenFrame) return;
            if (GameInput.EscapePressed) { listening = false; return; }
            KeyCode k = KeyBindings.AnyKeyDown();
            if (k == KeyCode.None) return;
            listening = false;
            swallowMouseUp = k >= KeyCode.Mouse0;
            if (k == KeyCode.Backspace) { KeyBindings.Set(listenAction, listenSlot, KeyCode.None); return; }
            GameAction? stolen = KeyBindings.Set(listenAction, listenSlot, k);
            if (stolen.HasValue)
                ShowNotice($"{KeyBindings.KeyName(k)} was unbound from \"{actionNames[(int)stolen.Value]}\"");
            return;
        }

        if (!GameInput.EscapePressed) return;
        if (RE4Inventory.IsOpen || RE4Inventory.ClosedFrame == Time.frameCount) return; // Esc closes the case first
        if (RE4MapEditor.ConsumesEscape || RE4MapEditor.ClosedFrame == Time.frameCount) return; // ...and the build menu / axis move / paste
        if (!IsPaused) Pause();
        else if (page == Page.Controls) page = Page.Main;
        else Resume();
    }

    void LateUpdate()
    {
        // Slow-mo coroutines restore timeScale on real time; keep the game frozen while paused.
        if (IsPaused) Time.timeScale = 0f;
    }

    void OnApplicationFocus(bool focus)
    {
        if (!focus && !IsPaused && !RE4Inventory.IsOpen && !RE4MapEditor.WantsCursor && Application.isPlaying) Pause();
    }

    void OnDisable()
    {
        if (IsPaused) { IsPaused = false; Time.timeScale = 1f; AudioListener.pause = false; }
    }

    public void Pause()
    {
        IsPaused = true;
        page = Page.Main;
        listening = false;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        RE4Player.LockCursor(false);
    }

    public void Resume()
    {
        IsPaused = false;
        listening = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        RE4Player.LockCursor(true);
    }

    void ShowNotice(string text)
    {
        notice = text;
        noticeUntil = Time.unscaledTime + 3f;
    }

    // ---------------- GUI ----------------

    void InitStyles()
    {
        if (titleStyle != null) return;
        panelTex = new Texture2D(1, 1);
        panelTex.SetPixel(0, 0, new Color(0.06f, 0.06f, 0.07f, 0.92f));
        panelTex.Apply();

        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        titleStyle.normal.textColor = new Color(0.85f, 0.12f, 0.1f);
        headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
        headerStyle.normal.textColor = new Color(1f, 1f, 1f, 0.55f);
        rowStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleLeft };
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 20, fontStyle = FontStyle.Bold };
        keyStyle = new GUIStyle(GUI.skin.button) { fontSize = 16 };
        keyActiveStyle = new GUIStyle(keyStyle) { fontStyle = FontStyle.Bold };
        keyActiveStyle.normal.textColor = keyActiveStyle.hover.textColor = new Color(1f, 0.8f, 0.2f);
        noticeStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        noticeStyle.normal.textColor = new Color(1f, 0.75f, 0.3f);
    }

    void OnGUI()
    {
        if (!IsPaused) return;
        GUI.depth = -100;
        InitStyles();
        if (swallowMouseUp && Event.current.type == EventType.MouseUp) { swallowMouseUp = false; Event.current.Use(); }

        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        if (page == Page.Main) DrawMain();
        else DrawControls();
    }

    void DrawMain()
    {
        float w = 340f, h = 340f;
        var r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
        GUI.DrawTexture(r, panelTex);
        GUILayout.BeginArea(new Rect(r.x + 30, r.y + 20, w - 60, h - 40));
        GUILayout.Label("PAUSED", titleStyle, GUILayout.Height(70));
        GUILayout.Space(16);
        if (GUILayout.Button("Resume", buttonStyle, GUILayout.Height(48))) Resume();
        GUILayout.Space(8);
        if (GUILayout.Button("Controls", buttonStyle, GUILayout.Height(48))) { page = Page.Controls; scroll = Vector2.zero; }
        GUILayout.Space(8);
        if (GUILayout.Button("Quit", buttonStyle, GUILayout.Height(48))) Quit();
        GUILayout.EndArea();
    }

    void DrawControls()
    {
        float w = Mathf.Min(640f, Screen.width - 40f), h = Mathf.Min(720f, Screen.height - 40f);
        var r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
        GUI.DrawTexture(r, panelTex);
        GUILayout.BeginArea(new Rect(r.x + 24, r.y + 14, w - 48, h - 28));

        GUILayout.Label("CONTROLS", titleStyle, GUILayout.Height(56));

        // Look settings
        GUILayout.Label("MOUSE", headerStyle);
        GUILayout.BeginHorizontal();
        GUILayout.Label($"Look sensitivity  {KeyBindings.LookScale:0.00}×", rowStyle, GUILayout.Width(230), GUILayout.Height(28));
        float s = GUILayout.HorizontalSlider(KeyBindings.LookScale, 0.1f, 3f, GUILayout.ExpandWidth(true));
        GUILayout.Space(4);
        GUILayout.EndHorizontal();
        if (!Mathf.Approximately(s, KeyBindings.LookScale)) KeyBindings.LookScale = Mathf.Round(s * 20f) / 20f;
        bool inv = GUILayout.Toggle(KeyBindings.InvertY, "  Invert Y", GUILayout.Height(26));
        if (inv != KeyBindings.InvertY) KeyBindings.InvertY = inv;

        // Horde settings
        GUILayout.Space(6);
        GUILayout.Label("GAME", headerStyle);
        GUILayout.BeginHorizontal();
        GUILayout.Label($"Max zombies  {RE4ZombieSpawner.MaxZombies}", rowStyle, GUILayout.Width(230), GUILayout.Height(28));
        float mz = GUILayout.HorizontalSlider(RE4ZombieSpawner.MaxZombies, 1f, RE4ZombieSpawner.MaxZombiesLimit, GUILayout.ExpandWidth(true));
        GUILayout.Space(4);
        GUILayout.EndHorizontal();
        if (Mathf.RoundToInt(mz) != RE4ZombieSpawner.MaxZombies) RE4ZombieSpawner.MaxZombies = Mathf.RoundToInt(mz);
        bool day = GUILayout.Toggle(RE4TimeOfDay.Daytime, "  Daytime", GUILayout.Height(26));
        if (day != RE4TimeOfDay.Daytime) RE4TimeOfDay.Daytime = day;
        bool cues = GUILayout.Toggle(RE4AttackCues.On, "  Attack markers (when to parry, when to duck, and attackers behind you)", GUILayout.Height(26));
        if (cues != RE4AttackCues.On) RE4AttackCues.On = cues;
        bool fx = GUILayout.Toggle(RE4PostFx.On, "  Film effects (bloom, contact shadows, colour grade: turn off for more speed)", GUILayout.Height(26));
        if (fx != RE4PostFx.On) RE4PostFx.On = fx;
        GUI.enabled = fx;
        GUILayout.BeginHorizontal();
        GUILayout.Label($"Brightness  {RE4PostFx.Brightness:0.00}×", rowStyle, GUILayout.Width(230), GUILayout.Height(28));
        float bright = GUILayout.HorizontalSlider(RE4PostFx.Brightness, 0.5f, 2.5f, GUILayout.ExpandWidth(true));
        if (!Mathf.Approximately(bright, RE4PostFx.Brightness)) RE4PostFx.Brightness = bright;
        GUILayout.EndHorizontal();
        GUI.enabled = true;
        bool ed = GUILayout.Toggle(RE4MapEditor.Enabled, "  Map editor (build mode: weapons holstered, place / shape / move meshes)", GUILayout.Height(26));
        if (ed != RE4MapEditor.Enabled) RE4MapEditor.Enabled = ed;

        GUILayout.Space(8);
        GUILayout.BeginHorizontal();
        GUILayout.Label("KEYS", headerStyle, GUILayout.ExpandWidth(true));
        GUILayout.Label("PRIMARY", headerStyle, GUILayout.Width(130));
        GUILayout.Label("SECONDARY", headerStyle, GUILayout.Width(130));
        GUILayout.EndHorizontal();

        scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
        foreach (GameAction a in KeyBindings.AllActions)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(actionNames[(int)a], rowStyle, GUILayout.ExpandWidth(true), GUILayout.Height(30));
            for (int slot = 0; slot < KeyBindings.Slots; slot++)
            {
                bool active = listening && listenAction == a && listenSlot == slot;
                string label = active ? "press a key…" : KeyBindings.KeyName(KeyBindings.Get(a, slot));
                if (GUILayout.Button(label, active ? keyActiveStyle : keyStyle, GUILayout.Width(126), GUILayout.Height(30)) && !listening)
                {
                    listening = true;
                    listenAction = a;
                    listenSlot = slot;
                    listenFrame = Time.frameCount;
                }
            }
            GUILayout.EndHorizontal();
        }
        GUILayout.Label("Pause  —  Esc (fixed)", headerStyle);
        GUILayout.EndScrollView();

        string hint = listening ? "Press a key or mouse button.  Backspace = clear,  Esc = cancel"
                    : Time.unscaledTime < noticeUntil ? notice
                    : "Click a slot to rebind it.";
        GUILayout.Label(hint, noticeStyle, GUILayout.Height(26));

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Reset to defaults", buttonStyle, GUILayout.Height(42)) && !listening)
        {
            KeyBindings.ResetToDefaults();
            ShowNotice("Controls reset to defaults");
        }
        GUILayout.Space(10);
        if (GUILayout.Button("Back", buttonStyle, GUILayout.Height(42)) && !listening) page = Page.Main;
        GUILayout.EndHorizontal();

        GUILayout.EndArea();
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
