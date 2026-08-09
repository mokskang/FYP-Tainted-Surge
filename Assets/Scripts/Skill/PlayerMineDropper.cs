using UnityEngine;

public class PlayerMineDropper : MonoBehaviour
{
    public int level;
    public float dropInterval = 2.5f;
    public float mineDamage = 18f;
    public float mineRadius = 3f;
    public GameObject explosionVfxPrefab;
    public GameObject mineModelPrefab; // falls back to a plain cube if left empty
    public float mineScale = 0.4f;
    // Fixes imported models whose own forward/up axes don't line up with
    // Unity's convention - tune in the Inspector, no need to touch code.
    public Vector3 modelRotationOffset;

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
        GameObject go;
        if (mineModelPrefab != null)
        {
            go = Object.Instantiate(mineModelPrefab, transform.position, Quaternion.Euler(modelRotationOffset));
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(0.9f, 0.6f, 0.1f);
        }

        go.name = "Mine";
        go.transform.position = transform.position;
        go.transform.localScale = Vector3.one * mineScale;

        // Mine.cs only ever checks distances, never physics collisions, so
        // the model doesn't need a Collider for gameplay to work.
        var mine = go.AddComponent<Mine>();
        mine.damage = mineDamage + (level - 1) * 6f;
        mine.explosionRadius = mineRadius + (level - 1) * 0.3f;
        mine.explosionVfxPrefab = explosionVfxPrefab;
    }
}
