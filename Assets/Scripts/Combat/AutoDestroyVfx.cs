using UnityEngine;

public class AutoDestroyVfx : MonoBehaviour
{
    public float maxLifetime = 5f;

    private ParticleSystem ps;
    private float timer;

    private void Start()
    {
        ps = GetComponentInChildren<ParticleSystem>();
    }

    private void Update()
    {
        timer += Time.deltaTime;

        bool particlesAlive = ps != null && ps.IsAlive(true);
        if (!particlesAlive || timer >= maxLifetime)
            Destroy(gameObject);
    }
}
