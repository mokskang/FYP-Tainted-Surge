using UnityEngine;

public class CursorSetter : MonoBehaviour
{
    public Texture2D cursorTexture;
    public Vector2 hotspot = Vector2.zero;

    // Auto uses a hardware cursor when the platform/size allows it, falling
    // back to software rendering otherwise. Force it to ForceSoftware if a
    // large/custom-sized cursor doesn't show up correctly.
    public CursorMode mode = CursorMode.Auto;

    private void Start()
    {
        Cursor.SetCursor(cursorTexture, hotspot, mode);
    }
}
