using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Going from one scene to another without the picture freezing on the old one: the screen fades to black, a
/// small "loading" mark turns while the next scene is read in, and the black lifts off the new scene.
/// Use LoadingScreen.Load in place of SceneManager.LoadScene.
public class LoadingScreen : MonoBehaviour
{
    private const float FadeIn = 0.25f, FadeOut = 0.35f, Least = 0.45f;

    private static readonly string[] Tips =
    {
        "Fast upgrades are strong - and they feed the meters.",
        "Sustainable upgrades are gentler, and they bring the meters down.",
        "A full meter gives the pollution a body. Keep an eye on them.",
        "Q and E turn the view.",
        "Altars and sources are marked by the arrow at the edge of the screen.",
    };

    private static bool busy;

    public static bool Busy { get { return busy; } }

    public static void Load(string scene)
    {
        if (busy) return;
        if (!Application.CanStreamedLevelBeLoaded(scene)) { SceneManager.LoadScene(scene); return; }
        Begin().StartCoroutine(Begin_(scene, -1));
    }

    public static void Load(int buildIndex)
    {
        if (busy) return;
        Begin().StartCoroutine(Begin_(null, buildIndex));
    }

    private static LoadingScreen made;
    private CanvasGroup group;
    private RectTransform[] dots;
    private TMP_Text words;

    private static LoadingScreen Begin()
    {
        busy = true;
        var go = new GameObject("LoadingScreen");
        DontDestroyOnLoad(go);
        made = go.AddComponent<LoadingScreen>();
        made.Build();
        return made;
    }

    private static IEnumerator Begin_(string scene, int buildIndex)
    {
        LoadingScreen self = made;
        // Everything stands still behind the black while it comes down and the next scene is read.
        Time.timeScale = 0f;
        for (float t = 0f; t < FadeIn; t += Time.unscaledDeltaTime)
        {
            self.group.alpha = t / FadeIn;
            self.Turn();
            yield return null;
        }
        self.group.alpha = 1f;

        AsyncOperation load = scene != null ? SceneManager.LoadSceneAsync(scene) : SceneManager.LoadSceneAsync(buildIndex);
        if (load != null) load.completed += done => { Time.timeScale = 1f; };
        float shown = 0f;
        while ((load != null && !load.isDone) || shown < Least)
        {
            shown += Time.unscaledDeltaTime;
            self.Turn();
            yield return null;
        }
        if (load == null) Time.timeScale = 1f;

        for (float t = 0f; t < FadeOut; t += Time.unscaledDeltaTime)
        {
            self.group.alpha = 1f - t / FadeOut;
            self.Turn();
            yield return null;
        }
        busy = false;
        Destroy(self.gameObject);
    }

    private void OnDestroy()
    {
        if (made == this) { made = null; busy = false; }
    }

    private void Build()
    {
        Canvas canvas = HudBuilder.CreateCanvas(transform, "LoadingCanvas", 31000);   // over everything but the pointer
        group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = true;   // nothing underneath can be clicked meanwhile
        canvas.gameObject.AddComponent<GraphicRaycaster>();

        Image black = HudBuilder.CreateImage("Black", canvas.transform, Color.black);
        HudBuilder.Stretch(black.rectTransform, 0f, 0f, 0f, 0f);

        // The mark: a ring of dots, each brightening in turn.
        var ring = new GameObject("Ring", typeof(RectTransform)).GetComponent<RectTransform>();
        ring.SetParent(canvas.transform, false);
        HudBuilder.Pin(ring, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(60f, 60f));
        dots = new RectTransform[8];
        for (int i = 0; i < dots.Length; i++)
        {
            Image dot = HudBuilder.CreateImage("Dot", ring, Color.white);
            dot.sprite = FlatCardArt.Disc;
            float a = i / (float)dots.Length * Mathf.PI * 2f;
            HudBuilder.Pin(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 22f, new Vector2(8f, 8f));
            dots[i] = dot.rectTransform;
        }

        words = HudBuilder.CreateText("Loading", canvas.transform, 13f, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.85f));
        words.characterSpacing = 12f;
        words.text = "LOADING";
        HudBuilder.Pin(words.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -36f), new Vector2(400f, 22f));

        TMP_Text tip = HudBuilder.CreateText("Tip", canvas.transform, 11f, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.5f));
        tip.fontStyle = FontStyles.Italic;
        tip.text = Tips[Random.Range(0, Tips.Length)];
        HudBuilder.Pin(tip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(640f, 22f));
    }

    /// The dots, one after another: the bright one goes round.
    private void Turn()
    {
        float at = Time.unscaledTime * 9f;
        for (int i = 0; i < dots.Length; i++)
        {
            float behind = Mathf.Repeat(at - i, dots.Length) / dots.Length;   // 0 = the bright one, growing to 1 just before it comes round again
            float k = 1f - behind;
            dots[i].localScale = Vector3.one * Mathf.Lerp(0.55f, 1.25f, k * k);
            dots[i].GetComponent<Image>().color = new Color(0.6f, 1f, 0.55f, Mathf.Lerp(0.2f, 1f, k * k));
        }
    }
}
