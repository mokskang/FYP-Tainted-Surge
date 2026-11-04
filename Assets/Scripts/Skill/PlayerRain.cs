using System.Collections.Generic;
using UnityEngine;

/// Rainfall: a wave of rain clouds appears around the player all at once,
/// follows them, and rains for rainDuration; then every cloud goes at the
/// same time and the next wave comes 'cooldown' seconds later. Rain hurts
/// each enemy under a cloud (to the edge of its body, along the ground).
/// Each level adds a cloud and dpsPerLevel. The Lv 5 branches (set by
/// SkillUpgradeUI) add burning rain, more clouds, or a damage blessing.
public class PlayerRain : MonoBehaviour
{
    public int level;
    public float cooldown = 3f;
    public float rainDuration = 4f;
    public int baseClouds = 3;
    public float baseDps = 5f;
    public float dpsPerLevel = 3f;
    public float tickInterval = 0.5f;
    [Tooltip("Rain falls on a circle this wide under each cloud.")]
    public float rainRadius = 1.5f;
    [Tooltip("Clouds sit evenly round the player this far out.")]
    public float cloudDistance = 3.5f;
    [Tooltip("How high above the player's feet the clouds float. The rain effects reach down to the ground from any height.")]
    public float cloudHeight = 8f;
    [Tooltip("The cloud height the rain effects were made for: their splashes and ground haze sit this far below the cloud, and their drops fall this far.")]
    public float rainVfxDesignHeight = 5f;

    [Tooltip("Optional cloud model; a flat grey sphere is used when empty. It keeps its own prefab scale.")]
    public GameObject cloudModelPrefab;
    [Tooltip("Multiplies the cloud model's size (not the rain effect's).")]
    public float cloudScale = 1f;
    [Tooltip("Looping rain effect at each cloud (its origin is the cloud's middle; the ground is cloudHeight below). It stops when the wave ends and its last drops still land.")]
    public GameObject rainVfxPrefab;
    [Tooltip("Looping fire effect kept on a burning enemy (Sulfur Rain).")]
    public GameObject burnVfxPrefab;

    [Header("Lv 5 looks (optional)")]
    [Tooltip("Sulfur Rain's rain (e.g. yellow-green, with a grey haze on the ground). Empty: the usual rain.")]
    public GameObject sulfurRainVfxPrefab;
    [Tooltip("Blessed Rain's rain (e.g. green, with twinkles thrown off the cloud). Empty: the usual rain.")]
    public GameObject blessedRainVfxPrefab;
    [Tooltip("Cloud colours for each branch, set on the cloud model's shader (Tint and Shadow Color of the toon cloud).")]
    public Color sulfurCloudTint = new Color(0.42f, 0.46f, 0.24f);
    public Color sulfurCloudShadow = new Color(0.72f, 0.78f, 0.4f);
    public Color blessedCloudTint = new Color(0.3f, 0.55f, 0.38f);
    public Color blessedCloudShadow = new Color(0.6f, 0.86f, 0.62f);

    [Header("Lv 5 branch (set by the skill)")]
    // Sulfur Rain: stronger rain that sets enemies alight for burnSeconds,
    // burning burnFraction of the rain's damage a second (0 = off).
    public float damageMultiplier = 1f;
    public float burnFraction;
    public float burnSeconds = 3f;
    // Cloud Seeding: more clouds in every wave.
    public int extraClouds;
    // Blessed Rain: all of the player's damage +blessingBonus, and every
    // wavesPerRecovery waves that end lower Soil and Air pollution by 1.
    public float blessingBonus;
    public int wavesPerRecovery;

    private readonly List<GameObject> clouds = new List<GameObject>();
    private float waveTimer;
    private float tickTimer;
    private float waveAngle;
    private int wavesEnded;
    private float waveArea = 1f;

    public bool Raining => clouds.Count > 0;
    public int CloudCount => baseClouds + (level - 1) + extraClouds;
    public float Dps => (baseDps + (level - 1) * dpsPerLevel) * damageMultiplier;

    private void Update()
    {
        if (level <= 0)
        {
            if (Raining) EndWave(false);
            return;
        }

        waveTimer -= Time.deltaTime;
        if (!Raining)
        {
            if (waveTimer > 0f) return;
            StartWave();
        }

        if (waveTimer <= 0f) { EndWave(true); return; }

        PlaceClouds();

        tickTimer -= Time.deltaTime;
        if (tickTimer <= 0f)
        {
            tickTimer += tickInterval;
            Rain();
        }
    }

    /// Blessed Rain: from now on every skill hits 10% harder.
    public void Bless(float bonus)
    {
        blessingBonus = bonus;
        EnemyChase.playerDamageMultiplier = 1f + bonus;
    }

    private void StartWave()
    {
        waveTimer = rainDuration;
        waveArea = PlayerStats.AreaOf(this); // fixed for the wave, so the clouds don't resize mid-rain
        tickTimer = 0f; // the first drops hit straight away
        waveAngle = Random.Range(0f, Mathf.PI * 2f);

        for (int i = 0; i < CloudCount; i++)
        {
            // The root is placed and does the raining; inside it the model
            // (its prefab scale times cloudScale) and the rain effect (its
            // own size) sit side by side, so neither scales the other.
            var cloud = new GameObject("RainCloud");
            GameObject model;
            if (cloudModelPrefab != null)
            {
                model = Instantiate(cloudModelPrefab, cloud.transform);
                model.transform.localScale *= cloudScale * waveArea;
            }
            else
            {
                model = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(model.GetComponent<Collider>());
                var rend = model.GetComponent<Renderer>();
                if (rend != null) rend.material.color = new Color(0.35f, 0.37f, 0.42f);
                model.transform.SetParent(cloud.transform, false);
                model.transform.localScale = new Vector3(2.4f, 0.9f, 2.4f) * (cloudScale * waveArea);
            }
            model.transform.localPosition = Vector3.zero;

            if (burnFraction > 0f) TintCloud(model, sulfurCloudTint, sulfurCloudShadow);
            else if (blessingBonus > 0f) TintCloud(model, blessedCloudTint, blessedCloudShadow);

            GameObject rainPrefab = burnFraction > 0f && sulfurRainVfxPrefab != null ? sulfurRainVfxPrefab
                                  : blessingBonus > 0f && blessedRainVfxPrefab != null ? blessedRainVfxPrefab
                                  : rainVfxPrefab;
            if (rainPrefab != null)
            {
                GameObject rainFx = Instantiate(rainPrefab, cloud.transform);
                rainFx.transform.localPosition = Vector3.zero;
                rainFx.transform.localScale *= waveArea; // a wider rain for a bigger area
                FitRainToHeight(rainFx.transform);
            }

            cloud.AddComponent<RainCloud>().Setup(model.transform);
            clouds.Add(cloud);
        }
        PlaceClouds();
    }

    /// The rain effects are made for a cloud rainVfxDesignHeight above the
    /// ground. For another cloudHeight, the parts below the cloud (splashes,
    /// ground haze) are put back on the ground, and the falling drops
    /// (Stretched Billboard particles) live longer so they still reach it.
    private void FitRainToHeight(Transform rainFx)
    {
        if (rainVfxDesignHeight <= 0f) return;
        // Each part keeps its height above the ground (a splash 0, the haze
        // 0.7 m), whatever the cloud's height and the effect's scale.
        float scaleY = Mathf.Max(0.0001f, rainFx.localScale.y);
        foreach (Transform part in rainFx)
        {
            Vector3 p = part.localPosition;
            if (p.y >= 0f) continue;
            float aboveGround = rainVfxDesignHeight + p.y;
            p.y = (aboveGround - cloudHeight) / scaleY;
            part.localPosition = p;
        }

        float fall = cloudHeight / rainVfxDesignHeight;
        if (Mathf.Approximately(fall, 1f)) return;
        foreach (var ps in rainFx.GetComponentsInChildren<ParticleSystem>())
        {
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            if (pr == null || pr.renderMode != ParticleSystemRenderMode.Stretch) continue;
            var main = ps.main;
            main.startLifetimeMultiplier *= fall;
        }
    }

    /// Recolours the cloud for a branch through a property block, so the
    /// shared cloud material itself is left alone.
    private static void TintCloud(GameObject model, Color tint, Color shadow)
    {
        var block = new MaterialPropertyBlock();
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            r.GetPropertyBlock(block);
            block.SetColor("_Tint", tint);
            block.SetColor("_ShadowColor", shadow);
            r.SetPropertyBlock(block);
        }
    }

    /// Spread evenly round the player, floating above the ground.
    private void PlaceClouds()
    {
        float y = PlayerMove.FeetY(transform) + cloudHeight;
        for (int i = 0; i < clouds.Count; i++)
        {
            float a = waveAngle + i * (Mathf.PI * 2f / clouds.Count);
            Vector3 p = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (cloudDistance * waveArea);
            p.y = y;
            clouds[i].transform.position = p;
        }
    }

    /// One tick of rain: every enemy under any cloud is hit once.
    private void Rain()
    {
        float damage = Dps * tickInterval;
        foreach (var e in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null || chase.IsDead || !UnderACloud(e, chase.bodyRadius)) continue;

            chase.TakeDamage(damage, false);
            if (burnFraction > 0f && !chase.IsDead)
                Burning.Apply(e, Dps * burnFraction, burnSeconds, burnVfxPrefab);
        }
    }

    private bool UnderACloud(GameObject enemy, float bodyRadius)
    {
        foreach (var cloud in clouds)
        {
            Vector3 offset = enemy.transform.position - cloud.transform.position;
            offset.y = 0f;
            if (offset.magnitude - bodyRadius <= rainRadius * waveArea) return true;
        }
        return false;
    }

    /// All clouds go together. 'finished' is false when the wave is cut
    /// short (skill removed), which doesn't count toward Blessed Rain.
    private void EndWave(bool finished)
    {
        // All of them go together: each stops raining and shrinks away.
        foreach (var cloud in clouds)
        {
            if (cloud == null) continue;
            var look = cloud.GetComponent<RainCloud>();
            if (look != null) look.Leave();
            else Destroy(cloud);
        }
        clouds.Clear();
        waveTimer = cooldown * PlayerStats.CooldownOf(this);

        if (!finished) return;
        wavesEnded++;
        if (wavesPerRecovery > 0 && wavesEnded % wavesPerRecovery == 0 && PollutionManager.Instance != null)
        {
            PollutionManager.Instance.Add(PollutionType.Soil, -1f);
            PollutionManager.Instance.Add(PollutionType.Air, -1f);
        }
    }

    private void OnDestroy()
    {
        foreach (var cloud in clouds)
            if (cloud != null) Destroy(cloud);
        // The bonus is static, so it must not outlive this run's player.
        if (blessingBonus > 0f) EnemyChase.playerDamageMultiplier = 1f;
    }
}
