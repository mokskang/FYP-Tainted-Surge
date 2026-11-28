using UnityEngine;

/// Soil boss.
///  1. Burrow: sinks into the ground (nothing can hit it there), follows
///     the player from below, and bursts out under their feet - marked a
///     moment before. It leaves a pit that slows for 3 s.
///  2. Triple charge: three quick charges at the player, one after another.
public class SoilBoss : BossBehaviour
{
    [Header("1. Burrow")]
    public float sinkSeconds = 0.5f;
    [Tooltip("Seconds under the ground before it comes up.")]
    public float underSeconds = 1.6f;
    [Tooltip("Seconds before coming up that the spot is fixed and marked.")]
    public float warnSeconds = 1f;
    public float eruptRadius = 2.6f;
    public float eruptDamageMult = 1.5f;
    public float pitRadius = 3.2f;
    public float pitSeconds = 3f;
    [Tooltip("Move speed multiplier in the pit.")]
    public float pitSlow = 0.5f;

    [Header("2. Triple charge")]
    public int charges = 3;
    public float chargeWindUp = 0.45f;
    public float chargeSpeedMult = 6.5f;
    public float chargeDistance = 24f;
    public float chargeRest = 0.3f;
    public float chargeDamageMult = 1.5f;

    public bool Underground { get; private set; }

    private Vector3 spot;
    private bool marked;
    private GameObject mark;
    private Vector3 baseScale;
    private float baseDamage;

    private int done;
    private int stage;          // 0 winding up, 1 charging, 2 resting
    private float stageTime, travelled;
    private Vector3 chargeDir;

    protected override void Begin(int act)
    {
        baseScale = transform.localScale;
        baseDamage = self.contactDamage;
        if (act == 1) { marked = false; return; }
        done = 0; stage = 0; stageTime = 0f;
    }

    protected override bool Tick(int act, Vector3 toPlayer, float distance, ref bool holds)
    {
        return act == 1 ? Burrow() : Charge(toPlayer);
    }

    private bool Burrow()
    {
        if (t < sinkSeconds)
        {
            transform.localScale = baseScale * Mathf.Lerp(1f, 0.15f, t / sinkSeconds);
            return false;
        }
        if (!Underground) GoUnder(true);

        float up = sinkSeconds + underSeconds;
        if (!marked && t >= up - warnSeconds && player != null)
        {
            marked = true;
            spot = OnGround(player.position);
            mark = BossFx.Disc(spot, eruptRadius, Color.Lerp(color, Color.black, 0.5f), "BurrowWarning");
        }
        if (t < up) return false;

        // out it comes
        if (!marked) spot = player != null ? OnGround(player.position) : OnGround(transform.position);
        if (mark != null) Destroy(mark);
        Vector3 p = spot; p.y = transform.position.y;
        transform.position = p;
        GoUnder(false);
        transform.localScale = baseScale;
        HurtPlayerWithin(spot, eruptRadius, baseDamage * eruptDamageMult);
        BossZone.Create(spot, pitRadius, pitSeconds, Color.Lerp(color, Color.black, 0.6f), 0f, pitSlow, "SoilPit");
        return true;
    }

    /// Under the ground it can't be seen, hit or touched.
    private void GoUnder(bool under)
    {
        Underground = under;
        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = !under;
        gameObject.tag = under ? "Untagged" : "Enemy";
        self.contactDamage = under ? 0f : baseDamage;
    }

    /// It is charging right now: BossGait rolls the body like a boulder.
    public bool Rolling { get; private set; }

    private bool Charge(Vector3 toPlayer)
    {
        stageTime += Time.deltaTime;
        if (stage == 0)
        {
            self.TurnToward(toPlayer);
            float k = Mathf.Clamp01(stageTime / chargeWindUp);
            transform.localScale = baseScale * Mathf.Lerp(1f, 1.2f, k);
            if (stageTime < chargeWindUp) return false;
            chargeDir = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : transform.forward;
            travelled = 0f;
            self.contactDamage = baseDamage * chargeDamageMult;
            stage = 1;
            Rolling = true;
            return false;
        }
        if (stage == 1)
        {
            Vector3 before = transform.position;
            self.Step(chargeDir, self.moveSpeed * chargeSpeedMult);
            Vector3 moved = Flat(transform.position - before);
            travelled += moved.magnitude;
            bool atFence = Vector3.Distance(Flat(transform.position), Flat(ArenaCenter)) > ArenaRadius - 1f
                           && Vector3.Dot(Flat(transform.position - ArenaCenter), chargeDir) > 0f;
            if (travelled < chargeDistance && moved.sqrMagnitude > 0f && !atFence) return false;
            self.contactDamage = baseDamage;
            transform.localScale = baseScale;
            Rolling = false;
            stage = 2; stageTime = 0f;
            return false;
        }
        if (stageTime < chargeRest) return false;
        done++;
        stage = 0; stageTime = 0f;
        return done >= charges;
    }

    protected override void End(int act)
    {
        Rolling = false;
        transform.localScale = baseScale;
        self.contactDamage = baseDamage;
    }

    private void OnDestroy()
    {
        if (mark != null) Destroy(mark);
    }
}
