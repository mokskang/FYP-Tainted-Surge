using System.Collections.Generic;
using UnityEngine;

/// Air boss.
///  1. Acid spiral: fog spreads out from the middle of the arena in spiral arms across the
///     whole arena, leaving lanes between the arms. Touching fog hurts. It
///     all lasts 10 s; once the arms are out the boss chases again.
///  2. Toxic volleys: three volleys of three shots at the player, 1.5 s
///     apart, each volley 50% faster than the last, with a quick-fading trail.
public class AirBoss : BossBehaviour
{
    [Header("1. Acid spiral")]
    public float spiralSeconds = 10f;
    [Tooltip("Seconds the arms take to reach the arena wall.")]
    public float spiralGrowSeconds = 3f;
    public int arms = 3;
    [Tooltip("Turns each arm makes on its way out.")]
    public float turns = 1f;
    public float puffRadius = 1.2f;
    [Tooltip("Damage per touch (twice a second), x its touch damage.")]
    public float fogDamageMult = 0.5f;

    [Header("2. Toxic volleys")]
    public int volleys = 3;
    public float volleyEvery = 1.5f;
    public int shotsPerVolley = 3;
    public float fanAngle = 16f;
    public float shotSpeed = 8f;
    public float speedUpPerVolley = 1.5f;
    public float shotDamageMult = 0.8f;

    [Header("Haze (how the two attacks look)")]
    [Tooltip("The spiral's fog: thin, so the lanes between its arms and what stands in it can still be seen.")]
    public Color fogColorA = new Color(0.42f, 0.66f, 0.06f, 0.8f);
    public Color fogColorB = new Color(0.62f, 0.5f, 0.08f, 0.7f);
    [Tooltip("The shots: thicker and brighter than the fog - they are what has to be dodged.")]
    public Color shotColorA = new Color(0.6f, 1f, 0.1f, 0.9f);
    public Color shotColorB = new Color(0.95f, 0.9f, 0.2f, 0.8f);

    private HazeField fog;
    private Vector3 origin;
    private float baseAngle;
    private int placed, fired;
    private readonly List<Vector2> plan = new List<Vector2>();   // (distance out, angle) of every puff, nearest first

    protected override void Begin(int act)
    {
        if (act == 1)
        {
            origin = OnGround(ArenaCenter);          // the arms start in the middle of the arena
            baseAngle = Random.Range(0f, 360f);
            placed = 0;
            fog = null;   // (a spiral before this one fades out by itself)
            plan.Clear();
            float reach = Vector3.Distance(Flat(origin), Flat(ArenaCenter)) + ArenaRadius;
            float inner = 2.5f, step = puffRadius * 1.5f;
            // walk each arm outward in equal steps along its curve
            float r = inner;
            while (r < reach)
            {
                float angle = (r - inner) / (reach - inner) * 360f * turns * (reach / ArenaRadius);
                plan.Add(new Vector2(r, angle));
                float perRadian = (reach - inner) / (Mathf.Deg2Rad * 360f * turns * (reach / ArenaRadius));
                r += step / Mathf.Sqrt(1f + (r / perRadian) * (r / perRadian));
            }
        }
        else fired = 0;
    }

    protected override bool Tick(int act, Vector3 toPlayer, float distance, ref bool holds)
    {
        if (act == 1)
        {
            int due = Mathf.Min(plan.Count, Mathf.CeilToInt(plan.Count * Mathf.Clamp01(t / spiralGrowSeconds)));
            for (; placed < due; placed++)
                for (int a = 0; a < arms; a++)
                {
                    Vector3 at = origin + Turn(Vector3.forward, baseAngle + plan[placed].y + 360f * a / arms) * plan[placed].x;
                    if (Vector3.Distance(Flat(at), Flat(ArenaCenter)) > ArenaRadius) continue;   // nothing outside the fence
                    // What hurts is a zone as before; what is seen is haze lying over it (the zone's own solid disc is hidden).
                    BossZone zone = BossZone.Create(at, puffRadius, spiralSeconds - t, Color.Lerp(color, new Color(0.6f, 0.9f, 0.2f), 0.5f), Damage * fogDamageMult, 1f, "AcidFog", 1.2f);
                    var solid = zone.GetComponent<Renderer>();
                    if (solid != null) solid.enabled = false;
                    if (fog == null)
                    {
                        fog = HazeField.Create("AcidSpiralHaze", fogColorA, fogColorB);
                        // Thick and low, so where it lies reads as a shape on the ground.
                        fog.puffsPerSpot = 4.5f;
                        fog.height = new Vector2(0.3f, 1.1f);
                        fog.puffSize = new Vector2(2f, 2.7f);
                    }
                    fog.Add(at, puffRadius, spiralSeconds - t);
                }
            holds = t < spiralGrowSeconds;       // stands still while the arms grow
            return t >= spiralSeconds;
        }

        self.TurnToward(toPlayer);
        if (fired < volleys && t >= fired * volleyEvery + 0.4f)
        {
            Vector3 aim = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : transform.forward;
            float speed = shotSpeed * Mathf.Pow(speedUpPerVolley, fired);
            for (int i = 0; i < shotsPerVolley; i++)
            {
                float off = shotsPerVolley > 1 ? (i - (shotsPerVolley - 1) * 0.5f) * fanAngle : 0f;
                // A knot of thick haze (it leaves its own wisp behind, so the shot's usual trail of puffs is off).
                BossShot shot = BossShot.Fire(OnGround(transform.position) + Vector3.up * 0.8f, Turn(aim, off), speed, 0.45f, Damage * shotDamageMult, ArenaRadius * 2.2f, color, 0f, "ToxicShot");
                HazeBall.Attach(shot.gameObject, 0.75f, shotColorA, shotColorB);
            }
            fired++;
        }
        return fired >= volleys && t >= (volleys - 1) * volleyEvery + 0.9f;
    }
}
