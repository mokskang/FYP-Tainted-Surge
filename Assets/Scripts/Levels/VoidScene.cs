using UnityEngine;

/// The black endless scene (Level 5).
///
///  - Endless: 'ground' (a big black slab with a collider) is kept under
///    the player, moved in steps of 'groundStep', so there is never an
///    edge to reach. Nothing on it shows that it moved.
///  - Moving: every few seconds a handful of thin white streaks of light
///    flash past, all the same way ('travelDirection'), which makes the
///    scene read as rushing along.
///
/// Set up: on any object in the scene; drag the ground slab into Ground
/// and a bright (emissive) white material into Streak Material.
public class VoidScene : MonoBehaviour
{
    [Header("Endless ground")]
    public Transform ground;
    [Tooltip("The ground jumps under the player in steps of this many metres.")]
    public float groundStep = 50f;

    [Header("Light streaks")]
    public Material streakMaterial;
    [Tooltip("The way every streak flies (on the ground plane).")]
    public Vector3 travelDirection = new Vector3(-1f, 0f, -0.35f);
    [Tooltip("Seconds between two bursts of streaks (random between the two).")]
    public Vector2 burstEvery = new Vector2(3f, 7f);
    [Tooltip("Streaks in one burst (random between the two).")]
    public Vector2Int streaksPerBurst = new Vector2Int(3, 7);
    [Tooltip("The streaks of one burst set off over this many seconds.")]
    public float burstSpread = 0.6f;
    [Tooltip("Metres a second.")]
    public float speed = 160f;
    public Vector2 length = new Vector2(14f, 40f);
    public Vector2 thickness = new Vector2(0.06f, 0.22f);
    [Tooltip("Streaks pass within this many metres either side of the player.")]
    public float sideRange = 32f;
    [Tooltip("How far before and past the player a streak flies.")]
    public float reach = 75f;
    [Tooltip("Height above the ground (random between the two); most stay low so they read as lines on the floor.")]
    public Vector2 height = new Vector2(0.05f, 3f);

    private Transform player;
    private float timer;

    private void Start()
    {
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
        timer = Random.Range(1f, 2.5f);   // the first burst soon after the level starts
    }

    private void Update()
    {
        if (player == null) return;

        if (ground != null && groundStep > 0f)
        {
            Vector3 g = ground.position;
            g.x = Mathf.Round(player.position.x / groundStep) * groundStep;
            g.z = Mathf.Round(player.position.z / groundStep) * groundStep;
            if (g != ground.position) ground.position = g;
        }

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = Random.Range(Mathf.Min(burstEvery.x, burstEvery.y), Mathf.Max(burstEvery.x, burstEvery.y));
        Burst();
    }

    private void Burst()
    {
        Vector3 dir = travelDirection;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.left;
        dir.Normalize();
        Vector3 side = new Vector3(-dir.z, 0f, dir.x);
        float groundY = PlayerMove.FeetY(player);

        int n = Random.Range(Mathf.Min(streaksPerBurst.x, streaksPerBurst.y), Mathf.Max(streaksPerBurst.x, streaksPerBurst.y) + 1);
        for (int i = 0; i < n; i++)
        {
            float len = Random.Range(length.x, length.y);
            float thick = Random.Range(thickness.x, thickness.y);
            // Mostly low: squaring the roll keeps most of them near the floor.
            float roll = Random.value;
            float y = groundY + Mathf.Lerp(height.x, height.y, roll * roll);

            Vector3 from = player.position + side * Random.Range(-sideRange, sideRange) - dir * (reach + len);
            from.y = y;

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "LightStreak";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                if (streakMaterial != null) rend.sharedMaterial = streakMaterial;
                else rend.material.color = Color.white;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
            go.transform.position = from;
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            go.transform.localScale = new Vector3(thick, thick, len);

            var streak = go.AddComponent<LightStreak>();
            streak.velocity = dir * speed * Random.Range(0.8f, 1.25f);
            streak.delay = Random.Range(0f, Mathf.Max(0f, burstSpread));
            streak.distance = (reach + len) * 2f;
        }
    }
}

/// One streak: waits 'delay', flies 'distance' along 'velocity', and goes.
public class LightStreak : MonoBehaviour
{
    public Vector3 velocity;
    public float delay;
    public float distance;

    private float travelled;
    private Renderer rend;

    private void Start()
    {
        rend = GetComponent<Renderer>();
        if (rend != null && delay > 0f) rend.enabled = false;
    }

    private void Update()
    {
        if (delay > 0f)
        {
            delay -= Time.deltaTime;
            if (delay > 0f) return;
            if (rend != null) rend.enabled = true;
        }

        Vector3 step = velocity * Time.deltaTime;
        transform.position += step;
        travelled += step.magnitude;
        if (travelled >= distance) Destroy(gameObject);
    }
}
