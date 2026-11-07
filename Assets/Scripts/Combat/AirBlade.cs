using System.Collections.Generic;
using UnityEngine;

/// One blade of Air Pulse's Compressed Air Blades: flies straight out,
/// cutting every enemy it passes (each once, no knockback), and fades once
/// it has gone 'range'. Its look (e.g. a trail) is left behind to fade out.
public class AirBlade : MonoBehaviour
{
    private Vector3 dir;
    private float range, speed, halfWidth, damage, travelled;
    private readonly HashSet<EnemyChase> hit = new HashSet<EnemyChase>();
    private GameObject look;

    public static AirBlade Launch(Vector3 from, Vector3 dir, float range, float speed, float width, float damage, GameObject vfxPrefab)
    {
        dir.y = 0f;
        dir.Normalize();
        var go = new GameObject("AirBlade");
        go.transform.position = from;
        go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        var b = go.AddComponent<AirBlade>();
        b.dir = dir; b.range = range; b.speed = Mathf.Max(0.1f, speed); b.halfWidth = width * 0.5f; b.damage = damage;

        if (vfxPrefab != null) b.look = Instantiate(vfxPrefab, go.transform);
        else
        {
            // Without a look of its own: a thin pale sliver across the way it flies.
            b.look = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var col = b.look.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var rend = b.look.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(0.85f, 0.95f, 1f);
            b.look.transform.SetParent(go.transform, false);
            b.look.transform.localScale = new Vector3(width, 0.05f, 0.25f);
        }
        b.look.transform.localPosition = Vector3.zero;
        return b;
    }

    private void Update()
    {
        float step = Mathf.Min(speed * Time.deltaTime, range - travelled);
        Vector3 a = transform.position;
        Vector3 b = a + dir * step;
        transform.position = b;
        travelled += step;
        Cut(a, b);

        if (travelled >= range - 0.0001f) End();
    }

    /// Every enemy whose body is within halfWidth of the stretch just flown.
    private void Cut(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        Vector3 ab = b - a;
        float len2 = ab.sqrMagnitude;
        foreach (var e in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null || hit.Contains(chase)) continue;
            Vector3 p = e.transform.position; p.y = 0f;
            float t = len2 > 0f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2) : 0f;
            float d = (p - (a + ab * t)).magnitude;
            if (d > halfWidth + chase.bodyRadius) continue;
            hit.Add(chase);
            chase.TakeDamage(damage, false);
        }
    }

    private void End()
    {
        if (look != null)
        {
            // Let the trail and wisps fade where they are.
            look.transform.SetParent(null, true);
            foreach (var tr in look.GetComponentsInChildren<TrailRenderer>()) tr.emitting = false;
            foreach (var ps in look.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(look, 1f);
        }
        Destroy(gameObject);
    }
}
