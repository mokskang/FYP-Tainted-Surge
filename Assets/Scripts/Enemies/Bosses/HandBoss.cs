using TMPro;
using UnityEngine;

/// JIM, the final boss: the giant hand, fought in the void at the end of Level 4. It takes hits like any
/// enemy (it carries an EnemyChase that never walks or bites) and works
/// through four attacks in order, round and round:
///
///   1. Grab   - rushes at the player and closes on them. Caught, the
///               player is held and hurt again and again until they mash
///               the break key (SPACE) enough times or the hold runs out.
///   2. Slam   - slaps the ground: full damage in the middle, 66% in the
///               outer ring, and everyone hit is slowed.
///   3. Swipe  - sweeps the ground in front of it: damage and a knockback.
///   4. Orbs   - raises its index finger, gathers an orb of energy on the
///               tip, points at the player and fires. It alternates
///               between straight volleys and patches marked on the
///               ground round the player.
///
/// It is the only enemy of its level: regular spawning is stopped.
///
/// Before each attack it slides up to the player ('approach'); after each
/// it pants for 'restTime' without moving or turning - the opening for
/// the player (GAGA above all) to hit back.
///
/// Set up: on the hand model's root, which has the Animator with the
/// HandBoss controller (triggers Grab / Slam / Swipe / Point). The palm
/// side of the model is its local -Z.
public class HandBoss : EliteMover
{
    public const string BossName = "JIM";
    public static HandBoss Instance { get; private set; }
    /// True once the hand of this scene has been killed.
    public static bool Defeated { get; private set; }
    /// Where the hand was when it fell (the ending's burst of energy starts there).
    public static Vector3 LastPosition { get; private set; }
    /// How it was turned when it fell.
    public static Quaternion LastRotation { get; private set; }

    [Header("Body")]
    public float hp = 5000f;
    [Tooltip("How big it is for the player's hits (metres).")]
    public float bodyRadius = 3.5f;
    [Tooltip("The height shots are aimed at and fly in at, in metres above the ground.")]
    public float aimHeight = 1.5f;
    [Tooltip("The model's palm side faces local -Z: 180 turns that side to the player. Change it if the hand faces the wrong way.")]
    public float faceYaw = 180f;
    [Tooltip("How far in front of the hand's root its palm comes down / closes (metres). Only used when it can't be measured from the model's own animations (the bones 'Wrist' and 'Middle_1' and the clips Hand_Grab / Hand_Slam).")]
    public float reach = 6f;

    [Header("Rhythm")]
    [Tooltip("Seconds of panting after every attack: it neither moves nor turns.")]
    public float restTime = 3f;
    [Tooltip("Seconds before the first attack.")]
    public float firstDelay = 2.5f;
    [Tooltip("Metres a second while sliding up to the player before an attack.")]
    public float moveSpeed = 9f;
    [Tooltip("It gives up sliding and attacks after this long.")]
    public float approachTime = 2.5f;
    public float turnSpeed = 220f;

    [Header("1 Grab")]
    public float dashSpeed = 26f;
    [Tooltip("It stops following the player this long into the grab (then it is committed).")]
    public float grabTrackUntil = 0.8f;
    [Tooltip("The moment the fingers close (Hand_Grab: 1.05 s).")]
    public float grabCloseAt = 1.05f;
    public float grabRadius = 3f;
    public float grabDamage = 8f;
    public float grabTick = 0.7f;
    [Tooltip("Presses of the break key to get free.")]
    public int mashNeeded = 12;
    public KeyCode breakKey = KeyCode.Space;
    [Tooltip("The hand lets go by itself after this long.")]
    public float holdSeconds = 5f;
    [Tooltip("How high the held player is lifted.")]
    public float holdLift = 2.5f;
    public float grabClipSeconds = 2.8f;

    [Header("2 Slam")]
    [Tooltip("The moment the palm hits the ground (Hand_Slam: 0.9 s).")]
    public float slamLandsAt = 0.9f;
    public float slamDamage = 30f;
    public float slamInnerRadius = 4.5f;
    public float slamOuterRadius = 9f;
    [Range(0f, 1f)] public float slamOuterShare = 0.66f;
    [Tooltip("Move speed multiplier for those hit.")]
    public float slamSlow = 0.5f;
    public float slamSlowSeconds = 3f;
    public float slamClipSeconds = 2.6f;

    [Header("3 Swipe")]
    [Tooltip("The sweep hurts between these moments (Hand_Swipe: 0.8 - 1.25 s).")]
    public Vector2 swipeWindow = new Vector2(0.8f, 1.25f);
    public float swipeDamage = 22f;
    public float swipeRange = 11f;
    [Tooltip("Half the angle of the sweep in front of the hand, degrees.")]
    public float swipeHalfAngle = 75f;
    public float swipeKnockback = 22f;
    public float swipeKnockbackSeconds = 0.35f;
    public float swipeClipSeconds = 2.6f;

    [Header("4 Orbs")]
    [Tooltip("The orb grows on the fingertip between these moments (Hand_Point: 0.4 - 1.4 s).")]
    public Vector2 gatherWindow = new Vector2(0.4f, 1.4f);
    [Tooltip("It fires between these moments (Hand_Point: 1.7 - 2.6 s).")]
    public Vector2 fireWindow = new Vector2(1.7f, 2.6f);
    public float pointClipSeconds = 3.2f;
    public float orbDamage = 12f;
    [Tooltip("Straight type: volleys, orbs in each, and the fan they spread over (degrees).")]
    public int volleys = 4;
    public int orbsPerVolley = 5;
    public float volleyFan = 50f;
    public float orbSpeed = 15f;
    public float orbRange = 45f;
    [Tooltip("Ground type: patches, how far from the player they may land, their size, warning and life.")]
    public int patches = 9;
    public float patchSpread = 9f;
    public float patchRadius = 2.6f;
    public float patchWarning = 0.9f;
    public float patchLife = 2.5f;
    public float patchDamage = 9f;
    [Tooltip("The bone the orb gathers on (found by name anywhere under the hand).")]
    public string fingertipBone = "Index_Tip";

    public static readonly Color EnergyColor = new Color(0.85f, 0.55f, 1f);
    private static readonly Color WarnColor = new Color(1f, 0.35f, 0.35f);

    private enum Phase { Wait, Approach, Attack, Rest }
    private Phase phase = Phase.Wait;
    private int attack;          // 1-4, the one running or coming next
    private float t;             // seconds in the current phase
    private bool didHit;         // the attack's one-off moment has happened

    private EnemyChase chase;
    private Animator animator;
    private Transform player;
    private PlayerMove playerMove;
    private PlayerHealth playerHealth;
    private Transform fingertip;
    private Transform wrist, knuckle;       // the palm lies between them
    private float grabReach, slamReach;     // measured from the clips (or 'reach')
    private float aimReach;                 // the one the attack coming up uses
    private Vector3 pos;

    // grab
    private bool holding;
    private float holdTimer, tickTimer;
    private int mashes;
    private float heldGroundY, heldPlayerY;   // where the ground and the player were when caught
    // slam
    private Vector3 slamAt;
    private GameObject slamInnerMark, slamOuterMark;
    private GameObject grabMark;   // where the fingers will close: whoever stands in it is caught
    private Vector3 grabAt;
    // orbs
    private bool groundType;
    private GameObject orb;
    private int fired;

    // the break-free prompt
    private Canvas promptCanvas;
    private TMP_Text promptText;

    public float HpRatio { get { return chase != null ? chase.HpRatio : 1f; } }
    /// The fight has begun (the hand can be hurt).
    public bool InFight { get { return chase != null; } }

    /// The way the palm faces, along the ground.
    private Vector3 Forward { get { return Quaternion.Euler(0f, transform.eulerAngles.y - faceYaw, 0f) * Vector3.forward; } }
    private float GroundY { get { return holding ? heldGroundY : player != null ? PlayerMove.FeetY(player) : transform.position.y; } }
    /// Where the palm comes down in the attack coming up: its reach in front of the root, on the ground.
    private Vector3 PalmPoint { get { Vector3 p = pos + Forward * aimReach; p.y = GroundY; return p; } }

    /// Where the palm is right now, on the ground (the model's own bones;
    /// the point above when they can't be found).
    private Vector3 PalmNow
    {
        get
        {
            Vector3 palm;
            if (!HandRig.Palm(wrist, knuckle, out palm)) return PalmPoint;
            palm.y = GroundY;
            return palm;
        }
    }

    private void Awake()
    {
        Instance = this;
        Defeated = false;
    }

    /// Testing: beaten on the spot, as if its health had run out.
    public void Fell()
    {
        if (chase != null && !chase.IsDead) chase.TakeDamage(chase.maxHp * 100f, false);
    }

    private void OnDestroy()
    {
        Release();
        ClearMarks();
        if (orb != null) Destroy(orb);
        if (promptCanvas != null) Destroy(promptCanvas.gameObject);
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        pos = transform.position;
        animator = GetComponentInChildren<Animator>();
        fingertip = FindDeep(transform, fingertipBone);
        wrist = HandRig.Find(transform, HandRig.WristBone);
        knuckle = HandRig.Find(transform, HandRig.KnuckleBone);

        // Where the palm really ends up in each clip, so the hand lines itself up right.
        grabReach = HandRig.ReachAt(animator, transform, wrist, knuckle, "Hand_Grab", grabCloseAt, Forward, reach);
        slamReach = HandRig.ReachAt(animator, transform, wrist, knuckle, "Hand_Slam", slamLandsAt, Forward, reach);
        aimReach = grabReach;

        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            player = p.transform;
            playerMove = p.GetComponent<PlayerMove>();
            playerHealth = p.GetComponent<PlayerHealth>();
        }

        // An enemy that never walks or bites: this is what lets every
        // weapon and skill find the hand and hurt it.
        gameObject.tag = "Enemy";
        chase = gameObject.AddComponent<EnemyChase>();
        chase.maxHp = hp;
        chase.moveSpeed = 0f;
        chase.contactDamage = 0f;
        chase.xpValue = 0f;   // no experience for the last blow: a level-up card would freeze the game over the scene that follows
        chase.bodyRadius = bodyRadius;
        chase.knockbackForce = 0f;
        chase.knockbackDuration = 0f;
        chase.onKilled += OnKilled;

        // Something for bullets to strike: they hit what they touch (a trigger), and the model has no
        // collider of its own - without this only the skills that measure distance could hurt the hand.
        // A trigger, so it doesn't push the player about; a ball round the wrist, its middle at the height
        // shots are aimed at (weapons aim at the middle of an enemy's collider).
        if (GetComponentInChildren<Collider>() == null)
        {
            float scale = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
            var body = gameObject.AddComponent<SphereCollider>();
            body.isTrigger = true;
            body.radius = bodyRadius / scale;
            body.center = new Vector3(0f, aimHeight / scale, 0f);
        }

        // This fight is the level: no other enemy appears, and no
        // pollution boss may cut in.
        var spawner = FindObjectOfType<EnemySpawner>();
        if (spawner != null) spawner.HaltSpawning();
        var pollution = PollutionManager.Instance;
        if (pollution != null)
        {
            pollution.BeginFinale();
        }
        // Its name card (the camera stays on the player: the hand fills the view as it is).
        BossIntro.Play(transform, BossName, "The Hand Behind It All", EnergyColor, false);

        attack = 1;
        t = 0f;
    }

    /// EnemyChase asks every frame: the hand moves itself (see Update).
    public override bool Move(EnemyChase self, Vector3 toPlayer, float distance)
    {
        return true;
    }

    private void Update()
    {
        if (player == null || chase == null || chase.IsDead) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (playerHealth != null && playerHealth.IsDead) { Release(); return; }

        t += dt;
        switch (phase)
        {
            case Phase.Wait:
                Face(dt);
                if (t >= firstDelay) Go(Phase.Approach);
                break;

            case Phase.Approach:
                Face(dt);
                aimReach = attack == 1 ? grabReach : attack == 2 ? slamReach : reach;
                Vector3 want = player.position - Forward * aimReach;
                want.y = pos.y;
                pos = Vector3.MoveTowards(pos, want, moveSpeed * dt);
                if (t >= approachTime || Flat(want - pos).magnitude < 0.5f) BeginAttack();
                break;

            case Phase.Attack:
                if (TickAttack(dt)) EndAttack();
                break;

            case Phase.Rest:
                if (t >= restTime)
                {
                    if (animator != null) animator.speed = 1f;
                    attack = attack % 4 + 1;
                    Go(Phase.Approach);
                }
                break;
        }
    }

    // Nothing else moves it: not a pull, not the crowd.
    private void LateUpdate()
    {
        transform.position = pos;
        if (holding && player != null)
        {
            // In the palm itself, wherever the animation carries it.
            Vector3 at = PalmNow;
            Vector3 palm;
            at.y = HandRig.Palm(wrist, knuckle, out palm) ? Mathf.Max(heldPlayerY, palm.y - 0.5f) : heldPlayerY + holdLift;
            PlayerMove.Teleport(player, at);
        }
    }

    private void Go(Phase next)
    {
        phase = next;
        t = 0f;
    }

    private void Face(float dt)
    {
        Vector3 to = Flat(player.position - pos);
        if (to.sqrMagnitude < 0.01f) return;
        Quaternion want = Quaternion.LookRotation(to, Vector3.up) * Quaternion.Euler(0f, faceYaw, 0f);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * dt);
    }

    // ---------- attacks ----------

    private void BeginAttack()
    {
        Go(Phase.Attack);
        didHit = false;

        switch (attack)
        {
            case 1:
                Play("Grab");
                AudioManager.Play("HandGrab");
                // The warning: a disc on the ground where the fingers will close. It slides with the hand
                // while the hand still follows the player, then stays - and everyone inside it is caught.
                grabAt = PalmPoint;
                grabMark = BossFx.Disc(grabAt, grabRadius, WarnColor, "GrabMark", 0.08f);
                break;
            case 2:
                Play("Slam");
                slamAt = PalmPoint;
                slamOuterMark = BossFx.Disc(slamAt, slamOuterRadius, new Color(0.55f, 0.2f, 0.2f), "SlamOuterMark", 0.04f);
                slamInnerMark = BossFx.Disc(slamAt, slamInnerRadius, WarnColor, "SlamInnerMark", 0.08f);
                break;
            case 3:
                Play("Swipe");
                AudioManager.Play("HandSwipe");
                break;
            case 4:
                Play("Point");
                fired = 0;
                break;
        }
    }

    /// One frame of the running attack; true when it is over.
    private bool TickAttack(float dt)
    {
        switch (attack)
        {
            case 1: return TickGrab(dt);
            case 2: return TickSlam();
            case 3: return TickSwipe();
            default: return TickOrbs(dt);
        }
    }

    private void EndAttack()
    {
        ClearMarks();
        if (orb != null) { Destroy(orb); orb = null; }
        Go(Phase.Rest);
        if (animator != null) animator.speed = 1.8f;   // the idle breathing, faster: panting
    }

    // 1 - Grab
    private bool TickGrab(float dt)
    {
        if (holding) return TickHold(dt);

        if (t < grabCloseAt)
        {
            // The rush: follow the player at first, then commit to where they were.
            if (t < grabTrackUntil) Face(dt * 2f);
            if (t < grabTrackUntil)
            {
                Vector3 want = player.position - Forward * aimReach;
                want.y = pos.y;
                pos = Vector3.MoveTowards(pos, want, dashSpeed * dt);
                grabAt = PalmPoint;
                if (grabMark != null) grabMark.transform.position = new Vector3(grabAt.x, grabMark.transform.position.y, grabAt.z);
            }
            return false;
        }

        if (!didHit)
        {
            didHit = true;
            // Caught: anyone in the warning's disc (or, should the fingers have closed a little off it, in their reach).
            bool inMark = Flat(player.position - grabAt).magnitude <= grabRadius;
            bool inPalm = Flat(player.position - PalmNow).magnitude <= grabRadius;
            if (grabMark != null) { Destroy(grabMark); grabMark = null; }
            if (inMark || inPalm) Catch();
        }
        return !holding && t >= grabClipSeconds;
    }

    private void Catch()
    {
        heldGroundY = PlayerMove.FeetY(player);
        heldPlayerY = player.position.y;
        holding = true;
        holdTimer = holdSeconds;
        tickTimer = 0f;
        mashes = 0;
        if (playerMove != null) playerMove.held = true;
        if (animator != null) animator.speed = 0f;   // the fist stays shut
        ShowPrompt(true);
    }

    private bool TickHold(float dt)
    {
        holdTimer -= dt;
        tickTimer -= dt;
        if (tickTimer <= 0f)
        {
            tickTimer = grabTick;
            if (playerHealth != null) playerHealth.TakeDamage(grabDamage);
        }

        if (Input.GetKeyDown(breakKey)) mashes++;
        if (promptText != null) promptText.text = "[" + KeyName() + "]  BREAK FREE!   " + mashes + " / " + mashNeeded;

        if (mashes >= mashNeeded || holdTimer <= 0f)
        {
            Release();
            // Thrown clear, in front of the hand.
            if (playerMove != null) playerMove.Push(Forward * 14f, 0.3f);
            if (animator != null) animator.speed = 1f;
            return true;
        }
        return false;
    }

    private void Release()
    {
        if (!holding) return;
        holding = false;
        if (playerMove != null) playerMove.held = false;
        if (player != null)
        {
            Vector3 down = player.position;
            down.y = heldPlayerY;
            PlayerMove.Teleport(player, down);
        }
        ShowPrompt(false);
    }

    // 2 - Slam
    private bool TickSlam()
    {
        if (!didHit && t >= slamLandsAt)
        {
            didHit = true;
            ClearMarks();
            AudioManager.Play("HandSlam");

            float d = Flat(player.position - slamAt).magnitude;
            if (d <= slamOuterRadius)
            {
                float damage = d <= slamInnerRadius ? slamDamage : slamDamage * slamOuterShare;
                if (playerHealth != null) playerHealth.TakeDamage(damage);
                if (playerMove != null) playerMove.ApplySlow(slamSlow, slamSlowSeconds);
            }

            // The shock: a ring that fades at once.
            GameObject puff = BossFx.Disc(slamAt, slamOuterRadius, Color.white, "SlamShock", 0.05f);
            puff.AddComponent<BossPuff>();
        }
        return t >= slamClipSeconds;
    }

    // 3 - Swipe
    private bool TickSwipe()
    {
        if (!didHit && t >= swipeWindow.x && t <= swipeWindow.y)
        {
            Vector3 to = Flat(player.position - pos);
            if (to.magnitude <= swipeRange && Vector3.Angle(Forward, to) <= swipeHalfAngle)
            {
                didHit = true;
                if (playerHealth != null) playerHealth.TakeDamage(swipeDamage);
                if (playerMove != null)
                {
                    Vector3 away = to.sqrMagnitude > 0.01f ? to.normalized : Forward;
                    playerMove.Push(away * swipeKnockback, swipeKnockbackSeconds);
                }
            }
        }
        return t >= swipeClipSeconds;
    }

    // 4 - Orbs
    private bool TickOrbs(float dt)
    {
        if (t < fireWindow.x) Face(dt);   // the finger comes down on the player

        Vector3 tip = fingertip != null ? fingertip.position : pos + Vector3.up * 8f;

        // The orb grows on the fingertip.
        if (t >= gatherWindow.x && t < fireWindow.y)
        {
            if (orb == null) orb = BossFx.Ball(tip, 0.1f, EnergyColor, "EnergyOrb");
            float grown = Mathf.Clamp01((t - gatherWindow.x) / Mathf.Max(0.01f, gatherWindow.y - gatherWindow.x));
            orb.transform.position = tip;
            orb.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 2.2f, grown);
        }
        else if (orb != null) { Destroy(orb); orb = null; }

        // Firing: the shots are shared out evenly over the fire window.
        if (t >= fireWindow.x)
        {
            int total = groundType ? patches : volleys;
            float span = Mathf.Max(0.01f, fireWindow.y - fireWindow.x);
            int due = Mathf.Min(total, 1 + Mathf.FloorToInt((t - fireWindow.x) / span * total));
            while (fired < due)
            {
                if (groundType) FirePatch(); else FireVolley(tip);
                fired++;
            }
        }

        if (t < pointClipSeconds) return false;
        groundType = !groundType;   // the other kind next time
        return true;
    }

    private void FireVolley(Vector3 tip)
    {
        AudioManager.Play("HandOrb", 0.8f);
        Vector3 from = tip;
        from.y = GroundY + 0.8f;
        Vector3 aim = Flat(player.position - from);
        if (aim.sqrMagnitude < 0.01f) aim = Forward;
        aim.Normalize();

        int n = Mathf.Max(1, orbsPerVolley);
        for (int i = 0; i < n; i++)
        {
            float off = n > 1 ? Mathf.Lerp(-volleyFan * 0.5f, volleyFan * 0.5f, i / (n - 1f)) : 0f;
            Vector3 dir = Quaternion.Euler(0f, off, 0f) * aim;
            BossShot.Fire(from, dir, orbSpeed, 0.5f, orbDamage, orbRange, EnergyColor, 1.5f, "EnergyOrbShot");
        }
    }

    private void FirePatch()
    {
        Vector2 off = Random.insideUnitCircle * patchSpread;
        Vector3 at = player.position + new Vector3(off.x, 0f, off.y);
        at.y = GroundY;
        HandPatch.Create(at, patchRadius, patchWarning, patchLife, patchDamage, WarnColor, EnergyColor);
    }

    // ---------- helpers ----------

    private void Play(string trigger)
    {
        if (animator == null) return;
        animator.speed = 1f;
        animator.SetTrigger(trigger);
    }

    private void ClearMarks()
    {
        if (slamInnerMark != null) Destroy(slamInnerMark);
        if (slamOuterMark != null) Destroy(slamOuterMark);
        slamInnerMark = slamOuterMark = null;
        if (grabMark != null) Destroy(grabMark);
        grabMark = null;
    }

    private void OnKilled()
    {
        Defeated = true;
        FourthWall.Mend();
        AudioManager.Play("HandDie", 1f, 0f);
        AudioManager.StopMusic();
        AudioManager.PlayMusic("JimDefeated");   // his last words; the ending's own music takes over after
        LastPosition = transform.position;
        LastRotation = transform.rotation;
        Release();
        var pollution = PollutionManager.Instance;
        if (pollution != null) pollution.Announce(BossName + " HAS FALLEN", new Color(0.55f, 1f, 0.75f));
    }

    private string KeyName()
    {
        return breakKey == KeyCode.Space ? "SPACE" : breakKey.ToString().ToUpper();
    }

    private void ShowPrompt(bool show)
    {
        if (show && promptCanvas == null)
        {
            promptCanvas = HudBuilder.CreateCanvas(null, "HandGrabPrompt", 20);
            promptText = HudBuilder.CreateText("Text", promptCanvas.transform, 26f, TextAlignmentOptions.Center, new Color(1f, 0.9f, 0.4f));
            HudBuilder.StretchFraction(promptText.rectTransform, 0.2f, 0.28f, 0.8f, 0.38f);
            promptText.enableWordWrapping = false;
        }
        if (promptCanvas != null) promptCanvas.gameObject.SetActive(show);
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    private static Transform FindDeep(Transform root, string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
            if (tr.name == name) return tr;
        return null;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 fwd = Quaternion.Euler(0f, transform.eulerAngles.y - faceYaw, 0f) * Vector3.forward;
        Vector3 palm = transform.position + fwd * (Application.isPlaying ? aimReach : reach);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(palm, slamInnerRadius);
        Gizmos.color = new Color(1f, 0.5f, 0.2f);
        Gizmos.DrawWireSphere(palm, slamOuterRadius);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(palm, grabRadius);
    }
}

/// A patch of the hand's ground-type orbs: a warning mark for 'warning'
/// seconds, then it burns for 'life' seconds, hurting the player in it.
public class HandPatch : MonoBehaviour
{
    private float warning, life, damage, radius;
    private Color burnColor;

    public static void Create(Vector3 at, float radius, float warning, float life, float damage, Color warnColor, Color burnColor)
    {
        GameObject mark = BossFx.Disc(at, radius, warnColor, "OrbPatchMark", 0.04f);
        var p = mark.AddComponent<HandPatch>();
        p.warning = warning; p.life = life; p.damage = damage; p.radius = radius; p.burnColor = burnColor;
    }

    private void Update()
    {
        warning -= Time.deltaTime;
        if (warning > 0f) return;

        Vector3 at = transform.position;
        at.y -= 0.04f;
        BossZone.Create(at, radius, life, burnColor, damage, 1f, "OrbPatch", 0.1f);
        Destroy(gameObject);
    }
}
