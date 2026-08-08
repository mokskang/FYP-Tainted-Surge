using UnityEngine;

public class PlayerShoot : MonoBehaviour
{
    public float fireRate = 2f; // shots per second
    public float bulletSpeed = 12f;
    public float bulletLife = 3f;
    public float bulletDamage = 10f;
    public int chainLevel;
    public Material zapMaterial;

    private float cooldown;

    private void Update()
    {
        cooldown -= Time.deltaTime;
        if (cooldown > 0f) return;

        Transform nearest = FindNearestEnemy();
        if (nearest == null) return;

        Shoot(nearest.position);
        cooldown = 1f / fireRate;
    }

    private Transform FindNearestEnemy()
    {
        var enemies = GameObject.FindGameObjectsWithTag("Enemy");
        Transform nearest = null;
        float nearestDist = Mathf.Infinity;

        foreach (var e in enemies)
        {
            float d = (e.transform.position - transform.position).sqrMagnitude;
            if (d < nearestDist)
            {
                nearestDist = d;
                nearest = e.transform;
            }
        }
        return nearest;
    }

    private void Shoot(Vector3 targetPos)
    {
        GameObject bullet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bullet.name = "Bullet";
        // Match the target's height rather than a fixed offset from the
        // player, so bullets line up with enemies regardless of how high
        // off the ground they were spawned.
        bullet.transform.position = new Vector3(transform.position.x, targetPos.y, transform.position.z);
        bullet.transform.localScale = Vector3.one * 0.3f;

        bullet.GetComponent<Collider>().isTrigger = true;

        // Trigger callbacks need a Rigidbody on at least one side of the
        // collision; the bullet is moved by hand in Bullet.Update, not
        // physics, so gravity/forces stay off.
        var rb = bullet.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;

        Vector3 dir = targetPos - bullet.transform.position;
        dir.y = 0f;
        dir.Normalize();

        var b = bullet.AddComponent<Bullet>();
        b.velocity = dir * bulletSpeed;
        b.life = bulletLife;
        b.damage = bulletDamage;
        b.chainsRemaining = chainLevel;
        b.zapMaterial = zapMaterial;
    }
}
