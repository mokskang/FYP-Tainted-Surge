using UnityEngine;

public class EnemyChase : MonoBehaviour
{
    public float moveSpeed = 3f;
    public float maxHp = 30f;
    public float contactDamage = 10f;
    public float contactRange = 1.2f;

    // How much room this body needs from other enemies' bodies, and how
    // hard it pushes back once something overlaps that space.
    public float bodyRadius = 0.6f;
    public float separationStrength = 3f;

    private float hp;
    private Transform target;
    private float hitCooldown;

    private void Start()
    {
        hp = maxHp;
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) target = player.transform;
    }

    private void Update()
    {
        hitCooldown -= Time.deltaTime;

        if (target == null) return;

        Vector3 toTarget = target.position - transform.position;
        toTarget.y = 0f;
        float dist = toTarget.magnitude;

        // Stop closing in once at contactRange instead of always chasing
        // straight to the target, so the enemy settles at the player's
        // edge rather than walking through their body.
        Vector3 moveDir = dist > contactRange ? toTarget.normalized : Vector3.zero;
        moveDir += ComputeSeparation();

        if (moveDir.sqrMagnitude > 0.0001f)
            transform.position += moveDir.normalized * moveSpeed * Time.deltaTime;

        if (dist < contactRange && hitCooldown <= 0f)
        {
            var health = target.GetComponent<PlayerHealth>();
            if (health != null) health.TakeDamage(contactDamage);
            hitCooldown = 1f;
        }
    }

    /// Pushes away from overlapping enemies so a crowd doesn't visually
    /// stack into one point; same idea as the 2D project's ComputeSeparation.
    private Vector3 ComputeSeparation()
    {
        Vector3 push = Vector3.zero;
        var enemies = GameObject.FindGameObjectsWithTag("Enemy");

        foreach (var other in enemies)
        {
            if (other == gameObject) continue;

            Vector3 diff = transform.position - other.transform.position;
            diff.y = 0f;
            float d = diff.magnitude;
            float minDist = bodyRadius * 2f;
            if (d > 0.0001f && d < minDist)
                push += diff.normalized * (minDist - d) * separationStrength;
        }
        return push;
    }

    public void TakeDamage(float amount)
    {
        hp -= amount;
        if (hp <= 0f) Destroy(gameObject);
    }
}
