using UnityEngine;

public class EnemyChase : MonoBehaviour
{
    public float moveSpeed = 3f;
    public float maxHp = 30f;
    public float contactDamage = 10f;
    public float contactRange = 1.2f;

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

        if (dist > 0.0001f)
            transform.position += toTarget.normalized * moveSpeed * Time.deltaTime;

        if (dist < contactRange && hitCooldown <= 0f)
        {
            var health = target.GetComponent<PlayerHealth>();
            if (health != null) health.TakeDamage(contactDamage);
            hitCooldown = 1f;
        }
    }

    public void TakeDamage(float amount)
    {
        hp -= amount;
        if (hp <= 0f) Destroy(gameObject);
    }
}
