using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// A keyboard-only browser over the skill pool and enemy roster, built
/// entirely at runtime (same approach as the 2D project's UIManager) so it
/// scales with however many skills/enemy types exist without hand-built
/// Editor cards.
///
/// Unlike a static preview, this runs a real practice-dummy scene: real
/// enemies are hidden and the spawner paused (not Time.timeScale, since
/// that would freeze the very skill Update() loops we want to watch play
/// out), the player is frozen in place, and a stationary EnemyChase dummy
/// stands in front of them. Browsing to an unlockable skill temporarily
/// bumps its real level to 1 (or leaves it alone if already picked for
/// real) so its own production code runs and attacks the dummy exactly as
/// it would in a real run - no separate demo-only effect code to keep in
/// sync with gameplay.
public class CodexUI : MonoBehaviour
{
    public SkillUpgradeUI skillUpgradeUI;
    public EnemySpawner enemySpawner;
    public Transform player;
    public KeyCode toggleKey = KeyCode.Tab;

    private enum EntryType { Skill, EnemyType }

    private class Entry
    {
        public EntryType type;
        public string title;
        public string subtitle;
        public string description;
        public Color color;
        public float scale = 1f;
    }

    private readonly List<Entry> entries = new List<Entry>();
    private int index;
    private bool isOpen;

    private GameObject panel;
    private TMP_Text titleText;
    private TMP_Text subtitleText;
    private TMP_Text descText;
    private TMP_Text counterText;
    private Image colorSwatch;

    private class Dummy
    {
        public GameObject go;
        public Renderer rend;
        public Vector3 anchorPos;
    }

    // Two, not one - single-target skills only need one, but multi-target
    // ones (Chain Lightning jumping to a second enemy, Scrap Scatter's
    // extra target) have nothing to demo against with just one dummy.
    private readonly List<Dummy> dummies = new List<Dummy>();
    private readonly List<GameObject> hiddenEnemies = new List<GameObject>();

    private System.Func<int> forcedGetter;
    private System.Action<int> forcedSetter;
    private int forcedSavedLevel;
    private bool hasForced;

    private void Start()
    {
        BuildUI();
        panel.SetActive(false);
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            if (isOpen) Close();
            else if (LevelManager.Instance == null || !LevelManager.Instance.Finished) Open();
        }

        if (!isOpen) return;

        if (Input.GetKeyDown(KeyCode.DownArrow)) Move(1);
        if (Input.GetKeyDown(KeyCode.UpArrow)) Move(-1);

        // Belt-and-suspenders: pin each dummy to its spawn point every
        // frame regardless of knockback/separation forces from whatever
        // skill is currently hitting it.
        foreach (var d in dummies)
            if (d.go != null) d.go.transform.position = d.anchorPos;
    }

    private void Open()
    {
        BuildEntries();
        if (entries.Count == 0) return;

        isOpen = true;
        panel.SetActive(true);
        EnterDemoMode();
        index = 0;
        Show();
    }

    private void Close()
    {
        isOpen = false;
        panel.SetActive(false);
        RestoreForcedSkill();
        ExitDemoMode();
    }

    private void Move(int dir)
    {
        index = (index + dir + entries.Count) % entries.Count;
        Show();
    }

    private void Show()
    {
        RestoreForcedSkill();

        var e = entries[index];
        titleText.text = e.title;
        subtitleText.text = e.subtitle;
        descText.text = e.description;
        counterText.text = (index + 1) + " / " + entries.Count;
        colorSwatch.color = e.color;

        foreach (var d in dummies)
        {
            if (d.go == null) continue;

            if (e.type == EntryType.EnemyType)
            {
                d.rend.material.color = e.color;
                d.go.transform.localScale = Vector3.one * e.scale;
            }
            else
            {
                d.rend.material.color = new Color(0.6f, 0.6f, 0.6f);
                d.go.transform.localScale = Vector3.one;
            }
        }

        if (e.type == EntryType.Skill)
            TryForceSkillLevel(e.title);
    }

    // ---------- demo mode: hide real enemies, freeze the player, spawn a stationary dummy ----------

    private void EnterDemoMode()
    {
        hiddenEnemies.Clear();
        foreach (var go in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            go.SetActive(false);
            hiddenEnemies.Add(go);
        }

        if (enemySpawner != null) enemySpawner.enabled = false;

        // Freeze the pollution meters too - browsing the Codex shouldn't
        // let them drift up or summon a boss behind the panel.
        if (PollutionManager.Instance != null) PollutionManager.Instance.SetPaused(true);

        var move = player != null ? player.GetComponent<PlayerMove>() : null;
        if (move != null) move.enabled = false;

        SpawnDummy(-1f);
        SpawnDummy(1f);
    }

    private void ExitDemoMode()
    {
        foreach (var go in hiddenEnemies)
            if (go != null) go.SetActive(true);
        hiddenEnemies.Clear();

        if (enemySpawner != null) enemySpawner.enabled = true;

        if (PollutionManager.Instance != null) PollutionManager.Instance.SetPaused(false);

        var move = player != null ? player.GetComponent<PlayerMove>() : null;
        if (move != null) move.enabled = true;

        foreach (var d in dummies)
            if (d.go != null) Destroy(d.go);
        dummies.Clear();
    }

    private void SpawnDummy(float lateralOffset)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = "CodexDummy";
        go.tag = "Enemy"; // so every skill's own FindGameObjectsWithTag("Enemy") targets it for real

        Vector3 basePos = player != null ? player.position + new Vector3(0f, 0f, 3f) : Vector3.forward * 3f;
        Vector3 pos = basePos + new Vector3(lateralOffset, 0f, 0f);
        go.transform.position = pos;

        var rend = go.GetComponent<Renderer>();

        var chase = go.AddComponent<EnemyChase>();
        chase.moveSpeed = 0f;      // never chases - stays put for the demo
        chase.maxHp = 999999f;     // survives however much punishment gets thrown at it
        chase.contactDamage = 0f;  // never hurts the (frozen) player
        // Knockback stays off entirely - continuous auto-fire kept punting
        // it further away every hit with nothing pulling it back.
        chase.knockbackForce = 0f;

        dummies.Add(new Dummy { go = go, rend = rend, anchorPos = pos });
    }

    // ---------- forcing a skill's level on for its demo, restoring it after ----------

    private void TryForceSkillLevel(string skillName)
    {
        if (!TryGetLevelAccessors(skillName, out var getter, out var setter)) return;

        forcedSavedLevel = getter();
        if (forcedSavedLevel <= 0) setter(1);

        forcedGetter = getter;
        forcedSetter = setter;
        hasForced = true;
    }

    private void RestoreForcedSkill()
    {
        if (hasForced && forcedSetter != null) forcedSetter(forcedSavedLevel);
        hasForced = false;
        forcedGetter = null;
        forcedSetter = null;
    }

    /// Only the "unlockable" skills have a level to force - pure stat cards
    /// (Rapid Fire, Armor Plating, etc.) have nothing to demo beyond the
    /// player's baseline auto-fire, which is already live against the dummy.
    private bool TryGetLevelAccessors(string skillName, out System.Func<int> getter, out System.Action<int> setter)
    {
        getter = null;
        setter = null;
        if (skillUpgradeUI == null) return false;

        switch (skillName)
        {
            case "Reclaimer Chainsaw":
                if (skillUpgradeUI.playerMelee == null) return false;
                getter = () => skillUpgradeUI.playerMelee.level;
                setter = v => skillUpgradeUI.playerMelee.level = v;
                return true;
            case "Reclaimed Shield":
                if (skillUpgradeUI.playerOrbShield == null) return false;
                getter = () => skillUpgradeUI.playerOrbShield.level;
                setter = v => skillUpgradeUI.playerOrbShield.level = v;
                return true;
            case "Reclaimed Heat Beam":
                if (skillUpgradeUI.playerBeam == null) return false;
                getter = () => skillUpgradeUI.playerBeam.level;
                setter = v => skillUpgradeUI.playerBeam.level = v;
                return true;
            case "Purifying Mine":
                if (skillUpgradeUI.playerMineDropper == null) return false;
                getter = () => skillUpgradeUI.playerMineDropper.level;
                setter = v => skillUpgradeUI.playerMineDropper.level = v;
                return true;
            case "Corrosive Cloud":
                if (skillUpgradeUI.playerCloud == null) return false;
                getter = () => skillUpgradeUI.playerCloud.level;
                setter = v => skillUpgradeUI.playerCloud.level = v;
                return true;
            case "Spore Cloud":
                if (skillUpgradeUI.playerSporeCloud == null) return false;
                getter = () => skillUpgradeUI.playerSporeCloud.level;
                setter = v => skillUpgradeUI.playerSporeCloud.level = v;
                return true;
            case "Symbiotic Vines":
                if (skillUpgradeUI.playerVines == null) return false;
                getter = () => skillUpgradeUI.playerVines.level;
                setter = v => skillUpgradeUI.playerVines.level = v;
                return true;
            case "Greening Pulse":
                if (skillUpgradeUI.playerPulse == null) return false;
                getter = () => skillUpgradeUI.playerPulse.level;
                setter = v => skillUpgradeUI.playerPulse.level = v;
                return true;
            case "Mycelium Network":
                if (skillUpgradeUI.playerMycelium == null) return false;
                getter = () => skillUpgradeUI.playerMycelium.level;
                setter = v => skillUpgradeUI.playerMycelium.level = v;
                return true;
            case "Chain Lightning":
                if (skillUpgradeUI.playerShoot == null) return false;
                getter = () => skillUpgradeUI.playerShoot.chainLevel;
                setter = v => skillUpgradeUI.playerShoot.chainLevel = v;
                return true;
            case "Piercing Rounds":
                if (skillUpgradeUI.playerShoot == null) return false;
                getter = () => skillUpgradeUI.playerShoot.pierceLevel;
                setter = v => skillUpgradeUI.playerShoot.pierceLevel = v;
                return true;
            case "Scrap Scatter":
                if (skillUpgradeUI.playerShoot == null) return false;
                getter = () => skillUpgradeUI.playerShoot.extraTargets;
                setter = v => skillUpgradeUI.playerShoot.extraTargets = v;
                return true;
            default:
                return false;
        }
    }

    // ---------- entries ----------

    private void BuildEntries()
    {
        entries.Clear();

        if (skillUpgradeUI != null && skillUpgradeUI.AllSkills != null)
        {
            foreach (var s in skillUpgradeUI.AllSkills)
            {
                entries.Add(new Entry
                {
                    type = EntryType.Skill,
                    title = s.skillName,
                    subtitle = "Skill · " + s.category,
                    description = s.description + "\n\nPollution: " + s.pollutionText,
                    color = SkillUpgradeUI.GetCategoryColor(s.category)
                });
            }
        }

        if (enemySpawner != null && enemySpawner.enemyTypes != null)
        {
            foreach (var t in enemySpawner.enemyTypes)
            {
                entries.Add(new Entry
                {
                    type = EntryType.EnemyType,
                    title = t.name,
                    subtitle = "Enemy Type",
                    description = string.Format(
                        "HP x{0:0.0}   Speed x{1:0.0}   Damage x{2:0.0}   Scale x{3:0.0}",
                        t.hpMult, t.speedMult, t.damageMult, t.scale) +
                        "\n\nSpawns more, and tougher, as " + t.pollutionType + " pollution rises",
                    color = t.color,
                    scale = t.scale
                });
            }
        }
    }

    // ---------- UI construction (built at runtime, no Editor setup needed) ----------

    private void BuildUI()
    {
        var canvasGO = new GameObject("CodexCanvas");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100; // draw above the rest of the HUD
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        canvasGO.AddComponent<GraphicRaycaster>();

        if (FindObjectOfType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        // Only covers the bottom of the screen so the demo scene (player +
        // dummy, mid-skill) stays visible above it.
        panel = new GameObject("CodexPanel", typeof(RectTransform));
        panel.transform.SetParent(canvasGO.transform, false);
        var panelRt = panel.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0f, 0f);
        panelRt.anchorMax = new Vector2(1f, 0.28f);
        panelRt.offsetMin = Vector2.zero;
        panelRt.offsetMax = Vector2.zero;
        var panelImg = panel.AddComponent<Image>();
        panelImg.color = new Color(0.05f, 0.05f, 0.06f, 0.85f);

        colorSwatch = CreateImage("ColorSwatch", panel.transform, new Vector2(0.01f, 0.15f), new Vector2(0.05f, 0.85f));

        titleText = CreateText("Title", panel.transform, 26, TextAlignmentOptions.Left, new Vector2(0.07f, 0.55f), new Vector2(0.7f, 0.9f));

        subtitleText = CreateText("Subtitle", panel.transform, 14, TextAlignmentOptions.Left, new Vector2(0.07f, 0.4f), new Vector2(0.7f, 0.55f));
        subtitleText.color = new Color(0.75f, 0.75f, 0.75f);

        descText = CreateText("Description", panel.transform, 15, TextAlignmentOptions.TopLeft, new Vector2(0.07f, 0.05f), new Vector2(0.85f, 0.38f));

        counterText = CreateText("Counter", panel.transform, 14, TextAlignmentOptions.TopRight, new Vector2(0.85f, 0.75f), new Vector2(0.99f, 0.95f));

        var hint = CreateText("Hint", panel.transform, 12, TextAlignmentOptions.BottomRight, new Vector2(0.7f, 0.02f), new Vector2(0.99f, 0.2f));
        hint.text = "↑/↓ Switch   ·   Tab Close";
        hint.color = new Color(0.6f, 0.6f, 0.6f);
    }

    private TMP_Text CreateText(string name, Transform parent, int size, TextAlignmentOptions align, Vector2 anchorMin, Vector2 anchorMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.alignment = align;
        text.color = Color.white;
        return text;
    }

    private Image CreateImage(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        return go.AddComponent<Image>();
    }
}
