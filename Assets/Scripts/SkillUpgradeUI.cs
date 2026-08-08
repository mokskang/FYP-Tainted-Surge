using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SkillUpgradeUI : MonoBehaviour
{
    private class SkillOption
    {
        public string skillName;
        public string description;
        public System.Action apply;
    }

    public GameObject panel;
    public Button[] cardButtons = new Button[3];
    public TMP_Text[] nameTexts = new TMP_Text[3];
    public TMP_Text[] descTexts = new TMP_Text[3];

    public PlayerHealth playerHealth;
    public PlayerMove playerMove;
    public PlayerShoot playerShoot;

    private SkillOption[] allSkills;

    // Level-ups queue up (e.g. a big XP gain crossing two thresholds at
    // once) instead of being lost - the panel just reopens after each pick.
    private int pendingLevelUps;

    private void Awake()
    {
        allSkills = new SkillOption[]
        {
            new SkillOption {
                skillName = "Reinforced Frame",
                description = "Max HP +20, heal 20 now.",
                apply = () => { if (playerHealth != null) playerHealth.ApplyMaxHpBonus(20f); }
            },
            new SkillOption {
                skillName = "Lightweight Frame",
                description = "Move speed +15%.",
                apply = () => { if (playerMove != null) playerMove.moveSpeed *= 1.15f; }
            },
            new SkillOption {
                skillName = "Rapid Fire",
                description = "Fire rate +20%.",
                apply = () => { if (playerShoot != null) playerShoot.fireRate *= 1.2f; }
            },
            new SkillOption {
                skillName = "Heavy Rounds",
                description = "Bullet damage +25%.",
                apply = () => { if (playerShoot != null) playerShoot.bulletDamage *= 1.25f; }
            },
            new SkillOption {
                skillName = "Overcharged Barrel",
                description = "Bullet speed +20%.",
                apply = () => { if (playerShoot != null) playerShoot.bulletSpeed *= 1.2f; }
            },
        };

        if (panel != null) panel.SetActive(false);
    }

    public void OnPlayerLevelUp()
    {
        pendingLevelUps++;
        if (pendingLevelUps == 1) ShowPanel();
    }

    private void ShowPanel()
    {
        Time.timeScale = 0f;
        if (panel != null) panel.SetActive(true);

        var pool = new List<SkillOption>(allSkills);
        int count = Mathf.Min(cardButtons.Length, pool.Count);

        for (int i = 0; i < count; i++)
        {
            int idx = Random.Range(0, pool.Count);
            SkillOption pick = pool[idx];
            pool.RemoveAt(idx);

            if (nameTexts[i] != null) nameTexts[i].text = pick.skillName;
            if (descTexts[i] != null) descTexts[i].text = pick.description;

            cardButtons[i].onClick.RemoveAllListeners();
            cardButtons[i].onClick.AddListener(() => PickSkill(pick));
        }
    }

    private void PickSkill(SkillOption skill)
    {
        skill.apply?.Invoke();

        pendingLevelUps--;
        if (pendingLevelUps > 0)
        {
            ShowPanel();
        }
        else
        {
            if (panel != null) panel.SetActive(false);
            Time.timeScale = 1f;
        }
    }
}
