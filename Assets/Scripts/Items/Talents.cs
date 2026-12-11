using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// The talents a run is played with: three, chosen once when the first level begins, kept from level to level and
/// let go when the game is back at the main menu. Each is a way of playing - something gained, something paid - made
/// of the same stats the items change. They are put on the player again at the start of every level (a level's
/// player is a new one).
public static class Talents
{
    public const int Count = 3;

    public class Talent
    {
        public string name;
        public string[] gains, losses;
        public System.Action<GameObject> apply;
    }

    /// The talents chosen for this run (empty until they are chosen).
    public static readonly List<Talent> Chosen = new List<Talent>();
    public static bool Picked { get; private set; }
    /// Purifier: how many times as likely a Sustainable skill is to be dealt at a level-up.
    public static float SustainableBias = 1f;

    private static Talent[] all;
    public static Talent[] All { get { if (all == null) all = Build(); return all; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded += (scene, mode) => { if (scene.name == MainMenu.SceneName) Clear(); };
    }

    public static void Clear()
    {
        Chosen.Clear();
        Picked = false;
        SustainableBias = 1f;
    }

    public static void Choose(IEnumerable<Talent> talents)
    {
        Chosen.Clear();
        Chosen.AddRange(talents);
        Picked = true;
    }

    /// Puts the chosen talents on this level's player.
    public static void Apply(GameObject player)
    {
        SustainableBias = 1f;
        if (player == null) return;
        foreach (Talent t in Chosen) if (t.apply != null) t.apply(player);
        TalentProps.Wear(player);
    }

    private static Talent T(string name, string[] gains, string[] losses, System.Action<GameObject> apply)
    {
        return new Talent { name = name, gains = gains, losses = losses, apply = apply };
    }

    private static Talent[] Build()
    {
        System.Func<GameObject, PlayerStats> St = p => PlayerStats.For(p);
        System.Func<GameObject, PlayerHealth> Hp = p => p.GetComponent<PlayerHealth>();
        System.Action<GameObject, float> Speed = (p, by) => { var m = p.GetComponent<PlayerMove>(); if (m != null) m.moveSpeed *= by; };
        System.Action<float> Enemies = by => { var sp = Object.FindObjectOfType<EnemySpawner>(); if (sp != null) sp.spawnRateMultiplier *= by; };
        System.Action<float> Pollution = by => { if (PollutionManager.Instance != null) PollutionManager.Instance.riseRateMultiplier *= by; };
        string[] none = new string[0];
        return new[]
        {
            T("Cowboy", new[] { "Crit Chance +10%", "Crit Damage +20%" }, new[] { "Damage -5%" },
              p => { var s = St(p); s.critChance += 0.10f; s.critMultiplier += 0.2f; s.damageBonus -= 0.05f; }),
            T("Juggernaut", new[] { "Max HP +30", "Damage Taken -5%" }, new[] { "Move Speed -8%" },
              p => { var h = Hp(p); if (h != null) { h.ApplyMaxHpBonus(30f); h.ApplyDamageReduction(0.05f); } Speed(p, 0.92f); }),
            T("Windrunner", new[] { "Move Speed +10%", "Dodge +5%" }, new[] { "Max HP -15" },
              p => { Speed(p, 1.10f); St(p).dodgeChance += 0.05f; var h = Hp(p); if (h != null) h.ApplyMaxHpBonus(-15f); }),
            T("Purifier", new[] { "Pollution Rate -20%", "Sustainable skills offered more" }, new[] { "Damage -5%" },
              p => { Pollution(0.8f); SustainableBias *= 2f; St(p).damageBonus -= 0.05f; }),
            T("Overclocker", new[] { "Damage +10%", "Skill Cooldown -8%" }, new[] { "Pollution Rate +20%" },
              p => { var s = St(p); s.damageBonus += 0.10f; s.cooldownReduction += 0.08f; Pollution(1.2f); }),
            T("Scavenger", new[] { "Start with a random item", "Item swaps +1 on every card", "Pickup Range +30%" }, new[] { "Enemies +8%" },
              p =>
              {
                  var items = ItemSystem.Instance;
                  if (items != null) { items.itemSwaps += 1; ItemSystem.Item[] one = items.Deal(1); if (one.Length > 0) items.Grant(one[0]); }
                  var xp = p.GetComponent<PlayerXP>(); if (xp != null) xp.pickupRadiusMultiplier += 0.3f;
                  Enemies(1.08f);
              }),
            T("Scholar", new[] { "XP Gain +15%", "Skill card swaps +1" }, new[] { "Max HP -10" },
              p =>
              {
                  var xp = p.GetComponent<PlayerXP>(); if (xp != null) xp.xpGainMultiplier += 0.15f;
                  var ui = Object.FindObjectOfType<SkillUpgradeUI>(); if (ui != null) ui.skillRerolls += 1;
                  var h = Hp(p); if (h != null) h.ApplyMaxHpBonus(-10f);
              }),
            T("Brawler", new[] { "Attack +2" }, new[] { "Skill Cooldown +8%" },
              p => { var s = St(p); s.flatDamage += 2f; s.cooldownReduction -= 0.08f; }),
            T("Medic", new[] { "HP Regen +0.3%", "Level up: heal 10% of Max HP" }, new[] { "Damage -5%" },
              p => { var h = Hp(p); if (h != null) { h.regenPercentPerSecond += 0.003f; h.levelUpHeal += 0.1f; } St(p).damageBonus -= 0.05f; }),
            T("Giant Slayer", new[] { "Damage +20% vs enemies above 70% HP" }, new[] { "Attack -1" },
              p => { var s = St(p); s.bonusVsFresh += 0.2f; s.flatDamage -= 1f; }),
            T("Wide Reach", new[] { "Skill Area +15%" }, new[] { "Skill Cooldown +5%" },
              p => { var s = St(p); s.areaMultiplier += 0.15f; s.cooldownReduction -= 0.05f; }),
            T("Trapper", new[] { "Enemy Speed -8%" }, new[] { "Enemies +5%" },
              p => { St(p).enemySlow += 0.08f; Enemies(1.05f); }),
            T("Glass Cannon", new[] { "Damage +20%" }, new[] { "Max HP -30", "Damage Taken +10%" },
              p => { St(p).damageBonus += 0.20f; var h = Hp(p); if (h != null) { h.ApplyMaxHpBonus(-30f); h.ApplyDamageReduction(-0.10f); } }),
            T("Lucky", new[] { "Rare and Epic items twice as likely", "Chests appear more often" }, new[] { "XP Gain -10%" },
              p =>
              {
                  var items = ItemSystem.Instance;
                  if (items != null) { items.rareWeight *= 2f; items.topWeight *= 2f; items.chestChancePerMinute *= 1.5f; }
                  var xp = p.GetComponent<PlayerXP>(); if (xp != null) xp.xpGainMultiplier -= 0.10f;
              }),
            T("Iron Will", new[] { "Invincibility +0.4 s", "Damage Taken -3%" }, new[] { "Dodge -5%" },
              p => { var h = Hp(p); if (h != null) { h.invincibleDuration += 0.4f; h.ApplyDamageReduction(0.03f); } St(p).dodgeChance -= 0.05f; }),
        };
    }
}

/// The talents' own screen: all of them laid out, three to be chosen, when the run's first level begins. In the
/// levels after it, the chosen ones are only put on the new player.
public class TalentPicker : MonoBehaviour
{
    private const float TileW = 150f, TileH = 124f, Gap = 6f;
    private const int Columns = 5;
    private static readonly Color Dim = new Color(0.04f, 0.06f, 0.07f, 0.96f);
    // A chosen tile: light blue, apart from the green of the numbers on it.
    private static readonly Color Picked = new Color(0.45f, 0.72f, 1f, 1f);

    private class Tile
    {
        public RectTransform root;
        public Image fill, edge;
        public TMP_Text lines;
        public List<StatIcons.Mark> marks;
        public bool placed;
    }

    /// Called at the start of every level (ItemSystem): chooses, or puts on what was chosen.
    public static void Begin()
    {
        TalentProps.ClearPlaced();
        // (no choosing in the ending, nor in the void - but talents already chosen are put on there too: JIM's fight taken up again)
        if (EndingSequence.Active || (FindObjectOfType<VoidScene>() != null && !Talents.Picked)) return;
        Choosing = !Talents.Picked;
        var go = new GameObject("TalentPicker");
        go.AddComponent<TalentPicker>().StartCoroutine("Run");
    }

    /// The talents are still to be chosen in this level: their screen is up, or about to be (the story waits for it).
    public static bool Choosing { get; private set; }

    private bool mine;
    private void OnDestroy()
    {
        Choosing = false;
        if (mine && Time.timeScale == 0f) Time.timeScale = 1f;
    }

    private IEnumerator Run()
    {
        // The player, once it has had its own start (its health filled, its starting speed remembered).
        GameObject player = null;
        while (player == null) { player = GameObject.FindGameObjectWithTag("Player"); yield return null; }
        yield return null;

        if (Talents.Picked) { Talents.Apply(player); Destroy(gameObject); yield break; }

        // Its turn: nothing else is holding the game still (the level's title card, the weapon's card).
        while (Time.timeScale == 0f || StageTitleCard.Showing || WeaponIntroCard.Waiting) yield return null;
        mine = true;
        Time.timeScale = 0f;

        Canvas canvas = HudBuilder.CreateCanvas(transform, "Talents", 72);
        var group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        Image dim = HudBuilder.CreateImage("Dim", canvas.transform, new Color(0f, 0f, 0f, 0.78f));
        HudBuilder.Stretch(dim.rectTransform, 0f, 0f, 0f, 0f);

        Talents.Talent[] all = Talents.All;
        int rows = (all.Length + Columns - 1) / Columns;
        float wide = Columns * TileW + (Columns - 1) * Gap, high = rows * TileH + (rows - 1) * Gap;

        // Everything hangs from one point in the middle, shrunk until the heading above the tiles and the button
        // under them are on the screen too (the canvas is 800 wide: on a 16:9 screen only 450 high).
        var fit = new GameObject("Fit", typeof(RectTransform)).GetComponent<RectTransform>();
        fit.SetParent(canvas.transform, false);
        HudBuilder.Pin(fit, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        float room = HudBuilder.ReferenceResolution.x * Screen.height / Mathf.Max(1f, Screen.width);
        float size = Mathf.Min(1f, (room - 16f) / (high + 104f), (HudBuilder.ReferenceResolution.x - 16f) / wide);
        fit.localScale = new Vector3(size, size, 1f);

        TMP_Text heading = HudBuilder.CreateText("Heading", fit, 15f, TextAlignmentOptions.Center, Color.white);
        HudBuilder.Pin(heading.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, high * 0.5f + 24f), new Vector2(600f, 22f));
        heading.characterSpacing = 8f;
        heading.fontStyle = FontStyles.Bold;

        var tiles = new List<Tile>();
        for (int i = 0; i < all.Length; i++)
        {
            int col = i % Columns, row = i / Columns;
            var tile = new Tile();
            tile.fill = HudBuilder.CreateImage("Talent", fit, Dim);
            tile.fill.sprite = FlatCardArt.Panel;
            tile.fill.type = Image.Type.Sliced;
            tile.root = tile.fill.rectTransform;
            HudBuilder.Pin(tile.root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                           new Vector2(-wide * 0.5f + TileW * 0.5f + col * (TileW + Gap), high * 0.5f - TileH * 0.5f - row * (TileH + Gap)), new Vector2(TileW, TileH));
            tile.edge = HudBuilder.CreateImage("Edge", tile.root, new Color(1f, 1f, 1f, 0.25f));
            tile.edge.sprite = FlatCardArt.Outline;
            tile.edge.type = Image.Type.Sliced;
            HudBuilder.Stretch(tile.edge.rectTransform, 0f, 0f, 0f, 0f);

            TMP_Text name = HudBuilder.CreateText("Name", tile.root, 11f, TextAlignmentOptions.Top, Color.white);
            HudBuilder.Pin(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(TileW - 12f, 16f));
            name.fontStyle = FontStyles.Bold;
            name.text = Loc.T(all[i].name).ToUpper();

            tile.marks = new List<StatIcons.Mark>();
            tile.lines = HudBuilder.CreateText("Lines", tile.root, 8.6f, TextAlignmentOptions.Top, Color.white);
            HudBuilder.Pin(tile.lines.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(TileW - 14f, TileH - 34f));
            tile.lines.enableWordWrapping = true;
            tile.lines.overflowMode = TextOverflowModes.Truncate;
            tile.lines.text = StatIcons.Lines(all[i].gains, all[i].losses, tile.marks);
            tiles.Add(tile);
        }

        Image go = HudBuilder.CreateImage("Start", fit, Dim);
        go.sprite = FlatCardArt.Panel;
        go.type = Image.Type.Sliced;
        HudBuilder.Pin(go.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -high * 0.5f - 30f), new Vector2(240f, 34f));
        TMP_Text goText = HudBuilder.CreateText("Text", go.transform, 12f, TextAlignmentOptions.Center, Color.white);
        HudBuilder.Stretch(goText.rectTransform, 0f, 0f, 0f, 0f);
        goText.characterSpacing = 6f;
        goText.fontStyle = FontStyles.Bold;

        var chosen = new List<int>();
        float up = 0f;
        bool done = false;
        while (!done)
        {
            Time.timeScale = 0f;   // (held still under it)
            up += Time.unscaledDeltaTime;
            group.alpha = Mathf.Max(group.alpha, Mathf.Clamp01(up / 0.3f));
            heading.text = Loc.T("CHOOSE UP TO") + " " + Talents.Count + " " + Loc.T("TALENTS") + "   " + chosen.Count + " / " + Talents.Count;
            bool ready = chosen.Count >= 1;   // (one is enough: up to Talents.Count may be taken)
            goText.text = Loc.T("ENTER");
            bool overGo = RectTransformUtility.RectangleContainsScreenPoint(go.rectTransform, Input.mousePosition, null);
            go.color = ready ? Color.Lerp(Dim, Picked, overGo ? 0.6f : 0.4f) : Dim;
            goText.color = ready ? Color.white : new Color(1f, 1f, 1f, 0.45f);

            bool click = up > 0.35f && Input.GetMouseButtonDown(0);
            for (int i = 0; i < tiles.Count; i++)
            {
                Tile t = tiles[i];
                if (!t.placed) { t.placed = true; StatIcons.Place(t.lines, t.marks, 0.9f); }
                bool over = RectTransformUtility.RectangleContainsScreenPoint(t.root, Input.mousePosition, null);
                bool on = chosen.Contains(i);
                t.edge.color = on ? Picked : new Color(1f, 1f, 1f, over ? 0.7f : 0.25f);
                t.fill.color = on ? Color.Lerp(Dim, Picked, 0.32f) : Dim;
                t.root.localScale = Vector3.Lerp(t.root.localScale, Vector3.one * (over ? 1.04f : 1f), 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
                if (click && over)
                {
                    if (on) chosen.Remove(i);
                    else if (chosen.Count < Talents.Count) chosen.Add(i);
                    AudioManager.Click();
                }
            }
            if (ready && click && overGo) { done = true; AudioManager.Click(); }   // (by a click only: no key starts the run)
            yield return null;
        }

        var picked = new List<Talents.Talent>();
        foreach (int i in chosen) picked.Add(all[i]);
        Talents.Choose(picked);

        float out_ = 0f;
        while (out_ < 0.2f) { out_ += Time.unscaledDeltaTime; group.alpha = 1f - Mathf.Clamp01(out_ / 0.2f); yield return null; }
        mine = false;
        Time.timeScale = 1f;
        Talents.Apply(player);
        Destroy(gameObject);
    }
}
