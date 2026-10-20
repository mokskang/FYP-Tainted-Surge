using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

/// Grows a side road out of an existing SplineRoad: at the point on the
/// road nearest to 'sidePoint' it lays a T junction over the road (the road
/// itself is not cut or changed) and starts a new SplineRoad from the
/// junction's side arm, heading toward the side 'sidePoint' is on.
///
/// Used by the "Create Branches" button on SplineRoad; the new road is a
/// normal SplineRoad, so drag its knots to send it wherever it should go.
public static class RoadBranch
{
    public const string PointName = "BranchPoint";

    public static void Create(SplineRoad road, Vector3 sidePoint, float length,
                              out RoadJunction junction, out SplineRoad branch)
    {
        junction = null;
        branch = null;

        var container = road.GetComponent<SplineContainer>();
        if (container == null) return;

        // The road's spline closest to the point, and where on it.
        Transform roadTransform = road.transform;
        float3 local = (float3)roadTransform.InverseTransformPoint(sidePoint);
        Spline best = null;
        float bestDistance = float.MaxValue, bestT = 0f;
        float3 bestPoint = float3.zero;

        foreach (var spline in container.Splines)
        {
            if (spline == null || spline.Count < 2) continue;
            float distance = SplineUtility.GetNearestPoint(spline, local, out float3 nearest, out float t);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = spline;
                bestT = t;
                bestPoint = nearest;
            }
        }
        if (best == null) return;

        // Everything on the road's surface height, like SplineRoad lays it.
        float height = road.keepFlat ? roadTransform.position.y : roadTransform.TransformPoint((Vector3)bestPoint).y;
        Vector3 centre = roadTransform.TransformPoint((Vector3)bestPoint);
        centre.y = height;

        Vector3 along = roadTransform.TransformDirection((Vector3)best.EvaluateTangent(bestT));
        along.y = 0f;
        if (along.sqrMagnitude < 1e-6f) return;
        along.Normalize();

        // Which side of the road the point is on decides where the branch goes.
        Vector3 right = Vector3.Cross(Vector3.up, along);
        Vector3 toPoint = sidePoint - centre;
        Vector3 outward = Vector3.Dot(toPoint, right) >= 0f ? right : -right;

        Material roadMaterial = road.GetComponent<MeshRenderer>().sharedMaterial;
        Transform parent = roadTransform.parent;

        // ---- the T junction, laid over the road ----
        var junctionObject = new GameObject("Junction");
        junctionObject.transform.SetParent(parent, false);
        junctionObject.transform.position = centre;
        junctionObject.AddComponent<MeshFilter>();
        junctionObject.AddComponent<MeshRenderer>().sharedMaterial = roadMaterial;
        junction = junctionObject.AddComponent<RoadJunction>();
        junction.width = road.width;
        junction.heightOffset = road.heightOffset + 0.005f; // just above the road it covers

        float armDistance = junction.DefaultArmDistance;
        junction.AddArm(AngleOf(along), armDistance);
        junction.AddArm(AngleOf(-along), armDistance);
        junction.AddArm(AngleOf(outward), armDistance);
        junction.AddHub();
        junction.Rebuild();

        // ---- the new road, starting at the side arm ----
        var branchObject = new GameObject("Branch Road");
        branchObject.transform.SetParent(parent, false);
        branchObject.transform.position = centre + outward * armDistance;

        var branchContainer = branchObject.AddComponent<SplineContainer>();
        var branchSpline = new Spline();
        branchSpline.Add(new BezierKnot(float3.zero), TangentMode.AutoSmooth);
        branchSpline.Add(new BezierKnot((float3)(outward * Mathf.Max(1f, length))), TangentMode.AutoSmooth);
        branchContainer.Spline = branchSpline;

        branchObject.AddComponent<MeshFilter>();
        branchObject.AddComponent<MeshRenderer>().sharedMaterial = roadMaterial;
        branch = branchObject.AddComponent<SplineRoad>();
        branch.width = road.width;
        branch.textureLength = road.textureLength;
        branch.segmentLength = road.segmentLength;
        branch.keepFlat = road.keepFlat;
        branch.heightOffset = road.heightOffset;
        branch.Rebuild();
    }

    /// Degrees around Y, 0 = +Z, clockwise seen from above - the angle
    /// RoadJunction.AddArm expects (the junction itself isn't rotated).
    private static float AngleOf(Vector3 direction)
    {
        return Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
    }
}
