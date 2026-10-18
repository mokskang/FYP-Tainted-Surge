using UnityEngine;

/// Defines the level a scene is. Put one on an empty GameObject in the scene
/// and tune it in the Inspector - there is nothing to edit in code:
///
///  - the level's name and how long the player has to survive,
///  - which scene comes next (Build Settings must contain it),
///  - this level's pollution numbers (start values, how fast they rise,
///    when a boss appears and how far defeating it brings the meter down).
///
/// A scene without a LevelSettings still works: it uses the default
/// pollution numbers.
public class LevelSettings : MonoBehaviour
{
    [Header("Level")]
    public string levelName = "Level 1";

    [Tooltip("Seconds to survive.")]
    public float surviveSeconds = 300f;

    [Tooltip("Scene to load after this level is won (it must be added to Build Settings). Leave empty while there is no next level.")]
    public string nextSceneName = "";

    [Header("Pollution of this level")]
    public PollutionProfile pollution = new PollutionProfile();

    /// The scene's pollution numbers - the defaults when it has no LevelSettings.
    public static PollutionProfile FindProfile()
    {
        LevelSettings settings = FindObjectOfType<LevelSettings>();
        if (settings != null && settings.pollution != null) return settings.pollution;
        return new PollutionProfile();
    }
}
