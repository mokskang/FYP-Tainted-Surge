using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// Everything the player sees of the pollution system, built entirely at
/// runtime (same approach as CodexUI) so there is nothing to wire up in the
/// Editor:
///
///  - Top-right panel: one bar per meter with its number, a tick where the
///    warning starts (and one at the boss level when that is below 100), and
///    a floating "+8" / "-12" whenever a skill pick or a boss kill moves it.
///  - Screen tint: a vignette + faint haze coloured by whichever pollution
///    dominates, getting heavier as the average rises, plus red pulsing
///    edges as any meter nears critical.
///  - Banner: short messages ("AIR POLLUTION CRITICAL...").
///  - Boss bar: name + health while a pollution boss is alive.
///
/// Sizes are in the same 800x600 canvas units as the Editor-built HUD (see
/// HudBuilder). Animations use unscaled time so they keep playing while the
/// level-up panel has Time.timeScale at 0 - which is exactly when the player
/// is deciding what a skill will cost them.
public class PollutionHUD : MonoBehaviour
{
    // ---------- layout ----------
    private const float PanelWidth = 190f;
    private const float PanelPadding = 6f;
    private const float HeaderHeight = 16f;
    private const float RowHeight = 19f;     // spacing between rows
    private const float RowBodyHeight = 17f; // the row's own height
    private const float LabelWidth = 42f;
    private const float ValueWidth = 26f;
    private const float BarInset = 4f;       // gap above / below the bar inside its row
    private static readonly Vector2 PanelMargin = new Vector2(20f, 20f);

    private const float BossBarWidth = 320f;
    private const float BossBarHeight = 34f;
    private const float BossBarTop = 76f;    // clears the timer at the top centre
    private const float BannerTop = 118f;

    private const float DeltaDuration = 1.4f;
    private const float BannerDuration = 3.5f;

    // ---------- colours ----------
    private static readonly Color PanelBg = new Color(0.06f, 0.07f, 0.06f, 0.78f);
    private static readonly Color BarBg = new Color(0.14f, 0.15f, 0.14f, 0.95f);
    private static readonly Color DimText = new Color(0.78f, 0.80f, 0.76f);
    private static readonly Color WarnText = new Color(1f, 0.70f, 0.30f);
    private static readonly Color CriticalText = new Color(1f, 0.38f, 0.30f);
    private static readonly Color IncreaseText = new Color(1f, 0.45f, 0.40f);
    private static readonly Color DecreaseText = new Color(0.50f, 1f, 0.55f);

    private static Sprite vignetteSprite;

    private PollutionManager manager;

    private readonly float[] shown = new float[PollutionManager.TypeCount];
    private readonly int[] shownInt = new int[PollutionManager.TypeCount];
    private readonly float[] jumpAt = new float[PollutionManager.TypeCount];   // FourthWall: when each bar next jumps
    private readonly Image[] fills = new Image[PollutionManager.TypeCount];
    private readonly TMP_Text[] labels = new TMP_Text[PollutionManager.TypeCount];
    private readonly TMP_Text[] valueTexts = new TMP_Text[PollutionManager.TypeCount];
    private readonly TMP_Text[] deltaTexts = new TMP_Text[PollutionManager.TypeCount];
    private readonly float[] deltaTimers = new float[PollutionManager.TypeCount];

    private Image haze;
    private Image vignette;
    private Image dangerVignette;

    private TMP_Text bannerText;
    private Color bannerColor = Color.white;
    private float bannerTimer;

    private GameObject bossRoot;
    private TMP_Text bossName;
    private Image bossFill;
    private PollutionType shownBossType;
    private bool bossNameSet;
    private Image bossGhost, bossFrame;
    private bool shownHand;
    private float bossLost, bossLostFrom, bossLostHold, bossShown;

    public void Init(PollutionManager owner)
    {
        manager = owner;

        for (int i = 0; i < PollutionManager.TypeCount; i++)
        {
            shown[i] = manager.Get((PollutionType)i);
            shownInt[i] = -1;
        }

        BuildAtmosphere();
        BuildHud();

        manager.Changed += OnChanged;
        manager.Announced += OnAnnounced;
    }

    private void OnDestroy()
    {
        if (manager == null) return;
        manager.Changed -= OnChanged;
        manager.Announced -= OnAnnounced;
    }

    // ---------- events ----------

    private void OnChanged(PollutionType type, float delta)
    {
        if (Mathf.Abs(delta) < 0.5f) return;

        int i = (int)type;
        if (deltaTexts[i] == null) return; // the tubes show their own
        deltaTexts[i].text = (delta > 0f ? "+" : "-") + Mathf.RoundToInt(Mathf.Abs(delta));
        deltaTexts[i].color = delta > 0f ? IncreaseText : DecreaseText;
        deltaTimers[i] = DeltaDuration;
    }

    private void OnAnnounced(string message, Color color)
    {
        bannerText.text = message;
        bannerColor = color;
        bannerTimer = BannerDuration;
    }

    // ---------- per-frame ----------

    private void Update()
    {
        if (manager == null) return;

        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;
        float pulse = 0.5f + 0.5f * Mathf.Sin(now * 8f);

        for (int i = 0; i < PollutionManager.TypeCount; i++)
        {
            float actual = manager.Get((PollutionType)i);

            // Ease toward the real value so a skill pick visibly slides the bar.
            shown[i] = Mathf.Lerp(shown[i], actual, 1f - Mathf.Exp(-10f * dt));
            if (Mathf.Abs(shown[i] - actual) < 0.05f) shown[i] = actual;
            if (fills[i] == null) continue; // no bar panel: the tubes show the meters

            // JIM's fight: the bar loses its colour and jumps about at random (FourthWall).
            if (FourthWall.HandFight)
            {
                if (now >= jumpAt[i])
                {
                    jumpAt[i] = now + Random.Range(0.05f, 0.3f);
                    shown[i] = Random.Range(0f, PollutionManager.MaxValue);
                    valueTexts[i].text = Mathf.FloorToInt(shown[i]).ToString();
                    shownInt[i] = -1;
                }
                fills[i].rectTransform.anchorMax = new Vector2(Mathf.Clamp01(shown[i] / PollutionManager.MaxValue), 1f);
                fills[i].color = FourthWall.Grey(PollutionPalette.ColorOf((PollutionType)i));
                labels[i].color = valueTexts[i].color = DimText;
                continue;
            }

            RectTransform fillRt = fills[i].rectTransform;
            fillRt.anchorMax = new Vector2(Mathf.Clamp01(shown[i] / PollutionManager.MaxValue), 1f);

            bool critical = actual >= manager.CriticalLevel;
            bool warning = actual >= manager.WarningLevel;

            Color barColor = PollutionPalette.ColorOf((PollutionType)i);
            fills[i].color = critical ? Color.Lerp(barColor, Color.white, 0.4f * pulse) : barColor;

            Color textColor = critical ? Color.Lerp(CriticalText, Color.white, 0.5f * pulse)
                            : warning ? WarnText
                            : DimText;
            labels[i].color = textColor;
            valueTexts[i].color = textColor;

            int whole = Mathf.FloorToInt(actual);
            if (whole != shownInt[i])
            {
                shownInt[i] = whole;
                valueTexts[i].text = whole.ToString();
            }

            UpdateDelta(i, dt);
        }

        UpdateAtmosphere(now);
        UpdateBanner(dt);
        UpdateBossBar();
    }

    private void UpdateDelta(int i, float dt)
    {
        TMP_Text text = deltaTexts[i];
        if (deltaTimers[i] <= 0f)
        {
            if (text.enabled) text.enabled = false;
            return;
        }

        deltaTimers[i] -= dt;
        float progress = 1f - Mathf.Clamp01(deltaTimers[i] / DeltaDuration);

        text.enabled = true;
        text.rectTransform.anchoredPosition = new Vector2(-5f, 11f * progress);
        Color c = text.color;
        c.a = 1f - progress * progress;
        text.color = c;
    }

    // How strong the screen tint gets (alpha at its heaviest): the coloured
    // edges and the haze over the whole view, and the red warning pulse.
    private const float TintEdges = 0.35f;   // was 0.6
    private const float TintHaze = 0.08f;    // was 0.16
    private const float DangerBase = 0.06f;  // was 0.12
    private const float DangerPulse = 0.12f; // was 0.28

    private void UpdateAtmosphere(float now)
    {
        // Mix the four colours, weighting each by its meter squared so the
        // dominant pollution clearly "wins" the tint.
        float r = 0f, g = 0f, b = 0f, weightSum = 0.0001f, shownSum = 0f;
        for (int i = 0; i < PollutionManager.TypeCount; i++)
        {
            float level = shown[i] / PollutionManager.MaxValue;
            float weight = level * level + 0.0001f;
            Color c = PollutionPalette.ColorOf((PollutionType)i);
            r += c.r * weight;
            g += c.g * weight;
            b += c.b * weight;
            weightSum += weight;
            shownSum += shown[i];
        }
        r /= weightSum;
        g /= weightSum;
        b /= weightSum;

        // Barely visible at the starting levels, heavy by the time the
        // average is near the top.
        float average01 = shownSum / (PollutionManager.TypeCount * PollutionManager.MaxValue);
        float strength = Mathf.InverseLerp(0.15f, 0.9f, average01);

        vignette.color = new Color(r, g, b, TintEdges * strength);
        haze.color = new Color(r, g, b, TintHaze * strength);

        // Red edges pulse once a meter passes its warning line - kept soft
        // (and slower) so they warn without taking over the screen.
        float danger = Mathf.InverseLerp(manager.WarningLevel, PollutionManager.MaxValue, manager.Highest);
        float dangerPulse = 0.5f + 0.5f * Mathf.Sin(now * (1.5f + 2.5f * danger));
        dangerVignette.color = new Color(0.85f, 0.08f, 0.08f, danger * (DangerBase + DangerPulse * dangerPulse));
    }

    private void UpdateBanner(float dt)
    {
        if (bannerTimer <= 0f)
        {
            if (bannerText.color.a > 0f) bannerText.color = new Color(bannerColor.r, bannerColor.g, bannerColor.b, 0f);
            return;
        }

        bannerTimer -= dt;
        float fadeIn = Mathf.Clamp01((BannerDuration - bannerTimer) / 0.25f);
        float fadeOut = Mathf.Clamp01(bannerTimer / 0.8f);
        bannerText.color = new Color(bannerColor.r, bannerColor.g, bannerColor.b, Mathf.Min(fadeIn, fadeOut));
    }

    private void UpdateBossBar()
    {
        // The pollution boss in the field, or else the hand.
        EnemyChase boss = manager.ActiveBoss;
        bool pollutionBoss = manager.BossActive && boss != null;
        HandBoss hand = pollutionBoss ? null : HandBoss.Instance;
        bool handUp = hand != null && !HandBoss.Defeated && hand.InFight;
        float ratio = pollutionBoss ? boss.HpRatio : handUp ? hand.HpRatio : 0f;

        // It waits for the boss's entrance to finish.
        bool show = (pollutionBoss || handUp) && !BossIntro.Playing;
        if (bossRoot.activeSelf != show) bossRoot.SetActive(show);
        if (!show)
        {
            bossNameSet = false;
            return;
        }

        PollutionType type = manager.ActiveBossType;
        if (!bossNameSet || type != shownBossType || handUp != shownHand)
        {
            shownBossType = type;
            shownHand = handUp;
            bossNameSet = true;
            Color color = handUp ? HandBoss.EnergyColor : PollutionPalette.ColorOf(type);
            bossName.text = handUp ? HandBoss.BossName : BossIntro.NameOf(type);
            bossName.color = Color.Lerp(color, Color.white, 0.45f);
            bossFill.color = color;
            bossFrame.color = new Color(color.r, color.g, color.b, 0.9f);
            bossLost = ratio;
            bossShown = 0f;
        }

        // The bar fills up as it arrives; after that the health just lost
        // lingers in white for a moment before draining away.
        float dt = Time.unscaledDeltaTime;
        bossShown = Mathf.MoveTowards(bossShown, 1f, dt / 0.6f);
        if (ratio > bossLost) bossLost = ratio;
        if (ratio < bossLostFrom) bossLostHold = 0.35f;
        bossLostFrom = ratio;
        if (bossLostHold > 0f) bossLostHold -= dt;
        else bossLost = Mathf.MoveTowards(bossLost, ratio, dt * 0.6f);

        bossFill.rectTransform.anchorMax = new Vector2(ratio * bossShown, 1f);
        bossGhost.rectTransform.anchorMax = new Vector2(bossLost * bossShown, 1f);
    }

    // ---------- construction ----------

    /// Tint layers live on their own canvas BEHIND the rest of the UI
    /// (negative sorting order), so they colour the world without washing
    /// out the health bar, the level-up cards or the pollution panel itself.
    private void BuildAtmosphere()
    {
        Canvas canvas = HudBuilder.CreateCanvas(transform, "PollutionAtmosphere", -50);

        haze = HudBuilder.CreateFullscreenImage("Haze", canvas.transform, Color.clear, null);
        vignette = HudBuilder.CreateFullscreenImage("Vignette", canvas.transform, Color.clear, GetVignetteSprite());
        dangerVignette = HudBuilder.CreateFullscreenImage("DangerVignette", canvas.transform, Color.clear, GetVignetteSprite());
    }

    private void BuildHud()
    {
        Canvas canvas = HudBuilder.CreateCanvas(transform, "PollutionHUD", 5);

        // Test tubes built in the Editor take the place of the bar panel.
        if (FindObjectOfType<PollutionTubesUI>() == null) BuildPanel(canvas.transform);
        BuildBanner(canvas.transform);
        BuildBossBar(canvas.transform);
    }

    private void BuildPanel(Transform parent)
    {
        float panelHeight = HeaderHeight + RowHeight * PollutionManager.TypeCount + PanelPadding;

        var panel = new GameObject("PollutionPanel", typeof(RectTransform));
        panel.transform.SetParent(parent, false);
        HudBuilder.Pin(panel.GetComponent<RectTransform>(),
            new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-PanelMargin.x, -PanelMargin.y),
            new Vector2(PanelWidth, panelHeight));

        var bg = panel.AddComponent<Image>();
        bg.color = PanelBg;
        bg.raycastTarget = false;

        TMP_Text header = HudBuilder.CreateText("Header", panel.transform, 9f, TextAlignmentOptions.Left, DimText);
        HudBuilder.Stretch(header.rectTransform, PanelPadding, panelHeight - HeaderHeight, PanelPadding, 0f);
        header.text = "POLLUTION";
        header.fontStyle = FontStyles.Bold;

        float rowWidth = PanelWidth - 2f * PanelPadding;

        for (int i = 0; i < PollutionManager.TypeCount; i++)
        {
            var type = (PollutionType)i;

            var row = new GameObject("Row_" + type, typeof(RectTransform));
            row.transform.SetParent(panel.transform, false);
            var rowRt = row.GetComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0f, 1f);
            rowRt.anchorMax = new Vector2(1f, 1f);
            rowRt.pivot = new Vector2(0.5f, 1f);
            rowRt.anchoredPosition = new Vector2(0f, -(HeaderHeight + i * RowHeight));
            rowRt.sizeDelta = new Vector2(-2f * PanelPadding, RowBodyHeight);

            labels[i] = HudBuilder.CreateText("Label", row.transform, 10f, TextAlignmentOptions.Left, DimText);
            HudBuilder.Stretch(labels[i].rectTransform, 0f, 0f, rowWidth - LabelWidth, 0f);
            labels[i].text = type.ToString().ToUpper();

            var barBack = HudBuilder.CreateImage("BarBack", row.transform, BarBg);
            HudBuilder.Stretch(barBack.rectTransform, LabelWidth + 3f, BarInset, ValueWidth + 2f, BarInset);

            fills[i] = HudBuilder.CreateImage("Fill", barBack.transform, PollutionPalette.ColorOf(type));
            HudBuilder.Stretch(fills[i].rectTransform, 0f, 0f, 0f, 0f);
            fills[i].rectTransform.anchorMax = new Vector2(shown[i] / PollutionManager.MaxValue, 1f);

            // Thin ticks: a faint one where the warning starts and, when a
            // boss comes before the meter is full, a brighter one there.
            CreateTick(barBack.transform, "WarningTick", manager.WarningLevel, 0.35f);
            if (manager.CriticalLevel < PollutionManager.MaxValue - 0.5f)
                CreateTick(barBack.transform, "CriticalTick", manager.CriticalLevel, 0.7f);

            valueTexts[i] = HudBuilder.CreateText("Value", row.transform, 10f, TextAlignmentOptions.Right, DimText);
            HudBuilder.Stretch(valueTexts[i].rectTransform, rowWidth - ValueWidth, 0f, 0f, 0f);

            // Floats up just outside the panel's left edge.
            deltaTexts[i] = HudBuilder.CreateText("Delta", row.transform, 12f, TextAlignmentOptions.Right, IncreaseText);
            deltaTexts[i].fontStyle = FontStyles.Bold;
            HudBuilder.Pin(deltaTexts[i].rectTransform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-5f, 0f), new Vector2(56f, RowBodyHeight));
            deltaTexts[i].enabled = false;
        }
    }

    private static void CreateTick(Transform bar, string tickName, float level, float alpha)
    {
        var tick = HudBuilder.CreateImage(tickName, bar, new Color(1f, 1f, 1f, alpha));
        float at = Mathf.Clamp01(level / PollutionManager.MaxValue);
        tick.rectTransform.anchorMin = new Vector2(at, 0f);
        tick.rectTransform.anchorMax = new Vector2(at, 1f);
        tick.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        tick.rectTransform.sizeDelta = new Vector2(1.5f, 0f);
        tick.rectTransform.anchoredPosition = Vector2.zero;
    }

    private void BuildBanner(Transform parent)
    {
        bannerText = HudBuilder.CreateText("Banner", parent, 24f, TextAlignmentOptions.Center, Color.clear);
        bannerText.fontStyle = FontStyles.Bold;
        HudBuilder.Pin(bannerText.rectTransform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -BannerTop), new Vector2(780f, 40f));
    }

    private void BuildBossBar(Transform parent)
    {
        bossRoot = new GameObject("BossBar", typeof(RectTransform));
        bossRoot.transform.SetParent(parent, false);
        HudBuilder.Pin(bossRoot.GetComponent<RectTransform>(),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -BossBarTop), new Vector2(BossBarWidth, BossBarHeight));

        bossName = HudBuilder.CreateText("BossName", bossRoot.transform, 14f, TextAlignmentOptions.Center, Color.white);
        bossName.fontStyle = FontStyles.Bold;
        bossName.characterSpacing = 6f;
        HudBuilder.StretchFraction(bossName.rectTransform, 0f, 0.5f, 1f, 1f);

        // A thin line of the boss's colour round the bar.
        bossFrame = HudBuilder.CreateImage("BossBarFrame", bossRoot.transform, Color.white);
        HudBuilder.StretchFraction(bossFrame.rectTransform, 0f, 0f, 1f, 0.4f);
        bossFrame.rectTransform.offsetMin = new Vector2(-2f, -2f);
        bossFrame.rectTransform.offsetMax = new Vector2(2f, 2f);

        var back = HudBuilder.CreateImage("BossBarBack", bossRoot.transform, BarBg);
        HudBuilder.StretchFraction(back.rectTransform, 0f, 0f, 1f, 0.4f);

        // The health just lost (white), under the health left.
        bossGhost = HudBuilder.CreateImage("BossBarLost", back.transform, new Color(1f, 1f, 1f, 0.85f));
        HudBuilder.Stretch(bossGhost.rectTransform, 0f, 0f, 0f, 0f);

        bossFill = HudBuilder.CreateImage("BossBarFill", back.transform, Color.white);
        HudBuilder.Stretch(bossFill.rectTransform, 0f, 0f, 0f, 0f);

        bossRoot.SetActive(false);
    }

    /// White square, transparent in the middle and opaque in the corners; the
    /// Image colour decides the actual tint.
    private static Sprite GetVignetteSprite()
    {
        if (vignetteSprite != null) return vignetteSprite;

        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(nx * nx + ny * ny) / 1.4142f; // 0 centre -> 1 corner
                float t = Mathf.Clamp01((d - 0.35f) / (1f - 0.35f));
                float a = t * t * (3f - 2f * t);                    // smoothstep
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();

        vignetteSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        return vignetteSprite;
    }
}
