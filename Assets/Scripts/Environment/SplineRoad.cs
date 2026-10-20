using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

/// Turns the splines of a Spline Container into a flat road surface that
/// bends with them - one smooth mesh, no seams, no overlapping copies.
///
/// Put it on the same object as the Spline Container (it adds a Mesh Filter
/// and Mesh Renderer), give the Mesh Renderer a road material and edit the
/// spline: the road rebuilds itself in the Editor as you drag the knots.
///
/// The texture follows the road: across the road it is stretched once over
/// the full width (so a centre line painted in the texture stays in the
/// middle), and along the road it repeats every 'Texture Length' metres.
/// Use the material with Tiling 1 x 1 - this script sets the scale.
[ExecuteAlways]
[RequireComponent(typeof(SplineContainer), typeof(MeshFilter), typeof(MeshRenderer))]
public class SplineRoad : MonoBehaviour
{
    [Tooltip("Road width in metres.")]
    public float width = 8f;

    [Tooltip("How long one copy of the texture is along the road, in metres.")]
    public float textureLength = 8f;

    [Tooltip("Distance between cross-sections. Smaller = smoother curves, more triangles.")]
    public float segmentLength = 0.5f;

    [Tooltip("Ignore the knots' heights and lay the whole road flat at this object's height, so every part lines up.")]
    public bool keepFlat = true;

    [Tooltip("Lifts the surface a little above whatever is under it, to stop flickering against the ground.")]
    public float heightOffset = 0.01f;

    private SplineContainer container;
    private Mesh mesh;
    private bool dirty = true;

    private void OnEnable()
    {
        container = GetComponent<SplineContainer>();
        Spline.Changed += OnSplineChanged;
        dirty = true;
        Rebuild();
    }

    private void OnDisable()
    {
        Spline.Changed -= OnSplineChanged;
    }

    private void OnDestroy()
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
    }

    // Inspector values changed: rebuild on the next Update (building inside
    // OnValidate itself is not allowed for every operation).
    private void OnValidate()
    {
        dirty = true;
    }

    private void OnSplineChanged(Spline spline, int knotIndex, SplineModification modification)
    {
        if (container == null) return;
        foreach (var own in container.Splines)
        {
            if (own == spline)
            {
                dirty = true;
                return;
            }
        }
    }

    private void Update()
    {
        if (dirty) Rebuild();
    }

    /// A point on the first spline's centre line (local space, 't' 0-1 along
    /// it) and the road's sideways direction there (pointing right).
    public Vector3 PointOnRoad(float t, out Vector3 right)
    {
        right = Vector3.right;
        if (container == null) container = GetComponent<SplineContainer>();
        if (container == null || container.Splines.Count == 0 || container.Splines[0].Count < 2) return Vector3.zero;

        Spline spline = container.Splines[0];
        Vector3 forward = spline.EvaluateTangent(t);
        forward.y = 0f;
        if (forward.sqrMagnitude > 1e-6f) right = Vector3.Cross(Vector3.up, forward.normalized).normalized;
        return spline.EvaluatePosition(t);
    }

#if UNITY_EDITOR
    // BranchPoints (see RoadBranch) are empty objects - show them as yellow balls.
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        foreach (Transform child in transform)
            if (child.name.StartsWith(RoadBranch.PointName))
                Gizmos.DrawSphere(child.position, 0.6f);
    }
#endif

    // ---------- building the mesh ----------

    public void Rebuild()
    {
        dirty = false;
        if (container == null) container = GetComponent<SplineContainer>();
        if (container == null) return;

        if (mesh == null)
        {
            // Not saved into the scene: it is rebuilt from the spline whenever
            // the scene opens, so the scene file stays small.
            mesh = new Mesh { name = "SplineRoad" };
            mesh.hideFlags = HideFlags.DontSave;
        }

        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();

        foreach (var spline in container.Splines)
            AddRoad(spline, vertices, uvs, triangles);

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents(); // needed for normal maps
        mesh.RecalculateBounds();

        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    /// One strip of quads along the spline. Positions are in this object's
    /// local space, the same space the spline's knots are in.
    private void AddRoad(Spline spline, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
    {
        if (spline == null || spline.Count < 2) return;

        float length = spline.GetLength();
        if (length < 0.01f) return;

        int sections = Mathf.Max(2, Mathf.CeilToInt(length / Mathf.Max(0.05f, segmentLength)) + 1);
        float halfWidth = width * 0.5f;
        float repeat = Mathf.Max(0.01f, textureLength);
        int first = vertices.Count;

        Vector3 previous = Vector3.zero;
        float travelled = 0f;

        for (int i = 0; i < sections; i++)
        {
            float t = i / (float)(sections - 1);
            Vector3 centre = spline.EvaluatePosition(t);
            Vector3 forward = spline.EvaluateTangent(t);

            if (keepFlat) centre.y = 0f;
            centre.y += heightOffset;

            // Sideways direction on the ground, at right angles to the road.
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward.normalized).normalized;

            // Measure the real distance, so the texture keeps the same size
            // on tight curves and long straights.
            if (i > 0) travelled += Vector3.Distance(previous, centre);
            previous = centre;
            float v = travelled / repeat;

            vertices.Add(centre - right * halfWidth); // left edge
            vertices.Add(centre + right * halfWidth); // right edge
            uvs.Add(new Vector2(0f, v));
            uvs.Add(new Vector2(1f, v));

            if (i == 0) continue;

            // Clockwise seen from above, so the surface faces up.
            int left0 = first + (i - 1) * 2, right0 = left0 + 1;
            int left1 = left0 + 2, right1 = left0 + 3;
            triangles.Add(left0); triangles.Add(left1); triangles.Add(right1);
            triangles.Add(left0); triangles.Add(right1); triangles.Add(right0);
        }
    }
}
