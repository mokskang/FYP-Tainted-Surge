using UnityEngine;

public class CorrosiveCloud : MonoBehaviour
{
    public float radius = 2.5f;
    public float damagePerTick = 4f;
    public float tickInterval = 0.5f;
    public float duration = 3f;

    private float tickTimer;

    private void Update()
    {
        duration -= Time.deltaTime;
        if (duration <= 0f) { Destroy(gameObject); return; }

        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f) return;
        tickTimer = tickInterval;

        var enemies = GameObject.FindGameObjectsWithTag("Enemy");
        foreach (var e in enemies)
        {
            if (Vector3.Distance(e.transform.position, transform.position) > radius) continue;

            var chase = e.GetComponent<EnemyChase>();
            if (chase != null) chase.TakeDamage(damagePerTick, applyKnockback: false);
        }
    }
}
