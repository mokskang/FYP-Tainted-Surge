using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

/// The game's own lettering: every text that would be in TextMesh Pro's
/// default font (Liberation Sans) is put in Fredoka instead - the texts
/// placed in the scenes, each time a scene loads, and the ones made by
/// code, as they are made (HudBuilder.CreateText). A text that was given
/// some other font on purpose is left alone.
///
/// The font is made from the .ttf files in Resources/Fonts when the game
/// starts and draws its letters as they are first needed, so there is no
/// font asset to bake in the Editor. Bold text uses the real bold cut.
/// Letters Fredoka lacks fall back to the old font. (This only happens
/// while playing: in the Editor's scene view the texts still show the old
/// font.) To go back: delete this file, or set On to false.
public static class GameFont
{
    public static bool On = true;
    private const string Regular = "Fonts/Fredoka-Medium", Bold = "Fonts/Fredoka-Bold";

    private static TMP_FontAsset asset;
    private static bool tried;

    /// The font, or null when it could not be made (the old font stays).
    public static TMP_FontAsset Asset
    {
        get
        {
            if (!tried) Make();
            return asset;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        asset = null;
        tried = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Sweep();
    }

    private static void Make()
    {
        tried = true;
        if (!On) return;
        asset = Build(Regular);
        if (asset == null)
        {
            Debug.LogWarning("GameFont: no font at Resources/" + Regular + " - the texts keep the default font.");
            return;
        }

        // Bold text is drawn with the real bold cut, not a thickened regular.
        TMP_FontAsset bold = Build(Bold);
        if (bold != null)
        {
            var weights = asset.fontWeightTable;   // (the table itself: its entry for weight 700 is set in place)
            if (weights != null && weights.Length > 7) weights[7].regularTypeface = bold;
            Fallback(bold);
        }
        Fallback(asset);
    }

    private static TMP_FontAsset Build(string path)
    {
        Font font = Resources.Load<Font>(path);
        if (font == null) return null;
        TMP_FontAsset made = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (made != null) made.name = font.name + " (game font)";
        return made;
    }

    /// Anything the font has no letter for comes from the old default font.
    private static void Fallback(TMP_FontAsset font)
    {
        TMP_FontAsset old = TMP_Settings.defaultFontAsset;
        if (old == null || old == font) return;
        if (font.fallbackFontAssetTable == null) font.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
        if (!font.fallbackFontAssetTable.Contains(old)) font.fallbackFontAssetTable.Add(old);
    }

    /// Puts 'text' in the game's font if it is in the default one.
    public static void Apply(TMP_Text text)
    {
        if (text == null) return;
        TMP_FontAsset mine = Asset;
        if (mine == null || text.font == mine) return;
        if (text.font != null && text.font != TMP_Settings.defaultFontAsset) return;   // given another font on purpose
        text.font = mine;
    }

    /// Every text of the loaded scenes, shown or hidden.
    public static void Sweep()
    {
        if (Asset == null) return;
        foreach (TMP_Text text in Resources.FindObjectsOfTypeAll<TMP_Text>())
        {
            if (text == null || !text.gameObject.scene.IsValid()) continue;   // not prefabs and other assets
            Apply(text);
        }
    }
}
