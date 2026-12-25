using UnityEngine;

/// <summary>
/// Press Play in any scene that has no RE4Player and this builds the demo:
/// the walled-in city block, the player, the endless zombie spawner and the trader.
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
        new GameObject("Trader").AddComponent<RE4Trader>();               // buys and sells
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
        // As far as the middle of the boundary walls: anything beyond shows from the air
        float gw = RE4CityBlock.Width + 2f * RE4CityBlock.WallMargin + RE4CityBlock.WallThickness, gd = RE4CityBlock.Depth + 2f * RE4CityBlock.WallMargin + RE4CityBlock.WallThickness;
        groundMat.mainTextureScale = new Vector2(gw, gd) * 0.5f;
        // (a safety net: the city has its own streets, and below them the canal)
        var ground = Prims.Make(PrimitiveType.Plane, null, Vector3.down * 6f, new Vector3(gw * 0.1f, 1f, gd * 0.1f), groundMat);
        ground.name = "Ground";

        RE4TimeOfDay.Init();   // day or night, from the pause menu setting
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
        // The player's own small circle of light at night (follows the head, not the aim, so it doesn't swing around)
        var glow = new GameObject("PlayerLight").AddComponent<Light>();
        glow.transform.SetParent(player.CamPivot, false);
        glow.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        glow.type = LightType.Point;
        glow.color = new Color(0.85f, 0.9f, 1f);
        glow.range = 7f;
        glow.intensity = 1.3f;
        glow.shadows = LightShadows.None;
        glow.renderMode = LightRenderMode.ForcePixel;
        RE4TimeOfDay.SetPlayer(player.Cam, glow);
        player.Cam.gameObject.AddComponent<RE4PostFx>();
        go.AddComponent<RE4Parkour>();
        go.AddComponent<RE4ClimbBody>();
        go.AddComponent<RE4Ambience>();
        go.AddComponent<RE4Syringes>();   // upgrade pickups around the map
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.Pistol);
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.Shotgun);
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.Sniper);
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.TMP);
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.BoltThrower);
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.RocketLauncher);
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.Grenade);
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.FlashGrenade);
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.IncendiaryGrenade);
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.Magnum);
        RE4Gun.Add(player.Cam.gameObject, RE4Gun.Kind.Rifle);
        player.Cam.gameObject.AddComponent<RE4WeaponSwitcher>();
        player.Cam.gameObject.AddComponent<RE4Knife>();
        player.Cam.gameObject.AddComponent<RE4Flashlight>();

        // Starting kit: the handgun with plenty of rounds, the knife, and three of each grenade.
        // Every other weapon waits in a case somewhere in the block (PlaceWeaponCases).
        foreach (var g in player.Cam.GetComponents<RE4Gun>())
        {
            if (g.IsThrowable) { g.reserveAmmo = 3 - g.Ammo; continue; }
            g.owned = g.kind == RE4Gun.Kind.Pistol;
            g.reserveAmmo = g.owned ? 200 : 0;
            g.mineReserve = 0; // mine bolts come with the bolt thrower
        }
        player.Cam.gameObject.AddComponent<RE4Inventory>();
        PlaceWeaponCases();
        PlaceRooftopSupplies();
    }

    /// <summary>One weapon case per weapon, each with a box of its ammo beside it (plan coords, see RE4CityBlock.P).</summary>
    static void PlaceWeaponCases()
    {
        Put(RE4Gun.Kind.TMP, 4f, 48f, 0f, 0f, 60);                  // Mill Lane
        Put(RE4Gun.Kind.Shotgun, 19f, 41f, 0f, 90f, 10);            // plaza, north of the fountain
        Put(RE4Gun.Kind.BoltThrower, 58.8f, 54f, 0f, 30f, 8);       // inside the market hall
        Put(RE4Gun.Kind.Magnum, 106f, 52.25f, 1.2f, 0f, 6);         // warehouse loading dock
        Put(RE4Gun.Kind.Rifle, 87f, 18f, 12f, -20f, 20);            // tenement B3 roof (fire escape)
        Put(RE4Gun.Kind.Sniper, 14f, 20f, 23.4f, 45f, 10);          // clock tower roof
        Put(RE4Gun.Kind.RocketLauncher, 103f, 67.25f, 6.6f, 0f, 1); // top of the container stack
    }

    /// <summary>Something worth flying out for on every roof beyond the walls (picked up by touching it, suit or no suit).</summary>
    static void PlaceRooftopSupplies()
    {
        var roofs = RE4CityBlock.Rooftops;
        for (int i = 0; i < roofs.Count; i++)
        {
            Vector3 at = roofs[i] + new Vector3(1.6f, 0.3f, 1.2f);
            switch (i % 6)
            {
                case 0: RE4AmmoBox.Spawn(at, RE4Gun.Kind.RocketLauncher, 2).Keep(); break;
                case 1: RE4AmmoBox.SpawnMoney(at, 1500).Keep(); break;
                case 2: RE4AmmoBox.Spawn(at, RE4Gun.Kind.Magnum, 12).Keep(); break;
                case 3: RE4AmmoBox.SpawnHealth(at, 100).Keep(); break;
                case 4: RE4AmmoBox.Spawn(at, RE4Gun.Kind.Sniper, 15).Keep(); break;
                default: RE4AmmoBox.SpawnGrenades(at, 3).Keep(); break;
            }
        }
    }

    static void Put(RE4Gun.Kind k, float x, float s, float y, float yaw, int ammo)
    {
        var c = RE4WeaponCase.Spawn(RE4CityBlock.P(x, s, y + 0.3f), k, yaw);
        if (ammo > 0) RE4AmmoBox.Spawn(c.transform.position + c.transform.right * 0.9f + Vector3.up * 0.3f, k, ammo).Keep();
    }
}
