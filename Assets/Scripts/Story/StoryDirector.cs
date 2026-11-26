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

    /// Level 4's altar has just been activated: the guide takes its power,
    /// the world goes dark, and in the void (VoidScene, waiting switched
    /// off in this scene) it becomes the hand, which is fought there.
    /// False when this scene has no void (the caller then ends the level
    /// its usual way); otherwise 'done' is called once the hand stands.
    public bool PlaySourceEnding(Altar altar, System.Action done)
    {
        if (story == null || endingBegun) return false;
        VoidScene theVoid = FindObjectOfType<VoidScene>(true);
        if (theVoid == null) return false;

        endingBegun = true;
        StartCoroutine(SourceEnding(altar, theVoid, done));
        return true;
    }

    /// 1. Over the altar the guide drinks its power: motes stream out of
    ///    the altar into it, it swells and turns the hand's colour, the
    ///    altar's light goes out.
    /// 2. The world goes dark: everything is taken to the void, where for
    ///    now there is nothing at all - only the player and the guide.
    /// 3. There, with nothing in the way, it becomes the hand; the floor of
    ///    static comes on and the fight begins.
    private IEnumerator SourceEnding(Altar altar, VoidScene theVoid, System.Action done)
    {
        // The player can only watch.
        if (playerMove != null) playerMove.held = true;
        if (playerHealth != null) playerHealth.GrantInvincibility(180f);
        ui.Hush();

        yield return new WaitForSecondsRealtime(1.2f);

        // ---- 1. the altar's power ----
        Vector3 altarAt = altar != null ? altar.transform.position : (player != null ? player.position : Vector3.zero);
        var shrine = altar != null ? altar.GetComponent<AltarShrine>() : null;
        Vector3 heart = shrine != null && shrine.Ready ? shrine.ball.position : altarAt + Vector3.up * 8f;

        // In front of the altar, on the player's side, where nothing of it stands in the way.
        Vector3 toPlayer = player != null ? player.position - altarAt : Vector3.back;
        toPlayer.y = 0f;
        toPlayer = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : Vector3.back;
        Vector3 hover = altarAt + toPlayer * 8f + Vector3.up * 7f;

        Color own = guide != null ? guide.glow : new Color(0.55f, 0.95f, 1f);
        Color taken = HandBoss.EnergyColor;
        PowerStream stream = null;
        if (guide != null)
        {
            guide.FlyTo(hover, 9f);
            CameraFollow.FocusOn(guide.transform, 0.85f);
            for (float t = 0f; t < 3f && Vector3.Distance(guide.transform.position, hover) > 0.3f; t += Time.unscaledDeltaTime) yield return null;
            stream = PowerStream.Create(heart, guide.transform, shrine != null ? shrine.glow : new Color(0.45f, 1f, 0.72f), taken);
            AudioManager.Play("EnergyWave", 0.6f, 0.03f);
        }

        Say("betrayal");
        float grown = 1f, quake = 0f;
        while (ui.Talking || grown < 3.9f)
        {
            grown = Mathf.MoveTowards(grown, 4f, Time.unscaledDeltaTime * 0.35f);
            float k = Mathf.InverseLerp(1f, 4f, grown);
            if (guide != null)
            {
                guide.Swell(grown);
                guide.Tint(Color.Lerp(own, taken, k));
            }
            if (shrine != null) shrine.Drain(k);
            // The ground trembles harder as it fills.
            quake -= Time.unscaledDeltaTime;
            if (quake <= 0f) { quake = 1.1f; CameraFollow.Shake(0.08f + 0.22f * k, 0.5f); }
            yield return null;
        }
        if (stream != null) stream.Stop();
        if (shrine != null) shrine.Drain(1f);
        yield return new WaitForSecondsRealtime(0.6f);

        // ---- 2. into the dark ----
        CameraFollow.Shake(0.5f, 1.1f);
        yield return ui.Fade(Color.black, 0f, 1f, 1.1f);

        // The hand waits (switched off) in the void: it must not begin before the guide has turned into it.
        HandBoss boss = FindObjectOfType<HandBoss>(true);
        if (boss != null) boss.gameObject.SetActive(false);
        theVoid.Enter(player);
        theVoid.ShowFloor(false);
        CameraFollow.Release();

        Vector3 spot;
        if (boss != null) spot = boss.transform.position;
        else
        {
            spot = player != null ? player.position + Vector3.forward * 22f : Vector3.zero;
            if (player != null) spot.y = PlayerMove.FeetY(player);
        }
        Vector3 floatAt = spot + Vector3.up * 7f;
        if (guide != null)
        {
            guide.Place(floatAt);
            CameraFollow.FocusOn(guide.transform, 0.55f);
        }
        yield return new WaitForSecondsRealtime(0.8f);
        yield return ui.Fade(Color.black, 1f, 0f, 1.4f);

        Say("hand");
        while (ui.Talking)
        {
            if (guide != null) guide.Swell(4f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f));
            yield return null;
        }

        // ---- 3. the hand ----
        // It strains, bigger and wilder...
        const float strain = 1.8f;
        quake = 0f;
        for (float t = 0f; t < strain; t += Time.unscaledDeltaTime)
        {
            float k = t / strain;
            if (guide != null)
            {
                guide.Swell(Mathf.Lerp(4f, 9f, k * k) + Random.Range(-0.4f, 0.4f) * k);
                guide.Place(floatAt + Random.insideUnitSphere * (0.5f * k));
            }
            quake -= Time.unscaledDeltaTime;
            if (quake <= 0f) { quake = 0.25f; CameraFollow.Shake(0.15f + 0.5f * k, 0.3f); }
            yield return null;
        }

        // ... and bursts: in the white, the hand stands where it was.
        yield return ui.Fade(Color.white, 0f, 1f, 0.2f);
        AudioManager.Play("NuclearExplode", 0.7f, 0.02f);
        CameraFollow.Release();   // before the guide goes: the view was on it
        if (guide != null) { guide.Vanish(); guide = null; }
        theVoid.ShowFloor(true);
        Vector3 full = Vector3.one;
        if (boss != null)
        {
            full = boss.transform.localScale;
            boss.gameObject.SetActive(true);
        }
        yield return null;   // its first frame at its full size (it measures its own reach then)
        CameraFollow.Shake(0.9f, 0.9f);
        StartCoroutine(ui.Fade(Color.white, 1f, 0f, 0.9f));

        // It swells out of the burst, a little past its size and back.
        if (boss != null)
        {
            const float swell = 0.7f;
            for (float t = 0f; t < swell; t += Time.unscaledDeltaTime)
            {
                float k = t / swell;
                float s = k < 0.7f ? Mathf.SmoothStep(0.15f, 1.12f, k / 0.7f) : Mathf.SmoothStep(1.12f, 1f, (k - 0.7f) / 0.3f);
                if (boss != null) boss.transform.localScale = full * s;
                yield return null;
            }
            if (boss != null) boss.transform.localScale = full;
        }

        if (playerMove != null) playerMove.held = false;
        if (playerHealth != null) playerHealth.EndInvincibility();
        if (done != null) done();
        yield return new WaitForSecondsRealtime(0.6f);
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
