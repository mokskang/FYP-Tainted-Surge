using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// The way to what the mission wants next, drawn on the ground: a line of light from the player's feet along the
/// walkable route (round buildings, over bridges) to the nearest thing to deal with, with points of light running
/// along it toward it.
///   the way out, once it is open (Level 1's manhole)
///   the nearest pollution source still standing (Level 3)
///   the nearest altar that can be repaired (Level 2; Level 3 once its sources are gone)
/// Only the first 'shownLength' metres are drawn, fading out; near the goal it goes. Not in the level of waves.
/// Made for every level by SystemsBootstrap.
public class ObjectivePointer : MonoBehaviour
{
    public Color color = new Color(0.55f, 1f, 0.75f);
    [Tooltip("How much of the way is drawn, in metres from the player.")]
    public float shownLength = 28f;
    [Tooltip("Nearer the goal than this, nothing is drawn.")]
    public float hideWithin = 7f;
    public float width = 0.4f;
    [Tooltip("How high over the ground the line lies.")]
    public float lift = 0.3f;
    public int runners = 3;
    public float runnerSpeed = 14f;

    private Transform player;
    private LineRenderer line;
    private readonly List<Transform> dots = new List<Transform>();
    private readonly List<Vector3> route = new List<Vector3>();   // from the player's feet to the goal
    private readonly Vector3[] corners = new Vector3[64];
    private NavMeshPath path;
    private float replan;
    private bool has;

    public static void EnsureExists()
    {
        if (FindObjectOfType<ObjectivePointer>() != null) return;
        new GameObject("ObjectivePointer").AddComponent<ObjectivePointer>();
    }

    private void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
        Material glow = Resources.Load<Material>("ShardTrail");

        line = gameObject.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.sharedMaterial = glow;
        line.widthMultiplier = width;
        line.numCapVertices = 4;
        line.numCornerVertices = 3;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.08f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
        line.colorGradient = fade;
        line.enabled = false;

        for (int i = 0; i < Mathf.Max(0, runners); i++)
        {
            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = "Runner";
            Destroy(dot.GetComponent<Collider>());
            dot.transform.SetParent(transform, false);
            dot.transform.localScale = Vector3.one * (width * 1.5f);
            var rend = dot.GetComponent<Renderer>();
            if (glow != null)
            {
                var own = new Material(glow);
                own.SetColor("_Color", color * 1.6f);
                rend.sharedMaterial = own;
            }
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            dot.SetActive(false);
            dots.Add(dot.transform);
        }
    }

    /// What the mission wants next, nearest first. False: nothing to point at.
    private bool Goal(out Vector3 goal)
    {
        goal = Vector3.zero;
        var level = LevelManager.Instance;
        if (player == null || level == null || level.Finished || WaveDirector.Instance != null) return false;

        if (level.Exit != null && level.Exit.IsOpen)
        {
            if (level.Exit.PlayerEntered) return false;
            goal = level.Exit.transform.position;
            return true;
        }

        float best = float.MaxValue;
        foreach (PollutionSource source in PollutionSource.All)
        {
            if (source == null) continue;
            float d = (source.transform.position - player.position).sqrMagnitude;
            if (d < best) { best = d; goal = source.transform.position; }
        }
        if (best < float.MaxValue) return true;

        foreach (Altar altar in Altar.All)
        {
            if (altar == null || altar.decorative || altar.locked || altar.IsRepaired) continue;
            float d = (altar.transform.position - player.position).sqrMagnitude;
            if (d < best) { best = d; goal = altar.transform.position; }
        }
        return best < float.MaxValue;
    }

    private void Plan()
    {
        Vector3 goal;
        has = Goal(out goal);
        route.Clear();
        if (!has) return;

        Vector3 feet = player.position;
        feet.y = PlayerMove.FeetY(player);
        route.Add(feet);
        // Along the walkable ground where there is some (the goal itself often stands just off it); straight otherwise.
        NavMeshHit from, to;
        if (path == null) path = new NavMeshPath();
        if (NavMesh.SamplePosition(feet, out from, 3f, NavMesh.AllAreas) && NavMesh.SamplePosition(goal, out to, 10f, NavMesh.AllAreas) &&
            NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) && path.status != NavMeshPathStatus.PathInvalid)
        {
            int n = path.GetCornersNonAlloc(corners);
            for (int i = 1; i < n; i++) route.Add(corners[i]);
        }
        else
        {
            goal.y = feet.y;
            route.Add(goal);
        }
    }

    private void Update()
    {
        replan -= Time.deltaTime;
        if (replan <= 0f) { replan = 0.35f; Plan(); }

        if (!has || route.Count < 2 || player == null) { Show(false); return; }

        // It starts at the player's feet as they are now, not as they were when the way was worked out.
        Vector3 feet = player.position;
        feet.y = PlayerMove.FeetY(player);
        route[0] = feet;

        float whole = 0f;
        for (int i = 1; i < route.Count; i++) whole += Vector3.Distance(route[i - 1], route[i]);
        if (whole <= hideWithin) { Show(false); return; }

        // The first stretch of it only, stopping short of the goal.
        float drawn = Mathf.Min(shownLength, whole - hideWithin * 0.5f);
        int count = 0;
        float gone = 0f;
        line.positionCount = route.Count;
        line.SetPosition(count++, route[0] + Vector3.up * lift);
        for (int i = 1; i < route.Count && gone < drawn; i++)
        {
            float step = Vector3.Distance(route[i - 1], route[i]);
            if (step <= 0.001f) continue;
            Vector3 end = gone + step <= drawn ? route[i] : Vector3.Lerp(route[i - 1], route[i], (drawn - gone) / step);
            line.SetPosition(count++, end + Vector3.up * lift);
            gone += step;
        }
        line.positionCount = count;
        Show(count >= 2);

        // Points of light running along it, away from the player.
        for (int i = 0; i < dots.Count; i++)
        {
            float at = (Time.time * runnerSpeed + drawn * i / Mathf.Max(1, dots.Count)) % Mathf.Max(0.5f, drawn);
            dots[i].position = Along(at) + Vector3.up * lift;
            float k = at / Mathf.Max(0.5f, drawn);
            dots[i].localScale = Vector3.one * (width * 1.5f * Mathf.Sin(k * Mathf.PI));   // out of nothing, back to nothing
        }
    }

    /// The point 'distance' along the way from the player.
    private Vector3 Along(float distance)
    {
        for (int i = 1; i < route.Count; i++)
        {
            float step = Vector3.Distance(route[i - 1], route[i]);
            if (distance <= step || i == route.Count - 1) return Vector3.Lerp(route[i - 1], route[i], step > 0.001f ? Mathf.Clamp01(distance / step) : 0f);
            distance -= step;
        }
        return route[route.Count - 1];
    }

    private void Show(bool on)
    {
        if (line != null && line.enabled != on) line.enabled = on;
        foreach (Transform dot in dots)
            if (dot != null && dot.gameObject.activeSelf != on) dot.gameObject.SetActive(on);
    }
}
