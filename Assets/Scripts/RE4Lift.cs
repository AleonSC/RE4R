using UnityEngine;

/// <summary>
/// The lift inside the Stormglass Spire: a glass car between the market hall floor and the top room, past every room on the way. It waits
/// at whichever end you're nearer. Step in and press Interact; it carries you (and anything else that got in).
/// </summary>
[DefaultExecutionOrder(-40)]   // before the player moves, so they stand on where the floor is now
public class RE4Lift : MonoBehaviour
{
    const float RideTime = 9f, EmptyTime = 4.5f, DoorTime = 0.55f, CarHeight = 2.7f, DoorWidth = 2f;

    float rise, size;
    Vector3 bottom, doorDir;
    Transform car;
    readonly Transform[] carDoors = new Transform[2], landingDoors = new Transform[4];
    readonly BoxCollider[] landingShut = new BoxCollider[2];
    BoxCollider carShut;
    float at, from, to, startedAt = -1f, duration;   // 0 bottom, 1 top
    float carOpen = 1f;
    readonly float[] landingOpen = { 1f, 0f };
    bool riding;
    RE4Player player;
    CharacterController body;
    AudioSource hum;
    AudioClip doorSfx, bell;

    bool Moving => startedAt >= 0f;
    int End => at < 0.5f ? 0 : 1;
    bool PlayerIn
    {
        get
        {
            if (!player) return false;
            Vector3 p = player.transform.position - car.position;
            float lim = size * 0.5f - 0.3f;
            return Mathf.Abs(p.x) < lim && Mathf.Abs(p.z) < lim && p.y > -0.3f && p.y < CarHeight;
        }
    }

    public static RE4Lift Create(Vector3 bottom, float rise, float size, Vector3 doorDir, Material frame, Material wall, Material dark, Material light, Material glass)
    {
        var go = new GameObject("Lift");
        go.transform.position = bottom;
        var l = go.AddComponent<RE4Lift>();
        l.bottom = bottom;
        l.rise = rise;
        l.size = size;
        l.doorDir = doorDir;
        l.Build(frame, wall, dark, light, glass);
        return l;
    }

    void Build(Material frame, Material wall, Material dark, Material light, Material glass)
    {
        // Everything is made looking out of the doors along +z, then turned to face the right way
        var q = Quaternion.LookRotation(doorDir);
        float h = size * 0.5f;
        car = RE4Kit.Part("Car", transform, () =>
        {
            void B(Vector3 c, Vector3 s, Material m, float bevel = 0.01f) => RE4Kit.Box(c, s, Quaternion.identity, m, 1.5f, false, RE4Kit.Side.None, bevel);
            B(new Vector3(0f, -0.06f, 0f), new Vector3(size, 0.12f, size), dark);
            B(new Vector3(0f, 0.004f, 0f), new Vector3(size - 0.3f, 0.01f, size - 0.3f), wall, 0f);
            B(new Vector3(0f, CarHeight + 0.05f, 0f), new Vector3(size, 0.1f, size), dark);
            B(new Vector3(0f, CarHeight * 0.5f, -h + 0.03f), new Vector3(size, CarHeight, 0.06f), wall);
            foreach (float k in new[] { -1f, 1f })
            {
                // Glass, so you see the rooms go by, over a solid foot
                B(new Vector3(k * (h - 0.03f), 0.2f, 0f), new Vector3(0.06f, 0.4f, size), wall);
                B(new Vector3(k * (h - 0.03f), CarHeight - 0.06f, 0f), new Vector3(0.06f, 0.12f, size), frame);
                foreach (float z in new[] { -h + 0.05f, 0f, h - 0.05f }) B(new Vector3(k * (h - 0.03f), CarHeight * 0.5f, z), new Vector3(0.05f, CarHeight, 0.05f), frame);
                RE4Kit.Panel(new Vector3(k * (h - 0.03f), CarHeight * 0.5f + 0.17f, 0f), Vector3.right * k, size - 0.1f, CarHeight - 0.5f, glass);
                B(new Vector3(k * (h - 0.09f), 1f, 0f), new Vector3(0.05f, 0.06f, size - 0.5f), frame);          // rail
                B(new Vector3(k * (h - 0.08f), CarHeight - 0.05f, 0f), new Vector3(0.05f, 0.05f, size - 0.1f), light, 0f);
                B(new Vector3(k * (DoorWidth * 0.5f + (h - DoorWidth * 0.5f) * 0.5f), CarHeight * 0.5f, h - 0.03f), new Vector3(h - DoorWidth * 0.5f, CarHeight, 0.06f), wall);
                B(new Vector3(k * (h - 0.1f), CarHeight * 0.5f, -h + 0.1f), new Vector3(0.06f, CarHeight, 0.06f), light, 0f);
            }
        });
        car.localRotation = q;
        void Hit(Vector3 c, Vector3 s, Transform parent, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = c;
            g.AddComponent<BoxCollider>().size = s;
            g.AddComponent<NoGrapple>();
            var r = g.AddComponent<MeshRenderer>();      // (footsteps look here for the material)
            r.sharedMaterial = dark;
            r.enabled = false;
        }
        Hit(new Vector3(0f, -0.06f, 0f), new Vector3(size, 0.12f, size), car, "Floor");
        Hit(new Vector3(0f, CarHeight + 0.05f, 0f), new Vector3(size, 0.1f, size), car, "Ceiling");
        Hit(new Vector3(0f, CarHeight * 0.5f, -h + 0.03f), new Vector3(size, CarHeight, 0.06f), car, "Wall");
        foreach (float k in new[] { -1f, 1f })
        {
            Hit(new Vector3(k * (h - 0.03f), CarHeight * 0.5f, 0f), new Vector3(0.06f, CarHeight, size), car, "Wall");
            Hit(new Vector3(k * (DoorWidth * 0.5f + (h - DoorWidth * 0.5f) * 0.5f), CarHeight * 0.5f, h - 0.03f), new Vector3(h - DoorWidth * 0.5f, CarHeight, 0.06f), car, "Wall");
        }
        BoxCollider Shut(Transform parent, Vector3 c)
        {
            var g = new GameObject("Doors");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = c;
            var b = g.AddComponent<BoxCollider>();
            b.size = new Vector3(DoorWidth + 0.1f, CarHeight, 0.08f);
            g.AddComponent<NoGrapple>();
            return b;
        }
        Transform Door(Transform parent, float z, float side)
        {
            var d = RE4Kit.Part("Door", parent, () =>
            {
                float w = DoorWidth * 0.5f;
                Vector3 c = new Vector3(0f, CarHeight * 0.5f, 0f);
                foreach (float k in new[] { -1f, 1f })
                {
                    RE4Kit.Box(c + new Vector3(k * (w * 0.5f - 0.04f), 0f, 0f), new Vector3(0.08f, CarHeight, 0.035f), Quaternion.identity, frame, 1.5f, false);
                    RE4Kit.Box(c + new Vector3(0f, k * (CarHeight * 0.5f - 0.04f), 0f), new Vector3(w, 0.08f, 0.035f), Quaternion.identity, frame, 1.5f, false);
                    RE4Kit.Panel(c, Vector3.forward * k, w, CarHeight, glass);
                }
                RE4Kit.Box(c + new Vector3(-side * (w * 0.5f - 0.015f), 0f, 0f), new Vector3(0.03f, CarHeight - 0.1f, 0.04f), Quaternion.identity, light, 1.5f, false);
            });
            d.localPosition = new Vector3(side * DoorWidth * 0.25f, 0f, z);
            return d;
        }
        for (int i = 0; i < 2; i++) carDoors[i] = Door(car, h - 0.03f, i == 0 ? -1f : 1f);
        carShut = Shut(car, new Vector3(0f, CarHeight * 0.5f, h - 0.03f));
        for (int e = 0; e < 2; e++)
        {
            var land = new GameObject(e == 0 ? "Bottom" : "Top").transform;
            land.SetParent(transform, false);
            land.localPosition = Vector3.up * (rise * e);
            land.localRotation = q;
            for (int i = 0; i < 2; i++) landingDoors[e * 2 + i] = Door(land, h + 0.17f, i == 0 ? -1f : 1f);
            landingShut[e] = Shut(land, new Vector3(0f, CarHeight * 0.5f, h + 0.17f));
        }
        var lamp = new GameObject("CarLight").AddComponent<Light>();
        lamp.transform.SetParent(car, false);
        lamp.transform.localPosition = Vector3.up * (CarHeight - 0.4f);
        lamp.type = LightType.Point;
        lamp.color = new Color(0.8f, 0.84f, 1f);
        lamp.range = 4.5f;
        lamp.intensity = RE4Surfaces.Lamp(1.1f);
        lamp.shadows = LightShadows.None;
        ShowDoors();
    }

    void Start()
    {
#if UNITY_2023_1_OR_NEWER
        player = FindAnyObjectByType<RE4Player>();
#else
        player = FindObjectOfType<RE4Player>();
#endif
        if (player) body = player.GetComponent<CharacterController>();
        hum = car.gameObject.AddComponent<AudioSource>();
        hum.clip = Sfx.LiftHum();
        hum.loop = true;
        hum.playOnAwake = false;
        hum.spatialBlend = 1f;
        hum.minDistance = 3f;
        hum.maxDistance = 30f;
        doorSfx = Sfx.LiftDoor();
        bell = Sfx.SuitSleep();
    }

    void Update()
    {
        if (!player) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (!Moving)
        {
            bool inside = PlayerIn;
            if (inside && !player.BuildMode && !player.Suited && player.InputLocked && !RE4PauseMenu.IsPaused && GameInput.InteractPressed) Go(End == 0 ? 1f : 0f, true);
            else if (!inside)
            {
                // Come to whichever end you're at
                Vector3 p = player.transform.position - bottom;
                float mid = p.y > rise * 0.5f ? 1f : 0f, y = p.y - mid * rise;
                if (mid != End && Mathf.Abs(y) < 8f && new Vector2(p.x, p.z).sqrMagnitude < 16f * 16f) Go(mid, false);
            }
        }

        bool open = !Moving;
        Slide(ref carOpen, open, dt);
        for (int e = 0; e < 2; e++) Slide(ref landingOpen[e], open && End == e, dt);
        ShowDoors();

        if (!Moving || Time.time < startedAt + DoorTime) return;
        if (!hum.isPlaying) hum.Play();
        float t = Mathf.Clamp01((Time.time - startedAt - DoorTime) / duration), s = t * t * t * (t * (6f * t - 15f) + 10f);
        float next = Mathf.Lerp(from, to, s), step = (next - at) * rise;
        at = next;
        hum.pitch = 0.7f + 0.7f * Mathf.Sin(t * Mathf.PI);
        hum.volume = 0.3f + 0.7f * Mathf.Sin(t * Mathf.PI);
        bool carry = riding && PlayerIn && body && body.enabled;
        foreach (var z in RE4Target.All)
        {
            if (!z || !z.IsAlive) continue;
            Vector3 p = z.transform.position - car.position;
            if (Mathf.Abs(p.x) < size * 0.5f && Mathf.Abs(p.z) < size * 0.5f && p.y > -0.3f && p.y < CarHeight) z.transform.position += Vector3.up * step;
        }
        car.localPosition = Vector3.up * (at * rise);
        if (carry) player.transform.position += Vector3.up * step;
        Physics.SyncTransforms();       // the player's next move starts from here, on this floor
        if (t < 1f) return;
        at = to;
        startedAt = -1f;
        riding = false;
        hum.Stop();
        Sfx.PlayAt(bell, car.position + Vector3.up * 2f, 0.5f, 3f);
        Sfx.PlayAt(doorSfx, car.position + Vector3.up, 0.8f, 2f);
    }

    void Go(float where, bool withPlayer)
    {
        from = at;
        to = where;
        riding = withPlayer;
        duration = withPlayer ? RideTime : EmptyTime;
        startedAt = Time.time;
        Sfx.PlayAt(doorSfx, car.position + Vector3.up, 0.8f, 2f);
    }

    static void Slide(ref float o, bool open, float dt) => o = Mathf.MoveTowards(o, open ? 1f : 0f, dt / DoorTime);

    void ShowDoors()
    {
        void Pair(Transform a, Transform b, float o)
        {
            float x = DoorWidth * (0.25f + 0.46f * Mathf.SmoothStep(0f, 1f, o));
            a.localPosition = new Vector3(-x, 0f, a.localPosition.z);
            b.localPosition = new Vector3(x, 0f, b.localPosition.z);
        }
        Pair(carDoors[0], carDoors[1], carOpen);
        for (int e = 0; e < 2; e++)
        {
            Pair(landingDoors[e * 2], landingDoors[e * 2 + 1], landingOpen[e]);
            landingShut[e].enabled = Moving || End != e;
        }
        carShut.enabled = Moving;
    }

    void OnGUI()
    {
        if (Moving || !player || !player.InputLocked || player.BuildMode || player.Suited || RE4PauseMenu.IsPaused || RE4Inventory.IsOpen || !PlayerIn) return;
        RE4Hud.Prompt($"[{KeyBindings.Label(GameAction.Interact)}]  {(End == 0 ? "Up to the storm room" : "Down to the market hall")}");
    }
}
