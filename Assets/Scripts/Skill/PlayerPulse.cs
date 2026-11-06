using UnityEngine;

/// A slow, wide, knockback-heavy AOE around the player.
public class PlayerPulse : MonoBehaviour
{
    public int level;
    public float baseInterval = 8f;
    public float baseRadius = 6f;
    public float baseDamage = 10f;
    public Material pulseMaterial;
    public GameObject vfxPrefab;

    private float cooldown;

    private void Update()
    {
        if (level <= 0) return;

        cooldown -= Time.deltaTime;
        if (cooldown > 0f) return;

        cooldown = PlayerStats.NextCooldown(this, Mathf.Max(4f, baseInterval - (level - 1) * 0.5f) * PlayerStats.CooldownOf(this));
        Emit();
    }

    private void Emit()
    {
        float radius = (baseRadius + (level - 1) * 1f) * PlayerStats.AreaOf(this);
        float damage = baseDamage + (level - 1) * 5f;

        ShockwaveEffect.Spawn(transform.position, radius, 0.4f, pulseMaterial);
        VfxSpawner.Spawn(vfxPrefab, transform.position, Quaternion.identity);

        var enemies = GameObject.FindGameObjectsWithTag("Enemy");
        foreach (var e in enemies)
        {
            if (Vector3.Distance(e.transform.position, transform.position) > radius) continue;

            var chase = e.GetComponent<EnemyChase>();
            if (chase != null) chase.TakeDamage(damage); // knockback stays on - that's the point
        }
    }
}
