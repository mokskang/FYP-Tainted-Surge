using UnityEngine;

/// The mouse pointer during play, drawn by the game instead of the system.
/// Unity's old Input Manager can't move the system cursor, so it is locked
/// and hidden while playing and this pointer is moved by the mouse instead.
/// That lets it stay over the same spot on the ground while the camera
/// turns (A / D, CameraFollow): the aim doesn't slide away as the view
/// swings round, and the character keeps facing that spot.
///
/// Whenever the game is frozen (level-up cards, pause menu, results:
/// Time.timeScale 0) the normal system cursor comes back for clicking.
/// PlayerMove aims at ScreenPosition while this is on; switch the
/// component off to go back to the system cursor.
[DefaultExecutionOrder(100)] // after CameraFollow, so a turn is already done when the pointer is pinned
public class AimCursor : MonoBehaviour
{
    [Tooltip("The pointer drawn (e.g. the same one CursorSetter uses).")]
    public Texture2D cursorTexture;
    [Tooltip("The pixel of the texture that points (from its top left).")]
    public Vector2 hotspot = Vector2.zero;
    [Tooltip("Drawn size in pixels. 0 = the texture's own size.")]
    public float size;
    [Tooltip("How far the pointer moves for a given mouse movement.")]
    public float mouseSpeed = 10f;
    [Tooltip("While the camera turns, the pointer stays over the same spot on the ground. Off: it stays still on the screen.")]
    public bool pinToGroundWhileTurning = true;

    /// The one in use, if any (PlayerMove reads it).
    public static AimCursor Active { get; private set; }

    /// Where the pointer is, in screen pixels (0, 0 = bottom left, like Input.mousePosition).
    public Vector2 ScreenPosition { get; private set; }

    private Camera cam;
    private CameraFollow follow;
    private Vector3 groundSpot;
    private bool hasSpot;
    private bool playing;

    private void OnEnable()
    {
        Active = this;
        ScreenPosition = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        hasSpot = false;
    }

    private void OnDisable()
    {
        if (Active == this) Active = null;
        UseSystemCursor(true);
    }

    private void Update()
    {
        bool nowPlaying = Time.timeScale > 0f;
        if (nowPlaying != playing)
        {
            playing = nowPlaying;
            UseSystemCursor(!playing);
        }
        if (!playing) return;

        Vector2 delta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * mouseSpeed;
        if (delta.sqrMagnitude > 0f) ScreenPosition = ClampToScreen(ScreenPosition + delta);
    }

    private void LateUpdate()
    {
        if (!playing) return;
        if (cam == null) cam = GetComponent<Camera>() != null ? GetComponent<Camera>() : Camera.main;
        if (follow == null && cam != null) follow = cam.GetComponent<CameraFollow>();
        if (cam == null) return;

        // Turning: keep the pointer over the spot it was on. Otherwise:
        // remember the spot now under it, for the next turn.
        if (pinToGroundWhileTurning && hasSpot && follow != null && follow.Turning)
        {
            Vector3 p = cam.WorldToScreenPoint(groundSpot);
            if (p.z > 0f) ScreenPosition = ClampToScreen(new Vector2(p.x, p.y));
            return;
        }

        Vector3? spot = PlayerMove.PointOnGround(cam, ScreenPosition, GroundY());
        hasSpot = spot != null;
        if (hasSpot) groundSpot = spot.Value;
    }

    private float GroundY()
    {
        Transform player = follow != null ? follow.target : null;
        return player != null ? PlayerMove.FeetY(player) : 0f;
    }

    private static Vector2 ClampToScreen(Vector2 p)
    {
        return new Vector2(Mathf.Clamp(p.x, 0f, Screen.width), Mathf.Clamp(p.y, 0f, Screen.height));
    }

    private static void UseSystemCursor(bool on)
    {
        Cursor.lockState = on ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = on;
    }

    private void OnGUI()
    {
        if (!playing || cursorTexture == null) return;
        float w = size > 0f ? size : cursorTexture.width;
        float h = size > 0f ? size * cursorTexture.height / Mathf.Max(1f, cursorTexture.width) : cursorTexture.height;
        float scale = cursorTexture.width > 0 ? w / cursorTexture.width : 1f;
        // GUI counts y from the top of the screen.
        var rect = new Rect(ScreenPosition.x - hotspot.x * scale, Screen.height - ScreenPosition.y - hotspot.y * scale, w, h);
        GUI.depth = -1000; // over everything else
        GUI.DrawTexture(rect, cursorTexture);
    }
}
