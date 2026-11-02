using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The pollution meters as four test tubes built in the Editor. For each
/// tube you place the tube picture (inside its own empty slot) and,
/// optionally, a number and a "+8" text; this script adds the coloured
/// water behind the glass, raises and lowers it with the meter (the surface
/// keeps its shape), sends bubbles up through it, and flashes the water
/// when the meter is critical. While this is in the scene PollutionHUD
/// leaves out its old bar panel; the screen tint, banner and boss bar stay.
/// Animations use unscaled time, so they keep going on the level-up screen.
public class PollutionTubesUI : MonoBehaviour
{
    [System.Serializable]
    public class Tube
    {
        [Tooltip("The tube picture. The water is added next to it (same parent, just behind it) and follows it.")]
        public Image tube;
        [Tooltip("Optional: the meter's number.")]
        public TMP_Text value;
        [Tooltip("Optional: shows \"+8\" / \"-12\" and floats up when a skill or boss moves the meter.")]
        public TMP_Text delta;
    }

    [Tooltip("In this order: Air, Water, Waste, Soil.")]
    public Tube[] tubes = new Tube[PollutionManager.TypeCount];
    [Tooltip("TubeWater: a white water column (tinted per pollution). Its Sprite Border keeps the surface and the rounded bottom from stretching.")]
    public Sprite waterSprite;
    public Sprite bubbleSprite;

    [Header("Fit to the tube picture")]
    [Tooltip("The inside of the glass on the tube picture, as fractions of the picture: x, y from its bottom-left corner, then width and height.")]
    public Rect glassArea = new Rect(480f / 1254f, 1f - 1124f / 1254f, 294f / 1254f, (1124f - 465f) / 1254f);
    [Tooltip("How far below the top of the water picture the middle of its surface is, as a share of the water's width.")]
    public float surfaceDepth = 0.086f;

    [Header("Look")]
    [Range(0f, 1f)] public float waterAlpha = 0.9f;
    [Tooltip("Bubbles a second in a full tube (fewer as it empties, none when empty).")]
    public float bubblesPerSecond = 1.5f;
    [Tooltip("Bubble size range, as a share of the glass width.")]
    public Vector2 bubbleSize = new Vector2(0.14f, 0.26f);
    [Tooltip("How fast bubbles rise, in glass heights a second.")]
    public float bubbleRise = 0.35f;
    [Tooltip("How far bubbles sway sideways, as a share of the glass width.")]
    public float bubbleWobble = 0.06f;
    [Range(0f, 1f)] public float bubbleAlpha = 0.85f;
    public float deltaRise = 14f;
    public float deltaDuration = 1.4f;

    private static readonly Color DimText = new Color(0.78f, 0.80f, 0.76f);
    private static readonly Color WarnText = new Color(1f, 0.70f, 0.30f);
    private static readonly Color CriticalText = new Color(1f, 0.38f, 0.30f);
    private static readonly Color IncreaseText = new Color(1f, 0.45f, 0.40f);
    private static readonly Color DecreaseText = new Color(0.50f, 1f, 0.55f);

    private class Bubble
    {
        public RectTransform rt;
        public Image image;
        public float x, y, size, speed, phase, age, pop = -1f;
    }

    private class Live
    {
        public PollutionType type;
        public RectTransform area;   // same rect as the tube picture
        public RectTransform glass;  // the inside of the glass (masked)
        public Image water;
        public RectTransform bubbleLayer;
        public readonly List<Bubble> bubbles = new List<Bubble>();
        public readonly Stack<Bubble> spare = new Stack<Bubble>();
        public float shown;
        public int shownInt = -1;
        public float spawnTimer;
        public float deltaTimer;
        public Vector2 deltaHome;
        public Color deltaColor;
    }

    private Live[] live;
    private PollutionManager manager;

    /// The water's surface height in tube i's glass, 0 (bottom) to 1 (top);
    /// for tests.
    public float LevelOf(int i) => live != null && live[i] != null && live[i].glass.rect.height > 0f
        ? WaterLevelY(live[i]) / live[i].glass.rect.height : 0f;

    private void Start()
    {
        live = new Live[PollutionManager.TypeCount];
        for (int i = 0; i < live.Length && i < tubes.Length; i++)
        {
            Tube t = tubes[i];
            if (t == null || t.tube == null) continue;
            live[i] = Build((PollutionType)i, t);
        }
        Hook();
        for (int i = 0; i < live.Length; i++)
            if (live[i] != null && manager != null) live[i].shown = manager.Get(live[i].type);
    }

    private void OnDestroy()
    {
        if (manager != null) manager.Changed -= OnChanged;
    }

    /// Follows PollutionManager.Instance (a new one comes with each run).
    private void Hook()
    {
        if (manager == PollutionManager.Instance) return;
        if (manager != null) manager.Changed -= OnChanged;
        manager = PollutionManager.Instance;
        if (manager != null) manager.Changed += OnChanged;
    }

    private Live Build(PollutionType type, Tube t)
    {
        var l = new Live { type = type };
        RectTransform tubeRt = t.tube.rectTransform;
        t.tube.raycastTarget = false;

        // Water lives in a sibling placed just before the tube, so the glass,
        // its highlights and the wood are drawn over it.
        l.area = NewRect("Water_" + type, tubeRt.parent);
        l.area.SetSiblingIndex(tubeRt.GetSiblingIndex());
        l.area.gameObject.AddComponent<LayoutElement>().ignoreLayout = true; // follows the tube, even in a Layout Group
        CopyRect(tubeRt, l.area);

        l.glass = NewRect("Glass", l.area);
        l.glass.gameObject.AddComponent<RectMask2D>();

        l.water = NewRect("Water", l.glass).gameObject.AddComponent<Image>();
        l.water.raycastTarget = false;
        l.water.sprite = waterSprite;
        bool sliced = waterSprite != null && (waterSprite.border.y > 0f || waterSprite.border.w > 0f);
        l.water.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        RectTransform w = l.water.rectTransform;
        w.anchorMin = new Vector2(0f, 0f);
        w.anchorMax = new Vector2(1f, 0f);
        w.pivot = new Vector2(0.5f, 0f);

        l.bubbleLayer = NewRect("Bubbles", l.glass);
        l.bubbleLayer.anchorMin = Vector2.zero;
        l.bubbleLayer.anchorMax = Vector2.one;
        l.bubbleLayer.offsetMin = Vector2.zero;
        l.bubbleLayer.offsetMax = Vector2.zero;

        if (t.delta != null)
        {
            l.deltaHome = t.delta.rectTransform.anchoredPosition;
            t.delta.enabled = false;
        }
        return l;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }

    private static void CopyRect(RectTransform from, RectTransform to)
    {
        to.anchorMin = from.anchorMin;
        to.anchorMax = from.anchorMax;
        to.pivot = from.pivot;
        to.anchoredPosition = from.anchoredPosition;
        to.sizeDelta = from.sizeDelta;
        to.localScale = from.localScale;
    }

    private void OnChanged(PollutionType type, float delta)
    {
        int i = (int)type;
        if (Mathf.Abs(delta) < 0.5f || live == null || live[i] == null || i >= tubes.Length) return;
        TMP_Text text = tubes[i].delta;
        if (text == null) return;
        text.text = (delta > 0f ? "+" : "-") + Mathf.RoundToInt(Mathf.Abs(delta));
        live[i].deltaColor = delta > 0f ? IncreaseText : DecreaseText;
        live[i].deltaTimer = deltaDuration;
    }

    private void Update()
    {
        Hook();
        if (manager == null || live == null) return;

        float dt = Time.unscaledDeltaTime;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
        for (int i = 0; i < live.Length; i++)
        {
            Live l = live[i];
            if (l == null) continue;
            float actual = manager.Get(l.type);

            // Ease toward the real value so a skill pick visibly fills or drains.
            l.shown = Mathf.Lerp(l.shown, actual, 1f - Mathf.Exp(-10f * dt));
            if (Mathf.Abs(l.shown - actual) < 0.05f) l.shown = actual;

            FitGlass(l, tubes[i].tube);
            PlaceWater(l);

            bool critical = actual >= manager.CriticalLevel;
            bool warning = actual >= manager.WarningLevel;
            Color c = PollutionPalette.ColorOf(l.type);
            if (critical) c = Color.Lerp(c, Color.white, 0.4f * pulse);
            c.a = waterAlpha;
            l.water.color = c;

            UpdateBubbles(l, dt, c);

            TMP_Text value = tubes[i].value;
            if (value != null)
            {
                value.color = critical ? Color.Lerp(CriticalText, Color.white, 0.5f * pulse) : warning ? WarnText : DimText;
                int whole = Mathf.FloorToInt(actual);
                if (whole != l.shownInt) { l.shownInt = whole; value.text = whole.ToString(); }
            }

            UpdateDelta(l, tubes[i].delta, dt);
        }
    }

    /// Keeps the water rect on the tube (it may be moved or resized) and the
    /// glass on the inside of the drawn picture (Preserve Aspect shrinks it).
    private void FitGlass(Live l, Image tube)
    {
        CopyRect(tube.rectTransform, l.area);
        Rect r = tube.rectTransform.rect;
        float fx = 0f, fy = 0f, fw = 1f, fh = 1f;
        if (tube.preserveAspect && tube.sprite != null && r.width > 0f && r.height > 0f)
        {
            float aspect = tube.sprite.rect.width / tube.sprite.rect.height;
            if (r.width / r.height > aspect) { fw = r.height * aspect / r.width; fx = (1f - fw) * 0.5f; }
            else { fh = r.width / aspect / r.height; fy = (1f - fh) * 0.5f; }
        }
        l.glass.anchorMin = new Vector2(fx + glassArea.xMin * fw, fy + glassArea.yMin * fh);
        l.glass.anchorMax = new Vector2(fx + glassArea.xMax * fw, fy + glassArea.yMax * fh);
        l.glass.offsetMin = Vector2.zero;
        l.glass.offsetMax = Vector2.zero;
    }

    /// The middle of the water's surface: just below the glass when empty,
    /// at its top when full.
    private float WaterLevelY(Live l)
    {
        Rect g = l.glass.rect;
        float fill = Mathf.Clamp01(l.shown / PollutionManager.MaxValue);
        float depth = surfaceDepth * g.width;
        return Mathf.Lerp(-depth, g.height, fill);
    }

    private void PlaceWater(Live l)
    {
        Rect g = l.glass.rect;
        if (g.width <= 0f) return;
        float top = WaterLevelY(l) + surfaceDepth * g.width; // the back of the surface

        float bottomBorder = 0f, minHeight = 0f;
        if (waterSprite != null && l.water.type == Image.Type.Sliced)
        {
            // Scale the sprite so its width fits the glass; the surface and the
            // rounded bottom then keep their shape and only the middle stretches.
            float refPpu = l.water.canvas != null ? l.water.canvas.referencePixelsPerUnit : 100f;
            l.water.pixelsPerUnitMultiplier = waterSprite.rect.width / g.width * (refPpu / waterSprite.pixelsPerUnit);
            float units = g.width / waterSprite.rect.width;
            bottomBorder = waterSprite.border.y * units;
            minHeight = (waterSprite.border.y + waterSprite.border.w) * units + 0.5f;
        }
        // The rounded bottom hangs below the glass (out of sight); when there
        // is too little water for the whole picture it slides down instead of
        // squashing.
        float height = Mathf.Max(top + bottomBorder, minHeight);
        RectTransform w = l.water.rectTransform;
        w.sizeDelta = new Vector2(0f, height);
        w.anchoredPosition = new Vector2(0f, top - height);
        l.water.enabled = top > 0f;
    }

    private void UpdateBubbles(Live l, float dt, Color water)
    {
        Rect g = l.glass.rect;
        if (g.width <= 0f || g.height <= 0f) return;
        float level = WaterLevelY(l);
        float fill = Mathf.Clamp01(level / g.height);

        if (bubbleSprite != null && fill > 0.05f && bubblesPerSecond > 0f)
        {
            l.spawnTimer -= dt;
            if (l.spawnTimer <= 0f)
            {
                SpawnBubble(l, g);
                l.spawnTimer = Random.Range(0.5f, 1.5f) / (bubblesPerSecond * fill);
            }
        }

        Color tint = Color.Lerp(water, Color.white, 0.6f);
        for (int b = l.bubbles.Count - 1; b >= 0; b--)
        {
            Bubble bub = l.bubbles[b];
            bub.age += dt;
            bub.y += bub.speed * dt;
            // At the surface (or once the water has drained below it) it pops:
            // swells a little and fades.
            if (bub.pop < 0f && bub.y + bub.size * 0.5f >= level) bub.pop = 0f;
            float alpha = bubbleAlpha * Mathf.Clamp01(bub.age / 0.25f);
            float scale = 1f;
            if (bub.pop >= 0f)
            {
                bub.pop += dt;
                float t = bub.pop / 0.18f;
                if (t >= 1f) { Recycle(l, b); continue; }
                alpha *= 1f - t;
                scale = 1f + 0.35f * t;
            }
            float x = bub.x + Mathf.Sin(bub.age * 3f + bub.phase) * bubbleWobble * g.width;
            bub.rt.anchoredPosition = new Vector2(x, bub.y);
            bub.rt.sizeDelta = new Vector2(bub.size, bub.size) * scale;
            tint.a = alpha;
            bub.image.color = tint;
        }
    }

    private void SpawnBubble(Live l, Rect g)
    {
        Bubble b = l.spare.Count > 0 ? l.spare.Pop() : null;
        if (b == null)
        {
            b = new Bubble { rt = NewRect("Bubble", l.bubbleLayer) };
            b.image = b.rt.gameObject.AddComponent<Image>();
            b.image.raycastTarget = false;
            b.rt.anchorMin = Vector2.zero;
            b.rt.anchorMax = Vector2.zero;
            b.rt.pivot = new Vector2(0.5f, 0.5f);
        }
        b.image.sprite = bubbleSprite;
        b.rt.gameObject.SetActive(true);
        b.size = Random.Range(bubbleSize.x, bubbleSize.y) * g.width;
        float margin = b.size * 0.5f + bubbleWobble * g.width;
        b.x = margin < g.width - margin ? Random.Range(margin, g.width - margin) : g.width * 0.5f;
        b.y = b.size * 0.5f;
        b.speed = bubbleRise * g.height * Random.Range(0.8f, 1.2f);
        b.phase = Random.Range(0f, Mathf.PI * 2f);
        b.age = 0f;
        b.pop = -1f;
        l.bubbles.Add(b);
    }

    private static void Recycle(Live l, int index)
    {
        Bubble b = l.bubbles[index];
        l.bubbles.RemoveAt(index);
        b.rt.gameObject.SetActive(false);
        l.spare.Push(b);
    }

    private void UpdateDelta(Live l, TMP_Text text, float dt)
    {
        if (text == null) return;
        if (l.deltaTimer <= 0f)
        {
            if (text.enabled) text.enabled = false;
            return;
        }
        l.deltaTimer -= dt;
        if (l.deltaTimer <= 0f)
        {
            text.enabled = false;
            text.rectTransform.anchoredPosition = l.deltaHome;
            return;
        }
        float progress = 1f - Mathf.Clamp01(l.deltaTimer / deltaDuration);
        text.enabled = true;
        text.rectTransform.anchoredPosition = l.deltaHome + new Vector2(0f, deltaRise * progress);
        Color c = l.deltaColor;
        c.a = 1f - progress * progress;
        text.color = c;
    }
}
