using UnityEngine;

public class PlayerMycelium : MonoBehaviour
{
    public int level;
    public float dropInterval = 4f;
    public float radius = 2.6f;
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

        DropZone();
    }

    private void DropZone()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "MyceliumZone";
        Destroy(go.GetComponent<Collider>());
        go.transform.position = transform.position + Vector3.up * 0.02f;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        float r = radius + (level - 1) * 0.3f;
        go.transform.localScale = Vector3.one * (r * 2f);

        var rend = go.GetComponent<Renderer>();
        if (zoneMaterial != null) rend.material = zoneMaterial;
        else if (rend != null) rend.material.color = new Color(0.5f, 0.35f, 0.2f);

        var zone = go.AddComponent<MyceliumZone>();
        zone.radius = r;
        zone.damagePerTick = damagePerTick + (level - 1) * 1.2f;

        VfxSpawner.Spawn(vfxPrefab, go.transform.position, Quaternion.identity, zone.duration);
    }
}
