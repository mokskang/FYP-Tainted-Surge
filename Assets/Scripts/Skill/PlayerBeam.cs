using UnityEngine;

public class PlayerBeam : MonoBehaviour
{
    public int level;
    public float range = 8f;
    public float tickInterval = 0.15f;
    public float damagePerTick = 4f;
    public GameObject impactVfxPrefab;

    private float tickTimer;
    private LineRenderer line;

    private void Awake()
    {
        line = gameObject.AddComponent<LineRenderer>();
        line.positionCount = 2;
        line.startWidth = line.endWidth = 0.05f;
        line.material = new Material(Shader.Find("Sprites/Default"));
        line.startColor = line.endColor = new Color(0.6f, 0.9f, 1f);
        line.enabled = false;
    }

    private void Update()
    {
        if (level <= 0) { line.enabled = false; return; }

        Transform target = FindNearestEnemy();
        if (target == null) { line.enabled = false; return; }

        line.enabled = true;
        line.SetPosition(0, transform.position);
        line.SetPosition(1, target.position);

        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f) return;
        tickTimer = tickInterval;

        float damage = damagePerTick + (level - 1) * 2f;
        var chase = target.GetComponent<EnemyChase>();
        if (chase != null) chase.TakeDamage(damage, applyKnockback: false);

        VfxSpawner.Spawn(impactVfxPrefab, target.position, Quaternion.identity);
    }

    private Transform FindNearestEnemy()
    {
        var enemies = GameObject.FindGameObjectsWithTag("Enemy");
        Transform nearest = null;
        float nearestDist = range;

        foreach (var e in enemies)
        {
            float d = Vector3.Distance(e.transform.position, transform.position);
            if (d < nearestDist)
            {
                nearestDist = d;
                nearest = e.transform;
            }
        }
        return nearest;
    }
}
