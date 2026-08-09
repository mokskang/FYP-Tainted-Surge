using UnityEngine;

public class Mine : MonoBehaviour
{
    public float armTime = 0.4f;
    public float triggerRadius = 1.5f;
    public float explosionRadius = 3f;
    public float damage = 20f;
    public float lifetime = 8f;
    public GameObject explosionVfxPrefab;

    private bool armed;
    private float life;

    private void Start()
    {
        life = lifetime;
    }

    private void Update()
    {
        if (!armed)
        {
            armTime -= Time.deltaTime;
            if (armTime <= 0f) armed = true;
            return;
        }

        life -= Time.deltaTime;
        if (life <= 0f) { Destroy(gameObject); return; }

        var enemies = GameObject.FindGameObjectsWithTag("Enemy");
        foreach (var e in enemies)
        {
            if (Vector3.Distance(e.transform.position, transform.position) <= triggerRadius)
            {
                Explode();
                return;
            }
        }
    }

    private void Explode()
    {
        VfxSpawner.Spawn(explosionVfxPrefab, transform.position, Quaternion.identity);

        var enemies = GameObject.FindGameObjectsWithTag("Enemy");
        foreach (var e in enemies)
        {
            if (Vector3.Distance(e.transform.position, transform.position) > explosionRadius) continue;

            var chase = e.GetComponent<EnemyChase>();
            if (chase != null) chase.TakeDamage(damage);
        }
        Destroy(gameObject);
    }
}
