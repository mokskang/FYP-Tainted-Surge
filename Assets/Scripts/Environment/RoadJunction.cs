using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

/// A flat road junction (T, cross, Y...) that joins SplineRoads.
///
/// Every child object is one "arm": the place where a road comes in. Put
/// the arm at the end of the road and point its blue (Z) arrow outward,
/// along the road away from the junction. The junction builds a flat
/// surface: a straight edge across each arm (Width wide), with rounded,
/// inward-curving corners between neighbouring arms, like the kerbs at a
/// real crossroads.
///
/// The buttons in the Inspector make a T, cross or Y layout, add an arm,
/// and snap every arm onto the nearest SplineRoad end so the edges, the
/// direction and the height line up exactly.
///
/// Keep this object in the middle of the junction. The mesh rebuilds in the
/// Editor whenever an arm is moved or a setting changes.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class RoadJunction : MonoBehaviour
{
    [Tooltip("Width of every road that joins here, in metres. Snapping copies it from the roads.")]
    public float width = 8f;

    [Tooltip("Radius of the curved corners between the roads, in metres.")]
    public float cornerRadius = 4f;

    [Tooltip("Points per corner curve. More = rounder.")]
    public int cornerSegments = 10;

    [Tooltip("How big one copy of the texture is, in metres (use the material with Tiling 1 x 1).")]
    public float textureSize = 8f;

    [Tooltip("Lifts the surface a little above whatever is under it, to stop flickering against the ground.")]
    public float heightOffset = 0.01f;

    [Tooltip("How far away (metres) a road end can be and still be found by Snap.")]
    public float snapDistance = 12f;

    // Between two arms this close to opposite each other (or further round)
    // the edge is simply straight - e.g. the far side of a T.
    private const float StraightAboveDegrees = 170f;

    private Mesh mesh;
    private string lastLayout = "";

    private void OnEnable()
    {
        lastLayout = "";
        Rebuild();
    }

    private void OnDestroy()
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
    }

    private void OnValidate()
    {
        lastLayout = ""; // rebuild on the next Update
    }

    // In the Editor: rebuild whenever an arm or a setting changed. While the
    // game runs the junction never changes, so it is built once.
    private void Update()
    {
        if (Application.isPlaying && mesh != null) return;

        string layout = Layout();
        if (layout != lastLayout) Rebuild();
    }

    /// A short text describing the arms and settings - when it changes, the
    /// mesh is out of date.
    private string Layout()
    {
        var text = new System.Text.StringBuilder();
        text.Append(width).Append(cornerRadius).Append(cornerSegments).Append(textureSize).Append(heightOffset);
        foreach (Transform arm in transform)
            text.Append(arm.localPosition.ToString("F4")).Append(arm.localRotation.ToString("F4"));
        return text.ToString();
    }

    // ---------- building the mesh ----------

    private struct Arm
    {
        public Vector3 position;  // where the road meets the junction (local, flat)
        public Vector3 outward;   // along the road, away from the junction
        public float angle;       // for sorting the arms around the centre
    }

    public void Rebuild()
    {
        lastLayout = Layout();

        if (mesh == null)
        {
            mesh = new Mesh { name = "RoadJunction" };
            mesh.hideFlags = HideFlags.DontSave; // rebuilt from the arms, not saved in the scene
        }
        mesh.Clear();

        List<Vector3> outline = BuildOutline();
        if (outline.Count >= 3)
        {
            // A fan from the centre: every point of the outline can be seen
            // from the middle of a junction, so this covers it with no gaps.
            float y = heightOffset;
            var vertices = new List<Vector3> { new Vector3(0f, y, 0f) };
            var uvs = new List<Vector2> { Vector2.zero };
            float size = Mathf.Max(0.01f, textureSize);

            foreach (var p in outline)
            {
                vertices.Add(new Vector3(p.x, y, p.z));
                uvs.Add(new Vector2(p.x / size, p.z / size));
            }

            var triangles = new List<int>();
            for (int i = 0; i < outline.Count; i++)
            {
                int a = 1 + i;
                int b = 1 + (i + 1) % outline.Count;
                // The outline runs anticlockwise seen from above; Unity's
                // front faces are clockwise, so go centre -> b -> a.
                triangles.Add(0); triangles.Add(b); triangles.Add(a);
            }

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents(); // needed for normal maps
            mesh.RecalculateBounds();
        }

        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    private List<Arm> CollectArms()
    {
        var arms = new List<Arm>();
        foreach (Transform child in transform)
        {
            Vector3 position = child.localPosition;
            position.y = 0f;

            // The arm's blue arrow, laid flat; if it points nowhere useful,
            // fall back to "away from the centre".
            Vector3 outward = transform.InverseTransformDirection(child.forward);
            outward.y = 0f;
            if (outward.sqrMagnitude < 1e-6f) outward = position;
            if (outward.sqrMagnitude < 1e-6f) continue;
            outward.Normalize();

            arms.Add(new Arm
            {
                position = position,
                outward = outward,
                angle = Mathf.Atan2(position.z, position.x),
            });
        }

        // Anticlockwise around the centre, seen from above.
        arms.Sort((a, b) => a.angle.CompareTo(b.angle));
        return arms;
    }

    /// The junction's edge, anticlockwise: across each arm's mouth, then a
    /// curved corner (or a straight edge) to the next arm.
    private List<Vector3> BuildOutline()
    {
        var outline = new List<Vector3>();
        List<Arm> arms = CollectArms();
        if (arms.Count < 2) return outline;

        float halfWidth = width * 0.5f;

        for (int i = 0; i < arms.Count; i++)
        {
            Arm arm = arms[i];
            Arm next = arms[(i + 1) % arms.Count];

            // Left = the anticlockwise side, looking outward along the arm.
            Vector3 left = new Vector3(-arm.outward.z, 0f, arm.outward.x);
            Vector3 nextLeft = new Vector3(-next.outward.z, 0f, next.outward.x);

            Vector3 rightCorner = arm.position - left * halfWidth;   // first point of this arm's mouth
            Vector3 leftCorner = arm.position + left * halfWidth;    // last point of this arm's mouth
            Vector3 nextRightCorner = next.position - nextLeft * halfWidth;

            outline.Add(rightCorner);
            outline.Add(leftCorner);
            AddCorner(outline, leftCorner, arm.outward, nextRightCorner, next.outward);
        }
        return outline;
    }

    /// The edge from one arm's left corner to the next arm's right corner.
    /// Both kerbs run inward from their mouths; where they would meet, the
    /// corner is rounded off with an arc of 'cornerRadius'.
    private void AddCorner(List<Vector3> outline, Vector3 from, Vector3 fromOutward, Vector3 to, Vector3 toOutward)
    {
        float between = Vector3.Angle(fromOutward, toOutward);
        if (between >= StraightAboveDegrees || between < 1f) return; // straight edge: nothing to add

        // Where the two kerb lines cross: from + fromOutward * a = to + toOutward * b.
        if (!Intersect(from, fromOutward, to, toOutward, out Vector3 meet)) return;

        // The kerbs must reach the crossing point by heading inward
        // (against 'outward'); otherwise this arm layout is unusual and a
        // straight edge is the safe choice.
        float alongFrom = Vector3.Dot(from - meet, fromOutward);
        float alongTo = Vector3.Dot(to - meet, toOutward);
        if (alongFrom < 0f || alongTo < 0f) return;

        // Rounded corner: tangent to both kerbs. The arc must start between
        // the crossing point and the arm's mouth, so the radius is limited.
        float halfAngle = between * 0.5f * Mathf.Deg2Rad;
        float tangentLength = cornerRadius / Mathf.Tan(halfAngle);
        tangentLength = Mathf.Min(tangentLength, alongFrom, alongTo);
        float radius = tangentLength * Mathf.Tan(halfAngle);

        if (radius < 0.01f)
        {
            outline.Add(meet); // sharp corner
            return;
        }

        Vector3 start = meet + fromOutward * tangentLength;
        Vector3 end = meet + toOutward * tangentLength;
        Vector3 bisector = (fromOutward + toOutward).normalized;
        Vector3 centre = meet + bisector * (radius / Mathf.Sin(halfAngle));

        Vector3 startDir = (start - centre).normalized;
        Vector3 endDir = (end - centre).normalized;
        int segments = Mathf.Max(2, cornerSegments);

        for (int s = 0; s <= segments; s++)
        {
            Vector3 dir = Vector3.Slerp(startDir, endDir, s / (float)segments);
            outline.Add(centre + dir * radius);
        }
    }

    private static bool Intersect(Vector3 p, Vector3 d, Vector3 q, Vector3 e, out Vector3 point)
    {
        // Solve p + d * a = q + e * b on the ground plane (x, z).
        float denominator = d.x * e.z - d.z * e.x;
        point = Vector3.zero;
        if (Mathf.Abs(denominator) < 1e-6f) return false;

        float a = ((q.x - p.x) * e.z - (q.z - p.z) * e.x) / denominator;
        point = p + d * a;
        return true;
    }

    // ---------- layouts and snapping (the Inspector buttons) ----------

    /// How far from the centre the buttons put a new arm: far enough for a
    /// full corner curve between neighbouring roads.
    public float DefaultArmDistance
    {
        get { return width * 0.5f + cornerRadius + 1f; }
    }

    /// A new arm at 'angle' degrees (0 = +Z, clockwise seen from above),
    /// 'distance' from the centre, pointing outward.
    public Transform AddArm(float angle, float distance)
    {
        var arm = new GameObject("Arm").transform;
        arm.SetParent(transform, false);
        Quaternion facing = Quaternion.Euler(0f, angle, 0f);
        arm.localRotation = facing;
        arm.localPosition = facing * Vector3.forward * distance;
        return arm;
    }

    /// Moves every arm onto the nearest SplineRoad end (within Snap
    /// Distance), points it along that road, takes the road's width, and
    /// puts the junction at the road's height. Returns how many arms snapped.
    public int SnapArmsToRoads()
    {
        var ends = new List<RoadEnd>();
        foreach (var road in FindObjectsOfType<SplineRoad>())
            CollectEnds(road, ends);

        int snapped = 0;
        var used = new HashSet<int>();

        foreach (Transform arm in transform)
        {
            int best = -1;
            float bestDistance = snapDistance;
            for (int i = 0; i < ends.Count; i++)
            {
                if (used.Contains(i)) continue;
                Vector3 offset = ends[i].position - arm.position;
                offset.y = 0f;
                float d = offset.magnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            if (best < 0) continue;

            RoadEnd end = ends[best];
            used.Add(best);

            if (snapped == 0)
            {
                // The first road found decides the width and the height.
                width = end.width;
                Vector3 position = transform.position;
                position.y = end.height;
                transform.position = position;
            }

            arm.position = new Vector3(end.position.x, transform.position.y, end.position.z);
            arm.rotation = Quaternion.LookRotation(end.outward, Vector3.up);
            snapped++;
        }

        Rebuild();
        return snapped;
    }

    private struct RoadEnd
    {
        public Vector3 position; // world
        public Vector3 outward;  // along the road, away from this end
        public float width;
        public float height;     // world height of the road object (its surface sits at this + its offset)
    }

    private static void CollectEnds(SplineRoad road, List<RoadEnd> ends)
    {
        var container = road.GetComponent<SplineContainer>();
        if (container == null) return;

        Transform t = road.transform;
        foreach (var spline in container.Splines)
        {
            if (spline == null || spline.Count < 2 || spline.Closed) continue;

            for (int e = 0; e < 2; e++)
            {
                float at = e == 0 ? 0f : 1f;
                Vector3 position = t.TransformPoint((Vector3)spline.EvaluatePosition(at));
                Vector3 tangent = t.TransformDirection((Vector3)spline.EvaluateTangent(at));
                tangent.y = 0f;
                if (tangent.sqrMagnitude < 1e-6f) continue;
                tangent.Normalize();

                // The junction sits beyond this end of the road, so "away
                // from the junction" is along the road at the start and
                // back along it at the end.
                ends.Add(new RoadEnd
                {
                    position = position,
                    outward = e == 0 ? tangent : -tangent,
                    width = road.width,
                    height = t.position.y,
                });
            }
        }
    }
}
