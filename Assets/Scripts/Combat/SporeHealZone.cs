using UnityEngine;

public class SporeHealZone : MonoBehaviour
{
    public float radius = 2.5f;
    public float healPerTick = 3f;
    public float tickInterval = 0.5f;
    public float duration = 4f;

    private float tickTimer;

    private void Update()
    {
        duration -= Time.deltaTime;
        if (duration <= 0f) { Destroy(gameObject); return; }

        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f) return;
        tickTimer = tickInterval;

        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;
        if (Vector3.Distance(player.transform.position, transform.position) > radius) return;

        var health = player.GetComponent<PlayerHealth>();
        if (health != null) health.Heal(healPerTick);
    }
}
