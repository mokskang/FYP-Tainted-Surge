using UnityEngine;

public class PlayerMineDropper : MonoBehaviour
{
    public int level;
    public float dropInterval = 2.5f;
    public float mineDamage = 18f;
    public float mineRadius = 3f;
    public GameObject explosionVfxPrefab;

    private float timer;

    private void Update()
    {
        if (level <= 0) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = dropInterval;

        DropMine();
    }

    private void DropMine()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Mine";
        go.transform.position = transform.position;
        go.transform.localScale = Vector3.one * 0.4f;

        var rend = go.GetComponent<Renderer>();
        if (rend != null) rend.material.color = new Color(0.9f, 0.6f, 0.1f);

        var mine = go.AddComponent<Mine>();
        mine.damage = mineDamage + (level - 1) * 6f;
        mine.explosionRadius = mineRadius + (level - 1) * 0.3f;
        mine.explosionVfxPrefab = explosionVfxPrefab;
    }
}
