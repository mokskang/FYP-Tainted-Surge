using UnityEngine;

public class PlayerSporeCloud : MonoBehaviour
{
    public int level;
    public float dropInterval = 6f;
    public float radius = 2.5f;
    public float healPerTick = 3f;
    public Material zoneMaterial;
    public GameObject vfxPrefab;

    private float timer;

    private void Update()
    {
        if (level <= 0) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = dropInterval;

        DropZone();
    }

    private void DropZone()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "SporeCloud";
        Destroy(go.GetComponent<Collider>());
        go.transform.position = transform.position + Vector3.up * 0.03f;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        float r = radius + (level - 1) * 0.3f;
        go.transform.localScale = Vector3.one * (r * 2f);

        var rend = go.GetComponent<Renderer>();
        if (zoneMaterial != null) rend.material = zoneMaterial;
        else if (rend != null) rend.material.color = new Color(0.5f, 0.9f, 0.6f);

        var zone = go.AddComponent<SporeHealZone>();
        zone.radius = r;
        zone.healPerTick = healPerTick + (level - 1) * 1f;

        VfxSpawner.Spawn(vfxPrefab, go.transform.position, Quaternion.identity, zone.duration);
    }
}
