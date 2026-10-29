using UnityEngine;

/// One toxic cloud from the Corrosive Cloud skill. It hurts every enemy
/// inside its radius each tickInterval (the first tick lands at once),
/// optionally drags them toward its middle (Carbon Capture), and fades
/// after 'duration'. PlayerCloud builds it; Dissipate ends it early.
/// Its area disc fades in and out, and its effect stops puffing and is
/// left to drift away rather than vanishing at once.
public class CorrosiveCloud : MonoBehaviour
{
    public float radius = 4.5f;
    public float damagePerTick = 12f;
    public float tickInterval = 1.2f;
    public float duration = 4f;

    // Metres a second enemies inside are pulled toward the middle (0 = none).
    public float pullSpeed;

    public float fadeInTime = 0.4f;
    public float fadeOutTime = 1.5f;

    /// Called once when the cloud fades, whether it ran out or was replaced.
    public System.Action dissipated;

    private const string BaseColor = "_BaseColor"; // URP shaders' main colour

    private Material areaMaterial;
    private Color areaColor;
    private float age;
    private float fadeTimer;
    private float linger;
    private float tickTimer;
    private bool gone;

    /// True from the moment it starts fading: it no longer hurts anything.
    public bool IsGone => gone;

    /// A damage zone on the ground at 'position': an object holding the
    /// zone and a flat disc showing its area (in 'material', or a plain
    /// 'fallback' colour). Used for toxic clouds and for Land Mine's
    /// radiation.
    public static CorrosiveCloud Create(Vector3 position, float radius, float damagePerTick, float tickInterval,
                                        float duration, Material material, Color fallback, string name = "CorrosiveCloud")
    {
        var go = new GameObject(name);
        go.transform.position = position;

        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Quad);
        disc.name = "Area";
        Destroy(disc.GetComponent<Collider>());
        disc.transform.SetParent(go.transform, false);
        disc.transform.localPosition = Vector3.up * 0.04f;
        disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        disc.transform.localScale = Vector3.one * (radius * 2f);

        var rend = disc.GetComponent<Renderer>();
        if (material != null) rend.material = material;
        else if (rend != null) rend.material.color = fallback;

        var zone = go.AddComponent<CorrosiveCloud>();
        if (rend != null)
        {
            zone.areaMaterial = rend.material;
            zone.areaColor = zone.areaMaterial.HasProperty(BaseColor) ? zone.areaMaterial.GetColor(BaseColor) : zone.areaMaterial.color;
            zone.SetAreaAlpha(0f);
        }
        zone.radius = radius;
        zone.damagePerTick = damagePerTick;
        zone.tickInterval = tickInterval;
        zone.duration = duration;
        return zone;
    }

    /// Height of the ground for a zone of 'radius' at 'center': the highest
    /// surface under its middle and four points round it, within maxStep of
    /// referenceY (the player's feet), so a cloud reaching from the road onto
    /// a slightly raised pavement isn't buried under it. The player and
    /// enemies are not ground. Falls back to referenceY when nothing is hit.
    public static float GroundY(Vector3 center, float radius, float referenceY, float maxStep = 0.5f)
    {
        float best = float.NegativeInfinity;
        for (int i = 0; i < 5; i++)
        {
            Vector3 p = center;
            if (i > 0)
            {
                float a = i * Mathf.PI * 0.5f;
                p += new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius * 0.7f);
            }
            p.y = referenceY + maxStep;

            foreach (var hit in Physics.RaycastAll(p, Vector3.down, maxStep * 2f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<EnemyChase>() != null) continue;
                if (hit.collider.GetComponentInParent<PlayerMove>() != null) continue;
                best = Mathf.Max(best, hit.point.y);
            }
        }
        return best > float.NegativeInfinity ? best : referenceY;
    }

    /// Puts 'prefab' (e.g. the toxic fog) in the cloud, scaled by 'scale'.
    /// Every particle system in it is set to Hierarchy scaling, so the
    /// whole effect - puff sizes and spawn area - grows with that scale.
    public GameObject AttachVfx(GameObject prefab, float scale)
    {
        if (prefab == null) return null;

        GameObject vfx = Instantiate(prefab, transform.position, Quaternion.identity, transform);
        vfx.transform.localScale = Vector3.one * scale;
        foreach (var ps in vfx.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        }
        return vfx;
    }

    private void Update()
    {
        if (gone) { FadeOut(); return; }

        age += Time.deltaTime;
        if (fadeInTime > 0f && age <= fadeInTime + Time.deltaTime)
            SetAreaAlpha(Mathf.Clamp01(age / fadeInTime));

        duration -= Time.deltaTime;
        if (duration <= 0f) { Dissipate(); return; }

        if (pullSpeed > 0f) PullEnemies();

        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f) return;
        tickTimer = tickInterval;

        foreach (var e in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            if (GroundDistance(e.transform.position) > radius) continue;

            var chase = e.GetComponent<EnemyChase>();
            if (chase != null) chase.TakeDamage(damagePerTick, applyKnockback: false);
        }
    }

    public void Dissipate()
    {
        if (gone) return;
        gone = true;
        dissipated?.Invoke();

        // Stop making new puffs; the ones already out drift on and fade by
        // themselves, so the object stays until the last of them is gone.
        linger = fadeOutTime;
        foreach (var ps in GetComponentsInChildren<ParticleSystem>())
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            linger = Mathf.Max(linger, ps.main.startLifetime.constantMax);
        }
    }

    private void FadeOut()
    {
        fadeTimer += Time.deltaTime;
        SetAreaAlpha(fadeOutTime > 0f ? 1f - Mathf.Clamp01(fadeTimer / fadeOutTime) : 0f);
        if (fadeTimer >= linger) Destroy(gameObject);
    }

    /// 0 = invisible, 1 = the disc's own colour.
    private void SetAreaAlpha(float k)
    {
        if (areaMaterial == null) return;

        Color c = areaColor;
        c.a *= k;
        if (areaMaterial.HasProperty(BaseColor)) areaMaterial.SetColor(BaseColor, c);
        else areaMaterial.color = c;
    }

    private void PullEnemies()
    {
        float step = pullSpeed * Time.deltaTime;
        foreach (var e in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            Vector3 toMiddle = transform.position - e.transform.position;
            toMiddle.y = 0f;
            float distance = toMiddle.magnitude;
            if (distance > radius || distance < 0.01f) continue;

            e.transform.position += toMiddle / distance * Mathf.Min(step, distance);
        }
    }

    /// Measured along the ground, so flying enemies above the cloud count.
    private float GroundDistance(Vector3 p)
    {
        float dx = p.x - transform.position.x;
        float dz = p.z - transform.position.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
