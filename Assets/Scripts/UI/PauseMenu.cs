using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// The pause screen, built in the Editor. The pause key (Esc) freezes the
/// game and shows the player's stats and the skills taken so far; it only
/// opens during normal play (not over the level-up cards, the result screen
/// or after death). Buttons: Resume, Restart (this level again) and Quit
/// (a menu scene if one is named, otherwise the game closes).
public class PauseMenu : MonoBehaviour
{
    public KeyCode pauseKey = KeyCode.Escape;
    [Tooltip("The whole pause screen; hidden until the game is paused. Put this script on something that stays active (e.g. the Canvas), not on the panel.")]
    public GameObject panel;

    [Header("Text (all optional)")]
    [Tooltip("Stat names, one a line. If Stat Values is empty, each line here reads \"Name  value\".")]
    public TMP_Text statNames;
    [Tooltip("The values, one a line, lined up with Stat Names (e.g. right-aligned beside it).")]
    public TMP_Text statValues;
    [Tooltip("The skills taken so far, with their levels.")]
    public TMP_Text skillsText;

    [Header("Buttons (all optional)")]
    public Button resumeButton;
    public Button restartButton;
    public Button quitButton;
    [Tooltip("Scene the Quit button loads (e.g. a main menu). Empty: Quit closes the game.")]
    public string quitToScene;

    public bool IsPaused { get; private set; }

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private void Start()
    {
        if (panel != null) panel.SetActive(false);
        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (restartButton != null) restartButton.onClick.AddListener(Restart);
        if (quitButton != null) quitButton.onClick.AddListener(Quit);
    }

    private void Update()
    {
        if (!Input.GetKeyDown(pauseKey)) return;
        if (IsPaused) Resume();
        else if (CanPause()) Pause();
    }

    // Nothing else may restart time while paused (e.g. a level-up finishing).
    private void LateUpdate()
    {
        if (IsPaused && Time.timeScale != 0f) Time.timeScale = 0f;
    }

    /// Only during normal play: the level-up cards and the result screen
    /// already stop time, and a dead player has nothing to pause.
    private bool CanPause()
    {
        if (Time.timeScale <= 0f) return false;
        var player = GameObject.FindGameObjectWithTag("Player");
        var health = player != null ? player.GetComponent<PlayerHealth>() : null;
        return health == null || !health.IsDead;
    }

    public void Pause()
    {
        IsPaused = true;
        Time.timeScale = 0f;
        Refresh();
        if (panel != null) panel.SetActive(true);
    }

    public void Resume()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        if (panel != null) panel.SetActive(false);
    }

    public void Restart()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void Quit()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        if (!string.IsNullOrEmpty(quitToScene)) { SceneManager.LoadScene(quitToScene); return; }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// Fills the texts with the player's current numbers.
    public void Refresh()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        var names = new StringBuilder();
        var values = new StringBuilder();
        System.Action<string, string> Line = (name, value) =>
        {
            if (statValues != null) { names.AppendLine(name); values.AppendLine(value); }
            else names.AppendLine(name + "  " + value);
        };
        System.Action Gap = () => { names.AppendLine(); if (statValues != null) values.AppendLine(); };

        if (player != null)
        {
            var xp = player.GetComponent<PlayerXP>();
            var health = player.GetComponent<PlayerHealth>();
            var move = player.GetComponent<PlayerMove>();
            var shoot = player.GetComponent<PlayerShoot>();
            var stats = player.GetComponent<PlayerStats>();

            if (xp != null)
                Line("Level", xp.level + "  (" + Mathf.FloorToInt(xp.xp) + " / " + Mathf.CeilToInt(xp.XpToNextLevel) + " XP)");
            if (health != null)
            {
                Line("HP", Mathf.CeilToInt(health.Hp) + " / " + Mathf.CeilToInt(health.maxHp));
                Line("HP Regen", N(health.regenPerSecond) + " /s");
                Line("Damage Taken", Percent(-health.damageReduction));
            }
            Line("Dodge", Percent(stats != null ? stats.Dodge : 0f, false));
            if (move != null) Line("Move Speed", N(move.moveSpeed));
            Gap();

            Line("Skill Cooldown", Percent(stats != null ? stats.CooldownMultiplier - 1f : 0f));
            Line("Skill Area", Percent(stats != null ? stats.Area - 1f : 0f));
            Line("All Damage", Percent(EnemyChase.playerDamageMultiplier - 1f));
            if (xp != null)
            {
                Line("XP Gain", Percent(xp.xpGainMultiplier - 1f));
                Line("Pickup Range", N(xp.pickupRadius));
            }

            if (shoot != null)
            {
                Gap();
                Line("Blaster Damage", N(shoot.bulletDamage * shoot.damageMultiplier * EnemyChase.playerDamageMultiplier));
                Line("Fire Rate", N(shoot.fireRate * shoot.fireRateMultiplier) + " /s");
                Line("Pierce", shoot.pierceAll ? "All" : shoot.pierceLevel.ToString());
                Line("Targets", (1 + shoot.extraTargets).ToString());
            }
        }

        if (statNames != null) statNames.text = names.ToString().TrimEnd();
        if (statValues != null) statValues.text = values.ToString().TrimEnd();
        if (skillsText != null) skillsText.text = SkillsTaken();
    }

    /// "Rapid Fire / Efficient Loader  Lv 3", "Rainfall  MAX > Sulfur Rain"...
    private static string SkillsTaken()
    {
        var ui = FindObjectOfType<SkillUpgradeUI>();
        if (ui == null || ui.AllSkills == null) return "";
        var sb = new StringBuilder();
        foreach (var s in ui.AllSkills)
        {
            if (s.level <= 0) continue;
            if (s.pair != null && s.pair.sustainable == s) continue; // the pair is listed once, under its Fast half
            string name = s.pair != null ? s.pair.fast.skillName + " / " + s.pair.sustainable.skillName : s.skillName;
            string level = s.IsMaxed ? "MAX" : "Lv " + s.level;
            sb.Append(name).Append("  ").Append(level);
            if (s.chosenBranch != null) sb.Append(" > ").Append(s.chosenBranch.branchName);
            sb.AppendLine();
        }
        return sb.Length > 0 ? sb.ToString().TrimEnd() : "No skills yet";
    }

    private static string N(float v) => v.ToString("0.#", Inv);

    /// +20% / -15%; 'signed' false gives a plain "10%".
    private static string Percent(float fraction, bool signed = true)
    {
        int p = Mathf.RoundToInt(fraction * 100f);
        if (!signed) return p + "%";
        return (p > 0 ? "+" : "") + p + "%";
    }
}
