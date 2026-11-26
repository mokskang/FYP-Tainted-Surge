using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The settings page, opened from the main menu and from the pause screen:
/// music and sound volume, graphics quality, fullscreen, and the controls.
/// Every change is applied and saved at once (GameSettings). Works while
/// the game is paused.
public static class SettingsPanel
{
    public const string ControlsText =
        "W A S D - move          Q / E - turn the view\n" +
        "Mouse - aim          SPACE - activate an altar\n" +
        "ESC - pause          TAB - Codex";

    /// Opens the page on 'canvas'; onClose runs when Back is pressed.
    public static GameObject Open(Transform canvas, System.Action onClose = null, MenuBuilder.Style style = null)
    {
        style = style ?? MenuBuilder.DefaultStyle;
        RectTransform box;
        GameObject root = MenuBuilder.Box(canvas, new Vector2(420f, 424f), out box, style);
        root.name = "SettingsPage";

        TMP_Text title = MenuBuilder.Label(box, "SETTINGS", 24f, TextAlignmentOptions.Center, style);
        HudBuilder.Pin(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(380f, 34f));

        float y = -66f;
        Row(box, "Music", ref y, style, r =>
        {
            Slider s = MenuBuilder.Slider(r, GameSettings.MusicVolume, GameSettings.SetMusicVolume, new Vector2(200f, 22f), style);
            s.gameObject.name = "MusicSlider";
            return (RectTransform)s.transform;
        });
        Row(box, "Sound effects", ref y, style, r =>
        {
            Slider s = MenuBuilder.Slider(r, GameSettings.SfxVolume, GameSettings.SetSfxVolume, new Vector2(200f, 22f), style);
            s.gameObject.name = "SfxSlider";
            return (RectTransform)s.transform;
        });
        Row(box, "Graphics", ref y, style, r =>
        {
            Button b = null;
            b = MenuBuilder.Button(r, GameSettings.QualityName, () =>
            {
                int count = Mathf.Max(1, QualitySettings.names.Length);
                GameSettings.SetQuality((GameSettings.Quality + 1) % count);
                MenuBuilder.SetLabel(b, GameSettings.QualityName);
            }, new Vector2(200f, 30f), style);
            b.gameObject.name = "QualityButton";
            return (RectTransform)b.transform;
        });
        Row(box, "Fullscreen", ref y, style, r =>
        {
            Button b = null;
            b = MenuBuilder.Button(r, GameSettings.Fullscreen ? "On" : "Off", () =>
            {
                GameSettings.SetFullscreen(!GameSettings.Fullscreen);
                MenuBuilder.SetLabel(b, GameSettings.Fullscreen ? "On" : "Off");
            }, new Vector2(200f, 30f), style);
            b.gameObject.name = "FullscreenButton";
            return (RectTransform)b.transform;
        });

        Row(box, "Fourth-wall effects", ref y, style, r =>
        {
            Button b = null;
            b = MenuBuilder.Button(r, GameSettings.FourthWall ? "On" : "Off", () =>
            {
                GameSettings.SetFourthWall(!GameSettings.FourthWall);
                MenuBuilder.SetLabel(b, GameSettings.FourthWall ? "On" : "Off");
            }, new Vector2(200f, 30f), style);
            b.gameObject.name = "FourthWallButton";
            return (RectTransform)b.transform;
        });

        TMP_Text head = MenuBuilder.Label(box, "Controls", 14f, TextAlignmentOptions.Left, style);
        head.color = style.accent;
        HudBuilder.Pin(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 4f), new Vector2(370f, 20f));
        TMP_Text controls = MenuBuilder.Label(box, ControlsText, 12f, TextAlignmentOptions.TopLeft, style);
        HudBuilder.Pin(controls.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 26f), new Vector2(370f, 60f));

        Button back = MenuBuilder.Button(box, "Back", () => { Object.Destroy(root); if (onClose != null) onClose(); }, new Vector2(140f, 36f), style);
        back.gameObject.name = "Back";
        HudBuilder.Pin((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(140f, 36f));
        return root;
    }

    /// One line: its name on the left, its control on the right.
    private static void Row(RectTransform box, string name, ref float y, MenuBuilder.Style style, System.Func<Transform, RectTransform> control)
    {
        TMP_Text label = MenuBuilder.Label(box, name, 15f, TextAlignmentOptions.Left, style);
        HudBuilder.Pin(label.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, y), new Vector2(150f, 30f));
        RectTransform c = control(box);
        Vector2 size = c.sizeDelta;
        HudBuilder.Pin(c, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, y), size);
        y -= 44f;
    }
}
