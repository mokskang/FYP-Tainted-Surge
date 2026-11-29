using System.Collections.Generic;
using UnityEngine;

/// What the mission wants dealt with is marked where it stands: a yellow arrow hangs over each one, pointing down
/// at it, drifting up and down and slowly turning. Finding the way there is left to the player.
///   the way out, once it is open (Level 1's manhole)
///   every pollution source still standing (Level 3)
///   every altar that can be repaired (Level 2; Level 3 once its sources are gone)
/// And every few seconds, when the nearest of them is off the screen, a yellow arrow at the screen's edge on the
/// side it lies on pushes out toward it a few times and goes again: where to head, without a line to follow.
/// Not in the level of waves. Made for every level by SystemsBootstrap.
public class ObjectivePointer : MonoBehaviour
{
    public Color color = new Color(1f, 0.82f, 0.1f);
    [Tooltip("The arrow's height, tip to tail, in metres.")]
    public float size = 3.2f;
    [Tooltip("How far its tip stays above the top of what it marks.")]
    public float gap = 1.2f;
    [Tooltip("How far it drifts up and down, and how many times a second.")]
    public float bob = 0.6f;
    public float bobSpeed = 0.7f;
    [Tooltip("Degrees a second it turns.")]
    public float spin = 70f;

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

    private class Mark { public Transform arrow; public float top; }

    private readonly Dictionary<Transform, Mark> marks = new Dictionary<Transform, Mark>();
    private readonly List<Transform> wanted = new List<Transform>();
    private readonly List<Transform> gone = new List<Transform>();
    private Mesh mesh;
    private Material material;
    private float look;

    public static void EnsureExists()
    {
        if (FindObjectOfType<ObjectivePointer>() != null) return;
        new GameObject("ObjectivePointer").AddComponent<ObjectivePointer>();
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (material != null) Destroy(material);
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
        if (look <= 0f)
        {
            look = 0.4f;
            Collect();

            // Arrows over what is no longer wanted (repaired, destroyed, gone) go; what is newly wanted gets one.
            gone.Clear();
            foreach (var pair in marks)
                if (pair.Key == null || !wanted.Contains(pair.Key)) gone.Add(pair.Key);
            foreach (Transform t in gone)
            {
                Mark m;
                if (marks.TryGetValue(t, out m) && m.arrow != null) Destroy(m.arrow.gameObject);
                marks.Remove(t);
            }
            foreach (Transform t in wanted)
                if (t != null && !marks.ContainsKey(t)) marks[t] = Make(t);
        }

        float drift = Mathf.Sin(Time.time * bobSpeed * Mathf.PI * 2f) * bob;
        foreach (var pair in marks)
        {
            if (pair.Key == null || pair.Value.arrow == null) continue;
            Vector3 at = pair.Key.position;
            pair.Value.arrow.position = new Vector3(at.x, pair.Value.top + gap + bob + drift, at.z);
            pair.Value.arrow.Rotate(0f, spin * Time.deltaTime, 0f, Space.World);
        }
    }

    private Mark Make(Transform target)
    {
        if (mesh == null) mesh = ArrowMesh();
        if (material == null)
        {
            // The plain material every primitive has, in the arrow's colour and lit from within (it shows in any light).
            GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            material = new Material(probe.GetComponent<Renderer>().sharedMaterial);
            Destroy(probe);
            material.color = color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.3f);
        }

        var go = new GameObject("ObjectiveArrow");
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * size;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var rend = go.AddComponent<MeshRenderer>();
        rend.sharedMaterial = material;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;

        // Over the top of what it marks: its solid parts only (an effect's reach says nothing of how tall it is).
        float top = target.position.y;
        foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            top = Mathf.Max(top, r.bounds.max.y);
        }
        top = Mathf.Min(top, target.position.y + 14f);
        return new Mark { arrow = go.transform, top = top };
    }

    /// An arrow one unit tall pointing straight down, its tip at its own origin: a cone for the head, a round
    /// shaft above it.
    private static Mesh ArrowMesh()
    {
        const int sides = 20;
        // (radius, height) from the tip up
        float[] radius = { 0f, 0.36f, 0.15f, 0.15f, 0f };
        float[] height = { 0f, 0.46f, 0.46f, 1f, 1f };
        var points = new List<Vector3>();
        var triangles = new List<int>();
        // Each band of the outline gets corners of its own, so the head, its underside and the shaft are each shaded as themselves.
        for (int band = 0; band < radius.Length - 1; band++)
        {
            int first = points.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                points.Add(new Vector3(c * radius[band], height[band], s * radius[band]));
                points.Add(new Vector3(c * radius[band + 1], height[band + 1], s * radius[band + 1]));
            }
            for (int i = 0; i < sides; i++)
            {
                int p = first + i * 2;
                triangles.Add(p); triangles.Add(p + 1); triangles.Add(p + 2);
                triangles.Add(p + 2); triangles.Add(p + 1); triangles.Add(p + 3);
            }
        }
        var mesh = new Mesh { name = "ObjectiveArrow" };
        mesh.SetVertices(points);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
