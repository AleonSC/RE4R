using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Film look for the player camera (Resources/RE4Post): soft contact shadows, bloom, filmic tonemapping,
/// a colour grade per time of day, vignette and grain. Built-in render pipeline only; anywhere else it switches itself off.
/// Pause menu → Controls → GAME: Film effects on/off and Brightness (both saved).
/// </summary>
[RequireComponent(typeof(Camera))]
public class RE4PostFx : MonoBehaviour
{
    const string OnKey = "RE4R.FilmFx", BrightKey = "RE4R.Brightness";
    static int on = -1;
    static float brightness = -1f;

    public static bool On
    {
        get { if (on < 0) on = PlayerPrefs.GetInt(OnKey, 1); return on == 1; }
        set { on = value ? 1 : 0; PlayerPrefs.SetInt(OnKey, on); }
    }

    /// <summary>1 = as designed; the picture's exposure is multiplied by this.</summary>
    public static float Brightness
    {
        get { if (brightness < 0f) brightness = PlayerPrefs.GetFloat(BrightKey, 1f); return brightness; }
        set { brightness = Mathf.Clamp(value, 0.5f, 2.5f); PlayerPrefs.SetFloat(BrightKey, brightness); }
    }

    [System.Serializable]
    public struct Look
    {
        public float exposure, white, saturation, contrast, vignette, grain, bloom, bloomFrom, occlusion;
        public Color shadows, highlights;
    }

    public Look night = new Look
    {
        exposure = 1.35f, white = 6f, saturation = 0.92f, contrast = 0.35f, vignette = 0.5f, grain = 0.035f,
        bloom = 0.32f, bloomFrom = 0.7f, occlusion = 0.9f,
        shadows = new Color(0.88f, 1f, 1.14f), highlights = new Color(1.05f, 1f, 0.93f),
    };
    public Look day = new Look
    {
        exposure = 1.45f, white = 5f, saturation = 0.86f, contrast = 0.4f, vignette = 0.38f, grain = 0.02f,
        bloom = 0.16f, bloomFrom = 1.1f, occlusion = 1f,
        shadows = new Color(0.94f, 1f, 1.06f), highlights = new Color(1.04f, 1.01f, 0.94f),
    };
    [Tooltip("How far the darkening in corners reaches (metres).")]
    public float occlusionRadius = 0.7f;

    const int PassBright = 0, PassDown = 1, PassUp = 2, PassAO = 3, PassAOBlur = 4, PassFinal = 5;
    const int Levels = 6;

    Camera cam;
    Material mat;
    readonly RenderTexture[] own = new RenderTexture[Levels];

    void Awake()
    {
        cam = GetComponent<Camera>();
        var shader = Resources.Load<Shader>("RE4Post");
        if (GraphicsSettings.currentRenderPipeline != null || !shader || !shader.isSupported) { enabled = false; return; }
        mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        cam.allowHDR = true;
        cam.depthTextureMode |= DepthTextureMode.Depth;
    }

    void OnDestroy() { if (mat) Destroy(mat); }

    /// <summary>Everything the shader needs that doesn't depend on the picture's size.</summary>
    void SetLook()
    {
        Look k = RE4TimeOfDay.Daytime ? day : night;
        mat.SetVector("_Threshold", new Vector4(k.bloomFrom, k.bloomFrom * 0.6f, 0f, 0f));
        mat.SetFloat("_Spread", 1f);
        mat.SetFloat("_BloomAmount", k.bloom / Levels * 2f);
        mat.SetFloat("_Exposure", k.exposure * Brightness);
        mat.SetFloat("_White", k.white);
        mat.SetFloat("_Saturation", k.saturation);
        mat.SetFloat("_Contrast", k.contrast);
        mat.SetFloat("_Vignette", k.vignette);
        mat.SetFloat("_Grain", k.grain);
        mat.SetFloat("_Seed", Mathf.Repeat(Time.unscaledTime * 7.13f, 1f));
        mat.SetFloat("_FogDensity", RenderSettings.fog ? RenderSettings.fogDensity : 0f);
        mat.SetVector("_ShadowTint", k.shadows);
        mat.SetVector("_LightTint", k.highlights);
        float up = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        mat.SetVector("_AOView", new Vector4(up * cam.aspect, up, occlusionRadius, k.occlusion));
    }

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (!mat || !On) { Graphics.Blit(src, dst); return; }
        SetLook();
        int w = src.width / 2, h = src.height / 2;

        // Contact shadows at half size, then a blur each way that stops at edges
        var ao = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        var ao2 = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        Graphics.Blit(src, ao, mat, PassAO);
        mat.SetVector("_BlurDir", new Vector4(1f, 0f));
        Graphics.Blit(ao, ao2, mat, PassAOBlur);
        mat.SetVector("_BlurDir", new Vector4(0f, 1f));
        Graphics.Blit(ao2, ao, mat, PassAOBlur);
        RenderTexture.ReleaseTemporary(ao2);

        // Bloom: halve down to a few pixels, then add each size back up
        var from = src;
        int n = 0;
        for (; n < Levels && h >= 4; n++, w /= 2, h /= 2)
        {
            own[n] = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            own[n].filterMode = FilterMode.Bilinear;
            Graphics.Blit(from, own[n], mat, n == 0 ? PassBright : PassDown);
            from = own[n];
        }
        for (int i = n - 2; i >= 0; i--)
        {
            var sum = RenderTexture.GetTemporary(own[i].width, own[i].height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            sum.filterMode = FilterMode.Bilinear;
            mat.SetTexture("_BloomTex", own[i]);
            Graphics.Blit(from, sum, mat, PassUp);
            RenderTexture.ReleaseTemporary(own[i]);
            RenderTexture.ReleaseTemporary(from);
            own[i] = from = sum;
        }

        mat.SetTexture("_BloomTex", from == src ? Texture2D.blackTexture : (Texture)from);
        mat.SetTexture("_AOTex", ao);
        Graphics.Blit(src, dst, mat, PassFinal);
        if (from != src) RenderTexture.ReleaseTemporary(from);
        RenderTexture.ReleaseTemporary(ao);
    }
}
