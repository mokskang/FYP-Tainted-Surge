using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// What the player sees of the level, built at runtime like PollutionHUD:
///
///  - Mission list under the XP bar: one row per mission (level name + goal on
///    the first), each with a progress bar and a short readout ("2:35 left",
///    "42 m"). A mission shows LOCKED until the one before it is done and DONE
///    after.
///  - A title card when the level starts ("LEVEL 1" and its missions).
///  - Once the exit opens, a marker on it - or an arrow at the screen edge
///    pointing to it - with the distance.
///  - The result screen when the level ends: LEVEL COMPLETE or GAME OVER with
///    the run's stats, the final pollution and a verdict on how the run
///    treated the world, plus what to press next.
///
/// Sizes are in the same 800x600 canvas units as the Editor-built HUD (see
/// HudBuilder). Everything animates on unscaled time, since the game is
/// frozen at Time.timeScale 0 when the result screen is up.
public class LevelHUD : MonoBehaviour
{
    private const float TrackerWidth = 180f; // inside its panel: narrower than the bars above it, to stay clear of a boss's bar in the middle
    private static readonly Vector2 TrackerPosition = new Vector2(28f, -86f); // under the XP bar and the panel's heading
    private const float RowHeight = 26f;
    private const float RowStep = 31f;       // top of one mission row to the top of the next
    private const float TitleLine = 12f;     // one line of a mission's name (a long name takes more lines, and its row is that much taller)
    private const float BarHeight = 8f;
    private const float PanelPad = 8f;       // the panel's edge to the rows
    private const float HeadingHeight = 16f; // the level's name, above the first row
    private static readonly Color PanelColor = new Color(0.03f, 0.04f, 0.05f, 0.45f);
    private const float LockedAlpha = 0.45f;

    private const float IntroDuration = 4f;
    private const float ResultFadeTime = 0.4f;

    // The exit marker stays this far (as a fraction of the screen, measured
    // from its centre) inside the screen edges.
    private const float MarkerEdgeX = 0.44f;
    private const float MarkerEdgeY = 0.36f;
    private const float MarkerLift = 0.07f;  // how far above the exit the on-screen arrow hangs

    // Average pollution over the run -> which "path" the player walked.
    private const float RestorerBelow = 45f;
    private const float BalancerBelow = 70f;

    private static readonly Color TitleText = new Color(0.92f, 0.94f, 0.90f);
    private static readonly Color DimText = new Color(0.78f, 0.80f, 0.76f);
    private static readonly Color BarBg = new Color(0.14f, 0.15f, 0.14f, 0.95f);
    private static readonly Color BarFill = new Color(0.45f, 0.85f, 0.50f);
    private static readonly Color DoneFill = new Color(0.30f, 0.62f, 0.36f);
    private static readonly Color WinColor = new Color(0.55f, 0.95f, 0.60f);
    private static readonly Color LoseColor = new Color(1f, 0.45f, 0.40f);
    private static readonly Color DimOverlay = new Color(0.03f, 0.04f, 0.03f, 0.72f);
    private static readonly Color ExitColor = new Color(0.55f, 0.95f, 0.60f);

    private static Sprite arrowSprite;

    private enum RowState { Locked, Active, Done }

    private class MissionRow
    {
        public CanvasGroup group;
        public Image fill;
        public TMP_Text status;
        public string shownStatus;
        public RowState shownState = (RowState)(-1);
        public float reveal = 1f;      // 0 while its mission is hidden, rising to 1 when it shows
        public float alpha = 1f;       // what its state asks for
    }

    private LevelManager level;

    private MissionRow[] rows;
    private RectTransform trackerPanel;
    private int panelRows = -1;
    private float[] rowBottom;   // how far below the first row's top each row ends

    private TMP_Text introTitle;
    private TMP_Text introObjective;
    private float introTimer;
    private bool introRetitled;

    private RectTransform markerRoot;
    private RectTransform markerArrow;
    private TMP_Text markerText;
    private int shownMeters = -1;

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
        BuildMarker(hud.transform);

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
        UpdateMarker();

        if (level.Finished && resultFade < 1f)
        {
            resultFade = Mathf.Min(1f, resultFade + dt / ResultFadeTime);
            resultGroup.alpha = resultFade;
        }
    }

    private void UpdateTracker()
    {
        bool finished = level.Finished;
        LevelStats stats = finished ? level.FinalStats : level.CurrentStats;
        int active = finished ? level.FinalObjectiveIndex : level.ActiveObjectiveIndex;
        LevelObjective[] missions = level.Level.objectives;

        // The panel reaches down to the last mission that shows (a hidden one - the hand, before it comes - has no row yet).
        int showing = 0;
        for (int i = 0; i < rows.Length; i++)
            if (!missions[i].Hidden) showing = i + 1;
        if (trackerPanel != null && showing != panelRows)
        {
            panelRows = showing;
            float tall = HeadingHeight + PanelPad * 2f + (showing > 0 ? rowBottom[showing - 1] : 0f);
            trackerPanel.sizeDelta = new Vector2(TrackerWidth + PanelPad * 2f, tall);
        }

        for (int i = 0; i < rows.Length; i++)
        {
            MissionRow row = rows[i];

            RowState state = i < active ? RowState.Done : i > active ? RowState.Locked : RowState.Active;
            float progress = state == RowState.Done ? 1f : state == RowState.Locked ? 0f : missions[i].Progress(stats);
            string status = state == RowState.Done ? "DONE" : state == RowState.Locked ? "LOCKED" : missions[i].ProgressText(stats);

            row.fill.rectTransform.anchorMax = new Vector2(progress, 1f);

            // A hidden mission has no row; it comes up (fading in) the moment it stops being hidden.
            row.reveal = missions[i].Hidden ? 0f : Mathf.MoveTowards(row.reveal, 1f, Time.unscaledDeltaTime / 0.6f);
            row.group.alpha = row.alpha * row.reveal;

            if (status != row.shownStatus)
            {
                row.shownStatus = status;
                row.status.text = status;
            }

            if (state != row.shownState)
            {
                row.shownState = state;
                row.alpha = state == RowState.Locked ? LockedAlpha : 1f;
                row.fill.color = state == RowState.Done ? DoneFill : BarFill;
                row.status.color = state == RowState.Done ? WinColor : DimText;
            }
        }
    }

    private void UpdateIntro(float dt)
    {
        if (introTimer <= 0f) return;
        if (StageTitleCard.Showing) return;     // the level's title card is up: the missions follow it
        if (!introRetitled && StageTitleCard.Shown)
        {
            introRetitled = true;
            introTitle.text = "MISSION";          // the card has already given the level's name
        }

        introTimer -= dt;
        float fadeIn = Mathf.Clamp01((IntroDuration - introTimer) / 0.4f);
        float fadeOut = Mathf.Clamp01(introTimer / 1f);
        float alpha = Mathf.Min(fadeIn, fadeOut);

        introTitle.color = new Color(TitleText.r, TitleText.g, TitleText.b, alpha);
        introObjective.color = new Color(DimText.r, DimText.g, DimText.b, alpha);
    }

    /// Once the exit is open: a marker hanging over it while it is on screen,
    /// otherwise an arrow at the screen edge pointing the way. Both show how
    /// far it is.
    private void UpdateMarker()
    {
        LevelExit exit = level.Exit;
        bool show = exit != null && exit.IsOpen && !exit.PlayerEntered && !level.Finished;

        Camera cam = show ? Camera.main : null;
        show = cam != null;

        if (markerRoot.gameObject.activeSelf != show) markerRoot.gameObject.SetActive(show);
        if (!show) return;

        Vector3 viewport = cam.WorldToViewportPoint(exit.transform.position);
        Vector2 offset = new Vector2(viewport.x - 0.5f, viewport.y - 0.5f); // from the screen centre

        float angle;
        if (Mathf.Abs(offset.x) <= MarkerEdgeX && Mathf.Abs(offset.y) <= MarkerEdgeY)
        {
            // On screen: hang over the exit, pointing down at it.
            offset.y = Mathf.Min(offset.y + MarkerLift, MarkerEdgeY);
            angle = 180f;
        }
        else
        {
            // Off screen: sit on the screen edge, pointing toward the exit
            // (the arrow sprite points up, hence the -90).
            angle = Mathf.Atan2(offset.y * Screen.height, offset.x * Screen.width) * Mathf.Rad2Deg - 90f;
            float fit = Mathf.Min(MarkerEdgeX / Mathf.Max(0.0001f, Mathf.Abs(offset.x)),
                                  MarkerEdgeY / Mathf.Max(0.0001f, Mathf.Abs(offset.y)));
            offset *= fit;
        }

        Vector2 anchor = new Vector2(0.5f + offset.x, 0.5f + offset.y);
        markerRoot.anchorMin = anchor;
        markerRoot.anchorMax = anchor;
        markerRoot.anchoredPosition = Vector2.zero;
        markerArrow.localRotation = Quaternion.Euler(0f, 0f, angle);

        float bob = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 6f);
        markerArrow.localScale = new Vector3(bob, bob, 1f);

        int meters = Mathf.CeilToInt(Mathf.Max(0f, level.DistanceToExit()));
        if (meters != shownMeters)
        {
            shownMeters = meters;
            markerText.text = meters + " m";
        }
    }

    // ---------- result screen ----------

    private void OnEnded(LevelState state)
    {
        LevelStats stats = level.FinalStats;
        LevelObjective[] missions = level.Level.objectives;
        bool won = state == LevelState.Won;

        resultTitle.text = won ? "LEVEL COMPLETE" : "GAME OVER";
        resultTitle.color = won ? WinColor : LoseColor;

        // Won: everything that was asked. Lost: the mission the player was on.
        string goal;
        if (won)
        {
            var goals = new string[missions.Length];
            for (int i = 0; i < missions.Length; i++) goals[i] = missions[i].Describe();
            goal = string.Join("  +  ", goals);
        }
        else
        {
            LevelObjective failed = missions[Mathf.Min(level.FinalObjectiveIndex, missions.Length - 1)];
            goal = failed.Describe() + "   (" + failed.ProgressText(stats) + ")";
        }
        resultSub.text = level.Level.name + "  -  " + goal;
        if (!won && !string.IsNullOrEmpty(level.LossReason)) resultSub.text += "\n" + level.LossReason;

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
        if (MainMenu.Available) prompt += "          Press M for the main menu";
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
        LevelObjective[] missions = level.Level.objectives;
        rows = new MissionRow[missions.Length];

        // A see-through panel behind the missions (as tall as the rows that show), headed by the level's name.
        Image panel = HudBuilder.CreateImage("MissionPanel", parent, PanelColor);
        panel.sprite = FlatCardArt.Panel;
        panel.type = Image.Type.Sliced;
        panel.pixelsPerUnitMultiplier = 1.6f;
        panel.raycastTarget = false;
        trackerPanel = panel.rectTransform;
        HudBuilder.Pin(trackerPanel, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(TrackerPosition.x - PanelPad, TrackerPosition.y + HeadingHeight + PanelPad),
            new Vector2(TrackerWidth + PanelPad * 2f, HeadingHeight + PanelPad * 2f));
        TMP_Text heading = HudBuilder.CreateText("Level", panel.transform, 11f, TextAlignmentOptions.TopLeft, TitleText);
        heading.fontStyle = FontStyles.Bold;
        heading.enableWordWrapping = false;
        heading.overflowMode = TextOverflowModes.Ellipsis;
        heading.text = level.Level.name.ToUpper();
        HudBuilder.Stretch(heading.rectTransform, PanelPad, 0f, PanelPad, PanelPad - 2f);

        rowBottom = new float[missions.Length];
        float top = 0f;
        float titleWidth = TrackerWidth * 0.74f;
        for (int i = 0; i < missions.Length; i++)
        {
            var box = new GameObject("Mission" + (i + 1), typeof(RectTransform));
            box.transform.SetParent(parent, false);
            RectTransform boxRect = box.GetComponent<RectTransform>();

            var row = new MissionRow();
            row.group = box.AddComponent<CanvasGroup>();
            row.group.interactable = false;
            row.group.blocksRaycasts = false;

            // Its name: on as many lines as it needs (a long one goes on to the next line, never cut short).
            string goal = missions[i].Describe();
            TMP_Text title = HudBuilder.CreateText("Goal", box.transform, 11f, TextAlignmentOptions.TopLeft, TitleText);
            title.fontStyle = FontStyles.Bold;
            title.fontSize = 10f;
            title.enableWordWrapping = true;
            title.overflowMode = TextOverflowModes.Overflow;
            title.text = goal.ToUpper();   // (the level's name heads the panel)
            int lines = Mathf.Clamp(Mathf.CeilToInt(title.GetPreferredValues(title.text, titleWidth, 0f).y / TitleLine - 0.25f), 1, 4);
            float titleTall = lines * TitleLine;
            float tall = titleTall + 6f + BarHeight;

            HudBuilder.Pin(boxRect, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(TrackerPosition.x, TrackerPosition.y - top),
                new Vector2(TrackerWidth, tall));
            rowBottom[i] = top + tall;
            top += tall + (RowStep - RowHeight);

            RectTransform tr = title.rectTransform;
            tr.anchorMin = new Vector2(0f, 1f); tr.anchorMax = new Vector2(0.74f, 1f);
            tr.pivot = new Vector2(0f, 1f);
            tr.offsetMin = new Vector2(0f, -titleTall - 2f); tr.offsetMax = new Vector2(0f, 0f);

            row.status = HudBuilder.CreateText("Progress", box.transform, 10f, TextAlignmentOptions.TopRight, DimText);
            row.status.enableWordWrapping = false;
            RectTransform sr = row.status.rectTransform;
            sr.anchorMin = new Vector2(0.74f, 1f); sr.anchorMax = new Vector2(1f, 1f);
            sr.pivot = new Vector2(1f, 1f);
            sr.offsetMin = new Vector2(0f, -TitleLine - 2f); sr.offsetMax = new Vector2(0f, 0f);

            var back = HudBuilder.CreateImage("BarBack", box.transform, BarBg);
            RectTransform br = back.rectTransform;
            br.anchorMin = new Vector2(0f, 0f); br.anchorMax = new Vector2(1f, 0f);
            br.offsetMin = new Vector2(0f, 0f); br.offsetMax = new Vector2(0f, BarHeight);

            row.fill = HudBuilder.CreateImage("BarFill", back.transform, BarFill);
            HudBuilder.Stretch(row.fill.rectTransform, 0f, 0f, 0f, 0f);
            row.fill.rectTransform.anchorMax = new Vector2(0f, 1f);

            rows[i] = row;
        }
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

        // Every mission of the level, one per line, hanging below the title.
        LevelObjective[] missions = level.Level.objectives;
        var goals = new System.Collections.Generic.List<string>();
        for (int i = 0; i < missions.Length; i++)
            if (!missions[i].Hidden) goals.Add(missions[i].Describe());

        introObjective = HudBuilder.CreateText("IntroObjective", parent, 18f, TextAlignmentOptions.Top, Color.clear);
        introObjective.text = string.Join("\n", goals);
        HudBuilder.Pin(introObjective.rectTransform,
            new Vector2(0.5f, 0.74f), new Vector2(0.5f, 1f),
            new Vector2(0f, -28f), new Vector2(600f, 24f * missions.Length + 6f));
    }

    /// The pointer for the exit: an arrow with the distance under it. Hidden
    /// until the exit opens; UpdateMarker positions it.
    private void BuildMarker(Transform parent)
    {
        var root = new GameObject("ExitMarker", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        markerRoot = root.GetComponent<RectTransform>();
        markerRoot.pivot = new Vector2(0.5f, 0.5f);
        markerRoot.sizeDelta = new Vector2(40f, 40f);

        Image arrow = HudBuilder.CreateImage("Arrow", root.transform, ExitColor);
        arrow.sprite = GetArrowSprite();
        markerArrow = arrow.rectTransform;
        HudBuilder.Pin(markerArrow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(22f, 22f));

        markerText = HudBuilder.CreateText("Distance", root.transform, 13f, TextAlignmentOptions.Center, ExitColor);
        markerText.fontStyle = FontStyles.Bold;
        HudBuilder.Pin(markerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f),
            new Vector2(0f, -14f), new Vector2(80f, 18f));

        root.SetActive(false);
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

    /// A white triangle pointing up; the Image colour tints it.
    private static Sprite GetArrowSprite()
    {
        if (arrowSprite != null) return arrowSprite;

        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            // Row 0 is the bottom edge: the triangle is widest there and
            // narrows to a point at the top.
            float halfWidth = (1f - (y + 0.5f) / size) * size * 0.5f;
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - size * 0.5f);
                float a = Mathf.Clamp01(halfWidth - dx + 0.5f); // 1px soft edge
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();

        arrowSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        return arrowSprite;
    }
}
