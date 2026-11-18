using System.Collections.Generic;
using UnityEngine;

/// Makes a flat crack model read as a real fissure sunk into the ground,
/// without cutting the ground: in Play the model itself becomes an
/// invisible "hole" (a depth mask), and under it this builds the crack's
/// floor (the model's own glowing look, 'depth' lower) and its walls (a
/// dark band running down from the crack's outline). Seen from the
/// camera's angle the near wall hides part of the floor and the far wall
/// shows - the crack has depth.
///
/// How the hole works: the floor and walls are drawn first, then the mask
/// claims the depth at ground level, so the ground - drawn after - is
/// left out exactly where the crack is (see the DepthMask shader).
///
/// In the Editor (not playing) the model shows as it is, flat.
///
/// Needs the model's mesh to be readable (Read/Write on in its import
/// settings). Nothing is walkable-into: it is a look, the ground stays flat.
public class SunkenCrack : MonoBehaviour
{
    [Tooltip("Material with the TaintedSurge/DepthMask shader.")]
    public Material maskMaterial;
    [Tooltip("The crack's walls (dark rock).")]
    public Material wallMaterial;
    [Tooltip("How deep the crack is, in metres.")]
    public float depth = 1.6f;

    // Before the usual opaque objects (2000) and before the mask (1990).
    private const int InsideQueue = 1980;

    private readonly List<Object> made = new List<Object>();

    private void Start()
    {
        var filter = GetComponentInChildren<MeshFilter>();
        var rend = filter != null ? filter.GetComponent<MeshRenderer>() : null;
        if (filter == null || rend == null || filter.sharedMesh == null || maskMaterial == null) return;

        Mesh mesh = filter.sharedMesh;
        if (!mesh.isReadable)
        {
            Debug.LogWarning("SunkenCrack: '" + mesh.name + "' isn't readable - switch on Read/Write in the model's import settings. The crack stays flat.", this);
            return;
        }

        Transform model = filter.transform;
        // 'depth' metres straight down, in the model's own (scaled) space.
        Vector3 down = model.InverseTransformVector(Vector3.down * Mathf.Max(0.05f, depth));

        // The floor: the model's own look, lowered, drawn early.
        Material floorMaterial = new Material(rend.sharedMaterial);
        floorMaterial.renderQueue = InsideQueue;
        made.Add(floorMaterial);
        GameObject floor = Child("CrackFloor", model, mesh, floorMaterial);
        floor.transform.localPosition = down;

        // The walls: from the crack's outline down to the floor.
        Mesh wallMesh = BuildWalls(mesh, model, down);
        if (wallMesh != null)
        {
            made.Add(wallMesh);
            Material walls = wallMaterial != null ? new Material(wallMaterial) : new Material(rend.sharedMaterial);
            if (wallMaterial == null) walls.color = new Color(0.05f, 0.03f, 0.07f);
            walls.renderQueue = InsideQueue;
            made.Add(walls);
            Child("CrackWalls", model, wallMesh, walls);
        }

        // The hole: the model's own shape, drawing nothing.
        Child("CrackMask", model, mesh, maskMaterial);
        rend.enabled = false;
    }

    private void OnDestroy()
    {
        foreach (Object o in made)
            if (o != null) Destroy(o);
    }

    private GameObject Child(string childName, Transform parent, Mesh mesh, Material material)
    {
        var go = new GameObject(childName);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;   // it is under the ground, which would shade all of it
        return go;
    }

    /// A band from every outline edge of the crack's top face down to the
    /// floor. The outline: the edges that belong to only one upward-facing
    /// triangle.
    private Mesh BuildWalls(Mesh mesh, Transform model, Vector3 down)
    {
        Vector3[] v = mesh.vertices;
        int[] t = mesh.triangles;

        // Corners at the same spot count as one (a model is split along its texture seams).
        float cell = Mathf.Max(mesh.bounds.size.magnitude * 0.00002f, 1e-7f);
        var spots = new Dictionary<Vector3Int, int>();
        var id = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var key = new Vector3Int(Mathf.RoundToInt(v[i].x / cell), Mathf.RoundToInt(v[i].y / cell), Mathf.RoundToInt(v[i].z / cell));
            int first;
            if (!spots.TryGetValue(key, out first))
            {
                first = i;
                spots[key] = i;
            }
            id[i] = first;
        }

        // How many upward-facing triangles use each edge, and one way round it.
        var uses = new Dictionary<long, int>();
        var ends = new Dictionary<long, Vector2Int>();
        for (int i = 0; i + 2 < t.Length; i += 3)
        {
            Vector3 normal = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            if (normal.sqrMagnitude <= 0f) continue;
            if (Vector3.Dot(model.TransformDirection(normal).normalized, Vector3.up) < 0.5f) continue;

            for (int e = 0; e < 3; e++)
            {
                int p = t[i + e], q = t[i + (e + 1) % 3];
                int a = Mathf.Min(id[p], id[q]), b = Mathf.Max(id[p], id[q]);
                if (a == b) continue;
                long key = ((long)a << 32) | (uint)b;
                int n;
                uses.TryGetValue(key, out n);
                uses[key] = n + 1;
                ends[key] = new Vector2Int(p, q);
            }
        }

        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        foreach (var use in uses)
        {
            if (use.Value != 1) continue;
            Vector2Int end = ends[use.Key];
            Vector3 top0 = v[end.x], top1 = v[end.y];
            int first = vertices.Count;
            vertices.Add(top0); vertices.Add(top1); vertices.Add(top1 + down); vertices.Add(top0 + down);
            // Both faces, so the wall shows whichever way the outline runs.
            triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
            triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
            triangles.Add(first + 2); triangles.Add(first + 1); triangles.Add(first);
            triangles.Add(first + 3); triangles.Add(first + 2); triangles.Add(first);
        }
        if (vertices.Count == 0) return null;

        var walls = new Mesh();
        walls.name = "CrackWalls";
        walls.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        walls.SetVertices(vertices);
        walls.SetTriangles(triangles, 0);
        walls.RecalculateNormals();
        walls.RecalculateBounds();
        return walls;
    }
}
