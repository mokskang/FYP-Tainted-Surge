using UnityEngine;

public class PlayerCloud : MonoBehaviour
{
    public int level;
    public float dropInterval = 3f;
    public float radius = 2.5f;
    public float damagePerTick = 4f;
    public Material zoneMaterial;
    public GameObject vfxPrefab;

    private float timer;

    private void Update()
    {
        if (level <= 0) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = dropInterval;

        DropCloud();
    }

    private void DropCloud()
    {
        Vector2 offset = Random.insideUnitCircle * 1.5f;
        Vector3 pos = transform.position + new Vector3(offset.x, 0f, offset.y);

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "CorrosiveCloud";
        Destroy(go.GetComponent<Collider>());
        go.transform.position = pos + Vector3.up * 0.04f;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        float r = radius + (level - 1) * 0.3f;
        go.transform.localScale = Vector3.one * (r * 2f);

        var rend = go.GetComponent<Renderer>();
        if (zoneMaterial != null) rend.material = zoneMaterial;
        else if (rend != null) rend.material.color = new Color(0.6f, 0.2f, 0.7f);

        var cloud = go.AddComponent<CorrosiveCloud>();
        cloud.radius = r;
        cloud.damagePerTick = damagePerTick + (level - 1) * 1.5f;

        // Spawned independently rather than parented to the flat, rotated
        // quad - the quad's 90-degree tilt and radius scale would distort
        // a particle prefab expecting to sit upright at its own scale.
        VfxSpawner.Spawn(vfxPrefab, pos, Quaternion.identity, cloud.duration);
    }
}
