using UnityEngine;

/// <summary>
/// Player health for the zombie demo: health bar, red hurt flash, knockback,
/// and a "YOU ARE DEAD" screen that respawns the player and resets the zombies.
/// </summary>
[RequireComponent(typeof(RE4Player))]
public class PlayerHealth : MonoBehaviour
{
    public int maxHealth = 100;
    public float respawnTime = 3f;

    public int Health { get; private set; }
    public bool IsDead { get; private set; }

    RE4Player player;
    CharacterController cc;
    Vector3 spawnPos;
    Quaternion spawnRot;
    float hurt, deadT, shown;
    Vector3 knock;
    Texture2D white;
    GUIStyle bigStyle, smallStyle;

    void Awake()
    {
        player = GetComponent<RE4Player>();
        cc = GetComponent<CharacterController>();
        Health = maxHealth;
        shown = maxHealth;
        white = Texture2D.whiteTexture;
    }

    void Start()
    {
        spawnPos = transform.position;
        spawnRot = transform.rotation;
    }

    public void TakeDamage(int amount, Vector3 from)
    {
        if (IsDead) return;
        Health = Mathf.Max(0, Health - amount);
        hurt = 1f;
        Vector3 away = transform.position - from; away.y = 0f;
        knock = away.normalized * 3.5f;
        player.AddRecoil(-6f, Random.Range(-5f, 5f), 0f);
        if (Health == 0) { IsDead = true; deadT = 0f; player.enabled = false; }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        hurt = Mathf.MoveTowards(hurt, 0f, dt * 1.6f);
        shown = Mathf.MoveTowards(shown, Health, dt * 60f);

        if (knock.sqrMagnitude > 0.001f && cc.enabled)
        {
            cc.Move(knock * dt);
            knock = Vector3.MoveTowards(knock, Vector3.zero, dt * 14f);
        }

        if (IsDead)
        {
            deadT += dt;
            if (deadT > respawnTime) Respawn();
        }
    }

    void Respawn()
    {
        cc.enabled = false;
        transform.SetPositionAndRotation(spawnPos, spawnRot);
        cc.enabled = true;
        Health = maxHealth;
        shown = maxHealth;
        IsDead = false;
        knock = Vector3.zero;
        player.enabled = true;
        ZombieEnemy.ResetAll();
    }

    void OnGUI()
    {
        if (bigStyle == null)
        {
            bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
        }

        // hurt vignette
        float a = IsDead ? Mathf.Min(0.75f, deadT * 0.5f) : hurt * 0.45f;
        if (a > 0.01f)
        {
            GUI.color = new Color(0.55f, 0f, 0f, a);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
        }

        // health bar, bottom-left
        float w = 260f, h = 14f, x = 24f, y = Screen.height - 48f;
        float k = shown / maxHealth;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(x - 3, y - 3, w + 6, h + 6), white);
        GUI.color = k > 0.5f ? new Color(0.35f, 0.85f, 0.35f) : k > 0.25f ? new Color(0.95f, 0.75f, 0.2f) : new Color(0.95f, 0.2f, 0.15f);
        GUI.DrawTexture(new Rect(x, y, w * k, h), white);
        GUI.color = Color.white;
        GUI.Label(new Rect(x, y - 22, 200, 20), $"HEALTH  {Health}", smallStyle);

        if (IsDead)
        {
            GUI.color = new Color(0.85f, 0.08f, 0.05f, Mathf.Clamp01(deadT * 1.5f));
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "YOU ARE DEAD", bigStyle);
            GUI.color = Color.white;
        }
    }
}
