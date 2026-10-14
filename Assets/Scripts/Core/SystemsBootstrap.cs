using UnityEngine;
using UnityEngine.SceneManagement;

/// Creates the code-built game systems (pollution, levels) in any scene that
/// has a Player, so none of them needs setting up in the Editor. It runs
/// once when the game starts and again for every scene loaded after that
/// (e.g. the reload behind a retry), because the managers live and die with
/// their scene.
public static class SystemsBootstrap
{
    // Static state can survive between Play sessions when Domain Reload is
    // switched off in the Editor, so start each session from Level 1.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        LevelManager.ResetProgress();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        CreateSystems();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CreateSystems();
    }

    private static void CreateSystems()
    {
        // Only gameplay scenes - a future menu scene has no Player.
        if (GameObject.FindGameObjectWithTag("Player") == null) return;

        PollutionManager.EnsureExists();
        LevelManager.EnsureExists();
    }
}
