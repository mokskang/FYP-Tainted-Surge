# Tainted Surge — To-do

## Story (discussed 2026-11-06, not started)

**Premise (the user's design)**
- The world is polluted and humans are gone. Pollution gave birth to spirits.
- JIJI, MOMO and GAGA are good spirits trying to restore the world. The monsters are bad spirits.
- A **guide spirit** leads the player and tells them each level's objective at its start.
- Every level has an **altar**. Once the objective is done, the player fills the altar and the level's pollution is purified.
- The last level is the pollution source.
- **Twist:** the guide is a human who turned into a spirit. In his anger he believes the spirits caused the pollution.
  - He absorbs the altars' power and becomes a giant hand: a hidden final boss in a realistic art style, as a shock in the spirit of Omega Flowey (inspiration only, no copying).
  - After the fight he realises his mistake and uses his own power to purify the world.

**Suggestions agreed to keep in mind**
- **Foreshadow the twist** with the guide's lines and the records. For example:
  - he knows details of the human city;
  - he never goes near the altars ("I'll keep the power safe for you");
  - a human diary in the records shares his turn of phrase;
  - he gets angry about bad spirits but avoids talking about humans.
- **Give the redemption a trigger.** Either the good spirits spare or save him, which disproves "spirits cause pollution", or the altar power shows him humanity's own past.
- **Make the purification cost him something** (e.g. he fades away).
- **Tie the player's choices in:** the final boss throws the player's own Fast picks and pollution back at them. The line can change with the actual pollution reached.
- **Report fit:**
  - FR37: story about the Reclaimer and the world.
  - FR38: reveal more across runs, via records unlocked and saved with PlayerPrefs.
  - Increment 4: story plus player guidance.
  - Questionnaire 3.3.3.4: 40% chose stories or character conversations.

**Proposed beats**
1. Intro: the guide explains the world.
2. Level start: the guide states the objective and drops a hint.
3. Level done: fill the altar, purify the level, unlock a record.
4. Boss killed: unlock a record about that pollution's source.
5. Last level: the guide absorbs the altars, becomes the hand and reveals he was human.
6. Final fight: dialogue quotes the player's pollution choices.
7. Ending: he purifies the world at his own cost.

**Open questions**
- The guide's name.
- How many levels (City, Sewer, …, the pollution source)?
- One ending, or endings by pollution level?
- Text in English only?

## Final boss hand (model: Assets/Hand.fbx)
- Done: four clips in Assets/Animation/Hand (Hand_Idle, Hand_Slam, Hand_Swipe, Hand_Grab) and the HandBoss controller (triggers Slam / Swipe / Grab, back to Idle by itself).
- Timings for the boss script: Slam lands at 0.9 s; Swipe crosses the front from 0.8 to 1.25 s; Grab snaps shut at 1.05 s.
- To do: the boss script (choosing attacks, damage areas at those times, health), a HandBoss prefab, the texture for the hand, licence / credit for the model.

## Other open items
- Stage2-Sewer needs:
  - Can Popper `Pack Size` set to 5;
  - Player → PlayerPulse → `Blade Vfx Prefab` = AirBladeVFX;
  - the ItemSystem prefab dropped in;
  - a NavMesh bake.
- Elite and enemy models (code is ready; models to come).
- Experience curve tuning.
- GAGA (magician) as a third character.
- A second weapon found in-game.
- Range attacks via collider triggers (deferred).

## Report requirements not built yet (Table 3.4.1.1)
- Sound: the game has no music or sound effects yet. The Music / Sound sliders are saved (GameSettings.MusicVolume / SfxVolume) but nothing reads them until audio is added.
- Settings shows the controls but they cannot be rebound (FR04 says "control settings").
- FR18: a maximum player level, after which level-ups give automatic stat boosts instead of skill cards.
- FR37–FR38: story (see above).

## Level 3 - Forest (greybox built 2026-11-12)
- Scene Assets/Scenes/Stage3-Forest: flat ground 220 x 220, a river with an island and a spring branch, 5 plank bridges, invisible RiverBlockers, 5 PollutionSource objects (A-E). Mission "Purify the sources n/5".
- To do: bake the NavMesh (surface set to Physics Colliders); trees (healthy + dead), bridge model, source model (polluted / purified), rocks, bushes, mushrooms; river and trees changing with pollution; a boss at Source E?
- Note: scripts added after the session's machine restarted (PollutionSource, EnemySpawner.SpawnAt, PurifySourcesObjective) could not be compiled or simulated here - the test harness was lost.

## Level 4 - Pollution Source Land (greybox built 2026-11-12)
Scene `Stage4-Source`, purple + yellow-green. Rules live in `WaveDirector` and the scene's LevelSettings ("Waves").
- Not done: the ending after the altar is repaired (guide spirit absorbs the altar, becomes the hand, drags the player into the black endless scene = Level 5). Right now the level is simply won 2.5 s after the repair. Hook: `WaveDirector.OnAltarRepaired`.
- Not done: an on-screen arrow to the cave (the cave is at the north edge; only the banner says so).
- Not done: a roof / real cave model, real props (everything is cubes and cylinders), NavMesh bake.
- To tune in play: wave length (20 s), pollution drift, ambush size (40), elite chance after wave 10 (15%).
- Level 5 (black endless scene, hand boss) not started.

## Level 5 - The Void (scene built 2026-11-13)
Scene `Stage5-Void`: black endless ground that follows the player (`VoidScene`), white light streaks flashing past. No hand boss yet - it plays as a plain 5-minute survival with ordinary enemies and pollution bosses as a placeholder.

### JIM, the hand boss (script built 2026-11-14, untested)
`HandBoss` on the hand in `Stage5-Void`; 4 attacks in order (Grab / Slam / Swipe / Orbs), a 3 s pant after each. New clip `Hand_Point` + trigger `Point`.
- To tune in Unity: `reach`, `faceYaw` (if it faces away), radii, damage, hp (5000). Gizmos show the grab / slam areas when the hand is selected.
- Attack visuals are placeholder discs and balls; no boss health bar (only the mission tracker's %); no ending after it dies.
- Not done: the cutscene from Level 4 (hand drags the player in).

## Story (built 2026-11-16, untested)
All lines are in `Assets/Scripts/Story/StoryScript.cs`. `StoryDirector` watches the level and plays them through `StoryUI` (subtitle bar, black pages, fades). DUDU = `GuideSpirit` (glowing ball, Levels 1-4).
- Level 4 ending: needs the switched-off `EndingHand` object in `Stage4-Source`; goes straight to `Stage5-Void`.
- Level 5 ending: white fade, ending pages, back to the main menu.
- Void floor is TV static (`VoidScene`); the light streaks are gone.

## 2026-11-16: the void and JIM are the end of Level 4 (no Level 5)
`Stage5-Void` is gone. In `Stage4-Source` the root `Void` (switched off, 1000 m east of the map) holds the static floor and JIM; after the altar and the hand's grab, `VoidScene.Enter` hides `SourceLand`, changes light and camera and moves the player there - same scene, so level and skills are kept. Level 4's missions: 20 waves, the altar, Defeat JIM.
Levels are separate runs (each starts at Lv 1); the five are NOT merged into one scene.

## Ending (flow built 2026-11-18, untested; purification not in yet)
`EndingSequence` (survives scene loads): burst where JIM died -> flies over Stage1..4 with an `EnergyWave` running ahead of the camera, one caption per level, credits rolling, music -> "The end" -> main menu. Texts in `StoryScript` (Ending, Credits, EndingScenes). Music: a clip named `EndingMusic` in `Assets/Resources`.
Test: LevelSettings > Test Play Ending (any level).
Next: make the wave purify things as it passes (trees, tumours, altars, pools, crystals, fissure, fog/light).

### Ending purification (Level 4 done 2026-11-19, untested)
`LevelPurify.Collect()` finds things by name and the wave changes them as it passes: mountains / rocks / cave -> earth brown, pillars -> pale stone with their gas blown away, toxic pools -> purified twins, fissure and SourceCore off, pool lights off, fog and light to daylight. Levels 1-3: nothing yet. Ground of Level 4 not changed yet. Test: LevelSettings > Test Play Ending + Test Ending This Level Only.
