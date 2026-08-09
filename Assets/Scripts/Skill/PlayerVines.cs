using System.Collections.Generic;
using UnityEngine;

public class PlayerVines : MonoBehaviour
{
    public int level;
    public float orbitRadius = 1.6f;
    public float rotSpeed = 1.2f;
    public float fireInterval = 1.2f;
    public float damage = 8f;
    public float range = 7f;
    public Material podMaterial;
    public GameObject vfxPrefab;     // attached as a child of each pod, not a one-shot burst
    public GameObject fireVfxPrefab; // one-shot burst where a spike launches from

    private readonly List<GameObject> pods = new List<GameObject>();
    private float angle;
    private float fireTimer;

    private void Update()
    {
        while (pods.Count < level)
            SpawnPod();

        // level can drop back down (e.g. codex demo forcing it up and then
        // restoring it) - despawn the excess instead of leaving orphaned
        // pods orbiting forever.
        while (pods.Count > level)
        {
            int last = pods.Count - 1;
            if (pods[last] != null) Destroy(pods[last]);
            pods.RemoveAt(last);
        }

        if (pods.Count == 0) return;

        angle += rotSpeed * Time.deltaTime;
        for (int i = 0; i < pods.Count; i++)
        {
            float a = angle + i * (Mathf.PI * 2f / pods.Count);
            Vector3 offset = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * orbitRadius;
            pods[i].transform.position = transform.position + offset;
        }

        fireTimer -= Time.deltaTime;
        if (fireTimer > 0f) return;
        fireTimer = fireInterval;

        FireFromPods();
    }

    private void SpawnPod()
    {
        GameObject pod = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        pod.name = "VinePod";
        pod.transform.localScale = Vector3.one * 0.3f;
        Destroy(pod.GetComponent<Collider>());

        var rend = pod.GetComponent<Renderer>();
        if (podMaterial != null) rend.material = podMaterial;
        else if (rend != null) rend.material.color = new Color(0.3f, 0.8f, 0.4f);

        if (vfxPrefab != null)
            Object.Instantiate(vfxPrefab, pod.transform.position, Quaternion.identity, pod.transform);

        pods.Add(pod);
    }

    private void FireFromPods()
    {
        Transform target = FindNearestEnemy();
        if (target == null || pods.Count == 0) return;

        Vector3 from = pods[0].transform.position;
        Vector3 dir = target.position - from;
        dir.y = 0f;
        dir.Normalize();

        VfxSpawner.Spawn(fireVfxPrefab, from, Quaternion.LookRotation(dir));

        GameObject bullet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bullet.name = "VineSpike";
        bullet.transform.position = from;
        bullet.transform.localScale = Vector3.one * 0.2f;
        bullet.GetComponent<Collider>().isTrigger = true;

        var rb = bullet.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;

        var b = bullet.AddComponent<Bullet>();
        b.velocity = dir * 10f;
        b.life = 2f;
        b.damage = damage + (level - 1) * 2f;
    }

    private Transform FindNearestEnemy()
    {
        var enemies = GameObject.FindGameObjectsWithTag("Enemy");
        Transform nearest = null;
        float nearestDist = range;

        foreach (var e in enemies)
        {
            float d = Vector3.Distance(e.transform.position, transform.position);
            if (d < nearestDist)
            {
                nearestDist = d;
                nearest = e.transform;
            }
        }
        return nearest;
    }
}
