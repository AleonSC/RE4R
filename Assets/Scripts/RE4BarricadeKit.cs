using UnityEngine;

/// <summary>
/// The boards the player carries (dropped by zombies, see RE4AmmoBox). Face a door, arch or open window and press the
/// barricade key to nail one set across it; face your own barricade and press it again to take it down.
/// Self-installing: RE4Player adds it.
/// </summary>
public class RE4BarricadeKit : MonoBehaviour
{
    public const int Max = 10;

    public int Count { get; private set; }
    public static RE4BarricadeKit Instance { get; private set; }

    RE4Player player;
    RE4Opening at;             // the opening in front of the player

    void Awake() { Instance = this; player = GetComponent<RE4Player>(); }
    void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>Pick up n more. False if there's no room for any.</summary>
    public bool Add(int n)
    {
        if (Count >= Max) return false;
        Count = Mathf.Min(Max, Count + n);
        return true;
    }

    bool Playing => player.InputLocked && !player.BuildMode && !player.Suited && !RE4PauseMenu.IsPaused && !RE4Inventory.IsOpen;

    void Update()
    {
        at = null;
        if (!Playing || !player.Cam) return;
        at = RE4Opening.Facing(transform.position, player.Cam.transform.forward);
        if (!GameInput.BarricadePressed || player.ActionLocked) return;

        if (at == null) RE4AmmoBox.ShowNotice(Count > 0 ? "Face a door or an open window" : "No barricades");
        else if (at.Blocked)
        {
            bool good = at.Barricade.TakeDown();
            if (good && Add(1)) RE4AmmoBox.ShowNotice("Barricade taken down");
            else RE4AmmoBox.ShowNotice("Barricade torn down");
        }
        else if (Count <= 0) RE4AmmoBox.ShowNotice("No barricades");
        else if (InTheWay(at)) RE4AmmoBox.ShowNotice("Something's in the way");
        else
        {
            Count--;
            RE4Barricade.Place(at);
        }
    }

    /// <summary>The player or a zombie is standing in the opening, or climbing through it.</summary>
    bool InTheWay(RE4Opening o)
    {
        bool In(Vector3 p, float r) => Mathf.Abs(o.Depth(p)) < r && Mathf.Abs(o.Side(p)) < o.Width * 0.5f + 0.2f && o.Level(p);
        if (o.Busy || In(transform.position, 0.45f)) return true;
        foreach (var t in RE4Target.All)
            if (t && t.IsAlive && In(t.transform.position, 0.4f)) return true;
        return false;
    }

    void OnGUI()
    {
        if (player.BuildMode || player.Suited) return;
        if (Count > 0) RE4Hud.Barricades(Count);
        if (at == null || !Playing || (Count <= 0 && !at.Blocked)) return;
        string key = "[" + KeyBindings.Label(GameAction.Barricade) + "]  ";
        RE4Hud.Prompt(key + (at.Blocked ? "Take down the barricade" : at.Window ? "Barricade the window" : "Barricade the doorway"));
        if (at.Blocked) RE4Hud.Gauge(at.Barricade.Condition);
    }
}
