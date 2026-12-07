using UnityEngine;

/// What the Tainted Bulwark leaves on the ground as it circles: a band of energy burnt along its way
/// (Resources/EnergyTrail) that fades behind it, and six-sided flakes of light drifting up out of the band.
public class BulwarkTrack : MonoBehaviour
{
    public float seconds = 2.6f;
    [Tooltip("Flakes a second.")]
    public float flakes = 26f;

    private TrailRenderer trail;
    private Material look, flakeLook;
    private ParticleSystem flakeSystem;
    private float width, owed;
    private bool running;
    private Color colour = Color.white;

    private static Texture2D flake;

    public static BulwarkTrack Create(float width)
    {
        var go = new GameObject("BulwarkTrack");
        var track = go.AddComponent<BulwarkTrack>();
        track.width = width;
        track.Build();
        return track;
    }

    /// A six-sided flake: a bright rim, faintly filled in.
    private static Texture2D Flake()
    {
        if (flake != null) return flake;
        const int N = 64;
        flake = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "BulwarkFlake", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = Mathf.Abs((x + 0.5f) / N * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / N * 2f - 1f);
                float d = Mathf.Max(dx * 0.8660254f + dy * 0.5f, dy);     // 1 on the edge of a six-sided shape filling the square's height
                float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 0.8f) / 0.1f);
                float fill = d < 0.8f ? 0.22f : 0f;
                float a = Mathf.Max(rim, fill);
                px[y * N + x] = new Color(a, a, a, a);
            }
        flake.SetPixels32(px);
        flake.Apply();
        return flake;
    }

    private void Build()
    {
        // The band: a trail lying flat on the ground.
        transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        Material band = Resources.Load<Material>("EnergyTrail");
        if (band != null)
        {
            look = new Material(band);
            trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = seconds;
            trail.minVertexDistance = 0.4f;
            trail.alignment = LineAlignment.TransformZ;
            trail.textureMode = LineTextureMode.Tile;
            trail.widthMultiplier = width;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.55f));
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = fade;
            trail.sharedMaterial = look;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
        }

        // The flakes.
        Material star = Resources.Load<Material>("PurifySparkle");
        if (star != null)
        {
            flakeLook = new Material(star);
            flakeLook.SetTexture("_BaseMap", Flake());
            var go = new GameObject("Flakes");
            go.transform.SetParent(transform, false);
            flakeSystem = go.AddComponent<ParticleSystem>();
            flakeSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = flakeSystem.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startSpeed = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            var emission = flakeSystem.emission;
            emission.enabled = false;
            var shape = flakeSystem.shape;
            shape.enabled = false;
            var turn = flakeSystem.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            var fadeOut = flakeSystem.colorOverLifetime;
            fadeOut.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fadeOut.color = gradient;
            var size = flakeSystem.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.45f));
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = flakeLook;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flakeSystem.Play();
        }
    }

    /// The ball is at 'ground' (the point under its middle) in 'colour' this frame.
    public void Run(Vector3 ground, Color shieldColour)
    {
        colour = shieldColour;
        transform.position = ground;
        if (look != null) look.SetColor("_Color", colour);
        if (trail != null && !running) { trail.Clear(); trail.emitting = true; }   // (a new stretch: not joined to the last)
        running = true;

        owed += flakes * Time.deltaTime;
        while (owed >= 1f && flakeSystem != null)
        {
            owed -= 1f;
            Vector2 off = Random.insideUnitCircle * width * 0.45f;
            var p = new ParticleSystem.EmitParams();
            p.position = ground + new Vector3(off.x, Random.Range(0.1f, 0.5f), off.y);
            p.velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(1.4f, 3.6f), Random.Range(-0.3f, 0.3f));
            p.startLifetime = Random.Range(1f, 1.9f);
            p.startSize = Random.Range(0.45f, 1.1f);
            p.rotation = Random.Range(0f, 360f);
            p.startColor = Color.Lerp(colour, Color.white, Random.Range(0f, 0.4f));
            flakeSystem.Emit(p, 1);
        }
    }

    /// The ball is gone for now: the band already burnt fades by itself.
    public void Rest()
    {
        if (!running) return;
        running = false;
        if (trail != null) trail.emitting = false;
    }

    private void OnDestroy()
    {
        if (look != null) Destroy(look);
        if (flakeLook != null) Destroy(flakeLook);
    }
}
