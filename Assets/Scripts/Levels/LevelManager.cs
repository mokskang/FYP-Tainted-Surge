using UnityEngine;
using UnityEngine.SceneManagement;

public enum LevelState { Playing, Won, Lost }

/// Runs the current level: watches for its objective being met (win) or the
/// player dying (lose), freezes the game when either happens and offers the
/// way on (R to retry / replay, Enter for the next level).
///
/// Which level is being played, and what each one asks of the player, is
/// the 'levels' list below - adding a level is one more line there.
///
/// Like PollutionManager it needs no scene setup: SystemsBootstrap creates
/// one in every scene that has a Player, including after a retry.
public class LevelManager : MonoBehaviour
{
    public static LevelManager Instance { get; private set; }

    // ---------- the levels, in play order ----------

    private static LevelDefinition[] levels =
    {
        // Level 1: just stay alive for five minutes.
        new LevelDefinition("Level 1", new SurviveObjective(5f * 60f)),
    };

    /// Index into the list above. Static so it survives the scene reload
    /// that a retry / next level uses.
    public static int CurrentLevelIndex { get; private set; }

    public static int LevelCount { get { return levels.Length; } }

    /// Back to Level 1 (start of a play session).
    public static void ResetProgress()
    {
        CurrentLevelIndex = 0;
    }

    // ---------- state of this run ----------

    public LevelDefinition Level
    {
        get { return levels[Mathf.Clamp(CurrentLevelIndex, 0, levels.Length - 1)]; }
    }

    public LevelState State { get; private set; }
    public bool Finished { get { return State != LevelState.Playing; } }
    public bool HasNextLevel { get { return CurrentLevelIndex + 1 < levels.Length; } }

    public int Kills { get; private set; }

    /// Frozen at the moment the level ended (what the result screen shows).
    public LevelStats FinalStats { get; private set; }

    /// Pollution meters at the moment the level ended, in PollutionType order.
    public float[] FinalPollution { get { return finalPollution; } }

    /// Fired once when the level is won or lost.
    public event System.Action<LevelState> Ended;

    public LevelStats CurrentStats
    {
        get
        {
            var pollution = PollutionManager.Instance;
            return new LevelStats
            {
                // The spawner's RunTime is the clock the on-screen timer
                // already shows, so "5:00" on the timer is the finish line.
                time = spawner != null ? spawner.RunTime : 0f,
                kills = Kills,
                bossesDefeated = pollution != null ? pollution.BossKills : 0,
                playerLevel = playerXp != null ? playerXp.level : 1,
                averagePollution = pollution != null ? pollution.RunAverage : 0f,
            };
        }
    }

    private readonly float[] finalPollution = new float[PollutionManager.TypeCount];

    private EnemySpawner spawner;
    private PlayerHealth playerHealth;
    private PlayerXP playerXp;

    // ---------- creation ----------

    /// Creates the manager if the scene doesn't already have one (called by
    /// SystemsBootstrap).
    public static void EnsureExists()
    {
        if (Instance != null) return;
        if (FindObjectOfType<LevelManager>() != null) return;

        new GameObject("LevelManager").AddComponent<LevelManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // A retry reloads the scene while the game is frozen at 0.
        Time.timeScale = 1f;

        EnemyChase.Killed += OnEnemyKilled;

        var hud = gameObject.AddComponent<LevelHUD>();
        hud.Init(this);
    }

    private void Start()
    {
        spawner = FindObjectOfType<EnemySpawner>();
        playerHealth = FindObjectOfType<PlayerHealth>();
        playerXp = FindObjectOfType<PlayerXP>();
    }

    private void OnDestroy()
    {
        EnemyChase.Killed -= OnEnemyKilled;
        if (Instance == this) Instance = null;
    }

    private void OnEnemyKilled(EnemyChase enemy)
    {
        if (State == LevelState.Playing) Kills++;
    }

    // ---------- per-frame ----------

    private void Update()
    {
        if (State != LevelState.Playing)
        {
            HandleResultInput();
            return;
        }

        if (playerHealth != null && playerHealth.IsDead)
        {
            Finish(LevelState.Lost);
            return;
        }

        // A level-up panel has the game frozen: judge nothing until it closes.
        if (Time.timeScale <= 0f) return;

        if (Level.objective.IsComplete(CurrentStats)) Finish(LevelState.Won);
    }

    private void Finish(LevelState result)
    {
        FinalStats = CurrentStats;

        var pollution = PollutionManager.Instance;
        if (pollution != null)
        {
            for (int i = 0; i < PollutionManager.TypeCount; i++)
                finalPollution[i] = pollution.Get((PollutionType)i);
        }

        State = result;
        Time.timeScale = 0f;

        if (Ended != null) Ended(result);
    }

    private void HandleResultInput()
    {
        // After a loss PlayerHealth already listens for R, so only the win
        // screen needs handling here (otherwise it would reload twice).
        if (State != LevelState.Won) return;

        if (Input.GetKeyDown(KeyCode.R))
            Reload();

        if (HasNextLevel && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
        {
            CurrentLevelIndex++;
            Reload();
        }
    }

    private void Reload()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
