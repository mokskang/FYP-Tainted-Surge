using System.Collections.Generic;
using UnityEngine;

public class PlayerShoot : MonoBehaviour
{
    public float fireRate = 2f; // shots per second
    public float bulletSpeed = 12f;
    public float bulletLife = 3f;
    public float bulletDamage = 10f;
    public int chainLevel;
    public Material zapMaterial;
    public GameObject chainVfxPrefab;
    public GameObject impactVfxPrefab;
    public GameObject muzzleVfxPrefab;
    public int pierceLevel;
    public int extraTargets; // fires at (1 + extraTargets) nearest enemies per shot

    // Skill bonuses on top of fireRate and bulletDamage. They add up rather
    // than multiply (two +30% cards make +60%), so each card is worth the
    // same however many have been picked.
    public float fireRateMultiplier = 1f;
    public float damageMultiplier = 1f;

    // Volleys per shot: 2 = every shot is a quick double (Rapid Fire Lv 5).
    // The extra volleys follow burstGap seconds apart.
    public int burstCount = 1;
    public float burstGap = 0.08f;

    // Extra fire rate while the player stands still (Efficient Loader Lv 5),
    // added to fireRateMultiplier.
    public float stillFireRateBonus;

    // Slower than this (metres a second) counts as standing still.
    private const float StillSpeed = 0.2f;

    private float cooldown;
    private int burstLeft;
    private float burstTimer;
    private Vector3 lastPosition;

    private void Update()
    {
        Vector3 step = transform.position - lastPosition;
        step.y = 0f;
        bool standingStill = step.magnitude <= StillSpeed * Time.deltaTime;
        lastPosition = transform.position;

        cooldown -= Time.deltaTime;

        if (burstLeft > 0)
        {
            burstTimer -= Time.deltaTime;
            if (burstTimer <= 0f)
            {
                FireVolley();
                burstLeft--;
                burstTimer = burstGap;
            }
        }

        if (cooldown > 0f) return;
        if (!FireVolley()) return;

        burstLeft = burstCount - 1;
        burstTimer = burstGap;
        float rateBonus = standingStill ? stillFireRateBonus : 0f;
        cooldown = 1f / (fireRate * (fireRateMultiplier + rateBonus));
    }

    /// One bullet at each of the nearest (1 + extraTargets) enemies, aimed
    /// where they are now. False when there is nothing to shoot at.
    private bool FireVolley()
    {
        var targets = FindNearestEnemies(1 + extraTargets);
        if (targets.Count == 0) return false;

        foreach (var t in targets)
            Shoot(EnemyChase.AimPoint(t.gameObject));
        return true;
    }

    private List<Transform> FindNearestEnemies(int count)
    {
        var enemies = new List<GameObject>(GameObject.FindGameObjectsWithTag("Enemy"));
        enemies.Sort((a, b) =>
            (a.transform.position - transform.position).sqrMagnitude
            .CompareTo((b.transform.position - transform.position).sqrMagnitude));

        var result = new List<Transform>();
        for (int i = 0; i < Mathf.Min(count, enemies.Count); i++)
            result.Add(enemies[i].transform);
        return result;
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
        b.damage = bulletDamage * damageMultiplier;
        b.chainsRemaining = chainLevel;
        b.zapMaterial = zapMaterial;
        b.chainVfxPrefab = chainVfxPrefab;
        b.impactVfxPrefab = impactVfxPrefab;
        b.pierceRemaining = pierceLevel;

        VfxSpawner.Spawn(muzzleVfxPrefab, bullet.transform.position, Quaternion.identity);
    }
}
