using UnityEngine;

/// <summary>
/// Simple shootable dummy. Headshots stagger it hard, body shots flinch.
/// Optionally shambles toward the player. Falls over on death and respawns.
/// </summary>
public class RE4Target : MonoBehaviour, IShootable
{
    public int maxHealth = 6;
    public bool chasePlayer = false;
    public float moveSpeed = 0.9f;
    public float aggroRange = 35f;
    public float stopDistance = 1.8f;
    public float respawnDelay = 4f;

    int hp;
    Vector3 spawnPos;
    Quaternion spawnRot;
    Transform visual;
    Renderer[] rends;
    Color[] baseColors;
    Collider[] hitboxes;
    float flash, stagger, staggerUntil, deadSince = -1f, fall;
    Transform player;

    public static RE4Target Create(Vector3 pos, float yaw, bool chase, Color skin, Color clothes)
    {
        var root = new GameObject(chase ? "Villager" : "Dummy");
        root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        var t = root.AddComponent<RE4Target>();
        t.chasePlayer = chase;

        t.visual = new GameObject("Visual").transform;
        t.visual.SetParent(root.transform, false);

        var bodyMat = Prims.Lit(clothes);
        var skinMat = Prims.Lit(skin);
        var legMat = Prims.Lit(clothes * 0.6f);

        void Part(PrimitiveType type, Vector3 p, Vector3 s, Material m, bool head = false, Quaternion? r = null)
        {
            var go = Prims.Make(type, t.visual, p, s, m, true, r);
            var hb = go.AddComponent<TargetHitbox>();
            hb.owner = t;
            hb.isHead = head;
        }

        Part(PrimitiveType.Cube, new Vector3(-0.12f, 0.45f, 0f), new Vector3(0.16f, 0.9f, 0.18f), legMat);
        Part(PrimitiveType.Cube, new Vector3(0.12f, 0.45f, 0f), new Vector3(0.16f, 0.9f, 0.18f), legMat);
        Part(PrimitiveType.Cube, new Vector3(0f, 1.2f, 0f), new Vector3(0.48f, 0.62f, 0.26f), bodyMat);
        Part(PrimitiveType.Cube, new Vector3(-0.32f, 1.3f, 0.22f), new Vector3(0.12f, 0.12f, 0.55f), bodyMat);
        Part(PrimitiveType.Cube, new Vector3(0.32f, 1.3f, 0.22f), new Vector3(0.12f, 0.12f, 0.55f), bodyMat);
        Part(PrimitiveType.Sphere, new Vector3(0f, 1.67f, 0f), Vector3.one * 0.3f, skinMat, true);

        return t;
    }

    void Start()
    {
        spawnPos = transform.position;
        spawnRot = transform.rotation;
        if (!visual) visual = transform;
        rends = visual.GetComponentsInChildren<Renderer>();
        baseColors = new Color[rends.Length];
        for (int i = 0; i < rends.Length; i++) baseColors[i] = rends[i].material.color;
        hitboxes = visual.GetComponentsInChildren<Collider>();
        var p = FindPlayer();
        if (p) player = p.transform;
        hp = maxHealth;
    }

    static RE4Player FindPlayer()
    {
#if UNITY_2023_1_OR_NEWER
        return FindAnyObjectByType<RE4Player>();
#else
        return FindObjectOfType<RE4Player>();
#endif
    }

    public void TakeHit(int damage, TargetHitbox box, Vector3 dir, Vector3 point)
    {
        bool head = box && box.isHead;
        if (deadSince >= 0f) return;
        hp -= damage;
        flash = 1f;

        Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized;
        if (head)
        {
            stagger = 1f;
            staggerUntil = Time.time + 1.3f;
            transform.position += flat * 0.35f;
        }
        else
        {
            stagger = Mathf.Max(stagger, 0.4f);
            staggerUntil = Mathf.Max(staggerUntil, Time.time + 0.35f);
            transform.position += flat * 0.08f;
        }

        if (hp <= 0) Die();
    }

    void Die()
    {
        deadSince = Time.time;
        foreach (var c in hitboxes) c.enabled = false;
    }

    void Respawn()
    {
        deadSince = -1f;
        fall = 0f;
        stagger = 0f;
        hp = maxHealth;
        transform.SetPositionAndRotation(spawnPos, spawnRot);
        foreach (var c in hitboxes) c.enabled = true;
    }

    void Update()
    {
        float dt = Time.deltaTime;

        if (deadSince >= 0f)
        {
            fall = Mathf.MoveTowards(fall, 1f, dt / 0.5f);
            if (Time.time > deadSince + respawnDelay) Respawn();
        }
        else if (chasePlayer && player && Time.time > staggerUntil)
        {
            Vector3 to = player.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < aggroRange && dist > 0.01f)
            {
                Quaternion look = Quaternion.LookRotation(to);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 120f * dt);
                if (dist > stopDistance) transform.position += transform.forward * moveSpeed * dt;
            }
        }

        stagger = Mathf.MoveTowards(stagger, 0f, dt * 1.2f);
        float sway = chasePlayer && deadSince < 0f ? Mathf.Sin(Time.time * 3f + spawnPos.x) * 4f : 0f;
        visual.localRotation = Quaternion.Euler(-85f * fall - 25f * stagger, 0f, sway);

        flash = Mathf.MoveTowards(flash, 0f, dt * 6f);
        for (int i = 0; i < rends.Length; i++)
            rends[i].material.color = Color.Lerp(baseColors[i], Color.white, flash);
    }
}
