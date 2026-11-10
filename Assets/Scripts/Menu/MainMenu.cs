using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// The main menu (its own scene, first in Build Settings). It builds its
/// screen when the scene starts: the title on the left, and on the right a
/// column of buttons - Start Game, Settings, Exit. Start Game opens the
/// stage list (with the character to play); a stage loads its scene. Exit
/// asks first.
///
/// Everything about its look is in the Inspector: the background picture,
/// a logo instead of the title text, the buttons' sprite and colours, the
/// font, and how far right the buttons sit.
public class MainMenu : MonoBehaviour
{
    public const string SceneName = "MainMenu";

    [System.Serializable]
    public class Stage
    {
        public string displayName;
        [Tooltip("The scene's name (it must be in Build Settings).")]
        public string sceneName;
    }

    [Header("Content")]
    public string title = "TAINTED SURGE";
    public string subtitle = "Survive the surge. Control the pollution.";
    public Stage[] stages =
    {
        new Stage { displayName = "Stage 1 - City", sceneName = "Stage1-City" },
        new Stage { displayName = "Stage 2 - Sewer", sceneName = "Stage2-Sewer" },
    };
    [Tooltip("Playable characters, in the order of the Player's PlayerCharacter list.")]
    public string[] characters = { "Jiji", "MOMO" };

    [Header("Look")]
    [Tooltip("Fills the screen behind everything (empty: the plain colour below).")]
    public Sprite background;
    public Color backgroundColor = new Color(0.03f, 0.05f, 0.04f, 1f);
    [Tooltip("Shown instead of the title text.")]
    public Sprite logo;
    [Tooltip("Where the column of buttons sits across the screen: 0 = left edge, 0.5 = middle, 1 = right edge.")]
    [Range(0f, 1f)] public float buttonsX = 0.76f;
    [Tooltip("Height of the middle of the column: 0 = bottom, 1 = top.")]
    [Range(0f, 1f)] public float buttonsY = 0.42f;
    public Vector2 buttonSize = new Vector2(220f, 46f);
    public float buttonSpacing = 14f;
    public Sprite buttonSprite;
    public TMP_FontAsset font;
    public Color buttonColor = new Color(0.10f, 0.14f, 0.12f, 0.88f);
    public Color buttonHoverColor = new Color(0.22f, 0.42f, 0.30f, 0.95f);
    public Color textColor = Color.white;
    public Color accentColor = new Color(0.55f, 1f, 0.75f);

    public int Character { get; private set; }

    private Canvas canvas;
    private MenuBuilder.Style style;
    private GameObject mainPage, stagePage;
    private Button characterButton;

    /// True when the game has a menu scene to go back to.
    public static bool Available { get { return Application.CanStreamedLevelBeLoaded(SceneName); } }

    /// Leaves the current run for the menu.
    public static void Load()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneName);
    }

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        Character = Mathf.Clamp(PlayerCharacter.chosen, 0, Mathf.Max(0, characters.Length - 1));

        style = new MenuBuilder.Style
        {
            buttonSprite = buttonSprite, font = font, buttonColor = buttonColor, buttonHover = buttonHoverColor,
            textColor = textColor, accent = accentColor,
        };
        canvas = MenuBuilder.Canvas("MainMenuCanvas", 0);

        Image back = HudBuilder.CreateFullscreenImage("Background", canvas.transform, background != null ? Color.white : backgroundColor, background);
        back.preserveAspect = false;

        BuildTitle();
        mainPage = BuildMainPage();
        stagePage = BuildStagePage();
        ShowMain();
    }

    private void BuildTitle()
    {
        if (logo != null)
        {
            Image img = HudBuilder.CreateImage("Logo", canvas.transform, Color.white);
            img.sprite = logo;
            img.preserveAspect = true;
            HudBuilder.StretchFraction(img.rectTransform, 0.05f, 0.55f, 0.6f, 0.92f);
            return;
        }
        TMP_Text t = MenuBuilder.Label(canvas.transform, title, 54f, TextAlignmentOptions.BottomLeft, style);
        t.gameObject.name = "Title";
        t.fontStyle = FontStyles.Bold;
        HudBuilder.StretchFraction(t.rectTransform, 0.06f, 0.6f, 0.62f, 0.9f);
        TMP_Text s = MenuBuilder.Label(canvas.transform, subtitle, 16f, TextAlignmentOptions.TopLeft, style);
        s.gameObject.name = "Subtitle";
        s.color = accentColor;
        HudBuilder.StretchFraction(s.rectTransform, 0.065f, 0.5f, 0.62f, 0.59f);
    }

    /// Lays 'items' out as a column centred on (buttonsX, buttonsY).
    private void Column(RectTransform page, params RectTransform[] items)
    {
        float total = 0f;
        foreach (var i in items) total += i.sizeDelta.y;
        total += buttonSpacing * (items.Length - 1);
        float y = total * 0.5f;
        var anchor = new Vector2(buttonsX, buttonsY);
        foreach (var i in items)
        {
            Vector2 size = i.sizeDelta;
            HudBuilder.Pin(i, anchor, new Vector2(0.5f, 1f), new Vector2(0f, y), size);
            y -= size.y + buttonSpacing;
        }
    }

    private RectTransform MakeButton(RectTransform page, string label, System.Action onClick)
    {
        Button b = MenuBuilder.Button(page, label, onClick, buttonSize, style);
        return (RectTransform)b.transform;
    }

    private GameObject BuildMainPage()
    {
        RectTransform page = MenuBuilder.Group("MainPage", canvas.transform);
        Column(page,
            MakeButton(page, "Start Game", ShowStages),
            MakeButton(page, "Settings", OpenSettings),
            MakeButton(page, "Exit", AskExit));
        return page.gameObject;
    }

    private GameObject BuildStagePage()
    {
        RectTransform page = MenuBuilder.Group("StagePage", canvas.transform);
        var items = new System.Collections.Generic.List<RectTransform>();

        TMP_Text head = MenuBuilder.Label(page, "SELECT STAGE", 20f, TextAlignmentOptions.Center, style);
        head.color = accentColor;
        head.rectTransform.sizeDelta = new Vector2(buttonSize.x, 30f);
        items.Add(head.rectTransform);

        foreach (Stage s in stages)
        {
            Stage stage = s;
            bool ready = Application.CanStreamedLevelBeLoaded(stage.sceneName);
            RectTransform b = MakeButton(page, ready ? stage.displayName : stage.displayName + "  (locked)", () => StartStage(stage));
            b.GetComponent<Button>().interactable = ready;
            items.Add(b);
        }

        if (characters.Length > 1)
        {
            RectTransform c = MakeButton(page, "", NextCharacter);
            characterButton = c.GetComponent<Button>();
            items.Add(c);
            RefreshCharacter();
        }

        items.Add(MakeButton(page, "Back", ShowMain));
        Column(page, items.ToArray());
        return page.gameObject;
    }

    public void ShowMain() { mainPage.SetActive(true); stagePage.SetActive(false); }
    public void ShowStages() { mainPage.SetActive(false); stagePage.SetActive(true); }

    public void OpenSettings()
    {
        SettingsPanel.Open(canvas.transform, null, style);
    }

    public void NextCharacter()
    {
        Character = (Character + 1) % Mathf.Max(1, characters.Length);
        RefreshCharacter();
    }

    private void RefreshCharacter()
    {
        MenuBuilder.SetLabel(characterButton, "Character:  " + characters[Character]);
    }

    public void StartStage(Stage stage)
    {
        PlayerCharacter.chosen = Character;
        Time.timeScale = 1f;
        SceneManager.LoadScene(stage.sceneName);
    }

    public void AskExit()
    {
        MenuBuilder.Confirm(canvas.transform, "Quit the game?", "Quit", "Cancel", QuitGame, style);
    }

    public static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
