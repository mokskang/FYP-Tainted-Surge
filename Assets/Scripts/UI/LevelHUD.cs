using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// What the player sees of the level, built at runtime like PollutionHUD:
///
///  - Objective tracker under the XP bar: level name + goal, a progress bar
///    and a short progress readout ("2:35 left").
///  - A title card when the level starts ("LEVEL 1 / Survive 5:00").
///  - The result screen when it ends: LEVEL COMPLETE or GAME OVER with the
///    run's stats, the final pollution and a verdict on how the run treated
///    the world, plus what to press next.
///
/// Sizes are in the same 800x600 canvas units as the Editor-built HUD (see
/// HudBuilder). Everything animates on unscaled time, since the game is
/// frozen at Time.timeScale 0 when the result screen is up.
public class LevelHUD : MonoBehaviour
{
    private const float TrackerWidth = 300f; // same as the XP bar above it
    private static readonly Vector2 TrackerPosition = new Vector2(20f, -66f); // just under the XP bar
    private const float TrackerHeight = 30f;

    private const float IntroDuration = 4f;
    private const float ResultFadeTime = 0.4f;

    // Average pollution over the run -> which "path" the player walked.
    private const float RestorerBelow = 45f;
    private const float BalancerBelow = 70f;

    private static readonly Color TitleText = new Color(0.92f, 0.94f, 0.90f);
    private static readonly Color DimText = new Color(0.78f, 0.80f, 0.76f);
    private static readonly Color BarBg = new Color(0.14f, 0.15f, 0.14f, 0.95f);
    private static readonly Color BarFill = new Color(0.45f, 0.85f, 0.50f);
    private static readonly Color WinColor = new Color(0.55f, 0.95f, 0.60f);
    private static readonly Color LoseColor = new Color(1f, 0.45f, 0.40f);
    private static readonly Color DimOverlay = new Color(0.03f, 0.04f, 0.03f, 0.72f);

    private LevelManager level;

    private Image trackerFill;
    private TMP_Text trackerProgress;
    private string shownProgress;

    private TMP_Text introTitle;
    private TMP_Text introObjective;
    private float introTimer;

    private GameObject resultRoot;
    private CanvasGroup resultGroup;
    private TMP_Text resultTitle;
    private TMP_Text resultSub;
    private TMP_Text resultStats;
    private TMP_Text resultVerdict;
    private TMP_Text resultPrompt;
    private float resultFade;

    public void Init(LevelManager owner)
    {
        level = owner;
        introTimer = IntroDuration;

        Canvas hud = HudBuilder.CreateCanvas(transform, "LevelHUD", 6);
        BuildTracker(hud.transform);
        BuildIntro(hud.transform);

        // Above everything else except the Codex (100).
        Canvas result = HudBuilder.CreateCanvas(transform, "LevelResult", 20);
        BuildResult(result.transform);

        level.Ended += OnEnded;
    }

    private void OnDestroy()
    {
        if (level != null) level.Ended -= OnEnded;
    }

    // ---------- per-frame ----------

    private void Update()
    {
        if (level == null) return;

        float dt = Time.unscaledDeltaTime;
        UpdateTracker();
        UpdateIntro(dt);

        if (level.Finished && resultFade < 1f)
        {
            resultFade = Mathf.Min(1f, resultFade + dt / ResultFadeTime);
            resultGroup.alpha = resultFade;
        }
    }

    private void UpdateTracker()
    {
        LevelStats stats = level.Finished ? level.FinalStats : level.CurrentStats;
        LevelObjective objective = level.Level.objective;

        trackerFill.rectTransform.anchorMax = new Vector2(objective.Progress(stats), 1f);

        string text = objective.ProgressText(stats);
        if (text != shownProgress)
        {
            shownProgress = text;
            trackerProgress.text = text;
        }
    }

    private void UpdateIntro(float dt)
    {
        if (introTimer <= 0f) return;

        introTimer -= dt;
        float fadeIn = Mathf.Clamp01((IntroDuration - introTimer) / 0.4f);
        float fadeOut = Mathf.Clamp01(introTimer / 1f);
        float alpha = Mathf.Min(fadeIn, fadeOut);

        introTitle.color = new Color(TitleText.r, TitleText.g, TitleText.b, alpha);
        introObjective.color = new Color(DimText.r, DimText.g, DimText.b, alpha);
    }

    // ---------- result screen ----------

    private void OnEnded(LevelState state)
    {
        LevelStats stats = level.FinalStats;
        LevelObjective objective = level.Level.objective;
        bool won = state == LevelState.Won;

        resultTitle.text = won ? "LEVEL COMPLETE" : "GAME OVER";
        resultTitle.color = won ? WinColor : LoseColor;

        resultSub.text = level.Level.name + "  -  " + objective.Describe()
                       + (won ? "" : "   (" + objective.ProgressText(stats) + ")");

        string line = string.Format("Time survived {0}      Level reached {1}      Kills {2}      Bosses defeated {3}",
            FormatClock(stats.time), stats.playerLevel, stats.kills, stats.bossesDefeated);

        if (PollutionManager.Instance != null)
        {
            float[] p = level.FinalPollution;
            line += string.Format("\nFinal pollution    Air {0}   /   Water {1}   /   Waste {2}   /   Soil {3}      (run average {4})",
                Mathf.FloorToInt(p[(int)PollutionType.Air]),
                Mathf.FloorToInt(p[(int)PollutionType.Water]),
                Mathf.FloorToInt(p[(int)PollutionType.Waste]),
                Mathf.FloorToInt(p[(int)PollutionType.Soil]),
                Mathf.RoundToInt(stats.averagePollution));
            resultVerdict.text = Verdict(stats.averagePollution);
        }
        else
        {
            resultVerdict.text = "";
        }
        resultStats.text = line;

        string prompt = won ? "Press R to play again" : "Press R to retry";
        if (won && level.HasNextLevel) prompt += "          Press Enter for the next level";
        resultPrompt.text = prompt;

        resultFade = 0f;
        resultGroup.alpha = 0f;
        resultRoot.SetActive(true);
    }

    /// Same three paths and thresholds as the 2D project's end screen.
    private static string Verdict(float averagePollution)
    {
        if (averagePollution < RestorerBelow)
            return "Restorer path.\nYou chose restraint at the edge of ruin - the world remembers every act of purification.";
        if (averagePollution < BalancerBelow)
            return "Balancer path.\nYou swung between power and cost, just as we did before the collapse.";
        return "Scorched Earth path.\nYou lasted longer, but the world coughs harder. Power is never free.";
    }

    private static string FormatClock(float seconds)
    {
        int total = Mathf.FloorToInt(Mathf.Max(0f, seconds));
        return string.Format("{0:00}:{1:00}", total / 60, total % 60);
    }

    // ---------- construction ----------

    private void BuildTracker(Transform parent)
    {
        var box = new GameObject("ObjectiveTracker", typeof(RectTransform));
        box.transform.SetParent(parent, false);
        HudBuilder.Pin(box.GetComponent<RectTransform>(),
            new Vector2(0f, 1f), new Vector2(0f, 1f),
            TrackerPosition, new Vector2(TrackerWidth, TrackerHeight));

        TMP_Text title = HudBuilder.CreateText("Goal", box.transform, 11f, TextAlignmentOptions.Left, TitleText);
        title.fontStyle = FontStyles.Bold;
        title.text = (level.Level.name + "  -  " + level.Level.objective.Describe()).ToUpper();
        HudBuilder.StretchFraction(title.rectTransform, 0f, 0.4f, 0.68f, 1f);

        trackerProgress = HudBuilder.CreateText("Progress", box.transform, 11f, TextAlignmentOptions.Right, DimText);
        HudBuilder.StretchFraction(trackerProgress.rectTransform, 0.68f, 0.4f, 1f, 1f);

        var back = HudBuilder.CreateImage("BarBack", box.transform, BarBg);
        HudBuilder.StretchFraction(back.rectTransform, 0f, 0f, 1f, 0.3f);

        trackerFill = HudBuilder.CreateImage("BarFill", back.transform, BarFill);
        HudBuilder.Stretch(trackerFill.rectTransform, 0f, 0f, 0f, 0f);
        trackerFill.rectTransform.anchorMax = new Vector2(0f, 1f);
    }

    private void BuildIntro(Transform parent)
    {
        // Upper-middle of the screen, clear of the player in the centre.
        introTitle = HudBuilder.CreateText("IntroTitle", parent, 34f, TextAlignmentOptions.Center, Color.clear);
        introTitle.fontStyle = FontStyles.Bold;
        introTitle.text = level.Level.name.ToUpper();
        HudBuilder.Pin(introTitle.rectTransform,
            new Vector2(0.5f, 0.74f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(600f, 48f));

        introObjective = HudBuilder.CreateText("IntroObjective", parent, 18f, TextAlignmentOptions.Center, Color.clear);
        introObjective.text = level.Level.objective.Describe();
        HudBuilder.Pin(introObjective.rectTransform,
            new Vector2(0.5f, 0.74f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -38f), new Vector2(600f, 28f));
    }

    private void BuildResult(Transform parent)
    {
        resultRoot = new GameObject("ResultScreen", typeof(RectTransform));
        resultRoot.transform.SetParent(parent, false);
        HudBuilder.Stretch(resultRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
        resultGroup = resultRoot.AddComponent<CanvasGroup>();
        resultGroup.alpha = 0f;

        HudBuilder.CreateFullscreenImage("Dim", resultRoot.transform, DimOverlay, null);

        resultTitle = HudBuilder.CreateText("Title", resultRoot.transform, 40f, TextAlignmentOptions.Center, WinColor);
        resultTitle.fontStyle = FontStyles.Bold;
        HudBuilder.StretchFraction(resultTitle.rectTransform, 0.05f, 0.66f, 0.95f, 0.82f);

        resultSub = HudBuilder.CreateText("Subtitle", resultRoot.transform, 15f, TextAlignmentOptions.Center, DimText);
        HudBuilder.StretchFraction(resultSub.rectTransform, 0.05f, 0.60f, 0.95f, 0.66f);

        resultStats = HudBuilder.CreateText("Stats", resultRoot.transform, 12f, TextAlignmentOptions.Center, TitleText);
        HudBuilder.StretchFraction(resultStats.rectTransform, 0.03f, 0.46f, 0.97f, 0.58f);

        resultVerdict = HudBuilder.CreateText("Verdict", resultRoot.transform, 13f, TextAlignmentOptions.Center, BarFill);
        HudBuilder.StretchFraction(resultVerdict.rectTransform, 0.1f, 0.32f, 0.9f, 0.45f);

        resultPrompt = HudBuilder.CreateText("Prompt", resultRoot.transform, 13f, TextAlignmentOptions.Center, DimText);
        HudBuilder.StretchFraction(resultPrompt.rectTransform, 0.05f, 0.20f, 0.95f, 0.28f);

        resultRoot.SetActive(false);
    }
}
