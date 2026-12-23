using UnityEngine;

/// <summary>
/// Shoulder flashlight: a shadow-casting spot beam that trails the camera's aim a little.
/// Toggle with the Flashlight key (T by default). Put on the player camera.
/// </summary>
public class RE4Flashlight : MonoBehaviour
{
    public float range = 32f;
    public float intensity = 2.9f;
    [Tooltip("Cone angle in degrees, out to the last of the spill (the hotspot is about a third).")]
    public float angle = 74f;
    [Tooltip("Something this close (metres) gets the dimmest beam, as your eyes would adjust to it; full strength by dimFar.")]
    public float dimNear = 0.6f, dimFar = 9f;
    [Tooltip("How fast the beam catches up with where you look (higher = stiffer).")]
    public float follow = 18f;
    public bool startOn = true;
    /// <summary>Shine from here rather than from the camera (looking on from behind the suit).</summary>
    [System.NonSerialized] public Transform from;

    Light beam;
    AudioSource click;
    float adapt = 1f, reach;
    bool gamma, wasDay;

    void Awake()
    {
        beam = new GameObject("Flashlight").AddComponent<Light>();
        beam.transform.SetParent(transform.parent ? transform.parent : transform, false);
        beam.type = LightType.Spot;
        beam.color = new Color(1f, 0.96f, 0.88f);
        beam.range = range;
        gamma = QualitySettings.activeColorSpace == ColorSpace.Gamma;
        beam.intensity = intensity;
        beam.spotAngle = angle;
        beam.innerSpotAngle = angle * 0.35f;
        beam.cookie = RE4Surfaces.TorchBeam();   // hotspot, reflector ring and soft edge instead of a flat disc
        beam.shadows = LightShadows.Soft;
        beam.shadowStrength = 0.9f;
        beam.shadowNearPlane = 0.3f;
        beam.renderMode = LightRenderMode.ForcePixel;
        wasDay = RE4TimeOfDay.Daytime;
        beam.enabled = startOn && !wasDay;

        click = gameObject.AddComponent<AudioSource>();
        click.playOnAwake = false;
        click.spatialBlend = 0f;
        click.clip = Sfx.FlashlightClick(); // level is set in Sfx.Level
    }

    void LateUpdate()
    {
        if (RE4PauseMenu.IsPaused) return;
        if (wasDay != RE4TimeOfDay.Daytime)   // switched in the pause menu: on at nightfall, off at daybreak
        {
            wasDay = !wasDay;
            beam.enabled = !wasDay;
        }
        if (GameInput.FlashlightPressed)
        {
            beam.enabled = !beam.enabled;
            click.Play();
        }

        // held at the right shoulder, slightly below the eye, lagging the aim a touch
        Vector3 eye = from ? from.position : transform.position, pos = eye + transform.right * 0.18f - transform.up * 0.12f;
        float k = 1f - Mathf.Exp(-follow * Time.deltaTime);
        beam.transform.rotation = Quaternion.Slerp(beam.transform.rotation, transform.rotation, k);

        // Shine from just past the hands, or they'd be lit to white and hide half the beam (but never from inside a wall)
        beam.transform.position = pos + beam.transform.forward * Mathf.Min(0.42f, reach);

        // Ease off when the hotspot is on something close, so walls at arm's length don't burn out to white
        float d = Physics.SphereCast(eye, 0.15f, beam.transform.forward, out var hit, dimFar, ~0, QueryTriggerInteraction.Ignore)
                ? hit.distance : dimFar;
        for (int side = -1; side <= 1; side += 2)   // someone standing in the edge of the beam counts too, a bit less
            if (Physics.Raycast(eye, beam.transform.rotation * Quaternion.Euler(0f, side * 8f, 0f) * Vector3.forward, out var near, dimFar, ~0, QueryTriggerInteraction.Ignore))
                d = Mathf.Min(d, near.distance * 1.3f);
        float want = Mathf.Lerp(0.16f, 1f, Mathf.Pow(Mathf.InverseLerp(dimNear, dimFar, d), 0.8f));
        reach = Mathf.Max(0f, d - 0.25f);
        adapt = Mathf.Lerp(adapt, want, 1f - Mathf.Exp(-6f * Time.deltaTime));
        beam.intensity = gamma ? intensity * 1.25f * Mathf.Pow(adapt, 1.7f) : intensity * adapt;   // same look in either colour space
    }

    void OnDisable() { if (beam) beam.enabled = false; }
}
