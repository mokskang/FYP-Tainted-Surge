using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// The skill card under the mouse gets light running along its frame: two
/// streaks set off from the middle of its left and right edges, run up
/// them, round the top corners and meet at the middle of the top edge,
/// where they flare - again and again while the mouse stays. The light is
/// the colour of the card's own line (its category). Only the card (or the
/// half of a pair card) the mouse is on has it. Runs on real time, since
/// the game is paused while the cards are up. SkillUpgradeUI adds it.
public class CardEdgeGlow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Tooltip("Seconds a streak takes from the middle of a side to the middle of the top.")]
    public float runTime = 0.85f;
    [Tooltip("Seconds between one run ending and the next setting off.")]
    public float pause = 0.2f;
    [Tooltip("How many dots of light make up a streak, how far apart they are, and how big the leading one is.")]
    public int dots = 16;
    public float spacing = 6f;
    public float headSize = 22f;
    [Range(0f, 1f)] public float brightness = 0.95f;
    [Tooltip("The frame's corner radius (the flat card's is 14).")]
    public float corner = 14f;

    private RectTransform rect, holder;
    private Image[] left, right;
    private Image flare;
    private bool over;
    private float shown, clock;

    public void OnPointerEnter(PointerEventData e) { over = true; clock = 0f; }
    public void OnPointerExit(PointerEventData e) { over = false; }

    private void OnDisable()
    {
        over = false;
        shown = 0f;
        if (holder != null) holder.gameObject.SetActive(false);
    }

    private void Build()
    {
        rect = (RectTransform)transform;
        var go = new GameObject("EdgeGlow", typeof(RectTransform));
        holder = (RectTransform)go.transform;
        holder.SetParent(rect, false);
        holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0.5f);
        holder.sizeDelta = Vector2.zero;
        go.AddComponent<LayoutElement>().ignoreLayout = true;   // not laid out with the card's own parts

        left = new Image[dots];
        right = new Image[dots];
        for (int i = 0; i < dots; i++)
        {
            left[i] = Dot("L" + i);
            right[i] = Dot("R" + i);
        }
        flare = Dot("Flare");
    }

    private Image Dot(string name)
    {
        Image img = HudBuilder.CreateImage(name, holder, Color.clear);
        img.sprite = FlatCardArt.Glow;
        img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        return img;
    }

    private void Update()
    {
        if (!over && shown <= 0f) return;
        if (holder == null) Build();

        float dt = Time.unscaledDeltaTime;
        shown = Mathf.MoveTowards(shown, over ? 1f : 0f, dt * 6f);
        if (shown <= 0f) { holder.gameObject.SetActive(false); return; }
        if (!holder.gameObject.activeSelf) holder.gameObject.SetActive(true);
        holder.SetAsLastSibling();
        clock += dt;

        // The card's line gives the colour.
        Color color = Color.white;
        Transform line = rect.Find("FlatBorder");
        var lineImage = line != null ? line.GetComponent<Image>() : null;
        if (lineImage != null) color = lineImage.color;
        color = Color.Lerp(color, Color.white, 0.35f);

        // One side's way: up the edge, round the corner, along the top to the middle.
        Rect r = rect.rect;
        float halfW = r.width * 0.5f, halfH = r.height * 0.5f;
        float c = Mathf.Min(corner, Mathf.Min(halfW, halfH));
        float up = halfH - c, bend = Mathf.PI * 0.5f * c, across = halfW - c;
        float length = up + bend + across;
        Vector2 middle = Vector2.zero;   // the holder sits at the card's middle

        float tail = dots * spacing;
        float cycle = runTime * (1f + tail / length) + pause;
        float t = clock % cycle;
        float head = t / runTime * length;   // runs on past the end so the tail follows it in

        for (int i = 0; i < dots; i++)
        {
            float s = head - i * spacing;
            bool on = s >= 0f && s <= length;
            float fade = 1f - (float)i / dots;
            float a = on ? brightness * shown * fade * fade : 0f;
            float size = Mathf.Lerp(headSize * 0.3f, headSize, fade);
            Vector2 p = on ? Along(s, up, bend, c, halfW, halfH) : Vector2.zero;
            Place(right[i], middle + p, size, color, a);
            Place(left[i], middle + new Vector2(-p.x, p.y), size, color, a);
        }

        // Where the two meet: a flare as the heads arrive, dying as the tails follow.
        float arrive = (head - length) / Mathf.Max(1f, tail);
        float burst = arrive < 0f ? 0f : Mathf.Clamp01(1f - arrive);
        Place(flare, middle + new Vector2(0f, halfH), headSize * (1.6f + 1.4f * (1f - burst)), Color.Lerp(color, Color.white, 0.5f), brightness * shown * burst * burst);
    }

    /// The point 's' along the right-hand way, measured from the card's middle.
    private static Vector2 Along(float s, float up, float bend, float c, float halfW, float halfH)
    {
        if (s <= up) return new Vector2(halfW, s);
        s -= up;
        if (s <= bend)
        {
            float a = s / Mathf.Max(0.0001f, c);   // 0 = pointing right, quarter turn = pointing up
            return new Vector2(halfW - c + Mathf.Cos(a) * c, halfH - c + Mathf.Sin(a) * c);
        }
        s -= bend;
        return new Vector2(halfW - c - s, halfH);
    }

    private static void Place(Image img, Vector2 at, float size, Color color, float alpha)
    {
        bool seen = alpha > 0.003f;
        if (img.enabled != seen) img.enabled = seen;
        if (!seen) return;
        img.rectTransform.anchoredPosition = at;
        img.rectTransform.sizeDelta = new Vector2(size, size);
        color.a = alpha;
        img.color = color;
    }
}
