using System.Collections.Generic;
using UnityEngine;

/// Mycelium Network: a web of fungus spreads on the ground around the
/// player and moves with them. Every tickInterval it hurts and slows every
/// enemy on it. Each level adds damagePerLevel and radiusPerLevel. The Lv 5
/// branches (set by SkillUpgradeUI) make it bigger, root enemies, or heal.
public class PlayerMycelium : MonoBehaviour
{
    public int level;
    public float baseRadius = 2.6f;
    public float radiusPerLevel = 0.3f;
    public float baseDamage = 1f;
    public float damagePerLevel = 1f;
    public float tickInterval = 0.25f;
    [Tooltip("Enemies on the web move at this share of their speed.")]
    public float slowMultiplier = 0.55f;

    [Tooltip("Ground quad of the web; plain brown when empty.")]
    public Material zoneMaterial;
    [Tooltip("Looping effect kept on the web (e.g. spores), scaled with its radius.")]
    public GameObject vfxPrefab;

    [Header("Lv 5 branch (set by the skill)")]
    // Spore Empire: a bigger, stronger web.
    public float radiusMultiplier = 1f;
    public float damageMultiplier = 1f;
    // Dense Mycelium: an enemy hit this many times by the web is rooted
    // for rootSeconds (0 = off).
    public int hitsPerRoot;
    public float rootSeconds = 1f;
    // Decomposition: each enemy the web kills heals the player this much.
    public float healPerKill;

    private readonly Dictionary<EnemyChase, int> hitCounts = new Dictionary<EnemyChase, int>();
    private GameObject web;
    private Transform ground;
    private Transform vfx;
    private PlayerHealth health;
    private float tickTimer;

    public float Radius => (baseRadius + (level - 1) * radiusPerLevel) * radiusMultiplier;
    public float Damage => (baseDamage + (level - 1) * damagePerLevel) * damageMultiplier;

    private void Update()
    {
        if (level <= 0)
        {
            if (web != null) web.SetActive(false);
            return;
        }

        if (web == null) BuildWeb();
        web.SetActive(true);

        // Lie on the ground under the player, sized to the current radius.
        Vector3 feet = transform.position;
        feet.y = PlayerMove.FeetY(transform) + 0.02f;
        web.transform.position = feet;
        float r = Radius;
        ground.localScale = Vector3.one * (r * 2f);
        if (vfx != null) vfx.localScale = Vector3.one * (r / baseRadius);

        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f) return;
        tickTimer = tickInterval;

        Tick(r);
    }

    private void Tick(float r)
    {
        foreach (var e in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null || chase.IsDead) continue;

            Vector3 offset = e.transform.position - transform.position;
            offset.y = 0f;
            if (offset.magnitude - chase.bodyRadius > r) continue;

            chase.TakeDamage(Damage, false);
            if (chase.IsDead)
            {
                hitCounts.Remove(chase);
                if (healPerKill > 0f)
                {
                    if (health == null) health = GetComponent<PlayerHealth>();
                    if (health != null) health.Heal(healPerKill);
                }
                continue;
            }

            // Slightly longer than the tick so the slow doesn't lapse for a
            // frame between ticks while it stays on the web.
            chase.ApplySlow(slowMultiplier, tickInterval + 0.1f);

            if (hitsPerRoot > 0)
            {
                hitCounts.TryGetValue(chase, out int hits);
                hits++;
                if (hits >= hitsPerRoot) { chase.Stun(rootSeconds); hits = 0; }
                hitCounts[chase] = hits;
            }
        }
    }

    private void BuildWeb()
    {
        web = new GameObject("MyceliumWeb");

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Ground";
        Destroy(quad.GetComponent<Collider>());
        quad.transform.SetParent(web.transform, false);
        quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var rend = quad.GetComponent<Renderer>();
        if (zoneMaterial != null) rend.material = zoneMaterial;
        else if (rend != null) rend.material.color = new Color(0.5f, 0.35f, 0.2f);
        ground = quad.transform;

        if (vfxPrefab != null)
            vfx = Instantiate(vfxPrefab, web.transform.position, Quaternion.identity, web.transform).transform;
    }

    private void OnDisable()
    {
        if (web != null) web.SetActive(false);
    }

    private void OnDestroy()
    {
        if (web != null) Destroy(web);
    }
}
