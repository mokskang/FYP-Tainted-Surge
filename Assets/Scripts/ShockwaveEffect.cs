using UnityEngine;

/// A flat expanding ring, laid on the ground plane rather than facing the
/// camera - the camera here is at a fixed angle, not a straight top-down
/// orthographic view, so a shape meant to read as "on the floor" has to
/// actually lie flat (rotated 90 on X) instead of standing upright.
public class ShockwaveEffect : MonoBehaviour
{
    public static void Spawn(Vector3 pos, float maxRadius, float duration, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "Shockwave";
        Destroy(go.GetComponent<Collider>());

        go.transform.position = pos + Vector3.up * 0.05f;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = Vector3.one * 0.01f;

        var rend = go.GetComponent<Renderer>();
        if (material != null) rend.material = material;

        var runner = go.AddComponent<ShockwaveEffect>();
        runner.maxRadius = maxRadius;
        runner.duration = duration;
    }

    private float maxRadius;
    private float duration;
    private float t;
    private Renderer rend;
    private Color baseColor;

    private void Awake()
    {
        rend = GetComponent<Renderer>();
        if (rend != null) baseColor = rend.material.color;
    }

    private void Update()
    {
        t += Time.deltaTime;
        float p = Mathf.Clamp01(t / duration);

        float scale = Mathf.Lerp(0.01f, maxRadius * 2f, p);
        transform.localScale = new Vector3(scale, scale, 1f);

        if (rend != null)
            rend.material.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * (1f - p));

        if (t >= duration) Destroy(gameObject);
    }
}
