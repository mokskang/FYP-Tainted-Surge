using System.Collections.Generic;
using UnityEngine;

/// What the mission wants dealt with is marked where it stands: a yellow arrow hangs over each one, pointing down
/// at it, drifting up and down and slowly turning. Finding the way there is left to the player.
///   the way out, once it is open (Level 1's manhole)
///   every pollution source still standing (Level 3)
///   every altar that can be repaired (Level 2; Level 3 once its sources are gone)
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

    private void Update()
    {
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
