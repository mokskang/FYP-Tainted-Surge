using UnityEngine;

/// Instantiates a one-shot VFX prefab (e.g. from an imported particle pack)
/// and guarantees cleanup - either when its ParticleSystem reports it's
/// done playing, or after maxLifetime as a safety cap for prefabs that
/// loop or don't self-report correctly.
public static class VfxSpawner
{
    public static GameObject Spawn(GameObject prefab, Vector3 pos, Quaternion rotation, float maxLifetime = 5f)
    {
        if (prefab == null) return null;

        GameObject instance = Object.Instantiate(prefab, pos, rotation);
        var cleanup = instance.AddComponent<AutoDestroyVfx>();
        cleanup.maxLifetime = maxLifetime;
        return instance;
    }
}
