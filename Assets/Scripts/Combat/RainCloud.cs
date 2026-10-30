using UnityEngine;

/// How one Rainfall cloud looks: it puffs up when its wave starts, bobs
/// gently while it rains, and when the wave ends it shrinks away while the
/// rain already falling lands, then removes itself. PlayerRain builds it
/// and does the damage; a leaving cloud no longer hurts anything.
public class RainCloud : MonoBehaviour
{
    public float popTime = 0.35f;
    public float bobAmount = 0.15f;
    public float bobSpeed = 1.5f;

    private Transform model;
    private Vector3 fullScale;
    private float age;
    private float phase;
    private bool leaving;
    private float leaveTimer;
    private float linger;

    public bool Leaving => leaving;

    /// 'model' is the cloud's look; it starts at nothing and puffs up.
    public void Setup(Transform cloudModel)
    {
        model = cloudModel;
        fullScale = model.localScale;
        model.localScale = Vector3.zero;
        phase = Random.Range(0f, Mathf.PI * 2f);
    }

    /// The wave is over: stop raining (drops in the air still land) and
    /// shrink away; gone once the last drop has.
    public void Leave()
    {
        if (leaving) return;
        leaving = true;
        linger = popTime;
        foreach (var ps in GetComponentsInChildren<ParticleSystem>())
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            linger = Mathf.Max(linger, ps.main.startLifetime.constantMax);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;

        float size;
        if (leaving)
        {
            leaveTimer += dt;
            if (leaveTimer >= linger) { Destroy(gameObject); return; }
            float t = Mathf.Clamp01(leaveTimer / popTime);
            size = 1f - t * t; // shrinks slowly, then fast
        }
        else
        {
            size = PopIn(age / popTime);
        }

        if (model == null) return;
        model.localScale = fullScale * size;
        model.localPosition = Vector3.up * (Mathf.Sin(age * bobSpeed + phase) * bobAmount);
    }

    /// 0 -> 1 with a little overshoot at the end, like something inflating.
    private static float PopIn(float t)
    {
        t = Mathf.Clamp01(t) - 1f;
        const float s = 1.70158f;
        return 1f + (s + 1f) * t * t * t + s * t * t;
    }
}
