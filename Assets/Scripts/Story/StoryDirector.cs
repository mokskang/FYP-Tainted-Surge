using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Tells the story of the level it is in: the lines come from StoryScript
/// (by scene name), are shown by StoryUI, and are set off by what happens
/// in the level - it only watches the other systems, none of them knows
/// about it.
///
///   start of the level          intro   (Level 1 also gets the opening pages first)
///   first pollution boss        boss
///   the exit opens              exit
///   altars (Level 2)            altar_first, altar_last
///   sources (Level 3)           source_first, source_last
///   waves (Level 4)             wave_half, altar_open, ambush
///   Level 4's altar repaired    betrayal, hand - the guide's turn, then into the void
///   the hand (in the void)      void, hand_half, hand_dead - then the ending pages
///   the level is won            won
///
/// SystemsBootstrap makes one in every scene with a Player.
public class StoryDirector : MonoBehaviour
{
    public static StoryDirector Instance { get; private set; }

    /// The game's ending has played out (the level may now be won).
    public bool EndingDone { get; private set; }

    private static bool openingShown;      // once each time the game is started

    private StoryScript.Level story;
    private StoryUI ui;
    private GuideSpirit guide;
    private Transform player;
    private PlayerMove playerMove;
    private PlayerHealth playerHealth;

    private bool started;
    private bool skipToVoid;
    private bool skipIntro;
    private bool handSeen;    // the hand boss has appeared in this scene
    private bool saidBoss, saidExit, saidWon, saidHalf, saidAltarOpen, saidAmbush, saidHandHalf, endingBegun;
    private int altarsSeen, sourcesSeen;

    public static void EnsureExists()
    {
        if (Instance != null) return;
        if (FindObjectOfType<StoryDirector>() != null) return;
        new GameObject("StoryDirector").AddComponent<StoryDirector>();
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        // The ending is flying over this level: nothing to tell here.
        if (EndingSequence.Active)
        {
            EndingDone = true;
            return;
        }

        string scene = SceneManager.GetActiveScene().name;
        story = StoryScript.For(scene);

        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            player = p.transform;
            playerMove = p.GetComponent<PlayerMove>();
            playerHealth = p.GetComponent<PlayerHealth>();
        }

        if (story == null)
        {
            // A scene without a story (a test scene): nothing to play or wait for.
            EndingDone = true;
            return;
        }

        ui = StoryUI.Instance;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Testing (LevelSettings' Test Play Ending): straight to the ending.
        var settings = FindObjectOfType<LevelSettings>();
        if (settings != null && settings.testPlayEnding)
        {
            endingBegun = true;
            EndingSequence.Begin(player != null ? player.position : Vector3.zero, settings.testEndingThisLevelOnly ? scene : "");
            return;
        }
#endif

        // Testing (LevelSettings' Test Start In Void): straight to the hand - no guide, no lines on the way.
        var waves = WaveDirector.Instance;
        skipToVoid = waves != null && waves.StartInVoid;
        if (skipToVoid) saidHalf = saidAltarOpen = saidAmbush = true;
        skipIntro = waves != null && waves.StartAtAltar;   // testing: straight to the altar
        if (skipIntro) saidHalf = true;

        if (story.guide && player != null && !skipToVoid) guide = GuideSpirit.Create(player);
        StartCoroutine(Begin(scene));
    }

    private IEnumerator Begin(string scene)
    {
        // The level opens on its title card (black from the first frame; not when a test starts part-way in).
        StageTitleCard card = skipToVoid || skipIntro ? null : StageTitleCard.Cover(scene);

        if (scene == "Stage1-City" && !openingShown)
        {
            openingShown = true;
            Time.timeScale = 0f;
            yield return ui.Pages(StoryScript.Opening, false);
            Time.timeScale = 1f;
        }

        if (card != null) yield return card.Run();

        yield return new WaitForSecondsRealtime(1.5f);
        if (skipToVoid) Say("void");
        else if (!skipIntro) ui.Say(story.intro);
        started = true;
    }

    private void Say(string key)
    {
        string[] lines;
        if (story != null && story.events.TryGetValue(key, out lines)) ui.Say(lines);
    }

    private void Update()
    {
        if (!started || endingBegun) return;

        var level = LevelManager.Instance;
        var pollution = PollutionManager.Instance;

        if (!saidBoss && pollution != null && pollution.BossActive) { saidBoss = true; Say("boss"); }
        if (!saidExit && level != null && level.FinaleStarted && level.Exit != null) { saidExit = true; Say("exit"); }

        // Altars (Level 2; Level 4's single altar has its own ending).
        if (WaveDirector.Instance == null && Altar.All.Count > 0 && Altar.RepairedCount != altarsSeen)
        {
            altarsSeen = Altar.RepairedCount;
            if (altarsSeen == 1) Say("altar_first");
            if (altarsSeen == Altar.All.Count) Say("altar_last");
        }

        // Sources (Level 3).
        if (PollutionSource.Total > 0 && PollutionSource.Purified != sourcesSeen)
        {
            sourcesSeen = PollutionSource.Purified;
            if (sourcesSeen == 1) Say("source_first");
            if (sourcesSeen == PollutionSource.Total) Say("source_last");
        }

        // Waves (Level 4).
        var waves = WaveDirector.Instance;
        if (waves != null)
        {
            if (!saidHalf && waves.Wave > waves.totalWaves / 2) { saidHalf = true; Say("wave_half"); }
            if (!saidAltarOpen && waves.AltarOpen) { saidAltarOpen = true; Say("altar_open"); }
            if (!saidAmbush && waves.AmbushSprung) { saidAmbush = true; Say("ambush"); }
        }

        // The hand. (Its 'Defeated' is only trusted once it has been seen
        // here: the flag outlives the scene of an earlier run.)
        if (HandBoss.Instance != null)
        {
            handSeen = true;
            if (!saidHandHalf && HandBoss.Instance.HpRatio <= 0.5f) { saidHandHalf = true; Say("hand_half"); }
        }
        if (handSeen && HandBoss.Defeated)
        {
            endingBegun = true;
            StartCoroutine(FinalEnding());
            return;
        }

        if (!saidWon && level != null && level.State == LevelState.Won) { saidWon = true; Say("won"); }
    }

    // ---------- Level 4: the guide's turn ----------

    /// Level 4's altar has just been repaired: the guide takes its power,
    /// becomes the hand, grabs the player and drags them into the void
    /// (VoidScene, waiting switched off in this scene) where it is fought.
    /// False when this scene has no hand for it (the caller then ends the
    /// level its usual way); otherwise 'done' is called once the player is
    /// in the void - or, with no void in the scene, when the grab is over.
    public bool PlaySourceEnding(Altar altar, System.Action done)
    {
        if (story == null || endingBegun) return false;
        EndingHand hand = FindObjectOfType<EndingHand>(true);
        if (hand == null) return false;

        endingBegun = true;
        StartCoroutine(SourceEnding(altar, hand, done));
        return true;
    }

    private IEnumerator SourceEnding(Altar altar, EndingHand hand, System.Action done)
    {
        // The player can only watch.
        if (playerMove != null) playerMove.held = true;
        if (playerHealth != null) playerHealth.GrantInvincibility(60f);
        ui.Hush();

        yield return new WaitForSecondsRealtime(1.2f);

        // The guide drifts over the altar and drinks it in.
        Vector3 above = altar != null ? altar.transform.position + Vector3.up * 5f : (player != null ? player.position + Vector3.up * 5f : Vector3.zero);
        if (guide != null) guide.FlyTo(above, 6f);
        Say("betrayal");
        float grown = 1f;
        while (ui.Talking)
        {
            grown = Mathf.MoveTowards(grown, 4f, Time.unscaledDeltaTime * 0.35f);
            if (guide != null) guide.Swell(grown);
            yield return null;
        }

        // A white flash - and where the guide was, the hand.
        yield return ui.Fade(Color.white, 0f, 1f, 0.5f);
        if (guide != null) { guide.Vanish(); guide = null; }

        Transform h = hand.transform;
        Vector3 ground = player != null ? player.position : above;
        ground.y = player != null ? PlayerMove.FeetY(player) : above.y - 5f;
        Vector3 from = altar != null ? altar.transform.position - ground : Vector3.forward;
        from.y = 0f;
        if (from.sqrMagnitude < 0.01f) from = Vector3.forward;
        from.Normalize();

        h.rotation = Quaternion.LookRotation(-from, Vector3.up) * Quaternion.Euler(0f, hand.faceYaw, 0f);
        h.position = ground + from * hand.distance + Vector3.down * hand.depth;
        hand.gameObject.SetActive(true);

        // Stand exactly as far off as the grab reaches, so the fingers close on the player.
        var animator = hand.GetComponentInChildren<Animator>();
        Transform wrist = HandRig.Find(h, HandRig.WristBone);
        Transform knuckle = HandRig.Find(h, HandRig.KnuckleBone);
        float reach = HandRig.ReachAt(animator, h, wrist, knuckle, "Hand_Grab", hand.grabCloseAt, -from, hand.distance);
        Vector3 stand = ground + from * reach;                   // between the player and the altar
        h.position = stand + Vector3.down * hand.depth;
        CameraFollow.Shake(hand.riseShake, hand.riseSeconds);

        StartCoroutine(ui.Fade(Color.white, 1f, 0f, 0.8f));
        for (float t = 0f; t < hand.riseSeconds; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / hand.riseSeconds);
            h.position = stand + Vector3.down * (hand.depth * (1f - k));
            yield return null;
        }
        h.position = stand;

        Say("hand");
        while (ui.Talking) yield return null;

        // It closes on the player, and everything goes dark.
        if (animator != null) animator.SetTrigger("Grab");
        yield return new WaitForSecondsRealtime(Mathf.Max(0.2f, hand.grabCloseAt));

        // Caught: the screen jolts, the player goes with the palm, and the dark closes in.
        CameraFollow.Shake(hand.grabShake, hand.grabShakeSeconds);
        float restY = player != null ? player.position.y : 0f;
        const float held = 1.1f, darkFrom = 0.45f;
        for (float t = 0f; t < held; t += Time.unscaledDeltaTime)
        {
            Vector3 palm;
            if (player != null && HandRig.Palm(wrist, knuckle, out palm))
            {
                palm.y = Mathf.Max(restY, palm.y - 0.5f);
                PlayerMove.Teleport(player, palm);
            }
            if (t >= darkFrom) ui.SetFade(Color.black, Mathf.Clamp01((t - darkFrom) / (held - darkFrom)));
            yield return null;
        }
        ui.SetFade(Color.black, 1f);
        if (player != null)
        {
            // Back to standing height before going anywhere (the void puts them down at the height they are at).
            Vector3 down = player.position;
            down.y = restY;
            PlayerMove.Teleport(player, down);
        }
        yield return new WaitForSecondsRealtime(0.6f);

        hand.gameObject.SetActive(false);
        if (playerMove != null) playerMove.held = false;
        if (playerHealth != null) playerHealth.EndInvincibility();

        VoidScene theVoid = FindObjectOfType<VoidScene>(true);
        if (theVoid == null)
        {
            // No void in this scene: the level simply ends here.
            Debug.LogWarning("Story: the scene has no VoidScene to take the player to.");
            ui.SetFade(Color.black, 0f);
            if (done != null) done();
            yield break;
        }

        // Same scene, same player (level and skills kept): only the place changes.
        theVoid.Enter(player);
        if (done != null) done();
        yield return new WaitForSecondsRealtime(0.4f);
        yield return ui.Fade(Color.black, 1f, 0f, 1.2f);
        Say("void");

        endingBegun = false;   // back to watching: the hand's lines and its fall
    }

    // ---------- the end ----------

    private IEnumerator FinalEnding()
    {
        if (playerHealth != null) playerHealth.GrantInvincibility(120f);

        // Nothing else is left to fight.
        var spawner = FindObjectOfType<EnemySpawner>();
        if (spawner != null) spawner.HaltSpawning();
        foreach (var go in GameObject.FindGameObjectsWithTag("Enemy")) Destroy(go);

        EndingSequence.SilencePlayer();   // nothing fires while JIM speaks
        ui.Hush();
        Say("hand_dead");
        yield return new WaitForSecondsRealtime(0.5f);
        while (ui.Talking) yield return null;

        // The hand lets go of everything it took: the ending (EndingSequence)
        // takes over from here - the burst, the flight over every level, the
        // credits - and leaves for the main menu by itself.
        EndingSequence.Begin(HandBoss.LastPosition);
    }
}
