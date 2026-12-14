using UnityEngine;

/// <summary>
/// Press Play in any scene that has no RE4Player and this builds the demo:
/// the walled-in city block, the player, and the endless zombie spawner.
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
        RE4CityBlock.Build();   // the whole play area, walled in
        SpawnPlayer();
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

    }

    static void SpawnPlayer()
    {
        var go = new GameObject("Player");
        go.layer = 2; // Ignore Raycast, so the weapon never hits the player
        go.transform.SetPositionAndRotation(RE4CityBlock.PlayerSpawn, Quaternion.identity); // facing north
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
}
