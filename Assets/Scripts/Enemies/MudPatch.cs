using UnityEngine;

/// One patch of mud a Soil enemy left (MudTrail): for 'life' seconds the
/// player within 'radius' of it is slowed to 'slow' of their speed.
public class MudPatch : MonoBehaviour
{
    public float life = 3f;
    public float radius = 1.2f;
    public float slow = 0.6f;

    private float age;
    private Transform player;
    private PlayerMove move;

    public static MudPatch Create(Vector3 at, float life, float radius, float slow, GameObject vfxPrefab, float size = 1f)
    {
        var go = new GameObject("MudPatch");
        go.transform.position = at;
        var p = go.AddComponent<MudPatch>();
        p.life = life; p.radius = radius; p.slow = slow;
        if (vfxPrefab != null)
        {
            GameObject look = Instantiate(vfxPrefab, at, Quaternion.identity, go.transform);
            if (size != 1f)
            {
                look.transform.localScale *= size;
                // (particles only grow with their object when told to)
                foreach (var ps in look.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = ps.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
            }
        }
        return p;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }

        if (player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            player = p.transform;
            move = p.GetComponent<PlayerMove>();
        }
        if (move == null) return;

        Vector3 d = player.position - transform.position;
        d.y = 0f;
        if (d.magnitude <= radius) move.ApplySlow(slow, 0.2f); // wears off soon after stepping out
    }
}
