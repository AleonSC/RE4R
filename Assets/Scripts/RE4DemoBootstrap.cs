using UnityEngine;

/// <summary>
/// Press Play in any scene that has no RE4Player and this builds the demo:
/// a big flat plane, some cover, a shooting range and a few shambling villagers.
/// </summary>
public static class RE4DemoBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
#if UNITY_2023_1_OR_NEWER
        if (Object.FindAnyObjectByType<RE4Player>() != null) return;
#else
        if (Object.FindObjectOfType<RE4Player>() != null) return;
#endif
        foreach (var c in Camera.allCameras) c.gameObject.SetActive(false);

        BuildWorld();
        BuildParkourCourse();
        RE4CityBlock.Build();
        SpawnPlayer();
        SpawnTargets();
        new GameObject("ZombieSpawner").AddComponent<RE4ZombieSpawner>(); // endless horde
    }

    static void BuildWorld()
    {
        // Ground with a 1m checker so movement speed is readable.
        var tex = new Texture2D(2, 2) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        Color a = new Color(0.42f, 0.4f, 0.36f), b = new Color(0.37f, 0.35f, 0.31f);
        tex.SetPixels(new[] { a, b, b, a });
        tex.Apply();

        var groundMat = Prims.Lit(Color.white);
        groundMat.mainTexture = tex;
        groundMat.mainTextureScale = new Vector2(100f, 100f);
        var ground = Prims.Make(PrimitiveType.Plane, null, Vector3.zero, new Vector3(20f, 1f, 20f), groundMat);
        ground.name = "Ground";

#if UNITY_2023_1_OR_NEWER
        bool hasLight = Object.FindAnyObjectByType<Light>() != null;
#else
        bool hasLight = Object.FindObjectOfType<Light>() != null;
#endif
        if (!hasLight)
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.color = new Color(1f, 0.93f, 0.82f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.012f;
        RenderSettings.fogColor = new Color(0.6f, 0.62f, 0.62f);

        // Scattered cover / landmarks
        var rng = new System.Random(4);
        var wood = Prims.Lit(new Color(0.4f, 0.28f, 0.16f));
        var stone = Prims.Lit(new Color(0.5f, 0.5f, 0.5f));
        for (int i = 0; i < 30; i++)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dist = 10f + (float)rng.NextDouble() * 60f;
            Vector3 p = new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
            if (Mathf.Abs(p.x) < 4f && p.z > 0f) continue; // keep the range lane clear
            if (Mathf.Abs(p.x) < 26f && p.z < -4f && p.z > -60f) continue; // keep the parkour course clear
            if (RE4CityBlock.Contains(p, 10f)) continue;                     // keep the city block clear
            float s = 1f + (float)rng.NextDouble() * 2f;
            float h = 1f + (float)rng.NextDouble() * 3f;
            Prims.Make(PrimitiveType.Cube, null, p + Vector3.up * h * 0.5f, new Vector3(s, h, s),
                       i % 3 == 0 ? stone : wood, true, Quaternion.Euler(0f, (float)rng.NextDouble() * 90f, 0f));
        }

        // Physics crates near spawn to shoot around
        var crate = Prims.Lit(new Color(0.55f, 0.42f, 0.25f));
        for (int i = 0; i < 6; i++)
        {
            var c = Prims.Make(PrimitiveType.Cube, null, new Vector3(-6f + i * 0.7f, 0.3f + (i % 2) * 0.6f, 6f),
                               Vector3.one * 0.6f, crate);
            c.AddComponent<Rigidbody>().mass = 2f;
        }
    }

    /// <summary>Parkour course behind the spawn point (look back: S+Shift).</summary>
    static void BuildParkourCourse()
    {
        var concrete = Prims.Lit(new Color(0.55f, 0.55f, 0.52f));
        var brick = Prims.Lit(new Color(0.5f, 0.32f, 0.26f));
        var accent = Prims.Lit(new Color(0.85f, 0.6f, 0.15f));

        void Block(Vector3 center, Vector3 size, Material m) =>
            Prims.Make(PrimitiveType.Cube, null, center, size, m).name = "Parkour";
        void Box(float x, float z, float w, float h, float d, Material m) =>
            Block(new Vector3(x, h * 0.5f, z), new Vector3(w, h, d), m);

        // Vault lane: low thin walls (sprint + Space)
        for (int i = 0; i < 3; i++) Box(0f, -8f - i * 5f, 4f, 1f, 0.4f, accent);

        // Mantle practice: 1.5 m and 2.2 m blocks
        Box(-6f, -9f, 2f, 1.5f, 2f, concrete);
        Box(-6f, -14f, 2f, 2.2f, 2f, concrete);

        // Rooftop route: step block → roof A (4 m) → 3 m gap → roof B → wall run → roof C (5 m) → tower (8 m)
        Box(8f, -11f, 2f, 1.8f, 2f, concrete);
        Box(8f, -17f, 8f, 4f, 8f, brick);          // A: z -21..-13
        Box(8f, -28f, 8f, 4f, 8f, brick);          // B: z -32..-24
        Block(new Vector3(12.4f, 3f, -36f), new Vector3(0.5f, 6f, 9f), concrete); // wall-run wall beside the gap
        Box(8f, -44f, 8f, 5f, 8f, brick);          // C: z -48..-40
        Box(8f, -51f, 3f, 8f, 3f, concrete);       // tower: jump off for fall damage / safety roll

        // Parallel walls for chained wall jumps
        Block(new Vector3(-14f, 2f, -30f), new Vector3(0.5f, 4f, 16f), concrete);
        Block(new Vector3(-18.5f, 2f, -30f), new Vector3(0.5f, 4f, 16f), concrete);
        Box(-16.25f, -39.5f, 5f, 3.2f, 3f, brick);  // ledge at the end of the walls

        // Grapple swing frames: tall posts with a crossbar to hook onto
        var steel = Prims.Lit(new Color(0.3f, 0.32f, 0.36f));
        foreach (float z in new[] { -28f, -40f, -52f })
        {
            Block(new Vector3(-3f, 5f, z), new Vector3(0.4f, 10f, 0.4f), steel);
            Block(new Vector3(3f, 5f, z), new Vector3(0.4f, 10f, 0.4f), steel);
            Block(new Vector3(0f, 10f, z), new Vector3(6.4f, 0.4f, 0.4f), steel);
        }

        // Updraft beside the swing frames: jump off a frame, open the glider (Space) and ride it up.
        RE4Updraft.Create(new Vector3(8f, 0f, -40f), 2.5f, 18f);
    }

    static void SpawnPlayer()
    {
        var go = new GameObject("Player");
        go.layer = 2; // Ignore Raycast, so the weapon never hits the player
        go.transform.position = new Vector3(0f, 0.05f, 0f);
        var cc = go.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        var player = go.AddComponent<RE4Player>();
        go.AddComponent<RE4Parkour>();
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.Pistol);
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.Shotgun);
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.Sniper);
        player.Cam.gameObject.AddComponent<RE4WeaponSwitcher>();
        player.Cam.gameObject.AddComponent<RE4Knife>();
    }

    static void SpawnTargets()
    {
        Color skin = new Color(0.8f, 0.65f, 0.5f);

        // Static range dummies straight ahead
        for (int i = 0; i < 3; i++)
            RE4Target.Create(new Vector3(-2.5f + i * 2.5f, 0f, 10f + i * 5f), 180f, false, skin, new Color(0.3f, 0.35f, 0.45f));

        // Long-range dummies for the scope, plus a line of three to test bullet penetration
        RE4Target.Create(new Vector3(6f, 0f, 45f), 180f, false, skin, new Color(0.45f, 0.3f, 0.3f));
        RE4Target.Create(new Vector3(-3f, 0f, 70f), 180f, false, skin, new Color(0.45f, 0.3f, 0.3f));
        for (int i = 0; i < 3; i++)
            RE4Target.Create(new Vector3(-8f, 0f, 20f + i * 1.5f), 180f, false, skin, new Color(0.3f, 0.45f, 0.3f));

        // Zombies that shamble toward you (villager AI wearing the procedural zombie body)
        Vector3[] spots = { new Vector3(5f, 0f, 7f), new Vector3(-14f, 0f, 28f), new Vector3(10f, 0f, 32f), new Vector3(22f, 0f, 18f),
                            new Vector3(-24f, 0f, 12f), new Vector3(-6f, 0f, -26f) };
        for (int i = 0; i < spots.Length; i++)
            RE4Target.CreateZombie(spots[i], 180f + i * 23f, i);
    }
}
