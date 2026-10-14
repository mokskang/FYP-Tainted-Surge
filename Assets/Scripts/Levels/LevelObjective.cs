using UnityEngine;

/// How the current run is going, handed to the level's objective every frame.
public struct LevelStats
{
    /// Seconds survived - the same clock as the on-screen timer (it stops
    /// while the Codex is open, and doesn't run while the level-up panel
    /// has the game frozen).
    public float time;
    public int kills;
    public int bossesDefeated;
    public int playerLevel;
    /// Mean pollution (0-100) over the run so far.
    public float averagePollution;
}

/// What a level asks of the player. Each kind of goal is a subclass; a
/// level just holds one, so giving a level a different goal means
/// handing it a different objective - the HUD, the win check and the result
/// screen all work through this interface and don't need to change.
public abstract class LevelObjective
{
    /// Short goal text, e.g. "Survive 5:00".
    public abstract string Describe();

    /// 0-1 progress toward completing the goal (drives the tracker bar).
    public abstract float Progress(LevelStats stats);

    /// Short progress text shown beside the bar, e.g. "2:35 left".
    public abstract string ProgressText(LevelStats stats);

    public bool IsComplete(LevelStats stats)
    {
        return Progress(stats) >= 1f;
    }

    /// 300 seconds -> "5:00". Rounds up, so a countdown never shows 0:00
    /// before the goal is actually met.
    public static string FormatMinutes(float seconds)
    {
        int total = Mathf.CeilToInt(Mathf.Max(0f, seconds));
        return (total / 60) + ":" + (total % 60).ToString("00");
    }
}

/// "Stay alive for N seconds."
public class SurviveObjective : LevelObjective
{
    private readonly float seconds;

    public SurviveObjective(float seconds)
    {
        this.seconds = seconds;
    }

    public override string Describe()
    {
        return "Survive " + FormatMinutes(seconds);
    }

    public override float Progress(LevelStats stats)
    {
        return seconds > 0f ? Mathf.Clamp01(stats.time / seconds) : 1f;
    }

    public override string ProgressText(LevelStats stats)
    {
        return FormatMinutes(seconds - stats.time) + " left";
    }
}
