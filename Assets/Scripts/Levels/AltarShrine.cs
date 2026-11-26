using UnityEngine;

/// The look of an altar made of three stone models: the pillars it stands
/// on, a ring floating over them and a ball. Altar builds it (when it has
/// been given the three models) and tells it how the repair is going.
///
///  - Not repaired: the ring hangs over the pillars, slowly rising and
///    sinking as if breathing; the ball sleeps in its middle.
///  - Being repaired: the ring starts to turn, faster the further the
///    repair has got, and a light grows in it.
///  - Repaired: rings of light burst out along the ground, the ball swings
///    out of the ring and circles it, trailing light; the ring turns
///    steadily, motes of light rise round the altar and a soft light stays
///    on. A ring of light goes out again every few seconds.
///
/// Everything is measured from the models themselves (their size and
/// middle), so it does not depend on where their pivots happen to be.
public class AltarShrine : MonoBehaviour
{
    [Header("Not repaired")]
    [Tooltip("How far the ring rises and sinks, and how many seconds one breath takes.")]
    public float bobHeight = 0.45f;
    public float bobSeconds = 4.5f;
    [Tooltip("Degrees a second the ring turns while it is being repaired (at the end of the repair).")]
    public float repairSpin = 70f;

    [Header("Repaired")]
    public float ringSpin = 40f;
    [Tooltip("Seconds the ball takes for one turn round the ring, and how far outside the ring it flies (x the ball's own size).")]
    public float orbitSeconds = 3.2f;
    public float orbitGap = 0.9f;
    [Tooltip("How much the ball rises and falls on its way round.")]
    public float orbitWave = 0.5f;
    public Color glow = new Color(0.45f, 1f, 0.72f);
    [Tooltip("Rings of light along the ground: how far they reach, how long one lasts, and how often one goes out after the first burst.")]
    public float pulseReach = 11f;
    public float pulseSeconds = 1.5f;
    public float pulseEvery = 4f;

    private Transform ring, ball;         // holders at the models' middles (the models hang inside them)
    private Vector3 ringHome;             // the ring's middle at rest, in this object's space
    private float ringRadius = 1f, ballRadius = 0.3f, groundY;
    private float progress, repairedFor = -1f, ringAngle, orbitAngle, phase;
    private bool repairing;
    private Light lamp;
    private ParticleSystem motes;
    private TrailRenderer trail;
    private LineRenderer[] pulses;
    private float[] pulseAge;
    private float nextPulse;
    private Material glowMaterial;

    /// Puts the three models up. 'ringLift' is how far the ring's middle is
    /// above the pillars' middle (in metres at scale 1).
    public void Build(GameObject pillarsModel, GameObject ringModel, GameObject ballModel,
                      float pillarsScale, float ringScale, float ballScale, float ringLift, float overall)
    {
        phase = Random.Range(0f, 10f);
        Quaternion upright = Quaternion.Euler(-90f, 0f, 0f);   // the models are made lying on their backs
        groundY = transform.position.y;

        // The pillars: standing on the altar's own spot.
        GameObject pillars = Instantiate(pillarsModel, transform.position, transform.rotation * upright, transform);
        pillars.name = "Pillars";
        pillars.transform.localScale = Vector3.one * (pillarsScale * overall);
        Bounds pb = BoundsOf(pillars);
        pillars.transform.position += new Vector3(transform.position.x - pb.center.x, groundY - pb.min.y, transform.position.z - pb.center.z);
        pb = BoundsOf(pillars);

        // Something to walk into.
        var block = gameObject.AddComponent<BoxCollider>();
        block.center = transform.InverseTransformPoint(pb.center);
        block.size = new Vector3(pb.size.x * 0.8f, pb.size.y, pb.size.z * 0.8f);

        // The ring, its middle over the pillars' middle.
        Vector3 ringAt = new Vector3(pb.center.x, pb.center.y + ringLift * overall, pb.center.z);
        ring = Hang(ringModel, "Ring", ringScale * overall, upright, ringAt, out Bounds rb);
        ringRadius = Mathf.Max(rb.extents.x, rb.extents.z);
        ringHome = transform.InverseTransformPoint(ringAt);

        // The ball, asleep in the ring's middle.
        ball = Hang(ballModel, "Ball", ballScale * overall, upright, ringAt, out Bounds bb);
        ballRadius = Mathf.Max(bb.extents.x, Mathf.Max(bb.extents.y, bb.extents.z));

        BuildLight();
    }

    /// A holder at 'at' with the model inside it, the model's middle on the holder.
    private Transform Hang(GameObject model, string name, float scale, Quaternion upright, Vector3 at, out Bounds bounds)
    {
        var holder = new GameObject(name).transform;
        holder.SetParent(transform, false);
        holder.position = at;
        GameObject made = Instantiate(model, at, transform.rotation * upright, holder);
        made.transform.localScale = Vector3.one * scale;
        bounds = BoundsOf(made);
        made.transform.position += at - bounds.center;
        bounds.center = at;
        return holder;
    }

    private static Bounds BoundsOf(GameObject go)
    {
        var rends = go.GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        Bounds b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
        return b;
    }

    /// How the repair stands (0-1), and whether it is going on right now.
    public void SetRepair(float amount, bool going)
    {
        progress = amount;
        repairing = going;
    }

    /// The repair is done: the burst, and the altar comes alive.
    public void Celebrate()
    {
        if (repairedFor >= 0f) return;
        repairedFor = 0f;
        orbitAngle = Random.Range(0f, Mathf.PI * 2f);
        BuildMotes();
        BuildTrail();
        BuildPulses();
        // The first burst: three rings one after another.
        for (int i = 0; i < pulses.Length; i++) pulseAge[i] = -0.28f * i;
        nextPulse = pulseEvery;
        CameraFollow.Shake(0.35f, 0.4f);
    }

    private void Update()
    {
        if (ring == null) return;
        float dt = Time.deltaTime, t = Time.time + phase;
        bool done = repairedFor >= 0f;
        if (done) repairedFor += dt;
        float alive = done ? Mathf.SmoothStep(0f, 1f, repairedFor / 1.6f) : 0f;

        // The ring: breathing up and down; turning once the repair is under way.
        float breath = Mathf.Sin(t * Mathf.PI * 2f / Mathf.Max(0.5f, bobSeconds));
        float spin = done ? ringSpin : repairing ? repairSpin * Mathf.Lerp(0.2f, 1f, progress) : 0f;
        ringAngle += spin * dt;
        Vector3 ringAt = transform.TransformPoint(ringHome) + Vector3.up * (breath * bobHeight * (done ? 0.5f : 1f));
        ring.position = ringAt;
        // A slight sway while it sleeps, level once it is whole.
        float sway = done ? 0f : 3.5f;
        ring.rotation = transform.rotation * Quaternion.Euler(Mathf.Sin(t * 0.7f) * sway, ringAngle, Mathf.Cos(t * 0.55f) * sway);

        // The ball: in the ring's middle, then out and round it.
        float reach = (ringRadius + ballRadius * (1f + orbitGap)) * alive;
        if (done) orbitAngle += Mathf.PI * 2f / Mathf.Max(0.3f, orbitSeconds) * dt * Mathf.Lerp(0.3f, 1f, alive);
        Vector3 ballAt = ringAt + new Vector3(Mathf.Cos(orbitAngle), 0f, Mathf.Sin(orbitAngle)) * reach
                       + Vector3.up * (Mathf.Sin(orbitAngle * 2f) * orbitWave * alive);
        ball.position = ballAt;
        if (done) ball.Rotate(new Vector3(40f, 110f, 25f) * dt, Space.World);
        if (trail != null) trail.emitting = alive > 0.25f;

        // The light: grows with the repair, full and gently pulsing after.
        if (lamp != null)
        {
            float level = done ? 1f + 0.15f * Mathf.Sin(t * 2.2f) : progress * (repairing ? 0.7f + 0.3f * Mathf.Sin(t * 9f) : 0.5f);
            lamp.intensity = 4.5f * level;
            lamp.transform.position = ringAt;
            lamp.enabled = level > 0.01f;
        }

        if (done) UpdatePulses(dt);
    }

    // ---------- the effects ----------

    private void BuildLight()
    {
        lamp = new GameObject("Glow").AddComponent<Light>();
        lamp.transform.SetParent(transform, false);
        lamp.type = LightType.Point;
        lamp.color = glow;
        lamp.range = Mathf.Max(8f, ringRadius * 5f);
        lamp.intensity = 0f;
        lamp.shadows = LightShadows.None;
    }

    private Material Glow()
    {
        if (glowMaterial != null) return glowMaterial;
        Material source = Resources.Load<Material>("ShardTrail");
        if (source == null) return null;
        glowMaterial = new Material(source);
        glowMaterial.SetColor("_Color", glow * 1.6f);
        return glowMaterial;
    }

    private void OnDestroy()
    {
        if (glowMaterial != null) Destroy(glowMaterial);
    }

    /// Motes of light rising round the altar.
    private void BuildMotes()
    {
        var go = new GameObject("Motes");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(transform.position.x, groundY + 0.2f, transform.position.z);
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);   // the circle they start on lies flat on the ground
        motes = go.AddComponent<ParticleSystem>();
        motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = motes.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.26f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, glow);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 220;
        ParticleSystem.EmissionModule emission = motes.emission;
        emission.rateOverTime = 26f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 70) });   // a shower as it comes alive
        ParticleSystem.ShapeModule shape = motes.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = Mathf.Max(2f, ringRadius * 1.5f);
        shape.radiusThickness = 1f;
        // Up they go (whatever way the circle sends them at first).
        ParticleSystem.VelocityOverLifetimeModule rise = motes.velocityOverLifetime;
        rise.enabled = true;
        rise.space = ParticleSystemSimulationSpace.World;
        rise.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
        rise.y = new ParticleSystem.MinMaxCurve(0.9f, 2.4f);
        rise.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
        ParticleSystem.SizeOverLifetimeModule size = motes.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));
        ParticleSystem.ColorOverLifetimeModule fade = motes.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = Resources.Load<Material>("PurifySparkle");
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        motes.Play();
    }

    /// The streak of light the ball draws behind it.
    private void BuildTrail()
    {
        Material look = Glow();
        if (look == null) return;
        trail = new GameObject("Trail").AddComponent<TrailRenderer>();
        trail.transform.SetParent(ball, false);
        trail.time = 0.7f;
        trail.minVertexDistance = 0.08f;
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        trail.widthMultiplier = ballRadius * 1.3f;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = fade;
        trail.sharedMaterial = look;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.emitting = false;
    }

    private const int PulseSegments = 64;

    /// The rings of light that run out along the ground.
    private void BuildPulses()
    {
        pulses = new LineRenderer[3];
        pulseAge = new float[3];
        Material look = Glow();
        for (int i = 0; i < pulses.Length; i++)
        {
            var line = new GameObject("Pulse").AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = PulseSegments;
            line.sharedMaterial = look;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.alignment = LineAlignment.TransformZ;
            line.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // its width lies flat on the ground
            line.enabled = false;
            pulses[i] = line;
            pulseAge[i] = 999f;
        }
    }

    private void UpdatePulses(float dt)
    {
        // One more ring every pulseEvery seconds, on whichever is free.
        nextPulse -= dt;
        if (nextPulse <= 0f)
        {
            nextPulse = pulseEvery;
            for (int i = 0; i < pulses.Length; i++)
                if (pulseAge[i] > pulseSeconds) { pulseAge[i] = 0f; break; }
        }

        Vector3 centre = new Vector3(transform.position.x, groundY + 0.08f, transform.position.z);
        for (int i = 0; i < pulses.Length; i++)
        {
            pulseAge[i] += dt;
            float k = pulseAge[i] / Mathf.Max(0.1f, pulseSeconds);
            bool on = k >= 0f && k <= 1f;
            if (pulses[i].enabled != on) pulses[i].enabled = on;
            if (!on) continue;

            // Fast at first, slowing as it spreads; thinning and fading as it goes.
            float radius = Mathf.Lerp(ringRadius * 0.6f, pulseReach, 1f - (1f - k) * (1f - k));
            for (int s = 0; s < PulseSegments; s++)
            {
                float a = s * Mathf.PI * 2f / PulseSegments;
                pulses[i].SetPosition(s, centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
            }
            pulses[i].widthMultiplier = Mathf.Lerp(0.55f, 0.12f, k);
            var c = new Color(1f, 1f, 1f, 1f - k);
            pulses[i].startColor = pulses[i].endColor = c;
        }
    }
}
