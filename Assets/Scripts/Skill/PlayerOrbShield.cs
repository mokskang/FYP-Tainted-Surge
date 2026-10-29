using System.Collections.Generic;
using UnityEngine;

/// Floating Shards: shards circle the player and hurt the enemies they
/// touch (each enemy at most once every hitCooldown). One shard per level.
/// The Lv 5 branches (set by SkillUpgradeUI) merge them into one big shard,
/// add more and spin them faster, or split them into two rings turning
/// opposite ways.
public class PlayerOrbShield : MonoBehaviour
{
    public int level;
    [Tooltip("Distance from the player to the shards' circle, in metres.")]
    public float orbitDistance = 3.5f;
    [Tooltip("How fast the shards circle, in radians a second.")]
    public float rotSpeed = 2f;
    public float damage = 6f;
    public float hitCooldown = 0.3f;
    [Tooltip("How close a shard has to get to an enemy's body to hit it, in metres.")]
    public float hitRadius = 0.5f;
    public float shardSize = 0.35f;
    public Material orbMaterial;
    public GameObject vfxPrefab; // attached as a child of each orb, not a one-shot burst

    [Header("Lv 5 branch (set by the skill)")]
    // Tainted Core: one big shard (MergedSize times the size and reach).
    public bool merged;
    public float damageMultiplier = 1f;
    // Shard Collector: +2. Pure Shards: -1.
    public int extraShards;
    public float speedMultiplier = 1f;
    // Pure Shards: half the shards on an inner circle turning one way, half
    // on an outer circle (OuterRing times further) turning the other.
    public bool twoRings;

    private const float MergedSize = 2.5f;
    private const float OuterRing = 1.6f;

    private readonly List<GameObject> orbs = new List<GameObject>();
    private readonly Dictionary<GameObject, float> lastHitAt = new Dictionary<GameObject, float>();
    private float angle;
    private bool builtMerged;

    public int ShardCount
    {
        get
        {
            if (level <= 0) return 0;
            return merged ? 1 : Mathf.Max(1, level + extraShards);
        }
    }

    private float SizeFactor => merged ? MergedSize : 1f;

    private void Update()
    {
        // A merge changes every shard's size: build them again.
        if (builtMerged != merged)
        {
            foreach (var orb in orbs) if (orb != null) Destroy(orb);
            orbs.Clear();
            builtMerged = merged;
        }

        while (orbs.Count < ShardCount)
            SpawnOrb();

        // level can drop back down (e.g. codex demo forcing it up and then
        // restoring it) - despawn the excess instead of leaving orphaned
        // orbs orbiting forever.
        while (orbs.Count > ShardCount)
        {
            int last = orbs.Count - 1;
            if (orbs[last] != null) Destroy(orbs[last]);
            orbs.RemoveAt(last);
        }

        if (orbs.Count == 0) return;

        angle += rotSpeed * speedMultiplier * Time.deltaTime;
        PlaceOrbs();
        CheckHits();
    }

    private void PlaceOrbs()
    {
        int inner = twoRings ? (orbs.Count + 1) / 2 : orbs.Count;
        int outer = orbs.Count - inner;

        for (int i = 0; i < orbs.Count; i++)
        {
            bool onOuter = i >= inner;
            int slot = onOuter ? i - inner : i;
            int count = onOuter ? outer : inner;

            float a = (onOuter ? -angle : angle) + slot * (Mathf.PI * 2f / count);
            float distance = orbitDistance * (onOuter ? OuterRing : 1f);
            orbs[i].transform.position = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * distance;
        }
    }

    private void SpawnOrb()
    {
        GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orb.name = "OrbShard";
        orb.transform.localScale = Vector3.one * (shardSize * SizeFactor);
        orb.GetComponent<Collider>().isTrigger = true;

        var rend = orb.GetComponent<Renderer>();
        if (orbMaterial != null) rend.material = orbMaterial;
        else if (rend != null) rend.material.color = new Color(0.6f, 0.85f, 1f);

        // Parented, not spawned via VfxSpawner - it should live and die
        // with the orb rather than being a timed one-shot burst.
        if (vfxPrefab != null)
            Object.Instantiate(vfxPrefab, orb.transform.position, Quaternion.identity, orb.transform);

        orbs.Add(orb);
    }

    /// Distances are along the ground, to the edge of each enemy's body,
    /// so big and flying enemies are hit too.
    private void CheckHits()
    {
        float reach = hitRadius * SizeFactor;
        var enemies = GameObject.FindGameObjectsWithTag("Enemy");
        foreach (var orb in orbs)
        {
            foreach (var e in enemies)
            {
                var chase = e.GetComponent<EnemyChase>();
                if (chase == null) continue;

                Vector3 offset = e.transform.position - orb.transform.position;
                offset.y = 0f;
                if (offset.magnitude - chase.bodyRadius > reach) continue;

                float last = lastHitAt.TryGetValue(e, out float t) ? t : -999f;
                if (Time.time - last < hitCooldown) continue;

                chase.TakeDamage(damage * damageMultiplier);
                lastHitAt[e] = Time.time;
            }
        }
    }
}
