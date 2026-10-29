using UnityEngine;

/// A Guardian Drone in flight. It homes in on its target (or, with no
/// target, flies straight on), and blows up when it touches an enemy or its
/// flight time runs out: every enemy within explosionRadius (to the edge of
/// its body, along the ground) takes 'damage'. PlayerDrones launches it and
/// hears about the blast, to leave or recover scrap.
public class Drone : MonoBehaviour
{
    public Transform target;
    public Vector3 direction = Vector3.forward;
    public float speed = 10f;
    public float turnSpeed = 360f; // degrees a second
    public float lifetime = 3f;
    public float damage = 8f;
    public float explosionRadius = 2f;
    public float touchRadius = 0.3f;
    public GameObject explosionVfxPrefab;

    /// Called with the blast position when the drone blows up.
    public System.Action<Vector3> exploded;

    private bool done;

    private void Update()
    {
        lifetime -= Time.deltaTime;
        if (lifetime <= 0f) { Explode(); return; }

        if (target != null)
        {
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.0001f)
                direction = Vector3.RotateTowards(direction, toTarget.normalized, turnSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f);
        }
        transform.position += direction * (speed * Time.deltaTime);

        foreach (var e in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            if (DistanceToBody(e) <= touchRadius) { Explode(); return; }
        }
    }

    private void Explode()
    {
        if (done) return;
        done = true;

        VfxSpawner.Spawn(explosionVfxPrefab, transform.position, Quaternion.identity);
        foreach (var e in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            if (DistanceToBody(e) > explosionRadius) continue;
            var chase = e.GetComponent<EnemyChase>();
            if (chase != null) chase.TakeDamage(damage, false);
        }

        exploded?.Invoke(transform.position);
        Destroy(gameObject);
    }

    private float DistanceToBody(GameObject enemy)
    {
        Vector3 offset = enemy.transform.position - transform.position;
        offset.y = 0f;
        var chase = enemy.GetComponent<EnemyChase>();
        return Mathf.Max(0f, offset.magnitude - (chase != null ? chase.bodyRadius : 0f));
    }
}
