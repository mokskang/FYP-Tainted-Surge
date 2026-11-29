using UnityEditor;
using UnityEngine;

/// Tools > Tainted Surge > Save Level Cover (F10): while a level is being played, saves what the game view shows -
/// without the HUD - as that level's picture on the stage-select page (see StageCoverShot).
public static class StageCoverTool
{
    [MenuItem("Tools/Tainted Surge/Save Level Cover _F10")]
    private static void Save()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Save Level Cover", "Press Play first, walk to the view you want, then use this command (or F10).", "OK");
            return;
        }
        new GameObject("StageCoverShot").AddComponent<StageCoverShot>();
    }

    [MenuItem("Tools/Tainted Surge/Save Level Cover (trees as they are)")]
    private static void SaveAsIs()
    {
        if (!Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Save Level Cover", "Press Play first, walk to the view you want, then use this command.", "OK");
            return;
        }
        var go = new GameObject("StageCoverShot");
        go.SetActive(false);
        go.AddComponent<StageCoverShot>().witherTrees = false;
        go.SetActive(true);
    }
}
