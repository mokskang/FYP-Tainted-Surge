using UnityEngine;

public class MyceliumZone : MonoBehaviour
{
    public float radius = 2.6f;
    public float damagePerTick = 4f;
    public float tickInterval = 0.4f;
    public float duration = 3f;
    public float slowMultiplier = 0.55f;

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
            if (chase == null) continue;

            chase.TakeDamage(damagePerTick, applyKnockback: false);
            // Slightly longer than the tick interval so the slow doesn't
            // lapse for a frame between ticks while still standing in it.
            chase.ApplySlow(slowMultiplier, tickInterval + 0.1f);
        }
    }
}
