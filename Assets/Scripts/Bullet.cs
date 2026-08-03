using UnityEngine;

public class Bullet : MonoBehaviour
{
    public Vector3 velocity;
    public float life = 3f;
    public float damage = 10f;

    private void Update()
    {
        transform.position += velocity * Time.deltaTime;

        life -= Time.deltaTime;
        if (life <= 0f) Destroy(gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Enemy")) return;

        // No enemy HP system yet, so a hit is an instant kill for now.
        Destroy(other.gameObject);
        Destroy(gameObject);
    }
}
