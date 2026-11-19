using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// The character page of the main menu. The characters are real models
/// standing on a little stage far below the menu (the CharacterStage
/// object); a camera of their own films them into the page's Display
/// rectangle. Each time a character is shown it makes an entrance:
///
///  - Drop Bounce (JIJI): falls out of the sky face down, bounces, lies
///    there a moment, gets up - and its weapon lands on its head.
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
    public float[] bounces = { 0.7f, 0.25f };
    public float gravity = 45f;
    [Tooltip("How flat a landing squashes the body (0 = not at all).")]
    public float squash = 0.4f;

    [Tooltip("How long it lies face down before getting up.")]
    public float lieTime = 0.9f;
    public float riseTime = 0.45f;
    [Tooltip("The wait between standing up and the weapon landing on its head.")]
    public float weaponDelay = 0.3f;
    [Tooltip("The weapon's hop from the head to where it belongs.")]
    public float weaponBounceTime = 0.55f;
    public float weaponBounceHeight = 1.3f;
    [Tooltip("The body's size, for lying flat and for finding the top of the head.")]
    public float bodyHeight = 1.9f;
    public float bodyDepth = 1.45f;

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
    [Tooltip("Off: the models stand still once they have arrived (their own idle animation is not played).")]
    public bool playIdleAnimation = false;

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
        if (stage != null)
        {
            stage.SetActive(true);
            foreach (Animator a in stage.GetComponentsInChildren<Animator>(true)) a.enabled = playIdleAnimation;
        }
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

    /// Falls face down, bounces where it lies, stays down a moment, gets
    /// up - and then the weapon lands on its head.
    private void DropBounce(Entry e, float t)
    {
        Pose rest = bodyRest[index];
        float fall = Mathf.Sqrt(2f * dropHeight / gravity);

        // Height above the ground, and how long since the last landing.
        float height = 0f, sinceHit = -1f, hit = 1f, landed = fall;
        if (t < fall) height = dropHeight - 0.5f * gravity * t * t;
        else
        {
            float left = t - fall;
            sinceHit = left;
            for (int i = 0; bounces != null && i < bounces.Length; i++)
            {
                float air = 2f * Mathf.Sqrt(2f * bounces[i] / gravity);
                landed += air;
                if (left < air)
                {
                    height = Mathf.Sqrt(2f * gravity * bounces[i]) * left - 0.5f * gravity * left * left;
                    break;
                }
                left -= air; sinceHit = left; hit *= 0.6f;
            }
        }

        // Face down until it has lain there long enough, then up it gets
        // (leaning back a little too far, with a small hop).
        float up = Mathf.Clamp01((t - landed - lieTime) / Mathf.Max(0.01f, riseTime));
        float tilt = 90f * (1f - EaseOutBack(up));
        if (up > 0f && up < 1f) height += Mathf.Sin(up * Mathf.PI) * 0.35f;
        if (t < fall) tilt += Mathf.Sin(t * 30f) * 6f;                 // flailing on the way down

        // The weapon: once the body is up, it drops onto the head, then
        // bounces off to where it belongs.
        float standing = landed + lieTime + riseTime;
        float w = t - standing - weaponDelay;
        float wFall = Mathf.Sqrt(2f * dropHeight / gravity);
        float bonk = w - wFall;                                         // time since it hit the head
        Vector3 head = rest.position + Vector3.up * (bodyHeight + 0.15f);
        if (bonk >= 0f) { sinceHit = bonk; hit = 1.2f; }

        // Lying: turned about the middle of the body, which rests half
        // its depth above the ground instead of half its height.
        float lying = Mathf.Clamp01(Mathf.Sin(tilt * Mathf.Deg2Rad));
        Vector3 squashed = Squash(tilt > 45f ? sinceHit : -1f, hit);    // flat against the ground
        Vector3 pressed = Squash(tilt > 45f ? -1f : sinceHit, hit);     // pushed down from above
        Quaternion turn = rest.rotation * Quaternion.Euler(tilt, 0f, 0f);
        Vector3 scale = new Vector3(squashed.x * pressed.x, squashed.x * pressed.y, squashed.y * pressed.z);
        float middle = Mathf.Lerp(bodyHeight * 0.5f * pressed.y, bodyDepth * 0.5f * squashed.y, lying);
        if (e.body != null)
        {
            e.body.rotation = turn;
            e.body.localScale = Vector3.Scale(rest.scale, scale);
            // The Body's origin is at the feet; put the middle where it should be.
            e.body.position = rest.position + Vector3.up * (height + middle) - turn * Vector3.up * (bodyHeight * 0.5f * scale.y);
        }

        if (e.weapon == null) return;
        Pose gun = weaponRest[index];
        if (w < 0f) { Hide(e.weapon); return; }
        e.weapon.localScale = gun.scale;
        if (bonk < 0f)
        {
            e.weapon.position = head + Vector3.up * (dropHeight - 0.5f * gravity * w * w);
            e.weapon.rotation = Quaternion.Euler(-400f * (wFall - w), 0f, 0f) * gun.rotation;
        }
        else
        {
            // One arc from the head to its place, spinning as it goes.
            float u = Mathf.Clamp01(bonk / Mathf.Max(0.01f, weaponBounceTime));
            e.weapon.position = Vector3.Lerp(head, gun.position, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * weaponBounceHeight;
            e.weapon.rotation = Quaternion.Euler(360f * (1f - u) * (1f - u), 0f, 0f) * gun.rotation;
        }
    }

    private void WeaponFirst(Entry e, float t)
    {
        Vector3 side = cameraPoint != null ? cameraPoint.right : Vector3.right;

        // The weapon: flies in spinning, overshoots a little, settles.
        float u = Mathf.Clamp01(t / Mathf.Max(0.01f, weaponFlyTime));
        float eased = EaseOutBack(u);
        Vector3 wOffset = side * sideDistance * (1f - eased) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.8f);
        Place(e.weapon, weaponRest[index], wOffset, Quaternion.Euler(0f, 720f * (1f - u) * (1f - u), 0f), Vector3.one);

        // The character: hops in after it.
        float b = t - weaponFlyTime - followDelay;
        if (b < 0f) { Hide(e.body); return; }
        float v = Mathf.Clamp01(b / Mathf.Max(0.01f, hopTime));
        float hop = Mathf.Abs(Mathf.Sin(v * Mathf.PI * Mathf.Max(1, hops))) * hopHeight * (1f - 0.5f * v);
        Vector3 offset = side * sideDistance * (1f - v) + Vector3.up * hop;
        // A squash at each landing; the last one is the biggest.
        float perHop = hopTime / Mathf.Max(1, hops);
        float sinceHit = b < perHop ? -1f : (b >= hopTime ? b - hopTime : b % perHop);
        Place(e.body, bodyRest[index], offset, Quaternion.identity, Squash(sinceHit, b >= hopTime ? 0.8f : 0.4f));
    }

    /// Wide and flat just after a landing, back to normal a moment later.
    private Vector3 Squash(float sinceHit, float strength)
    {
        if (sinceHit < 0f) return Vector3.one;
        float s = squash * strength * Mathf.Clamp01(1f - sinceHit / 0.16f);
        return new Vector3(1f + s * 0.7f, 1f - s, 1f + s * 0.7f);
    }

    private static float EaseOutBack(float u)
    {
        const float c = 1.70158f;
        float k = u - 1f;
        return 1f + (c + 1f) * k * k * k + c * k * k;
    }

    private void Place(Transform part, Pose rest, Vector3 offset, Quaternion turn, Vector3 stretch)
    {
        if (part == null) return;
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
