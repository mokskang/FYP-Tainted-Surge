using System.Collections.Generic;
using UnityEngine;

/// What the ending's wave of energy does to a level as it passes: every
/// "target" is a spot on the map and something that happens there once
/// the wave's front has gone over it.
///
/// Collect() looks through the scene that is open and makes the targets
/// from what it finds there, by name:
///
///   Level 4 (the pollution source land)
///     Mountain, MountainSharp, Rock1, Rock2, CaveModel   turn earth brown
///     PillarLong, PillarShort     turn grey-white; their black gas is blown away
///     ToxicPools / PurifiedPools  each toxic pool gives way to its purified twin
///     PoolLight                   goes out
///     the fissure (SunkenCrack)   closes (is switched off)
///     SourceCore                  is gone
///   and the level's mood follows the wave: the purple fog thins, the
///   light turns to plain daylight.
///
/// A level with none of these is simply flown over.
public class LevelPurify
{
    private struct Target
    {
        public Vector3 at;
        public System.Action<Vector3> purify;   // given the way the wave is travelling there
    }

    private static readonly Color Earth = new Color(0.44f, 0.32f, 0.21f);
    private static readonly Color PaleStone = new Color(0.80f, 0.79f, 0.76f);

    private readonly List<Target> waiting = new List<Target>();

    // the mood, as it was and as it ends
    private bool moodChanges;
    private Color fogFrom, ambientFrom, skyFrom, sunFrom;
    private float fogStartFrom, fogEndFrom, sunIntensityFrom;
    private Light sun;
    private Camera view;

    /// True when this level has anything the wave changes.
    public bool Any { get { return waiting.Count > 0 || moodChanges; } }

    public static LevelPurify Collect()
    {
        var p = new LevelPurify();
        var rnd = new System.Random(7);

        foreach (Transform t in Object.FindObjectsOfType<Transform>())
        {
            string n = t.name;
            switch (n)
            {
                case "Mountain":
                case "Rock1":
                case "Rock2":
                case "CaveModel":
                    p.AddTint(t, Shade(Earth, rnd, 0.07f));
                    break;
                case "MountainSharp":
                    p.AddTint(t, Shade(Earth * 0.82f, rnd, 0.06f));
                    break;
                case "PillarLong":
                case "PillarShort":
                    p.AddPillar(t, Shade(PaleStone, rnd, 0.04f));
                    break;
                case "PoolLight":
                case "SourceCore":
                    p.AddHide(t.gameObject);
                    break;
            }
        }

        foreach (SunkenCrack crack in Object.FindObjectsOfType<SunkenCrack>()) p.AddHide(crack.gameObject);

        p.AddPools();

        if (p.waiting.Count > 0) p.RememberMood();
        return p;
    }

    private static Color Shade(Color c, System.Random rnd, float spread)
    {
        float k = 1f + ((float)rnd.NextDouble() * 2f - 1f) * spread;
        return new Color(c.r * k, c.g * k, c.b * k, 1f);
    }

    // ---------- the kinds of target ----------

    private void AddTint(Transform t, Color to)
    {
        waiting.Add(new Target { at = t.position, purify = dir => PurifyTint.Begin(t.gameObject, to, 1.6f) });
    }

    private void AddPillar(Transform t, Color to)
    {
        waiting.Add(new Target
        {
            at = t.position,
            purify = dir =>
            {
                PurifyTint.Begin(t.gameObject, to, 1.2f);
                foreach (ParticleSystem gas in t.GetComponentsInChildren<ParticleSystem>()) BlowAway(gas, dir);
            }
        });
    }

    private void AddHide(GameObject go)
    {
        waiting.Add(new Target { at = go.transform.position, purify = dir => { if (go != null) go.SetActive(false); } });
    }

    /// Each child of ToxicPools called ToxicPool is paired, in order, with a
    /// child of PurifiedPools (which waits switched off): the purified one
    /// takes the toxic one's place.
    private void AddPools()
    {
        GameObject toxicRoot = GameObject.Find("ToxicPools");
        Transform pureRoot = null;
        if (toxicRoot != null && toxicRoot.transform.parent != null) pureRoot = toxicRoot.transform.parent.Find("PurifiedPools");
        if (toxicRoot == null || pureRoot == null) return;

        var toxic = new List<Transform>();
        foreach (Transform child in toxicRoot.transform)
            if (child.name == "ToxicPool") toxic.Add(child);

        // The purified pools show one by one: the group on, every pool in it off for now.
        foreach (Transform child in pureRoot) child.gameObject.SetActive(false);
        pureRoot.gameObject.SetActive(true);

        for (int i = 0; i < toxic.Count; i++)
        {
            Transform bad = toxic[i];
            Transform good = i < pureRoot.childCount ? pureRoot.GetChild(i) : null;
            waiting.Add(new Target
            {
                at = bad.position,
                purify = dir =>
                {
                    if (good != null)
                    {
                        // Where its toxic twin stands now (it may have been moved since they were placed).
                        Vector3 spot = good.position;
                        spot.x = bad.position.x;
                        spot.z = bad.position.z;
                        good.position = spot;
                        good.gameObject.SetActive(true);
                    }
                    bad.gameObject.SetActive(false);
                }
            });
        }
    }

    /// The gas stops coming, and what is in the air is thrown along the
    /// wave's way and upward, thinning out fast.
    private static void BlowAway(ParticleSystem gas, Vector3 dir)
    {
        if (gas == null) return;
        gas.Stop(true, ParticleSystemStopBehavior.StopEmitting);

        var particles = new ParticleSystem.Particle[gas.particleCount];
        int n = gas.GetParticles(particles);
        for (int i = 0; i < n; i++)
        {
            Vector3 side = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * 3f;
            particles[i].velocity = dir * Random.Range(12f, 22f) + Vector3.up * Random.Range(1.5f, 5f) + side;
            particles[i].remainingLifetime = Mathf.Min(particles[i].remainingLifetime, Random.Range(0.5f, 1.3f));
        }
        gas.SetParticles(particles, n);
    }

    // ---------- the wave ----------

    /// The wave's front is 'radius' out from 'origin': everything it has reached is purified.
    public void Sweep(Vector3 origin, float radius)
    {
        for (int i = waiting.Count - 1; i >= 0; i--)
        {
            Vector3 d = waiting[i].at - origin;
            d.y = 0f;
            if (d.magnitude > radius) continue;
            Target target = waiting[i];
            waiting.RemoveAt(i);
            target.purify(d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward);
        }
    }

    /// Whatever the wave hasn't reached (things far off to the side or behind) is purified now.
    public void Finish(Vector3 origin)
    {
        Sweep(origin, float.MaxValue);
    }

    // ---------- the mood ----------

    private void RememberMood()
    {
        moodChanges = true;
        fogFrom = RenderSettings.fogColor;
        fogStartFrom = RenderSettings.fogStartDistance;
        fogEndFrom = RenderSettings.fogEndDistance;
        ambientFrom = RenderSettings.ambientLight;
        view = Camera.main;
        if (view != null) skyFrom = view.backgroundColor;
        foreach (Light l in Object.FindObjectsOfType<Light>())
        {
            if (l.type != LightType.Directional) continue;
            sun = l;
            sunFrom = l.color;
            sunIntensityFrom = l.intensity;
            break;
        }
    }

    /// 'k' from 0 (as the level was) to 1 (clean): fog thins and pales, the light turns to daylight.
    public void Mood(float k)
    {
        if (!moodChanges) return;
        k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
        Color haze = new Color(0.74f, 0.80f, 0.86f);

        RenderSettings.fogColor = Color.Lerp(fogFrom, haze, k);
        RenderSettings.fogStartDistance = Mathf.Lerp(fogStartFrom, fogStartFrom + 120f, k);
        RenderSettings.fogEndDistance = Mathf.Lerp(fogEndFrom, fogEndFrom + 400f, k);
        RenderSettings.ambientLight = Color.Lerp(ambientFrom, new Color(0.60f, 0.60f, 0.58f), k);
        if (view != null) view.backgroundColor = Color.Lerp(skyFrom, haze, k);
        if (sun != null)
        {
            sun.color = Color.Lerp(sunFrom, new Color(1f, 0.96f, 0.88f), k);
            sun.intensity = Mathf.Lerp(sunIntensityFrom, 1.05f, k);
        }
    }
}

/// Turns everything drawn under an object to one colour over a moment
/// (the ending: purple rock to earth, dark pillars to pale stone). The
/// colour is laid over each renderer; the shared materials aren't touched.
public class PurifyTint : MonoBehaviour
{
    private Renderer[] renderers;
    private Color[] from;
    private Color to;
    private float seconds, t;
    private MaterialPropertyBlock block;

    public static void Begin(GameObject go, Color to, float seconds)
    {
        if (go == null || go.GetComponent<PurifyTint>() != null) return;
        var tint = go.AddComponent<PurifyTint>();
        tint.to = to;
        tint.seconds = Mathf.Max(0.05f, seconds);
    }

    private void Start()
    {
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            if (!(r is ParticleSystemRenderer) && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor")) list.Add(r);
        renderers = list.ToArray();
        from = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) from[i] = renderers[i].sharedMaterial.GetColor("_BaseColor");
        block = new MaterialPropertyBlock();
    }

    private void Update()
    {
        t += Time.unscaledDeltaTime;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds));
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            renderers[i].GetPropertyBlock(block);
            block.SetColor("_BaseColor", Color.Lerp(from[i], to, k));
            renderers[i].SetPropertyBlock(block);
        }
        if (k >= 1f) enabled = false;
    }
}
