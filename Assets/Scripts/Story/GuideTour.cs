using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// DUDU pointing something on the screen out: the guide leaves the player's side, flies over the screen to a
/// piece of the HUD (the line it is saying, the mission list, the pollution meters, the skill cards), goes round
/// it and comes back. That is how a new player learns that the white light beside them is the one talking.
///
/// The guide itself is a ball in the level, behind every panel; what flies over the screen is its likeness - a
/// dot of light with a fading tail on a canvas of its own, above the rest - while the ball is out of sight.
/// It runs on real time, so it also flies while the skill cards hold the game still.
public static class GuideTour
{
    public static bool Busy { get; private set; }

    private const float FlyTime = 0.45f, LapTime = 1.3f;
    private const int Ghosts = 14;
    private static Sprite glow;

    /// Flies round 'targets' (one box drawn round all of them) 'laps' times, then back to the guide.
    public static IEnumerator Around(GuideSpirit guide, float laps, params RectTransform[] targets)
    {
        while (Busy) yield return null;
        Rect box;
        if (guide == null || !Box(targets, out box)) yield break;
        Busy = true;

        Canvas canvas = HudBuilder.CreateCanvas(null, "GuideTour", 400);
        float unit = Screen.width / HudBuilder.ReferenceResolution.x;   // one canvas unit, in pixels
        Color colour = guide.glow;

        var ghosts = new Image[Ghosts];
        for (int i = Ghosts - 1; i >= 0; i--)
        {
            float k = 1f - i / (float)Ghosts;
            ghosts[i] = Dot(canvas.transform, Mathf.Lerp(6f, 20f, k), new Color(colour.r, colour.g, colour.b, 0.5f * k * k));
        }
        Image halo = Dot(canvas.transform, 46f, new Color(colour.r, colour.g, colour.b, 0.55f));
        Image core = Dot(canvas.transform, 20f, Color.white);

        guide.Show(false);
        Vector2 start = OnScreen(guide);
        Vector2 centre = box.center;
        float wide = box.width * 0.5f + 16f * unit, high = box.height * 0.5f + 16f * unit;
        // It joins the ring at the point nearest to where it comes from.
        float from = Mathf.Atan2((start.y - centre.y) / high, (start.x - centre.x) / wide);
        float turn = laps * Mathf.PI * 2f, ringTime = laps * LapTime;

        var past = new List<Vector2>();
        float total = FlyTime + ringTime + FlyTime;
        for (float t = 0f; t < total; t += Time.unscaledDeltaTime)
        {
            Vector2 at;
            if (t < FlyTime) at = Vector2.Lerp(start, Ring(centre, wide, high, from), Mathf.SmoothStep(0f, 1f, t / FlyTime));
            else if (t < FlyTime + ringTime) at = Ring(centre, wide, high, from - turn * Mathf.SmoothStep(0f, 1f, (t - FlyTime) / ringTime));
            else
            {
                Vector2 home = guide != null ? OnScreen(guide) : start;
                at = Vector2.Lerp(Ring(centre, wide, high, from - turn), home, Mathf.SmoothStep(0f, 1f, (t - FlyTime - ringTime) / FlyTime));
            }

            past.Insert(0, at);
            if (past.Count > Ghosts * 2 + 2) past.RemoveAt(past.Count - 1);
            float pulse = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 9f);
            Put(core, at, unit, 1f);
            Put(halo, at, unit, pulse);
            for (int i = 0; i < Ghosts; i++) Put(ghosts[i], past[Mathf.Min(past.Count - 1, (i + 1) * 2)], unit, 1f);
            yield return null;
        }

        if (guide != null) guide.Show(true);
        Object.Destroy(canvas.gameObject);
        Busy = false;
    }

    /// A point on the ring round the box: a rounded box rather than an oval, so it keeps close to a long, low panel.
    private static Vector2 Ring(Vector2 centre, float wide, float high, float angle)
    {
        float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
        return centre + new Vector2(wide * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.6f), high * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.6f));
    }

    private static void Put(Image image, Vector2 pixels, float unit, float scale)
    {
        image.rectTransform.anchoredPosition = pixels / unit;
        image.rectTransform.localScale = Vector3.one * scale;
    }

    private static Image Dot(Transform canvas, float size, Color colour)
    {
        Image image = HudBuilder.CreateImage("Dot", canvas, colour);
        image.sprite = Glow();
        image.raycastTarget = false;
        image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
        image.rectTransform.sizeDelta = new Vector2(size, size);
        return image;
    }

    /// Where the guide's ball is on the screen (the middle of the right half if it is behind the camera).
    private static Vector2 OnScreen(GuideSpirit guide)
    {
        Camera cam = Camera.main;
        if (cam != null && guide != null)
        {
            Vector3 p = cam.WorldToScreenPoint(guide.transform.position);
            if (p.z > 0f) return new Vector2(Mathf.Clamp(p.x, 0f, Screen.width), Mathf.Clamp(p.y, 0f, Screen.height));
        }
        return new Vector2(Screen.width * 0.6f, Screen.height * 0.55f);
    }

    /// The box round every one of 'targets' that is on the screen, in pixels.
    private static bool Box(RectTransform[] targets, out Rect box)
    {
        box = new Rect();
        bool any = false;
        var corners = new Vector3[4];
        if (targets == null) return false;
        foreach (RectTransform target in targets)
        {
            if (target == null || !target.gameObject.activeInHierarchy) continue;
            Canvas canvas = target.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            target.GetWorldCorners(corners);
            foreach (Vector3 corner in corners)
            {
                Vector2 p = RectTransformUtility.WorldToScreenPoint(cam, corner);
                if (!any) { box = new Rect(p, Vector2.zero); any = true; }
                else
                {
                    box.xMin = Mathf.Min(box.xMin, p.x); box.xMax = Mathf.Max(box.xMax, p.x);
                    box.yMin = Mathf.Min(box.yMin, p.y); box.yMax = Mathf.Max(box.yMax, p.y);
                }
            }
        }
        return any && box.width > 1f && box.height > 1f;
    }

    /// A soft round dot: white, fading out to its edge.
    private static Sprite Glow()
    {
        if (glow != null) return glow;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "GuideGlow" };
        var pixels = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                pixels[y * n + x] = new Color(1f, 1f, 1f, a * a);
            }
        tex.SetPixels(pixels);
        tex.Apply();
        glow = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f);
        return glow;
    }
}
