using System.Collections.Generic;
using UnityEngine;

/// Corrosive Cloud: every dropInterval, toxic clouds settle near the player
/// and hurt enemies inside them for cloudDuration. Each level adds a cloud
/// (Lv 3 = 3 clouds each drop) and there are never more than that many at
/// once: a new drop fades out the oldest. Lv 5 branches (set by
/// SkillUpgradeUI) change how the clouds work.
public class PlayerCloud : MonoBehaviour
{
    public int level;
    public float dropInterval = 3f;
    public float cloudDuration = 4f;
    public float tickInterval = 1.2f;

    public float baseDamage = 12f;
    public float damagePerLevel = 4f;
    public float baseRadius = 4.5f;
    public float radiusPerLevel = 0.4f;

    public Material zoneMaterial;
    public GameObject vfxPrefab;
    [Tooltip("Cloud radius the effect prefab was built for (its Shape radius); it is scaled to fit every other size.")]
    public float vfxRadius = 4.5f;
    [Tooltip("Clouds settle anywhere around the player from Min Spawn Distance out to this far (metres), not on the player. The merged Corrosion Fog stays on the player.")]
    public float spawnRange = 12f;
    public float minSpawnDistance = 2f;
    [Tooltip("Raises the effect a little above the ground, so low bubbles aren't hidden by uneven tiles.")]
    public float vfxLift = 0.1f;
    [Tooltip("Corrosion Fog (Lv 5): the one big merged cloud uses this effect instead. Empty: the usual effect, scaled up.")]
    public GameObject fogVfxPrefab;
    [Tooltip("Cloud radius the fog effect was built for; it is scaled to fit the real one.")]
    public float fogVfxRadius = 17f;
    [Tooltip("Carbon Capture (Lv 5): effect for its clouds (built for the same radius as the usual one). Empty: the usual effect.")]
    public GameObject captureVfxPrefab;
    [Tooltip("Carbon Capture clouds' area fades in and out this many times more slowly.")]
    public float captureFadeSlowdown = 2.5f;

    [Header("Lv 5 branch (set by the skill)")]
    // Corrosion Fog: one single cloud, bigger and stronger.
    public bool merged;
    // Miasma Zone: more clouds.
    public int extraClouds;
    public float damageMultiplier = 1f;
    public float radiusMultiplier = 1f;
    // Carbon Capture: clouds pull enemies in, and every this many clouds
    // that fade lower Air pollution by 1 (0 = off).
    public float pullSpeed;
    public int cloudsPerAirRecovery;

    private float timer;
    private int cloudsFaded;
    private readonly List<CorrosiveCloud> clouds = new List<CorrosiveCloud>();

    public int MaxClouds => merged ? 1 : level + extraClouds;
    public float Radius => (baseRadius + (level - 1) * radiusPerLevel) * radiusMultiplier * PlayerStats.AreaOf(this);
    public float Damage => (baseDamage + (level - 1) * damagePerLevel) * damageMultiplier;

    private void Update()
    {
        if (level <= 0) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = PlayerStats.NextCooldown(this, dropInterval * PlayerStats.CooldownOf(this));

        // Clouds already fading out no longer count.
        clouds.RemoveAll(c => c == null || c.IsGone);
        for (int i = 0; i < MaxClouds; i++) DropCloud();

        // Never more than MaxClouds at once: the oldest give way.
        while (clouds.Count > MaxClouds)
        {
            CorrosiveCloud oldest = clouds[0];
            clouds.RemoveAt(0);
            oldest.Dissipate();
        }
    }

    /// A random point evenly spread over the ring between 'inner' and 'outer'.
    private static Vector2 RandomInRing(float inner, float outer)
    {
        float angle = Random.Range(0f, Mathf.PI * 2f);
        float d = Mathf.Sqrt(Random.Range(inner * inner, outer * outer));
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * d;
    }

    private void DropCloud()
    {
        float r = Radius;

        // Anywhere around the player (evenly over the ring between
        // minSpawnDistance and spawnRange), not on top of them.
        Vector2 offset = merged ? Vector2.zero : RandomInRing(minSpawnDistance, Mathf.Max(minSpawnDistance, spawnRange) * PlayerStats.AreaOf(this));
        Vector3 pos = new Vector3(transform.position.x + offset.x, 0f, transform.position.z + offset.y);
        pos.y = CorrosiveCloud.GroundY(pos, r, PlayerMove.FeetY(transform));

        var cloud = CorrosiveCloud.Create(pos, r, Damage, tickInterval, cloudDuration, zoneMaterial, new Color(0.6f, 0.2f, 0.7f));
        AudioManager.Play("CloudCast", 0.7f);
        cloud.pullSpeed = pullSpeed;

        // The effect sits upright beside the area disc, sized to this
        // cloud, and fades away with it.
        bool fog = merged && fogVfxPrefab != null && fogVfxRadius > 0f;
        bool capture = !fog && pullSpeed > 0f && captureVfxPrefab != null;
        if (capture)
        {
            cloud.fadeInTime *= captureFadeSlowdown;
            cloud.fadeOutTime *= captureFadeSlowdown;
        }
        GameObject fx = fog ? cloud.AttachVfx(fogVfxPrefab, r / fogVfxRadius)
                      : vfxRadius <= 0f ? null
                      : cloud.AttachVfx(capture ? captureVfxPrefab : vfxPrefab, r / vfxRadius);
        if (fx != null) fx.transform.localPosition = Vector3.up * vfxLift;

        cloud.dissipated = OnCloudFaded;
        clouds.Add(cloud);
    }

    private void OnCloudFaded()
    {
        if (cloudsPerAirRecovery <= 0) return;

        cloudsFaded++;
        if (cloudsFaded % cloudsPerAirRecovery == 0 && PollutionManager.Instance != null)
            PollutionManager.Instance.Add(PollutionType.Air, -1f);
    }
}
