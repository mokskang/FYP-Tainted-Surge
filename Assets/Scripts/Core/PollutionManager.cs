using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Owns the four pollution meters (Air / Water / Waste / Soil, each 0-100).
///
///  - Every meter drifts upward on its own, so standing still never helps.
///  - Picking a Fast skill pushes meters up, a Sustainable skill pushes them
///    down (SkillUpgradeUI -> Apply). Neutral skills leave them alone.
///  - EnemySpawner reads the meters: the higher a meter, the more often its
///    enemy family spawns, the tougher they are and the more often they are
///    elite.
///  - When a meter reaches CriticalLevel a boss of that pollution type spawns.
///    It swallows every enemy still on the field (adding to its health), a
///    walled arena rises around the player, and regular waves pause.
///    Defeating it lowers the arena and knocks that meter back down.
///
/// Numbers are the 2D project's (Air / Water / Waste) plus Soil.
///
/// No scene setup is needed: one of these is created automatically whenever
/// a scene containing a Player starts (including after the R restart). To
/// tweak values in the Inspector instead, put one on an empty GameObject
/// yourself - the automatic one is skipped when a scene already has one.
public class PollutionManager : MonoBehaviour
{
    public static PollutionManager Instance { get; private set; }

    public const int TypeCount = 4;
    public const float MaxValue = 100f;

    /// Past this the HUD starts warning (label turns orange, screen edges
    /// start to pulse red).
    public const float WarningLevel = 70f;
    /// At this a boss of that pollution type appears.
    public const float CriticalLevel = 85f;
    /// How far the meter falls when its boss is defeated.
    public const float BossPollutionDrop = 45f;

    /// Radius of the walled arena that rises around the player for a boss
    /// fight. The camera shows roughly 14 units above/below the player and
    /// 17 to each side, so this keeps the whole box on screen.
    public const float ArenaRadius = 14f;
    /// The boss appears this fraction of the way from the arena's centre
    /// to its wall.
    private const float BossSpawnFraction = 0.8f;

    // Index order follows the PollutionType enum: Air, Water, Waste, Soil.
    private static readonly float[] StartValues    = { 25f, 20f, 30f, 22f };
    private static readonly float[] DriftPerSecond = { 0.20f, 0.16f, 0.26f, 0.18f };

    /// Fired when a meter is moved by an event (skill pick, boss defeat) -
    /// not by the constant background drift. The float is the amount that
    /// was actually applied after clamping to 0-100.
    public event System.Action<PollutionType, float> Changed;

    /// Short message for the HUD banner ("AIR POLLUTION CRITICAL...").
    public event System.Action<string, Color> Announced;

    private readonly float[] values = new float[TypeCount];
    private bool paused;

    // One sample per second, so a game-over screen can later report the
    // average pollution over the whole run (same idea as the 2D project).
    private float sampleTimer;
    private float sampleSum;
    private int sampleCount;

    private PlayerHealth playerHealth;
    private EnemySpawner spawner;

    private bool bossActive;
    private EnemyChase activeBoss;
    private PollutionType activeBossType;
    private BossArena arena;
    private float bossRetryTimer;

    public int BossKills { get; private set; }
    public bool BossActive { get { return bossActive; } }
    public EnemyChase ActiveBoss { get { return activeBoss; } }
    public PollutionType ActiveBossType { get { return activeBossType; } }

    public float Get(PollutionType type) { return values[(int)type]; }

    public float Total
    {
        get
        {
            float sum = 0f;
            for (int i = 0; i < TypeCount; i++) sum += values[i];
            return sum;
        }
    }

    public float Average { get { return Total / TypeCount; } }

    public float Highest
    {
        get
        {
            float best = 0f;
            for (int i = 0; i < TypeCount; i++) best = Mathf.Max(best, values[i]);
            return best;
        }
    }

    /// Mean pollution over the run so far (falls back to the current average
    /// before the first sample).
    public float RunAverage { get { return sampleCount > 0 ? sampleSum / sampleCount : Average; } }

    // ---------- automatic creation ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureExists();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureExists();
    }

    private static void EnsureExists()
    {
        if (Instance != null) return;
        if (FindObjectOfType<PollutionManager>() != null) return;
        // Only gameplay scenes get one - a future menu scene has no Player.
        if (GameObject.FindGameObjectWithTag("Player") == null) return;

        new GameObject("PollutionManager").AddComponent<PollutionManager>();
    }

    // ---------- lifecycle ----------

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        for (int i = 0; i < TypeCount; i++) values[i] = StartValues[i];

        var hud = gameObject.AddComponent<PollutionHUD>();
        hud.Init(this);
    }

    private void Start()
    {
        playerHealth = FindObjectOfType<PlayerHealth>();
        spawner = FindObjectOfType<EnemySpawner>();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        HandleDebugKeys();

        if (paused) return;
        if (playerHealth != null && playerHealth.IsDead) return;

        // 0 while the level-up panel has the game frozen, so nothing below
        // moves during it.
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        for (int i = 0; i < TypeCount; i++)
            values[i] = Mathf.Clamp(values[i] + DriftPerSecond[i] * dt, 0f, MaxValue);

        sampleTimer += dt;
        if (sampleTimer >= 1f)
        {
            sampleTimer -= 1f;
            sampleSum += Average;
            sampleCount++;
        }

        UpdateBoss(dt);
    }

    // ---------- changing the meters ----------

    public void Add(PollutionType type, float delta)
    {
        int i = (int)type;
        float before = values[i];
        values[i] = Mathf.Clamp(before + delta, 0f, MaxValue);

        float applied = values[i] - before;
        if (Mathf.Abs(applied) > 0.01f && Changed != null) Changed(type, applied);
    }

    public void Apply(PollutionChange[] changes)
    {
        if (changes == null) return;
        for (int i = 0; i < changes.Length; i++)
            Add(changes[i].type, changes[i].amount);
    }

    /// The Codex practice scene freezes the pollution state while it is open.
    public void SetPaused(bool value)
    {
        paused = value;
    }

    public void Announce(string message, Color color)
    {
        if (Announced != null) Announced(message, color);
    }

    // ---------- critical -> boss ----------

    private void UpdateBoss(float dt)
    {
        if (bossActive)
        {
            // Boss vanished without being killed (destroyed some other way):
            // free the slot so the next critical meter can summon one.
            if (activeBoss == null) EndBossFight();
            return;
        }

        if (bossRetryTimer > 0f)
        {
            bossRetryTimer -= dt;
            return;
        }

        int worst = -1;
        float worstValue = CriticalLevel;
        for (int i = 0; i < TypeCount; i++)
        {
            if (values[i] >= worstValue)
            {
                worstValue = values[i];
                worst = i;
            }
        }

        if (worst >= 0) TriggerBoss((PollutionType)worst);
    }

    private void TriggerBoss(PollutionType type)
    {
        if (spawner == null) spawner = FindObjectOfType<EnemySpawner>();
        if (spawner == null || spawner.player == null)
        {
            // No spawner / player (yet) - look again in a second instead of every frame.
            bossRetryTimer = 1f;
            return;
        }

        // Everything still alive on the field is about to be swallowed.
        List<EnemyChase> swallowed = CollectLiveEnemies();
        float swallowedHp = 0f;
        foreach (var enemy in swallowed) swallowedHp += enemy.CurrentHp;

        Vector3 center = spawner.player.position;
        center.y = 0f;

        EnemyChase boss = spawner.SpawnBoss(type, ArenaRadius * BossSpawnFraction, swallowedHp, swallowed.Count);
        if (boss == null)
        {
            bossRetryTimer = 1f;
            return;
        }

        foreach (var enemy in swallowed) AbsorbedEnemy.Begin(enemy, boss.transform);

        arena = BossArena.Create(center, ArenaRadius, PollutionPalette.ColorOf(type), spawner.player);

        activeBoss = boss;
        activeBossType = type;
        bossActive = true;
        boss.onKilled = OnBossKilled;

        string what = swallowed.Count == 0
            ? "a boss has appeared!"
            : "boss absorbed " + swallowed.Count + (swallowed.Count == 1 ? " enemy!" : " enemies!");
        Announce(type.ToString().ToUpper() + " POLLUTION CRITICAL - " + what, PollutionPalette.ColorOf(type));
    }

    private static List<EnemyChase> CollectLiveEnemies()
    {
        var found = new List<EnemyChase>();
        foreach (var go in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            var chase = go.GetComponent<EnemyChase>();
            if (chase != null && !chase.IsDead) found.Add(chase);
        }
        return found;
    }

    /// Clears the fight state and lowers the arena (frees the player).
    private void EndBossFight()
    {
        bossActive = false;
        activeBoss = null;
        if (arena != null)
        {
            arena.Close();
            arena = null;
        }
    }

    private void OnBossKilled()
    {
        PollutionType type = activeBossType;
        EndBossFight();
        BossKills++;

        Add(type, -BossPollutionDrop);
        Announce(type.ToString().ToUpper() + " boss defeated - " + type + " pollution -" + BossPollutionDrop,
                 new Color(0.45f, 0.9f, 0.5f));
    }

    // ---------- testing aid ----------

    /// Editor / development builds only: 1-4 add 15 to Air / Water / Waste /
    /// Soil, Shift+1-4 subtract 15. Handy for reaching the boss without
    /// waiting for the meters to drift up.
    private void HandleDebugKeys()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        float step = Input.GetKey(KeyCode.LeftShift) ? -15f : 15f;
        if (Input.GetKeyDown(KeyCode.Alpha1)) Add(PollutionType.Air, step);
        if (Input.GetKeyDown(KeyCode.Alpha2)) Add(PollutionType.Water, step);
        if (Input.GetKeyDown(KeyCode.Alpha3)) Add(PollutionType.Waste, step);
        if (Input.GetKeyDown(KeyCode.Alpha4)) Add(PollutionType.Soil, step);
#endif
    }
}
