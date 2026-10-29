using UnityEngine;

/// One toxic cloud from the Corrosive Cloud skill. It hurts every enemy
/// inside its radius each tickInterval (the first tick lands at once),
/// optionally drags them toward its middle (Carbon Capture), and fades
/// after 'duration'. PlayerCloud builds it; Dissipate ends it early.
public class CorrosiveCloud : MonoBehaviour
{
    public float radius = 4.5f;
    public float damagePerTick = 12f;
    public float tickInterval = 1.2f;
    public float duration = 4f;

    // Metres a second enemies inside are pulled toward the middle (0 = none).
    public float pullSpeed;

    /// Called once when the cloud fades, whether it ran out or was replaced.
    public System.Action dissipated;

    private float tickTimer;
    private bool gone;

    /// A damage zone on the ground at 'position': an object holding the
    /// zone and a flat disc showing its area (in 'material', or a plain
    /// 'fallback' colour). Used for toxic clouds and for Land Mine's
    /// radiation.
    public static CorrosiveCloud Create(Vector3 position, float radius, float damagePerTick, float tickInterval,
                                        float duration, Material material, Color fallback, string name = "CorrosiveCloud")
    {
        var go = new GameObject(name);
        go.transform.position = position;

        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Quad);
        disc.name = "Area";
        Destroy(disc.GetComponent<Collider>());
        disc.transform.SetParent(go.transform, false);
        disc.transform.localPosition = Vector3.up * 0.04f;
        disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        disc.transform.localScale = Vector3.one * (radius * 2f);

        var rend = disc.GetComponent<Renderer>();
        if (material != null) rend.material = material;
        else if (rend != null) rend.material.color = fallback;

        var zone = go.AddComponent<CorrosiveCloud>();
        zone.radius = radius;
        zone.damagePerTick = damagePerTick;
        zone.tickInterval = tickInterval;
        zone.duration = duration;
        return zone;
    }

    private void Update()
    {
        duration -= Time.deltaTime;
        if (duration <= 0f) { Dissipate(); return; }

        if (pullSpeed > 0f) PullEnemies();

        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f) return;
        tickTimer = tickInterval;

        foreach (var e in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            if (GroundDistance(e.transform.position) > radius) continue;

            var chase = e.GetComponent<EnemyChase>();
            if (chase != null) chase.TakeDamage(damagePerTick, applyKnockback: false);
        }
    }

    public void Dissipate()
    {
        if (gone) return;
        gone = true;
        dissipated?.Invoke();
        Destroy(gameObject);
    }

    private void PullEnemies()
    {
        float step = pullSpeed * Time.deltaTime;
        foreach (var e in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            Vector3 toMiddle = transform.position - e.transform.position;
            toMiddle.y = 0f;
            float distance = toMiddle.magnitude;
            if (distance > radius || distance < 0.01f) continue;

            e.transform.position += toMiddle / distance * Mathf.Min(step, distance);
        }
    }

    /// Measured along the ground, so flying enemies above the cloud count.
    private float GroundDistance(Vector3 p)
    {
        float dx = p.x - transform.position.x;
        float dz = p.z - transform.position.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
