using UnityEngine;

/// Colours a white crystal model and makes it glow, and now and then
/// lets it flicker: for a moment it shifts toward a second colour and
/// shines brighter, then settles back. Every crystal flickers on its own
/// time.
///
/// In the Editor (not playing) the colour is only previewed on the model;
/// in Play each crystal gets its own copy of the material, so it can glow
/// (emission) and still fade when it stands between the camera and the
/// player.
[ExecuteAlways]
public class CrystalGlow : MonoBehaviour
{
    public Color color = new Color(0.62f, 0.3f, 1f);
    [Tooltip("How strongly it glows in its own colour (0 = not at all).")]
    [Range(0f, 4f)] public float glow = 0.5f;

    [Header("Flicker")]
    [Tooltip("The colour it shifts toward for a moment.")]
    public Color flickerColor = new Color(0.75f, 1f, 0.25f);
    [Tooltip("How far it shifts (0 = keeps its colour, 1 = fully the other).")]
    [Range(0f, 1f)] public float flickerShift = 0.6f;
    [Tooltip("How strongly it glows at the top of a flicker.")]
    [Range(0f, 6f)] public float flickerGlow = 2.2f;
    [Tooltip("Seconds between two flickers (random between the two).")]
    public Vector2 flickerEvery = new Vector2(4f, 12f);
    [Tooltip("How long one flicker lasts.")]
    public float flickerSeconds = 0.8f;

    private Renderer[] renderers;
    private Material[] materials;       // Play: this crystal's own copies
    private MaterialPropertyBlock preview;
    private float wait;
    private float flicker = -1f;        // seconds into the running flicker; below 0 = none

    private void OnEnable()
    {
        renderers = GetComponentsInChildren<Renderer>(true);

        if (!Application.isPlaying)
        {
            Preview();
            return;
        }

        // Play: no preview block (it would stop the model fading), own materials instead.
        var list = new System.Collections.Generic.List<Material>();
        foreach (Renderer r in renderers)
        {
            r.SetPropertyBlock(null);
            foreach (Material m in r.materials)
            {
                m.EnableKeyword("_EMISSION");
                list.Add(m);
            }
        }
        materials = list.ToArray();
        wait = Random.Range(0f, Mathf.Max(flickerEvery.x, flickerEvery.y));
        Apply(color, glow);
    }

    private void OnDisable()
    {
        if (materials == null) return;
        foreach (Material m in materials)
            if (m != null) Destroy(m);
        materials = null;
    }

    private void OnValidate()
    {
        if (!Application.isPlaying && isActiveAndEnabled)
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            Preview();
        }
    }

    /// Editor only: the colour on the model, without touching the material.
    private void Preview()
    {
        if (renderers == null) return;
        if (preview == null) preview = new MaterialPropertyBlock();
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(preview);
            preview.SetColor("_BaseColor", color);
            r.SetPropertyBlock(preview);
        }
    }

    private void Update()
    {
        if (!Application.isPlaying || materials == null) return;

        if (flicker < 0f)
        {
            wait -= Time.deltaTime;
            if (wait > 0f) return;
            flicker = 0f;
        }

        flicker += Time.deltaTime;
        float length = Mathf.Max(0.05f, flickerSeconds);
        if (flicker >= length)
        {
            flicker = -1f;
            wait = Random.Range(Mathf.Min(flickerEvery.x, flickerEvery.y), Mathf.Max(flickerEvery.x, flickerEvery.y));
            Apply(color, glow);
            return;
        }

        // Up and down once, with a quick tremble on top so it reads as a flicker and not a fade.
        float phase = flicker / length;
        float swell = Mathf.Sin(phase * Mathf.PI);
        float tremble = 0.75f + 0.25f * Mathf.Sin(phase * Mathf.PI * 9f);
        float k = Mathf.Clamp01(swell * tremble);
        Apply(Color.Lerp(color, flickerColor, k * flickerShift), Mathf.Lerp(glow, flickerGlow, k));
    }

    private void Apply(Color c, float strength)
    {
        if (materials == null) return;
        foreach (Material m in materials)
        {
            if (m == null) continue;
            m.SetColor("_BaseColor", c);
            m.SetColor("_EmissionColor", c * strength);
        }
    }
}
