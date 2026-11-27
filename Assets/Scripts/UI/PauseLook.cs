using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// The pause screen as it is shown, built in code over a dimmed game (the
/// screen laid out in each level's scene is left switched off):
///
///   a dark window with a bright edge - the player's numbers in a column on
///   the left; on the right every skill taken as a tile with its icon and
///   its level in pips (gold once maxed), with a box under them that tells
///   what the hovered skill does (and lists the items while nothing is
///   hovered); the buttons along the bottom.
///
/// PauseMenu makes it the first time the game is paused and fills it each time.
public class PauseLook : MonoBehaviour
{
    // The canvas is 800 wide and, on a 16:9 screen, 450 high.
    private const float Width = 744f, Height = 404f, Pad = 16f;
    private const float TileW = 54f, TileH = 62f, TileStep = 57f, TileRows = 64f;
    private const int Columns = 8;

    private static readonly Color Dim = new Color(0.01f, 0.02f, 0.03f, 0.8f);
    private static readonly Color WindowColor = new Color(0.06f, 0.07f, 0.09f, 0.97f);
    private static readonly Color CardColor = new Color(1f, 1f, 1f, 0.045f);
    private static readonly Color Accent = new Color(0.55f, 1f, 0.75f);
    private static readonly Color Gold = new Color(1f, 0.8f, 0.22f);
    private static readonly Color Soft = new Color(0.72f, 0.76f, 0.78f);
    private static readonly Color TileColor = new Color(0.12f, 0.14f, 0.17f, 1f);

    private PauseMenu menu;
    private TMP_Text levelText, statNames, statValues, skillsHeading, detailTitle, detailText;
    private RectTransform grid;
    private readonly List<Tile> tiles = new List<Tile>();
    private string idleTitle = "", idleText = "";

    private class Tile
    {
        public GameObject root;
        public Image icon, edge;
        public Image[] pips;
        public PauseTile hover;
    }

    public static PauseLook Build(PauseMenu menu)
    {
        Canvas canvas = MenuBuilder.Canvas("PauseScreen", 150);
        var look = canvas.gameObject.AddComponent<PauseLook>();
        look.menu = menu;
        look.Make(canvas.transform);
        canvas.gameObject.SetActive(false);
        return look;
    }

    private void Make(Transform canvas)
    {
        MenuBuilder.Backdrop(canvas, Dim);

        // The window: a shadow, the body, a bright edge.
        RectTransform window = Box("Window", canvas, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Width, Height));
        Image shadow = Piece("Shadow", window, FlatCardArt.Panel, new Color(0f, 0f, 0f, 0.5f), 1f);
        HudBuilder.Stretch(shadow.rectTransform, -8f, -12f, -8f, -4f);
        Image body = Piece("Body", window, FlatCardArt.Panel, WindowColor, 1f);
        HudBuilder.Stretch(body.rectTransform, 0f, 0f, 0f, 0f);
        Image rim = Piece("Edge", window, FlatCardArt.Outline, new Color(1f, 1f, 1f, 0.22f), 1f);
        HudBuilder.Stretch(rim.rectTransform, 0f, 0f, 0f, 0f);

        // Heading.
        TMP_Text title = Text("Title", window, 22f, TextAlignmentOptions.TopLeft, Color.white, true);
        title.text = "PAUSED";
        title.characterSpacing = 6f;
        Place(title.rectTransform, Pad + 2f, -12f, 300f, 28f);
        levelText = Text("Level", window, 12f, TextAlignmentOptions.TopRight, Soft, true);
        Place(levelText.rectTransform, Width - Pad - 400f, -19f, 400f, 18f);
        Image line = HudBuilder.CreateImage("Line", window, new Color(Accent.r, Accent.g, Accent.b, 0.7f));
        line.raycastTarget = false;
        Place(line.rectTransform, Pad, -44f, Width - Pad * 2f, 1.5f);

        // Left: the numbers.
        RectTransform stats = Card("Stats", window, Pad, -54f, 210f, 286f);
        TMP_Text statsHeading = Text("Heading", stats, 10f, TextAlignmentOptions.TopLeft, Accent, true);
        statsHeading.text = "STATS";
        statsHeading.characterSpacing = 8f;
        Place(statsHeading.rectTransform, 10f, -8f, 150f, 14f);
        statNames = Text("Names", stats, 10.5f, TextAlignmentOptions.TopLeft, Soft, false);
        Place(statNames.rectTransform, 10f, -26f, 190f, 254f);
        statValues = Text("Values", stats, 10.5f, TextAlignmentOptions.TopRight, Color.white, false);   // (the same weight as the names: a bold face has its own line height and the two columns would drift apart)
        Place(statValues.rectTransform, 10f, -26f, 190f, 254f);
        statNames.lineSpacing = statValues.lineSpacing = 6f;

        // Right: the skills, and what the hovered one does.
        float left = Pad + 210f + 14f, wide = Width - Pad - left;
        skillsHeading = Text("SkillsHeading", window, 10f, TextAlignmentOptions.TopLeft, Accent, true);
        skillsHeading.characterSpacing = 8f;
        Place(skillsHeading.rectTransform, left + 2f, -56f, wide, 14f);
        grid = Box("Grid", window, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(left, -74f), new Vector2(wide, TileRows * 3f));

        RectTransform detail = Card("Detail", window, left, -270f, wide, 70f);
        detailTitle = Text("Title", detail, 11.5f, TextAlignmentOptions.TopLeft, Color.white, true);
        Place(detailTitle.rectTransform, 10f, -7f, wide - 20f, 16f);
        detailText = Text("Text", detail, 9.5f, TextAlignmentOptions.TopLeft, Soft, false);
        detailText.enableWordWrapping = true;
        detailText.overflowMode = TextOverflowModes.Ellipsis;
        Place(detailText.rectTransform, 10f, -24f, wide - 20f, 42f);

        // Bottom: the buttons.
        var style = new MenuBuilder.Style
        {
            buttonSprite = FlatCardArt.Panel,
            buttonColor = new Color(0.14f, 0.17f, 0.2f, 1f),
            buttonHover = new Color(0.2f, 0.42f, 0.32f, 1f),
            buttonPressed = new Color(0.3f, 0.6f, 0.44f, 1f),
        };
        string[] labels = { "Resume", "Restart", "Settings", menu.LeavesToMenu ? "Main Menu" : "Quit" };
        System.Action[] actions = { menu.Resume, menu.Restart, menu.OpenSettings, menu.AskQuit };
        float buttonW = (Width - Pad * 2f - 12f * 3f) / 4f;
        for (int i = 0; i < labels.Length; i++)
        {
            Button b = MenuBuilder.Button(window, labels[i], actions[i], new Vector2(buttonW, 34f), style);
            ((Image)b.targetGraphic).pixelsPerUnitMultiplier = 1.6f;
            Place((RectTransform)b.transform, Pad + i * (buttonW + 12f), -(Height - Pad - 34f), buttonW, 34f);
            // The first is the way back to the game: marked with the accent colour.
            if (i == 0)
            {
                Image mark = Piece("Mark", b.transform, FlatCardArt.Outline, new Color(Accent.r, Accent.g, Accent.b, 0.75f), 1.6f);
                HudBuilder.Stretch(mark.rectTransform, 0f, 0f, 0f, 0f);
            }
        }
    }

    // ---------- showing ----------

    public void Show(string names, string values)
    {
        gameObject.SetActive(true);
        statNames.text = names;
        statValues.text = values;
        var level = LevelManager.Instance;
        levelText.text = level != null && level.Level != null ? level.Level.name.ToUpper() : "";

        var ui = FindObjectOfType<SkillUpgradeUI>();
        var taken = new List<SkillUpgradeUI.SkillOption>();
        if (ui != null && ui.AllSkills != null)
            foreach (var s in ui.AllSkills)
                if (s.level > 0 && !(s.pair != null && s.pair.sustainable == s)) taken.Add(s);   // a pair once, under its Fast half

        skillsHeading.text = "SKILLS  <color=#B8C2C7>" + taken.Count + "</color>";
        while (tiles.Count < taken.Count) tiles.Add(MakeTile(tiles.Count));
        for (int i = 0; i < tiles.Count; i++)
        {
            bool used = i < taken.Count;
            tiles[i].root.SetActive(used);
            if (used) Fill(tiles[i], taken[i], ui);
        }

        // With nothing hovered the box lists the items.
        var items = ItemSystem.Instance;
        if (items != null && items.Owned.Count > 0)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var item in items.Owned)
            {
                if (sb.Length > 0) sb.Append("   ");
                sb.Append("<color=#FFFFFF>").Append(item.name).Append("</color> ").Append(item.description);
            }
            idleTitle = "ITEMS  " + items.Owned.Count;
            idleText = sb.ToString();
        }
        else
        {
            idleTitle = taken.Count > 0 ? "Point at a skill to see what it does" : "No skills yet";
            idleText = "No items yet. Elites sometimes drop one; pollution bosses always do.";
        }
        Idle();
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }

    private void Idle()
    {
        detailTitle.text = idleTitle;
        detailTitle.color = Soft;
        detailText.text = idleText;
    }

    private Tile MakeTile(int index)
    {
        var tile = new Tile();
        RectTransform box = Box("Skill", grid, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2((index % Columns) * TileStep + TileW * 0.5f, -(index / Columns) * TileRows - TileH * 0.5f), new Vector2(TileW, TileH));
        tile.root = box.gameObject;

        Image back = Piece("Back", box, FlatCardArt.Panel, TileColor, 1.8f);
        back.raycastTarget = true;   // what the mouse points at
        HudBuilder.Stretch(back.rectTransform, 0f, 0f, 0f, 0f);
        // (a little light along its top, a little dark along its bottom)
        Image shine = Piece("Shine", box, FlatCardArt.Panel, new Color(1f, 1f, 1f, 0.06f), 1.8f);
        HudBuilder.StretchFraction(shine.rectTransform, 0f, 0.5f, 1f, 1f);
        tile.edge = Piece("Edge", box, FlatCardArt.Outline, Color.white, 1.8f);
        HudBuilder.Stretch(tile.edge.rectTransform, 0f, 0f, 0f, 0f);

        tile.icon = HudBuilder.CreateImage("Icon", box, Color.white);
        tile.icon.raycastTarget = false;
        tile.icon.preserveAspect = true;
        HudBuilder.Pin(tile.icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -5f), new Vector2(40f, 40f));

        tile.pips = new Image[SkillUpgradeUI.MaxLevel];
        for (int i = 0; i < tile.pips.Length; i++)
        {
            tile.pips[i] = HudBuilder.CreateImage("Pip" + (i + 1), box, Color.white);
            tile.pips[i].sprite = FlatCardArt.Disc;
            tile.pips[i].raycastTarget = false;
            HudBuilder.Pin(tile.pips[i].rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2((i - (tile.pips.Length - 1) * 0.5f) * 8f, 8f), new Vector2(5.5f, 5.5f));
        }

        tile.hover = back.gameObject.AddComponent<PauseTile>();
        tile.hover.grows = box;
        return tile;
    }

    private void Fill(Tile tile, SkillUpgradeUI.SkillOption s, SkillUpgradeUI ui)
    {
        // Its icon: the branch's once one was taken, its diamond at Lv 5, otherwise its own.
        Sprite icon = s.chosenBranch != null ? ui.IconFor(s.chosenBranch.branchName) : null;
        if (icon == null) icon = ui.IconFor(ui.IconNameAt(s, s.level));
        if (icon == null && s.pair != null) icon = ui.IconFor(s.pair.sustainable.skillName);
        tile.icon.sprite = icon;
        tile.icon.enabled = icon != null;

        bool maxed = s.IsMaxed;
        Color lit = maxed ? Gold : Accent;
        tile.edge.color = maxed ? new Color(Gold.r, Gold.g, Gold.b, 0.85f) : new Color(1f, 1f, 1f, 0.16f);
        for (int i = 0; i < tile.pips.Length; i++)
            tile.pips[i].color = i < s.level ? lit : new Color(1f, 1f, 1f, 0.14f);

        string name = s.pair != null ? s.pair.fast.skillName + " / " + s.pair.sustainable.skillName : s.skillName;
        string heading = name + "   " + (maxed ? "MAX" : "Lv " + s.level) + (s.chosenBranch != null ? "   >  " + s.chosenBranch.branchName : "");
        string text = PauseMenu.Describe(s).Replace("\n\n", "   ").Replace("\n", "   ");
        Color normal = tile.edge.color;
        tile.hover.enter = () =>
        {
            detailTitle.text = heading;
            detailTitle.color = maxed ? Gold : Color.white;
            detailText.text = text;
            tile.edge.color = maxed ? Gold : new Color(1f, 1f, 1f, 0.7f);
        };
        tile.hover.exit = () =>
        {
            tile.edge.color = normal;
            Idle();
        };
    }

    // ---------- pieces ----------

    private static RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        HudBuilder.Pin(rt, anchor, pivot, position, size);
        return rt;
    }

    /// A box 'x' from the window's left edge and 'y' (negative) down from its top.
    private static void Place(RectTransform rt, float x, float y, float width, float height)
    {
        HudBuilder.Pin(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(width, height));
    }

    private static RectTransform Card(string name, Transform parent, float x, float y, float width, float height)
    {
        Image card = Piece(name, parent, FlatCardArt.Panel, CardColor, 1.6f);
        Place(card.rectTransform, x, y, width, height);
        Image rim = Piece("Edge", card.transform, FlatCardArt.Outline, new Color(1f, 1f, 1f, 0.08f), 1.6f);
        HudBuilder.Stretch(rim.rectTransform, 0f, 0f, 0f, 0f);
        return card.rectTransform;
    }

    private static Image Piece(string name, Transform parent, Sprite sprite, Color color, float corners)
    {
        Image img = HudBuilder.CreateImage(name, parent, color);
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = corners;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text Text(string name, Transform parent, float size, TextAlignmentOptions align, Color color, bool bold)
    {
        TMP_Text t = HudBuilder.CreateText(name, parent, size, align, color);
        if (bold) t.fontStyle = FontStyles.Bold;
        t.enableWordWrapping = false;
        t.richText = true;
        return t;
    }
}

/// A skill tile of the pause screen under the mouse: tells PauseLook, and swells a little.
public class PauseTile : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public System.Action enter, exit;
    public RectTransform grows;
    private bool over;

    public void OnPointerEnter(PointerEventData eventData)
    {
        over = true;
        if (enter != null) enter();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        over = false;
        if (exit != null) exit();
    }

    private void OnDisable()
    {
        over = false;
        if (grows != null) grows.localScale = Vector3.one;
    }

    private void Update()
    {
        if (grows == null) return;
        float want = over ? 1.1f : 1f;
        grows.localScale = Vector3.one * Mathf.MoveTowards(grows.localScale.x, want, Time.unscaledDeltaTime * 1.2f);
    }
}
