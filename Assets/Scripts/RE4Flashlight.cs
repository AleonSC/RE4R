using UnityEngine;

/// <summary>
/// Shoulder flashlight: a shadow-casting spot beam that trails the camera's aim a little.
/// Toggle with the Flashlight key (T by default). Put on the player camera.
/// </summary>
public class RE4Flashlight : MonoBehaviour
{
    public float range = 25f;
    public float intensity = 2.6f;
    [Tooltip("Cone angle in degrees (inner hotspot is about half).")]
    public float angle = 48f;
    [Tooltip("How fast the beam catches up with where you look (higher = stiffer).")]
    public float follow = 18f;
    public bool startOn = true;

    Light beam;
    AudioSource click;

    void Awake()
    {
        beam = new GameObject("Flashlight").AddComponent<Light>();
        beam.transform.SetParent(transform.parent ? transform.parent : transform, false);
        beam.type = LightType.Spot;
        beam.color = new Color(1f, 0.96f, 0.88f);
        beam.range = range;
        beam.intensity = intensity;
        beam.spotAngle = angle;
        beam.innerSpotAngle = angle * 0.45f;
        beam.shadows = LightShadows.Soft;
        beam.shadowStrength = 0.9f;
        beam.shadowNearPlane = 0.3f;
        beam.renderMode = LightRenderMode.ForcePixel;
        beam.enabled = startOn;

        click = gameObject.AddComponent<AudioSource>();
        click.playOnAwake = false;
        click.spatialBlend = 0f;
        click.volume = 0.35f;
        click.clip = Sfx.Synth("FlashlightClick", 0.04f, (t, lp) => (lp * 3f + Mathf.Sin(t * 2f * Mathf.PI * 3200f) * 0.4f) * Mathf.Exp(-t * 180f), 0.6f);
    }

    void LateUpdate()
    {
        if (RE4PauseMenu.IsPaused) return;
        if (GameInput.FlashlightPressed)
        {
            beam.enabled = !beam.enabled;
            click.Play();
        }

        // held at the right shoulder, slightly below the eye, lagging the aim a touch
        Vector3 pos = transform.position + transform.right * 0.18f - transform.up * 0.12f;
        beam.transform.position = pos;
        float k = 1f - Mathf.Exp(-follow * Time.deltaTime);
        beam.transform.rotation = Quaternion.Slerp(beam.transform.rotation, transform.rotation, k);
    }

    void OnDisable() { if (beam) beam.enabled = false; }
}
