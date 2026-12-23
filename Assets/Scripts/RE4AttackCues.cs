using UnityEngine;

/// <summary>
/// Markers for attacks that are about to land, so you can read them in the dark, in a crowd or from behind.
/// - A swing is an orange CIRCLE with the guard key. A ring closes on it: press as they meet for a perfect parry.
///   The mark turns white for exactly as long as a press is perfect.
/// - A grab is a red DIAMOND with the crouch key: it can't be parried. Told apart by shape, not only by colour.
/// - Attackers you can't see get their mark at the edge of the view with an arrow towards them; it has no key on it
///   while they're too far round to parry (turn first).
/// - Grey: the knife is broken, so there is no parrying it (dash away).
/// "Attack markers" in the pause menu turns them off. The enemies' own tells (see <see cref="ZombieBody"/>) stay.
/// </summary>
public class RE4AttackCues : MonoBehaviour
{
    const string OnKey = "re4_attack_cues";
    static int on = -1;
    public static bool On
    {
        get { if (on < 0) on = PlayerPrefs.GetInt(OnKey, 1); return on == 1; }
        set { on = value ? 1 : 0; PlayerPrefs.SetInt(OnKey, on); }
    }

    static readonly Color Swing = new Color(1f, 0.56f, 0.1f), Grab = new Color(1f, 0.2f, 0.16f), Now = new Color(1f, 0.98f, 0.9f), Useless = new Color(0.62f, 0.62f, 0.62f);

    /// <summary>Radius of a mark, and how far out its ring starts, in 1080p pixels.</summary>
    const float Size = 29f, RingFrom = 70f;
    /// <summary>The ring starts closing this long before it meets the mark (seconds).</summary>
    const float RingTime = 0.62f;

    static Texture2D disc, circle, ring, diamond, diamondLine, arrow;
    RE4Player player;

    void Awake() => player = GetComponent<RE4Player>();

    void OnGUI()
    {
        if (!On || !player || !player.InputLocked || player.BuildMode || RE4PauseMenu.IsPaused || RE4Inventory.IsOpen) return;
        if (Event.current != null && Event.current.type != EventType.Repaint) return;
        foreach (var t in RE4Target.All)
            if (t.Threatens) Mark(t);
        GUI.color = Color.white;
    }

    void Mark(RE4Target t)
    {
        Camera cam = player.Cam;
        float s = RE4Hud.Scale, left = t.WindupLeft, since = t.WindupLength - left;
        bool grab = t.IsGrabAttack, knife = player.Knife && !player.Knife.IsBroken;

        // ---- where: over its head, or on an oval round the middle of the view, the way you'd have to turn
        Vector3 to = t.transform.position - player.transform.position;
        float turn = Vector3.SignedAngle(player.transform.forward, new Vector3(to.x, 0f, to.z), Vector3.up);
        Vector3 head = cam.WorldToScreenPoint(t.transform.position + Vector3.up * (t.Crawling ? 0.95f : 2.12f));
        float rim = 70f * s;
        bool seen = head.z > 0f && head.x > rim * 0.5f && head.x < Screen.width - rim * 0.5f;
        Vector2 at;
        if (seen) at = new Vector2(head.x, Mathf.Clamp(Screen.height - head.y, rim, Screen.height * 0.8f));
        else
        {
            float a = turn * Mathf.Deg2Rad;
            at = new Vector2(Screen.width * 0.5f + Mathf.Sin(a) * Screen.height * 0.56f, Screen.height * 0.5f - Mathf.Cos(a) * Screen.height * 0.34f);
        }

        // ---- what: a perfect parry (or a duck) would work right now
        bool reach = grab || player.Knife && Mathf.Abs(turn) <= player.Knife.parryAngle;
        bool now = grab ? left <= player.dodgeTime : knife && reach && t.BlowComing;
        float meet = grab ? 0f : t.StrikeLead * 0.5f;             // the ring meets a swing's mark mid-window: early or late by half of it is fine
        float show = Mathf.Clamp01(since / 0.12f);
        Color c = grab ? Grab : knife ? Swing : Useless;
        if (now) c = grab ? Color.Lerp(Grab, Now, 0.5f + 0.5f * Mathf.Sin(Time.time * 34f)) : Now;

        float r = Size * s * (now ? 1.16f : 1f);
        Draw(grab ? Diamond() : Disc(), at, r * 1.25f, new Color(0f, 0f, 0f, 0.55f * show));
        if (now) Draw(grab ? Diamond() : Disc(), at, r * 0.92f, new Color(c.r, c.g, c.b, 0.85f * show));
        Draw(grab ? DiamondLine() : Circle(), at, r, new Color(c.r, c.g, c.b, show));
        float closing = Mathf.Clamp01((left - meet) / RingTime);
        if (left > meet * 0.4f)
            Draw(grab ? DiamondLine() : Ring(), at, r + (RingFrom - Size) * s * closing + (closing > 0f ? 0f : (left - meet) * 40f * s), new Color(c.r, c.g, c.b, show * (1f - 0.55f * closing)));

        if (reach && (grab || knife))
        {
            string key = KeyBindings.Label(grab ? GameAction.Crouch : player.Knife.GuardAction);
            float w = 120f * s, size = key.Length <= 1 ? 25f : key.Length <= 3 ? 17f : 12f;
            Color ink = now ? new Color(0.08f, 0.05f, 0.03f, show) : new Color(1f, 1f, 1f, show);
            if (now) Label(new Rect(at.x - w * 0.5f, at.y - w * 0.5f, w, w), key, size, ink);
            else RE4Hud.Text(new Rect(at.x - w * 0.5f, at.y - w * 0.5f, w, w), key, size, ink, TextAnchor.MiddleCenter, true);
        }
        // (the word, once it's time: under the mark there's an enemy, so it goes on top)
        if (grab && left <= t.dodgePromptWindow && seen)
            RE4Hud.Text(new Rect(at.x - 100f * s, at.y - r * 1.25f - 40f * s, 200f * s, 26f * s), "DODGE", 19f, new Color(1f, 0.42f, 0.36f, show), TextAnchor.MiddleCenter, true);
        if (!seen)
        {
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(turn, at);
            Draw(Arrow(), at - new Vector2(0f, r * 1.25f + 20f * s), 24f * s, new Color(c.r, c.g, c.b, show));
            GUI.matrix = m;
        }
    }

    static GUIStyle ink;
    /// <summary>Dark text on a lit mark (the HUD's own text has a dark shadow, which would smear it).</summary>
    static void Label(Rect r, string s, float size, Color c)
    {
        if (ink == null) { ink = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow }; ink.normal.textColor = Color.white; }
        ink.fontSize = Mathf.Max(9, Mathf.RoundToInt(size * RE4Hud.Scale));
        GUI.color = c;
        GUI.Label(r, s, ink);
    }

    static void Draw(Texture2D tex, Vector2 at, float radius, Color c)
    {
        if (radius <= 1f) return;
        GUI.color = c;
        GUI.DrawTexture(new Rect(at.x - radius, at.y - radius, radius * 2f, radius * 2f), tex);
    }

    // ------------------------------------------------------------------ shapes, drawn once
    // Each takes a point (-1..1 across the picture, y down) and says how far inside the shape it is, in the same units.

    static Texture2D Disc() => disc ? disc : disc = Shape(p => 0.97f - p.magnitude);
    static Texture2D Circle() => circle ? circle : circle = Shape(p => 0.065f - Mathf.Abs(p.magnitude - 0.91f));
    static Texture2D Ring() => ring ? ring : ring = Shape(p => 0.03f - Mathf.Abs(p.magnitude - 0.95f));
    static Texture2D Diamond() => diamond ? diamond : diamond = Shape(p => (0.98f - Mathf.Abs(p.x) - Mathf.Abs(p.y)) * 0.707f);
    static Texture2D DiamondLine() => diamondLine ? diamondLine : diamondLine = Shape(p => 0.05f - Mathf.Abs(0.9f - Mathf.Abs(p.x) - Mathf.Abs(p.y)) * 0.707f);
    /// <summary>A chevron pointing up.</summary>
    static Texture2D Arrow() => arrow ? arrow : arrow = Shape(p => Mathf.Min(0.17f - Mathf.Abs(p.y + 0.35f - Mathf.Abs(p.x)) * 0.707f, 0.85f - Mathf.Abs(p.x)));

    static Texture2D Shape(System.Func<Vector2, float> inside)
    {
        const int n = 128;
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2((x + 0.5f) / n * 2f - 1f, 1f - (y + 0.5f) / n * 2f); // rows run bottom up
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f + inside(p) * n * 0.35f));
            }
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels(px);
        tex.Apply(false, true);
        return tex;
    }
}
