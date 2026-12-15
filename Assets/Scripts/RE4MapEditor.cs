using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// In-game map editor ("build mode"). Turn it on in Pause → Controls → GAME → Map editor.
/// Weapons are holstered; a see-through ghost of the chosen mesh follows the crosshair and sits flush
/// on any surface. Place, select, resize / rotate / recolour, and drag placed meshes along X / Y / Z.
/// Placed meshes are saved to persistentDataPath/RE4R_map_edits.json and loaded on start (editor on or off).
/// Added automatically by RE4Player.
/// </summary>
public class RE4MapEditor : MonoBehaviour
{
    // ------------------------------------------------------------------ settings toggle

    const string PrefKey = "RE4R.MapEditor";
    static int enabledState = -1; // -1 = not loaded

    /// <summary>Build mode on/off (pause menu toggle, saved).</summary>
    public static bool Enabled
    {
        get { if (enabledState < 0) enabledState = PlayerPrefs.GetInt(PrefKey, 0); return enabledState == 1; }
        set { enabledState = value ? 1 : 0; PlayerPrefs.SetInt(PrefKey, enabledState); PlayerPrefs.Save(); }
    }

    static RE4MapEditor instance;
    /// <summary>Build menu or axis-move is open: the mouse is free and belongs to the editor.</summary>
    public static bool WantsCursor => instance && instance.building && (instance.panelOpen || instance.moving);
    /// <summary>Frame on which Esc closed the build menu / axis move (so the pause menu doesn't open too).</summary>
    public static int ClosedFrame { get; private set; } = -1;

    // ------------------------------------------------------------------ shapes

    public enum Shape { Cube, Sphere, Cylinder, Capsule, Wedge, Pyramid, Cone, Stairs, HexPrism, Arch }
    static readonly string[] shapeNames = { "Cube", "Sphere", "Cylinder", "Capsule", "Wedge", "Pyramid", "Cone", "Stairs", "Hex prism", "Arch" };
    static readonly int ShapeCount = shapeNames.Length;

    static readonly Color[] palette =
    {
        new Color(0.55f, 0.55f, 0.53f), new Color(0.88f, 0.87f, 0.84f), new Color(0.18f, 0.18f, 0.19f), new Color(0.55f, 0.22f, 0.17f),
        new Color(0.45f, 0.30f, 0.18f), new Color(0.78f, 0.69f, 0.50f), new Color(0.40f, 0.43f, 0.25f), new Color(0.18f, 0.33f, 0.20f),
        new Color(0.30f, 0.37f, 0.45f), new Color(0.70f, 0.38f, 0.15f), new Color(0.85f, 0.70f, 0.15f), new Color(0.15f, 0.50f, 0.50f),
    };

    static Mesh[] meshes;
    static Vector3[][] meshVerts;
    static Material[] mats;

    // ------------------------------------------------------------------ data

    [Serializable] class Entry { public int shape, color; public Vector3 pos, size; public Quaternion rot; }
    [Serializable] class SaveData { public List<Entry> items = new List<Entry>(); }

    class Placed
    {
        public GameObject go;
        public int shape, color;
        public Vector3 size;
    }

    /// <summary>One undoable step: meshes that were added (place / duplicate) or removed (delete / clear all).
    /// Removed meshes are only hidden, so undo / redo just shows or hides them.</summary>
    class Step
    {
        public bool added, edit;        // edit: a move / resize / rotate / recolour / reshape of one mesh
        public List<Placed> items;
        public State before, after;
        public string what;
    }
    struct State
    {
        public int shape, color; public Vector3 size, pos; public Quaternion rot;
        public bool Same(State o) => shape == o.shape && color == o.color && size == o.size && pos == o.pos && rot == o.rot;
    }
    // Edit in progress (one slider drag / axis drag = one undo step).
    Placed editTarget;
    State editBefore;
    string editWhat;
    const int MaxUndo = 200;
    readonly List<Step> undo = new List<Step>();
    readonly List<Step> redo = new List<Step>();

    struct Brush { public int shape, color; public Vector3 size, rot; }

    // Clipboard (Ctrl+C / Ctrl+X); Ctrl+V pastes with the ghost until RMB / Esc / picking a mesh.
    bool hasClip, pasting;
    Brush clip;
    Quaternion clipRot = Quaternion.identity;
    float pasteYaw;

    /// <summary>Esc belongs to the editor (closes the build menu / axis move / paste mode) rather than the pause menu.</summary>
    public static bool ConsumesEscape => WantsCursor || (instance && instance.building && instance.pasting);

    const float GridStep = 0.5f, MoveSnap = 0.25f, RotStep = 15f, MinSize = 0.05f, MaxSize = 40f, Reach = 80f;

    RE4Player player;
    Transform root;
    readonly List<Placed> placed = new List<Placed>();
    readonly Dictionary<GameObject, Placed> byGo = new Dictionary<GameObject, Placed>();
    Brush brush = new Brush { shape = 0, color = 0, size = Vector3.one, rot = Vector3.zero };
    bool alignToSurface = true, gridSnap, localAxes, objectSnap = true, flyMode = true;
    const float ObjectSnapDist = 0.3f;              // how close an edge / face must be to snap to another built mesh
    readonly List<Placed> snapTargets = new List<Placed>(); // what the ghost / drag snapped to this frame (outlined)

    bool building, panelOpen, moving;
    Placed selected;
    bool dirty;
    float dirtyAt;
    bool confirmClear;
    string notice;
    float noticeUntil;

    // ghost
    GameObject ghost;
    MeshFilter ghostMf;
    Material ghostMat;
    bool ghostValid;

    // axis drag
    // Gizmo handles: 0-2 = X/Y/Z move arrows, 3-5 = X/Y/Z rotation rings,
    // 6-8 = X/Y/Z scale boxes (always the mesh's own axes), 9 = uniform scale (centre box).
    int hoverAxis = -1, dragAxis = -1;
    Vector3 dragStartPos, dragAxisDir, dragV0;
    Quaternion dragStartRot;
    Vector3 dragStartSize;
    float dragBottomY;
    const float ScaleHandle = 0.5f; // scale box distance relative to the arrow length
    const int UniformHandle = 9;
    float dragT0, dragAngle;
    bool dragPlanar;
    Vector2 dragMouse0;
    const int RingSegs = 48;
    const float RingScale = 0.7f; // ring radius relative to the arrow length

    readonly RaycastHit[] hits = new RaycastHit[32];

    // GUI
    GUIStyle titleStyle, headStyle, labelStyle, smallStyle, btnStyle, btnOnStyle, hudStyle, chipStyle, chipOnStyle;
    Texture2D panelTex;
    Vector2 scroll;

    static string SavePath => Path.Combine(Application.persistentDataPath, "RE4R_map_edits.json");

    // ------------------------------------------------------------------ lifecycle

    void Awake()
    {
        instance = this;
        player = GetComponent<RE4Player>();
        BuildMeshes();
        root = new GameObject("MapEdits").transform;
    }

    void Start() => Load();

    void OnDisable()
    {
        if (dirty) Save();
        if (building) SetBuilding(false);
    }

    void OnApplicationQuit() { if (dirty) Save(); }

    void OnDestroy() { if (instance == this) instance = null; }

    RE4WeaponSwitcher Switcher => player && player.Cam ? player.Cam.GetComponent<RE4WeaponSwitcher>() : null;

    void SetBuilding(bool on)
    {
        building = on;
        GameInput.Suppressed = on; // no shooting, kicking, grappling, dodging, case, interact... while building
        if (player) { player.BuildMode = on; player.BuildFly = on && flyMode; }
        var sw = Switcher;
        if (sw) sw.Holstered = on;
        if (!on)
        {
            if (panelOpen || moving) { panelOpen = moving = false; ReleaseCursor(); }
            selected = null;
            pasting = false;
            if (ghost) ghost.SetActive(false);
            if (dirty) Save();
        }
    }

    void Update()
    {
        if (Enabled != building) SetBuilding(Enabled);
        if (dirty && Time.unscaledTime > dirtyAt + 1f) Save();
        if (!building || !player) { if (ghost) ghost.SetActive(false); return; }

        if (RE4PauseMenu.IsPaused || RE4Inventory.IsOpen) { if (ghost) ghost.SetActive(false); return; }

        // Something else took the mouse back (e.g. resumed from a focus-loss pause): drop our cursor modes.
        if ((panelOpen || moving) && Cursor.lockState == CursorLockMode.Locked) { panelOpen = moving = false; dragAxis = -1; ReleaseCursor(false); }

        if (GameInput.EscapePressed && (panelOpen || moving))
        {
            ClosedFrame = Time.frameCount;
            ClosePanelAndMove();
            return;
        }
        if (GameInput.EscapePressed && pasting) { ClosedFrame = Time.frameCount; StopPaste(); return; }

        bool ctrl = GameInput.KeyHeld(KeyCode.LeftControl) || GameInput.KeyHeld(KeyCode.RightControl)
                 || GameInput.KeyHeld(KeyCode.LeftCommand) || GameInput.KeyHeld(KeyCode.RightCommand);
        bool shift = GameInput.KeyHeld(KeyCode.LeftShift) || GameInput.KeyHeld(KeyCode.RightShift);
        if (ctrl && dragAxis < 0)
        {
            if (GameInput.KeyDown(KeyCode.Y) || (shift && GameInput.KeyDown(KeyCode.Z))) Redo();
            else if (GameInput.KeyDown(KeyCode.Z)) Undo();
            if (GameInput.KeyDown(KeyCode.C)) Copy(false);
            if (GameInput.KeyDown(KeyCode.X)) Copy(true);
            if (GameInput.KeyDown(KeyCode.V)) StartPaste();
        }

        if (moving) { UpdateMove(); UpdateGhost(false); return; }

        if (GameInput.KeyDown(KeyCode.B)) { if (panelOpen) ClosePanelAndMove(); else OpenPanel(); }
        if (GameInput.KeyDown(KeyCode.M) && selected != null) BeginMove();

        if (panelOpen) { UpdateGhost(true); return; } // live preview of brush edits; clicks belong to the menu

        if (!player.InputLocked) { UpdateGhost(false); return; }

        // ---- free-look build controls ----
        for (int i = 0; i < ShapeCount; i++)
            if (GameInput.KeyDown(i == 9 ? KeyCode.Alpha0 : KeyCode.Alpha1 + i)) { brush.shape = i; StopPaste(); }
        float wheel = GameInput.RawScroll;
        if (wheel > 0.01f) { brush.shape = (brush.shape + ShapeCount - 1) % ShapeCount; StopPaste(); }
        else if (wheel < -0.01f) { brush.shape = (brush.shape + 1) % ShapeCount; StopPaste(); }

        if (pasting)
        {
            if (GameInput.KeyDown(KeyCode.Q)) pasteYaw = Wrap(pasteYaw - RotStep);
            if (GameInput.KeyDown(KeyCode.Z) && !ctrl) pasteYaw = Wrap(pasteYaw + RotStep);
            if (GameInput.KeyDown(KeyCode.RightBracket)) clip.size = ClampSize(clip.size * 1.15f);
            if (GameInput.KeyDown(KeyCode.LeftBracket)) clip.size = ClampSize(clip.size / 1.15f);
        }
        else
        {
            if (GameInput.KeyDown(KeyCode.Q)) brush.rot.y = Wrap(brush.rot.y - RotStep);
            if (GameInput.KeyDown(KeyCode.Z) && !ctrl) brush.rot.y = Wrap(brush.rot.y + RotStep);
            if (GameInput.KeyDown(KeyCode.RightBracket)) brush.size = ClampSize(brush.size * 1.15f);
            if (GameInput.KeyDown(KeyCode.LeftBracket)) brush.size = ClampSize(brush.size / 1.15f);
        }
        if (GameInput.KeyDown(KeyCode.X) && !ctrl) { alignToSurface = !alignToSurface; Notice(alignToSurface ? "Align to surface ON" : "Align to surface OFF"); }
        if (GameInput.KeyDown(KeyCode.N)) { gridSnap = !gridSnap; Notice(gridSnap ? "Grid snap ON (0.5 m)" : "Grid snap OFF"); }
        if (GameInput.KeyDown(KeyCode.F)) SetFly(!flyMode);
        if (GameInput.KeyDown(KeyCode.O)) { objectSnap = !objectSnap; Notice(objectSnap ? "Snap to built meshes ON" : "Snap to built meshes OFF"); }
        if (selected != null && (GameInput.KeyDown(KeyCode.Delete) || GameInput.KeyDown(KeyCode.Backspace))) DeleteSelected();

        UpdateGhost(true);

        if (GameInput.KeyDown(KeyCode.Mouse0) && !player.JustLockedCursor && ghostValid) PlaceFromGhost();
        if (GameInput.KeyDown(KeyCode.Mouse1))
        {
            if (pasting) StopPaste();
            else selected = RaycastPlaced(player.Cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)));
        }
    }

    void LateUpdate()
    {
        // The game is frozen while the build menu / axis move has the mouse (slow-mo coroutines would restore it).
        if (building && (panelOpen || moving) && !RE4PauseMenu.IsPaused) Time.timeScale = 0f;
    }

    // ------------------------------------------------------------------ cursor modes

    void OpenPanel()
    {
        panelOpen = true;
        confirmClear = false;
        TakeCursor();
    }

    void BeginMove()
    {
        if (selected == null) return;
        panelOpen = false;
        moving = true;
        dragAxis = hoverAxis = -1;
        TakeCursor();
    }

    void ClosePanelAndMove()
    {
        if (moving && dragAxis >= 0) EndDrag();
        CommitEdit();
        panelOpen = moving = false;
        ReleaseCursor();
    }

    void TakeCursor()
    {
        Time.timeScale = 0f;
        AudioListener.pause = true;
        RE4Player.LockCursor(false);
    }

    void ReleaseCursor(bool relock = true)
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (relock) RE4Player.LockCursor(true);
        if (dirty) Save();
    }

    // ------------------------------------------------------------------ ghost / placement

    void EnsureGhost()
    {
        if (ghost) return;
        ghost = new GameObject("BuildGhost");
        ghostMf = ghost.AddComponent<MeshFilter>();
        var mr = ghost.AddComponent<MeshRenderer>();
        ghostMat = Prims.Unlit(Color.white);
        mr.sharedMaterial = ghostMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    void UpdateGhost(bool show)
    {
        EnsureGhost();
        ghostValid = false;
        if (!show) { ghost.SetActive(false); return; }

        Ray ray = player.Cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (!RaycastWorld(ray, out RaycastHit hit)) { ghost.SetActive(false); return; }

        Brush cur = pasting ? clip : brush;
        Mesh mesh = meshes[cur.shape];
        Vector3 n = hit.normal;
        Quaternion baseRot = alignToSurface ? Quaternion.FromToRotation(Vector3.up, n) : Quaternion.identity;

        // On a flat face of a built mesh, line up with that mesh's axes (so its edges can snap).
        if (objectSnap && byGo.TryGetValue(hit.collider.gameObject, out Placed onto))
        {
            Quaternion tr = onto.go.transform.rotation;
            Vector3 ln = Quaternion.Inverse(tr) * n;
            int ax = Dominant(ln);
            if (Mathf.Abs(ln[ax]) > 0.98f)
            {
                Vector3 faceAxis = Vector3.zero;
                faceAxis[ax] = Mathf.Sign(ln[ax]);
                baseRot = alignToSurface ? tr * Quaternion.FromToRotation(Vector3.up, faceAxis) : tr;
            }
        }

        // Pasting keeps the copied piece's own rotation (Q / Z turn it about the vertical).
        Quaternion rot = pasting ? Quaternion.AngleAxis(pasteYaw, Vector3.up) * clipRot : baseRot * Quaternion.Euler(cur.rot);
        Vector3 scale = ScaleFor(cur.shape, cur.size);

        Vector3 pos = hit.point;
        if (gridSnap) pos = SnapAcross(pos, n);
        pos += n * SupportDistance(cur.shape, scale, rot, n);

        snapTargets.Clear();
        if (objectSnap)
        {
            // Near a built mesh that's turned differently: twist about the surface normal (keeps the ghost
            // on the surface) to the nearest 90° step of that mesh's rotation, so the two line up.
            Placed near = NearestPlaced(pos, rot, cur.shape, scale, null);
            if (near != null)
            {
                float twist = TwistToMatch(rot, near.go.transform.rotation, n);
                if (Mathf.Abs(twist) > 0.01f)
                {
                    Quaternion q = Quaternion.AngleAxis(twist, n);
                    pos = hit.point + q * (pos - hit.point);
                    rot = q * rot;
                }
            }
            // Snap along the surface only; the axis facing the surface stays in contact.
            var allow = new bool[3];
            int contact = Dominant(Quaternion.Inverse(rot) * n);
            for (int k = 0; k < 3; k++) allow[k] = k != contact;
            pos = SnapToObjects(pos, rot, cur.shape, scale, rot, null, allow);
        }

        ghost.SetActive(true);
        ghostMf.sharedMesh = mesh;
        ghost.transform.SetPositionAndRotation(pos, rot);
        ghost.transform.localScale = scale;
        Color c = palette[cur.color];
        float pulse = 0.38f + 0.08f * Mathf.Sin(Time.unscaledTime * 5f);
        ghostMat.color = new Color(Mathf.Lerp(c.r, 0.4f, 0.35f), Mathf.Lerp(c.g, 0.9f, 0.35f), Mathf.Lerp(c.b, 1f, 0.35f), pulse);
        ghostValid = true;
    }

    static int Dominant(Vector3 v)
    {
        Vector3 a = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        return a.x > a.y ? (a.x > a.z ? 0 : 2) : (a.y > a.z ? 1 : 2);
    }

    /// <summary>Built mesh whose box is within snap distance of this one's (nearest centre), or null.</summary>
    Placed NearestPlaced(Vector3 pos, Quaternion rot, int shape, Vector3 scale, Placed exclude)
    {
        FrameBox(Quaternion.identity, shape, pos, rot, scale, out Vector3 gMin, out Vector3 gMax);
        Placed best = null;
        float bestD = float.MaxValue, T = ObjectSnapDist;
        foreach (var p in placed)
        {
            if (p == exclude || !p.go) continue;
            Transform t = p.go.transform;
            FrameBox(Quaternion.identity, p.shape, t.position, t.rotation, t.localScale, out Vector3 tMin, out Vector3 tMax);
            bool near = true;
            for (int k = 0; k < 3; k++) if (gMin[k] > tMax[k] + T || gMax[k] < tMin[k] - T) { near = false; break; }
            if (!near) continue;
            float d = ((tMin + tMax) * 0.5f - pos).sqrMagnitude;
            if (d < bestD) { bestD = d; best = p; }
        }
        return best;
    }

    /// <summary>Smallest turn about n (within ±45°) that lines one of rot's axes up with one of target's.</summary>
    static float TwistToMatch(Quaternion rot, Quaternion target, Vector3 n)
    {
        // the mesh's axis lying flattest in the surface
        Vector3 ga = Vector3.zero;
        float flat = -1f;
        for (int i = 0; i < 3; i++)
        {
            Vector3 a = Vector3.ProjectOnPlane(rot * Basis(i), n);
            if (a.sqrMagnitude > flat) { flat = a.sqrMagnitude; ga = a; }
        }
        if (flat < 0.25f) return 0f;
        float best = float.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            Vector3 ta = Vector3.ProjectOnPlane(target * Basis(i), n);
            if (ta.sqrMagnitude < 0.25f) continue; // that axis points (mostly) out of the surface
            float ang = Vector3.SignedAngle(ga, ta, n);
            ang -= 90f * Mathf.Round(ang / 90f);
            if (Mathf.Abs(ang) < Mathf.Abs(best)) best = ang;
        }
        return best == float.MaxValue ? 0f : best;
    }

    static Vector3 Basis(int i) { Vector3 e = Vector3.zero; e[i] = 1f; return e; }

    /// <summary>Box of a mesh in the frame's coordinates.</summary>
    static void FrameBox(Quaternion invFrame, int shape, Vector3 pos, Quaternion rot, Vector3 scale, out Vector3 min, out Vector3 max)
    {
        Bounds b = meshes[shape].bounds;
        min = Vector3.positiveInfinity;
        max = Vector3.negativeInfinity;
        for (int i = 0; i < 8; i++)
        {
            Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            Vector3 f = invFrame * (rot * Vector3.Scale(c, scale) + pos);
            min = Vector3.Min(min, f);
            max = Vector3.Max(max, f);
        }
    }

    /// <summary>
    /// Pull a mesh (at pos / rot / scale) onto nearby built meshes: on each allowed axis of `frame`, its extent
    /// goes flush against, level with, or centred on theirs when within ObjectSnapDist. Meshes that share the
    /// frame's axes (give or take 90°) meet face to face; others are measured by their furthest corner on that axis.
    /// </summary>
    Vector3 SnapToObjects(Vector3 pos, Quaternion rot, int shape, Vector3 scale, Quaternion frame, Placed exclude, bool[] allow)
    {
        Quaternion inv = Quaternion.Inverse(frame);
        FrameBox(inv, shape, pos, rot, scale, out Vector3 gMin, out Vector3 gMax);
        Vector3 best = Vector3.one * float.MaxValue;
        var bestP = new Placed[3];
        float T = ObjectSnapDist;
        foreach (var p in placed)
        {
            if (p == exclude || !p.go) continue;
            Transform t = p.go.transform;
            FrameBox(inv, p.shape, t.position, t.rotation, t.localScale, out Vector3 tMin, out Vector3 tMax);
            bool near = true;
            for (int k = 0; k < 3; k++) if (gMin[k] > tMax[k] + T || gMax[k] < tMin[k] - T) { near = false; break; }
            if (!near) continue;
            for (int k = 0; k < 3; k++)
            {
                if (!allow[k]) continue;
                float c0 = tMax[k] - gMin[k], c1 = tMin[k] - gMax[k], c2 = tMin[k] - gMin[k], c3 = tMax[k] - gMax[k];
                float c4 = (tMin[k] + tMax[k] - gMin[k] - gMax[k]) * 0.5f;
                foreach (float d in new[] { c0, c1, c2, c3, c4 })
                    if (Mathf.Abs(d) < T && Mathf.Abs(d) < Mathf.Abs(best[k])) { best[k] = d; bestP[k] = p; }
            }
        }
        Vector3 delta = Vector3.zero;
        for (int k = 0; k < 3; k++)
            if (bestP[k] != null)
            {
                delta[k] = best[k];
                if (!snapTargets.Contains(bestP[k])) snapTargets.Add(bestP[k]);
            }
        return pos + frame * delta;
    }

    /// <summary>Snap the two axes that run along the surface; the axis facing the normal stays flush.</summary>
    static Vector3 SnapAcross(Vector3 p, Vector3 n)
    {
        Vector3 a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
        int keep = a.x > a.y ? (a.x > a.z ? 0 : 2) : (a.y > a.z ? 1 : 2);
        for (int i = 0; i < 3; i++) if (i != keep) p[i] = Mathf.Round(p[i] / GridStep) * GridStep;
        return p;
    }

    /// <summary>How far the pivot must sit from the surface along n so the mesh just touches it.</summary>
    static float SupportDistance(int shape, Vector3 scale, Quaternion rot, Vector3 n)
    {
        float best = 0f;
        var verts = meshVerts[shape];
        for (int i = 0; i < verts.Length; i++)
        {
            float d = -Vector3.Dot(rot * Vector3.Scale(verts[i], scale), n);
            if (d > best) best = d;
        }
        return best;
    }

    void PlaceFromGhost()
    {
        Brush cur = pasting ? clip : brush;
        var p = Spawn(cur.shape, cur.color, cur.size, ghost.transform.position, ghost.transform.rotation);
        selected = p;
        Record(true, p);
        Physics.SyncTransforms();
        MarkDirty();
    }

    bool RaycastWorld(Ray ray, out RaycastHit best)
    {
        best = default;
        int count = Physics.RaycastNonAlloc(ray, hits, Reach, ~0, QueryTriggerInteraction.Ignore);
        float bestD = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            var h = hits[i];
            if (h.collider.transform.IsChildOf(player.transform)) continue;
            if (h.distance < bestD) { bestD = h.distance; best = h; found = true; }
        }
        return found;
    }

    Placed RaycastPlaced(Ray ray)
    {
        if (!RaycastWorld(ray, out RaycastHit h)) return null;
        byGo.TryGetValue(h.collider.gameObject, out Placed p);
        return p;
    }

    // ------------------------------------------------------------------ placed objects

    Placed Spawn(int shape, int color, Vector3 size, Vector3 pos, Quaternion rot)
    {
        var go = new GameObject($"Built {shapeNames[shape]}");
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        go.AddComponent<MeshCollider>();
        go.transform.SetPositionAndRotation(pos, rot);
        var p = new Placed { go = go, shape = shape, color = color, size = size };
        Apply(p);
        placed.Add(p);
        byGo[go] = p;
        return p;
    }

    static void Apply(Placed p)
    {
        Mesh m = meshes[p.shape];
        p.go.GetComponent<MeshFilter>().sharedMesh = m;
        p.go.GetComponent<MeshRenderer>().sharedMaterial = Mat(p.color);
        p.go.transform.localScale = ScaleFor(p.shape, p.size);
        var col = p.go.GetComponent<MeshCollider>();
        col.sharedMesh = null; // re-cook after a scale change
        col.sharedMesh = m;
    }

    void DeleteSelected()
    {
        if (selected == null) return;
        var p = selected;
        SetPresent(p, false);
        Record(false, p);
        if (moving) ClosePanelAndMove();
        MarkDirty();
    }

    void SetFly(bool on)
    {
        flyMode = on;
        if (player) player.BuildFly = building && on;
        Notice(on ? "Fly ON (Space up, C down, Shift fast, through walls)" : "Fly OFF (walk; Space jumps)");
    }

    void Copy(bool cut)
    {
        if (selected == null || !selected.go) { Notice("Select a built mesh first (RMB)"); return; }
        clip = new Brush { shape = selected.shape, color = selected.color, size = selected.size };
        clipRot = selected.go.transform.rotation;
        hasClip = true;
        Notice($"{(cut ? "Cut" : "Copied")} {shapeNames[clip.shape]}  —  Ctrl+V to paste");
        if (cut) { DeleteSelected(); StartPaste(); }
    }

    void StartPaste()
    {
        if (!hasClip) { Notice("Nothing copied yet (select a built mesh, Ctrl+C)"); return; }
        pasting = true;
        pasteYaw = 0f;
        if (panelOpen || moving) ClosePanelAndMove(); // paste happens at the crosshair
        Notice($"Pasting {shapeNames[clip.shape]}  —  LMB place (repeat), Q / Z turn, RMB / Esc stop");
    }

    void StopPaste() => pasting = false;

    void Duplicate()
    {
        if (selected == null) return;
        var t = selected.go.transform;
        Vector3 off = (localAxes ? t.right : Vector3.right) * Mathf.Max(0.5f, selected.size.x);
        selected = Spawn(selected.shape, selected.color, selected.size, t.position + off, t.rotation);
        Record(true, selected);
        Physics.SyncTransforms();
        MarkDirty();
    }

    void ClearAll()
    {
        if (placed.Count == 0) return;
        var all = new List<Placed>(placed);
        foreach (var p in all) SetPresent(p, false);
        Record(false, all.ToArray());
        if (moving) ClosePanelAndMove();
        MarkDirty();
    }

    /// <summary>Show a mesh in the map (and the save) or take it out (hidden, kept for undo / redo).</summary>
    void SetPresent(Placed p, bool present)
    {
        if (!p.go) return;
        p.go.SetActive(present);
        if (present) { if (!placed.Contains(p)) placed.Add(p); byGo[p.go] = p; }
        else { placed.Remove(p); byGo.Remove(p.go); if (selected == p) selected = null; }
    }

    static State Snap(Placed p) => new State
    {
        shape = p.shape, color = p.color, size = p.size,
        pos = p.go.transform.position, rot = p.go.transform.rotation,
    };

    static void Restore(Placed p, State st)
    {
        if (!p.go) return;
        p.shape = st.shape; p.color = st.color; p.size = st.size;
        p.go.transform.SetPositionAndRotation(st.pos, st.rot);
        p.go.name = $"Built {shapeNames[st.shape]}";
        Apply(p);
    }

    /// <summary>Call before changing a mesh; consecutive changes of the same kind merge until CommitEdit.</summary>
    void BeginEdit(Placed p, string what)
    {
        if (editTarget == p && editWhat == what) return;
        CommitEdit();
        editTarget = p;
        editWhat = what;
        editBefore = Snap(p);
    }

    void CommitEdit()
    {
        var p = editTarget;
        editTarget = null;
        if (p == null || !p.go) return;
        State after = Snap(p);
        if (after.Same(editBefore)) return;
        PushStep(new Step { edit = true, items = new List<Placed> { p }, before = editBefore, after = after, what = editWhat });
    }

    void Record(bool added, params Placed[] items)
    {
        CommitEdit();
        PushStep(new Step { added = added, items = new List<Placed>(items) });
    }

    void PushStep(Step step)
    {
        // A new edit drops the redo history; meshes that only lived there (undone placements) are gone for good.
        foreach (var st in redo) if (st.added) foreach (var p in st.items) if (p.go && !placed.Contains(p)) Destroy(p.go);
        redo.Clear();
        undo.Add(step);
        if (undo.Count > MaxUndo)
        {
            var old = undo[0];
            undo.RemoveAt(0);
            if (!old.added && !old.edit) foreach (var p in old.items) if (p.go && !placed.Contains(p)) Destroy(p.go); // deletion can't be undone any more
        }
    }

    void Undo()
    {
        CommitEdit();
        if (undo.Count == 0) { Notice("Nothing to undo"); return; }
        var st = undo[undo.Count - 1];
        undo.RemoveAt(undo.Count - 1);
        if (st.edit) Restore(st.items[0], st.before);
        else foreach (var p in st.items) SetPresent(p, !st.added);
        redo.Add(st);
        AfterHistory(st, st.edit || !st.added);
        Notice($"Undo {Describe(st)}");
    }

    void Redo()
    {
        CommitEdit();
        if (redo.Count == 0) { Notice("Nothing to redo"); return; }
        var st = redo[redo.Count - 1];
        redo.RemoveAt(redo.Count - 1);
        if (st.edit) Restore(st.items[0], st.after);
        else foreach (var p in st.items) SetPresent(p, st.added);
        undo.Add(st);
        AfterHistory(st, st.edit || st.added);
        Notice($"Redo {Describe(st)}");
    }

    void AfterHistory(Step st, bool nowPresent)
    {
        if (nowPresent && st.items.Count == 1) selected = st.items[0];
        if (moving && (selected == null || !selected.go || !selected.go.activeSelf)) ClosePanelAndMove();
        Physics.SyncTransforms();
        MarkDirty();
    }

    static string Describe(Step st) =>
        st.edit ? $"{st.what}: {shapeNames[st.items[0].shape]}"
        : st.items.Count == 1 ? $"{(st.added ? "place" : "delete")}: {shapeNames[st.items[0].shape]}"
                            : $"{(st.added ? "place" : "delete")}: {st.items.Count} meshes";

    static Vector3 ScaleFor(int shape, Vector3 size)
    {
        Vector3 b = meshes[shape].bounds.size;
        return new Vector3(size.x / Mathf.Max(b.x, 1e-4f), size.y / Mathf.Max(b.y, 1e-4f), size.z / Mathf.Max(b.z, 1e-4f));
    }

    static Vector3 ClampSize(Vector3 s) =>
        new Vector3(Mathf.Clamp(s.x, MinSize, MaxSize), Mathf.Clamp(s.y, MinSize, MaxSize), Mathf.Clamp(s.z, MinSize, MaxSize));

    static float Wrap(float a) { a = Mathf.Repeat(a + 180f, 360f) - 180f; return Mathf.Abs(a + 180f) < 0.01f ? 180f : a; }

    static Material Mat(int i)
    {
        if (mats == null) mats = new Material[palette.Length];
        if (!mats[i]) mats[i] = Prims.Lit(palette[i]);
        return mats[i];
    }

    void MarkDirty() { dirty = true; dirtyAt = Time.unscaledTime; }

    void Notice(string s) { notice = s; noticeUntil = Time.unscaledTime + 2.5f; }

    // ------------------------------------------------------------------ axis move

    Vector3 AxisDir(int i)
    {
        Transform t = selected.go.transform;
        if (localAxes) return i == 0 ? t.right : i == 1 ? t.up : t.forward;
        return i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;
    }

    /// <summary>World height of the mesh's lowest point.</summary>
    static float BottomY(Placed p)
    {
        Transform t = p.go.transform;
        return t.position.y - SupportDistance(p.shape, t.localScale, t.rotation, Vector3.up);
    }

    /// <summary>After a resize / reshape (which grows from the centre), move it up or down so its lowest point stays at bottomY.</summary>
    static void KeepBottom(Placed p, float bottomY)
    {
        Transform t = p.go.transform;
        Vector3 pos = t.position;
        pos.y = bottomY + SupportDistance(p.shape, t.localScale, t.rotation, Vector3.up);
        t.position = pos;
    }

    /// <summary>Which way a scale box sits: the negative side (clear of the move arrows), except the
    /// near-vertical axis, whose box sits on top so dragging up makes it taller (the bottom stays put).</summary>
    Vector3 ScaleBoxDir(int i)
    {
        Vector3 d = LocalAxis(i);
        float up = Vector3.Dot(d, Vector3.up);
        return Mathf.Abs(up) > 0.7f ? d * Mathf.Sign(up) : -d;
    }

    Vector3 LocalAxis(int i)
    {
        Transform t = selected.go.transform;
        return i == 0 ? t.right : i == 1 ? t.up : t.forward;
    }

    float GizmoLength(Vector3 origin) => Mathf.Max(0.4f, Vector3.Distance(player.Cam.transform.position, origin) * 0.16f);

    void UpdateMove()
    {
        if (selected == null || !selected.go) { ClosePanelAndMove(); return; }
        Vector2 mouse = GameInput.MousePosition;
        Ray ray = player.Cam.ScreenPointToRay(mouse);
        Vector3 o = selected.go.transform.position;

        if (dragAxis >= 6)
        {
            if (!GameInput.KeyHeld(KeyCode.Mouse0)) { EndDrag(); return; }
            Vector3 size = dragStartSize;
            if (dragAxis == UniformHandle)
            {
                // drag up / right = bigger
                float f = Mathf.Exp(((mouse.x - dragMouse0.x) + (mouse.y - dragMouse0.y)) * 0.006f);
                if (gridSnap) f = Mathf.Max(0.1f, Mathf.Round(f * 10f) / 10f);
                size *= f;
            }
            else if (AxisParam(ray, dragStartPos, dragAxisDir, out float t))
            {
                int i = dragAxis - 6;
                float v = dragStartSize[i] * Mathf.Max(t, 0f) / dragT0;
                if (gridSnap) v = Mathf.Round(v / MoveSnap) * MoveSnap;
                size[i] = v;
            }
            selected.size = ClampSize(size);
            selected.go.transform.localScale = ScaleFor(selected.shape, selected.size); // collider re-cooked on release
            KeepBottom(selected, dragBottomY);
            return;
        }
        if (dragAxis >= 3)
        {
            if (!GameInput.KeyHeld(KeyCode.Mouse0)) { EndDrag(); return; }
            float ang = dragAngle;
            if (dragPlanar && RingVector(ray, o, dragAxisDir, out Vector3 v)) ang = Vector3.SignedAngle(dragV0, v, dragAxisDir);
            else if (!dragPlanar) ang = (mouse.x - dragMouse0.x) * 0.5f; // ring seen edge-on: drag sideways
            if (gridSnap) ang = Mathf.Round(ang / RotStep) * RotStep;
            dragAngle = ang;
            selected.go.transform.rotation = Quaternion.AngleAxis(ang, dragAxisDir) * dragStartRot;
            return;
        }
        if (dragAxis >= 0)
        {
            if (!GameInput.KeyHeld(KeyCode.Mouse0)) { EndDrag(); return; }
            if (AxisParam(ray, dragStartPos, dragAxisDir, out float t))
            {
                float d = Mathf.Clamp(t - dragT0, -200f, 200f);
                if (gridSnap) d = Mathf.Round(d / MoveSnap) * MoveSnap;
                Vector3 np = dragStartPos + dragAxisDir * d;
                snapTargets.Clear();
                Transform st = selected.go.transform;
                if (objectSnap)
                {
                    // Snap only along the dragged direction (frame whose X is that direction).
                    Quaternion frame = Quaternion.FromToRotation(Vector3.right, dragAxisDir);
                    np = SnapToObjects(np, st.rotation, selected.shape, st.localScale, frame, selected, new[] { true, false, false });
                }
                st.position = np;
            }
            return;
        }

        // Hover: nearest arrow on screen.
        hoverAxis = -1;
        float bestPx = 14f, len = GizmoLength(o);
        Vector2 m = new Vector2(mouse.x, Screen.height - mouse.y);
        for (int i = 0; i < 3; i++)
        {
            if (!ToGui(o, out Vector2 a) || !ToGui(o + AxisDir(i) * len, out Vector2 b)) continue;
            float px = DistToSegment(m, a, b);
            if (px < bestPx) { bestPx = px; hoverAxis = i; }
        }
        var ring = new Vector2[RingSegs + 1];
        var ok = new bool[RingSegs + 1];
        for (int i = 0; i < 3; i++)
        {
            RingPoints(o, AxisDir(i), len * RingScale, ring, ok, null);
            for (int k = 0; k < RingSegs; k++)
            {
                if (!ok[k] || !ok[k + 1]) continue;
                float px = DistToSegment(m, ring[k], ring[k + 1]);
                if (px < bestPx) { bestPx = px; hoverAxis = 3 + i; }
            }
        }
        const float box = 11f;
        for (int i = 0; i < 3; i++)
            if (ToGui(o + ScaleBoxDir(i) * len * ScaleHandle, out Vector2 sb) && Mathf.Abs(m.x - sb.x) < box && Mathf.Abs(m.y - sb.y) < box) hoverAxis = 6 + i;
        if (ToGui(o, out Vector2 cb) && Mathf.Abs(m.x - cb.x) < box && Mathf.Abs(m.y - cb.y) < box) hoverAxis = UniformHandle;

        if (GameInput.KeyDown(KeyCode.Mouse0))
        {
            if (hoverAxis >= 6)
            {
                dragAxis = hoverAxis;
                dragStartSize = selected.size;
                dragStartPos = o;
                dragMouse0 = mouse;
                if (dragAxis != UniformHandle)
                {
                    dragAxisDir = ScaleBoxDir(dragAxis - 6); // drag the box away from the centre = bigger
                    if (!AxisParam(ray, o, dragAxisDir, out dragT0) || dragT0 < 1e-3f) dragAxis = -1;
                }
                if (dragAxis >= 0) { BeginEdit(selected, "resize"); dragBottomY = BottomY(selected); }
            }
            else if (hoverAxis >= 3)
            {
                dragAxis = hoverAxis;
                dragAxisDir = AxisDir(dragAxis - 3);
                dragStartRot = selected.go.transform.rotation;
                dragMouse0 = mouse;
                dragAngle = 0f;
                // Grab the ring in its own plane, unless it's seen nearly edge-on.
                dragPlanar = Mathf.Abs(Vector3.Dot(ray.direction, dragAxisDir)) > 0.15f && RingVector(ray, o, dragAxisDir, out dragV0);
                BeginEdit(selected, "rotate");
            }
            else if (hoverAxis >= 0)
            {
                dragAxis = hoverAxis;
                dragAxisDir = AxisDir(dragAxis);
                dragStartPos = o;
                if (!AxisParam(ray, o, dragAxisDir, out dragT0)) dragAxis = -1;
                else BeginEdit(selected, "move");
            }
            else
            {
                Placed p = RaycastPlaced(ray); // click another built mesh to move that one instead
                if (p != null) selected = p;
            }
        }
        if (GameInput.KeyDown(KeyCode.L)) localAxes = !localAxes;
        if (GameInput.KeyDown(KeyCode.Delete) || GameInput.KeyDown(KeyCode.Backspace)) { DeleteSelected(); return; }
        if (GameInput.KeyDown(KeyCode.M) || GameInput.KeyDown(KeyCode.Return) || GameInput.KeyDown(KeyCode.Mouse1)) ClosePanelAndMove();
    }

    void EndDrag()
    {
        snapTargets.Clear();
        if (dragAxis >= 6 && selected != null && selected.go) Apply(selected);
        dragAxis = -1;
        CommitEdit();
        Physics.SyncTransforms();
        MarkDirty();
    }

    /// <summary>Where the ray meets the ring's plane, as a direction from the centre (in that plane).</summary>
    static bool RingVector(Ray r, Vector3 o, Vector3 axis, out Vector3 v)
    {
        v = Vector3.zero;
        var plane = new Plane(axis, o);
        if (!plane.Raycast(r, out float enter)) return false;
        v = Vector3.ProjectOnPlane(r.GetPoint(enter) - o, axis);
        return v.sqrMagnitude > 1e-6f;
    }

    /// <summary>Screen points of a ring around axis; facing[k] = that point is on the camera's side of the centre.</summary>
    void RingPoints(Vector3 o, Vector3 axis, float radius, Vector2[] pts, bool[] ok, bool[] facing)
    {
        Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 w = Vector3.Cross(axis, u);
        Vector3 toCam = player.Cam.transform.position - o;
        for (int k = 0; k <= RingSegs; k++)
        {
            float a = k * Mathf.PI * 2f / RingSegs;
            Vector3 d = u * Mathf.Cos(a) + w * Mathf.Sin(a);
            ok[k] = ToGui(o + d * radius, out pts[k]);
            if (facing != null) facing[k] = Vector3.Dot(d, toCam) >= 0f;
        }
    }

    /// <summary>Parameter t of the point on line (o + a·t) closest to the ray.</summary>
    static bool AxisParam(Ray r, Vector3 o, Vector3 a, out float t)
    {
        Vector3 w0 = o - r.origin;
        float b = Vector3.Dot(a, r.direction), d = Vector3.Dot(a, w0), e = Vector3.Dot(r.direction, w0);
        float denom = 1f - b * b;
        if (denom < 1e-4f) { t = 0f; return false; }
        t = (b * e - d) / denom;
        return true;
    }

    static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude < 1e-4f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    bool ToGui(Vector3 world, out Vector2 p)
    {
        Vector3 s = player.Cam.WorldToScreenPoint(world);
        p = new Vector2(s.x, Screen.height - s.y);
        return s.z > 0.05f;
    }

    // ------------------------------------------------------------------ save / load

    void Save()
    {
        dirty = false;
        var data = new SaveData();
        foreach (var p in placed)
        {
            if (!p.go) continue;
            data.items.Add(new Entry { shape = p.shape, color = p.color, size = p.size, pos = p.go.transform.position, rot = p.go.transform.rotation });
        }
        try { File.WriteAllText(SavePath, JsonUtility.ToJson(data)); }
        catch (Exception e) { Debug.LogWarning("Map editor: couldn't save edits: " + e.Message); }
    }

    void Load()
    {
        if (!File.Exists(SavePath)) return;
        try
        {
            var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            if (data?.items == null) return;
            foreach (var e in data.items)
                if (e.shape >= 0 && e.shape < ShapeCount)
                    Spawn(e.shape, Mathf.Clamp(e.color, 0, palette.Length - 1), ClampSize(e.size), e.pos, e.rot);
            Physics.SyncTransforms();
        }
        catch (Exception e) { Debug.LogWarning("Map editor: couldn't load edits: " + e.Message); }
    }

    // ------------------------------------------------------------------ GUI

    void InitStyles()
    {
        if (titleStyle != null) return;
        panelTex = new Texture2D(1, 1);
        panelTex.SetPixel(0, 0, new Color(0.06f, 0.06f, 0.07f, 0.9f));
        panelTex.Apply();
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        titleStyle.normal.textColor = new Color(0.85f, 0.12f, 0.1f);
        headStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
        headStyle.normal.textColor = new Color(1f, 1f, 1f, 0.55f);
        labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14 };
        smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
        btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 14 };
        btnOnStyle = new GUIStyle(btnStyle) { fontStyle = FontStyle.Bold };
        btnOnStyle.normal.textColor = btnOnStyle.hover.textColor = new Color(1f, 0.8f, 0.2f);
        hudStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true };
        chipStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
        chipOnStyle = new GUIStyle(chipStyle) { fontStyle = FontStyle.Bold };
        chipOnStyle.normal.textColor = new Color(1f, 0.8f, 0.2f);
    }

    void OnGUI()
    {
        if (!building || !player || RE4PauseMenu.IsPaused || RE4Inventory.IsOpen) return;
        GUI.depth = -80;
        InitStyles();

        bool showSnaps = (!moving && ghostValid) || (moving && dragAxis >= 0 && dragAxis < 3);
        if (showSnaps) foreach (var p in snapTargets) if (p.go && p != selected) DrawBox(p, new Color(0.3f, 0.9f, 1f, 0.85f));
        if (selected != null && selected.go) DrawSelection();
        if (moving && selected != null) DrawGizmo();

        if (!panelOpen && !moving)
        {
            // crosshair
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            Fill(cx - 8, cy - 1, 16, 2, Color.white);
            Fill(cx - 1, cy - 8, 2, 16, Color.white);
        }

        DrawHud();
        if (panelOpen) DrawPanel();
        if (Event.current.rawType == EventType.MouseUp && editTarget != null && dragAxis < 0) CommitEdit();
    }

    void DrawHud()
    {
        string help = moving
            ? "<b>MOVE / ROTATE / SCALE</b>  —  arrows move · rings rotate · small boxes scale (centre box = all) · N grid / O object snap  ·  click another built mesh to switch  ·  L local/world axes  ·  Del delete  ·  Ctrl+Z / Y undo / redo  ·  M / RMB / Enter / Esc done"
            : panelOpen
            ? "<b>BUILD MENU</b>  —  B / Esc close"
            : "<b>MAP EDITOR</b>  —  WASD + Space / C fly (F walk)  ·  LMB place  ·  RMB select / deselect  ·  Wheel / 1-0 mesh  ·  Q / Z rotate  ·  [ ] size  ·  X align to surface  ·  N grid snap  ·  O snap to built meshes  ·  B build menu  ·  M move selected  ·  Del delete  ·  Ctrl+Z / Ctrl+Y undo / redo  ·  Ctrl+C / X / V copy / cut / paste";
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(new Rect(10, 8, Screen.width - 20, 26), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(16, 10, Screen.width - 30, 24), help, hudStyle);

        string state = (pasting
                           ? $"<color=#7fe0ff><b>PASTE {shapeNames[clip.shape]}</b></color>   Size {clip.size.x:0.##} × {clip.size.y:0.##} × {clip.size.z:0.##} m   Turn {pasteYaw:0}°"
                           : $"Mesh: <b>{shapeNames[brush.shape]}</b>   Size {brush.size.x:0.##} × {brush.size.y:0.##} × {brush.size.z:0.##} m   Rot {brush.rot.y:0}°") +
                       $"   Align {(alignToSurface ? "ON" : "off")}   Grid {(gridSnap ? "ON" : "off")}   Object snap {(objectSnap ? "ON" : "off")}   Axes {(localAxes ? "local" : "world")}   {(flyMode ? "Flying" : "Walking")}   Built: {placed.Count}";
        GUI.Label(new Rect(16, 36, Screen.width - 30, 24), state, hudStyle);
        if (Time.unscaledTime < noticeUntil) GUI.Label(new Rect(16, 58, 600, 24), $"<color=#ffc040>{notice}</color>", hudStyle);

        if (panelOpen) return;
        // Mesh strip along the bottom
        float w = 92f, h = 30f, x0 = (Screen.width - w * ShapeCount) * 0.5f, y = Screen.height - 96f;
        for (int i = 0; i < ShapeCount; i++)
        {
            bool on = i == brush.shape;
            Fill(x0 + i * w + 2, y, w - 4, h, on ? new Color(0.85f, 0.6f, 0.1f, 0.6f) : new Color(0f, 0f, 0f, 0.5f));
            GUI.Label(new Rect(x0 + i * w, y, w, h), $"{(i + 1) % 10} {shapeNames[i]}", on ? chipOnStyle : chipStyle);
        }
    }

    void DrawSelection() => DrawBox(selected, new Color(1f, 0.85f, 0.2f, 0.9f));

    void DrawBox(Placed p, Color col)
    {
        Transform t = p.go.transform;
        Bounds b = meshes[p.shape].bounds;
        var c = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            Vector3 l = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            c[i] = t.TransformPoint(l);
        }
        int[] e = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 2, 1, 3, 4, 6, 5, 7, 0, 4, 1, 5, 2, 6, 3, 7 };
        for (int i = 0; i < e.Length; i += 2)
            if (ToGui(c[e[i]], out Vector2 a) && ToGui(c[e[i + 1]], out Vector2 bb)) Line(a, bb, col, 2f);
    }

    void DrawGizmo()
    {
        Vector3 o = selected.go.transform.position;
        float len = GizmoLength(o);
        if (!ToGui(o, out Vector2 a)) return;
        Color[] cols = { new Color(0.95f, 0.25f, 0.2f), new Color(0.3f, 0.9f, 0.3f), new Color(0.3f, 0.55f, 1f) };
        string[] names = { "X", "Y", "Z" };
        // rotation rings (back half dimmed)
        var ring = new Vector2[RingSegs + 1];
        var ok = new bool[RingSegs + 1];
        var front = new bool[RingSegs + 1];
        for (int i = 0; i < 3; i++)
        {
            if (dragAxis >= 0 && dragAxis != 3 + i) continue; // only the grabbed handle while dragging
            bool hot = dragAxis == 3 + i || (dragAxis < 0 && hoverAxis == 3 + i);
            Color c = hot ? Color.Lerp(cols[i], Color.white, 0.5f) : cols[i];
            Vector3 axis = dragAxis == 3 + i ? dragAxisDir : AxisDir(i);
            RingPoints(o, axis, len * RingScale, ring, ok, front);
            for (int k = 0; k < RingSegs; k++)
            {
                if (!ok[k] || !ok[k + 1]) continue;
                bool f = front[k] || front[k + 1] || hot;
                Line(ring[k], ring[k + 1], new Color(c.r, c.g, c.b, f ? 1f : 0.3f), hot ? 4f : 2.5f);
            }
        }
        for (int i = 0; i < 3; i++)
        {
            if (dragAxis >= 0 && dragAxis != i) continue;
            if (!ToGui(o + AxisDir(i) * len, out Vector2 b)) continue;
            bool hot = i == dragAxis || (dragAxis < 0 && i == hoverAxis);
            Color c = hot ? Color.Lerp(cols[i], Color.white, 0.5f) : cols[i];
            Line(a, b, c, hot ? 6f : 4f);
            Fill(b.x - 9, b.y - 9, 18, 18, c);
            GUI.color = Color.black;
            GUI.Label(new Rect(b.x - 9, b.y - 10, 18, 20), names[i], chipOnStyle);
            GUI.color = Color.white;
        }
        // scale boxes on the mesh's own axes
        for (int i = 0; i < 3; i++)
        {
            if (dragAxis >= 0 && dragAxis != 6 + i) continue;
            if (!ToGui(o + ScaleBoxDir(i) * len * ScaleHandle, out Vector2 b)) continue;
            bool hot = dragAxis == 6 + i || (dragAxis < 0 && hoverAxis == 6 + i);
            Color c = hot ? Color.Lerp(cols[i], Color.white, 0.5f) : cols[i];
            Line(a, b, new Color(c.r, c.g, c.b, 0.6f), 2f);
            Fill(b.x - 7, b.y - 7, 14, 14, Color.black);
            Fill(b.x - 5, b.y - 5, 10, 10, c);
        }
        bool uniHot = dragAxis == UniformHandle || (dragAxis < 0 && hoverAxis == UniformHandle);
        float us = uniHot ? 9f : 7f;
        Fill(a.x - us - 1, a.y - us - 1, us * 2 + 2, us * 2 + 2, Color.black);
        Fill(a.x - us, a.y - us, us * 2, us * 2, uniHot ? new Color(1f, 0.85f, 0.3f) : Color.white);
        if (dragAxis >= 6)
        {
            Vector3 sz = selected.size;
            string which = dragAxis == UniformHandle ? "Scale" : $"Scale {names[dragAxis - 6]}";
            GUI.Label(new Rect(a.x + 14, a.y + 10, 320, 22), $"<b>{which}</b> {sz.x:0.00} × {sz.y:0.00} × {sz.z:0.00} m", hudStyle);
        }
        else if (dragAxis >= 3)
            GUI.Label(new Rect(a.x + 14, a.y + 10, 260, 22), $"<b>Rotate {names[dragAxis - 3]}</b> {dragAngle:+0.#;-0.#}°", hudStyle);
        else if (dragAxis >= 0)
        {
            Vector3 d = selected.go.transform.position - dragStartPos;
            GUI.Label(new Rect(a.x + 14, a.y + 10, 260, 22), $"<b>{names[dragAxis]}</b> {Vector3.Dot(d, dragAxisDir):+0.00;-0.00} m", hudStyle);
        }
    }

    void DrawPanel()
    {
        float w = 400f, h = Screen.height - 120f;
        var r = new Rect(Screen.width - w - 14f, 90f, w, h);
        GUI.DrawTexture(r, panelTex);
        GUILayout.BeginArea(new Rect(r.x + 14, r.y + 8, w - 28, h - 16));
        GUILayout.Label("BUILD", titleStyle, GUILayout.Height(36));
        scroll = GUILayout.BeginScrollView(scroll);

        // ---- brush ----
        GUILayout.Label("MESH", headStyle);
        for (int row = 0; row < ShapeCount; row += 3)
        {
            GUILayout.BeginHorizontal();
            for (int i = row; i < Mathf.Min(row + 3, ShapeCount); i++)
                if (GUILayout.Button(shapeNames[i], i == brush.shape ? btnOnStyle : btnStyle, GUILayout.Height(28))) brush.shape = i;
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(4);
        GUILayout.Label("NEW MESH SIZE (m)", headStyle);
        brush.size = SizeSliders(brush.size);
        if (GUILayout.Button("Reset size (1 × 1 × 1)", btnStyle)) brush.size = Vector3.one;
        GUILayout.Label("NEW MESH ROTATION (°)", headStyle);
        brush.rot = RotSliders(brush.rot);
        GUILayout.Label("COLOUR", headStyle);
        brush.color = Swatches(brush.color);

        GUILayout.Space(4);
        GUILayout.Label("PLACEMENT", headStyle);
        alignToSurface = GUILayout.Toggle(alignToSurface, "  Align to surface (stand on walls / slopes)");
        gridSnap = GUILayout.Toggle(gridSnap, "  Grid snap (0.5 m place, 0.25 m move)");
        objectSnap = GUILayout.Toggle(objectSnap, "  Snap to built meshes (edges / faces / centres, O)");
        bool fly = GUILayout.Toggle(flyMode, "  Fly (noclip: Space up, C down, Shift fast, F)");
        if (fly != flyMode) SetFly(fly);
        localAxes = GUILayout.Toggle(localAxes, "  Move along the mesh's own axes (local)");

        // ---- selection ----
        GUILayout.Space(8);
        if (selected != null && selected.go)
        {
            GUILayout.Label($"SELECTED: {shapeNames[selected.shape].ToUpper()}", headStyle);
            Vector3 ns = SizeSliders(selected.size);
            if (ns != selected.size) { BeginEdit(selected, "resize"); float by = BottomY(selected); selected.size = ns; Apply(selected); KeepBottom(selected, by); MarkDirty(); }
            Vector3 eul = selected.go.transform.eulerAngles;
            eul = new Vector3(Wrap(eul.x), Wrap(eul.y), Wrap(eul.z));
            Vector3 ne = RotSliders(eul);
            if ((ne - eul).sqrMagnitude > 1e-4f) { BeginEdit(selected, "rotate"); selected.go.transform.rotation = Quaternion.Euler(ne); Physics.SyncTransforms(); MarkDirty(); }
            int nc = Swatches(selected.color);
            if (nc != selected.color) { BeginEdit(selected, "recolour"); selected.color = nc; Apply(selected); MarkDirty(); }
            int nshape = selected.shape;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Move / rotate / scale (M)", btnOnStyle, GUILayout.Height(30))) BeginMove();
            if (GUILayout.Button("Duplicate", btnStyle, GUILayout.Height(30))) Duplicate();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Copy (Ctrl+C)", btnStyle, GUILayout.Height(28))) Copy(false);
            if (GUILayout.Button("Cut (Ctrl+X)", btnStyle, GUILayout.Height(28))) Copy(true);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Use as new mesh", btnStyle, GUILayout.Height(28)))
            {
                brush.shape = selected.shape; brush.color = selected.color; brush.size = selected.size;
                Notice("Copied to the new-mesh settings");
            }
            if (GUILayout.Button($"Make it a {shapeNames[brush.shape]}", btnStyle, GUILayout.Height(28)) && brush.shape != nshape)
            {
                BeginEdit(selected, "change shape");
                float by = BottomY(selected);
                selected.shape = brush.shape; selected.go.name = $"Built {shapeNames[brush.shape]}"; Apply(selected); KeepBottom(selected, by); MarkDirty();
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Deselect", btnStyle, GUILayout.Height(28))) selected = null;
            if (GUILayout.Button("Delete (Del)", btnStyle, GUILayout.Height(28))) DeleteSelected();
            GUILayout.EndHorizontal();
        }
        if (hasClip && GUILayout.Button($"Paste {shapeNames[clip.shape]} (Ctrl+V)", btnStyle, GUILayout.Height(28))) StartPaste();
        if (selected == null || !selected.go) GUILayout.Label("Nothing selected — RMB a built mesh (or place one) to edit it here.", smallStyle);

        // ---- map ----
        GUILayout.Space(8);
        GUILayout.Label($"MAP  ({placed.Count} built, saved automatically)", headStyle);
        GUILayout.BeginHorizontal();
        GUI.enabled = undo.Count > 0;
        if (GUILayout.Button($"Undo ({undo.Count})  Ctrl+Z", btnStyle, GUILayout.Height(28))) Undo();
        GUI.enabled = redo.Count > 0;
        if (GUILayout.Button($"Redo ({redo.Count})  Ctrl+Y", btnStyle, GUILayout.Height(28))) Redo();
        GUI.enabled = true;
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Save now", btnStyle, GUILayout.Height(28))) { Save(); Notice("Saved"); }
        if (GUILayout.Button(confirmClear ? "Click again to clear ALL" : "Clear all built", confirmClear ? btnOnStyle : btnStyle, GUILayout.Height(28)))
        {
            if (confirmClear) { ClearAll(); confirmClear = false; Notice("Cleared"); }
            else confirmClear = true;
        }
        GUILayout.EndHorizontal();
        GUILayout.EndScrollView();

        if (GUILayout.Button("Close (B)", btnStyle, GUILayout.Height(32))) ClosePanelAndMove();
        GUILayout.EndArea();
    }

    Vector3 SizeSliders(Vector3 s)
    {
        s.x = SliderRow("Width X", s.x, MinSize, 20f, 0.05f, "0.00");
        s.y = SliderRow("Height Y", s.y, MinSize, 20f, 0.05f, "0.00");
        s.z = SliderRow("Depth Z", s.z, MinSize, 20f, 0.05f, "0.00");
        return s;
    }

    Vector3 RotSliders(Vector3 e)
    {
        float step = gridSnap ? RotStep : 1f;
        e.x = SliderRow("Pitch X", e.x, -180f, 180f, step, "0");
        e.y = SliderRow("Yaw Y", e.y, -180f, 180f, step, "0");
        e.z = SliderRow("Roll Z", e.z, -180f, 180f, step, "0");
        return e;
    }

    float SliderRow(string label, float v, float min, float max, float step, string fmt)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label($"{label}  {v.ToString(fmt)}", labelStyle, GUILayout.Width(120));
        float nv = GUILayout.HorizontalSlider(v, min, max, GUILayout.ExpandWidth(true));
        if (GUILayout.Button("-", btnStyle, GUILayout.Width(24))) nv = v - step;
        if (GUILayout.Button("+", btnStyle, GUILayout.Width(24))) nv = v + step;
        GUILayout.EndHorizontal();
        if (Mathf.Approximately(nv, v)) return v;
        return Mathf.Clamp(Mathf.Round(nv / step) * step, min, max);
    }

    int Swatches(int current)
    {
        GUILayout.BeginHorizontal();
        for (int i = 0; i < palette.Length; i++)
        {
            Rect rr = GUILayoutUtility.GetRect(26, 22, GUILayout.ExpandWidth(true));
            if (i == current) Fill(rr.x, rr.y, rr.width, rr.height, new Color(1f, 0.8f, 0.2f));
            Fill(rr.x + 2, rr.y + 2, rr.width - 4, rr.height - 4, palette[i]);
            if (GUI.Button(rr, GUIContent.none, GUIStyle.none)) current = i;
        }
        GUILayout.EndHorizontal();
        return current;
    }

    static void Fill(float x, float y, float w, float h, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    static void Line(Vector2 a, Vector2 b, Color c, float width)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.5f || len > 20000f) return;
        Matrix4x4 m = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
        GUI.color = c;
        GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.matrix = m;
    }

    // ------------------------------------------------------------------ meshes

    static void BuildMeshes()
    {
        if (meshes != null && meshes[0] && meshes[(int)Shape.Arch]) return; // (statics can outlive their meshes without a domain reload)
        meshes = new Mesh[ShapeCount];
        meshes[(int)Shape.Cube] = PrimMesh(PrimitiveType.Cube);
        meshes[(int)Shape.Sphere] = PrimMesh(PrimitiveType.Sphere);
        meshes[(int)Shape.Cylinder] = PrimMesh(PrimitiveType.Cylinder);
        meshes[(int)Shape.Capsule] = PrimMesh(PrimitiveType.Capsule);
        meshes[(int)Shape.Wedge] = Wedge();
        meshes[(int)Shape.Pyramid] = Pyramid();
        meshes[(int)Shape.Cone] = Frustum(28, 0.5f, 0f, "Cone");
        meshes[(int)Shape.Stairs] = Stairs(5);
        meshes[(int)Shape.HexPrism] = Frustum(6, 0.5f, 0.5f, "HexPrism");
        meshes[(int)Shape.Arch] = Arch(18);
        meshVerts = new Vector3[ShapeCount][];
        for (int i = 0; i < ShapeCount; i++) meshVerts[i] = meshes[i].vertices;
    }

    static Mesh PrimMesh(PrimitiveType t)
    {
        var go = GameObject.CreatePrimitive(t);
        Mesh m = go.GetComponent<MeshFilter>().sharedMesh;
        DestroyImmediate(go);
        return m;
    }

    /// <summary>Flat-shaded mesh builder; faces are wound to point away from a given inside point (convex pieces).</summary>
    class MB
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<int> t = new List<int>();

        public void Face(Vector3 inside, params Vector3[] p)
        {
            Vector3 fc = Vector3.zero;
            foreach (var q in p) fc += q;
            fc /= p.Length;
            Vector3 n = Vector3.Cross(p[1] - p[0], p[2] - p[0]);
            if (n.sqrMagnitude < 1e-10f && p.Length > 3) n = Vector3.Cross(p[2] - p[0], p[3] - p[0]);
            bool flip = Vector3.Dot(n, fc - inside) < 0f;
            int b = v.Count;
            v.AddRange(p);
            for (int i = 1; i < p.Length - 1; i++)
            {
                if (flip) { t.Add(b); t.Add(b + i + 1); t.Add(b + i); }
                else { t.Add(b); t.Add(b + i); t.Add(b + i + 1); }
            }
        }

        public void Box(Vector3 min, Vector3 max)
        {
            Vector3 c = (min + max) * 0.5f;
            Vector3 P(int x, int y, int z) => new Vector3(x == 0 ? min.x : max.x, y == 0 ? min.y : max.y, z == 0 ? min.z : max.z);
            Face(c, P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1));
            Face(c, P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1));
            Face(c, P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 1, 0));
            Face(c, P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1));
            Face(c, P(0, 0, 0), P(0, 0, 1), P(0, 1, 1), P(0, 1, 0));
            Face(c, P(1, 0, 0), P(1, 0, 1), P(1, 1, 1), P(1, 1, 0));
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    static Mesh Wedge()
    {
        var mb = new MB();
        Vector3 c = new Vector3(0f, -1f / 6f, 1f / 6f);
        Vector3 a = new Vector3(-.5f, -.5f, -.5f), b = new Vector3(.5f, -.5f, -.5f), d = new Vector3(.5f, -.5f, .5f), e = new Vector3(-.5f, -.5f, .5f);
        Vector3 f = new Vector3(-.5f, .5f, .5f), g = new Vector3(.5f, .5f, .5f);
        mb.Face(c, a, b, d, e);     // bottom
        mb.Face(c, e, d, g, f);     // back
        mb.Face(c, a, b, g, f);     // slope
        mb.Face(c, a, e, f);        // left
        mb.Face(c, b, d, g);        // right
        return mb.Build("Wedge");
    }

    static Mesh Pyramid()
    {
        var mb = new MB();
        Vector3 c = new Vector3(0f, -0.25f, 0f), top = new Vector3(0f, .5f, 0f);
        Vector3 a = new Vector3(-.5f, -.5f, -.5f), b = new Vector3(.5f, -.5f, -.5f), d = new Vector3(.5f, -.5f, .5f), e = new Vector3(-.5f, -.5f, .5f);
        mb.Face(c, a, b, d, e);
        mb.Face(c, a, b, top);
        mb.Face(c, b, d, top);
        mb.Face(c, d, e, top);
        mb.Face(c, e, a, top);
        return mb.Build("Pyramid");
    }

    static Mesh Frustum(int segs, float rBottom, float rTop, string name)
    {
        var mb = new MB();
        Vector3 c = new Vector3(0f, rTop > 0f ? 0f : -0.25f, 0f);
        var bot = new Vector3[segs];
        var top = new Vector3[segs];
        for (int i = 0; i < segs; i++)
        {
            float ang = (i + 0.5f) / segs * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            bot[i] = dir * rBottom + Vector3.down * 0.5f;
            top[i] = dir * rTop + Vector3.up * 0.5f;
        }
        mb.Face(c, bot);
        if (rTop > 0f) mb.Face(c, top);
        for (int i = 0; i < segs; i++)
        {
            int j = (i + 1) % segs;
            if (rTop > 0f) mb.Face(c, bot[i], bot[j], top[j], top[i]);
            else mb.Face(c, bot[i], bot[j], top[i]);
        }
        Mesh m = mb.Build(name);
        if (rTop <= 0f || segs > 12) SmoothSides(m, rTop <= 0f);
        return m;
    }

    /// <summary>Round shapes: smooth the side normals (caps stay flat).</summary>
    static void SmoothSides(Mesh m, bool cone)
    {
        var verts = m.vertices;
        var norms = m.normals;
        float slope = cone ? 0.5f : 0f; // radius change per unit height
        for (int i = 0; i < verts.Length; i++)
        {
            if (Mathf.Abs(norms[i].y) > 0.99f) continue; // caps
            Vector3 p = verts[i];
            Vector3 radial = new Vector3(p.x, 0f, p.z);
            if (radial.sqrMagnitude < 1e-6f) continue;   // cone apex: keep the face normal
            norms[i] = (radial.normalized + Vector3.up * slope).normalized;
        }
        m.normals = norms;
    }

    static Mesh Stairs(int steps)
    {
        var mb = new MB();
        float d = 1f / steps;
        for (int i = 0; i < steps; i++)
            mb.Box(new Vector3(-.5f, -.5f, -.5f + i * d), new Vector3(.5f, -.5f + (i + 1) * d, -.5f + (i + 1) * d));
        return mb.Build("Stairs");
    }

    /// <summary>1 × 1 × 1 block with a round-topped opening (radius 0.3, springing at y = -0.1).</summary>
    static Mesh Arch(int segs)
    {
        var mb = new MB();
        const float r = 0.3f, cy = -0.1f;
        // legs
        mb.Box(new Vector3(-.5f, -.5f, -.5f), new Vector3(-r, cy, .5f));
        mb.Box(new Vector3(r, -.5f, -.5f), new Vector3(.5f, cy, .5f));
        // top: wedge-shaped pieces between the arc and the block's outline (corners included so each piece is convex)
        var angles = new List<float>();
        for (int i = 0; i <= segs; i++) angles.Add(Mathf.PI * i / segs);
        float corner = Mathf.Atan2(.5f - cy, .5f);
        angles.Add(corner);
        angles.Add(Mathf.PI - corner);
        angles.Sort();
        Vector2 C = new Vector2(0f, cy);
        Vector2 Outer(float a)
        {
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float t = float.MaxValue;
            if (dir.x > 1e-5f) t = Mathf.Min(t, .5f / dir.x);
            if (dir.x < -1e-5f) t = Mathf.Min(t, -.5f / dir.x);
            if (dir.y > 1e-5f) t = Mathf.Min(t, (.5f - cy) / dir.y);
            return C + dir * t;
        }
        for (int i = 0; i < angles.Count - 1; i++)
        {
            float a0 = angles[i], a1 = angles[i + 1];
            if (a1 - a0 < 1e-4f) continue;
            Vector2 i0 = C + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, i1 = C + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r;
            Vector2 o0 = Outer(a0), o1 = Outer(a1);
            Vector3 F(Vector2 p, float z) => new Vector3(p.x, p.y, z);
            Vector2 mid2 = (i0 + i1 + o0 + o1) * 0.25f;
            Vector3 inside = F(mid2, 0f);
            mb.Face(inside, F(i0, -.5f), F(i1, -.5f), F(o1, -.5f), F(o0, -.5f)); // front
            mb.Face(inside, F(i0, .5f), F(i1, .5f), F(o1, .5f), F(o0, .5f));     // back
            mb.Face(inside, F(i0, -.5f), F(i1, -.5f), F(i1, .5f), F(i0, .5f));   // underside of the arch
            mb.Face(inside, F(o0, -.5f), F(o1, -.5f), F(o1, .5f), F(o0, .5f));   // outside
        }
        return mb.Build("Arch");
    }
}
