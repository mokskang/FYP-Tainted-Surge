using UnityEngine;

/// Keeps the camera at a fixed spot behind and above the player, always
/// looking at them, and lets the player turn the view around them with A
/// and D (hold the key to keep turning; PlayerMove leaves A / D to the
/// camera).
///
/// Where the camera sits is set by 'offset' alone, so moving the player or
/// the camera around in the scene never knocks it off. Turning swings the
/// camera around the player, so the player stays in the middle of the
/// screen. PlayerMove reads the camera's direction, so W always walks up
/// the screen however far the view has been turned.
public class CameraFollow : MonoBehaviour
{
    public Transform target;

    [Tooltip("Where the camera sits relative to the player before any turning: Y = how high, Z = how far behind (negative). Equal Y and Z give a 45-degree view.")]
    public Vector3 offset = new Vector3(0f, 15f, -15f);

    [Header("Turning the view")]
    public KeyCode turnLeftKey = KeyCode.A;
    public KeyCode turnRightKey = KeyCode.D;

    [Tooltip("Degrees per second while the key is held.")]
    public float turnSpeed = 90f;

    [Tooltip("How quickly the view catches up with the key: higher is snappier, 0 turns instantly.")]
    public float turnSmoothing = 10f;

    private float yaw;                // how far the view is turned right now (degrees)
    private float targetYaw;          // how far the keys have asked it to turn

    /// A turn key is held, or the view is still easing round after one.
    public bool Turning => Input.GetKey(turnLeftKey) || Input.GetKey(turnRightKey) || Mathf.Abs(targetYaw - yaw) > 0.5f;

    // LateUpdate runs after Update, so the camera reads the player's
    // position for this frame only after PlayerMove has already moved it.
    private void LateUpdate()
    {
        if (target == null) return;

        UpdateTurn();

        // Swing the offset around the vertical axis through the player,
        // then aim straight at the player.
        Quaternion turn = Quaternion.AngleAxis(yaw, Vector3.up);
        transform.position = target.position + turn * offset;
        transform.rotation = Quaternion.LookRotation(target.position - transform.position, Vector3.up);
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
