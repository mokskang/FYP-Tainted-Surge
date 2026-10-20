using UnityEditor;
using UnityEngine;

/// The buttons under a RoadJunction in the Inspector. Every button can be
/// undone with Ctrl+Z.
[CustomEditor(typeof(RoadJunction))]
public class RoadJunctionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var junction = (RoadJunction)target;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Layout (replaces the arms)", EditorStyles.boldLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("T")) MakeLayout(junction, new[] { 90f, 270f, 180f });
        if (GUILayout.Button("Cross")) MakeLayout(junction, new[] { 0f, 90f, 180f, 270f });
        if (GUILayout.Button("Y")) MakeLayout(junction, new[] { 0f, 120f, 240f });
        EditorGUILayout.EndHorizontal();

        if (GUILayout.Button("Add Arm"))
        {
            Undo.RegisterCreatedObjectUndo(junction.AddArm(45f, junction.DefaultArmDistance).gameObject, "Add Junction Arm");
            junction.Rebuild();
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("Snap Arms To Nearest Roads"))
        {
            Undo.RegisterFullObjectHierarchyUndo(junction.gameObject, "Snap Junction Arms");
            int snapped = junction.SnapArmsToRoads();
            Debug.Log("RoadJunction '" + junction.name + "': snapped " + snapped + " of "
                      + junction.transform.childCount + " arms to road ends.", junction);
        }

        EditorGUILayout.HelpBox("Each child object is one arm: put it where a road ends, blue arrow pointing along the road away from the junction. "
                              + "Snap does this for you for SplineRoads within Snap Distance.", MessageType.Info);
    }

    private static void MakeLayout(RoadJunction junction, float[] angles)
    {
        Undo.RegisterFullObjectHierarchyUndo(junction.gameObject, "Junction Layout");

        for (int i = junction.transform.childCount - 1; i >= 0; i--)
            Undo.DestroyObjectImmediate(junction.transform.GetChild(i).gameObject);

        foreach (float angle in angles)
            Undo.RegisterCreatedObjectUndo(junction.AddArm(angle, junction.DefaultArmDistance).gameObject, "Junction Layout");

        junction.Rebuild();
    }
}
