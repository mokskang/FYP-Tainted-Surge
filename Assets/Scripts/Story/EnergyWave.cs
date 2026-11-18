using System.Collections.Generic;
using UnityEngine;

/// The wave of energy that sweeps over a level in the ending: a ring of
/// light on the ground, 'radius' out from where this object stands, with
/// a soft trail behind it and a curtain of light standing on its front.
/// Whoever owns it sets 'radius' every frame; the ring is rebuilt to match
/// (its width stays the same however big it gets).
///
/// The material is Resources/EndingWave (the GlowAdditive shader).
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class EnergyWave : MonoBehaviour
{
    public float radius;
    [Tooltip("How far the glow trails behind the front, in metres.")]
    public float trail = 26f;
    [Tooltip("Height of the curtain of light on the front.")]
    public float height = 16f;
    public int segments = 96;

    private Mesh mesh;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> triangles = new List<int>();

    public static EnergyWave Create(Vector3 at)
    {
        var go = new GameObject("EnergyWave");
        go.transform.position = at;
        var wave = go.AddComponent<EnergyWave>();
        var rend = go.GetComponent<MeshRenderer>();
        rend.sharedMaterial = Resources.Load<Material>("EndingWave");
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        if (rend.sharedMaterial == null) Debug.LogWarning("EnergyWave: no material 'EndingWave' in a Resources folder.");
        return wave;
    }

    private void Awake()
    {
        mesh = new Mesh();
        mesh.name = "EnergyWave";
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    private void LateUpdate()
    {
        Build();
    }

    private void Build()
    {
        int n = Mathf.Max(12, segments);
        float front = Mathf.Max(0.1f, radius);
        float back = Mathf.Max(0f, front - trail);
        float ahead = front + 2.5f;

        vertices.Clear(); colors.Clear(); triangles.Clear();
        Color gone = new Color(1f, 1f, 1f, 0f), full = Color.white, curtain = new Color(1f, 1f, 1f, 0.85f);

        // Five rings of corners: trail's end, front, just ahead (all on the ground), and the curtain's foot and top.
        for (int i = 0; i <= n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            vertices.Add(dir * back);  colors.Add(gone);
            vertices.Add(dir * front); colors.Add(full);
            vertices.Add(dir * ahead); colors.Add(gone);
            vertices.Add(dir * front); colors.Add(curtain);
            vertices.Add(dir * front + Vector3.up * height); colors.Add(gone);
        }
        for (int i = 0; i < n; i++)
        {
            int p = i * 5, q = (i + 1) * 5;
            Quad(p, p + 1, q + 1, q);           // the trail
            Quad(p + 1, p + 2, q + 2, q + 1);   // the leading edge
            Quad(p + 3, p + 4, q + 4, q + 3);   // the curtain
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        // Always drawn: the ring is far bigger than the screen.
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(ahead * 2f + 10f, height * 2f + 10f, ahead * 2f + 10f));
    }

    private void Quad(int a, int b, int c, int d)
    {
        triangles.Add(a); triangles.Add(b); triangles.Add(c);
        triangles.Add(a); triangles.Add(c); triangles.Add(d);
    }
}
