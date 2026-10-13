using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// Everything the player sees of the pollution system, built entirely at
/// runtime (same approach as CodexUI) so there is nothing to wire up in the
/// Editor:
///
///  - Top-right panel: one bar per meter with its number, a tick at the
///    critical level, and a floating "+8" / "-12" whenever a skill pick or a
///    boss kill moves it.
///  - Screen tint: a vignette + faint haze coloured by whichever pollution
///    dominates, getting heavier as the average rises, plus red pulsing
///    edges as any meter nears critical.
///  - Banner: short messages ("AIR POLLUTION CRITICAL...").
///  - Boss bar: name + health while a pollution boss is alive.
///
/// Animations use unscaled time so they keep playing while the level-up
/// panel has Time.timeScale at 0 - which is exactly when the player is
/// deciding what a skill will cost them.
public class PollutionHUD : MonoBehaviour
{
    // ---------- layout (reference resolution 1280x720) ----------
    private const float PanelWidth = 250f;
    private const float PanelPadding = 8f;
    private const float HeaderHeight = 22f;
    private const float RowHeight = 24f;
    private const float LabelWidth = 54f;
    private const float ValueWidth = 36f;
    private static readonly Vector2 PanelMargin = new Vector2(20f, 20f);
    private const float BossBarTopOffset = 84f;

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

            RectTransform fillRt = fills[i].rectTransform;
            fillRt.anchorMax = new Vector2(Mathf.Clamp01(shown[i] / PollutionManager.MaxValue), 1f);

            bool critical = actual >= PollutionManager.CriticalLevel;
            bool warning = actual >= PollutionManager.WarningLevel;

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
        text.rectTransform.anchoredPosition = new Vector2(-6f, 14f * progress);
        Color c = text.color;
        c.a = 1f - progress * progress;
        text.color = c;
    }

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

        vignette.color = new Color(r, g, b, 0.6f * strength);
        haze.color = new Color(r, g, b, 0.16f * strength);

        float danger = Mathf.InverseLerp(PollutionManager.WarningLevel, PollutionManager.MaxValue, manager.Highest);
        float dangerPulse = 0.5f + 0.5f * Mathf.Sin(now * (2f + 4f * danger));
        dangerVignette.color = new Color(0.85f, 0.08f, 0.08f, danger * (0.12f + 0.28f * dangerPulse));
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
        EnemyChase boss = manager.ActiveBoss;
        bool show = manager.BossActive && boss != null;

        if (bossRoot.activeSelf != show) bossRoot.SetActive(show);
        if (!show)
        {
            bossNameSet = false;
            return;
        }

        PollutionType type = manager.ActiveBossType;
        if (!bossNameSet || type != shownBossType)
        {
            shownBossType = type;
            bossNameSet = true;
            bossName.text = type.ToString().ToUpper() + " POLLUTION BOSS";
            bossFill.color = PollutionPalette.ColorOf(type);
        }

        bossFill.rectTransform.anchorMax = new Vector2(boss.HpRatio, 1f);
    }

    // ---------- construction ----------

    /// Tint layers live on their own canvas BEHIND the rest of the UI
    /// (negative sorting order), so they colour the world without washing
    /// out the health bar, the level-up cards or the pollution panel itself.
    private void BuildAtmosphere()
    {
        Canvas canvas = CreateCanvas("PollutionAtmosphere", -50);

        haze = CreateFullscreenImage("Haze", canvas.transform, null);
        vignette = CreateFullscreenImage("Vignette", canvas.transform, GetVignetteSprite());
        dangerVignette = CreateFullscreenImage("DangerVignette", canvas.transform, GetVignetteSprite());

        haze.color = Color.clear;
        vignette.color = Color.clear;
        dangerVignette.color = Color.clear;
    }

    private void BuildHud()
    {
        Canvas canvas = CreateCanvas("PollutionHUD", 5);

        BuildPanel(canvas.transform);
        BuildBanner(canvas.transform);
        BuildBossBar(canvas.transform);
    }

    private void BuildPanel(Transform parent)
    {
        var panel = new GameObject("PollutionPanel", typeof(RectTransform));
        panel.transform.SetParent(parent, false);
        var panelRt = panel.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(1f, 1f);
        panelRt.anchorMax = new Vector2(1f, 1f);
        panelRt.pivot = new Vector2(1f, 1f);
        panelRt.anchoredPosition = new Vector2(-PanelMargin.x, -PanelMargin.y);
        panelRt.sizeDelta = new Vector2(PanelWidth,
            HeaderHeight + RowHeight * PollutionManager.TypeCount + PanelPadding);

        var bg = panel.AddComponent<Image>();
        bg.color = PanelBg;
        bg.raycastTarget = false;

        TMP_Text header = CreateText("Header", panel.transform, 12f, TextAlignmentOptions.Left, DimText);
        Stretch(header.rectTransform, PanelPadding, panelRt.sizeDelta.y - HeaderHeight, PanelPadding, 0f);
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
            rowRt.sizeDelta = new Vector2(-2f * PanelPadding, RowHeight - 4f);

            labels[i] = CreateText("Label", row.transform, 13f, TextAlignmentOptions.Left, DimText);
            Stretch(labels[i].rectTransform, 0f, 0f, rowWidth - LabelWidth, 0f);
            labels[i].text = type.ToString().ToUpper();

            var barBack = CreateImage("BarBack", row.transform, BarBg);
            Stretch(barBack.rectTransform, LabelWidth + 4f, 4f, ValueWidth + 2f, 4f);

            fills[i] = CreateImage("Fill", barBack.transform, PollutionPalette.ColorOf(type));
            Stretch(fills[i].rectTransform, 0f, 0f, 0f, 0f);
            fills[i].rectTransform.anchorMax = new Vector2(shown[i] / PollutionManager.MaxValue, 1f);

            // Thin tick where a boss gets summoned.
            var tick = CreateImage("CriticalTick", barBack.transform, new Color(1f, 1f, 1f, 0.6f));
            float critical01 = PollutionManager.CriticalLevel / PollutionManager.MaxValue;
            tick.rectTransform.anchorMin = new Vector2(critical01, 0f);
            tick.rectTransform.anchorMax = new Vector2(critical01, 1f);
            tick.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            tick.rectTransform.sizeDelta = new Vector2(2f, 0f);
            tick.rectTransform.anchoredPosition = Vector2.zero;

            valueTexts[i] = CreateText("Value", row.transform, 13f, TextAlignmentOptions.Right, DimText);
            Stretch(valueTexts[i].rectTransform, rowWidth - ValueWidth, 0f, 0f, 0f);

            // Floats up just outside the panel's left edge.
            deltaTexts[i] = CreateText("Delta", row.transform, 15f, TextAlignmentOptions.Right, IncreaseText);
            deltaTexts[i].fontStyle = FontStyles.Bold;
            RectTransform deltaRt = deltaTexts[i].rectTransform;
            deltaRt.anchorMin = new Vector2(0f, 0.5f);
            deltaRt.anchorMax = new Vector2(0f, 0.5f);
            deltaRt.pivot = new Vector2(1f, 0.5f);
            deltaRt.sizeDelta = new Vector2(70f, RowHeight);
            deltaRt.anchoredPosition = new Vector2(-6f, 0f);
            deltaTexts[i].enabled = false;
        }
    }

    private void BuildBanner(Transform parent)
    {
        bannerText = CreateText("Banner", parent, 30f, TextAlignmentOptions.Center, Color.clear);
        bannerText.fontStyle = FontStyles.Bold;
        RectTransform rt = bannerText.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(1000f, 50f);
        rt.anchoredPosition = new Vector2(0f, -150f);
    }

    private void BuildBossBar(Transform parent)
    {
        bossRoot = new GameObject("BossBar", typeof(RectTransform));
        bossRoot.transform.SetParent(parent, false);
        var rt = bossRoot.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(480f, 44f);
        rt.anchoredPosition = new Vector2(0f, -BossBarTopOffset);

        bossName = CreateText("BossName", bossRoot.transform, 16f, TextAlignmentOptions.Center, Color.white);
        bossName.fontStyle = FontStyles.Bold;
        RectTransform nameRt = bossName.rectTransform;
        nameRt.anchorMin = new Vector2(0f, 0.5f);
        nameRt.anchorMax = new Vector2(1f, 1f);
        nameRt.offsetMin = Vector2.zero;
        nameRt.offsetMax = Vector2.zero;

        var back = CreateImage("BossBarBack", bossRoot.transform, BarBg);
        RectTransform backRt = back.rectTransform;
        backRt.anchorMin = new Vector2(0f, 0f);
        backRt.anchorMax = new Vector2(1f, 0.42f);
        backRt.offsetMin = Vector2.zero;
        backRt.offsetMax = Vector2.zero;

        bossFill = CreateImage("BossBarFill", back.transform, Color.white);
        Stretch(bossFill.rectTransform, 0f, 0f, 0f, 0f);

        bossRoot.SetActive(false);
    }

    // ---------- small UI helpers ----------

    private Canvas CreateCanvas(string canvasName, int sortingOrder)
    {
        var go = new GameObject(canvasName);
        go.transform.SetParent(transform, false);

        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);

        // No GraphicRaycaster on purpose: this HUD never takes clicks.
        return canvas;
    }

    private static Image CreateFullscreenImage(string imageName, Transform parent, Sprite sprite)
    {
        Image img = CreateImage(imageName, parent, Color.white);
        img.sprite = sprite;
        Stretch(img.rectTransform, 0f, 0f, 0f, 0f);
        return img;
    }

    private static Image CreateImage(string imageName, Transform parent, Color color)
    {
        var go = new GameObject(imageName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text CreateText(string textName, Transform parent, float size,
                                       TextAlignmentOptions align, Color color)
    {
        var go = new GameObject(textName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.alignment = align;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    /// Fills the parent, inset by the given pixel margins.
    private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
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
