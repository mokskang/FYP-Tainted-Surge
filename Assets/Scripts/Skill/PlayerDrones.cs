using UnityEngine;

/// Guardian Drone: the player builds suicide drones one at a time (each
/// takes BuildTime, shorter every level) and keeps up to MaxStored. While
/// any are stored, one is launched every launchEvery seconds at the nearest
/// enemy. Each blast leaves scrap on the ground; picking it up finishes
/// scrapProgress of the drone being built. The Lv 5 branches (set by
/// SkillUpgradeUI) change how drones are built and launched.
public class PlayerDrones : MonoBehaviour
{
    public int level;
    public float buildTime = 4f;
    [Tooltip("Build time cut per level after the first (0.05 = 5%).")]
    public float buildTimeCutPerLevel = 0.05f;
    public int maxStored = 4;
    public float launchEvery = 2f;

    public float baseDamage = 8f;
    public float damagePerLevel = 4f;
    public float explosionRadius = 2f;
    public float droneSpeed = 10f;
    [Tooltip("Share of a drone's build one piece of scrap finishes.")]
    public float scrapProgress = 0.3f;

    [Tooltip("Optional models; plain shapes are used when empty.")]
    public GameObject droneModelPrefab;
    public GameObject scrapModelPrefab;
    public GameObject explosionVfxPrefab;
    public float droneScale = 0.4f;
    public float scrapScale = 0.3f;

    [Header("Lv 5 branch (set by the skill)")]
    // Scorched Earth Strike: no scrap; when storage is full every drone
    // launches at once, outward in all directions.
    public bool salvoWhenFull;
    public bool noScrap;
    public float buildTimeMultiplier = 1f;
    public int storageMultiplier = 1;
    // Mass Production: one more stored.
    public int extraStorage;
    // Closed-Loop Recycling: scrap comes back by itself, and every this many
    // recoveries lower Waste pollution by 1 (0 = off).
    public bool autoRecover;
    public int recoveriesPerWaste;

    private const float SalvoFlightTime = 2f;

    private float launchTimer;
    private int recoveries;

    public int Stored { get; private set; }
    /// How far the drone being built is, 0 to 1.
    public float BuildProgress { get; private set; }

    public int MaxStored => maxStored * storageMultiplier + extraStorage;
    public float BuildTime => buildTime * Mathf.Max(0.05f, 1f - buildTimeCutPerLevel * (level - 1)) * buildTimeMultiplier;
    public float Damage => baseDamage + (level - 1) * damagePerLevel;

    private void Update()
    {
        if (level <= 0) return;

        AddProgress(Time.deltaTime / BuildTime);

        if (salvoWhenFull)
        {
            if (Stored >= MaxStored) Salvo();
            return;
        }

        launchTimer -= Time.deltaTime;
        if (launchTimer > 0f || Stored == 0) return;

        // With nobody to hit, drones stay stored until an enemy shows up.
        Transform target = NearestEnemy();
        if (target == null) return;

        Vector3 dir = target.position - transform.position;
        dir.y = 0f;
        Launch(dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward, target, 3f);
        Stored--;
        launchTimer = launchEvery;
    }

    /// Scrap picked up (or recovered): the drone being built gets further.
    public void CollectScrap()
    {
        AddProgress(scrapProgress);
    }

    private void AddProgress(float amount)
    {
        if (Stored >= MaxStored) { BuildProgress = 0f; return; }

        BuildProgress += amount;
        while (BuildProgress >= 1f && Stored < MaxStored)
        {
            BuildProgress -= 1f;
            Stored++;
        }
        if (Stored >= MaxStored) BuildProgress = 0f;
    }

    /// Every stored drone at once, spread evenly all the way round.
    private void Salvo()
    {
        int count = Stored;
        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2f / count;
            Launch(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), null, SalvoFlightTime);
        }
        Stored = 0;
    }

    private void Launch(Vector3 direction, Transform target, float flightTime)
    {
        GameObject go;
        if (droneModelPrefab != null)
        {
            go = Instantiate(droneModelPrefab, transform.position, Quaternion.LookRotation(direction, Vector3.up));
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(0.55f, 0.75f, 0.95f);
        }
        go.name = "Drone";
        go.transform.position = transform.position;
        go.transform.localScale = Vector3.one * droneScale;

        var drone = go.AddComponent<Drone>();
        drone.target = target;
        drone.direction = direction;
        drone.speed = droneSpeed;
        drone.lifetime = flightTime;
        drone.damage = Damage;
        drone.explosionRadius = explosionRadius;
        drone.explosionVfxPrefab = explosionVfxPrefab;
        drone.exploded = OnDroneExploded;
    }

    private void OnDroneExploded(Vector3 at)
    {
        if (noScrap) return;

        if (autoRecover)
        {
            CollectScrap();
            recoveries++;
            if (recoveriesPerWaste > 0 && recoveries % recoveriesPerWaste == 0 && PollutionManager.Instance != null)
                PollutionManager.Instance.Add(PollutionType.Waste, -1f);
            return;
        }

        DropScrap(new Vector3(at.x, PlayerMove.FeetY(transform), at.z));
    }

    private void DropScrap(Vector3 at)
    {
        GameObject go;
        if (scrapModelPrefab != null)
        {
            go = Instantiate(scrapModelPrefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(0.35f, 0.4f, 0.45f);
        }
        go.name = "DroneScrap";
        go.transform.position = at;
        go.transform.localScale = Vector3.one * scrapScale;
        go.AddComponent<DroneScrap>().owner = this;
    }

    private Transform NearestEnemy()
    {
        Transform nearest = null;
        float best = float.MaxValue;
        foreach (var e in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            float d = (e.transform.position - transform.position).sqrMagnitude;
            if (d < best) { best = d; nearest = e.transform; }
        }
        return nearest;
    }
}
