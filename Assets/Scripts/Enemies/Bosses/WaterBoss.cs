using UnityEngine;

/// Water boss.
///  1. Bursting bubbles: a bubble swells under the player's feet and bursts,
///     hurting whoever is on it and throwing droplets out all round, which
///     splash where they land. Several, one after another.
///  2. Water jet: a long jet of water that swings round after the player
///     for a while; standing in it hurts.
public class WaterBoss : BossBehaviour
{
    [Header("1. Bursting bubbles")]
    public int bubbles = 4;
    public float bubbleEvery = 0.9f;
    [Tooltip("Seconds a bubble swells before it bursts.")]
    public float bubbleFuse = 0.8f;
    public float bubbleRadius = 2f;
    public float bubbleDamageMult = 1f;
    public int droplets = 6;
    public float dropletReach = 3.8f;
    public float dropletRadius = 1.1f;
    public float dropletDamageMult = 0.5f;

    [Header("2. Water jet")]
    [Tooltip("Seconds the thin warning jet shows before the real one.")]
    public float jetWarn = 0.7f;
    public float jetSeconds = 5f;
    public float jetWidth = 1.4f;
    [Tooltip("Degrees a second it can swing after the player.")]
    public float jetTurnSpeed = 40f;
    [Tooltip("Damage per touch (four times a second), x its touch damage.")]
    public float jetDamageMult = 0.4f;

    private int made;
    private GameObject jet;
    private float jetAngle, jetTick;

    protected override void Begin(int act)
    {
        if (act == 1) { made = 0; return; }
        Vector3 d = player != null ? Flat(player.position - transform.position) : transform.forward;
        jetAngle = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        jet = GameObject.CreatePrimitive(PrimitiveType.Cube);
        jet.name = "WaterJet";
        var col = jet.GetComponent<Collider>();
        if (col != null) Destroy(col);
        BossFx.Paint(jet, Color.Lerp(color, Color.white, 0.5f));
        jetTick = 0f;
        PlaceJet(0.15f);
    }

    private float JetLength { get { return ArenaRadius * 2f; } }

    private void PlaceJet(float width)
    {
        Vector3 dir = Turn(Vector3.forward, jetAngle);
        Vector3 from = OnGround(transform.position) + Vector3.up * 0.7f;
        jet.transform.position = from + dir * (JetLength * 0.5f);
        jet.transform.rotation = Quaternion.Euler(0f, jetAngle, 0f);
        jet.transform.localScale = new Vector3(width, Mathf.Min(width, 0.6f), JetLength);
    }

    protected override bool Tick(int act, Vector3 toPlayer, float distance, ref bool holds)
    {
        if (act == 1)
        {
            if (made < bubbles && t >= made * bubbleEvery && player != null)
            {
                WaterBubble.Create(OnGround(player.position), this);
                made++;
            }
            holds = false;                       // keeps chasing while the bubbles come
            return made >= bubbles && t >= (bubbles - 1) * bubbleEvery + 0.3f;
        }

        // swing toward the player, no faster than jetTurnSpeed
        if (toPlayer.sqrMagnitude > 0.0001f)
        {
            float want = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
            float delta = Mathf.DeltaAngle(jetAngle, want);
            float max = jetTurnSpeed * Time.deltaTime * (t < jetWarn ? 3f : 1f);   // the warning jet aims quickly
            jetAngle += Mathf.Clamp(delta, -max, max);
        }
        transform.rotation = Quaternion.Euler(0f, jetAngle, 0f);
        bool live = t >= jetWarn;
        PlaceJet(live ? jetWidth : 0.15f);

        if (live && player != null)
        {
            jetTick -= Time.deltaTime;
            Vector3 dir = Turn(Vector3.forward, jetAngle);
            Vector3 rel = Flat(player.position - transform.position);
            float along = Vector3.Dot(rel, dir);
            float off = (rel - dir * along).magnitude;
            if (jetTick <= 0f && along > 0f && along < JetLength && off <= jetWidth * 0.5f + 0.4f)
            {
                jetTick = 0.25f;
                var health = player.GetComponent<PlayerHealth>();
                if (health != null) health.TakeDamage(Damage * jetDamageMult);
            }
        }
        return t >= jetWarn + jetSeconds;
    }

    protected override void End(int act)
    {
        if (jet != null) Destroy(jet);
    }

    private void OnDestroy()
    {
        if (jet != null) Destroy(jet);
    }

    /// The bubble 'at' has burst.
    public void Burst(Vector3 at)
    {
        BossFx.HurtPlayerWithin(player, at, bubbleRadius, Damage * bubbleDamageMult);
        float first = Random.Range(0f, 360f);
        for (int i = 0; i < droplets; i++)
        {
            Vector3 to = at + Turn(Vector3.forward, first + 360f * i / droplets) * dropletReach;
            SludgeBlob.Launch(at + Vector3.up * 0.5f, to, 0.55f, 2f, dropletRadius, Damage * dropletDamageMult, null, Color.Lerp(color, Color.white, 0.4f), null);
        }
    }
}

/// A bubble swelling on the ground; bursts after the boss's fuse.
public class WaterBubble : MonoBehaviour
{
    private WaterBoss boss;
    private float age, fuse, radius;
    private GameObject ring;

    public static WaterBubble Create(Vector3 at, WaterBoss boss)
    {
        Color c = Color.Lerp(PollutionPalette.ColorOf(PollutionType.Water), Color.white, 0.4f);
        GameObject go = BossFx.Ball(at, 0.2f, c, "WaterBubble");
        var b = go.AddComponent<WaterBubble>();
        b.boss = boss; b.fuse = boss.bubbleFuse; b.radius = boss.bubbleRadius;
        b.ring = BossFx.Disc(at, boss.bubbleRadius, Color.Lerp(c, Color.black, 0.4f), "BubbleWarning");
        return b;
    }

    private void Update()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / fuse);
        transform.localScale = Vector3.one * Mathf.Lerp(0.4f, radius * 1.6f, k);
        if (age < fuse) return;
        if (ring != null) Destroy(ring);
        if (boss != null) boss.Burst(transform.position);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (ring != null) Destroy(ring);
    }
}
