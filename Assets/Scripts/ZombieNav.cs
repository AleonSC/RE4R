using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pathfinding for the horde, no NavMesh needed, on every level: streets, building floors, stair ramps and roofs.
/// The play area is scanned (a slice per frame, so there is no hitch) into a 0.5 m grid of columns; each column
/// holds a node for every walkable surface in it with standing room above (the street, each storey's floor,
/// a ramp, the roof). Nodes link to the neighbouring column's node at about the same height (a step up to knee
/// height), so the stair ramps inside the buildings join the floors up to the roof hatch.
/// A flow field toward the player is refreshed a few times a second and shared by every zombie: each one just
/// follows it downhill, so they route round buildings, through doorways and up the stairs onto the roofs.
/// Windows with no glass (<see cref="RE4Opening"/>) join the ground on either side of them too, at the price of the
/// climb. A barricade doesn't close a way in, it makes it very dear: they go round by any other opening, and when there
/// is none they're led to the nearest barricade, to break it down (RE4Target).
/// If the player is somewhere they can't walk to (a roof with no stairs, hanging off a wall), a second field
/// leads to the street below them, where the horde crowds and waits.
/// </summary>
public static class ZombieNav
{
    public const float Cell = 0.5f;
    /// <summary>
    /// Anything taller than this is a wall to a zombie, anything lower a step up. One height for both: something in
    /// between would neither stop them nor lift them, and they'd walk on inside it (the side of a ramp, near its foot).
    /// </summary>
    public const float Knee = 0.6f;
    const int Unreached = int.MaxValue;
    const int ClimbCost = 60;              // a window is worth going 3 m out of the way to avoid
    // A barricade on the way counts as 120 m of walking: they'd sooner go right round to any side of the building that's
    // still open, but not up through the house next door and over the roofs.
    const int Barred = 2400;
    const int ColumnsPerFrame = 3500;
    const int Horizon = 220;               // cells: routes to someone aren't worked out from further off than this, as the crow flies
    const int LinksPerFrame = 40000;
    const int MaxLayers = 8;
    const float StepUp = 0.55f;            // highest step between neighbouring cells (ramps rise ~0.35 per cell)
    const float StreetTop = 0.5f;          // anything higher is a box, a car or a roof, not the street
    const float ScanTop = 56f;             // above every roof (and the 50 m boundary walls)
    const int Mask = ~(1 << 2);

    static Vector3 origin;
    static int W, H;
    static int phase = -1;                 // -1 not started, 0 scanning columns, 1 linking, 2 ready
    static int scanCursor, linkCursor;
    static int lastFrame = -1;

    // Nodes, stored column by column: column c owns nodes colStart[c] .. colStart[c + 1] - 1.
    static int[] colStart;
    static readonly List<float> nodeYList = new List<float>();
    static readonly List<int> nodeColList = new List<int>();
    static float[] nodeY;
    static int[] nodeCol;
    static int[] links;                    // 8 per node: the neighbour node that way, or -1
    static int[] comp;                     // connected component of each node
    static bool[] street;                  // open street under the sky, joined to the rest: where zombies can turn up
    static readonly List<bool> nodeOpenList = new List<bool>();
    static int mainComp = -1;              // the biggest one: the streets and everything joined to them

    // Ways into buildings. Nodes in a doorway know which one it is; nodes under a window know what's on the other side.
    struct Hop { public int to, next; public RE4Opening through; }
    static int[] gate;                     // per node: 1 + index in RE4Opening.All of the doorway it's in, or 0
    static int[] hop;                      // per node: 1 + index of its first hop, or 0
    static readonly List<Hop> hops = new List<Hop>();
    static readonly Dictionary<int, float> sills = new Dictionary<int, float>();   // columns in a window: its sill's height
    static int seenVersion = -1;

    // Field A leads to the player; field B (only while they're out of reach) to the street below them.
    static readonly Field A = new Field(), B = new Field();
    static float nextRefresh;

    static readonly Collider[] buf = new Collider[16];
    static readonly RaycastHit[] rays = new RaycastHit[24];
    static readonly List<float> surf = new List<float>();

    public static bool Ready => phase == 2;
    /// <summary>The routes allow for every barricade put up or taken down so far (they take a moment to catch up).</summary>
    public static bool UpToDate => Ready && A.Version == RE4Opening.Version && B.Version == RE4Opening.Version;

    static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
    static readonly int[] DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };
    static readonly int[] DC = { 10, 10, 10, 10, 14, 14, 14, 14 };
    // For each diagonal (4..7): the two straight directions it passes between (no cutting corners).
    static readonly int[] OrthoA = { -1, -1, -1, -1, 0, 0, 1, 1 };
    static readonly int[] OrthoB = { -1, -1, -1, -1, 2, 3, 2, 3 };

    /// <summary>Call every frame (any number of callers; it runs once per frame).</summary>
    public static void Tick(Vector3 playerPos)
    {
        if (lastFrame == Time.frameCount) return;
        lastFrame = Time.frameCount;

        if (phase < 0) Begin();
        if (phase == 0) { ScanColumns(); return; }
        if (phase == 1) { Link(); return; }

        if (A.Busy) { A.Run(); return; }
        if (B.Busy) { B.Run(); return; }
        if (Time.time < nextRefresh) return;
        int a = OwnSide(FindNode(playerPos, 1.6f, 0.45f, 6), playerPos);
        // On a roof with no way up (or hanging off a wall): also lead the horde to the street below.
        bool needB = a < 0 || comp[a] != mainComp;
        int b = needB ? GroundBelow(playerPos) : -1;
        nextRefresh = Time.time + 0.35f;
        bool changed = seenVersion != RE4Opening.Version;     // a barricade went up or came down
        seenVersion = RE4Opening.Version;
        if (a != A.Target || changed) A.Aim(a);               // (nothing moved: nothing to do, the grid is static)
        if (b != B.Target || changed) B.Aim(b);
    }

    static void Begin()
    {
        Vector3 min, max;
        if (RE4CityBlock.Built)
        {
            var o = RE4CityBlock.Origin; float m = RE4CityBlock.WallMargin;
            min = new Vector3(o.x - m, 0f, o.z - RE4CityBlock.Depth - m);
            max = new Vector3(o.x + RE4CityBlock.Width + m, 0f, o.z + m);
        }
        else { min = new Vector3(-80f, 0f, -80f); max = new Vector3(80f, 0f, 80f); }
        origin = min;
        W = Mathf.CeilToInt((max.x - min.x) / Cell);
        H = Mathf.CeilToInt((max.z - min.z) / Cell);
        colStart = new int[W * H + 1];
        nodeYList.Clear();
        nodeColList.Clear();
        nodeOpenList.Clear();
        scanCursor = linkCursor = 0;
        // Nobody walks along a window sill: leave those columns' sills out of the grid
        sills.Clear();
        foreach (var o in RE4Opening.All)
        {
            if (!o.Window) continue;
            for (float side = -o.Width * 0.5f; side <= o.Width * 0.5f; side += 0.2f)
                for (float depth = -o.Wall * 0.5f - 0.1f; depth <= o.Wall * 0.5f + 0.1f; depth += 0.1f)
                {
                    int c = ToCell(o.At(side, depth, 0f));
                    if (c >= 0 && o.Foot.y < 3f) sills[c] = o.Foot.y;
                }
        }
        phase = 0;
    }

    static bool Ignored(Collider c) =>
        c.GetComponent<TargetHitbox>() || (c.attachedRigidbody && !c.attachedRigidbody.isKinematic);

    /// <summary>
    /// Each column: every upward-facing surface down the column (one ray, all hits), kept if there's standing
    /// room on it: nothing solid (but enemy bodies and loose physics props) from knee to head height.
    /// </summary>
    static void ScanColumns()
    {
        int total = W * H, end = Mathf.Min(total, scanCursor + ColumnsPerFrame);
        var half = new Vector3(Cell * 0.42f, 0.62f, Cell * 0.42f);
        for (int c = scanCursor; c < end; c++)
        {
            colStart[c] = nodeYList.Count;
            Vector3 top = Center(c) + Vector3.up * ScanTop;
            int n = Physics.RaycastNonAlloc(top, Vector3.down, rays, ScanTop + 4f, Mask, QueryTriggerInteraction.Ignore);
            surf.Clear();
            float highest = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                if (Ignored(rays[i].collider)) continue;
                highest = Mathf.Max(highest, rays[i].point.y);
                if (rays[i].normal.y > 0.6f && !rays[i].collider.GetComponent<RE4Slick>()) surf.Add(rays[i].point.y);
            }
            surf.Sort((p, q) => q.CompareTo(p)); // highest first
            float last = float.MaxValue;
            int layers = 0;
            foreach (float y in surf)
            {
                if (last - y < 0.5f) continue; // the same floor twice (touching boxes), or buried in the foot of a ramp (Clear looks from here up)
                last = y;
                if (sills.TryGetValue(c, out float sill) && Mathf.Abs(y - sill) < 0.2f) continue;
                if (!Clear(Center(c) + Vector3.up * (y + 1.12f), half)) continue;
                nodeYList.Add(y);
                nodeColList.Add(c);
                nodeOpenList.Add(y < StreetTop && y > highest - 0.01f);
                if (++layers >= MaxLayers) break;
            }
        }
        scanCursor = end;
        if (scanCursor < total) return;

        colStart[total] = nodeYList.Count;
        nodeY = nodeYList.ToArray();
        nodeCol = nodeColList.ToArray();
        links = new int[nodeY.Length * 8];
        comp = new int[nodeY.Length];
        street = nodeOpenList.ToArray();
        A.Reset(nodeY.Length);
        B.Reset(nodeY.Length);
        phase = 1;
    }

    static bool Clear(Vector3 centre, Vector3 half)
    {
        int n = Physics.OverlapBoxNonAlloc(centre, half, buf, Quaternion.identity, Mask, QueryTriggerInteraction.Ignore);
        for (int k = 0; k < n; k++)
            if (!Ignored(buf[k])) return false;
        return true;
    }

    /// <summary>Join each node to its neighbours at about the same height, then label the connected areas.</summary>
    static void Link()
    {
        // Twice through them: the straight links first, then the diagonals, which go by those
        int count = nodeY.Length, end = Mathf.Min(count * 2, linkCursor + LinksPerFrame / 4);
        for (; linkCursor < end; linkCursor++)
        {
            int i = linkCursor % count;
            if (linkCursor < count)
            {
                int c = nodeCol[i], x = c % W, z = c / W;
                for (int k = 0; k < 4; k++) links[i * 8 + k] = Neighbour(i, x + DX[k], z + DZ[k]);
            }
            else for (int k = 4; k < 8; k++) links[i * 8 + k] = Diagonal(i, k);
        }
        if (linkCursor < count * 2) return;
        FindWays();
        Label();
        phase = 2;
    }

    /// <summary>Mark the nodes in each doorway, and join the nodes either side of each window you could climb through.</summary>
    static void FindWays()
    {
        gate = new int[nodeY.Length];
        hop = new int[nodeY.Length];
        hops.Clear();
        for (int k = 0; k < RE4Opening.All.Count; k++)
        {
            var o = RE4Opening.All[k];
            float half = o.Width * 0.5f;
            if (!o.Window)
            {
                // One cell deep, right across: there's no stepping over it
                for (float side = -half - 0.25f; side <= half + 0.25f; side += 0.2f)
                    for (float depth = -0.25f; depth <= 0.26f; depth += 0.1f)
                    {
                        int c = ToCell(o.At(side, depth, 0f));
                        if (c < 0) continue;
                        for (int j = colStart[c]; j < colStart[c + 1]; j++)
                            if (Mathf.Abs(nodeY[j] - o.Foot.y) < 0.6f && Mathf.Abs(o.Depth(NodePos(j))) < 0.26f) gate[j] = k + 1;
                    }
                continue;
            }
            int lanes = Mathf.Max(1, Mathf.FloorToInt((o.Width - 0.8f) / Cell) + 1);
            for (int l = 0; l < lanes; l++)
            {
                float side = (l - (lanes - 1) * 0.5f) * Cell;
                int a = Beside(o, side, -1f), b = Beside(o, side, 1f);
                if (a < 0 || b < 0) continue;
                hops.Add(new Hop { to = b, next = hop[a], through = o });
                hop[a] = hops.Count;
                hops.Add(new Hop { to = a, next = hop[b], through = o });
                hop[b] = hops.Count;
            }
        }
    }

    /// <summary>The node to climb from outside (way −1) or inside (1) a window, or -1.</summary>
    static int Beside(RE4Opening o, float side, float way)
    {
        for (float out_ = 0.4f; out_ < 1f; out_ += 0.2f)
        {
            int n = FindNode(o.At(side, way * (o.Wall * 0.5f + out_), 0f), 1.3f, 0.2f, 0);
            if (n >= 0 && o.Depth(NodePos(n)) * way > o.Wall * 0.5f) return n;
        }
        return -1;
    }

    /// <summary>The node in column (x, z) within a step of node i's height (the closest), or -1.</summary>
    static int Neighbour(int i, int x, int z)
    {
        if (x < 0 || z < 0 || x >= W || z >= H) return -1;
        int c = z * W + x, best = -1;
        float y = nodeY[i], bestD = StepUp;
        for (int j = colStart[c]; j < colStart[c + 1]; j++)
        {
            float d = Mathf.Abs(nodeY[j] - y);
            if (d <= bestD) { bestD = d; best = j; }
        }
        return best < 0 || bestD < 0.3f || CanStep(i, best) ? best : -1;
    }

    /// <summary>The node diagonally across from i, or -1: only if both ways round the corner lead there.</summary>
    static int Diagonal(int i, int k)
    {
        int a = links[i * 8 + OrthoA[k]], b = links[i * 8 + OrthoB[k]];
        if (a < 0 || b < 0) return -1;
        int n = links[a * 8 + OrthoB[k]];
        return n >= 0 && n == links[b * 8 + OrthoA[k]] && Mathf.Abs(nodeY[n] - nodeY[i]) <= StepUp ? n : -1;
    }

    /// <summary>
    /// A tall step between neighbouring nodes is one they can take right across the cell, not just in the middle of it:
    /// along the side of a ramp it soon gets too high.
    /// </summary>
    static bool CanStep(int a, int b)
    {
        if (nodeY[a] > nodeY[b]) (a, b) = (b, a);
        Vector3 from = NodePos(a), d = NodePos(b) - from;
        d.y = 0f;
        float len = d.magnitude;
        d /= len;
        Vector3 side = Vector3.Cross(Vector3.up, d) * (Cell * 0.48f);
        for (int k = -1; k <= 1; k += 2)
        {
            Vector3 p = from + side * k + Vector3.up * Knee;
            float foot = float.MinValue;
            int n = Physics.RaycastNonAlloc(p, Vector3.down, rays, Knee * 2f, Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!Ignored(rays[i].collider)) foot = Mathf.Max(foot, rays[i].point.y);
            if (foot > float.MinValue) p.y = foot + Knee;
            n = Physics.RaycastNonAlloc(p, d, rays, len, Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!Ignored(rays[i].collider)) return false;
        }
        return true;
    }

    static void Label()
    {
        for (int i = 0; i < comp.Length; i++) comp[i] = -1;
        var stack = new Stack<int>();
        int next = 0, bestSize = -1;
        for (int s = 0; s < comp.Length; s++)
        {
            if (comp[s] >= 0) continue;
            int id = next++, size = 0;
            comp[s] = id;
            stack.Push(s);
            while (stack.Count > 0)
            {
                int i = stack.Pop();
                size++;
                for (int k = 0; k < 8; k++)
                {
                    int n = links[i * 8 + k];
                    if (n >= 0 && comp[n] < 0) { comp[n] = id; stack.Push(n); }
                }
                for (int h = hop[i]; h > 0; h = hops[h - 1].next)
                {
                    int n = hops[h - 1].to;
                    if (comp[n] < 0) { comp[n] = id; stack.Push(n); }
                }
            }
            if (size > bestSize) { bestSize = size; mainComp = id; }
        }
        for (int i = 0; i < street.Length; i++) street[i] &= comp[i] == mainComp;
    }

    /// <summary>
    /// The walking distance from everywhere to one node (10 per cell, 14 on the diagonal). Working it out again takes
    /// a few frames, so a big one never makes the game stutter; until it's done everyone goes by the last one.
    /// </summary>
    sealed class Field
    {
        const int PerFrame = 9000;
        /// <summary>By node: what it costs from there, or <see cref="Unreached"/>.</summary>
        public int[] Cost;
        /// <summary>The node it leads to, or -1.</summary>
        public int Target = -1;
        /// <summary>The barricades it allows for (<see cref="RE4Opening.Version"/> when it was worked out).</summary>
        public int Version = -1;
        public bool Busy { get; private set; }
        int[] next;
        int goal, goalX, goalZ, startedAt;
        readonly MinHeap heap = new MinHeap(4096);

        public void Reset(int nodes) { Cost = new int[nodes]; next = new int[nodes]; Aim(-1); }

        public void Aim(int node)
        {
            goal = node;
            startedAt = RE4Opening.Version;
            Busy = node >= 0;
            Clear(Busy ? next : Cost);
            if (!Busy) { Target = -1; Version = startedAt; return; }
            goalX = nodeCol[node] % W;
            goalZ = nodeCol[node] / W;
            heap.Count = 0;
            next[node] = 0;
            heap.Push(0, node);
        }

        public void Run()
        {
            for (int left = PerFrame; left > 0 && heap.Count > 0; left--)
            {
                heap.Pop(out int cc, out int i);
                if (cc > next[i]) continue;
                int dx = nodeCol[i] % W - goalX, dz = nodeCol[i] / W - goalZ;
                if (dx * dx + dz * dz > Horizon * Horizon) continue;
                for (int k = 0; k < 8; k++)
                {
                    int n = links[i * 8 + k];
                    if (n >= 0) Reach(n, (Boards(i, n) != null ? Past(cc) : cc) + DC[k]);
                }
                for (int h = hop[i]; h > 0; h = hops[h - 1].next)
                    Reach(hops[h - 1].to, hops[h - 1].through.Blocked ? Past(cc) : cc + ClimbCost);
            }
            if (heap.Count > 0) return;
            (Cost, next) = (next, Cost);
            Target = goal;
            Version = startedAt;
            Busy = false;
        }

        void Reach(int n, int cost)
        {
            if (cost >= next[n]) return;
            next[n] = cost;
            heap.Push(cost, n);
        }

        static void Clear(int[] cost) { for (int i = 0; i < cost.Length; i++) cost[i] = Unreached; }
    }

    /// <summary>
    /// The cost on the far side of a barricade. The same for each one round a building, however far it is from the
    /// player inside: from out there, the way to go is to the nearest.
    /// </summary>
    static int Past(int cost) => (cost / Barred + 1) * Barred;

    /// <summary>The barricaded doorway that a step from one node to the next one goes through, if any.</summary>
    static RE4Opening Boards(int a, int b)
    {
        int g = gate[a] > 0 ? gate[a] : gate[b];
        if (g == 0) return null;
        var o = RE4Opening.All[g - 1];
        return o.Blocked && o.Depth(NodePos(a)) > 0f != o.Depth(NodePos(b)) > 0f ? o : null;
    }

    /// <summary>Someone in a barricaded doorway is on one side of the boards or the other: the node on theirs.</summary>
    static int OwnSide(int i, Vector3 p)
    {
        if (i < 0 || gate[i] == 0) return i;
        var o = RE4Opening.All[gate[i] - 1];
        bool inside = o.Depth(p) > 0f;
        if (!o.Blocked || o.Depth(NodePos(i)) > 0f == inside) return i;
        int best = i;
        float bestD = float.MaxValue;
        for (int k = 0; k < 8; k++)
        {
            int n = links[i * 8 + k];
            if (n < 0 || o.Depth(NodePos(n)) > 0f != inside) continue;
            float d = (NodePos(n) - p).sqrMagnitude;
            if (d < bestD) { bestD = d; best = n; }
        }
        return best;
    }

    public static int ToCell(Vector3 p)
    {
        int x = Mathf.FloorToInt((p.x - origin.x) / Cell), z = Mathf.FloorToInt((p.z - origin.z) / Cell);
        if (x < 0 || z < 0 || x >= W || z >= H) return -1;
        return z * W + x;
    }

    static Vector3 Center(int c) => origin + new Vector3((c % W + 0.5f) * Cell, 0f, (c / W + 0.5f) * Cell);
    static Vector3 NodePos(int i) => Center(nodeCol[i]) + Vector3.up * nodeY[i];

    /// <summary>
    /// The node someone at p is standing on: in p's column, the highest surface from <paramref name="below"/>
    /// under the feet to <paramref name="above"/> over them; failing that, the nearest such node in a column
    /// up to <paramref name="radius"/> cells away (the nearest: hard up against a wall or a fence, the wrong one
    /// is on the far side of it). -1 if none.
    /// </summary>
    static int FindNode(Vector3 p, float below, float above, int radius)
    {
        int c0 = ToCell(p);
        if (c0 < 0) return -1;
        int cx = c0 % W, cz = c0 / W;
        for (int r = 0; r <= radius; r++)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r) continue;
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= W || z >= H) continue;
                    int c = z * W + x;
                    Vector3 mid = Center(c);
                    float d = (mid.x - p.x) * (mid.x - p.x) + (mid.z - p.z) * (mid.z - p.z), bestY = float.MinValue;
                    if (d >= bestD) continue;
                    for (int j = colStart[c]; j < colStart[c + 1]; j++)
                    {
                        float y = nodeY[j];
                        if (y > p.y + above || y < p.y - below || y <= bestY) continue;
                        bestY = y;
                        best = j;
                        bestD = d;
                    }
                }
            if (best >= 0) return best;
        }
        return -1;
    }

    /// <summary>The nearest street-level (main area) node under or around p: where the horde waits for you.</summary>
    static int GroundBelow(Vector3 p)
    {
        int c0 = ToCell(p);
        if (c0 < 0) return -1;
        int cx = c0 % W, cz = c0 / W;
        for (int r = 0; r <= 24; r++)
        {
            int best = -1;
            float bestY = float.MinValue;
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r) continue;
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= W || z >= H) continue;
                    int c = z * W + x;
                    for (int j = colStart[c]; j < colStart[c + 1]; j++)
                        if (comp[j] == mainComp && nodeY[j] <= p.y + 0.5f && nodeY[j] > bestY) { bestY = nodeY[j]; best = j; }
                }
            if (best >= 0) return best;
        }
        return -1;
    }

    /// <summary>
    /// The node a zombie at p is on (or just next to): the nearest, going by height too. The edge of a ramp can run
    /// through the column they're in, and beside it isn't on it.
    /// </summary>
    static int Here(Vector3 p)
    {
        int c0 = ToCell(p), best = -1;
        if (c0 < 0) return -1;
        int cx = c0 % W, cz = c0 / W;
        float bestD = float.MaxValue;
        for (int r = 0; r <= 3; r++)
        {
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r) continue;
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= W || z >= H) continue;
                    int c = z * W + x;
                    Vector3 to = Center(c) - p;
                    to.y = 0f;
                    float flat = to.magnitude;
                    for (int j = colStart[c]; j < colStart[c + 1]; j++)
                    {
                        float up = nodeY[j] - p.y, d = flat + 1.5f * Mathf.Abs(up);
                        if (up > Knee || up < -1f || d >= bestD) continue;
                        bestD = d;
                        best = j;
                    }
                }
            // Level with the one in their own column, that's it; otherwise look at those round it as well
            if (best >= 0 && (r > 0 || Mathf.Abs(nodeY[best] - p.y) < 0.1f)) break;
        }
        return OwnSide(best, p);
    }

    /// <summary>True if p is on open ground you can walk to from the streets.</summary>
    public static bool OnStreets(Vector3 p)
    {
        if (!Ready) return false;
        int i = FindNode(p, 0.3f, 0.3f, 0);
        return i >= 0 && comp[i] == mainComp;
    }

    // ------------------------------------------------------------------ places for zombies to turn up (RE4ZombieSpawner)

    /// <summary>The open street at p (whatever its height), if that's what is there. Just a look at the grid: costs next to nothing.</summary>
    public static bool StreetAt(Vector3 p, out Vector3 spot)
    {
        spot = default;
        int c = Ready ? ToCell(p) : -1;
        if (c < 0) return false;
        for (int j = colStart[c]; j < colStart[c + 1]; j++)
            if (street[j]) { spot = NodePos(j); return true; }
        return false;
    }

    static int[] reached;                  // per node: the last Gather that got to it
    static int gathering;
    static readonly Queue<int> edge = new Queue<int>();

    /// <summary>
    /// Room for a pack: up to <paramref name="count"/> spots on the open street, <paramref name="gap"/> m apart, spreading
    /// out from the one at <paramref name="from"/>. They all join up, so nobody ends up on the far side of a wall.
    /// </summary>
    public static void Gather(Vector3 from, int count, float gap, List<Vector3> into)
    {
        into.Clear();
        int start = Ready ? FindNode(from, 0.3f, 0.3f, 0) : -1;
        if (start < 0 || !street[start]) return;
        if (reached == null || reached.Length != nodeY.Length) reached = new int[nodeY.Length];
        gathering++;
        edge.Clear();
        edge.Enqueue(start);
        reached[start] = gathering;
        while (edge.Count > 0 && into.Count < count)
        {
            int i = edge.Dequeue();
            Vector3 p = NodePos(i);
            bool room = true;
            for (int k = into.Count - 1; k >= 0 && room; k--)
            {
                float dx = into[k].x - p.x, dz = into[k].z - p.z;
                room = dx * dx + dz * dz >= gap * gap;
            }
            if (room) into.Add(p);
            for (int k = 0; k < 8; k++)
            {
                int n = links[i * 8 + k];
                if (n < 0 || !street[n] || reached[n] == gathering) continue;
                reached[n] = gathering;
                edge.Enqueue(n);
            }
        }
    }

    /// <summary>True if a zombie at <paramref name="from"/> can walk to the player (up stairs included).</summary>
    public static bool CanReachPlayer(Vector3 from)
    {
        if (!Ready) return true;
        int i = Here(from);
        return i >= 0 && A.Target >= 0 && A.Cost[i] != Unreached;
    }

    /// <summary>
    /// Walking in a straight line from p (on node i) to another node keeps to ground that joins up all the way. Not so
    /// past the side of a ramp or over the edge of a floor, however near the node is as the crow flies.
    /// </summary>
    static bool Straight(Vector3 p, int i, int to)
    {
        if (ToCell(p) != nodeCol[i]) p = NodePos(i); // (hard up against something: go by the nearest node)
        Vector3 d = NodePos(to) - p;
        d.y = 0f;
        int steps = Mathf.CeilToInt(d.magnitude / 0.1f), at = i;
        for (int s = 1; s <= steps; s++)
        {
            int c = ToCell(p + d * (s / (float)steps));
            if (c == nodeCol[at]) continue;
            int next = -1;
            for (int k = 0; k < 8 && next < 0; k++)
            {
                int n = links[at * 8 + k];
                if (n >= 0 && nodeCol[n] == c) next = n;
            }
            if (next < 0 || Boards(at, next) != null) return false;
            at = next;
        }
        return at == to;
    }

    /// <summary>True if a zombie at <paramref name="from"/> can walk straight at the player, on the same ground all the way.</summary>
    public static bool StraightToPlayer(Vector3 from)
    {
        if (!Ready) return true;
        int i = Here(from);
        return i >= 0 && A.Target >= 0 && Straight(from, i, A.Target);
    }

    /// <summary>
    /// Direction to walk to follow the field toward the player (flat, normalized), or toward the street below them
    /// if they're out of reach, looking a few cells ahead to smooth corners (as far as it can walk there directly:
    /// the way round to the foot of a ramp and up it isn't a corner to cut).
    /// Zero if there is no route (or the grid isn't ready yet).
    /// </summary>
    /// <param name="via">A window to climb through or a barricade to break down, just ahead on the way.</param>
    public static Vector3 FlowDir(Vector3 from, out bool atGoal, out RE4Opening via)
    {
        atGoal = false;
        via = null;
        if (!Ready) return Vector3.zero;
        int i = Here(from);
        if (i < 0) return Vector3.zero;
        int[] cost;
        int target;
        if (A.Target >= 0 && A.Cost[i] != Unreached) { cost = A.Cost; target = A.Target; }
        else if (B.Target >= 0 && B.Cost[i] != Unreached) { cost = B.Cost; target = B.Target; }
        else return Vector3.zero;
        if (i == target) { atGoal = true; return Vector3.zero; }

        int cur = i;
        for (int step = 0; step < 4; step++)
        {
            // The next node is the one this one got its cost from
            int best = cur, bestCost = cost[cur];
            for (int k = 0; k < 8; k++)
            {
                int n = links[cur * 8 + k];
                if (n < 0 || cost[n] >= bestCost) continue;
                if (Boards(cur, n) != null && Past(cost[n]) > cost[cur]) continue; // (through the boards, when the way is round)
                best = n;
                bestCost = cost[n];
            }
            RE4Opening way = null;
            for (int h = hop[cur]; h > 0; h = hops[h - 1].next)
            {
                var w = hops[h - 1];
                // (unlike a step, a climb is only worth it if it really is the way)
                if ((w.through.Blocked ? Past(cost[w.to]) : cost[w.to] + ClimbCost) > cost[cur]) continue;
                way = w.through;
                best = w.to;
            }
            if (best == cur) break;
            if (way == null) way = Boards(cur, best);
            if (way != null) { via = way; break; }
            if (step > 0 && !Straight(from, i, best)) break;
            cur = best;
        }
        Vector3 d = NodePos(cur) - from;
        d.y = 0f;
        return d.sqrMagnitude < 1e-4f ? Vector3.zero : d.normalized;
    }

    /// <summary>Walking distance to the player in metres (more if there's a barricade on the way), or -1 if unknown/unreachable.</summary>
    public static float PathDistance(Vector3 from)
    {
        if (!Ready || A.Target < 0) return -1f;
        int i = Here(from);
        if (i < 0 || A.Cost[i] == Unreached) return -1f;
        return A.Cost[i] * 0.1f * Cell;
    }

    class MinHeap
    {
        int[] k, v; public int Count;
        public MinHeap(int cap) { k = new int[cap]; v = new int[cap]; }
        public void Push(int key, int val)
        {
            if (Count == k.Length) { System.Array.Resize(ref k, Count * 2); System.Array.Resize(ref v, Count * 2); }
            int i = Count++;
            while (i > 0) { int p = (i - 1) >> 1; if (k[p] <= key) break; k[i] = k[p]; v[i] = v[p]; i = p; }
            k[i] = key; v[i] = val;
        }
        public void Pop(out int key, out int val)
        {
            key = k[0]; val = v[0];
            int lk = k[--Count], lv = v[Count], i = 0;
            while (true)
            {
                int c = 2 * i + 1; if (c >= Count) break;
                if (c + 1 < Count && k[c + 1] < k[c]) c++;
                if (k[c] >= lk) break;
                k[i] = k[c]; v[i] = v[c]; i = c;
            }
            k[i] = lk; v[i] = lv;
        }
    }
}
