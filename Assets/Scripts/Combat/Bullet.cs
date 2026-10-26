using System.Collections.Generic;
using UnityEngine;

public class Bullet : MonoBehaviour
{
    public Vector3 velocity;
    public float life = 3f;
    public float damage = 10f;
    public int chainsRemaining;
    public float chainRadius = 6f;
    public Material zapMaterial;
    public GameObject chainVfxPrefab;
    public GameObject impactVfxPrefab;
    public int pierceRemaining;

    private readonly HashSet<GameObject> hitSet = new HashSet<GameObject>();

    private void Update()
    {
        transform.position += velocity * Time.deltaTime;

        life -= Time.deltaTime;
        if (life <= 0f) Destroy(gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Enemy") || hitSet.Contains(other.gameObject)) return;

        HitEnemy(other.gameObject);

        // Pierce lets the bullet keep flying and hit something further
        // along its path, distinct from chaining (an instant jump to a
        // nearby target regardless of travel direction).
        if (pierceRemaining > 0) { pierceRemaining--; return; }
        Destroy(gameObject);
    }

    private void HitEnemy(GameObject enemyObj)
    {
        hitSet.Add(enemyObj);

        var chase = enemyObj.GetComponent<EnemyChase>();
        if (chase != null) chase.TakeDamage(damage);

        VfxSpawner.Spawn(impactVfxPrefab, EnemyChase.AimPoint(enemyObj), Quaternion.identity);

        if (chainsRemaining <= 0) return;

        GameObject next = FindNearestUnhitEnemy(enemyObj.transform.position);
        if (next == null) return;

        ZapEffect.Spawn(EnemyChase.AimPoint(enemyObj), EnemyChase.AimPoint(next), zapMaterial);
        VfxSpawner.Spawn(chainVfxPrefab, EnemyChase.AimPoint(next), Quaternion.identity);

        chainsRemaining--;
        HitEnemy(next);
    }

    private GameObject FindNearestUnhitEnemy(Vector3 from)
    {
        var enemies = GameObject.FindGameObjectsWithTag("Enemy");
        GameObject nearest = null;
        float nearestDist = chainRadius;

        foreach (var e in enemies)
        {
            if (hitSet.Contains(e)) continue;

            float d = Vector3.Distance(from, e.transform.position);
            if (d < nearestDist)
            {
                nearestDist = d;
                nearest = e;
            }
        }
        return nearest;
    }
}
