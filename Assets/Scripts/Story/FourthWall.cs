using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// JIM reaches past the game itself. While he is fought, the HUD stops
/// telling the truth: the four pollution meters lose their colour and jump
/// about at random, and so does the clock. And there is no way out of his
/// fight but through it: try to start over (R after dying, or Restart on the
/// pause screen) or to leave for the menu, and he answers - one line for each -
/// then the picture breaks up into television snow, the screen goes out like
/// a set that has had its plug pulled (white, drawn in to a line, to a point,
/// to black) and the game is thrown back to the main menu, which is now broken
/// too: no music, only the hiss of the snow that flickers over it, and every stage's cover is nothing but snow. It stays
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

    /// What JIM says when the player tries to start the fight over, and when they try to walk out of it.
    public const string RestartLine = "You think you can start over?";
    public const string LeaveLine = "Leaving? You don't get to leave.";

    private static bool kicking;

    /// The player asked to restart during JIM's fight (R after dying, or Restart on the pause screen).
    /// True = JIM has taken over: he says his line and throws the game back to a broken menu - the
    /// caller does nothing more. False (not his fight, or the setting is off): restart as usual.
    public static bool TakeOverRestart() { return TakeOver(RestartLine); }

    /// The same for leaving to the main menu (M after dying, or Main Menu on the pause screen).
    public static bool TakeOverLeave() { return TakeOver(LeaveLine); }

    private static bool TakeOver(string line)
    {
        if (kicking) return true;
        if (!HandFight || !MainMenu.Available) return false;
        kicking = true;
        menuBroken = true;
        new GameObject("FourthWallKick").AddComponent<Kick>().says = line;
        return true;
    }

    /// The picture stutters, JIM speaks over the frozen game, then snow closes over it all and the menu is loaded behind it.
    private class Kick : MonoBehaviour
    {
        public string says = RestartLine;

        private void OnDestroy()
        {
            kicking = false;
        }

        private IEnumerator Start()
        {
            Time.timeScale = 0f;
            AudioManager.StopMusic();
            AudioManager.Play("Glitch", 1f, 0f);

            Canvas canvas = HudBuilder.CreateCanvas(transform, "FourthWallCanvas", 200);
            StaticScreen snow = StaticScreen.Cover(canvas.transform, 150f, 26f);

            // A stutter of snow, then his words across the middle of the frozen picture - unsteady, like everything he touches.
            snow.strength = 0.6f;
            yield return new WaitForSecondsRealtime(0.08f);
            snow.strength = 0f;
            yield return new WaitForSecondsRealtime(0.5f);
            snow.strength = 0.22f;

            Image band = HudBuilder.CreateImage("Band", canvas.transform, new Color(0f, 0f, 0f, 0.75f));
            band.raycastTarget = false;
            HudBuilder.StretchFraction(band.rectTransform, 0f, 0.4f, 1f, 0.6f);
            TMPro.TMP_Text who = HudBuilder.CreateText("Who", band.transform, 13f, TMPro.TextAlignmentOptions.Center, new Color(1f, 0.45f, 0.6f));
            who.text = StoryScript.Hand;
            who.fontStyle = TMPro.FontStyles.Bold;
            who.characterSpacing = 10f;
            HudBuilder.StretchFraction(who.rectTransform, 0.1f, 0.68f, 0.9f, 0.92f);
            TMPro.TMP_Text line = HudBuilder.CreateText("Line", band.transform, 26f, TMPro.TextAlignmentOptions.Center, Color.white);
            line.fontStyle = TMPro.FontStyles.Bold;
            line.enableWordWrapping = false;
            HudBuilder.StretchFraction(line.rectTransform, 0.05f, 0.12f, 0.95f, 0.66f);

            // Letter by letter, then held; near the end it starts to break up.
            for (int i = 1; i <= says.Length; i++)
            {
                line.text = says.Substring(0, i);
                yield return new WaitForSecondsRealtime(0.045f);
            }
            yield return new WaitForSecondsRealtime(1.1f);
            var breaking = line.gameObject.AddComponent<GlitchText>();
            breaking.jump = 7f;
            breaking.settles = 0.15f;
            yield return new WaitForSecondsRealtime(0.9f);

            // In stutters, not smoothly: a few flashes of snow, then all of it (his words go under with the picture).
            AudioManager.PlayLoop("TvStatic", 0.8f);
            float[] flashes = { 0.5f, 0f, 0.8f, 0.15f, 1f, 0.4f, 1f };
            foreach (float strength in flashes)
            {
                band.gameObject.SetActive(strength < 0.5f);
                snow.strength = strength;
                yield return new WaitForSecondsRealtime(Random.Range(0.05f, 0.14f));
            }
            band.gameObject.SetActive(false);
            snow.strength = 1f;
            yield return new WaitForSecondsRealtime(1.1f);

            // The plug is pulled: the whole picture white, drawn in to a line, the line to a point, the point out.
            AudioManager.StopLoop("TvStatic");
            AudioManager.Play("PowerOff", 1f, 0f);
            Image dark = HudBuilder.CreateImage("Off", canvas.transform, Color.black);
            dark.raycastTarget = false;
            HudBuilder.Stretch(dark.rectTransform, 0f, 0f, 0f, 0f);
            Image glow = HudBuilder.CreateImage("Picture", canvas.transform, Color.white);
            glow.raycastTarget = false;
            const float white = 0.1f, toLine = 0.38f, toPoint = 0.3f, out_ = 0.22f;
            float thin = 0.006f, dot = 0.008f;
            for (float t = 0f; t < white + toLine + toPoint + out_; t += Time.unscaledDeltaTime)
            {
                float wide = 1f, tall = 1f, bright = 1f;
                if (t >= white)
                {
                    float k = Mathf.Clamp01((t - white) / toLine);
                    tall = Mathf.Lerp(1f, thin, 1f - (1f - k) * (1f - k) * (1f - k));     // fast at first, settling into the line
                    float m = Mathf.Clamp01((t - white - toLine) / toPoint);
                    wide = Mathf.Lerp(1f, dot, m * m);
                    bright = 1f - Mathf.Clamp01((t - white - toLine - toPoint) / out_);
                }
                HudBuilder.StretchFraction(glow.rectTransform, 0.5f - wide * 0.5f, 0.5f - tall * 0.5f, 0.5f + wide * 0.5f, 0.5f + tall * 0.5f);
                glow.color = new Color(1f, 1f, 1f, bright);
                yield return null;
            }
            glow.gameObject.SetActive(false);
            yield return new WaitForSecondsRealtime(0.4f);
            MainMenu.Load();
        }
    }
}
