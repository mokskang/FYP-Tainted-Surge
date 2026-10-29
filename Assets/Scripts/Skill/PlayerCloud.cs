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
    public float Radius => (baseRadius + (level - 1) * radiusPerLevel) * radiusMultiplier;
    public float Damage => (baseDamage + (level - 1) * damagePerLevel) * damageMultiplier;

    private void Update()
    {
        if (level <= 0) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = dropInterval;

        clouds.RemoveAll(c => c == null);
        for (int i = 0; i < MaxClouds; i++) DropCloud();

        // Never more than MaxClouds at once: the oldest give way.
        while (clouds.Count > MaxClouds)
        {
            CorrosiveCloud oldest = clouds[0];
            clouds.RemoveAt(0);
            oldest.Dissipate();
        }
    }

    private void DropCloud()
    {
        float r = Radius;

        // Spread around the player so several clouds don't sit in one spot.
        Vector2 offset = merged ? Vector2.zero : Random.insideUnitCircle * r;
        Vector3 pos = transform.position + new Vector3(offset.x, 0f, offset.y);

        var go = new GameObject("CorrosiveCloud");
        go.transform.position = pos;

        // A flat disc showing the area, laid on the ground.
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Quad);
        disc.name = "Area";
        Destroy(disc.GetComponent<Collider>());
        disc.transform.SetParent(go.transform, false);
        disc.transform.localPosition = Vector3.up * 0.04f;
        disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        disc.transform.localScale = Vector3.one * (r * 2f);

        var rend = disc.GetComponent<Renderer>();
        if (zoneMaterial != null) rend.material = zoneMaterial;
        else if (rend != null) rend.material.color = new Color(0.6f, 0.2f, 0.7f);

        // The effect sits upright at its own scale beside the disc, and goes
        // with the cloud when it fades.
        if (vfxPrefab != null) Instantiate(vfxPrefab, pos, Quaternion.identity, go.transform);

        var cloud = go.AddComponent<CorrosiveCloud>();
        cloud.radius = r;
        cloud.damagePerTick = Damage;
        cloud.tickInterval = tickInterval;
        cloud.duration = cloudDuration;
        cloud.pullSpeed = pullSpeed;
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
