using UnityEngine;

/// The way out of a level - in Level 1, the manhole.
///
/// Put this on the exit object in the scene (e.g. the manhole model). It
/// stays sealed until the level's survive time is up; then LevelManager opens
/// it and the player has to run to it. Walking into it plays a short descent
/// (the player sinks into the hole) and wins the level.
///
/// All the visuals are optional. If 'openVisual' is empty a simple glowing
/// ring and beam are built from primitives so the exit can be spotted from
/// far away - assign your own steam / glow object to replace them.
public class LevelExit : MonoBehaviour
{
    [Tooltip("Shown in the mission list: 'Reach the <label>'.")]
    public string label = "manhole";

    [Tooltip("How close (measured along the ground) the player has to get.")]
    public float triggerRadius = 1.5f;

    [Header("Optional visuals")]
    [Tooltip("Hidden when the exit opens, e.g. the closed cover. Leave empty to keep the model as it is.")]
    public GameObject closedVisual;

    [Tooltip("Switched on when the exit opens, e.g. steam, a glow or a light (keep it disabled in the scene). Leave empty to get the simple built-in beacon.")]
    public GameObject openVisual;

    private const float DescentTime = 0.7f;
    private static readonly Color BeaconColor = new Color(0.45f, 0.95f, 0.55f);

    /// True once LevelManager has unlocked the exit.
    public bool IsOpen { get; private set; }
    /// True from the moment the player steps in until the level is won.
    public bool PlayerEntered { get; private set; }
    /// True when the descent has finished and the level has been told.
    public bool Reached { get; private set; }

    private Transform player;
    private Vector3 descentStart;
    private Vector3 playerScale;
    private float descentProgress;

    private GameObject beaconRing;
    private GameObject beaconBeam;
    private Material beaconMaterial;

    /// Called by LevelManager when the survive time is up.
    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;

        if (closedVisual != null) closedVisual.SetActive(false);
        if (openVisual != null) openVisual.SetActive(true);
        else BuildBeacon();

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
    }

    private void Update()
    {
        PulseBeacon();

        if (!IsOpen || player == null) return;

        if (PlayerEntered)
        {
            Descend();
            return;
        }

        // A dead player, or a level that has already ended, can't use it.
        var level = LevelManager.Instance;
        if (level != null && level.Finished) return;

        if (GroundDistance(player.position, transform.position) <= triggerRadius)
            StartDescent();
    }

    private void OnDestroy()
    {
        if (beaconRing != null) Destroy(beaconRing);
        if (beaconBeam != null) Destroy(beaconBeam);
        if (beaconMaterial != null) Destroy(beaconMaterial);
    }

    // ---------- descent ----------

    private void StartDescent()
    {
        PlayerEntered = true;
        descentStart = player.position;
        playerScale = player.localScale;

        // The player is now in the hole's hands: no walking, no shooting,
        // and nothing can hurt them on the way down.
        var move = player.GetComponent<PlayerMove>();
        if (move != null) move.enabled = false;
        var shoot = player.GetComponent<PlayerShoot>();
        if (shoot != null) shoot.enabled = false;
        // The drop moves the player through the ground, which a Character
        // Controller would stop.
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        var health = player.GetComponent<PlayerHealth>();
        if (health != null) health.GrantInvincibility(DescentTime + 2f);
    }

    private void Descend()
    {
        if (Reached) return;

        descentProgress = Mathf.Min(1f, descentProgress + Time.deltaTime / DescentTime);
        float fall = descentProgress * descentProgress; // speeds up as it drops

        Vector3 bottom = new Vector3(transform.position.x, descentStart.y - 1.6f, transform.position.z);
        player.position = Vector3.Lerp(descentStart, bottom, fall);
        player.localScale = Vector3.Lerp(playerScale, playerScale * 0.35f, fall);

        if (descentProgress < 1f) return;

        Reached = true;
        if (LevelManager.Instance != null) LevelManager.Instance.ExitReached();
    }

    private static float GroundDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // ---------- built-in beacon ----------

    private void BuildBeacon()
    {
        // Borrow the default primitive material and tint a copy of it.
        GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beaconMaterial = new Material(probe.GetComponent<Renderer>().sharedMaterial);
        beaconMaterial.color = BeaconColor;
        Destroy(probe);

        Vector3 origin = transform.position;
        float diameter = triggerRadius * 2f;

        // A flat disc on the ground marking the trigger area...
        beaconRing = CreatePart("ExitRing", origin + new Vector3(0f, 0.03f, 0f),
                                new Vector3(diameter, 0.015f, diameter));
        // ...and a tall thin column so it can be seen from across the map.
        beaconBeam = CreatePart("ExitBeam", origin + new Vector3(0f, 4f, 0f),
                                new Vector3(0.4f, 4f, 0.4f));
    }

    private GameObject CreatePart(string partName, Vector3 position, Vector3 scale)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = partName;
        Destroy(go.GetComponent<Collider>());
        go.transform.position = position;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = beaconMaterial;
        return go;
    }

    private void PulseBeacon()
    {
        if (beaconRing == null) return;

        float diameter = triggerRadius * 2f;
        float pulse = 1f + 0.06f * Mathf.Sin(Time.time * 5f);
        beaconRing.transform.localScale = new Vector3(diameter * pulse, 0.015f, diameter * pulse);
    }
}
