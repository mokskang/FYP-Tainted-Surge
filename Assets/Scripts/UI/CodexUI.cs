using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// A keyboard-only browser over the skill pool and enemy roster, built
/// entirely at runtime (same approach as the 2D project's UIManager) so it
/// scales with however many skills/enemy types exist without hand-built
/// Editor cards. Selecting an entry spawns a live preview object using
/// that skill's actual current material where one exists, so reskinning a
/// skill's shader later shows up here automatically.
public class CodexUI : MonoBehaviour
{
    public SkillUpgradeUI skillUpgradeUI;
    public EnemySpawner enemySpawner;
    public Transform player;
    public KeyCode toggleKey = KeyCode.Tab;

    private class Entry
    {
        public string title;
        public string subtitle;
        public string description;
        public Color color;
        public Material previewMaterial;
    }

    private readonly List<Entry> entries = new List<Entry>();
    private int index;
    private bool isOpen;

    private GameObject panel;
    private TMP_Text titleText;
    private TMP_Text subtitleText;
    private TMP_Text descText;
    private TMP_Text counterText;
    private Image colorSwatch;

    private GameObject previewObject;
    private Renderer previewRenderer;

    private void Start()
    {
        BuildUI();
        BuildPreviewObject();
        panel.SetActive(false);
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            if (isOpen) Close();
            else Open();
        }

        if (!isOpen) return;

        if (Input.GetKeyDown(KeyCode.DownArrow)) Move(1);
        if (Input.GetKeyDown(KeyCode.UpArrow)) Move(-1);
    }

    private void Open()
    {
        BuildEntries();
        if (entries.Count == 0) return;

        isOpen = true;
        panel.SetActive(true);
        Time.timeScale = 0f;
        index = 0;
        Show();
    }

    private void Close()
    {
        isOpen = false;
        panel.SetActive(false);
        Time.timeScale = 1f;
        if (previewObject != null) previewObject.SetActive(false);
    }

    private void Move(int dir)
    {
        index = (index + dir + entries.Count) % entries.Count;
        Show();
    }

    private void Show()
    {
        var e = entries[index];
        titleText.text = e.title;
        subtitleText.text = e.subtitle;
        descText.text = e.description;
        counterText.text = (index + 1) + " / " + entries.Count;
        colorSwatch.color = e.color;

        previewObject.SetActive(true);
        if (e.previewMaterial != null) previewRenderer.material = e.previewMaterial;
        else previewRenderer.material.color = e.color;

        if (player != null)
            previewObject.transform.position = player.position + new Vector3(0f, 1.5f, 3f);
    }

    private void BuildEntries()
    {
        entries.Clear();

        if (skillUpgradeUI != null && skillUpgradeUI.AllSkills != null)
        {
            foreach (var s in skillUpgradeUI.AllSkills)
            {
                entries.Add(new Entry
                {
                    title = s.skillName,
                    subtitle = "Skill · " + s.category,
                    description = s.description,
                    color = SkillUpgradeUI.GetCategoryColor(s.category),
                    previewMaterial = GetSkillPreviewMaterial(s.skillName)
                });
            }
        }

        if (enemySpawner != null && enemySpawner.enemyTypes != null)
        {
            foreach (var t in enemySpawner.enemyTypes)
            {
                entries.Add(new Entry
                {
                    title = t.name,
                    subtitle = "Enemy Type",
                    description = string.Format(
                        "HP x{0:0.0}   Speed x{1:0.0}   Damage x{2:0.0}   Scale x{3:0.0}",
                        t.hpMult, t.speedMult, t.damageMult, t.scale),
                    color = t.color,
                    previewMaterial = null
                });
            }
        }
    }

    /// Reads whatever material each skill's own component currently has
    /// assigned (may be a placeholder color or a real Shader Graph material
    /// once one's been dropped into the Inspector) rather than caching a
    /// value at startup, so this stays accurate as materials get swapped.
    private Material GetSkillPreviewMaterial(string skillName)
    {
        if (skillUpgradeUI == null) return null;

        switch (skillName)
        {
            case "Reclaimer Chainsaw":
                return skillUpgradeUI.playerMelee != null ? skillUpgradeUI.playerMelee.shockwaveMaterial : null;
            case "Greening Pulse":
                return skillUpgradeUI.playerPulse != null ? skillUpgradeUI.playerPulse.pulseMaterial : null;
            case "Reclaimed Shield":
                return skillUpgradeUI.playerOrbShield != null ? skillUpgradeUI.playerOrbShield.orbMaterial : null;
            case "Symbiotic Vines":
                return skillUpgradeUI.playerVines != null ? skillUpgradeUI.playerVines.podMaterial : null;
            case "Corrosive Cloud":
                return skillUpgradeUI.playerCloud != null ? skillUpgradeUI.playerCloud.zoneMaterial : null;
            case "Spore Cloud":
                return skillUpgradeUI.playerSporeCloud != null ? skillUpgradeUI.playerSporeCloud.zoneMaterial : null;
            case "Mycelium Network":
                return skillUpgradeUI.playerMycelium != null ? skillUpgradeUI.playerMycelium.zoneMaterial : null;
            case "Chain Lightning":
                return skillUpgradeUI.playerShoot != null ? skillUpgradeUI.playerShoot.zapMaterial : null;
            default:
                return null;
        }
    }

    // ---------- UI construction (built at runtime, no Editor setup needed) ----------

    private void BuildUI()
    {
        var canvasGO = new GameObject("CodexCanvas");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100; // draw above the rest of the HUD
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        canvasGO.AddComponent<GraphicRaycaster>();

        if (FindObjectOfType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        // Only covers the bottom of the screen so the paused game world
        // (and the preview object in it) stays visible above it.
        panel = new GameObject("CodexPanel", typeof(RectTransform));
        panel.transform.SetParent(canvasGO.transform, false);
        var panelRt = panel.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0f, 0f);
        panelRt.anchorMax = new Vector2(1f, 0.28f);
        panelRt.offsetMin = Vector2.zero;
        panelRt.offsetMax = Vector2.zero;
        var panelImg = panel.AddComponent<Image>();
        panelImg.color = new Color(0.05f, 0.05f, 0.06f, 0.85f);

        colorSwatch = CreateImage("ColorSwatch", panel.transform, new Vector2(0.01f, 0.15f), new Vector2(0.05f, 0.85f));

        titleText = CreateText("Title", panel.transform, 26, TextAlignmentOptions.Left, new Vector2(0.07f, 0.55f), new Vector2(0.7f, 0.9f));

        subtitleText = CreateText("Subtitle", panel.transform, 14, TextAlignmentOptions.Left, new Vector2(0.07f, 0.4f), new Vector2(0.7f, 0.55f));
        subtitleText.color = new Color(0.75f, 0.75f, 0.75f);

        descText = CreateText("Description", panel.transform, 15, TextAlignmentOptions.TopLeft, new Vector2(0.07f, 0.05f), new Vector2(0.85f, 0.38f));

        counterText = CreateText("Counter", panel.transform, 14, TextAlignmentOptions.TopRight, new Vector2(0.85f, 0.75f), new Vector2(0.99f, 0.95f));

        var hint = CreateText("Hint", panel.transform, 12, TextAlignmentOptions.BottomRight, new Vector2(0.7f, 0.02f), new Vector2(0.99f, 0.2f));
        hint.text = "↑/↓ Switch   ·   Tab Close";
        hint.color = new Color(0.6f, 0.6f, 0.6f);
    }

    private TMP_Text CreateText(string name, Transform parent, int size, TextAlignmentOptions align, Vector2 anchorMin, Vector2 anchorMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.alignment = align;
        text.color = Color.white;
        return text;
    }

    private Image CreateImage(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        return go.AddComponent<Image>();
    }

    private void BuildPreviewObject()
    {
        previewObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        previewObject.name = "CodexPreview";
        Destroy(previewObject.GetComponent<Collider>());
        previewRenderer = previewObject.GetComponent<Renderer>();
        previewObject.SetActive(false);
    }
}
