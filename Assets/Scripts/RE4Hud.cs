using UnityEngine;

/// <summary>
/// Shared look of the on-screen display: sizes that follow the screen height, soft dark backings so text reads over
/// bright walls, drop-shadowed text, thin notched bars, and the control list that shows at the start and on F1.
/// </summary>
public static class RE4Hud
{
    public static readonly Color Bone = new Color(0.93f, 0.91f, 0.85f), Dim = new Color(0.93f, 0.91f, 0.85f, 0.62f),
                                 Alarm = new Color(0.95f, 0.27f, 0.20f), Amber = new Color(0.94f, 0.70f, 0.25f), Good = new Color(0.52f, 0.78f, 0.48f);

    /// <summary>1 on a 1080-line screen; never so small that text stops being readable.</summary>
    public static float Scale => Mathf.Clamp(Screen.height / 1080f, 0.72f, 3f);

    static Font font;
    static GUIStyle text;
    static Texture2D soft;

    /// <summary>One line (or block) of text with a soft shadow. Sizes and offsets are in 1080p pixels, already scaled rects.</summary>
    public static void Text(Rect r, string s, float size, Color c, TextAnchor anchor = TextAnchor.UpperLeft, bool bold = false, bool wrap = false)
    {
        if (text == null)
        {
            text = new GUIStyle(GUI.skin.label) { richText = false, clipping = TextClipping.Overflow };
            text.padding = new RectOffset(0, 0, 0, 0);
            text.normal.textColor = Color.white;
            if (!font) font = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Avenir Next", "Segoe UI", "Roboto", "Noto Sans", "Helvetica Neue", "Arial" }, 16);
            if (font) text.font = font;
        }
        text.fontSize = Mathf.Max(9, Mathf.RoundToInt(size * Scale));
        text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        text.alignment = anchor;
        text.wordWrap = wrap;
        float o = Mathf.Max(1f, 1.5f * Scale);
        GUI.color = new Color(0f, 0f, 0f, 0.75f * c.a);
        GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), s, text);
        GUI.color = c;
        GUI.Label(r, s, text);
        GUI.color = Color.white;
    }

    public static void Fill(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    /// <summary>Dark smudge that fades out to every side.</summary>
    public static void Backing(Rect r, float strength)
    {
        if (!soft)
        {
            const int n = 64;
            soft = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float k = Mathf.Clamp01(1f - dx * dx) * Mathf.Clamp01(1f - dy * dy);
                    px[y * n + x] = new Color(0f, 0f, 0f, k * k * (3f - 2f * k));
                }
            soft.SetPixels(px);
            soft.Apply(false, true);
        }
        GUI.color = new Color(1f, 1f, 1f, strength);
        GUI.DrawTexture(r, soft);
        GUI.color = Color.white;
    }

    /// <summary>Thin bar with a dark track, a lighter top edge and <paramref name="notches"/> cuts through it.</summary>
    public static void Bar(Rect r, float frac, Color c, int notches = 0)
    {
        float e = Mathf.Max(1f, Scale);
        Fill(new Rect(r.x - e, r.y - e, r.width + 2f * e, r.height + 2f * e), new Color(0f, 0f, 0f, 0.55f));
        float w = r.width * Mathf.Clamp01(frac);
        Fill(new Rect(r.x, r.y, w, r.height), c * new Color(0.82f, 0.82f, 0.82f, 1f));
        Fill(new Rect(r.x, r.y, w, Mathf.Max(1f, r.height * 0.4f)), c);
        for (int i = 1; i < notches; i++) Fill(new Rect(r.x + r.width * i / notches - e, r.y, 2f * e, r.height), new Color(0f, 0f, 0f, 0.6f));
    }

    /// <summary>Weapon read-out, bottom right: name over a rule, then the big number and what's left in the bag.</summary>
    public static void Weapon(string name, string big, string small, bool alarm)
    {
        float s = Scale, right = Screen.width - 44f * s, y = Screen.height - 128f * s;
        Backing(new Rect(right - 330f * s, y - 40f * s, 420f * s, 190f * s), 0.55f);
        Text(new Rect(right - 400f * s, y, 400f * s, 24f * s), name.ToUpperInvariant(), 17f, Dim, TextAnchor.UpperRight);
        Fill(new Rect(right - 190f * s, y + 26f * s, 190f * s, Mathf.Max(1f, s)), new Color(Bone.r, Bone.g, Bone.b, 0.35f));
        float tail = small.Length > 0 ? (small.Length * 15f + 16f) * s : 0f;
        Text(new Rect(right - 400f * s, y + 30f * s, 400f * s - tail, 62f * s), big, big.Length > 4 ? 32f : 54f, alarm ? Alarm : Bone, TextAnchor.LowerRight, true);
        if (small.Length > 0) Text(new Rect(right - 200f * s, y + 28f * s, 200f * s, 56f * s), small, 26f, Dim, TextAnchor.LowerRight);
    }

    /// <summary>Health and knife, bottom left.</summary>
    public static void Health(int hp, int max)
    {
        float s = Scale, x = 44f * s, y = Screen.height - 62f * s, k = Mathf.Clamp01(hp / (float)Mathf.Max(1, max));
        Backing(new Rect(x - 90f * s, y - 60f * s, 480f * s, 130f * s), 0.5f);
        Color c = k > 0.6f ? Good : k > 0.3f ? Amber : Alarm;
        if (k <= 0.3f) c.a = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 7f);
        Bar(new Rect(x, y, 260f * s, 11f * s), k, c, 4);
        Text(new Rect(x + 274f * s, y - 9f * s, 90f * s, 28f * s), hp.ToString(), 22f, k > 0.3f ? Bone : Alarm, TextAnchor.MiddleLeft, true);
    }

    public static void Knife(float frac, bool broken, float repair)
    {
        float s = Scale, x = 44f * s, y = Screen.height - 80f * s;
        // about to go: amber with two parries left in it, then blinking red with one
        bool low = frac <= 0.3f, last = frac <= 0.12f;
        Color c = broken ? new Color(0.5f, 0.12f, 0.1f) : last ? Color.Lerp(new Color(0.55f, 0.14f, 0.1f), Alarm, 0.5f + 0.5f * Mathf.Sin(Time.time * 7f))
                : low ? new Color(0.95f, 0.66f, 0.24f) : new Color(0.72f, 0.77f, 0.83f);
        Bar(new Rect(x, y, 260f * s, 4f * s), broken ? 1f : frac, c);
        Text(new Rect(x + 274f * s, y - 9f * s, 260f * s, 22f * s), broken ? $"KNIFE BROKEN  {Mathf.CeilToInt(repair)}s" : last ? "KNIFE  ABOUT TO BREAK" : "KNIFE", 13f,
             broken || last ? Alarm : low ? c : Dim, TextAnchor.MiddleLeft);
    }

    /// <summary>Barricades carried, over the knife.</summary>
    public static void Barricades(int n)
    {
        float s = Scale, x = 44f * s, y = Screen.height - 116f * s;
        for (int i = 0; i < 3; i++) Fill(new Rect(x + i % 2 * 2f * s, y + (1f + i * 7f) * s, 24f * s, 4.5f * s), new Color(0.72f, 0.55f, 0.34f));
        Text(new Rect(x + 34f * s, y - 2f * s, 300f * s, 26f * s), "× " + n, 19f, Bone, TextAnchor.MiddleLeft, true);
        Text(new Rect(x + 76f * s, y - 2f * s, 300f * s, 26f * s), "BARRICADES  " + KeyBindings.Label(GameAction.Barricade), 13f, Dim, TextAnchor.MiddleLeft);
    }

    /// <summary>What a key would do right now, under the crosshair.</summary>
    public static void Prompt(string what) =>
        Text(new Rect(0f, Screen.height * 0.66f, Screen.width, 30f * Scale), what, 20f, new Color(1f, 0.92f, 0.7f), TextAnchor.MiddleCenter, true);

    /// <summary>Bar under the prompt: how sound the barricade in front of you is.</summary>
    public static void Gauge(float frac)
    {
        float s = Scale;
        Bar(new Rect(Screen.width * 0.5f - 80f * s, Screen.height * 0.66f + 36f * s, 160f * s, 6f * s), frac, frac > 0.6f ? Good : frac > 0.3f ? Amber : Alarm);
    }

    // ------------------------------------------------------------------ Controls

    const float IntroTime = 14f;
    static float introEnd = -1f;
    static bool open;

    /// <summary>Forget that the controls have been shown (new game).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetIntro() { introEnd = -1f; open = false; text = null; }

    /// <summary>Put the control list up again for a few seconds (the keys have changed).</summary>
    public static void ShowControls() => introEnd = Time.unscaledTime + IntroTime;

    /// <summary>
    /// The control list: up for the first few seconds, then only a one-line reminder that fades too; F1 brings it back.
    /// Until the mouse is captured, just the line that says how.
    /// </summary>
    /// <param name="own">Rows to show instead (the suit's keys).</param>
    public static void Controls(bool playing, (string key, string what)[] own = null)
    {
        if (RE4PauseMenu.IsPaused) return;
        float s = Scale;
        if (!playing)
        {
            Backing(new Rect(Screen.width * 0.5f - 300f * s, Screen.height * 0.62f - 40f * s, 600f * s, 110f * s), 0.8f);
            Text(new Rect(0f, Screen.height * 0.62f, Screen.width, 32f * s), "Click to play", 26f, Bone, TextAnchor.MiddleCenter, true);
            return;
        }
        if (introEnd < 0f) introEnd = Time.unscaledTime + IntroTime;
        var ev = Event.current;
        if (ev != null && ev.type == EventType.KeyDown && ev.keyCode == KeyCode.F1)
        {
            open = introEnd <= Time.unscaledTime && !open;
            introEnd = 0f;
            ev.Use();
        }
        float left = introEnd - Time.unscaledTime;
        float a = open ? 1f : Mathf.Clamp01(left / 1.2f);
        if (a <= 0f)
        {
            float hint = Mathf.Clamp01((left + 9f) / 1.5f);
            if (hint > 0f && introEnd > 0f) Text(new Rect(44f * s, 36f * s, 400f * s, 24f * s), "F1  controls", 15f, new Color(Bone.r, Bone.g, Bone.b, 0.5f * hint));
            return;
        }
        string L(GameAction g) => KeyBindings.Label(g);
        string move = L(GameAction.MoveForward) + L(GameAction.MoveLeft) + L(GameAction.MoveBack) + L(GameAction.MoveRight);
        var rows = own ?? new[]
        {
            (move, "move"), (L(GameAction.Sprint), "sprint"), (L(GameAction.Jump), "jump · vault · climb · through windows"), ("hold " + L(GameAction.Jump), "catch ledges, vault on the run"),
            (L(GameAction.Crouch), "crouch · dodge · slide when sprinting"), ("hold " + L(GameAction.Crouch), "in the air: land sliding"), ("hold " + L(GameAction.Grapple), "grappling hook"), (L(GameAction.Dash), "dash · twice: turn round"),
            ("", ""),
            (L(GameAction.Aim) + " + " + L(GameAction.Fire), "aim and shoot"), (L(GameAction.Reload), "reload"), (L(GameAction.Weapon4), "knife · " + L(GameAction.Aim) + " to parry"), (L(GameAction.Guard), "parry with any weapon"),
            (L(GameAction.Melee), "stab a stunned enemy (yellow)"), ("wheel", "change weapon"), (L(GameAction.Inventory), "case"), (L(GameAction.Interact), "take · trade"), (L(GameAction.Barricade), "barricade a door or window"),
            ("", ""),
            ("Esc", "pause, all keys"), ("F1", open ? "close" : "show this again"),
        };
        float x = 44f * s, y = 40f * s, line = 23f * s;
        Backing(new Rect(x - 130f * s, y - 70f * s, 640f * s, rows.Length * line + 130f * s), 0.6f * a);
        foreach (var (key, what) in rows)
        {
            if (key.Length == 0) { y += line * 0.45f; continue; }
            Text(new Rect(x, y, 150f * s, line), key, 15f, new Color(Amber.r, Amber.g, Amber.b, a), TextAnchor.UpperLeft, true);
            Text(new Rect(x + 130f * s, y, 330f * s, line), what, 15f, new Color(Bone.r, Bone.g, Bone.b, 0.85f * a));
            y += line;
        }
    }
}
