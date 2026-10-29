using UnityEngine;

/// Scrap left on the ground by an exploded Guardian Drone. Like an exp gem,
/// it flies to the player once they come within their pickup radius
/// (PlayerXP), and on arrival speeds up the drone being built. It rusts away
/// after 'lifetime' if nobody picks it up.
public class DroneScrap : MonoBehaviour
{
    public PlayerDrones owner;
    public float lifetime = 12f;
    public float flySpeed = 6f;
    public float flyAcceleration = 40f;

    private const float CollectDistance = 0.5f;
    private const float FallbackPickupRadius = 3f;

    private PlayerXP playerXP;
    private bool flying;
    private float speed;

    private void Update()
    {
        if (owner == null) { Destroy(gameObject); return; }

        lifetime -= Time.deltaTime;
        if (lifetime <= 0f && !flying) { Destroy(gameObject); return; }

        if (playerXP == null) playerXP = owner.GetComponent<PlayerXP>();
        float pickup = playerXP != null ? playerXP.pickupRadius : FallbackPickupRadius;

        Vector3 toPlayer = owner.transform.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;

        if (!flying)
        {
            if (distance > pickup) return;
            flying = true;
            speed = flySpeed;
        }

        speed += flyAcceleration * Time.deltaTime;
        float step = speed * Time.deltaTime;
        if (distance <= Mathf.Max(step, CollectDistance))
        {
            owner.CollectScrap();
            Destroy(gameObject);
            return;
        }
        transform.position += toPlayer / distance * step;
    }
}
