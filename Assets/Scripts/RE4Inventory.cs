using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The player's case: a 10 x 7 grid that holds weapons and ammo, each item taking a fixed block of cells
/// (handgun 3x2, rifles 7x2, a box of rounds 1x1 ...). Lives on the camera object next to the RE4Guns.
///
/// The guns keep their own counts (reserveAmmo, mineReserve; throwables Ammo + reserveAmmo) and the case
/// follows them every frame: reloading empties stacks, pickups fill them. Pickups only take what fits
/// (<see cref="RoomFor"/>). A gun can only be equipped while it is in the case (RE4Gun.owned).
///
/// Everything in it shows its picture (<see cref="RE4ItemIcons"/>), a big one in the panel for what's picked.
///
/// Tab / I opens it (the game pauses): click an item to pick it up, click to put it down (dragging works too),
/// R or right-click turns it, drop a stack on a stack of the same ammo to merge. Weapons dropped on the
/// ground go in a <see cref="RE4WeaponCase"/>. G at a weapon case takes the weapon; if it doesn't fit,
/// the case opens with the weapon waiting beside it.
///
/// It holds the player's money too. G at the <see cref="RE4Trader"/> opens the trade screen: his wares on one tab
/// (he asks twice what he pays), the case to sell from on the other.
/// </summary>
public class RE4Inventory : MonoBehaviour
{
    public const int Cols = 10, Rows = 7;

    public static RE4Inventory Instance { get; private set; }
    public static bool IsOpen => Instance && Instance.open;
    /// <summary>Frame the case closed on, so the same Esc doesn't also open the pause menu.</summary>
    public static int ClosedFrame { get; private set; } = -1;

    class Item
    {
        public RE4Gun gun;
        public bool weapon, mines;
        public int count, x, y, w0, h0;
        public bool rot;
        public int W => rot ? h0 : w0;
        public int H => rot ? w0 : h0;
    }

    readonly List<Item> items = new List<Item>();
    readonly List<Item> scratch = new List<Item>();
    RE4Gun[] guns;
    RE4WeaponSwitcher switcher;
    RE4Player player;
    bool open, ready, trading, atTrader;
    bool buying = true;               // the trade screen's tab; it opens on the one used last

    /// <summary>What the player has to spend (coins off dead enemies, things sold to the trader).</summary>
    public int Money { get; private set; }
    int earned;                       // shown beside the total for a moment
    float earnedUntil;

    // Case screen state
    Item selected, held, pending;     // held: lifted to move; pending: weapon waiting beside the case
    int fromX, fromY, grabX, grabY;   // where `held` came from, and which of its cells the mouse holds
    bool fromRot, dragging;
    int dragCellX, dragCellY;
    RE4WeaponCase pendingCase, prompt;
    Item confirm;                     // weapon whose Sell button has been pressed once
    readonly List<Item> wares = new List<Item>(); // what the trader has for sale; no gun: first aid
    Item ware;                        // the one picked
    Sfx.Bank moveSfx, takeSfx, coinSfx;

    // GUI
    Rect gridRect, pendingRect;
    float cell;
    static Texture2D white;
    GUIStyle titleStyle, moneyStyle, nameStyle, countStyle, infoStyle, promptStyle, buttonStyle, hintStyle;

    // ------------------------------------------------------------------ item table

    static Vector2Int WeaponSize(RE4Gun.Kind k)
    {
        switch (k)
        {
            case RE4Gun.Kind.Shotgun: return new Vector2Int(6, 2);
            case RE4Gun.Kind.Sniper: return new Vector2Int(7, 2);
            case RE4Gun.Kind.Rifle: return new Vector2Int(7, 2);
            case RE4Gun.Kind.BoltThrower: return new Vector2Int(4, 3);
            case RE4Gun.Kind.RocketLauncher: return new Vector2Int(8, 2);
            default: return new Vector2Int(3, 2); // handgun, magnum, TMP
        }
    }

    static Vector2Int AmmoSize(RE4Gun.Kind k, bool mines)
    {
        if (mines) return new Vector2Int(1, 1);
        switch (k)
        {
            case RE4Gun.Kind.TMP: case RE4Gun.Kind.BoltThrower:
            case RE4Gun.Kind.Grenade: case RE4Gun.Kind.FlashGrenade: case RE4Gun.Kind.IncendiaryGrenade:
                return new Vector2Int(1, 2);
            case RE4Gun.Kind.RocketLauncher: return new Vector2Int(2, 1);
            default: return new Vector2Int(1, 1);
        }
    }

    /// <summary>Most of one kind that fits in one stack.</summary>
    static int Cap(RE4Gun.Kind k, bool mines)
    {
        if (mines) return 5;
        switch (k)
        {
            case RE4Gun.Kind.Pistol: return 50;
            case RE4Gun.Kind.Shotgun: return 15;
            case RE4Gun.Kind.Sniper: return 10;
            case RE4Gun.Kind.TMP: return 100;
            case RE4Gun.Kind.BoltThrower: return 10;
            case RE4Gun.Kind.RocketLauncher: return 1;
            case RE4Gun.Kind.Magnum: return 10;
            case RE4Gun.Kind.Rifle: return 20;
            default: return 3; // grenades
        }
    }

    /// <summary>What the trader pays for a weapon.</summary>
    static int WeaponPrice(RE4Gun.Kind k)
    {
        switch (k)
        {
            case RE4Gun.Kind.Pistol: return 2000;
            case RE4Gun.Kind.BoltThrower: return 3500;
            case RE4Gun.Kind.TMP: return 4000;
            case RE4Gun.Kind.Shotgun: return 4000;
            case RE4Gun.Kind.Sniper: return 5000;
            case RE4Gun.Kind.Rifle: return 6000;
            case RE4Gun.Kind.Magnum: return 8000;
            case RE4Gun.Kind.RocketLauncher: return 10000;
            default: return 0; // throwables are never weapons in the case
        }
    }

    /// <summary>What he pays for one round, bolt or grenade.</summary>
    static int AmmoPrice(RE4Gun.Kind k, bool mines)
    {
        if (mines) return 150;
        switch (k)
        {
            case RE4Gun.Kind.TMP: return 5;
            case RE4Gun.Kind.Pistol: return 10;
            case RE4Gun.Kind.Shotgun: return 40;
            case RE4Gun.Kind.Rifle: return 50;
            case RE4Gun.Kind.BoltThrower: return 50;
            case RE4Gun.Kind.Sniper: return 80;
            case RE4Gun.Kind.Magnum: return 120;
            case RE4Gun.Kind.RocketLauncher: return 1500;
            case RE4Gun.Kind.FlashGrenade: return 250;
            default: return 300; // hand and incendiary grenades
        }
    }

    static int PriceOf(Item it) => it.weapon ? WeaponPrice(it.gun.kind) : AmmoPrice(it.gun.kind, it.mines);

    const int AidPrice = 600, AidHeal = 50; // first aid is used on the spot, like the kits enemies drop

    /// <summary>What the trader asks: twice what he pays.</summary>
    static int Asks(Item it) => it.gun ? PriceOf(it) * 2 : AidPrice;

    static string Cash(int n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " ptas";

    static string NameOf(Item it)
    {
        if (!it.gun) return "FIRST AID";
        if (it.weapon || it.gun.IsThrowable) return it.gun.displayName;
        if (it.mines) return "MINE BOLTS";
        switch (it.gun.kind)
        {
            case RE4Gun.Kind.Pistol: return "HANDGUN AMMO";
            case RE4Gun.Kind.Shotgun: return "SHOTGUN SHELLS";
            case RE4Gun.Kind.Sniper: return "SNIPER ROUNDS";
            case RE4Gun.Kind.TMP: return "SMG AMMO";
            case RE4Gun.Kind.BoltThrower: return "BOLTS";
            case RE4Gun.Kind.RocketLauncher: return "ROCKET";
            case RE4Gun.Kind.Magnum: return "MAGNUM ROUNDS";
            case RE4Gun.Kind.Rifle: return "RIFLE AMMO";
        }
        return "AMMO";
    }

    static string InfoOf(Item it)
    {
        var g = it.gun;
        if (it.weapon) return $"Loaded {g.Ammo} / {g.magazineSize}.  Ammo in case: {g.CaseCount(false)}" +
                              (g.kind == RE4Gun.Kind.BoltThrower ? $", mines {g.mineReserve}" : "");
        if (g.IsThrowable) return $"{it.count} in this stack ({Cap(g.kind, false)} max).";
        string forGun = it.mines ? "Bolt thrower, explodes on a timer." : "For the " + g.displayName + ".";
        return $"{it.count} / {Cap(g.kind, it.mines)}.  {forGun}";
    }

    static Color ColorOf(Item it)
    {
        if (!it.gun) return new Color(0.4f, 0.42f, 0.41f);
        if (it.weapon) return new Color(0.27f, 0.3f, 0.34f);
        if (it.mines) return new Color(0.42f, 0.16f, 0.14f);
        return Color.Lerp(RE4AmmoBox.ColorFor(it.gun.kind), Color.black, 0.35f);
    }

    bool IsStack(Item it, RE4Gun g, bool mines) => !it.weapon && it.gun == g && it.mines == mines;

    // ------------------------------------------------------------------ lifecycle

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (open) Close();
        if (Instance == this) Instance = null;
    }

    void Start() => EnsureReady();

    void EnsureReady()
    {
        if (ready) return;
        player = GetComponentInParent<RE4Player>();
        guns = GetComponents<RE4Gun>();
        switcher = GetComponent<RE4WeaponSwitcher>();
        moveSfx = Sfx.Holster();
        takeSfx = Sfx.PickupSound(Sfx.Pickup.Rifle);
        coinSfx = Sfx.PickupSound(Sfx.Pickup.Money);
        RE4ItemIcons.Prepare(guns, GetComponent<RE4Knife>());
        ready = true;
        SyncAll();
    }

    void Update()
    {
        if (!ready || !player) return;
        if (open) { UpdateOpen(); return; }
        prompt = null;
        atTrader = false;
        if (RE4PauseMenu.IsPaused || RE4MapEditor.WantsCursor || player.Suited) return;
        atTrader = RE4Trader.InReach(player.transform.position, player.Cam.transform.forward);
        if (!atTrader) prompt = RE4WeaponCase.Nearest(player.transform.position, player.Cam.transform.forward);
        if (GameInput.InventoryPressed) Open();
        else if (!player.InputLocked || !GameInput.InteractPressed) return;
        else if (atTrader) Open(trade: true);
        else if (prompt) Take(prompt);
    }

    void LateUpdate()
    {
        if (!ready) return;
        if (!open) { SyncAll(); return; }
        Time.timeScale = 0f; // slow-mo coroutines restore it on real time
        RE4ItemIcons.Work();
    }

    void Open(bool trade = false)
    {
        open = true;
        trading = trade;
        confirm = null;
        selected = held = ware = null;
        if (trade) Restock();
        dragging = false;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        RE4Player.LockCursor(false);
    }

    void Close()
    {
        if (held != null) CancelHeld();
        pending = null;        // a weapon that didn't fit stays in its case on the ground
        pendingCase = null;
        selected = null;
        open = false;
        ClosedFrame = Time.frameCount;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        RE4Player.LockCursor(true);
    }

    void UpdateOpen()
    {
        if (GameInput.InventoryPressed || (trading && GameInput.InteractPressed)) { Close(); return; }
        if (GameInput.EscapePressed)
        {
            if (held != null) CancelHeld(); // Esc puts back what you're holding first
            else Close();
            return;
        }
        if (held != null && GameInput.ReloadPressed) Turn(held);
    }

    // ------------------------------------------------------------------ grid

    bool Fits(int x, int y, int w, int h, Item ignore = null)
    {
        if (x < 0 || y < 0 || x + w > Cols || y + h > Rows) return false;
        foreach (var it in items)
            if (it != ignore && x < it.x + it.W && it.x < x + w && y < it.y + it.H && it.y < y + h) return false;
        return true;
    }

    /// <summary>First free spot, row by row from the top left; tries the item turned if it doesn't fit as is.</summary>
    bool FindSpace(int w0, int h0, out int x, out int y, out bool rot)
    {
        for (int pass = 0; pass < (w0 == h0 ? 1 : 2); pass++)
        {
            int w = pass == 0 ? w0 : h0, h = pass == 0 ? h0 : w0;
            for (y = 0; y < Rows; y++)
                for (x = 0; x < Cols; x++)
                    if (Fits(x, y, w, h)) { rot = pass == 1; return true; }
        }
        x = y = 0;
        rot = false;
        return false;
    }

    Item ItemAt(int cx, int cy)
    {
        foreach (var it in items)
            if (cx >= it.x && cx < it.x + it.W && cy >= it.y && cy < it.y + it.H) return it;
        return null;
    }

    Item WeaponItem(RE4Gun g)
    {
        foreach (var it in items) if (it.weapon && it.gun == g) return it;
        return null;
    }

    RE4Gun GunOf(RE4Gun.Kind k)
    {
        foreach (var g in guns) if (g && g.kind == k) return g;
        return null;
    }

    void Remove(Item it)
    {
        items.Remove(it);
        if (selected == it) selected = null;
    }

    // ------------------------------------------------------------------ keeping in step with the guns

    void SyncAll()
    {
        foreach (var g in guns) if (g && !g.IsThrowable) SyncWeapon(g); // weapons first: they get the top-left spots
        foreach (var g in guns)
        {
            if (!g) continue;
            Sync(g, false);
            if (g.kind == RE4Gun.Kind.BoltThrower) Sync(g, true);
        }
    }

    void SyncWeapon(RE4Gun g)
    {
        var it = WeaponItem(g);
        if (g.owned && it == null)
        {
            var size = WeaponSize(g.kind);
            if (FindSpace(size.x, size.y, out int x, out int y, out bool rot))
                items.Add(new Item { gun = g, weapon = true, x = x, y = y, w0 = size.x, h0 = size.y, rot = rot });
            else
            {
                g.owned = false;
                DropToGround(g, true, false, 0);
                Notice($"No room in the case for the {g.displayName}");
            }
        }
        else if (!g.owned && it != null) Remove(it);
    }

    /// <summary>Make the stacks of g's ammo (or mine bolts) add up to what the gun has. What doesn't fit is dropped.</summary>
    void Sync(RE4Gun g, bool mines)
    {
        int target = g.CaseCount(mines), have = 0;
        var stacks = scratch;
        stacks.Clear();
        foreach (var it in items) if (IsStack(it, g, mines)) { stacks.Add(it); have += it.count; }
        if (target == have) return;

        if (target < have)
        {
            // Spent: take from the smallest stacks so full ones stay full.
            stacks.Sort((a, b) => a.count.CompareTo(b.count));
            int less = have - target;
            foreach (var it in stacks)
            {
                int t = Mathf.Min(less, it.count);
                it.count -= t;
                less -= t;
                if (it.count == 0) Remove(it);
                if (less == 0) break;
            }
            return;
        }

        int extra = target - have, cap = Cap(g.kind, mines);
        stacks.Sort((a, b) => b.count.CompareTo(a.count)); // top up the fullest first
        foreach (var it in stacks)
        {
            int t = Mathf.Min(extra, cap - it.count);
            if (t > 0) { it.count += t; extra -= t; }
        }
        var size = AmmoSize(g.kind, mines);
        while (extra > 0 && FindSpace(size.x, size.y, out int x, out int y, out bool rot))
        {
            int t = Mathf.Min(extra, cap);
            items.Add(new Item { gun = g, mines = mines, count = t, x = x, y = y, w0 = size.x, h0 = size.y, rot = rot });
            extra -= t;
        }
        if (extra > 0)
        {
            g.SetCaseCount(mines, target - extra);
            DropToGround(g, false, mines, extra);
            Notice("No room in the case: left it on the ground");
        }
    }

    /// <summary>
    /// How many more of g's ammo (or mine bolts) the case can take: space left in its stacks plus new stacks
    /// in the free cells. Unlimited without a case; nothing while the case screen is open.
    /// </summary>
    public static int RoomFor(RE4Gun g, bool mines)
    {
        var inv = Instance;
        if (!inv || !g) return int.MaxValue;
        if (inv.open) return 0;
        inv.EnsureReady();
        return inv.Room(g, mines);
    }

    int Room(RE4Gun g, bool mines)
    {
        Sync(g, mines);
        int cap = Cap(g.kind, mines), room = 0;
        foreach (var it in items) if (IsStack(it, g, mines)) room += cap - it.count;
        var size = AmmoSize(g.kind, mines);
        var temp = new List<Item>();
        while (room < 10000 && FindSpace(size.x, size.y, out int x, out int y, out bool rot))
        {
            var t = new Item { gun = g, mines = mines, x = x, y = y, w0 = size.x, h0 = size.y, rot = rot };
            items.Add(t);
            temp.Add(t);
            room += cap;
        }
        foreach (var t in temp) items.Remove(t);
        return room;
    }

    public static void NoRoom() => Notice("No room in the case");

    public static void Notice(string text) => RE4AmmoBox.ShowNotice(text);

    // ------------------------------------------------------------------ actions

    /// <summary>G at a weapon case: in the case if it fits, otherwise open the case with the weapon beside it.</summary>
    void Take(RE4WeaponCase c)
    {
        var g = GunOf(c.kind);
        if (!g) return;
        if (g.owned) { Notice($"You already carry the {g.displayName}"); return; }
        var size = WeaponSize(g.kind);
        var it = new Item { gun = g, weapon = true, w0 = size.x, h0 = size.y };
        if (FindSpace(size.x, size.y, out int x, out int y, out bool rot))
        {
            it.x = x; it.y = y; it.rot = rot;
            items.Add(it);
            Received(g, c);
            return;
        }
        Open();
        pending = it;
        pendingCase = c;
        selected = it;
        Notice($"No room for the {g.displayName}: make space, then put it in");
    }

    void Received(RE4Gun g, RE4WeaponCase c)
    {
        g.owned = true;
        if (c) Destroy(c.gameObject);
        Sfx.Play2D(takeSfx.Next());
        if (g.kind == RE4Gun.Kind.BoltThrower && g.mineReserve == 0 && !open)
            g.mineReserve = Mathf.Min(3, RoomFor(g, true)); // comes with a few mine bolts
        int idx = System.Array.IndexOf(guns, g);
        int key = idx < 3 ? idx : idx + 1; // key 4 is the knife
        string label = key >= 0 && key < 12 ? KeyBindings.Label((GameAction)((int)GameAction.Weapon1 + key)) : "?";
        Notice($"{g.displayName} in the case  ·  [{label}] to equip");
    }

    void Lift(Item it, int cx, int cy)
    {
        held = it;
        selected = it;
        fromX = it.x; fromY = it.y; fromRot = it.rot;
        if (it == pending) { grabX = it.W / 2; grabY = it.H / 2; }
        else
        {
            items.Remove(it);
            grabX = Mathf.Clamp(cx - it.x, 0, it.W - 1);
            grabY = Mathf.Clamp(cy - it.y, 0, it.H - 1);
        }
        Sfx.Play2D(moveSfx.Next(), 0.6f);
    }

    void CancelHeld()
    {
        if (held == null) return;
        if (held != pending)
        {
            held.x = fromX; held.y = fromY; held.rot = fromRot;
            items.Add(held);
        }
        held = null;
        dragging = false;
    }

    /// <summary>Put `held` down at cell (cx, cy) under the mouse: place, or merge into a stack of the same ammo.</summary>
    bool PutDown(int cx, int cy)
    {
        if (held == null) return false;
        int ax = cx - grabX, ay = cy - grabY;
        if (Fits(ax, ay, held.W, held.H))
        {
            held.x = ax; held.y = ay;
            items.Add(held);
            var placed = held;
            held = null;
            dragging = false;
            selected = placed;
            if (placed == pending)
            {
                pending = null;
                var c = pendingCase;
                pendingCase = null;
                Received(placed.gun, c);
            }
            else Sfx.Play2D(moveSfx.Next(), 0.6f);
            return true;
        }
        var under = ItemAt(cx, cy);
        if (under != null && !held.weapon && IsStack(under, held.gun, held.mines))
        {
            int t = Mathf.Min(held.count, Cap(under.gun.kind, under.mines) - under.count);
            if (t <= 0) return false;
            under.count += t;
            held.count -= t;
            Sfx.Play2D(moveSfx.Next(), 0.6f);
            if (held.count == 0) { held = null; dragging = false; selected = under; }
            return true;
        }
        return false;
    }

    /// <summary>Turn an item a quarter: the held one freely, a placed one only if it still fits where it is.</summary>
    void Turn(Item it)
    {
        if (it.w0 == it.h0) return;
        if (it == held)
        {
            it.rot = !it.rot;
            int gx = grabX; grabX = grabY; grabY = gx;
            grabX = Mathf.Clamp(grabX, 0, it.W - 1);
            grabY = Mathf.Clamp(grabY, 0, it.H - 1);
            return;
        }
        it.rot = !it.rot;
        if (!Fits(it.x, it.y, it.W, it.H, it)) { it.rot = !it.rot; Notice("No room to turn it there"); }
        else Sfx.Play2D(moveSfx.Next(), 0.6f);
    }

    /// <summary>Out of the case onto the ground in front of the player.</summary>
    void Discard(Item it)
    {
        if (it == pending) return;
        if (it == held) { held = null; dragging = false; }
        else Remove(it);
        if (selected == it) selected = null;
        var g = it.gun;
        if (it.weapon)
        {
            g.owned = false;
            DropToGround(g, true, false, 0);
        }
        else
        {
            g.SetCaseCount(it.mines, g.CaseCount(it.mines) - it.count);
            DropToGround(g, false, it.mines, it.count);
        }
        Sfx.Play2D(moveSfx.Next(), 0.6f);
    }

    /// <summary>Money in, from a pickup or a sale.</summary>
    public static void Earn(int amount)
    {
        var inv = Instance;
        if (!inv) return;
        inv.Money += amount;
        inv.earned = (Time.unscaledTime < inv.earnedUntil ? inv.earned : 0) + amount; // a few in a row add up
        inv.earnedUntil = Time.unscaledTime + 2f;
    }

    /// <summary>To the trader: a weapon, or n of a stack.</summary>
    void Sell(Item it, int n)
    {
        var g = it.gun;
        if (it.weapon) { n = 1; g.owned = false; }
        else
        {
            n = Mathf.Min(n, it.count);
            it.count -= n;
            g.SetCaseCount(it.mines, g.CaseCount(it.mines) - n);
        }
        if (it.weapon || it.count == 0) Remove(it);
        confirm = null;
        Earn(PriceOf(it) * n);
        Sfx.Play2D(coinSfx.Next());
        Restock();
    }

    /// <summary>
    /// The trader's wares: every weapon you don't carry, ammo for those you do, grenades and first aid.
    /// He never runs out. A weapon he sells is his own: the one lying in the city stays there.
    /// </summary>
    void Restock()
    {
        var was = ware;
        wares.Clear();
        foreach (var g in guns) if (g && !g.IsThrowable && !g.owned) wares.Add(new Item { gun = g, weapon = true });
        foreach (var g in guns)
        {
            if (!g || g.IsThrowable || !g.owned) continue;
            wares.Add(new Item { gun = g });
            if (g.kind == RE4Gun.Kind.BoltThrower) wares.Add(new Item { gun = g, mines = true });
        }
        foreach (var g in guns) if (g && g.IsThrowable) wares.Add(new Item { gun = g });
        wares.Add(new Item());
        // Keep the same thing picked; a weapon just bought turns into its ammo
        ware = was == null ? null : wares.Find(w => w.gun == was.gun && w.mines == was.mines);
    }

    /// <summary>How many of a ware you can use or carry.</summary>
    int RoomFor(Item w)
    {
        if (!w.gun) return player.Health < player.maxHealth ? 1 : 0;
        if (!w.weapon) return Room(w.gun, w.mines);
        var size = WeaponSize(w.gun.kind);
        return FindSpace(size.x, size.y, out _, out _, out _) ? 1 : 0;
    }

    /// <summary>From the trader: n of a ware that there's money and room for.</summary>
    void Buy(Item w, int n)
    {
        int cost = Asks(w) * n;
        if (n <= 0 || cost > Money || n > RoomFor(w)) return;
        Money -= cost;
        earnedUntil = 0f;
        var g = w.gun;
        if (!g) player.Heal(AidHeal);
        else if (w.weapon) { Received(g, null); SyncWeapon(g); }
        else { g.SetCaseCount(w.mines, g.CaseCount(w.mines) + n); Sync(g, w.mines); }
        Sfx.Play2D(coinSfx.Next());
        Restock();
    }

    void DropToGround(RE4Gun g, bool weapon, bool mines, int count)
    {
        if (!player) return;
        if (mines) { Notice("Mine bolts left behind"); return; }
        Vector3 fwd = player.Cam.transform.forward;
        fwd.y = 0f;
        fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : player.transform.forward;
        Vector3 chest = player.transform.position + Vector3.up * 1f;
        float dist = 1.6f;
        if (Physics.Raycast(chest, fwd, out var hit, dist, ~(1 << 2), QueryTriggerInteraction.Ignore))
            dist = Mathf.Max(0f, hit.distance - 0.4f); // not through a wall
        Vector3 at = chest + fwd * dist;
        if (weapon) RE4WeaponCase.Spawn(at, g.kind, Quaternion.LookRotation(fwd).eulerAngles.y + 90f);
        else if (g.IsThrowable) RE4AmmoBox.SpawnGrenades(at, count, g.kind).Keep().HoldUntilLeft();
        else RE4AmmoBox.Spawn(at, g.kind, count).Keep().HoldUntilLeft();
    }

    /// <summary>Repack: biggest first, row by row. Leaves everything where it was if it can't all fit.</summary>
    void AutoSort()
    {
        if (held != null) return;
        var list = new List<Item>(items);
        list.Sort((a, b) =>
        {
            int c = (b.w0 * b.h0).CompareTo(a.w0 * a.h0);
            if (c == 0) c = b.weapon.CompareTo(a.weapon);
            if (c == 0) c = a.gun.kind.CompareTo(b.gun.kind);
            if (c == 0) c = a.mines.CompareTo(b.mines);
            if (c == 0) c = b.count.CompareTo(a.count);
            return c;
        });
        var old = new int[list.Count * 3];
        for (int i = 0; i < list.Count; i++) { old[i * 3] = list[i].x; old[i * 3 + 1] = list[i].y; old[i * 3 + 2] = list[i].rot ? 1 : 0; }
        items.Clear();
        foreach (var it in list)
        {
            if (FindSpace(it.w0, it.h0, out int x, out int y, out bool rot))
            {
                it.x = x; it.y = y; it.rot = rot;
                items.Add(it);
                continue;
            }
            items.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                list[i].x = old[i * 3]; list[i].y = old[i * 3 + 1]; list[i].rot = old[i * 3 + 2] == 1;
                items.Add(list[i]);
            }
            Notice("Can't sort: it won't all fit that way");
            return;
        }
        Sfx.Play2D(moveSfx.Next(), 0.6f);
    }

    // ------------------------------------------------------------------ GUI

    void InitStyles()
    {
        if (titleStyle != null) return;
        if (!white) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
        titleStyle.normal.textColor = new Color(0.9f, 0.82f, 0.6f);
        moneyStyle = new GUIStyle(titleStyle) { alignment = TextAnchor.UpperRight };
        nameStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = true, alignment = TextAnchor.UpperLeft };
        nameStyle.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
        countStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight };
        countStyle.normal.textColor = Color.white;
        infoStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
        infoStyle.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
        promptStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 15, fontStyle = FontStyle.Bold };
        hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
        hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.5f);
    }

    static void Fill(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, white);
        GUI.color = old;
    }

    static void Outline(Rect r, Color c, float t = 2f)
    {
        Fill(new Rect(r.x, r.y, r.width, t), c);
        Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
        Fill(new Rect(r.x, r.y, t, r.height), c);
        Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
    }

    void OnGUI()
    {
        if (!ready) return;
        InitStyles();
        if (!open) { DrawMoney(); DrawPrompt(); return; }
        GUI.depth = -90; // over the HUD, under the pause menu

        cell = Mathf.Clamp(Mathf.Floor(Screen.height * 0.075f), 34f, 72f);
        const float panelW = 300f, gap = 28f;
        float gridW = Cols * cell, gridH = Rows * cell;
        float ox = Mathf.Floor((Screen.width - gridW - gap - panelW) * 0.5f), oy = Mathf.Floor((Screen.height - gridH) * 0.5f + 10f);
        gridRect = new Rect(ox, oy, gridW, gridH);
        float px = ox + gridW + gap;

        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.78f));
        if (trading)
        {
            Tab(new Rect(ox - 6f, oy - 44f, 92f, 32f), "BUY", true);
            Tab(new Rect(ox + 92f, oy - 44f, 92f, 32f), "SELL", false);
        }
        else GUI.Label(new Rect(ox, oy - 46f, gridW, 36f), "CASE", titleStyle);
        GUI.Label(new Rect(ox, oy - 46f, gridW, 36f), Cash(Money), moneyStyle);

        // Pending weapon slot (beside the panel's top)
        pendingRect = Rect.zero;
        float py = oy;
        if (pending != null && held != pending)
        {
            float pc = Mathf.Min(cell * 0.6f, (panelW - 8f) / Mathf.Max(pending.W, 1));
            pendingRect = new Rect(px, py + 22f, pending.W * pc, pending.H * pc);
        }

        HandleMouse(Event.current);

        // Grid
        Fill(new Rect(ox - 6f, oy - 6f, gridW + 12f, gridH + 12f), new Color(0.12f, 0.1f, 0.08f));
        if (trading && buying)
            for (int i = 0; i < wares.Count; i++) DrawWare(wares[i], WareRect(i));
        else
        {
            for (int y = 0; y < Rows; y++)
                for (int x = 0; x < Cols; x++)
                    Fill(new Rect(ox + x * cell + 1f, oy + y * cell + 1f, cell - 2f, cell - 2f), new Color(0.2f, 0.19f, 0.17f));
            foreach (var it in items)
                DrawItem(it, new Rect(ox + it.x * cell, oy + it.y * cell, it.W * cell, it.H * cell), cell, it == selected && held == null ? 1f : 0f);
        }

        // Panel
        if (pending != null && held != pending)
        {
            GUI.Label(new Rect(px, py, panelW, 22f), "ON THE GROUND – click it, then place it", hintStyle);
            DrawItem(pending, pendingRect, pendingRect.width / pending.W, selected == pending ? 1f : 0f);
            py = pendingRect.yMax + 14f;
        }
        if (trading && buying) DrawBuy(px, py, panelW);
        else if (trading) DrawSell(px, py, panelW);
        else DrawPanel(px, py, panelW);

        // The held item follows the mouse, snapped to the grid with a green/red footprint
        if (held != null)
        {
            Vector2 m = Event.current.mousePosition;
            int cx = Mathf.FloorToInt((m.x - ox) / cell), cy = Mathf.FloorToInt((m.y - oy) / cell);
            bool inGrid = gridRect.Contains(m);
            if (inGrid)
            {
                int ax = cx - grabX, ay = cy - grabY;
                var under = ItemAt(cx, cy);
                bool ok = Fits(ax, ay, held.W, held.H)
                          || (under != null && !held.weapon && IsStack(under, held.gun, held.mines) && under.count < Cap(under.gun.kind, under.mines));
                for (int y = ay; y < ay + held.H; y++)
                    for (int x = ax; x < ax + held.W; x++)
                        if (x >= 0 && y >= 0 && x < Cols && y < Rows)
                            Fill(new Rect(ox + x * cell + 1f, oy + y * cell + 1f, cell - 2f, cell - 2f),
                                 ok ? new Color(0.3f, 0.9f, 0.4f, 0.35f) : new Color(0.95f, 0.2f, 0.15f, 0.4f));
            }
            var r = new Rect(m.x - (grabX + 0.5f) * cell, m.y - (grabY + 0.5f) * cell, held.W * cell, held.H * cell);
            GUI.color = new Color(1f, 1f, 1f, 0.8f);
            DrawItem(held, r, cell, 1f);
            GUI.color = Color.white;
        }

        GUI.Label(new Rect(ox, oy + gridH + 12f, gridW, 40f), trading ? $"Click an item, then {(buying ? "Buy" : "Sell")}  ·  Tab / Esc closes" :
            "Click an item to pick it up, click to put it down (or drag)  ·  R / right-click turns it  ·  " +
            "drop ammo on the same ammo to merge  ·  Tab / Esc closes", hintStyle);
    }

    void HandleMouse(Event e)
    {
        if (e.type != EventType.MouseDown && e.type != EventType.MouseUp) return;
        Vector2 m = e.mousePosition;
        int cx = Mathf.FloorToInt((m.x - gridRect.x) / cell), cy = Mathf.FloorToInt((m.y - gridRect.y) / cell);
        bool inGrid = gridRect.Contains(m);

        if (e.type == EventType.MouseDown && e.button == 1)
        {
            if (held != null) { Turn(held); e.Use(); }
            return;
        }
        if (e.button != 0) return;

        if (trading) // things stay where they are: a click only picks what to buy or sell
        {
            if (e.type != EventType.MouseDown || !inGrid) return;
            if (buying) ware = wares.Find(w => WareRect(wares.IndexOf(w)).Contains(m));
            else selected = ItemAt(cx, cy);
            confirm = null;
            e.Use();
            return;
        }
        if (e.type == EventType.MouseUp)
        {
            // Drag and drop: let go somewhere else than where it was picked up
            if (dragging && held != null && inGrid && (cx != dragCellX || cy != dragCellY)) PutDown(cx, cy);
            dragging = false;
            return;
        }

        if (held != null)
        {
            if (inGrid) { PutDown(cx, cy); e.Use(); }
            return;
        }
        if (pending != null && pendingRect.Contains(m))
        {
            Lift(pending, 0, 0);
            dragging = true;
            dragCellX = dragCellY = -1;
            e.Use();
            return;
        }
        if (!inGrid) return;
        var it = ItemAt(cx, cy);
        if (it != null)
        {
            Lift(it, cx, cy);
            dragging = true;
            dragCellX = cx; dragCellY = cy;
        }
        else selected = null;
        e.Use();
    }

    static readonly Color Picked = new Color(1f, 0.82f, 0.25f), Line = new Color(0f, 0f, 0f, 0.5f);

    /// <summary>An item's tile: its colour, lit in the middle so what's on it stands out.</summary>
    static void Tile(Rect r, Color c, float sheen)
    {
        Fill(r, c);
        var old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.26f * old.a);
        GUI.DrawTexture(r, RE4ItemIcons.Glow);
        GUI.color = old;
        Fill(new Rect(r.x, r.y, r.width, sheen), new Color(1f, 1f, 1f, 0.12f)); // top sheen
    }

    static void DrawIcon(Rect r, Item it) => RE4ItemIcons.Draw(r, RE4ItemIcons.Of(it.gun, it.weapon, it.mines), it.rot);

    /// <summary>White on a thin shadow: it's written over pictures.</summary>
    static void Write(Rect r, string text, GUIStyle style)
    {
        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.75f * old.a);
        GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), text, style);
        GUI.color = old;
        GUI.Label(r, text, style);
    }

    void DrawItem(Item it, Rect r, float c, float highlight)
    {
        var inner = new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f);
        Tile(inner, ColorOf(it), Mathf.Max(2f, c * 0.06f));

        int fs = Mathf.RoundToInt(Mathf.Clamp(c * 0.2f, 9f, 14f));
        nameStyle.fontSize = fs;
        countStyle.fontSize = fs + 3;
        bool named = it.W > 1;                                   // one cell is too narrow for most names: the picture says it
        var name = new Rect(inner.x + 3f, inner.y + 1f, inner.width - 6f, inner.height - 4f);
        // The picture has what the name leaves free
        float top = !named ? 4f : nameStyle.CalcHeight(new GUIContent(NameOf(it)), name.width);
        DrawIcon(new Rect(inner.x + 5f, inner.y + top, inner.width - 10f, inner.height - top - 5f), it);
        Outline(inner, highlight > 0f ? Picked : Line, highlight > 0f ? 3f : 1f);
        if (named) Write(name, NameOf(it), nameStyle);
        string count = it.weapon ? $"{it.gun.Ammo}/{it.gun.magazineSize}" : it.count.ToString();
        Write(new Rect(inner.x + 2f, inner.y, inner.width - 5f, inner.height - 2f), count, countStyle);
    }

    /// <summary>
    /// The panel's big picture of an item, as tall as the screen has room for with <paramref name="below"/> under it.
    /// Returns where what's under it starts.
    /// </summary>
    static float DrawPicture(Item it, float px, float py, float w, float below)
    {
        float h = Mathf.Min(150f, Screen.height - 6f - below - py);
        if (h < 48f) return py;
        var r = new Rect(px, py, w, h);
        Tile(r, ColorOf(it), 3f);
        RE4ItemIcons.Draw(new Rect(r.x + 12f, r.y + 10f, r.width - 24f, r.height - 20f), RE4ItemIcons.Of(it.gun, it.weapon, it.mines));
        Outline(r, Line, 1f);
        return r.yMax + 10f;
    }

    void DrawPanel(float px, float py, float w)
    {
        var it = held ?? selected;
        if (it != null)
        {
            GUI.Label(new Rect(px, py, w, 30f), NameOf(it), titleStyle);
            py = DrawPicture(it, px, py + 38f, w, 62f + 5f * 38f + 46f);
            GUI.Label(new Rect(px, py, w, 60f), InfoOf(it), infoStyle);
        }
        else GUI.Label(new Rect(px, py, w, 60f), "Pick an item.", infoStyle);
        btnX = px; btnY = py + 62f; btnW = w;

        if (held != null)
        {
            if (held.w0 != held.h0 && Btn("Turn  [R]")) Turn(held);
            if (held != pending && Btn("Drop on the ground")) Discard(held);
            if (Btn(held == pending ? "Leave it beside the case" : "Put it back  [Esc]")) CancelHeld();
        }
        else
        {
            if (selected != null && selected != pending)
            {
                bool equippable = selected.weapon || selected.gun.IsThrowable;
                if (equippable && switcher && Btn("Equip")) { var g = selected.gun; Close(); switcher.SelectGun(g); return; }
                if (selected.w0 != selected.h0 && Btn("Turn")) Turn(selected);
                if (Btn("Drop on the ground")) Discard(selected);
            }
            if (Btn("Auto-sort")) AutoSort();
            if (Btn("Close  [Tab]")) { Close(); return; }
        }

        RE4ItemIcons.Draw(new Rect(px, btnY + 10f, 84f, 24f), RE4ItemIcons.Knife);
        GUI.Label(new Rect(px + 94f, btnY + 11f, w - 94f, 40f), $"KNIFE – on your belt  [{KeyBindings.Label(GameAction.Weapon4)}]", infoStyle);
    }

    void Tab(Rect r, string label, bool buy)
    {
        if (GUI.Button(r, label, buttonStyle)) { buying = buy; confirm = null; }
        if (buying == buy) Outline(r, Picked);
    }

    const int WareCols = 4, WareRows = 4; // at most 13 wares: one per weapon (or its ammo), mine bolts, three grenades, first aid

    Rect WareRect(int i)
    {
        float w = gridRect.width / WareCols, h = gridRect.height / WareRows;
        return new Rect(gridRect.x + i % WareCols * w, gridRect.y + i / WareCols * h, w, h);
    }

    void DrawWare(Item w, Rect r)
    {
        var inner = new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f);
        Tile(inner, ColorOf(w), 3f);
        nameStyle.fontSize = Mathf.RoundToInt(Mathf.Clamp(cell * 0.2f, 9f, 14f));
        countStyle.fontSize = nameStyle.fontSize + 1;
        float line = nameStyle.fontSize * 1.5f;
        DrawIcon(new Rect(inner.x + 10f, inner.y + line + 2f, inner.width - 20f, inner.height - 2f * line - 8f), w);
        bool afford = Money >= Asks(w);
        if (!afford) Fill(inner, new Color(0f, 0f, 0f, 0.5f));
        Outline(inner, w == ware ? Picked : Line, w == ware ? 3f : 1f);
        Write(new Rect(inner.x + 4f, inner.y + 2f, inner.width - 8f, inner.height - 4f), NameOf(w), nameStyle);
        GUI.color = afford ? Color.white : new Color(1f, 0.55f, 0.5f);
        Write(new Rect(inner.x + 2f, inner.y, inner.width - 6f, inner.height - 3f), Cash(Asks(w)), countStyle);
        GUI.color = Color.white;
    }

    /// <summary>The panel on the trader's Buy tab: what the picked ware costs, and the buttons that buy it.</summary>
    void DrawBuy(float px, float py, float w)
    {
        var it = ware;
        btnX = px; btnW = w;
        if (it == null) { btnY = py + 40f; GUI.Label(new Rect(px, py, w, 60f), "Pick something to buy.", infoStyle); }
        else
        {
            var g = it.gun;
            int price = Asks(it), room = RoomFor(it);
            bool single = !g || it.weapon;
            string info = !g ? $"Heals {AidHeal} on the spot.  Health: {player.Health} / {player.maxHealth}" :
                          it.weapon ? InfoOf(it) :
                          $"You have {g.CaseCount(it.mines)}." + (g.IsThrowable ? "" : it.mines ? "  For the bolt thrower, explode on a timer." : $"  For the {g.displayName}.");
            GUI.Label(new Rect(px, py, w, 30f), NameOf(it), titleStyle);
            py = DrawPicture(it, px, py + 38f, w, 96f + 3f * 38f);
            btnY = py + 96f;
            GUI.Label(new Rect(px, py, w, 60f), info, infoStyle);
            GUI.Label(new Rect(px, py + 62f, w, 26f),
                      room == 0 ? (g ? "No room for it in the case." : "You're in perfect health.") :
                      Money < price ? $"{Cash(price)}{(single ? "" : " each")}: you can't afford it." :
                      $"He asks {Cash(price)}{(single ? "." : " each.")}", infoStyle);
            if (room == 0) { if (g && Btn("Auto-sort the case")) AutoSort(); }
            else if (Money >= price)
            {
                // A full stack, or as much of one as there's room and money for
                int n = single ? 1 : Mathf.Min(Cap(g.kind, it.mines), Mathf.Min(room, Money / price));
                if (Btn(n > 1 ? $"Buy {n} for {Cash(price * n)}" : $"Buy for {Cash(price)}")) Buy(it, n);
                else if (n > 1 && Btn($"Buy one for {Cash(price)}")) Buy(it, 1);
            }
        }
        if (Btn($"Done  [{KeyBindings.Label(GameAction.Inventory)}]")) Close();
    }

    /// <summary>The panel on his Sell tab: what the picked item fetches, and the buttons that sell it.</summary>
    void DrawSell(float px, float py, float w)
    {
        var it = selected;
        btnX = px; btnW = w;
        if (it == null) { btnY = py + 40f; GUI.Label(new Rect(px, py, w, 60f), items.Count > 0 ? "Pick something to sell." : "Nothing left to sell.", infoStyle); }
        else
        {
            int price = PriceOf(it);
            GUI.Label(new Rect(px, py, w, 30f), NameOf(it), titleStyle);
            py = DrawPicture(it, px, py + 38f, w, 96f + 3f * 38f);
            btnY = py + 96f;
            GUI.Label(new Rect(px, py, w, 60f), InfoOf(it), infoStyle);
            GUI.Label(new Rect(px, py + 62f, w, 26f), it.weapon ? $"He pays {Cash(price)}." : $"He pays {Cash(price)} each.", infoStyle);
            if (it.weapon)
            {
                // It costs twice as much to get back, so ask again
                if (confirm != it) { if (Btn($"Sell for {Cash(price)}")) confirm = it; }
                else if (Btn($"Sure? {Cash(Asks(it))} to buy back")) Sell(it, 1);
            }
            else
            {
                if (Btn(it.count > 1 ? $"Sell all {it.count} for {Cash(price * it.count)}" : $"Sell for {Cash(price)}")) Sell(it, it.count);
                else if (it.count > 1 && Btn($"Sell one for {Cash(price)}")) Sell(it, 1);
            }
        }
        if (Btn($"Done  [{KeyBindings.Label(GameAction.Inventory)}]")) Close();
    }

    /// <summary>Top right, under the wave counter: the total, and what just came in.</summary>
    void DrawMoney()
    {
        if (RE4PauseMenu.IsPaused || !player || player.BuildMode) return;
        float s = RE4Hud.Scale, right = Screen.width - 44f * s, y = 34f * s + 60f * s;
        string total = Cash(Money);
        RE4Hud.Text(new Rect(right - 300f * s, y, 300f * s, 26f * s), total, 19f, RE4Hud.Amber, TextAnchor.UpperRight, true);
        float left = earnedUntil - Time.unscaledTime;
        if (left <= 0f) return;
        var c = RE4Hud.Good;
        c.a = Mathf.Clamp01(left * 2f);
        RE4Hud.Text(new Rect(right - 300f * s, y + 26f * s, 300f * s, 22f * s), "+" + Cash(earned), 15f, c, TextAnchor.UpperRight);
    }

    float btnX, btnY, btnW;

    bool Btn(string label)
    {
        bool b = GUI.Button(new Rect(btnX, btnY, btnW, 32f), label, buttonStyle);
        btnY += 38f;
        return b;
    }

    void DrawPrompt()
    {
        if ((!prompt && !atTrader) || !player || !player.InputLocked || player.BuildMode || RE4PauseMenu.IsPaused) return;
        var g = prompt ? GunOf(prompt.kind) : null;
        string text = $"[{KeyBindings.Label(GameAction.Interact)}]  " +
                      (atTrader ? "Trade" : $"Take {(g ? g.displayName : prompt.kind.ToString())}");
        var r = new Rect(0f, Screen.height * 0.62f, Screen.width, 30f);
        promptStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, promptStyle);
        promptStyle.normal.textColor = new Color(1f, 0.92f, 0.7f);
        GUI.Label(r, text, promptStyle);
    }
}
