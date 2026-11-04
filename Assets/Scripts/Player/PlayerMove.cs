using UnityEngine;

/// Moves the player: the model faces the mouse pointer, W walks the way it
/// faces and S backs away (A / D turn the camera instead, see
/// CameraFollow). Each can be switched back to the old way (WASD walking
/// up / down / across the screen, facing where you walk). With a Character Controller
/// on the player (recommended) walls and buildings block the player, who
/// slides along them and steps up kerbs; without one the player simply
/// moves through everything.
public class PlayerMove : MonoBehaviour
{
    public float moveSpeed = 5f;

    [Tooltip("How fast the player falls back down after stepping off a kerb.")]
    public float gravity = 20f;

    [Tooltip("The character's model (a child object), turned to face where the player walks. Its front should point along its blue (Z) arrow. Leave empty to turn nothing.")]
    public Transform model;

    [Tooltip("How fast the model turns, in degrees per second.")]
    public float turnSpeed = 720f;

    [Header("Controls")]
    [Tooltip("The model faces the mouse pointer (the spot on the ground under it). Off: it faces where the player walks.")]
    public bool faceMouse = true;
    [Tooltip("Only W / S walk; A / D are left to turn the camera (CameraFollow's keys). Off: A / D walk sideways too.")]
    public bool forwardBackOnly = true;
    [Tooltip("With Face Mouse: W walks the way the model faces (toward the mouse) and S backs away. Off: W walks up the screen and S down it.")]
    public bool walkWhereFacing = true;
    [Tooltip("With Face Mouse: while the camera turns (A / D) the model keeps its facing, instead of swinging round as the ground slides past under the pointer. It follows the pointer again once the mouse is moved.")]
    public bool holdFacingWhileTurning = true;
    [Tooltip("How far (pixels) the mouse has to move after a turn before the model follows it again.")]
    public float mouseWakePixels = 4f;

    private bool facingHeld;
    private Vector3 heldMousePosition;

    private CharacterController controller;
    private float fallSpeed;
    // The player never sinks below the height they started at, so parts of
    // the level without a collider under them (e.g. the roads) still work
    // as ground.
    private float floorY;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        floorY = transform.position.y;
    }

    private void Update()
    {
        float h = forwardBackOnly ? 0f : Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        Camera cam = Camera.main;
        if (faceMouse && cam != null) FaceMouse(cam); // turn first, so W follows this frame's facing

        // W's way: where the model faces, or else "up" on the screen (the
        // camera's, which A / D turn), laid flat on the ground.
        Vector3 right, forward;
        if (walkWhereFacing && faceMouse && cam != null && model != null && Flat(model.forward).sqrMagnitude > 0.0001f)
        {
            forward = Flat(model.forward);
            right = Vector3.Cross(Vector3.up, forward);
        }
        else
        {
            right = cam != null ? Flat(cam.transform.right) : Vector3.right;
            forward = cam != null ? Flat(cam.transform.forward) : Vector3.forward;
        }

        Vector3 move = (right * h + forward * v).normalized * moveSpeed;
        if (!(faceMouse && cam != null)) FaceMoveDirection(move);

        if (controller == null || !controller.enabled)
        {
            transform.position += move * Time.deltaTime;
            return;
        }

        // Gentle downward push while grounded keeps the controller on the
        // ground; off a kerb it falls with gravity.
        fallSpeed = controller.isGrounded ? -1f : fallSpeed - gravity * Time.deltaTime;
        controller.Move((move + Vector3.up * fallSpeed) * Time.deltaTime);

        if (transform.position.y < floorY)
        {
            fallSpeed = 0f;
            Teleport(transform, new Vector3(transform.position.x, floorY, transform.position.z));
        }
    }

    /// Turns the model, not the whole player, toward where they walk; it
    /// keeps facing that way when they stop.
    private void FaceMoveDirection(Vector3 move)
    {
        if (model == null || move.sqrMagnitude < 0.01f) return;
        TurnModel(move);
    }

    /// Turns the model toward the spot on the ground under the mouse pointer.
    private void FaceMouse(Camera cam)
    {
        if (model == null) return;
        if (HoldingFacing(cam)) return;
        Vector3? spot = PointOnGround(cam, AimScreenPosition, FeetY(transform));
        if (spot == null) return;

        Vector3 look = spot.Value - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude < 0.01f) return; // pointer right on the player
        TurnModel(look);
    }

    /// True while the facing is held: the camera is turning, or it has
    /// stopped but the mouse hasn't been moved since.
    private bool HoldingFacing(Camera cam)
    {
        if (!holdFacingWhileTurning) return false;
        // AimCursor already keeps the pointer over the same ground spot while
        // the view turns, so the facing needs no holding.
        if (AimCursor.Active != null && AimCursor.Active.pinToGroundWhileTurning) return false;
        var follow = cam.GetComponent<CameraFollow>();
        if (follow != null && follow.Turning)
        {
            facingHeld = true;
            heldMousePosition = AimScreenPosition;
            return true;
        }
        if (!facingHeld) return false;
        if (((Vector3)AimScreenPosition - heldMousePosition).magnitude < mouseWakePixels) return true;
        facingHeld = false;
        return false;
    }

    private void TurnModel(Vector3 direction)
    {
        Quaternion facing = Quaternion.LookRotation(direction, Vector3.up);
        model.rotation = Quaternion.RotateTowards(model.rotation, facing, turnSpeed * Time.deltaTime);
    }

    /// Where the pointer is on the screen: the game's own AimCursor while
    /// it is on, otherwise the system mouse.
    public static Vector2 AimScreenPosition =>
        AimCursor.Active != null ? AimCursor.Active.ScreenPosition : (Vector2)Input.mousePosition;

    /// Where the mouse pointer meets the flat ground at height 'groundY',
    /// or null when it points at the sky.
    public static Vector3? MouseOnGround(Camera cam, float groundY) => PointOnGround(cam, AimScreenPosition, groundY);

    /// Where screen point 'screen' meets the flat ground at height
    /// 'groundY', or null when it is up in the sky.
    public static Vector3? PointOnGround(Camera cam, Vector2 screen, float groundY)
    {
        Ray ray = cam.ScreenPointToRay(screen);
        if (Mathf.Abs(ray.direction.y) < 0.0001f) return null;
        float t = (groundY - ray.origin.y) / ray.direction.y;
        if (t <= 0f) return null;
        return ray.origin + ray.direction * t;
    }

    /// Height of the player's feet - the ground the fight happens on: the
    /// bottom of their collider (the Character Controller), or 1 below their
    /// middle while it is switched off.
    public static float FeetY(Transform player)
    {
        var col = player.GetComponent<Collider>();
        return col != null && col.enabled ? col.bounds.min.y : player.position.y - 1f;
    }

    /// Moves the player straight to 'position'. A Character Controller
    /// ignores ordinary position changes, so it is switched off for the jump.
    public static void Teleport(Transform player, Vector3 position)
    {
        var controller = player.GetComponent<CharacterController>();
        if (controller != null && controller.enabled)
        {
            controller.enabled = false;
            player.position = position;
            controller.enabled = true;
        }
        else
        {
            player.position = position;
        }
    }

    private static Vector3 Flat(Vector3 direction)
    {
        direction.y = 0f;
        return direction.normalized;
    }
}
