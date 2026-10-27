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

    // Heavy Rounds Lv 5: hits explode, dealing this share of the bullet's
    // damage to enemies around (0 = off). The effect is optional, e.g. an
    // explosion from the effects pack.
    public float explosionFraction;
    public GameObject explosionVfxPrefab;

    // Piercing Rounds Lv 5: bullets pierce every enemy in their path, each
    // one pierced adding 10% damage to the next hit (up to +50%).
    public bool pierceAll;

    // Scrap Scatter Lv 5: bullets burst into this many fragments on their
    // first hit (0 = off).
    public int fragmentCount;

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
        // Match the target's height rather than a fixed offset from the
        // player, so bullets line up with enemies regardless of how high
        // off the ground they were spawned.
        Vector3 from = new Vector3(transform.position.x, targetPos.y, transform.position.z);

        Vector3 dir = targetPos - from;
        dir.y = 0f;
        dir.Normalize();

        Bullet b = Bullet.Spawn(from, dir * bulletSpeed, bulletDamage * damageMultiplier, bulletLife, 0.3f);
        b.chainsRemaining = chainLevel;
        b.zapMaterial = zapMaterial;
        b.chainVfxPrefab = chainVfxPrefab;
        b.impactVfxPrefab = impactVfxPrefab;
        b.pierceRemaining = pierceAll ? int.MaxValue : pierceLevel;
        b.damagePerPierce = pierceAll ? 0.1f : 0f;
        b.splitInto = fragmentCount;
        b.explosionFraction = explosionFraction;
        b.explosionVfxPrefab = explosionVfxPrefab;

        VfxSpawner.Spawn(muzzleVfxPrefab, from, Quaternion.identity);
    }
}
