using UnityEngine;

/// Removes a one-shot effect once every particle system in it has finished
/// (so a quick flash doesn't cut off slower smoke beside it), or after
/// maxLifetime at the latest.
public class AutoDestroyVfx : MonoBehaviour
{
    public float maxLifetime = 5f;

    private ParticleSystem[] systems;
    private float timer;

    private void Start()
    {
        systems = GetComponentsInChildren<ParticleSystem>();
    }

    private void Update()
    {
        timer += Time.deltaTime;

        bool particlesAlive = false;
        foreach (var ps in systems)
            if (ps != null && ps.IsAlive(true)) { particlesAlive = true; break; }

        if (!particlesAlive || timer >= maxLifetime)
            Destroy(gameObject);
    }
}
