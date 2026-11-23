using UnityEngine;

/// The main menu's backdrop: instead of a flat picture, the little outdoor
/// stage of the character page is what the menu's own camera looks at,
/// with every character standing in a row on it, breathing, their weapons
/// floating beside them. It sits on the Main Page object, so it runs
/// while that page is up; the title and buttons are drawn over it.
///
/// Move Camera Point (under CharacterStage) to reframe the shot.
public class MenuBackdrop : MonoBehaviour
{
    [Tooltip("The character page's CharacterSelect: it owns the stage and the characters.")]
    public CharacterSelect characters;
    [Tooltip("Where the menu's camera stands and looks from.")]
    public Transform cameraPoint;
    public float fieldOfView = 32f;
    [Tooltip("Metres between one character and the next.")]
    public float spacing = 3.4f;
    [Tooltip("Things of the old flat menu that would cover the scene (the Background picture); they are switched off.")]
    public GameObject[] hide;

    private void OnEnable()
    {
        Camera cam = Camera.main;
        if (cam != null && cameraPoint != null)
        {
            cam.transform.SetPositionAndRotation(cameraPoint.position, cameraPoint.rotation);
            cam.fieldOfView = fieldOfView;
        }
        if (hide != null)
            foreach (GameObject go in hide)
                if (go != null) go.SetActive(false);
    }

    private void LateUpdate()
    {
        if (characters != null) characters.Lineup(spacing, Time.unscaledTime);
    }
}
