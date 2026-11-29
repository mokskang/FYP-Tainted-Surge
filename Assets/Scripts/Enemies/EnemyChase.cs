using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class EnemyChase : MonoBehaviour
{
    public float moveSpeed = 3f;
    public float maxHp = 30f;
    public float contactDamage = 10f;
    public float contactRange = 1.2f;
    public float xpValue = 5f;

    // How much room this body needs from other enemies' bodies, and how
    // hard it pushes back once something overlaps that space.
    public float bodyRadius = 0.6f;
    public float separationStrength = 3f;

    // Hit feedback: a brief punch-back away from the player, and a white
    // flash, both timed independently of normal movement/HP logic.
    public float knockbackForce = 6f;
    public float knockbackDuration = 0.15f;
    public float flashDuration = 0.1f;

    // Turns to face the player, in degrees per second. The model's front
    // should point along its blue (Z) arrow in the prefab.
    public float turnSpeed = 360f;

    // Played in the middle of the body when it dies (EnemySpawner fills
    // these from the enemy's family), scaled by deathVfxScale.
    public GameObject deathVfx;
    public float deathVfxScale = 1f;

    // Pathfinding: walkers follow a route round buildings on the baked
    // NavMesh (straight at the player when there is none); fliers go
    // straight over everything.
    public bool flying;
    public float repathInterval = 0.3f;

    // Unsticking (set by EnemySpawner): a walker that has moved less than stuckDistance in stuckSeconds, while it
    // was trying to get to the player, goes straight at them for ghostSeconds - through walls and off the walkable
    // ground - and finds its way again from wherever that took it. stuckSeconds 0 = never.
    public float stuckSeconds = 3f;
    public float stuckDistance = 3f;
    public float ghostSeconds = 2f;

    /// Called once when this enemy's HP runs out (before it is destroyed).
    /// The pollution boss uses it to trigger its "defeated" payoff.
    public System.Action onKilled;

    /// Raised for every enemy that is killed (not for ones a boss absorbs),
    /// so the level can count kills without each enemy knowing about it.
    public static event System.Action<EnemyChase> Killed;

    /// Every hit an enemy takes comes from one of the player's skills, so
    /// this scales the damage of all of them at once (Blessed Rain: 1.1).
    public static float playerDamageMultiplier = 1f;
    private float unshownDamage, nextNumberAt;

    /// The pollution meter this enemy's family grows out of (set by EnemySpawner).
    public PollutionType family;
    public bool HasFamily;

    /// Set for something so big that its middle is far off while it looms right over the player (the hand):
    /// a weapon with a reach of its own aims at it all the same.
    [HideInInspector] public bool reachableFromAnywhere;

    // The player's stats: damage bonuses against this enemy, and Glue Trap's slow.
    private PlayerStats playerStats;

    private float hp;
    private bool started;
    private bool dead;
    private Transform target;
    private float hitCooldown;

    private Renderer rend;
    private Color baseColor;
    private float flashTimer;

    // A model (EnemySpawner prefab) has its renderers on child objects and a
    // texture that tinting white wouldn't change, so it flashes by making
    // its materials glow white instead.
    private Material[] modelMaterials;
    private Color[] modelEmission;
    private bool modelFlashing;

    private Vector3 knockback;
    private float knockbackTimer;

    // An elite's own way of moving (EliteMover: charging, crossing the
    // map, standing off to spit); it can hand back to the usual chase.
    private EliteMover mover;

    private float slowMultiplier = 1f;
    private float slowTimer;
    private float stunTimer;

    private const float CornerReached = 0.4f; // metres from a route corner that count as there
    private const float NavSearch = 2f;       // how far off the NavMesh a point may be and still count
    private NavMeshPath path;
    private readonly Vector3[] corners = new Vector3[32];
    private int cornerCount;
    private int cornerIndex;
    private float repathTimer = -1f;
    private Vector3 frameStart;               // where it stood when this frame began

    private const float StuckWatchFrom = 2f;  // metres beyond its reach of the player: nearer than that it isn't stuck, it is there
    private Vector3 stuckWalked;              // its own steps added up over this spell of watching (a knockback isn't one)
    private float stuckTime, stuckCouldWalk;  // how long that spell has run, and how far its speed would have taken it
    private float ghostTimer;

    /// Going straight through whatever is in the way just now (it was stuck).
    public bool Ghosting => ghostTimer > 0f;

    /// 0-1 health fraction (reads full until Start has run, so a freshly
    /// spawned boss doesn't flash an empty bar for a frame).
    public float HpRatio
    {
        get { return started && maxHp > 0f ? Mathf.Clamp01(hp / maxHp) : 1f; }
    }

    /// Health right now (full health for an enemy spawned this very frame,
    /// whose Start hasn't run yet). A boss adds a share of this when it
    /// absorbs the enemy.
    public float CurrentHp
    {
        get { return started ? Mathf.Max(0f, hp) : maxHp; }
    }

    /// True once HP has run out, even if Destroy hasn't taken effect yet.
    public bool IsDead { get { return dead; } }

    /// The player this enemy goes after (null until Start).
    public Transform Target => target;

    /// How much slows hold it back right now (1 = not slowed).
    public float SlowMultiplier => slowMultiplier;

    /// Where to aim at an enemy and show hits on it: the middle of its
    /// collider. A model's own position is at its feet - or, for a flying
    /// one, on the ground below it.
    public static Vector3 AimPoint(GameObject enemy)
    {
        var body = enemy.GetComponentInChildren<Collider>();
        return body != null ? body.bounds.center : enemy.transform.position;
    }

    private void Start()
    {
        hp = maxHp;
        started = true;
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) { target = player.transform; playerStats = player.GetComponent<PlayerStats>(); }

        rend = GetComponent<Renderer>();
        if (rend != null) baseColor = rend.material.color;
        else FindModelMaterials();

        mover = GetComponent<EliteMover>();
    }

    // Every enemy there is at the moment (each puts itself on and takes itself off).
    private static readonly System.Collections.Generic.List<EnemyChase> alive = new System.Collections.Generic.List<EnemyChase>();
    private static readonly System.Collections.Generic.List<GameObject> tagged = new System.Collections.Generic.List<GameObject>();
    private static int taggedFrame = -1;

    /// How many enemies there are right now.
    public static int AliveCount { get { return alive.Count; } }

    /// Every enemy that can be found and hit this frame (what a search for the tag "Enemy" used to give): worked out
    /// once a frame from the enemies' own list and shared by everything that asks. Don't change it; one that appears
    /// in the middle of a frame is on it from the next.
    public static System.Collections.Generic.List<GameObject> Tagged()
    {
        if (taggedFrame == Time.frameCount) return tagged;
        taggedFrame = Time.frameCount;
        tagged.Clear();
        for (int i = 0; i < alive.Count; i++)
        {
            EnemyChase e = alive[i];
            if (e != null && e.CompareTag("Enemy")) tagged.Add(e.gameObject);
        }
        return tagged;
    }

    private void OnEnable() { alive.Add(this); }
    private void OnDisable() { alive.Remove(this); }

    private void OnDestroy()
    {
        // .materials below made copies just for this enemy - free them.
        if (modelMaterials == null) return;
        foreach (Material m in modelMaterials) Destroy(m);
    }

    /// This enemy's own copies of its model's materials (the ones that can
    /// glow), with emission switched on but black so nothing changes yet.
    private void FindModelMaterials()
    {
        var found = new List<Material>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            foreach (Material m in r.materials)
                if (m.HasProperty("_EmissionColor")) found.Add(m);

        modelMaterials = found.ToArray();
        modelEmission = new Color[modelMaterials.Length];
        for (int i = 0; i < modelMaterials.Length; i++)
        {
            modelEmission[i] = modelMaterials[i].GetColor("_EmissionColor");
            modelMaterials[i].EnableKeyword("_EMISSION");
        }
    }

    private void SetModelFlash(bool on)
    {
        modelFlashing = on;
        for (int i = 0; i < modelMaterials.Length; i++)
            modelMaterials[i].SetColor("_EmissionColor", on ? Color.white : modelEmission[i]);
    }

    private void Update()
    {
        frameStart = transform.position;
        hitCooldown -= Time.deltaTime;
        flashTimer -= Time.deltaTime;
        if (rend != null) rend.material.color = flashTimer > 0f ? Color.white : baseColor;
        else if (modelMaterials != null && modelFlashing != flashTimer > 0f) SetModelFlash(flashTimer > 0f);

        if (slowTimer > 0f)
        {
            slowTimer -= Time.deltaTime;
            if (slowTimer <= 0f) slowMultiplier = 1f;
        }

        if (ghostTimer > 0f)
        {
            ghostTimer -= Time.deltaTime;
            if (ghostTimer <= 0f) repathTimer = 0f;   // back to finding its way, from here
        }

        if (knockbackTimer > 0f)
        {
            knockbackTimer -= Time.deltaTime;
            transform.position += knockback * Time.deltaTime;
            StayOnNavMesh();
            return;
        }

        // Stunned: no moving, no attacking.
        if (stunTimer > 0f)
        {
            stunTimer -= Time.deltaTime;
            return;
        }

        if (target == null) return;

        Vector3 toTarget = target.position - transform.position;
        toTarget.y = 0f;
        float dist = toTarget.magnitude;

        // An elite moving its own way this frame: it still hurts on touch.
        if (mover != null && mover.isActiveAndEnabled && mover.Move(this, toTarget, dist))
        {
            StayOnNavMesh();
            TryContactHit(dist);
            return;
        }

        if (dist > 0.01f)
        {
            Quaternion facing = Quaternion.LookRotation(toTarget, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * Time.deltaTime);
        }

        // Stop closing in once at contactRange instead of always chasing
        // straight to the target, so the enemy settles at the player's
        // edge rather than walking through their body. On the way it
        // heads for the next corner of its route round the buildings.
        Vector3 moveDir = Vector3.zero;
        if (dist > contactRange)
        {
            Vector3 toWaypoint = NextWaypoint() - transform.position;
            toWaypoint.y = 0f;
            moveDir = toWaypoint.sqrMagnitude > 0.0001f ? toWaypoint.normalized : toTarget.normalized;
        }
        moveDir += ComputeSeparation();

        Vector3 before = transform.position;
        if (moveDir.sqrMagnitude > 0.0001f)
            transform.position += moveDir.normalized * moveSpeed * slowMultiplier * GlueSlow * Time.deltaTime;
        StayOnNavMesh();
        WatchForStuck(dist, transform.position - before);

        TryContactHit(dist);
    }

    /// Touching the player: a hit, at most once a second.
    private void TryContactHit(float dist)
    {
        if (dist >= contactRange || hitCooldown > 0f) return;
        var health = target.GetComponent<PlayerHealth>();
        if (health != null) health.TakeDamage(contactDamage);
        hitCooldown = 1f;
    }

    /// Turns toward 'direction' (along the ground) at turnSpeed.
    public void TurnToward(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction, Vector3.up), turnSpeed * Time.deltaTime);
    }

    /// Steps along 'direction' at 'speed' (held back by slows), for elites
    /// that move their own way.
    public void Step(Vector3 direction, float speed)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return;
        transform.position += direction.normalized * speed * slowMultiplier * GlueSlow * Time.deltaTime;
    }

    /// Glue Trap: every enemy moves a little slower.
    private float GlueSlow => playerStats != null ? Mathf.Clamp01(1f - playerStats.enemySlow) : 1f;

    /// Where to walk next: the next corner of the route to the player
    /// (worked out again every repathInterval), or the player themselves
    /// for fliers, with no NavMesh, or with no route.
    private Vector3 NextWaypoint()
    {
        if (flying || ghostTimer > 0f) return target.position;

        repathTimer -= Time.deltaTime;
        if (repathTimer <= 0f)
        {
            // The first one is staggered so a wave doesn't all plan on the same frame.
            repathTimer = repathInterval * (cornerCount == 0 && path == null ? Random.Range(0.2f, 1f) : 1f);
            FindRoute();
        }

        if (cornerCount < 2) return target.position;
        while (cornerIndex < cornerCount - 1 && FlatDistance(transform.position, corners[cornerIndex]) < CornerReached)
            cornerIndex++;
        return corners[cornerIndex];
    }

    /// Has it got anywhere lately? Counted only while it is walking after the player and still some way off:
    /// its own steps are added up, and every stuckSeconds of that the sum is looked at. Steps that came to
    /// almost nothing (it is pinned on an edge of the walkable ground, or a route it cannot follow sends it
    /// back and forth) let it through everything for ghostSeconds. Being knocked back doesn't count against
    /// it, and a slowed one is judged by what its speed allowed: being slow isn't being stuck.
    private void WatchForStuck(float distanceToPlayer, Vector3 step)
    {
        if (flying || stuckSeconds <= 0f || moveSpeed <= 0f || ghostTimer > 0f) return;
        if (distanceToPlayer <= contactRange + StuckWatchFrom) { stuckTime = 0f; return; }

        if (stuckTime <= 0f) { stuckWalked = Vector3.zero; stuckCouldWalk = 0f; }
        step.y = 0f;
        stuckWalked += step;
        stuckTime += Time.deltaTime;
        stuckCouldWalk += moveSpeed * slowMultiplier * GlueSlow * Time.deltaTime;
        if (stuckTime < stuckSeconds) return;

        if (stuckWalked.magnitude < Mathf.Min(stuckDistance, stuckCouldWalk * 0.5f))
            ghostTimer = ghostSeconds;
        stuckTime = 0f;
    }

    private void FindRoute()
    {
        if (path == null) path = new NavMeshPath();
        cornerCount = 0;
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit from, NavSearch, NavMesh.AllAreas) &&
            NavMesh.SamplePosition(target.position, out NavMeshHit to, NavSearch + 1f, NavMesh.AllAreas) &&
            NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) &&
            path.status != NavMeshPathStatus.PathInvalid)
        {
            cornerCount = path.GetCornersNonAlloc(corners);
            cornerIndex = 1; // corner 0 is where it stands
        }
    }

    /// A walker pushed off the walkable area (into a building, by a
    /// knockback, a pull or the crowd) is put back on its nearest edge.
    /// Only sideways: its height stays its own.
    private void StayOnNavMesh()
    {
        if (flying || ghostTimer > 0f) return;

        // First: whatever moved it this frame (its own steps, the crowd
        // pushing, a knockback, a pull) may not carry it across an edge of
        // the walkable area - through a wall or a fence. It stops at the edge.
        Vector3 now = transform.position;
        if (FlatDistance(frameStart, now) > 0.0005f &&
            NavMesh.SamplePosition(frameStart, out NavMeshHit start, NavSearch, NavMesh.AllAreas))
        {
            Vector3 goal = new Vector3(now.x, start.position.y, now.z);
            if (NavMesh.Raycast(start.position, goal, out NavMeshHit edge, NavMesh.AllAreas))
            {
                now.x = edge.position.x;
                now.z = edge.position.z;
                transform.position = now;
                return;
            }
        }

        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, NavSearch, NavMesh.AllAreas)) return;

        Vector3 p = transform.position;
        if (FlatDistance(p, hit.position) < 0.01f) return;
        p.x = hit.position.x;
        p.z = hit.position.z;
        transform.position = p;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    /// Pushes away from overlapping enemies so a crowd doesn't visually
    /// stack into one point; same idea as the 2D project's ComputeSeparation.
    private Vector3 ComputeSeparation()
    {
        // Every other enemy alive, from the list they keep themselves on (asking the scene for all of them, for
        // every one of them, every frame, was the dearest thing in a crowded fight).
        Vector3 push = Vector3.zero;
        Vector3 here = transform.position;
        float minDist = bodyRadius * 2f, minSqr = minDist * minDist;
        for (int i = 0; i < alive.Count; i++)
        {
            EnemyChase other = alive[i];
            if (other == this || other == null) continue;
            Vector3 there = other.transform.position;
            float dx = here.x - there.x, dz = here.z - there.z;
            float sqr = dx * dx + dz * dz;
            if (sqr >= minSqr || sqr <= 0.00000001f) continue;
            if (!other.CompareTag("Enemy")) continue;   // (one that can't be touched just now: a boss under the ground)
            float d = Mathf.Sqrt(sqr);
            push += new Vector3(dx / d, 0f, dz / d) * (minDist - d) * separationStrength;
        }
        return push;
    }

    /// Stops the enemy (no moving or attacking) for 'seconds', or longer if
    /// it is already stunned for longer.
    public void Stun(float seconds)
    {
        stunTimer = Mathf.Max(stunTimer, seconds);
    }

    /// Refreshes the slow's duration and keeps the stronger of the current
    /// and incoming multiplier, so re-entering a slow zone every tick
    /// doesn't let the effect lapse between ticks.
    public void ApplySlow(float multiplier, float duration)
    {
        if (slowTimer <= 0f || multiplier < slowMultiplier) slowMultiplier = multiplier;
        slowTimer = Mathf.Max(slowTimer, duration);
    }

    // applyKnockback defaults on for one-off hits (bullets, melee, mines...)
    // but rapid-tick sources like the beam should pass false - constant
    // punch-back on every tick reads as the enemy spasming in place.
    /// Throws the enemy back from 'from', 'strength' times as hard as an
    /// ordinary hit does and for 'seconds' (Air Pulse). An enemy that
    /// ordinary hits don't move (knockbackForce 0) stays put.
    public void Knockback(Vector3 from, float strength, float seconds)
    {
        if (dead || knockbackForce <= 0f) return;
        Vector3 dir = transform.position - from;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        knockback = dir.normalized * (knockbackForce * strength);
        knockbackTimer = seconds;
    }

    public void TakeDamage(float amount, bool applyKnockback = true)
    {
        // Destroy() only takes effect at the end of the frame, so several
        // hits landing on the same frame (piercing bullets, a mine plus a
        // bullet...) could otherwise pay out XP / onKilled more than once.
        if (dead) return;

        float dealt = amount * playerDamageMultiplier * (playerStats != null ? playerStats.DamageMultiplierAgainst(this) : 1f);
        hp -= dealt;
        flashTimer = flashDuration;

        // The number that pops out: hits landing close together (a flame, rain) are added up into one.
        unshownDamage += dealt;
        if (Time.time >= nextNumberAt || hp <= 0f)
        {
            DamageNumbers.Show(transform.position + Vector3.up * (bodyRadius * 2f + 0.5f), unshownDamage);
            unshownDamage = 0f;
            nextNumberAt = Time.time + 0.22f;
        }
        AudioManager.Play("EnemyHit", 0.5f, 0.12f);

        if (applyKnockback && target != null)
        {
            Vector3 dir = transform.position - target.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                knockback = dir.normalized * knockbackForce;
                knockbackTimer = knockbackDuration;
            }
        }

        if (hp <= 0f)
        {
            dead = true;
            AudioManager.Play("EnemyDie", 0.7f, 0.12f);
            if (target != null)
            {
                var xp = target.GetComponent<PlayerXP>();
                if (xp != null) xp.AddXp(xpValue);
            }
            if (onKilled != null) onKilled();
            if (Killed != null) Killed(this);
            PlayDeathVfx();
            Destroy(gameObject);
        }
    }

    private void PlayDeathVfx()
    {
        // Keeps the effect's own rotation: a new Particle System is turned
        // to point up, and that is the way it should burst.
        GameObject vfx = VfxSpawner.Spawn(deathVfx, AimPoint(gameObject), deathVfx != null ? deathVfx.transform.rotation : Quaternion.identity);
        if (vfx == null) return;

        vfx.transform.localScale *= deathVfxScale;
        // Every layer of the effect (child particle systems too) follows
        // that size, not only the top one.
        foreach (var ps in vfx.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        }
    }
}
