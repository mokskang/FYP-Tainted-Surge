using System.Collections.Generic;
using UnityEngine;

/// Where the mission's next goal lies: every few seconds, while the nearest of them is off the screen, a yellow
/// arrow at the screen's edge on the side it lies on pushes out toward it a few times and goes again - where to
/// head, without a line to follow. The goals are:
///   the way out, once it is open (Level 1's manhole)
///   every pollution source still standing (Level 3)
///   every altar that can be repaired (Level 2; Level 3 once its sources are gone)
/// Not in the level of waves. Made for every level by SystemsBootstrap.
public class ObjectivePointer : MonoBehaviour
{
    public Color color = new Color(1f, 0.82f, 0.1f);

    [Header("The arrow at the screen's edge")]
    [Tooltip("It shows once every this many seconds (0 = never)...")]
    public float edgeEvery = 8f;
    [Tooltip("...for this long each time.")]
    public float edgeSeconds = 2.6f;
    [Tooltip("Its length, and how far in from the screen's edge it stays, in the HUD's units (the screen is 800 of them wide).")]
    public float edgeSize = 38f;
    public float edgeMargin = 52f;
    [Tooltip("How far it pushes out toward the goal and back, and how many times a second.")]
    public float edgePush = 22f;
    public float edgePushes = 1.6f;

    private readonly List<Transform> wanted = new List<Transform>();
    private float look;

    public static void EnsureExists()
    {
        if (FindObjectOfType<ObjectivePointer>() != null) return;
        new GameObject("ObjectivePointer").AddComponent<ObjectivePointer>();
    }

    /// Everything the mission wants dealt with right now.
    private void Collect()
    {
        wanted.Clear();
        var level = LevelManager.Instance;
        if (EndingSequence.Active) return;   // no arrows in the ending's flights
        if (level == null || level.Finished || WaveDirector.Instance != null) return;

        if (level.Exit != null && level.Exit.IsOpen)
        {
            if (!level.Exit.PlayerEntered) wanted.Add(level.Exit.transform);
            return;
        }
        foreach (PollutionSource source in PollutionSource.All)
            if (source != null) wanted.Add(source.transform);
        if (wanted.Count > 0) return;
        foreach (Altar altar in Altar.All)
            if (altar != null && !altar.decorative && !altar.locked && !altar.IsRepaired) wanted.Add(altar.transform);
    }

    private Canvas edgeCanvas;
    private RectTransform edgeArrow;
    private UnityEngine.UI.Image edgeImage;
    private Transform player;
    private float edgeClock;

    /// The arrow at the screen's edge: shown for a moment every 'edgeEvery' seconds while the nearest goal is out of sight.
    private void EdgeArrow()
    {
        Camera cam = Camera.main;
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        Transform goal = null;
        if (edgeEvery > 0f && cam != null && player != null && Time.timeScale > 0f && !EndingSequence.Active)
        {
            float best = float.MaxValue;
            foreach (Transform t in wanted)
            {
                if (t == null) continue;
                float d = (t.position - player.position).sqrMagnitude;
                if (d < best) { best = d; goal = t; }
            }
        }

        float shown = 0f;
        Vector2 way = Vector2.right;
        if (goal != null)
        {
            Vector3 v = cam.WorldToViewportPoint(goal.position);
            way = new Vector2((v.x - 0.5f) * cam.pixelWidth, (v.y - 0.5f) * cam.pixelHeight);
            if (v.z < 0f) way = -way;   // (behind the camera the picture is mirrored)
            bool inSight = v.z > 0f && v.x > 0.06f && v.x < 0.94f && v.y > 0.08f && v.y < 0.92f;
            if (inSight || way.sqrMagnitude < 1f) { goal = null; edgeClock = 0f; }   // (seen: the next one comes as soon as it is lost again)
        }
        if (goal != null)
        {
            edgeClock += Time.deltaTime;
            float into = Mathf.Repeat(edgeClock, Mathf.Max(edgeEvery, edgeSeconds + 0.5f));
            if (into < edgeSeconds) shown = Mathf.Clamp01(Mathf.Min(into, edgeSeconds - into) / 0.25f);
        }

        if (shown <= 0f)
        {
            if (edgeCanvas != null && edgeCanvas.enabled) edgeCanvas.enabled = false;
            return;
        }
        if (edgeCanvas == null)
        {
            edgeCanvas = HudBuilder.CreateCanvas(transform, "ObjectiveEdgeArrow", 4);   // under the game's own screens
            edgeImage = HudBuilder.CreateImage("Arrow", edgeCanvas.transform, color);
            edgeImage.sprite = ArrowSprite();
            edgeImage.raycastTarget = false;
            edgeArrow = edgeImage.rectTransform;
            edgeArrow.anchorMin = edgeArrow.anchorMax = edgeArrow.pivot = new Vector2(0.5f, 0.5f);
            edgeArrow.sizeDelta = new Vector2(edgeSize, edgeSize);
        }
        edgeCanvas.enabled = true;

        // On the line from the middle of the screen toward the goal, where it meets the screen's edge (less the margin).
        Vector2 size = ((RectTransform)edgeCanvas.transform).rect.size;
        Vector2 dir = way.normalized;
        float halfX = Mathf.Max(10f, size.x * 0.5f - edgeMargin), halfY = Mathf.Max(10f, size.y * 0.5f - edgeMargin);
        float reach = Mathf.Min(Mathf.Abs(dir.x) > 0.0001f ? halfX / Mathf.Abs(dir.x) : float.MaxValue,
                                Mathf.Abs(dir.y) > 0.0001f ? halfY / Mathf.Abs(dir.y) : float.MaxValue);
        // It pushes out to the edge and draws back, again and again.
        float push = Mathf.Sin(Mathf.Repeat(edgeClock, Mathf.Max(edgeEvery, edgeSeconds + 0.5f)) * edgePushes * Mathf.PI * 2f) * 0.5f + 0.5f;
        edgeArrow.anchoredPosition = dir * (reach - edgePush * (1f - push));
        edgeArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        Color c = color;
        c.a = shown;
        edgeImage.color = c;
    }

    private static Sprite arrowSprite;

    /// A solid arrow pointing right, with a dark rim so that it shows on any ground.
    private static Sprite ArrowSprite()
    {
        if (arrowSprite != null) return arrowSprite;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // 3 x 3 samples: how much of the pixel is inside the arrow, and how much inside its rim
                float body = 0f, rim = 0f;
                for (int sy = 0; sy < 3; sy++)
                    for (int sx = 0; sx < 3; sx++)
                    {
                        float u = (x + (sx + 0.5f) / 3f) / n, v = (y + (sy + 0.5f) / 3f) / n;
                        if (InArrow(u, v, 0f)) body += 1f;
                        if (InArrow(u, v, 0.045f)) rim += 1f;
                    }
                body /= 9f; rim /= 9f;
                float shade = rim > 0f ? body / rim : 0f;   // white inside, dark toward the rim
                byte g = (byte)(255f * Mathf.Lerp(0.12f, 1f, shade));
                px[y * n + x] = new Color32(g, g, g, (byte)(255f * rim));
            }
        tex.SetPixels32(px);
        tex.Apply();
        tex.hideFlags = HideFlags.HideAndDontSave;
        arrowSprite = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f);
        arrowSprite.hideFlags = HideFlags.HideAndDontSave;
        return arrowSprite;
    }

    /// Is (u, v), each 0..1, inside the arrow grown by 'more' all round? (A shaft on the left, a head on the right.)
    private static bool InArrow(float u, float v, float more)
    {
        float off = Mathf.Abs(v - 0.5f);
        if (u >= 0.10f - more && u <= 0.56f && off <= 0.13f + more) return true;                       // the shaft
        float along = (u - 0.46f + more * 1.6f) / (0.46f + more * 2.6f);                               // the head: 0 at its back, 1 at its tip
        return along >= 0f && along <= 1f && off <= (0.36f + more) * (1f - along);
    }

    private void Update()
    {
        EdgeArrow();
        look -= Time.deltaTime;
        if (look > 0f) return;
        look = 0.4f;
        Collect();
    }
}
