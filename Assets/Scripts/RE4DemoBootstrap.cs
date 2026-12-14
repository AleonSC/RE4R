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

        // Turn off the scene's own sun (new scenes come with a "Directional Light")
#if UNITY_2023_1_OR_NEWER
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
#else
        foreach (var l in Object.FindObjectsOfType<Light>())
#endif
            if (l.type == LightType.Directional) l.gameObject.SetActive(false);
        RenderSettings.sun = null;

        // Night: no sun, no sky, near-black ambient. You only see what a light touches,
        // so zombies walk out of the dark into your small circle of light.
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.012f, 0.013f, 0.018f);
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.reflectionIntensity = 0f;
        RenderSettings.fog = true;              // a little black haze so lamp pools fade with distance
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.02f;
        RenderSettings.fogColor = Color.black;
        QualitySettings.pixelLightCount = 12;   // lamps + player light + muzzle flash, all per-pixel (no blobby vertex lights)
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
        player.Cam.clearFlags = CameraClearFlags.SolidColor;
        player.Cam.backgroundColor = Color.black;

        // The player's own small circle of light (follows the head, not the aim, so it doesn't swing around)
        var glow = new GameObject("PlayerLight").AddComponent<Light>();
        glow.transform.SetParent(player.CamPivot, false);
        glow.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        glow.type = LightType.Point;
        glow.color = new Color(0.85f, 0.9f, 1f);
        glow.range = 7f;
        glow.intensity = 1.3f;
        glow.shadows = LightShadows.None;
        glow.renderMode = LightRenderMode.ForcePixel;
        go.AddComponent<RE4Parkour>();
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.Pistol);
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.Shotgun);
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.Sniper);
        player.Cam.gameObject.AddComponent<RE4WeaponSwitcher>();
        player.Cam.gameObject.AddComponent<RE4Knife>();
        player.Cam.gameObject.AddComponent<RE4Flashlight>();
    }
}
