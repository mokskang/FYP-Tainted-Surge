using System.Collections.Generic;
using UnityEngine;

public class PlayerOrbShield : MonoBehaviour
{
    public int level;
    public float orbitRadius = 2.2f;
    public float rotSpeed = 2f;
    public float damage = 6f;
    public float hitCooldown = 0.3f;
    public Material orbMaterial;
    public GameObject vfxPrefab; // attached as a child of each orb, not a one-shot burst

    private readonly List<GameObject> orbs = new List<GameObject>();
    private readonly Dictionary<GameObject, float> lastHitAt = new Dictionary<GameObject, float>();
    private float angle;

    private void Update()
    {
        while (orbs.Count < level)
            SpawnOrb();

        // level can drop back down (e.g. codex demo forcing it up and then
        // restoring it) - despawn the excess instead of leaving orphaned
        // orbs orbiting forever.
        while (orbs.Count > level)
        {
            int last = orbs.Count - 1;
            if (orbs[last] != null) Destroy(orbs[last]);
            orbs.RemoveAt(last);
        }

        if (orbs.Count == 0) return;

        angle += rotSpeed * Time.deltaTime;

        for (int i = 0; i < orbs.Count; i++)
        {
            float a = angle + i * (Mathf.PI * 2f / orbs.Count);
            Vector3 offset = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * orbitRadius;
            orbs[i].transform.position = transform.position + offset;
        }

        CheckHits();
    }

    private void SpawnOrb()
    {
        GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orb.name = "OrbShard";
        orb.transform.localScale = Vector3.one * 0.35f;
        orb.GetComponent<Collider>().isTrigger = true;

        var rend = orb.GetComponent<Renderer>();
        if (orbMaterial != null) rend.material = orbMaterial;
        else if (rend != null) rend.material.color = new Color(0.6f, 0.85f, 1f);

        // Parented, not spawned via VfxSpawner - it should live and die
        // with the orb rather than being a timed one-shot burst.
        if (vfxPrefab != null)
            Object.Instantiate(vfxPrefab, orb.transform.position, Quaternion.identity, orb.transform);

        orbs.Add(orb);
    }

    private void CheckHits()
    {
        var enemies = GameObject.FindGameObjectsWithTag("Enemy");
        foreach (var orb in orbs)
        {
            foreach (var e in enemies)
            {
                if (Vector3.Distance(orb.transform.position, e.transform.position) > 0.6f) continue;

                float last = lastHitAt.TryGetValue(e, out float t) ? t : -999f;
                if (Time.time - last < hitCooldown) continue;

                var chase = e.GetComponent<EnemyChase>();
                if (chase != null) chase.TakeDamage(damage);
                lastHitAt[e] = Time.time;
            }
        }
    }
}
