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
/// Lane lines: from the middle of every arm a dashed line runs in along its
/// road and curves to the child called "Hub" (the junction's centre when
/// there is none) - drag the Hub to steer them, and set each arm's bend or
/// switch its line off on its RoadJunctionArm. The lines are the mesh's
/// second part: give the Mesh Renderer a second material (white or yellow)
/// to see them.
///
/// Keep this object in the middle of the junction. The mesh rebuilds in the
/// Editor whenever an arm or the Hub is moved or a setting changes.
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

    [Tooltip("Lifts the surface a little above whatever is under it - a bit more than a SplineRoad (0.01), so a junction laid over a road covers it.")]
    public float heightOffset = 0.015f;

    [Tooltip("How far away (metres) a road end can be and still be found by Snap.")]
    public float snapDistance = 12f;

    [Header("Lane lines (second material on the Mesh Renderer)")]
    public bool drawLines = true;
    public float lineWidth = 0.25f;
    public float dashLength = 1.5f;
    public float gapLength = 1.5f;

    public const string HubName = "Hub";
    private const float LineLift = 0.005f; // lines sit just above the surface
    private const int LineSamples = 48;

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
        text.Append(drawLines).Append(lineWidth).Append(dashLength).Append(gapLength);
        foreach (Transform child in transform)
        {
            text.Append(child.name).Append(child.localPosition.ToString("F4")).Append(child.localRotation.ToString("F4"));
            var settings = child.GetComponent<RoadJunctionArm>();
            if (settings != null) text.Append(settings.drawLine).Append(settings.bend);
        }
        return text.ToString();
    }

    // ---------- building the mesh ----------

    private struct Arm
    {
        public Vector3 position;  // where the road meets the junction (local, flat)
        public Vector3 outward;   // along the road, away from the junction
        public float angle;       // for sorting the arms around the centre
        public bool drawLine;
        public float bend;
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
        mesh.subMeshCount = 2; // 0 = road surface, 1 = lane lines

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

            var lineTriangles = new List<int>();
            if (drawLines) AddLaneLines(vertices, uvs, lineTriangles);

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.SetTriangles(lineTriangles, 1);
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
            if (child.name == HubName) continue;

            Vector3 position = child.localPosition;
            position.y = 0f;

            // The arm's blue arrow, laid flat; if it points nowhere useful,
            // fall back to "away from the centre".
            Vector3 outward = transform.InverseTransformDirection(child.forward);
            outward.y = 0f;
            if (outward.sqrMagnitude < 1e-6f) outward = position;
            if (outward.sqrMagnitude < 1e-6f) continue;
            outward.Normalize();

            var settings = child.GetComponent<RoadJunctionArm>();
            arms.Add(new Arm
            {
                position = position,
                outward = outward,
                angle = Mathf.Atan2(position.z, position.x),
                drawLine = settings == null || settings.drawLine,
                bend = settings != null ? settings.bend : 0.5f,
            });
        }

        // Anticlockwise around the centre, seen from above.
        arms.Sort((a, b) => a.angle.CompareTo(b.angle));
        return arms;
    }

    // ---------- lane lines ----------

    /// The Hub's position (local, flat), or the centre without one.
    public Vector3 HubPosition
    {
        get
        {
            Transform hub = transform.Find(HubName);
            if (hub == null) return Vector3.zero;
            Vector3 p = hub.localPosition;
            p.y = 0f;
            return p;
        }
    }

    /// One dashed line per arm: it starts in the middle of the arm's mouth,
    /// heads inward along the road and curves to the Hub (a quadratic
    /// Bezier whose middle point sits 'bend' of the way along the road's
    /// direction). Added to the vertex lists as the mesh's second part.
    private void AddLaneLines(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
    {
        Vector3 hub = HubPosition;
        float y = heightOffset + LineLift;
        float halfLine = lineWidth * 0.5f;
        float period = Mathf.Max(0.01f, dashLength + gapLength);

        foreach (Arm arm in CollectArms())
        {
            if (!arm.drawLine) continue;

            Vector3 start = arm.position;
            float reach = Vector3.Distance(start, hub);
            if (reach < 0.05f) continue;
            Vector3 control = start - arm.outward * (reach * Mathf.Clamp01(arm.bend));

            Vector3 previous = start;
            float travelled = 0f;

            for (int s = 1; s <= LineSamples; s++)
            {
                float t = s / (float)LineSamples;
                Vector3 point = Bezier(start, control, hub, t);
                float step = Vector3.Distance(previous, point);

                // Each little piece is drawn if its start falls on a dash -
                // the same rhythm as a dashed line painted on the road.
                if (step > 1e-5f && Mathf.Repeat(travelled, period) < dashLength)
                {
                    Vector3 along = (point - previous) / step;
                    Vector3 side = new Vector3(-along.z, 0f, along.x) * halfLine;
                    int first = vertices.Count;

                    vertices.Add(new Vector3(previous.x, y, previous.z) - side);
                    vertices.Add(new Vector3(previous.x, y, previous.z) + side);
                    vertices.Add(new Vector3(point.x, y, point.z) - side);
                    vertices.Add(new Vector3(point.x, y, point.z) + side);
                    uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                    uvs.Add(new Vector2(0f, 1f)); uvs.Add(new Vector2(1f, 1f));

                    // 'side' points left of the direction of travel, so this
                    // order is clockwise from above (facing up).
                    triangles.Add(first + 1); triangles.Add(first + 3); triangles.Add(first + 2);
                    triangles.Add(first + 1); triangles.Add(first + 2); triangles.Add(first);
                }

                travelled += step;
                previous = point;
            }
        }
    }

    private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return a * (u * u) + b * (2f * u * t) + c * (t * t);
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
        arm.gameObject.AddComponent<RoadJunctionArm>();
        Quaternion facing = Quaternion.Euler(0f, angle, 0f);
        arm.localRotation = facing;
        arm.localPosition = facing * Vector3.forward * distance;
        return arm;
    }

    /// The point the lane lines curve to, at the junction's centre.
    public Transform AddHub()
    {
        var hub = new GameObject(HubName).transform;
        hub.SetParent(transform, false);
        hub.localPosition = Vector3.zero;
        return hub;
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
            if (arm.name == HubName) continue;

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
