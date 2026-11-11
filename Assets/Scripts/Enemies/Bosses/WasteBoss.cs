using UnityEngine;

/// Waste boss.
///  1. Trash heaps: four heaps lobbed at the player, one every 0.5 s. A heap
///     hurts where it lands and then stays as an obstacle for 6 s.
///  2. Scrap burst: fast scrap flies out in 8 directions.
public class WasteBoss : BossBehaviour
{
    [Header("1. Trash heaps")]
    public int heaps = 4;
    public float heapEvery = 0.5f;
    public float heapFlight = 0.9f;
    public float heapRadius = 1.5f;
    public float heapDamageMult = 1.2f;
    public float heapSeconds = 6f;

    [Header("2. Scrap burst")]
    public int directions = 8;
    public float scrapSpeed = 16f;
    public float scrapDamageMult = 0.8f;
    [Tooltip("Seconds it gathers itself before the burst.")]
    public float burstWindUp = 0.6f;

    private int thrown;
    private bool burst;

    protected override void Begin(int act)
    {
        thrown = 0;
        burst = false;
    }

    protected override bool Tick(int act, Vector3 toPlayer, float distance, ref bool holds)
    {
        self.TurnToward(toPlayer);
        if (act == 1)
        {
            if (thrown < heaps && t >= thrown * heapEvery + 0.3f && player != null)
            {
                Vector3 to = OnGround(player.position);
                GameObject warn = BossFx.Disc(to, heapRadius, Color.Lerp(color, Color.black, 0.45f), "HeapWarning");
                Destroy(warn, heapFlight);
                SludgeBlob blob = SludgeBlob.Launch(OnGround(transform.position) + Vector3.up * 1.5f, to, heapFlight, 4f, heapRadius, Damage * heapDamageMult, null, color, null);
                blob.transform.localScale = Vector3.one * 1.4f;
                blob.onLand = at => TrashHeap.Create(at, heapRadius * 0.8f, heapSeconds, color);
                thrown++;
            }
            return thrown >= heaps && t >= (heaps - 1) * heapEvery + 0.8f;
        }

        if (!burst && t >= burstWindUp)
        {
            burst = true;
            float first = Random.Range(0f, 360f);
            for (int i = 0; i < directions; i++)
                BossShot.Fire(OnGround(transform.position) + Vector3.up * 0.8f, Turn(Vector3.forward, first + 360f * i / directions), scrapSpeed, 0.4f, Damage * scrapDamageMult, ArenaRadius * 2.2f, Color.Lerp(color, Color.gray, 0.4f), 0f, "Scrap");
        }
        return t >= burstWindUp + 0.5f;
    }
}

/// A heap of trash left on the ground: a solid obstacle the player has to
/// walk round. Sinks away after its time.
public class TrashHeap : MonoBehaviour
{
    private float life, age;
    private Vector3 full;

    public static TrashHeap Create(Vector3 at, float radius, float life, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);   // keeps its collider: it blocks the player
        go.name = "TrashHeap";
        go.transform.position = at + Vector3.up * 0.7f;
        go.transform.localScale = new Vector3(radius * 2f, 0.7f, radius * 2f);
        BossFx.Paint(go, Color.Lerp(color, Color.black, 0.25f));
        var h = go.AddComponent<TrashHeap>();
        h.life = life; h.full = go.transform.localScale;
        return h;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }
        float left = life - age;
        if (left < 0.4f) transform.localScale = new Vector3(full.x, full.y * left / 0.4f, full.z);
    }
}
