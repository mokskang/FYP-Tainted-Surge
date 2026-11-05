using UnityEngine;

/// How one Rainfall cloud looks: it puffs up when its wave starts, bobs
/// gently while it rains, and when the wave ends it shrinks away while the
/// rain already falling lands, then removes itself. PlayerRain builds it
/// and does the damage; a leaving cloud no longer hurts anything. While it
/// is in the way of the camera (PlayerRain says so) it fades to see-through,
/// wearing fadeMaterial in fadeColor, and back to its own look after.
public class RainCloud : MonoBehaviour
{
    public float popTime = 0.35f;
    public float bobAmount = 0.15f;
    public float bobSpeed = 1.5f;

    [Header("See-through (set by PlayerRain)")]
    public Material fadeMaterial;
    public Color fadeColor = new Color(0.45f, 0.5f, 0.56f);
    [Range(0f, 1f)] public float fadedAlpha = 0.25f;
    public float fadeSpeed = 4f;

    /// About how far the cloud reaches from its middle (at full size).
    public float Radius { get; private set; } = 1.5f;
    public float Alpha => alpha;

    private bool wantFaded;
    private float alpha = 1f;
    private Renderer[] renderers;
    private Material[][] ownMaterials;
    private bool wearingFade;
    private MaterialPropertyBlock block;

    private Transform model;
    private Vector3 fullScale;
    private float age;
    private float phase;
    private bool leaving;
    private float leaveTimer;
    private float linger;

    public bool Leaving => leaving;

    /// 'model' is the cloud's look; it starts at nothing and puffs up.
    public void Setup(Transform cloudModel, float radius = 1.5f)
    {
        model = cloudModel;
        Radius = radius;
        if (wantFaded && fadeMaterial != null) alpha = fadedAlpha; // see-through from the start
        fullScale = model.localScale;
        model.localScale = Vector3.zero;
        phase = Random.Range(0f, Mathf.PI * 2f);
    }

    /// In the camera's way (fade to see-through) or not (back to solid).
    public void SetFaded(bool faded)
    {
        wantFaded = faded;
    }

    /// The wave is over: stop raining (drops in the air still land) and
    /// shrink away; gone once the last drop has.
    public void Leave()
    {
        if (leaving) return;
        leaving = true;
        linger = popTime;
        foreach (var ps in GetComponentsInChildren<ParticleSystem>())
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            linger = Mathf.Max(linger, ps.main.startLifetime.constantMax);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;

        float size;
        if (leaving)
        {
            leaveTimer += dt;
            if (leaveTimer >= linger) { Destroy(gameObject); return; }
            float t = Mathf.Clamp01(leaveTimer / popTime);
            size = 1f - t * t; // shrinks slowly, then fast
        }
        else
        {
            size = PopIn(age / popTime);
        }

        if (model == null) return;
        model.localScale = fullScale * size;
        model.localPosition = Vector3.up * (Mathf.Sin(age * bobSpeed + phase) * bobAmount);

        float want = wantFaded && fadeMaterial != null ? fadedAlpha : 1f;
        alpha = Mathf.MoveTowards(alpha, want, fadeSpeed * dt);
        ShowFade();
    }

    /// Solid: its own materials. Fading: the see-through material at 'alpha'.
    private void ShowFade()
    {
        if (alpha >= 0.999f)
        {
            if (!wearingFade) return;
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].sharedMaterials = ownMaterials[i];
            wearingFade = false;
            return;
        }

        if (!wearingFade)
        {
            renderers = model.GetComponentsInChildren<Renderer>();
            ownMaterials = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++)
            {
                ownMaterials[i] = renderers[i].sharedMaterials;
                var fade = new Material[ownMaterials[i].Length];
                for (int k = 0; k < fade.Length; k++) fade[k] = fadeMaterial;
                renderers[i].sharedMaterials = fade;
            }
            wearingFade = true;
        }

        if (block == null) block = new MaterialPropertyBlock();
        var c = new Color(fadeColor.r, fadeColor.g, fadeColor.b, alpha);
        foreach (var r in renderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor", c);
            r.SetPropertyBlock(block);
        }
    }

    /// 0 -> 1 with a little overshoot at the end, like something inflating.
    private static float PopIn(float t)
    {
        t = Mathf.Clamp01(t) - 1f;
        const float s = 1.70158f;
        return 1f + (s + 1f) * t * t * t + s * t * t;
    }
}
