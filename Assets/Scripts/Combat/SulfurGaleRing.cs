using System.Collections.Generic;
using UnityEngine;

/// What a blast of the Sulfur Gale leaves where it stopped: a ring of sulfur cloud that stays a moment, raining,
/// flickering with yellow-green points of light, and hurting every enemy that touches it each tick.
public class SulfurGaleRing : MonoBehaviour
{
    private float radius, wait, left, tick, damage, width, timer;
    private Color colour;
    private ParticleSystem clouds;
    private LineRenderer line;
    private Material lineLook;
    private float cloudsOwed, sparksOwed, rainOwed, age, total;

    private static readonly Color CloudDark = new Color(0.42f, 0.46f, 0.24f, 1f);
    private static readonly Color CloudPale = new Color(0.72f, 0.78f, 0.4f, 1f);

    /// 'wait' is how long the wave takes to get there: the ring begins then.
    public static SulfurGaleRing Create(Vector3 ground, float radius, float wait, float seconds, float tick, float damage, float width, Color colour)
    {
        var go = new GameObject("SulfurGaleRing");
        go.transform.position = ground;
        var ring = go.AddComponent<SulfurGaleRing>();
        ring.radius = radius;
        ring.wait = Mathf.Max(0f, wait);
        ring.left = Mathf.Max(0.1f, seconds);
        ring.total = ring.left;
        ring.tick = Mathf.Max(0.05f, tick);
        ring.damage = damage;
        ring.width = Mathf.Max(0.5f, width);
        ring.colour = colour;
        return ring;
    }

    private void Build()
    {
        // The clouds: soft puffs hanging over the ring (the haze look).
        var go = new GameObject("Clouds");
        go.transform.SetParent(transform, false);
        clouds = go.AddComponent<ParticleSystem>();
        clouds.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = clouds.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        var emission = clouds.emission;
        emission.enabled = false;
        var shape = clouds.shape;
        shape.enabled = false;
        var turn = clouds.rotationOverLifetime;
        turn.enabled = true;
        turn.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
        var fade = clouds.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.65f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var rend = go.GetComponent<ParticleSystemRenderer>();
        if (BossHaze.Material != null) rend.sharedMaterial = BossHaze.Material;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        clouds.Play();

        // A line of light on the ground where it hurts.
        Material glow = Resources.Load<Material>("ShardTrail");
        if (glow != null)
        {
            const int Points = 72;
            var ringObject = new GameObject("Line");
            ringObject.transform.SetParent(transform, false);
            ringObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            line = ringObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = true;
            line.alignment = LineAlignment.TransformZ;
            line.positionCount = Points;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            for (int i = 0; i < Points; i++)
            {
                float a = Mathf.PI * 2f * i / Points;
                line.SetPosition(i, transform.position + new Vector3(Mathf.Cos(a) * radius, 0.1f, Mathf.Sin(a) * radius));
            }
            line.startWidth = line.endWidth = width * 0.5f;
            lineLook = new Material(glow);
            line.sharedMaterial = lineLook;
        }
    }

    private Vector3 OnRing(float off)
    {
        float a = Random.Range(0f, Mathf.PI * 2f);
        float r = radius + Random.Range(-off, off);
        return transform.position + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
    }

    private void Update()
    {
        if (wait > 0f) { wait -= Time.deltaTime; if (wait > 0f) return; Build(); }

        age += Time.deltaTime;
        left -= Time.deltaTime;
        bool over = left <= 0f;
        float shown = over ? 0f : Mathf.Clamp01(Mathf.Min(age / 0.15f, left / 0.35f));
        if (lineLook != null)
        {
            Color c = colour * (0.22f * shown * (0.8f + 0.2f * Mathf.Sin(Time.time * 30f)));
            c.a = 1f;
            lineLook.SetColor("_Color", c);
        }
        if (over)
        {
            if (left <= -1.6f) Destroy(gameObject);   // (the last puffs have faded)
            return;
        }

        float round = radius / 15f;   // (as thick for a blast of any size as for one 15 m wide)
        cloudsOwed += 55f * round * Time.deltaTime;
        while (cloudsOwed >= 1f)
        {
            cloudsOwed -= 1f;
            var p = new ParticleSystem.EmitParams();
            p.position = OnRing(width * 0.4f) + Vector3.up * Random.Range(2.2f, 4.2f);
            p.velocity = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-0.1f, 0.3f), Random.Range(-0.4f, 0.4f));
            p.startLifetime = Mathf.Min(Random.Range(0.8f, 1.4f), left + 0.5f);
            p.startSize = Random.Range(2.6f, 4.4f);
            p.rotation = Random.Range(0f, 360f);
            Color c = Color.Lerp(CloudDark, CloudPale, Random.value);
            c.a = Random.Range(0.45f, 0.7f);
            p.startColor = c;
            clouds.Emit(p, 1);
        }

        // Rain out of them, and the points of light: here one instant, gone the next.
        Color bright = colour, pale = Color.Lerp(colour, Color.white, 0.5f);
        rainOwed += 90f * round * Time.deltaTime;
        while (rainOwed >= 1f)
        {
            rainOwed -= 1f;
            SparkPool.Burst(OnRing(width * 0.45f) + Vector3.up * Random.Range(2f, 3.2f), Vector3.down, 4f, 1,
                            new Vector2(9f, 14f), new Vector2(0.05f, 0.09f), new Vector2(0.18f, 0.28f), CloudPale, bright * 0.6f, 0f);
        }
        sparksOwed += 140f * round * Time.deltaTime;
        while (sparksOwed >= 1f)
        {
            sparksOwed -= 1f;
            SparkPool.Burst(OnRing(width * 0.5f) + Vector3.up * Random.Range(0.2f, 4f), Vector3.up, 80f, 1,
                            new Vector2(0f, 0.6f), new Vector2(0.12f, 0.3f), new Vector2(0.05f, 0.14f), bright, pale, 0f);
        }

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = tick;

        Vector3 here = transform.position;
        List<GameObject> all = EnemyChase.Tagged();
        for (int i = 0; i < all.Count; i++)
        {
            GameObject e = all[i];
            if (e == null) continue;
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null || chase.IsDead) continue;
            Vector3 d = e.transform.position - here;
            d.y = 0f;
            if (Mathf.Abs(d.magnitude - radius) > width * 0.5f + chase.bodyRadius) continue;
            chase.TakeDamage(damage, false);
        }
    }

    private void OnDestroy()
    {
        if (lineLook != null) Destroy(lineLook);
    }
}
