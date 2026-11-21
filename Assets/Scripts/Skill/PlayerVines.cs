using System.Collections.Generic;
using UnityEngine;

/// Symbiotic Vines: a vine pod spirit floats above the player's head and every so often
/// shoots a spike at the nearest enemy in range. Each level adds
/// damagePerLevel and cuts the time between shots by cooldownCutPerLevel.
/// The Lv 5 branches (set by SkillUpgradeUI) add a second pod, splash
/// damage, or flowers that heal.
public class PlayerVines : MonoBehaviour
{
    public int level;
    [Tooltip("How far above the top of the player's head the pod floats.")]
    public float hoverHeight = 0.8f;
    public float bobAmount = 0.15f;
    public float bobSpeed = 2f;
    [Tooltip("With more than one pod, they circle the spot above the head this far out.")]
    public float podSpacing = 0.7f;
    public float rotSpeed = 1.2f;
    public float fireInterval = 1.2f;
    [Tooltip("Time between shots is multiplied by (1 - this) every level after the first.")]
    public float cooldownCutPerLevel = 0.2f;
    public float baseDamage = 5f;
    public float damagePerLevel = 2f;
    public float range = 7f;
    public float spikeSpeed = 10f;
    public float spikeSize = 0.2f;

    [Tooltip("Optional pod model; a plain sphere is used when empty. The model keeps its own prefab scale.")]
    public GameObject podModelPrefab;
    [Tooltip("Multiplies the pod's size (on top of the model's own scale). Can be changed while playing.")]
    public float podScale = 0.3f;
    public Material podMaterial;
    public GameObject vfxPrefab;     // attached as a child of each pod, not a one-shot burst
    [Tooltip("Optional thorn model for the spikes; a small sphere is shown when empty. It keeps its own prefab scale.")]
    public GameObject spikeModelPrefab;
    [Tooltip("Multiplies the thorn model's size. The hit area stays spikeSize.")]
    public float spikeModelScale = 1f;
    [Tooltip("Turns the thorn model so its tip points the way it flies.")]
    public Vector3 spikeModelRotationOffset;
    public GameObject fireVfxPrefab; // one-shot burst where a spike launches from
    public GameObject hitVfxPrefab;  // one-shot burst where a spike hits
    [Tooltip("Optional flower model for Healing Bloom; a flat sphere is used when empty.")]
    public GameObject flowerPrefab;
    public float flowerScale = 0.5f;

    [Header("Lv 5 branch (set by the skill)")]
    // Rapid Growth: the pod splits, each one aims at a different enemy.
    public int extraPods;
    // Acid Spikes: more damage, and each hit splashes this share of it on
    // the enemies around (0 = off).
    public float damageMultiplier = 1f;
    public float splashFraction;
    public float splashRadius = 1.5f;
    // Healing Bloom: a spike kill leaves a flower that heals; every
    // bloomsPerSoil flowers picked lower Soil pollution by 1.
    public bool healingBloom;
    public float bloomHeal = 3f;
    public float bloomLifetime = 6f;
    public int bloomsPerSoil = 5;

    private readonly List<GameObject> pods = new List<GameObject>();
    private float angle;
    private float bobTime;
    private float fireTimer;
    private int bloomsPicked;

    public int PodCount => level > 0 ? 1 + extraPods : 0;
    public float Damage => (baseDamage + (level - 1) * damagePerLevel) * damageMultiplier;
    public float FireInterval => fireInterval * Mathf.Pow(1f - cooldownCutPerLevel, Mathf.Max(0, level - 1)) * PlayerStats.CooldownOf(this);
    public float Range => range * PlayerStats.AreaOf(this);

    private void Update()
    {
        while (pods.Count < PodCount)
            SpawnPod();

        // level can drop back down (e.g. codex demo forcing it up and then
        // restoring it) - despawn the excess instead of leaving orphaned
        // pods orbiting forever.
        while (pods.Count > PodCount)
        {
            int last = pods.Count - 1;
            if (pods[last] != null) Destroy(pods[last]);
            pods.RemoveAt(last);
        }

        if (pods.Count == 0) return;

        angle += rotSpeed * Time.deltaTime;
        bobTime += Time.deltaTime;
        Vector3 above = transform.position;
        above.y = HeadY() + hoverHeight + Mathf.Sin(bobTime * bobSpeed) * bobAmount;
        float spread = pods.Count > 1 ? podSpacing : 0f;
        for (int i = 0; i < pods.Count; i++)
        {
            float a = angle + i * (Mathf.PI * 2f / pods.Count);
            pods[i].transform.position = above + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * spread;
            pods[i].transform.localScale = Vector3.one * podScale;
        }

        fireTimer -= Time.deltaTime;
        if (fireTimer > 0f) return;

        // Wait (ready to fire) until something comes into range.
        List<GameObject> targets = EnemiesInRange();
        if (targets.Count == 0) return;
        fireTimer = PlayerStats.NextCooldown(this, FireInterval);

        // Pod i aims at the i-th nearest enemy, so two pods spread their
        // shots; with fewer enemies than pods they share the nearest.
        for (int i = 0; i < pods.Count; i++)
            Fire(pods[i], targets[i < targets.Count ? i : 0]);
    }

    /// A flower was picked up (HealingBloom calls this).
    public void OnBloomPicked()
    {
        bloomsPicked++;
        if (bloomsPerSoil > 0 && bloomsPicked % bloomsPerSoil == 0 && PollutionManager.Instance != null)
            PollutionManager.Instance.Add(PollutionType.Soil, -1f);
    }

    private void SpawnPod()
    {
        // The root moves, turns and is sized by podScale; the model inside
        // keeps the scale and rotation set on its prefab.
        var pod = new GameObject("VinePod");
        pod.transform.position = transform.position;
        pod.transform.localScale = Vector3.one * podScale;

        GameObject model;
        if (podModelPrefab != null)
        {
            model = Instantiate(podModelPrefab, pod.transform);
        }
        else
        {
            model = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(model.GetComponent<Collider>());
            var rend = model.GetComponent<Renderer>();
            if (podMaterial != null) rend.material = podMaterial;
            else if (rend != null) rend.material.color = new Color(0.3f, 0.8f, 0.4f);
            model.transform.SetParent(pod.transform, false);
        }
        model.transform.localPosition = Vector3.zero;

        if (vfxPrefab != null)
            Instantiate(vfxPrefab, pod.transform.position, Quaternion.identity, pod.transform);

        pods.Add(pod);
    }

    private void Fire(GameObject pod, GameObject target)
    {
        AudioManager.Play("VineShot", 0.5f, 0.1f);
        // From above the head, down at the target's middle, so the spike
        // meets its body whatever its size.
        Vector3 from = pod.transform.position;
        Vector3 dir = EnemyChase.AimPoint(target) - from;
        if (dir.sqrMagnitude < 0.0001f) return;
        dir.Normalize();

        Vector3 flat = new Vector3(dir.x, 0f, dir.z);
        if (flat.sqrMagnitude > 0.0001f) pod.transform.rotation = Quaternion.LookRotation(flat, Vector3.up);
        VfxSpawner.Spawn(fireVfxPrefab, from, Quaternion.LookRotation(dir, Vector3.up));

        Bullet spike = Bullet.Spawn(from, dir * spikeSpeed, Damage, Range * 1.5f / spikeSpeed, spikeSize);
        spike.gameObject.name = "VineSpike";
        spike.impactVfxPrefab = hitVfxPrefab;
        if (spikeModelPrefab != null) DressSpike(spike, dir);
        if (splashFraction > 0f)
        {
            spike.explosionFraction = splashFraction;
            spike.explosionRadius = splashRadius * PlayerStats.AreaOf(this);
        }
        if (healingBloom) spike.killed = DropBloom;
    }

    /// The sphere stays as the spike's (now invisible) hit area; the thorn
    /// model rides inside it, tip along the flight, at its prefab size and
    /// rotation (turned further by spikeModelRotationOffset) times
    /// spikeModelScale whatever spikeSize is.
    private void DressSpike(Bullet spike, Vector3 dir)
    {
        var sphere = spike.GetComponent<Renderer>();
        if (sphere != null) sphere.enabled = false;
        spike.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

        GameObject model = Instantiate(spikeModelPrefab, spike.transform);
        model.transform.localPosition = Vector3.zero;
        // The prefab's own rotation is kept; the offset turns it on top.
        model.transform.localRotation = Quaternion.Euler(spikeModelRotationOffset) * model.transform.localRotation;
        model.transform.localScale *= spikeModelScale / Mathf.Max(0.0001f, spikeSize);
        // Only the sphere may hit things.
        foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
    }

    private void DropBloom(Vector3 at)
    {
        at.y = PlayerMove.FeetY(transform);

        GameObject go;
        if (flowerPrefab != null)
        {
            go = Instantiate(flowerPrefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.transform.localScale = Vector3.one * flowerScale;
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(1f, 0.55f, 0.75f);
            go.transform.localScale = new Vector3(flowerScale, flowerScale * 0.3f, flowerScale);
        }
        go.name = "HealingBloom";
        go.transform.position = at;

        var bloom = go.AddComponent<HealingBloom>();
        bloom.owner = this;
        bloom.heal = bloomHeal;
        bloom.lifetime = bloomLifetime;
    }

    /// Top of the player's collider (about 1 m above its middle without one).
    private float HeadY()
    {
        var col = GetComponent<Collider>();
        return col != null && col.enabled ? col.bounds.max.y : transform.position.y + 1f;
    }

    /// Enemies within range (to the edge of their body, along the ground),
    /// nearest first.
    private List<GameObject> EnemiesInRange()
    {
        var found = new List<GameObject>();
        var distances = new List<float>();
        foreach (var e in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            Vector3 offset = e.transform.position - transform.position;
            offset.y = 0f;
            var chase = e.GetComponent<EnemyChase>();
            float d = Mathf.Max(0f, offset.magnitude - (chase != null ? chase.bodyRadius : 0f));
            if (d > Range) continue;

            int at = 0;
            while (at < distances.Count && distances[at] <= d) at++;
            found.Insert(at, e);
            distances.Insert(at, d);
        }
        return found;
    }
}
