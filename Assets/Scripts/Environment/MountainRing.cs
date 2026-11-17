using System.Collections.Generic;
using UnityEngine;

/// A ring of mountains round a square map, so the level reads as a place
/// in a world and not a box: the ground runs on past the map's edge and
/// climbs into ridges on every side.
///
/// The mesh is made by this script (in the Editor too, so it shows in the
/// Scene view) - nothing is stored; change a number and it is rebuilt.
/// The object sits on the map's south-west corner at ground height; the
/// map is the square from (0, 0) to (mapSize, mapSize) in its own space
/// and stays empty.
///
///  - The slope never climbs faster than 'maxSlope' from the map's edge,
///    so with the camera looking down at an angle a mountain can't get
///    between the camera and the player, whichever way the view is turned.
///  - 'valleys' are lines the mountains stay away from (a river leaving
///    the map).
///  - Three materials on the renderer, in this order: low ground, rock,
///    peaks.
///
/// It has no collider: the map's own (invisible) edge walls stop the player.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class MountainRing : MonoBehaviour
{
    [System.Serializable]
    public struct Valley
    {
        [Tooltip("In the map's own space (metres from its south-west corner).")]
        public Vector2 from;
        public Vector2 to;
        [Tooltip("Flat this far either side of the line.")]
        public float halfWidth;
    }

    [Header("Shape")]
    [Tooltip("Side of the square map the mountains go round (metres).")]
    public float mapSize = 220f;
    [Tooltip("How far out from the map's edge the mountains reach.")]
    public float width = 130f;
    [Tooltip("Height of the tallest ridges.")]
    public float peakHeight = 70f;
    [Tooltip("The mountains reach their full height this far from the map's edge.")]
    public float rampWidth = 110f;
    [Tooltip("Steepest climb from the map's edge (height per metre out). Keep it under 0.7 or mountains can hide the player from the camera.")]
    public float maxSlope = 0.6f;
    [Tooltip("Size of one square of the mesh (metres): smaller is smoother and heavier.")]
    public float cell = 6f;

    [Header("Ridges")]
    [Tooltip("Size of the big ridges (metres).")]
    public float ridgeSize = 70f;
    [Tooltip("How deep the cuts between ridges go (0 = one smooth wall, 1 = down to the ground).")]
    [Range(0f, 1f)] public float ridgeDepth = 0.55f;
    [Tooltip("Size and strength of the small bumps on top.")]
    public float bumpSize = 18f;
    [Range(0f, 0.5f)] public float bumpStrength = 0.14f;
    public int seed = 7;

    [Header("Valleys (kept flat)")]
    public Valley[] valleys;
    [Tooltip("The mountains rise again over this many metres beside a valley.")]
    public float valleyBlend = 30f;

    [Header("Materials: 0 low ground, 1 rock, 2 peaks")]
    [Tooltip("Low ground is used below this share of the peak height, where the ground isn't steep.")]
    [Range(0f, 1f)] public float lowUpTo = 0.22f;
    [Tooltip("Peaks start at this share of the peak height.")]
    [Range(0f, 1f)] public float peaksFrom = 0.72f;
    [Tooltip("Ground steeper than this is rock (1 = flat, 0 = a wall).")]
    [Range(0f, 1f)] public float rockSteepness = 0.86f;
    [Tooltip("Metres one repeat of a texture covers.")]
    public float textureSize = 12f;

    private Mesh mesh;
    private bool dirty = true;

    private void OnEnable() { dirty = true; }
    private void OnValidate() { dirty = true; }

    private void OnDisable()
    {
        if (mesh == null) return;
        var filter = GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh == mesh) filter.sharedMesh = null;
        if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
        mesh = null;
    }

    private void Update()
    {
        if (!dirty) return;
        dirty = false;
        Build();
    }

    // ---------- the height of the land ----------

    /// How far (u, v) is outside the map; 0 inside it.
    private float Outside(float u, float v)
    {
        float du = Mathf.Max(0f, Mathf.Max(-u, u - mapSize));
        float dv = Mathf.Max(0f, Mathf.Max(-v, v - mapSize));
        return Mathf.Sqrt(du * du + dv * dv);
    }

    private float HeightAt(float u, float v)
    {
        float d = Outside(u, v);
        if (d <= 0f) return 0f;

        // The outline: up from the edge, never steeper than maxSlope, levelling off at the peaks.
        float ramp = Mathf.Min(maxSlope * d, peakHeight * Mathf.SmoothStep(0f, 1f, d / Mathf.Max(1f, rampWidth)));

        // Ridges: sharp crests with cuts between them.
        float rs = Mathf.Max(1f, ridgeSize);
        float n = Mathf.PerlinNoise(seed * 13.7f + u / rs, seed * 5.3f + v / rs);
        float ridge = 1f - Mathf.Abs(2f * n - 1f);                  // 1 on a crest, 0 in a cut
        float wide = Mathf.PerlinNoise(seed * 3.1f + u / (rs * 2.3f), seed * 9.9f + v / (rs * 2.3f));
        float shape = Mathf.Lerp(1f - ridgeDepth, 1f, ridge * 0.7f + wide * 0.3f);

        float bs = Mathf.Max(1f, bumpSize);
        float bump = (Mathf.PerlinNoise(seed * 7.7f + u / bs, seed * 1.9f + v / bs) - 0.5f) * 2f * bumpStrength;

        float h = ramp * Mathf.Clamp01(shape + bump);

        // Valleys stay flat.
        if (valleys != null)
        {
            foreach (Valley valley in valleys)
            {
                float away = DistanceToSegment(new Vector2(u, v), valley.from, valley.to) - valley.halfWidth;
                h *= Mathf.SmoothStep(0f, 1f, away / Mathf.Max(1f, valleyBlend));
            }
        }
        return h;
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float len2 = ab.sqrMagnitude;
        float t = len2 > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
        return (p - (a + ab * t)).magnitude;
    }

    // ---------- the mesh ----------

    [ContextMenu("Rebuild")]
    public void Build()
    {
        float step = Mathf.Max(2f, cell);
        float min = -width;
        float span = mapSize + 2f * width;
        int n = Mathf.Max(1, Mathf.CeilToInt(span / step));
        step = span / n;

        // Heights on the grid's corners.
        var heights = new float[n + 1, n + 1];
        for (int i = 0; i <= n; i++)
            for (int j = 0; j <= n; j++)
                heights[i, j] = HeightAt(min + i * step, min + j * step);

        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>[] { new List<int>(), new List<int>(), new List<int>() };
        float ts = Mathf.Max(0.1f, textureSize);

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                float u0 = min + i * step, u1 = u0 + step;
                float v0 = min + j * step, v1 = v0 + step;

                // Squares wholly inside the map are left out: the map's own ground is there.
                if (Outside(u0, v0) <= 0f && Outside(u1, v0) <= 0f && Outside(u0, v1) <= 0f && Outside(u1, v1) <= 0f) continue;

                Vector3 a = new Vector3(u0, heights[i, j], v0);
                Vector3 b = new Vector3(u1, heights[i + 1, j], v0);
                Vector3 c = new Vector3(u1, heights[i + 1, j + 1], v1);
                Vector3 d = new Vector3(u0, heights[i, j + 1], v1);

                // Two triangles, each with corners of its own: flat faces.
                // The split alternates so the faces don't line up in stripes.
                if ((i + j) % 2 == 0)
                {
                    AddTriangle(a, d, c, vertices, uvs, triangles, ts);
                    AddTriangle(a, c, b, vertices, uvs, triangles, ts);
                }
                else
                {
                    AddTriangle(a, d, b, vertices, uvs, triangles, ts);
                    AddTriangle(b, d, c, vertices, uvs, triangles, ts);
                }
            }
        }

        if (mesh == null)
        {
            mesh = new Mesh();
            mesh.name = "MountainRing";
            mesh.hideFlags = HideFlags.HideAndDontSave;
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 3;
        for (int s = 0; s < 3; s++) mesh.SetTriangles(triangles[s], s);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    private void AddTriangle(Vector3 a, Vector3 b, Vector3 c, List<Vector3> vertices, List<Vector2> uvs, List<int>[] triangles, float ts)
    {
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
        float height = (a.y + b.y + c.y) / 3f;

        int material;
        if (height >= peaksFrom * peakHeight) material = 2;
        else if (height <= lowUpTo * peakHeight && normal.y >= rockSteepness) material = 0;
        else material = 1;

        int first = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
        uvs.Add(new Vector2(a.x, a.z) / ts); uvs.Add(new Vector2(b.x, b.z) / ts); uvs.Add(new Vector2(c.x, c.z) / ts);
        triangles[material].Add(first); triangles[material].Add(first + 1); triangles[material].Add(first + 2);
    }
}
