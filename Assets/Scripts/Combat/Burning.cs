using UnityEngine;

/// Fire on an enemy (Sulfur Rain): 'damagePerSecond' every second, dealt in
/// small ticks, until 'timeLeft' runs out. Burning again just refreshes it.
public class Burning : MonoBehaviour
{
    public float damagePerSecond;
    public float timeLeft;

    private const float TickInterval = 0.5f;

    private EnemyChase chase;
    private GameObject vfx;
    private float tickTimer = TickInterval;

    /// Sets the enemy alight, or keeps it burning: the stronger burn and the
    /// longer time win.
    public static void Apply(GameObject enemy, float damagePerSecond, float seconds, GameObject vfxPrefab)
    {
        var burn = enemy.GetComponent<Burning>();
        if (burn == null)
        {
            burn = enemy.AddComponent<Burning>();
            if (vfxPrefab != null)
                burn.vfx = Instantiate(vfxPrefab, EnemyChase.AimPoint(enemy), Quaternion.identity, enemy.transform);
        }
        burn.damagePerSecond = Mathf.Max(burn.damagePerSecond, damagePerSecond);
        burn.timeLeft = Mathf.Max(burn.timeLeft, seconds);
    }

    private void Update()
    {
        if (chase == null) chase = GetComponent<EnemyChase>();
        if (chase == null || chase.IsDead) return;

        timeLeft -= Time.deltaTime;
        tickTimer -= Time.deltaTime;
        if (tickTimer <= 0f)
        {
            tickTimer += TickInterval;
            chase.TakeDamage(damagePerSecond * TickInterval, false);
        }

        if (timeLeft <= 0f)
        {
            if (vfx != null) Destroy(vfx);
            Destroy(this);
        }
    }
}
