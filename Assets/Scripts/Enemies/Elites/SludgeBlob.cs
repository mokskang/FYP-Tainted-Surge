using UnityEngine;

/// A blob of sludge (Sludge Spitter) flying in an arc to where the player
/// stood. On landing it splashes: the player within splashRadius is hurt.
public class SludgeBlob : MonoBehaviour
{
    public Vector3 from, to;
    public float flightTime = 0.9f;
    public float arcHeight = 3f;
    public float splashRadius = 1.6f;
    public float damage = 10f;
    public GameObject splashVfxPrefab;

    private float t;

    public static SludgeBlob Launch(Vector3 from, Vector3 to, float flightTime, float arcHeight, float splashRadius,
                                    float damage, GameObject prefab, Color color, GameObject splashVfx)
    {
        GameObject go;
        if (prefab != null) go = Instantiate(prefab, from, Quaternion.identity);
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.localScale = Vector3.one * 0.6f;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.material.color = color;
        }
        go.name = "SludgeBlob";
        go.transform.position = from;
        var blob = go.AddComponent<SludgeBlob>();
        blob.from = from; blob.to = to;
        blob.flightTime = Mathf.Max(0.05f, flightTime);
        blob.arcHeight = arcHeight;
        blob.splashRadius = splashRadius;
        blob.damage = damage;
        blob.splashVfxPrefab = splashVfx;
        return blob;
    }

    private void Update()
    {
        t += Time.deltaTime / flightTime;
        float k = Mathf.Clamp01(t);
        Vector3 p = Vector3.Lerp(from, to, k);
        p.y += arcHeight * 4f * k * (1f - k);
        transform.position = p;
        if (k >= 1f) Land();
    }

    private void Land()
    {
        VfxSpawner.Spawn(splashVfxPrefab, to, Quaternion.identity);
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            Vector3 d = player.transform.position - to;
            d.y = 0f;
            if (d.magnitude <= splashRadius)
            {
                var health = player.GetComponent<PlayerHealth>();
                if (health != null) health.TakeDamage(damage);
            }
        }
        Destroy(gameObject);
    }
}
