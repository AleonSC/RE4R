using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ground-level pathfinding for the horde, no NavMesh needed.
/// A 0.5 m walkability grid of the play area is scanned with physics checks (a slice per frame, so there is no hitch),
/// then one flow field toward the player is refreshed a few times a second and shared by every zombie:
/// each one just follows the field downhill, so they route around buildings and through doorways.
/// If the player is somewhere they can't walk (a rooftop), the field leads to the nearest reachable ground.
/// </summary>
public static class ZombieNav
{
    public const float Cell = 0.5f;
    const int Unreached = int.MaxValue;
    const int MaxCost = 1100;              // field reaches ~110 m from the player
    const int ScanPerFrame = 12000;

    static Vector3 origin;
    static int W, H, scanned = -1, lastFrame = -1, targetCell = -1;
    static bool[] blocked;
    static int[] cost;
    static float nextRefresh;
    static readonly Collider[] buf = new Collider[16];

    public static bool Ready => scanned >= W * H && W > 0;

    static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
    static readonly int[] DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };
    static readonly int[] DC = { 10, 10, 10, 10, 14, 14, 14, 14 };

    /// <summary>Call every frame (any number of callers; it runs once per frame).</summary>
    public static void Tick(Vector3 playerPos)
    {
        if (lastFrame == Time.frameCount) return;
        lastFrame = Time.frameCount;

        if (scanned < 0) Begin();
        if (!Ready) { Scan(); return; }

        int c = NearestOpen(ToCell(playerPos), 14);
        if (c < 0) return;
        if (c != targetCell && Time.time >= nextRefresh)   // the grid is static: only re-flood when the player moves to a new cell
        {
            Flood(c);
            targetCell = c;
            nextRefresh = Time.time + 0.35f;
        }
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
        blocked = new bool[W * H];
        cost = new int[W * H];
        for (int i = 0; i < cost.Length; i++) cost[i] = Unreached;
        scanned = 0;
    }

    /// <summary>A cell is blocked if anything solid (not an enemy body, not a loose physics prop) fills knee-to-head height.</summary>
    static void Scan()
    {
        int end = Mathf.Min(W * H, scanned + ScanPerFrame);
        var half = new Vector3(Cell * 0.42f, 0.62f, Cell * 0.42f);
        for (int i = scanned; i < end; i++)
        {
            var p = Center(i) + Vector3.up * 1.12f;
            int n = Physics.OverlapBoxNonAlloc(p, half, buf, Quaternion.identity, ~(1 << 2), QueryTriggerInteraction.Ignore);
            bool b = false;
            for (int k = 0; k < n && !b; k++)
            {
                var col = buf[k];
                if (col.GetComponent<TargetHitbox>()) continue;
                if (col.attachedRigidbody && !col.attachedRigidbody.isKinematic) continue; // crates get shoved, not pathed around
                b = true;
            }
            blocked[i] = b;
        }
        scanned = end;
    }

    static void Flood(int start)
    {
        for (int i = 0; i < cost.Length; i++) cost[i] = Unreached;
        var heap = new MinHeap(4096);
        cost[start] = 0;
        heap.Push(0, start);
        while (heap.Count > 0)
        {
            heap.Pop(out int cc, out int c);
            if (cc > cost[c] || cc > MaxCost) continue;
            int x = c % W, z = c / W;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + DX[k], nz = z + DZ[k];
                if (nx < 0 || nz < 0 || nx >= W || nz >= H) continue;
                int n = nz * W + nx;
                if (blocked[n]) continue;
                if (k >= 4 && (blocked[z * W + nx] || blocked[nz * W + x])) continue; // no cutting corners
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

    static int NearestOpen(int c, int radius)
    {
        if (c < 0) return -1;
        if (!blocked[c]) return c;
        int cx = c % W, cz = c / W;
        for (int r = 1; r <= radius; r++)
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r) continue;
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= W || z >= H) continue;
                    int n = z * W + x;
                    if (!blocked[n]) return n;
                }
        return -1;
    }

    /// <summary>
    /// Direction to walk to follow the field toward the player (flat, normalized), looking a few cells ahead to smooth corners.
    /// Zero if there is no route (or the grid isn't ready yet).
    /// </summary>
    public static Vector3 FlowDir(Vector3 from, out bool atGoal)
    {
        atGoal = false;
        if (!Ready || targetCell < 0) return Vector3.zero;
        int c = NearestOpen(ToCell(from), 3);
        if (c < 0 || cost[c] == Unreached) return Vector3.zero;
        if (c == targetCell) { atGoal = true; return Vector3.zero; }
        int cur = c;
        for (int step = 0; step < 4; step++)
        {
            int best = cur, bestCost = cost[cur], x = cur % W, z = cur / W;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + DX[k], nz = z + DZ[k];
                if (nx < 0 || nz < 0 || nx >= W || nz >= H) continue;
                int n = nz * W + nx;
                if (blocked[n] || cost[n] >= bestCost) continue;
                if (k >= 4 && (blocked[z * W + nx] || blocked[nz * W + x])) continue;
                best = n; bestCost = cost[n];
            }
            if (best == cur) break;
            cur = best;
        }
        Vector3 d = Center(cur) - from; d.y = 0f;
        return d.sqrMagnitude < 1e-4f ? Vector3.zero : d.normalized;
    }

    /// <summary>True if the player's spot can be reached on foot (false when they're up on a roof).</summary>
    public static bool PlayerReachable(Vector3 playerPos)
    {
        if (!Ready) return true;
        int c = ToCell(playerPos);
        return c >= 0 && c == targetCell;
    }

    /// <summary>Walking distance to the player in metres, or -1 if unknown/unreachable.</summary>
    public static float PathDistance(Vector3 from)
    {
        if (!Ready) return -1f;
        int c = NearestOpen(ToCell(from), 3);
        if (c < 0 || cost[c] == Unreached) return -1f;
        return cost[c] * 0.1f * Cell;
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
