using UnityEngine;

public class PlayerMelee : MonoBehaviour
{
    public int level;
    public float baseInterval = 1.2f;
    public float baseRadius = 4.5f;
    public float baseDamage = 12f;
    public Material shockwaveMaterial;
    public GameObject vfxPrefab;

    private float cooldown;

    private void Update()
    {
        if (level <= 0) return;

        cooldown -= Time.deltaTime;
        if (cooldown > 0f) return;

        cooldown = Mathf.Max(0.5f, baseInterval - (level - 1) * 0.1f);
        Swing();
    }

    private void Swing()
    {
        float radius = baseRadius + (level - 1) * 0.4f;
        float damage = baseDamage + (level - 1) * 4f;

        ShockwaveEffect.Spawn(transform.position, radius, 0.3f, shockwaveMaterial);
        VfxSpawner.Spawn(vfxPrefab, transform.position, Quaternion.identity);

        var enemies = GameObject.FindGameObjectsWithTag("Enemy");
        foreach (var e in enemies)
        {
            if (Vector3.Distance(e.transform.position, transform.position) > radius) continue;

            var chase = e.GetComponent<EnemyChase>();
            if (chase != null) chase.TakeDamage(damage);
        }
    }
}
