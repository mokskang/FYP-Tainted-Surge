using UnityEngine;

/// How the level looks when it is badly polluted: each pollution has its
/// own effect around the player, switched on while its meter is at or
/// above 'threshold' (High, 60) and fading out by itself once it drops
/// back under:
///   Air - thick fog; Water - black bubbles rising off the ground and
///   popping; Waste - ash drifting down; Soil - cracks opening in the ground.
///
/// It follows the player; the particles stay where they appeared. A level
/// without one gets the PollutionEffects prefab from Resources at start
/// (SystemsBootstrap), so nothing needs placing in a scene.
public class PollutionAmbience : MonoBehaviour
{
    [Tooltip("An effect shows while its pollution is at least this.")]
    public float threshold = 60f;
    [Tooltip("...and stops once it has dropped this far below (so it doesn't flicker at the line).")]
    public float margin = 2f;

    public ParticleSystem[] air;
    public ParticleSystem[] water;
    public ParticleSystem[] waste;
    public ParticleSystem[] soil;

    private readonly bool[] on = new bool[PollutionManager.TypeCount];
    private Transform player;

    public bool IsOn(PollutionType type) { return on[(int)type]; }

    public static void EnsureExists()
    {
        if (FindObjectOfType<PollutionAmbience>() != null) return;
        var prefab = Resources.Load<GameObject>("PollutionEffects");
        if (prefab != null) Instantiate(prefab).name = "PollutionEffects";
    }

    private void Start()
    {
        // Nothing shows until its meter says so.
        foreach (PollutionType t in System.Enum.GetValues(typeof(PollutionType))) Set(t, false, true);
    }

    private void Update()
    {
        if (player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        if (player != null)
        {
            Vector3 at = player.position;
            at.y = PlayerMove.FeetY(player);
            transform.position = at;
        }

        var pm = PollutionManager.Instance;
        if (pm == null) return;
        foreach (PollutionType t in System.Enum.GetValues(typeof(PollutionType)))
        {
            float v = pm.Get(t);
            bool now = on[(int)t] ? v >= threshold - margin : v >= threshold;
            if (now != on[(int)t]) Set(t, now, false);
        }
    }

    private ParticleSystem[] Of(PollutionType t)
    {
        switch (t)
        {
            case PollutionType.Air: return air;
            case PollutionType.Water: return water;
            case PollutionType.Waste: return waste;
            default: return soil;
        }
    }

    private void Set(PollutionType t, bool show, bool force)
    {
        on[(int)t] = show;
        var systems = Of(t);
        if (systems == null) return;
        foreach (var ps in systems)
        {
            if (ps == null) continue;
            if (show) ps.Play(true);
            else ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);   // what is already out fades by itself
        }
    }
}
