using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The character page of the main menu. The characters are real models
/// standing on a little stage far below the menu (the CharacterStage
/// object); a camera of their own films them into the page's Display
/// rectangle. Each time a character is shown it makes an entrance:
///
///  - Drop Bounce (JIJI): falls out of the sky, lands flat and bounces a
///    few times; its weapon drops in after it.
///  - Weapon First (GAGA): the weapon flies in on its own, then the
///    character hops in after it.
///
/// Everything is moved by this script (no animation clips), so the poses
/// set in the scene are simply where each part comes to rest - move the
/// Body and Weapon objects to restage a character, and Camera Point to
/// reframe the shot.
public class CharacterSelect : MonoBehaviour
{
    public enum Intro { DropBounce, WeaponFirst }

    [System.Serializable]
    public class Entry
    {
        public string name;
        [TextArea] public string description;
        [Tooltip("Shown only while this character is the one picked.")]
        public GameObject root;
        [Tooltip("Moved and squashed for the entrance. Its origin should be at the feet.")]
        public Transform body;
        [Tooltip("The weapon, moved on its own.")]
        public Transform weapon;
        public Intro intro;
    }

    [Tooltip("In the order of the Player's PlayerCharacter list.")]
    public Entry[] characters;
    public int index;

    [Header("Page")]
    [Tooltip("The rectangle the characters are drawn in.")]
    public RectTransform display;
    public TMP_Text nameLabel;
    public TMP_Text infoLabel;
    public Button nextButton;
    public Button previousButton;

    [Header("Stage")]
    [Tooltip("Holds the characters; switched off while the page is closed.")]
    public GameObject stage;
    [Tooltip("Where the stage camera stands and looks from.")]
    public Transform cameraPoint;
    public float fieldOfView = 30f;
    [Tooltip("Behind the characters. Leave the alpha at 0 to see the menu's own background.")]
    public Color backdrop = new Color(0f, 0f, 0f, 0f);
    [Tooltip("A light from the camera's side, so faces aren't in shadow (0 = none).")]
    public float frontLight = 0.9f;

    [Header("Entrance: Drop Bounce")]
    public float dropHeight = 9f;
    [Tooltip("How high each bounce goes after the landing.")]
    public float[] bounces = { 1.5f, 0.6f, 0.2f };
    public float gravity = 45f;
    [Tooltip("How flat a landing squashes the body (0 = not at all).")]
    public float squash = 0.4f;

    [Header("Entrance: Weapon First")]
    [Tooltip("How far to the side the weapon and the character come in from.")]
    public float sideDistance = 9f;
    public float weaponFlyTime = 0.7f;
    [Tooltip("The wait between the weapon arriving and the character following.")]
    public float followDelay = 0.35f;
    public int hops = 3;
    public float hopHeight = 1.1f;
    public float hopTime = 0.9f;

    [Header("Standing")]
    public float weaponBob = 0.06f;
    public float breathe = 0.02f;

    private struct Pose { public Vector3 position; public Quaternion rotation; public Vector3 scale; }

    private Pose[] bodyRest, weaponRest;
    private Camera cam;
    private Light fill;
    private RenderTexture texture;
    private RawImage image;
    private float clock;
    private bool wired;

    private void OnEnable()
    {
        Remember();
        if (!wired)
        {
            wired = true;
            if (nextButton != null) nextButton.onClick.AddListener(Next);
            if (previousButton != null) previousButton.onClick.AddListener(Previous);
        }
        if (stage != null) stage.SetActive(true);
        Film();
        Play(index);
    }

    private void OnDisable()
    {
        if (cam != null) cam.enabled = false;
        if (fill != null) fill.enabled = false;
        if (stage != null) stage.SetActive(false);
    }

    private void OnDestroy()
    {
        if (texture != null) { texture.Release(); Destroy(texture); }
    }

    public void Next() { Play(index + 1); }
    public void Previous() { Play(index - 1); }

    /// Shows character i (wrapping round) and starts its entrance.
    public void Play(int i)
    {
        if (characters == null || characters.Length == 0) return;
        index = ((i % characters.Length) + characters.Length) % characters.Length;
        for (int c = 0; c < characters.Length; c++)
            if (characters[c].root != null) characters[c].root.SetActive(c == index);

        Entry e = characters[index];
        if (nameLabel != null) nameLabel.text = e.name;
        if (infoLabel != null) infoLabel.text = e.description;
        clock = 0f;
        Animate();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Next();
        else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Previous();

        clock += Time.unscaledDeltaTime;
        Animate();
    }

    // ---- the entrances -------------------------------------------------

    private void Animate()
    {
        if (characters == null || index < 0 || index >= characters.Length || bodyRest == null) return;
        Entry e = characters[index];
        if (e.intro == Intro.DropBounce) DropBounce(e, clock);
        else WeaponFirst(e, clock);
    }

    private void DropBounce(Entry e, float t)
    {
        // The body: one fall, then the bounces, each a little arc.
        float fall = Mathf.Sqrt(2f * dropHeight / gravity);
        float height, sinceHit = -1f, hit = 1f, spin = 0f;
        if (t < fall)
        {
            height = dropHeight - 0.5f * gravity * t * t;
            spin = 360f * (1f - t / fall);          // tumbling on the way down
        }
        else
        {
            float left = t - fall;
            height = 0f; sinceHit = left;
            for (int i = 0; bounces != null && i < bounces.Length; i++)
            {
                float air = 2f * Mathf.Sqrt(2f * bounces[i] / gravity);
                if (left < air)
                {
                    height = Mathf.Sqrt(2f * gravity * bounces[i]) * left - 0.5f * gravity * left * left;
                    break;
                }
                left -= air; sinceHit = left; hit *= 0.6f;
            }
        }
        Place(e.body, bodyRest[index], Vector3.up * height, Quaternion.Euler(0f, 0f, spin), Squash(sinceHit, hit), t);

        // The weapon: drops in once the body has landed, one small bounce.
        float w = t - fall - 0.2f;
        if (w < 0f) { Hide(e.weapon); return; }
        float wFall = Mathf.Sqrt(2f * dropHeight * 0.7f / gravity), wHeight = 0f, wSpin = 0f;
        if (w < wFall)
        {
            wHeight = dropHeight * 0.7f - 0.5f * gravity * w * w;
            wSpin = -540f * (1f - w / wFall);
        }
        else
        {
            float left = w - wFall, air = 2f * Mathf.Sqrt(2f * 0.5f / gravity);
            if (left < air) wHeight = Mathf.Sqrt(2f * gravity * 0.5f) * left - 0.5f * gravity * left * left;
        }
        Place(e.weapon, weaponRest[index], Vector3.up * (wHeight + Bob(w - wFall)), Quaternion.Euler(wSpin, 0f, 0f), Vector3.one, -1f);
    }

    private void WeaponFirst(Entry e, float t)
    {
        Vector3 side = cameraPoint != null ? cameraPoint.right : Vector3.right;

        // The weapon: flies in spinning, overshoots a little, settles.
        float u = Mathf.Clamp01(t / Mathf.Max(0.01f, weaponFlyTime));
        float eased = EaseOutBack(u);
        Vector3 wOffset = side * sideDistance * (1f - eased) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.8f + Bob(t - weaponFlyTime));
        Place(e.weapon, weaponRest[index], wOffset, Quaternion.Euler(0f, 720f * (1f - u) * (1f - u), 0f), Vector3.one, -1f);

        // The character: hops in after it.
        float b = t - weaponFlyTime - followDelay;
        if (b < 0f) { Hide(e.body); return; }
        float v = Mathf.Clamp01(b / Mathf.Max(0.01f, hopTime));
        float hop = Mathf.Abs(Mathf.Sin(v * Mathf.PI * Mathf.Max(1, hops))) * hopHeight * (1f - 0.5f * v);
        Vector3 offset = side * sideDistance * (1f - v) + Vector3.up * hop;
        // A squash at each landing; the last one is the biggest.
        float perHop = hopTime / Mathf.Max(1, hops);
        float sinceHit = b < perHop ? -1f : (b >= hopTime ? b - hopTime : b % perHop);
        Place(e.body, bodyRest[index], offset, Quaternion.identity, Squash(sinceHit, b >= hopTime ? 0.8f : 0.4f), b - hopTime);
    }

    /// Wide and flat just after a landing, back to normal a moment later.
    private Vector3 Squash(float sinceHit, float strength)
    {
        if (sinceHit < 0f) return Vector3.one;
        float s = squash * strength * Mathf.Clamp01(1f - sinceHit / 0.16f);
        return new Vector3(1f + s * 0.7f, 1f - s, 1f + s * 0.7f);
    }

    private float Bob(float standing)
    {
        return standing > 0f ? Mathf.Sin(standing * 2.2f) * weaponBob * Mathf.Clamp01(standing) : 0f;
    }

    private static float EaseOutBack(float u)
    {
        const float c = 1.70158f;
        float k = u - 1f;
        return 1f + (c + 1f) * k * k * k + c * k * k;
    }

    private void Place(Transform part, Pose rest, Vector3 offset, Quaternion turn, Vector3 stretch, float standing)
    {
        if (part == null) return;
        if (standing > 0f) stretch.y *= 1f + Mathf.Sin(standing * 2.6f) * breathe * Mathf.Clamp01(standing);
        part.position = rest.position + offset;
        part.rotation = turn * rest.rotation;
        part.localScale = Vector3.Scale(rest.scale, stretch);
    }

    private static void Hide(Transform part)
    {
        if (part != null) part.localScale = Vector3.zero;
    }

    // ---- setting up ----------------------------------------------------

    /// Where every part stands in the scene is where it comes to rest.
    private void Remember()
    {
        if (bodyRest != null || characters == null) return;
        bodyRest = new Pose[characters.Length];
        weaponRest = new Pose[characters.Length];
        for (int i = 0; i < characters.Length; i++)
        {
            bodyRest[i] = PoseOf(characters[i].body);
            weaponRest[i] = PoseOf(characters[i].weapon);
        }
    }

    private static Pose PoseOf(Transform t)
    {
        var p = new Pose { rotation = Quaternion.identity, scale = Vector3.one };
        if (t != null) { p.position = t.position; p.rotation = t.rotation; p.scale = t.localScale; }
        return p;
    }

    /// The stage camera, the picture it films into and the image showing it.
    private void Film()
    {
        if (display == null || cameraPoint == null) return;

        if (image == null)
        {
            var go = new GameObject("StageImage", typeof(RectTransform));
            go.transform.SetParent(display, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            image = go.AddComponent<RawImage>();
            image.raycastTarget = false;
        }

        // As many pixels as the rectangle covers on this screen.
        Canvas.ForceUpdateCanvases();
        var corners = new Vector3[4];
        display.GetWorldCorners(corners);
        int width = Mathf.Clamp(Mathf.RoundToInt(corners[2].x - corners[0].x), 0, 4096);
        int height = Mathf.Clamp(Mathf.RoundToInt(corners[2].y - corners[0].y), 0, 4096);
        if (width < 16 || height < 16) { width = 1024; height = 768; }

        if (texture == null || texture.width != width || texture.height != height)
        {
            if (texture != null) { if (cam != null) cam.targetTexture = null; texture.Release(); Destroy(texture); }
            texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            texture.antiAliasing = 4;
            texture.name = "CharacterStage";
        }

        if (cam == null)
        {
            var go = new GameObject("StageCamera");
            go.transform.SetParent(cameraPoint, false);
            cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.allowHDR = false;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            cam.depth = -10f;

            if (frontLight > 0f)
            {
                var lightObject = new GameObject("StageLight");
                lightObject.transform.SetParent(cameraPoint, false);
                lightObject.transform.localRotation = Quaternion.Euler(20f, -25f, 0f);
                fill = lightObject.AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.shadows = LightShadows.None;
            }
        }
        cam.backgroundColor = backdrop;
        cam.fieldOfView = fieldOfView;
        cam.targetTexture = texture;
        cam.enabled = true;
        if (fill != null) { fill.intensity = frontLight; fill.enabled = true; }
        image.texture = texture;
    }
}
