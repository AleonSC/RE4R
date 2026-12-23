using UnityEngine;

/// <summary>
/// The stand in the storm room at the top of the spire: the suit's plates hang over it, drifting apart and together.
/// Step up and press Interact, and it builds itself round you (<see cref="RE4Suit"/>).
/// </summary>
public class RE4SuitStand : MonoBehaviour
{
    public const float Height = 0.3f, Ceiling = 8.5f;
    const float Reach = 3f;

    RE4SuitFigure figure;
    RE4Player player;
    Transform halo;
    Material haloMat;
    float nextArc;
    bool near;

    public Vector3 Top => transform.position + Vector3.up * Height;

    public static RE4SuitStand Create(Vector3 pos, Vector3 facing, Material pearl, Material teal, Material edge)
    {
        var go = new GameObject("SuitStand");
        go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(facing));
        var s = go.AddComponent<RE4SuitStand>();

        // Two eight-sided steps with light between, and four horns curving up round the outside
        Vector3 up = Vector3.up;
        RE4Kit.Lathe(pos, up, teal, 8, false, true, 1f, new Vector2(0f, 0f), new Vector2(1.35f, 0f), new Vector2(1.35f, 0.12f), new Vector2(0f, 0.12f));
        RE4Kit.Lathe(pos + up * 0.12f, up, edge, 8, false, false, 1f, new Vector2(1.12f, 0f), new Vector2(1.12f, 0.05f), new Vector2(0f, 0.05f));
        RE4Kit.Lathe(pos + up * 0.15f, up, pearl, 8, false, true, 1f, new Vector2(1.08f, 0f), new Vector2(1.08f, 0.13f), new Vector2(1.05f, 0.15f), new Vector2(0f, 0.15f));
        RE4Kit.Solid(pos + up * (Height * 0.5f), new Vector3(1.9f, Height, 1.9f), Quaternion.identity, pearl);
        for (int k = 0; k < 4; k++)
        {
            Vector3 o = Quaternion.Euler(0f, 45f + 90f * k, 0f) * Vector3.forward;
            Vector3 last = pos + o * 1.45f;
            for (int i = 1; i <= 6; i++)
            {
                float t = i / 6f;
                Vector3 p = pos + o * (1.45f + 0.32f * Mathf.Sin(t * 2.6f)) + up * (1.5f * t);
                RE4Kit.Tube(last, p, 0.06f - 0.045f * (t - 1f / 6f), pearl, 8, i == 6, true, 0.06f - 0.045f * t);
                last = p;
            }
            RE4Kit.Ball(last, 0.045f, edge, 10, false);
            RE4Kit.Solid(pos + o * 1.55f + up * 0.6f, new Vector3(0.2f, 1.2f, 0.2f), Quaternion.LookRotation(o), pearl).AddComponent<NoGrapple>();
        }
        s.figure = RE4SuitFigure.Create();
        s.figure.transform.SetPositionAndRotation(s.Top + up * 0.35f, go.transform.rotation);
        s.figure.ShowUnder(false);
        return s;
    }

    void Start()
    {
#if UNITY_2023_1_OR_NEWER
        player = FindAnyObjectByType<RE4Player>();
#else
        player = FindObjectOfType<RE4Player>();
#endif
        haloMat = RE4Surfaces.Glow(RE4Surfaces.Halo(), new Color(0.6f, 0.55f, 1f, 0.12f));
        halo = Prims.Make(PrimitiveType.Quad, transform, Vector3.up * 1.5f, Vector3.one * 5f, haloMat, false).transform;
        RE4Surfaces.NoShadows(halo.GetComponent<Renderer>());
    }

    void Update()
    {
        near = false;
        if (!player) return;
        Vector3 to = Top + Vector3.up - (player.transform.position + Vector3.up);
        if (to.sqrMagnitude > 40f * 40f) return;
        halo.rotation = player.Cam.transform.rotation;
        haloMat.color = new Color(0.6f, 0.55f, 1f, figure ? 0.14f + 0.04f * Mathf.Sin(Time.time * 2f) : 0.05f);
        if (!figure) return;

        for (int i = 0; i < figure.plates.Count; i++) Drift(figure, i, Top + Vector3.up * 0.35f, transform.rotation, 1f);
        if (Time.time > nextArc)
        {
            nextArc = Time.time + Random.Range(0.15f, 0.7f);
            var a = figure.plates[Random.Range(0, figure.plates.Count)];
            var b = figure.plates[Random.Range(0, figure.plates.Count)];
            if (a != b) RE4Lightning.Arc(a.t, b.t, 0.05f, 0.12f, RE4SuitFigure.Storm);
        }

        to.y = 0f;
        near = !player.Suited && !player.BuildMode && player.InputLocked && !RE4PauseMenu.IsPaused && !RE4Inventory.IsOpen && player.IsGrounded
               && to.magnitude < Reach && Mathf.Abs(player.transform.position.y - transform.position.y) < 1f
               && (to.magnitude < 1.2f || Vector3.Dot(player.transform.forward, to.normalized) > 0.4f);
        if (near && GameInput.InteractPressed && player.Suit)
        {
            var f = figure;
            figure = null;
            near = false;
            player.Suit.Claim(this, f);
        }
    }

    /// <summary>Plate i of a suit hanging loose at a spot: <paramref name="apart"/> of the way off its place (1: as on the stand).</summary>
    public static void Drift(RE4SuitFigure f, int i, Vector3 centre, Quaternion turn, float apart)
    {
        var p = f.plates[i];
        float t = Time.time, wave = 0.5f + 0.5f * Mathf.Sin(t * 0.9f + i * 0.7f);
        Vector3 home = f.Home(i), off = turn * p.apart.normalized * ((0.16f + 0.1f * wave) * apart);
        off.y += 0.02f * Mathf.Sin(t * 1.3f + i * 1.9f);
        f.Loose(i, home + off, turn * Quaternion.Euler(5f * Mathf.Sin(t * 0.7f + i), 7f * Mathf.Sin(t * 0.5f + i * 2f), 4f * Mathf.Sin(t * 0.8f + i * 3f)), 0f);
    }

    void OnGUI()
    {
        if (near) RE4Hud.Prompt($"[{KeyBindings.Label(GameAction.Interact)}]  Put on the Stormglass suit");
    }
}
