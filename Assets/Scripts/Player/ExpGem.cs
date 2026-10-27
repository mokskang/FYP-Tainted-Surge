using UnityEngine;

/// An experience gem. It takes the colour of the pollution its enemy came
/// from (the HUD meter colours) and glows, the glow swelling and fading so
/// the gems shimmer - each on its own beat, so a pile of them doesn't
/// pulse in step.
///
/// Put it on the gem prefab's top object. The model's materials should be
/// URP Lit with Emission switched on (the glow needs it); a white texture
/// takes the colour best. Particle systems under the gem (sparkles) get
/// the colour too.
public class ExpGem : MonoBehaviour
{
    [Tooltip("Which pollution's colour the gem shows. Set by whatever drops it.")]
    public PollutionType pollutionType;

    [Tooltip("XP given when it is picked up.")]
    public float xpValue = 1f;

    [Header("Glow")]
    [Tooltip("Glow strength at its dimmest and brightest. Above 1 lights up the Bloom.")]
    public float glowMin = 0.5f;
    public float glowMax = 2.5f;

    [Tooltip("How fast the glow swells and fades.")]
    public float glowSpeed = 3f;

    private MeshRenderer[] meshes;
    private MaterialPropertyBlock block;
    private Color color;
    private float phase;

    /// Called by whatever drops the gem.
    public void Setup(PollutionType type, float xp)
    {
        pollutionType = type;
        xpValue = xp;
        if (block != null) ApplyColour();
    }

    private void Start()
    {
        meshes = GetComponentsInChildren<MeshRenderer>();
        block = new MaterialPropertyBlock();
        phase = Random.Range(0f, Mathf.PI * 2f);
        ApplyColour();
    }

    private void ApplyColour()
    {
        color = PollutionPalette.ColorOf(pollutionType);
        foreach (var ps in GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.startColor = color;
        }
    }

    private void Update()
    {
        // 0..1 and back; squared so the bright moments are short glints.
        float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * glowSpeed + phase);
        float glow = Mathf.Lerp(glowMin, glowMax, wave * wave);

        // A property block colours this gem only, without copying materials.
        block.SetColor("_BaseColor", color);
        block.SetColor("_EmissionColor", color * glow);
        foreach (var r in meshes) r.SetPropertyBlock(block);
    }
}
