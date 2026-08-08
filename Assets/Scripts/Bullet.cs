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
        Destroy(gameObject);
    }

    private void HitEnemy(GameObject enemyObj)
    {
        hitSet.Add(enemyObj);

        var chase = enemyObj.GetComponent<EnemyChase>();
        if (chase != null) chase.TakeDamage(damage);

        if (chainsRemaining <= 0) return;

        GameObject next = FindNearestUnhitEnemy(enemyObj.transform.position);
        if (next == null) return;

        ZapEffect.Spawn(enemyObj.transform.position, next.transform.position, zapMaterial);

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
