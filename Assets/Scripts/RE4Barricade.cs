using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boards nailed across a door, arch or window. Nobody gets through while it stands; shots go between the boards.
/// Zombies with no other way to the player beat on it: every blow shakes it, boards split off as it weakens, and
/// after <see cref="Strength"/> blows the last of them give way.
/// </summary>
public class RE4Barricade : MonoBehaviour
{
    /// <summary>Blows it takes to break one down: about 45 s for one walker, 15 s for the four that fit round it.</summary>
    public const int Strength = 24;
    /// <summary>Tall arches are only boarded up to here.</summary>
    const float MaxHeight = 3f;
    const float NailTime = 0.09f;      // one board after another goes up

    public RE4Opening Opening { get; private set; }
    public bool Standing => hp > 0;
    /// <summary>1 = as good as new.</summary>
    public float Condition => hp / (float)Strength;

    int hp = Strength, shown;
    float builtAt, shake;
    Vector3 rest;
    readonly List<GameObject> boards = new List<GameObject>();   // the next to come off is last
    static Sfx.Bank hammer, thud, crack;
    static readonly System.Random rng = new System.Random(77);
    static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    public static RE4Barricade Place(RE4Opening o)
    {
        var go = new GameObject("Barricade");
        go.transform.SetPositionAndRotation(o.Foot, Quaternion.LookRotation(o.In));
        var b = go.AddComponent<RE4Barricade>();
        b.Opening = o;
        b.rest = o.Foot;
        b.builtAt = Time.time;
        b.Build();
        o.Board(b);
        return b;
    }

    /// <summary>In its own space: x along the wall, y up from the foot, z into the building.</summary>
    void Build()
    {
        float w = Opening.Width - 0.04f, h = Mathf.Min(Opening.Height, MaxHeight), half = w * 0.5f;
        var wood = RE4Buildings.Timber ? RE4Buildings.Timber : Prims.Lit(new Color(0.46f, 0.36f, 0.25f));

        // Keeps bodies out while any of it stands. On the Ignore Raycast layer: shots and eyes go by the boards themselves.
        var wall = new GameObject("BarricadeWall") { layer = 2 };
        wall.transform.SetParent(transform, false);
        wall.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
        wall.AddComponent<BoxCollider>().size = new Vector3(w, h, 0.18f);

        // Uprights on the room side, a brace across the front, then the boards (which come off first)
        int posts = w > 3.2f ? 3 : 2;
        for (int i = 0; i < posts; i++)
            Board(new Vector3(Mathf.Lerp(-half + 0.16f, half - 0.16f, i / (posts - 1f)), h * 0.5f, 0.05f), new Vector3(0.1f, h - 0.03f, 0.07f), R(-0.8f, 0.8f), wood);
        float len = Mathf.Min(w, 2.6f);
        if (h > 1.3f && w > 1f)
            Board(new Vector3(0f, h * 0.5f, -0.06f), new Vector3(Mathf.Sqrt(len * len + h * h * 0.5f) * 0.92f, 0.13f, 0.035f), Mathf.Atan2(h * 0.7f, len) * Mathf.Rad2Deg, wood);
        int rows = Mathf.Max(3, Mathf.RoundToInt(h / 0.4f)), lengths = w > 3.2f ? 2 : 1, from = boards.Count;
        for (int i = 0; i < rows; i++)
            for (int k = 0; k < lengths; k++)
            {
                float bw = w / lengths, bh = R(0.19f, 0.27f), slack = Mathf.Min(h / rows - bh, 0.12f) * 0.5f;
                float tilt = Mathf.Rad2Deg * Mathf.Atan2(Mathf.Max(0.01f, slack), bw * 0.5f) * R(-1f, 1f);
                Board(new Vector3(-half + bw * (k + 0.5f), (i + 0.5f) * h / rows, R(-0.028f, -0.018f)), new Vector3(bw - 0.01f, bh, 0.036f), tilt, wood);
            }
        for (int i = boards.Count - 1; i > from; i--)      // which board goes first is anybody's guess
        {
            int j = rng.Next(from, i + 1);
            (boards[i], boards[j]) = (boards[j], boards[i]);
        }
        foreach (var b in boards) b.SetActive(false);
        Nail();
    }

    void Board(Vector3 at, Vector3 size, float tilt, Material m)
    {
        var go = Prims.Make(PrimitiveType.Cube, transform, at, size, m, true, Quaternion.Euler(0f, 0f, tilt));
        go.name = "BarricadeBoard";
        go.AddComponent<NoGrapple>();   // not something to climb by
        boards.Add(go);
    }

    /// <summary>Boards go up one after another, each with a knock.</summary>
    void Nail()
    {
        int want = Mathf.Min(boards.Count, 1 + Mathf.FloorToInt((Time.time - builtAt) / NailTime));
        if (shown >= want) return;
        for (; shown < want; shown++) boards[shown].SetActive(true);
        hammer ??= Sfx.PlankHammer();
        Sfx.PlayAt(hammer.Next(), boards[shown - 1].transform.position, 0.8f, 2f);
        shake = 0.35f;
    }

    void Update()
    {
        if (shown < boards.Count) Nail();
        if (shake <= 0f) return;
        shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 4f);
        transform.position = rest + Opening.In * (Mathf.Sin(Time.time * 70f) * 0.022f * shake) + Vector3.up * (Mathf.Sin(Time.time * 53f) * 0.008f * shake);
    }

    // ------------------------------------------------------------------ Coming down

    /// <summary>A blow from <paramref name="from"/>.</summary>
    public void Hit(int damage, Vector3 from)
    {
        if (!Standing) return;
        hp = Mathf.Max(0, hp - damage);
        shake = 1f;
        Vector3 at = Opening.At(Mathf.Clamp(Opening.Side(from), -Opening.Width * 0.4f, Opening.Width * 0.4f), 0f, Mathf.Min(1.2f, Opening.Height * 0.5f));
        thud ??= Sfx.PlankThud();
        Sfx.PlayAt(thud.Next(), at, 1f, 3f);

        for (; shown < boards.Count; shown++) boards[shown].SetActive(true);
        int left = hp == 0 ? 0 : Mathf.Max(1, Mathf.CeilToInt(boards.Count * Condition));
        // Whatever's left on the way out is thrown away from the blow
        Vector3 push = Opening.In * (Opening.Depth(from) < 0f ? 1f : -1f);
        bool broke = boards.Count > left;
        while (boards.Count > left) Shed(push);
        if (broke)
        {
            crack ??= Sfx.PlankCrack();
            Sfx.PlayAt(crack.Next(), at, hp == 0 ? 1f : 0.75f, hp == 0 ? 5f : 3f);
        }
        shown = boards.Count;
        if (hp > 0) return;
        Opening.Unboard();
        Destroy(gameObject);
    }

    /// <summary>The next board splits off and falls.</summary>
    void Shed(Vector3 push)
    {
        var b = boards[boards.Count - 1];
        boards.RemoveAt(boards.Count - 1);
        b.transform.SetParent(null, true);
        b.layer = 2;                                       // doesn't stop shots, feet or eyes any more
        var player = ZombieBody.PlayerCollider();
        if (player) Physics.IgnoreCollision(b.GetComponent<Collider>(), player);
        var rb = b.AddComponent<Rigidbody>();
        rb.mass = 3f;
        rb.AddForce(push * R(1.2f, 2.6f) + Vector3.up * R(0.3f, 1.4f) + Opening.Along * R(-0.8f, 0.8f), ForceMode.VelocityChange);
        rb.AddTorque(new Vector3(R(-5f, 5f), R(-3f, 3f), R(-5f, 5f)), ForceMode.VelocityChange);
        Destroy(b, R(5f, 8f));
    }

    /// <summary>Taken down by the player who put it up. True if the boards are still good enough to use again.</summary>
    public bool TakeDown()
    {
        bool good = Condition >= 0.5f;
        hp = 0;
        hammer ??= Sfx.PlankHammer();
        Sfx.PlayAt(hammer.Next(), Opening.At(0f, 0f, 1f), 1f, 2f);
        Opening.Unboard();
        Destroy(gameObject);
        return good;
    }

    /// <summary>An explosion: tears at every barricade it reaches.</summary>
    public static void Blast(Vector3 at, float radius)
    {
        for (int i = RE4Opening.All.Count - 1; i >= 0; i--)
        {
            var o = RE4Opening.All[i];
            if (!o.Blocked) continue;
            float d = Vector3.Distance(at, o.At(Mathf.Clamp(o.Side(at), -o.Width * 0.5f, o.Width * 0.5f), 0f, Mathf.Clamp(at.y - o.Foot.y, 0f, o.Height)));
            if (d < radius) o.Barricade.Hit(Mathf.CeilToInt(Strength * 1.2f * (1f - d / radius)), at);
        }
    }

    void OnDestroy()
    {
        if (Opening != null && Opening.Barricade == this) Opening.Unboard();
    }
}
