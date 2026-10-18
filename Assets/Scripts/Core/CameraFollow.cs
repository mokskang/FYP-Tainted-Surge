using UnityEngine;

/// Keeps the camera at a fixed distance from the player, and lets the player
/// turn the view around them with Q and E (hold the key to keep turning).
///
/// Turning swings the camera around the player - same height, same angle
/// down, same distance - so the player stays in the middle of the screen.
/// PlayerMove reads the camera's direction, so W always walks up the screen
/// however far the view has been turned.
public class CameraFollow : MonoBehaviour
{
    public Transform target;

    [Header("Turning the view")]
    public KeyCode turnLeftKey = KeyCode.Q;
    public KeyCode turnRightKey = KeyCode.E;

    [Tooltip("Degrees per second while the key is held.")]
    public float turnSpeed = 90f;

    [Tooltip("How quickly the view catches up with the key: higher is snappier, 0 turns instantly.")]
    public float turnSmoothing = 10f;

    private Vector3 offset;           // camera position relative to the target, view not turned
    private Quaternion startRotation; // camera rotation, view not turned
    private float yaw;                // how far the view is turned right now (degrees)
    private float targetYaw;          // how far the keys have asked it to turn

    private void Start()
    {
        if (target != null) offset = transform.position - target.position;
        startRotation = transform.rotation;
    }

    // LateUpdate runs after Update, so the camera reads the player's
    // position for this frame only after PlayerMove has already moved it.
    private void LateUpdate()
    {
        if (target == null) return;

        UpdateTurn();

        // Turn the starting offset and the starting rotation by the same
        // angle around the vertical axis through the player.
        Quaternion turn = Quaternion.AngleAxis(yaw, Vector3.up);
        transform.position = target.position + turn * offset;
        transform.rotation = turn * startRotation;
    }

    private void UpdateTurn()
    {
        float input = 0f;
        if (Input.GetKey(turnRightKey)) input += 1f;
        if (Input.GetKey(turnLeftKey)) input -= 1f;

        // deltaTime is 0 while the game is frozen (level-up cards, the
        // result screen), so the view stays put then.
        float dt = Time.deltaTime;
        targetYaw += input * turnSpeed * dt;

        // Ease toward the target instead of jumping, so starting and
        // stopping a turn feels smooth.
        float catchUp = turnSmoothing > 0f ? 1f - Mathf.Exp(-turnSmoothing * dt) : 1f;
        yaw = Mathf.Lerp(yaw, targetYaw, catchUp);

        // A full circle changes nothing, so keep the numbers small.
        if (Mathf.Abs(targetYaw) > 360f)
        {
            float wrap = Mathf.Sign(targetYaw) * 360f;
            targetYaw -= wrap;
            yaw -= wrap;
        }
    }
}
