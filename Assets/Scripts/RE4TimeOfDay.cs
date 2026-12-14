using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Day / night switch (pause menu → Controls → GAME → Daytime, saved).
/// Night: no sun, black sky, near-black ambient and fog; you see only what lamps, the player light and the flashlight touch.
/// Day: the scene's sun, sky and grey haze.
/// </summary>
public static class RE4TimeOfDay
{
    const string Key = "RE4R.Daytime";
    static int daytime = -1;

    static Light sun, playerLight;
    static Camera cam;
    static bool captured;
    static Material daySkybox;
    static AmbientMode dayAmbientMode;
    static Color daySky, dayEquator, dayGround;
    static DefaultReflectionMode dayReflMode;
    static float dayReflIntensity;

    public static bool Daytime
    {
        get { if (daytime < 0) daytime = PlayerPrefs.GetInt(Key, 0); return daytime == 1; }
        set
        {
            if (value == Daytime) return;
            daytime = value ? 1 : 0;
            PlayerPrefs.SetInt(Key, daytime);
            Apply();
        }
    }

    /// <summary>Called once the world is built. Grabs (or makes) the sun and remembers the scene's day settings.</summary>
    public static void Init()
    {
        if (!captured)
        {
            daySkybox = RenderSettings.skybox;
            dayAmbientMode = RenderSettings.ambientMode;
            daySky = RenderSettings.ambientSkyColor;
            dayEquator = RenderSettings.ambientEquatorColor;
            dayGround = RenderSettings.ambientGroundColor;
            dayReflMode = RenderSettings.defaultReflectionMode;
            dayReflIntensity = RenderSettings.reflectionIntensity;
            captured = true;
        }

#if UNITY_2023_1_OR_NEWER
#pragma warning disable CS0618 // sort-mode overload deprecated in newer Unity; still needed for older 2023/6.0
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
#pragma warning restore CS0618
#else
        foreach (var l in Object.FindObjectsOfType<Light>())
#endif
            if (l.type == LightType.Directional && !sun) sun = l;

        if (!sun)
        {
            sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.color = new Color(1f, 0.93f, 0.82f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
        }
        QualitySettings.pixelLightCount = 12;   // lamps + player light + flashlight + muzzle flash, all per-pixel
        Apply();
    }

    /// <summary>The player's camera and its small circle of light (only on at night).</summary>
    public static void SetPlayer(Camera playerCam, Light light)
    {
        cam = playerCam;
        playerLight = light;
        Apply();
    }

    public static void Apply()
    {
        bool day = Daytime;
        if (sun) sun.gameObject.SetActive(day);
        RenderSettings.sun = day ? sun : null;
        if (playerLight) playerLight.enabled = !day;

        if (day)
        {
            RenderSettings.skybox = daySkybox;
            RenderSettings.ambientMode = dayAmbientMode;
            RenderSettings.ambientSkyColor = daySky;
            RenderSettings.ambientEquatorColor = dayEquator;
            RenderSettings.ambientGroundColor = dayGround;
            RenderSettings.defaultReflectionMode = dayReflMode;
            RenderSettings.reflectionIntensity = dayReflIntensity;
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.fogColor = new Color(0.6f, 0.62f, 0.62f);
        }
        else
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.012f, 0.013f, 0.018f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fogDensity = 0.02f;   // a little black haze so lamp pools fade with distance
            RenderSettings.fogColor = Color.black;
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;

        if (cam)
        {
            cam.clearFlags = day && daySkybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = day ? new Color(0.6f, 0.62f, 0.62f) : Color.black;
        }
        DynamicGI.UpdateEnvironment();   // refresh the ambient probe after the sky change
    }
}
