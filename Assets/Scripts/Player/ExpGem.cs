using UnityEngine;

/// An experience gem. It keeps cycling through the four pollution colours
/// (the HUD meter colours: Air, Water, Waste, Soil), lingering a moment on
/// each, and glows, the glow swelling and fading so the gems shimmer -
/// each gem on its own beat, so a pile of them doesn't change in step.
///
/// Put it on the gem prefab's top object. The model's materials should be
/// URP Lit with Emission switched on and an emission colour that isn't
/// black (Unity switches emission off for black); the script replaces the
/// colour anyway. A white texture takes the colours best. Particle systems
/// under the gem (sparkles) follow the colour too.
public class ExpGem : MonoBehaviour
{
    [Tooltip("XP given when it is picked up.")]
    public float xpValue = 1f;

    [Header("Colour")]
    [Tooltip("How many colours it moves through per second.")]
    public float colourCycleSpeed = 0.6f;

    [Header("Glow")]
    [Tooltip("Glow strength at its dimmest and brightest. Above 1 lights up the Bloom.")]
    public float glowMin = 0.3f;
    public float glowMax = 3f;

    [Tooltip("How fast the glow swells and fades.")]
    public float glowSpeed = 3f;

    private static readonly PollutionType[] Cycle =
        { PollutionType.Air, PollutionType.Water, PollutionType.Waste, PollutionType.Soil };

    private MeshRenderer[] meshes;
    private ParticleSystem[] sparkles;
    private MaterialPropertyBlock block;
    private float colourOffset;
    private float glowPhase;

    /// Called by whatever drops the gem.
    public void Setup(float xp)
    {
        xpValue = xp;
    }

    private void Start()
    {
        meshes = GetComponentsInChildren<MeshRenderer>();
        sparkles = GetComponentsInChildren<ParticleSystem>();
        block = new MaterialPropertyBlock();
        colourOffset = Random.Range(0f, Cycle.Length);
        glowPhase = Random.Range(0f, Mathf.PI * 2f);
    }

    private void Update()
    {
        Color color = CurrentColour();

        // 0..1 and back; squared so the bright moments are short glints.
        float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * glowSpeed + glowPhase);
        float glow = Mathf.Lerp(glowMin, glowMax, wave * wave);

        // A property block colours this gem only, without copying materials.
        block.SetColor("_BaseColor", color);
        block.SetColor("_EmissionColor", color * glow);
        foreach (var r in meshes) r.SetPropertyBlock(block);

        foreach (var ps in sparkles)
        {
            var main = ps.main;
            main.startColor = color;
        }
    }

    /// Where the gem is in its Air -> Water -> Waste -> Soil -> Air loop.
    private Color CurrentColour()
    {
        float t = Mathf.Repeat(Time.time * colourCycleSpeed + colourOffset, Cycle.Length);
        int from = (int)t;
        int to = (from + 1) % Cycle.Length;

        // Smoothstep: rests on each colour, then blends quickly to the next.
        float blend = t - from;
        blend = blend * blend * (3f - 2f * blend);

        return Color.Lerp(PollutionPalette.ColorOf(Cycle[from]), PollutionPalette.ColorOf(Cycle[to]), blend);
    }
}
