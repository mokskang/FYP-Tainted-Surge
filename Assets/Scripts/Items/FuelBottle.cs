using UnityEngine;

/// A fuel bottle in flight (Fuel Bottle item): an arc to where the enemy
/// stood, then it bursts into a burning patch (FuelBottleThrower.Burn).
public class FuelBottle : MonoBehaviour
{
    private Vector3 from, to;
    private float t;
    private FuelBottleThrower owner;

    public static FuelBottle Throw(Vector3 from, Vector3 to, float groundY, FuelBottleThrower owner)
    {
        GameObject go;
        if (owner.bottlePrefab != null) go = Instantiate(owner.bottlePrefab, from, Quaternion.identity);
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.localScale = Vector3.one * 0.35f;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(0.9f, 0.5f, 0.15f);
        }
        go.name = "FuelBottle";
        var b = go.AddComponent<FuelBottle>();
        b.from = from; b.to = new Vector3(to.x, groundY, to.z); b.owner = owner;
        return b;
    }

    private void Update()
    {
        float flight = owner != null ? Mathf.Max(0.05f, owner.flightTime) : 0.7f;
        t += Time.deltaTime / flight;
        float k = Mathf.Clamp01(t);
        Vector3 p = Vector3.Lerp(from, to, k);
        p.y += (owner != null ? owner.arcHeight : 3f) * 4f * k * (1f - k);
        transform.position = p;
        transform.Rotate(540f * Time.deltaTime, 0f, 0f);
        if (k < 1f) return;
        if (owner != null) owner.Burn(to);
        Destroy(gameObject);
    }
}
