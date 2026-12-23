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
/// If the player is somewhere they can't walk to (a roof with no stairs, hanging off a wall), a second field
/// leads to the street below them, where the horde crowds and waits.
/// </summary>
public static class ZombieNav
{
    public const float Cell = 0.5f;
    const int Unreached = int.MaxValue;
    const int MaxCost = 1600;              // fields reach ~80 m of walking from the target
    const int ColumnsPerFrame = 2500;
    const int LinksPerFrame = 40000;
    const int MaxLayers = 8;
    const float StepUp = 0.55f;            // highest step between neighbouring cells (ramps rise ~0.35 per cell)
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
    static int mainComp = -1;              // the biggest one: the streets and everything joined to them

    // Field A leads to the player; field B (only while they're out of reach) to the street below them.
    static int[] costA, costB;
    static int targetA = -1, targetB = -1;
    static bool fieldB;
    static float nextRefresh;

    static readonly Collider[] buf = new Collider[16];
    static readonly RaycastHit[] rays = new RaycastHit[24];
    static readonly List<float> surf = new List<float>();

    public static bool Ready => phase == 2;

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

        if (Time.time < nextRefresh) return;
        int a = FindNode(playerPos, 1.6f, 0.45f, 6);
        // On a roof with no way up (or hanging off a wall): also lead the horde to the street below.
        bool needB = a < 0 || comp[a] != mainComp;
        int b = needB ? GroundBelow(playerPos) : -1;
        nextRefresh = Time.time + 0.35f;
        if (a == targetA && b == targetB) return; // nothing moved: the grid is static
        if (a != targetA) { if (a >= 0) Flood(a, costA); else Clear(costA); targetA = a; }
        if (b != targetB) { if (b >= 0) Flood(b, costB); else Clear(costB); targetB = b; }
        fieldB = b >= 0;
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
        scanCursor = linkCursor = 0;
        targetA = targetB = -1;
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
            int n = Physics.RaycastNonAlloc(top, Vector3.down, rays, ScanTop + 1f, Mask, QueryTriggerInteraction.Ignore);
            surf.Clear();
            for (int i = 0; i < n; i++)
                if (rays[i].normal.y > 0.6f && !Ignored(rays[i].collider) && !rays[i].collider.GetComponent<RE4Slick>()) surf.Add(rays[i].point.y);
            surf.Sort((p, q) => q.CompareTo(p)); // highest first
            float last = float.MaxValue;
            int layers = 0;
            foreach (float y in surf)
            {
                if (last - y < 0.3f) continue; // the same floor twice (touching boxes)
                last = y;
                if (!Clear(Center(c) + Vector3.up * (y + 1.12f), half)) continue;
                nodeYList.Add(y);
                nodeColList.Add(c);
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
        costA = new int[nodeY.Length];
        costB = new int[nodeY.Length];
        Clear(costA);
        Clear(costB);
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
        int count = nodeY.Length, end = Mathf.Min(count, linkCursor + LinksPerFrame / 8);
        for (int i = linkCursor; i < end; i++)
        {
            int c = nodeCol[i], x = c % W, z = c / W;
            for (int k = 0; k < 4; k++) links[i * 8 + k] = Neighbour(i, x + DX[k], z + DZ[k]);
        }
        for (int i = linkCursor; i < end; i++)
        {
            int c = nodeCol[i], x = c % W, z = c / W;
            for (int k = 4; k < 8; k++)
            {
                // A diagonal only if both straight ways round the corner are open at this height.
                int n = links[i * 8 + OrthoA[k]] >= 0 && links[i * 8 + OrthoB[k]] >= 0 ? Neighbour(i, x + DX[k], z + DZ[k]) : -1;
                links[i * 8 + k] = n;
            }
        }
        linkCursor = end;
        if (linkCursor < count) return;
        Label();
        phase = 2;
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
        return best;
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
            }
            if (size > bestSize) { bestSize = size; mainComp = id; }
        }
    }

    static void Clear(int[] cost) { for (int i = 0; i < cost.Length; i++) cost[i] = Unreached; }

    static void Flood(int start, int[] cost)
    {
        Clear(cost);
        var heap = new MinHeap(4096);
        cost[start] = 0;
        heap.Push(0, start);
        while (heap.Count > 0)
        {
            heap.Pop(out int cc, out int i);
            if (cc > cost[i] || cc > MaxCost) continue;
            for (int k = 0; k < 8; k++)
            {
                int n = links[i * 8 + k];
                if (n < 0) continue;
                int nc = cc + DC[k];
                if (nc < cost[n]) { cost[n] = nc; heap.Push(nc, n); }
            }
        }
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
    /// up to <paramref name="radius"/> cells away. -1 if none.
    /// </summary>
    static int FindNode(Vector3 p, float below, float above, int radius)
    {
        int c0 = ToCell(p);
        if (c0 < 0) return -1;
        int cx = c0 % W, cz = c0 / W;
        for (int r = 0; r <= radius; r++)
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
                    {
                        float y = nodeY[j];
                        if (y > p.y + above || y < p.y - below) continue;
                        if (y > bestY) { bestY = y; best = j; }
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

    /// <summary>The node a zombie at p is on (or just next to).</summary>
    static int Here(Vector3 p) => FindNode(p, 1f, 0.6f, 3);

    /// <summary>True if p is on open ground you can walk to from the streets.</summary>
    public static bool OnStreets(Vector3 p)
    {
        if (!Ready) return false;
        int i = FindNode(p, 0.3f, 0.3f, 0);
        return i >= 0 && comp[i] == mainComp;
    }

    /// <summary>True if a zombie at <paramref name="from"/> can walk to the player (up stairs included).</summary>
    public static bool CanReachPlayer(Vector3 from)
    {
        if (!Ready) return true;
        int i = Here(from);
        return i >= 0 && targetA >= 0 && costA[i] != Unreached;
    }

    /// <summary>
    /// Direction to walk to follow the field toward the player (flat, normalized), or toward the street below them
    /// if they're out of reach, looking a few cells ahead to smooth corners.
    /// Zero if there is no route (or the grid isn't ready yet).
    /// </summary>
    public static Vector3 FlowDir(Vector3 from, out bool atGoal)
    {
        atGoal = false;
        if (!Ready) return Vector3.zero;
        int i = Here(from);
        if (i < 0) return Vector3.zero;
        int[] cost;
        int target;
        if (targetA >= 0 && costA[i] != Unreached) { cost = costA; target = targetA; }
        else if (fieldB && costB[i] != Unreached) { cost = costB; target = targetB; }
        else return Vector3.zero;
        if (i == target) { atGoal = true; return Vector3.zero; }

        int cur = i;
        for (int step = 0; step < 4; step++)
        {
            int best = cur, bestCost = cost[cur];
            for (int k = 0; k < 8; k++)
            {
                int n = links[cur * 8 + k];
                if (n < 0 || cost[n] >= bestCost) continue;
                best = n;
                bestCost = cost[n];
            }
            if (best == cur) break;
            cur = best;
        }
        Vector3 d = NodePos(cur) - from;
        d.y = 0f;
        return d.sqrMagnitude < 1e-4f ? Vector3.zero : d.normalized;
    }

    /// <summary>Walking distance to the player in metres, or -1 if unknown/unreachable.</summary>
    public static float PathDistance(Vector3 from)
    {
        if (!Ready || targetA < 0) return -1f;
        int i = Here(from);
        if (i < 0 || costA[i] == Unreached) return -1f;
        return costA[i] * 0.1f * Cell;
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
