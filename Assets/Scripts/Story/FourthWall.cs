using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// JIM reaches past the game itself. While he is fought, the HUD stops
/// telling the truth: the four pollution meters lose their colour and jump
/// about at random, and so does the clock. If he kills the player there is
/// no "you lost" screen - the picture breaks up into television snow and
/// the game is thrown back to the main menu, which is now broken too: snow
/// flickers over it, and every stage's cover is nothing but snow. It stays
/// that way until JIM is beaten (or the game is restarted).
///
/// All of it is one setting (Settings > Fourth-wall effects); with it off
/// the fight, the meters, the clock, losing and the menu are as usual.
public static class FourthWall
{
    /// The setting is on.
    public static bool On { get { return GameSettings.FourthWall; } }

    /// JIM has killed the player and has not been beaten since: the menu is broken.
    public static bool MenuBroken { get { return On && menuBroken; } }
    private static bool menuBroken;

    /// JIM is being fought right now (the HUD lies).
    public static bool HandFight
    {
        get { return On && HandBoss.Instance != null && HandBoss.Instance.InFight && !HandBoss.Defeated; }
    }

    /// JIM has fallen: the menu is whole again.
    public static void Mend()
    {
        menuBroken = false;
    }

    /// A colour with its colour taken out.
    public static Color Grey(Color c)
    {
        float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
        return new Color(l, l, l, c.a);
    }

    /// The player has just died. During JIM's fight (and with the setting
    /// on) this takes over from the usual result screen: true = the game is
    /// on its way back to a broken menu, and nothing else should be shown.
    public static bool TakeOverDeath()
    {
        if (!HandFight || !MainMenu.Available) return false;
        menuBroken = true;
        new GameObject("FourthWallKick").AddComponent<Kick>();
        return true;
    }

    /// Snow closes over the picture, holds, and the menu is loaded behind it.
    private class Kick : MonoBehaviour
    {
        private IEnumerator Start()
        {
            Time.timeScale = 0f;
            AudioManager.StopMusic();
            AudioManager.Play("Glitch", 1f, 0f);

            Canvas canvas = HudBuilder.CreateCanvas(transform, "FourthWallCanvas", 200);
            StaticScreen snow = StaticScreen.Cover(canvas.transform, 150f, 26f);
            // In stutters, not smoothly: a few flashes of snow, then all of it.
            float[] flashes = { 0.5f, 0f, 0.8f, 0.15f, 1f, 0.4f, 1f };
            foreach (float strength in flashes)
            {
                snow.strength = strength;
                yield return new WaitForSecondsRealtime(Random.Range(0.05f, 0.14f));
            }
            snow.strength = 1f;
            yield return new WaitForSecondsRealtime(1.1f);
            MainMenu.Load();
        }
    }
}
