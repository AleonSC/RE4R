using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Day / night switch (pause menu → Controls → GAME → Daytime, saved).
/// Night: a low moon behind drifting cloud, dark blue haze and very little ambient light; lamps, the player light and
/// the flashlight do the rest. Day: low warm sun through broken cloud, light haze.
/// The sky is one shader (Resources/RE4Sky) whose horizon colour matches the fog, so far streets melt into it.
/// </summary>
public static class RE4TimeOfDay
{
    const string Key = "RE4R.Daytime";
    static int daytime = -1;

    static Light sun, playerLight;
    static Camera cam;
    static bool captured;
    static Material daySkybox;   // the scene's own, used only if our sky shader is missing

    /// <summary>Everything that differs between night and day.</summary>
    class Mood
    {
        public Color zenith, horizon, cloudLit, cloudDark, disc, below;
        public float discSize, discPower, glow, cover, stars, craters;
        public Color ambientSky, ambientSide, ambientGround;
        public float fog, reflections;
        public Material sky;
        public Cubemap reflection;
    }

    static readonly Mood Night = new Mood
    {
        zenith = new Color(0.035f, 0.055f, 0.10f), horizon = new Color(0.095f, 0.125f, 0.17f), below = new Color(0.03f, 0.035f, 0.045f),
        cloudLit = new Color(0.30f, 0.36f, 0.45f), cloudDark = new Color(0.05f, 0.065f, 0.095f), disc = new Color(0.86f, 0.93f, 1f),
        discSize = 0.032f, discPower = 2.2f, glow = 0.35f, cover = 0.52f, stars = 0.9f, craters = 1f,
        ambientSky = new Color(0.115f, 0.145f, 0.20f), ambientSide = new Color(0.08f, 0.095f, 0.125f), ambientGround = new Color(0.05f, 0.052f, 0.06f),
        fog = 0.0135f, reflections = 0.8f,
    };
    static readonly Mood Day = new Mood
    {
        zenith = new Color(0.27f, 0.39f, 0.54f), horizon = new Color(0.66f, 0.70f, 0.72f), below = new Color(0.27f, 0.26f, 0.24f),
        cloudLit = new Color(0.97f, 0.94f, 0.88f), cloudDark = new Color(0.46f, 0.51f, 0.57f), disc = new Color(1f, 0.94f, 0.80f),
        discSize = 0.02f, discPower = 6f, glow = 0.9f, cover = 0.56f, stars = 0f, craters = 0f,
        ambientSky = new Color(0.44f, 0.51f, 0.60f), ambientSide = new Color(0.37f, 0.40f, 0.43f), ambientGround = new Color(0.25f, 0.23f, 0.20f),
        fog = 0.0042f, reflections = 0.75f,
    };
    static Light moon;
    static float thin = 1f;
    static Shader skyShader;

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

    /// <summary>Called once the world is built. Grabs (or makes) the sun, makes the moon.</summary>
    public static void Init()
    {
        if (!captured)
        {
            daySkybox = RenderSettings.skybox;
            captured = true;
        }

#if UNITY_6000_7_OR_NEWER
        foreach (var l in Object.FindObjectsByType<Light>())
#elif UNITY_2023_1_OR_NEWER
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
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
        moon = new GameObject("Moon").AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.62f, 0.76f, 1f);
        moon.intensity = 0.42f;
        moon.shadows = LightShadows.Soft;
        moon.shadowStrength = 0.96f;    // or moonlight would leak into the houses
        moon.shadowNormalBias = 0.3f;
        moon.transform.rotation = Quaternion.Euler(38f, 152f, 0f);
        moon.gameObject.SetActive(false);

        skyShader = Resources.Load<Shader>("RE4Sky");
        if (skyShader && !skyShader.isSupported) skyShader = null;
        QualitySettings.pixelLightCount = 12;   // lamps + player light + flashlight + muzzle flash, all per-pixel
        QualitySettings.antiAliasing = Mathf.Max(4, QualitySettings.antiAliasing);   // railings, wires and ladders are thin
        QualitySettings.shadowDistance = 90f;
        QualitySettings.shadowCascades = 4;
        QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
        Apply();
    }

    /// <summary>The player's camera and its small circle of light (only on at night).</summary>
    public static void SetPlayer(Camera playerCam, Light light)
    {
        cam = playerCam;
        playerLight = light;
        Apply();
    }

    /// <summary>The haze lies in the streets: from up on the spire or in the air you see across the city.</summary>
    public static void SetHeight(float y)
    {
        float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14f, 90f, y));
        thin = Mathf.Lerp(1f, 0.3f, t);
        RenderSettings.fogDensity = (Daytime ? Day : Night).fog * thin;
    }

    public static void Apply()
    {
        bool day = Daytime;
        if (sun)
        {
            sun.gameObject.SetActive(day);
            sun.color = new Color(1f, 0.88f, 0.70f);
            sun.intensity = QualitySettings.activeColorSpace == ColorSpace.Gamma ? 1.15f : 1.4f;
        }
        if (moon) moon.gameObject.SetActive(!day);
        RenderSettings.sun = day ? sun : moon;
        if (playerLight) playerLight.enabled = !day;

        Mood m = day ? Day : Night;
        if (skyShader)
        {
            SetSky(m, day ? sun : moon);
            RenderSettings.skybox = m.sky;
        }
        else RenderSettings.skybox = day ? daySkybox : null;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = m.ambientSky;
        RenderSettings.ambientEquatorColor = m.ambientSide;
        RenderSettings.ambientGroundColor = m.ambientGround;

        if (!m.reflection) m.reflection = MakeReflection(m);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
#if UNITY_2022_1_OR_NEWER
        RenderSettings.customReflectionTexture = m.reflection;
#else
        RenderSettings.customReflection = m.reflection;
#endif
        RenderSettings.reflectionIntensity = m.reflections;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = m.fog * thin;
        RenderSettings.fogColor = m.horizon;

        RE4Surfaces.OnTimeOfDay(day);

        if (cam)
        {
            cam.clearFlags = RenderSettings.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = m.horizon;
        }
        DynamicGI.UpdateEnvironment();   // refresh the ambient probe after the sky change
    }

    static void SetSky(Mood m, Light source)
    {
        if (!m.sky) m.sky = new Material(skyShader) { name = "Sky" };
        m.sky.SetColor("_Zenith", m.zenith);
        m.sky.SetColor("_Horizon", m.horizon);
        m.sky.SetColor("_CloudLit", m.cloudLit);
        m.sky.SetColor("_CloudDark", m.cloudDark);
        m.sky.SetColor("_Disc", m.disc);
        m.sky.SetVector("_DiscDir", source ? -source.transform.forward : Vector3.up);
        m.sky.SetFloat("_DiscSize", m.discSize);
        m.sky.SetFloat("_DiscPower", m.discPower);
        m.sky.SetFloat("_Glow", m.glow);
        m.sky.SetFloat("_Cover", m.cover);
        m.sky.SetFloat("_Stars", m.stars);
        m.sky.SetFloat("_Craters", m.craters);
    }

    /// <summary>
    /// What wet cobbles, glass and metal mirror: a soft copy of the sky, bright band low down, dark below.
    /// Each smaller mip is the same picture blurred a bit more (rough surfaces read those).
    /// </summary>
    static Cubemap MakeReflection(Mood m)
    {
        const int size = 32;
        var cube = new Cubemap(size, TextureFormat.RGBA32, true) { name = "SkyReflection", wrapMode = TextureWrapMode.Clamp };
        Color average = (m.zenith + m.horizon + m.below) / 3f;
        for (int mip = 0, n = size; n >= 1; mip++, n /= 2)
        {
            float blur = mip / 5f, band = Mathf.Lerp(0.05f, 0.7f, blur);
            var px = new Color[n * n];
            for (int f = 0; f < 6; f++)
            {
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                        float len = Mathf.Sqrt(u * u + v * v + 1f);
                        float h = (f == 2 ? 1f : f == 3 ? -1f : -v) / len;    // how far up this texel looks
                        Color up = Color.Lerp(m.horizon, Color.Lerp(m.zenith, m.cloudLit, 0.3f), Mathf.Clamp01(h * 1.6f));
                        Color c = Color.Lerp(m.below, up, Mathf.SmoothStep(0f, 1f, (h + band) / (2f * band)));
                        c = Color.Lerp(c, average, blur * 0.6f);
                        c.a = 1f;
                        px[y * n + x] = c;
                    }
                cube.SetPixels(px, (CubemapFace)f, mip);
            }
        }
        cube.Apply(false);
        return cube;
    }
}
