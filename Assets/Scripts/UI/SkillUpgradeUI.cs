using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SkillUpgradeUI : MonoBehaviour
{
    // Mirrors the 2D project's category system: Fast trades pollution for
    // immediate power, Sustainable reduces pollution (usually for a
    // smaller upside), Neutral has no pollution effect either way.
    public enum Category { Fast, Sustainable, Neutral }

    public class SkillOption
    {
        public string skillName;
        public string description;
        public Category category;
        // No real pollution system behind this yet - just the display
        // text for the report/UI, matching what the 2D project's chips
        // would show once pollution is wired up for real.
        public string pollutionText;
        public System.Action apply;
    }

    private static readonly Dictionary<Category, Color> CategoryColor = new Dictionary<Category, Color>
    {
        { Category.Fast, new Color(0.85f, 0.2f, 0.2f, 0.9f) },
        { Category.Sustainable, new Color(0.25f, 0.75f, 0.35f, 0.9f) },
        { Category.Neutral, new Color(0.55f, 0.55f, 0.55f, 0.9f) },
    };

    public GameObject panel;
    public Button[] cardButtons = new Button[3];
    public TMP_Text[] nameTexts = new TMP_Text[3];
    public TMP_Text[] descTexts = new TMP_Text[3];

    public PlayerHealth playerHealth;
    public PlayerMove playerMove;
    public PlayerShoot playerShoot;
    public PlayerMelee playerMelee;
    public PlayerOrbShield playerOrbShield;
    public PlayerBeam playerBeam;
    public PlayerMineDropper playerMineDropper;
    public PlayerXP playerXP;
    public PlayerCloud playerCloud;
    public PlayerSporeCloud playerSporeCloud;
    public PlayerVines playerVines;
    public PlayerPulse playerPulse;
    public PlayerMycelium playerMycelium;

    private SkillOption[] allSkills;

    public SkillOption[] AllSkills => allSkills;
    public static Color GetCategoryColor(Category c) => CategoryColor[c];

    // Level-ups queue up (e.g. a big XP gain crossing two thresholds at
    // once) instead of being lost - the panel just reopens after each pick.
    private int pendingLevelUps;

    private void Awake()
    {
        const string noPollution = "No pollution change";

        allSkills = new SkillOption[]
        {
            new SkillOption {
                skillName = "Reinforced Frame",
                description = "Max HP +20, heal 20 now.",
                category = Category.Neutral,
                pollutionText = noPollution,
                apply = () => { if (playerHealth != null) playerHealth.ApplyMaxHpBonus(20f); }
            },
            new SkillOption {
                skillName = "Lightweight Frame",
                description = "Move speed +15%.",
                category = Category.Neutral,
                pollutionText = noPollution,
                apply = () => { if (playerMove != null) playerMove.moveSpeed *= 1.15f; }
            },
            new SkillOption {
                skillName = "Rapid Fire",
                description = "Fire rate +20%.",
                category = Category.Fast,
                pollutionText = "Water +8",
                apply = () => { if (playerShoot != null) playerShoot.fireRate *= 1.2f; }
            },
            new SkillOption {
                skillName = "Heavy Rounds",
                description = "Bullet damage +25%.",
                category = Category.Fast,
                pollutionText = "Air +8",
                apply = () => { if (playerShoot != null) playerShoot.bulletDamage *= 1.25f; }
            },
            new SkillOption {
                skillName = "Overcharged Barrel",
                description = "Bullet speed +20%.",
                category = Category.Fast,
                pollutionText = "Water +6",
                apply = () => { if (playerShoot != null) playerShoot.bulletSpeed *= 1.2f; }
            },
            new SkillOption {
                skillName = "Reclaimer Chainsaw",
                description = "Unlocks (or upgrades) a melee shockwave that periodically damages nearby enemies.",
                category = Category.Fast,
                pollutionText = "Waste +10",
                apply = () => { if (playerMelee != null) playerMelee.level += 1; }
            },
            new SkillOption {
                skillName = "Reclaimed Shield",
                description = "Unlocks (or adds) an orbiting shard that damages enemies on contact.",
                category = Category.Sustainable,
                pollutionText = "Waste -8",
                apply = () => { if (playerOrbShield != null) playerOrbShield.level += 1; }
            },
            new SkillOption {
                skillName = "Chain Lightning",
                description = "Bullets jump to a nearby enemy on hit. Stacks add more jumps.",
                category = Category.Fast,
                pollutionText = "Water +10",
                apply = () => { if (playerShoot != null) playerShoot.chainLevel += 1; }
            },
            new SkillOption {
                skillName = "Armor Plating",
                description = "Damage taken -15% (stacks, capped).",
                category = Category.Neutral,
                pollutionText = noPollution,
                apply = () => { if (playerHealth != null) playerHealth.ApplyDamageReduction(0.15f); }
            },
            new SkillOption {
                skillName = "Regenerative Coating",
                description = "Regen 0.8 HP/sec (stacks).",
                category = Category.Sustainable,
                pollutionText = "Air -3 / Water -3 / Waste -3 / Soil -3",
                apply = () => { if (playerHealth != null) playerHealth.regenPerSecond += 0.8f; }
            },
            new SkillOption {
                skillName = "Piercing Rounds",
                description = "Bullets pierce +1 additional enemy before stopping.",
                category = Category.Fast,
                pollutionText = "Air +5 / Waste +5",
                apply = () => { if (playerShoot != null) playerShoot.pierceLevel += 1; }
            },
            new SkillOption {
                skillName = "Scrap Scatter",
                description = "+1 extra target hit per shot.",
                category = Category.Fast,
                pollutionText = "Waste +10",
                apply = () => { if (playerShoot != null) playerShoot.extraTargets += 1; }
            },
            new SkillOption {
                skillName = "Reclaimed Heat Beam",
                description = "Unlocks (or upgrades) an auto-beam that continuously ticks damage on the nearest enemy.",
                category = Category.Sustainable,
                pollutionText = "Air -6",
                apply = () => { if (playerBeam != null) playerBeam.level += 1; }
            },
            new SkillOption {
                skillName = "Purifying Mine",
                description = "Unlocks (or upgrades) mines dropped periodically at your feet that explode when enemies get close.",
                category = Category.Sustainable,
                pollutionText = "Soil -10",
                apply = () => { if (playerMineDropper != null) playerMineDropper.level += 1; }
            },
            new SkillOption {
                skillName = "Resource Recovery",
                description = "XP gain +12% (stacks).",
                category = Category.Sustainable,
                pollutionText = "Waste -12",
                apply = () => { if (playerXP != null) playerXP.xpGainMultiplier *= 1.12f; }
            },
            new SkillOption {
                skillName = "Corrosive Cloud",
                description = "Unlocks (or upgrades) a lingering damage zone dropped periodically near you.",
                category = Category.Fast,
                pollutionText = "Air +6 / Soil +6",
                apply = () => { if (playerCloud != null) playerCloud.level += 1; }
            },
            new SkillOption {
                skillName = "Spore Cloud",
                description = "Unlocks (or upgrades) a healing zone dropped periodically underfoot - stand in it to regen HP.",
                category = Category.Sustainable,
                pollutionText = "Soil -6",
                apply = () => { if (playerSporeCloud != null) playerSporeCloud.level += 1; }
            },
            new SkillOption {
                skillName = "Symbiotic Vines",
                description = "Unlocks (or adds) an orbiting pod that periodically fires a spike at the nearest enemy.",
                category = Category.Sustainable,
                pollutionText = "Air -2 / Water -2 / Waste -2 / Soil -2",
                apply = () => { if (playerVines != null) playerVines.level += 1; }
            },
            new SkillOption {
                skillName = "Greening Pulse",
                description = "Unlocks (or upgrades) a slow, wide automatic pulse that damages and knocks back everything nearby.",
                category = Category.Sustainable,
                pollutionText = "Air -2 / Water -2 / Waste -2 / Soil -2",
                apply = () => { if (playerPulse != null) playerPulse.level += 1; }
            },
            new SkillOption {
                skillName = "Mycelium Network",
                description = "Unlocks (or upgrades) a ground zone dropped periodically that damages and slows enemies standing in it.",
                category = Category.Sustainable,
                pollutionText = "Soil -10",
                apply = () => { if (playerMycelium != null) playerMycelium.level += 1; }
            },
        };

        if (panel != null) panel.SetActive(false);
    }

    public void OnPlayerLevelUp()
    {
        pendingLevelUps++;
        if (pendingLevelUps == 1) ShowPanel();
    }

    // Guaranteed to be offered on every level-up, per the current request -
    // remove/change this when told to.
    private const string GuaranteedSkillName = "Resource Recovery";

    private void ShowPanel()
    {
        Time.timeScale = 0f;
        if (panel != null) panel.SetActive(true);

        var pool = new List<SkillOption>(allSkills);
        var picks = new List<SkillOption>();

        int guaranteedIdx = pool.FindIndex(s => s.skillName == GuaranteedSkillName);
        if (guaranteedIdx >= 0)
        {
            picks.Add(pool[guaranteedIdx]);
            pool.RemoveAt(guaranteedIdx);
        }

        while (picks.Count < cardButtons.Length && pool.Count > 0)
        {
            int idx = Random.Range(0, pool.Count);
            picks.Add(pool[idx]);
            pool.RemoveAt(idx);
        }

        // Shuffle so the guaranteed skill doesn't always land in the same slot.
        for (int i = picks.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (picks[i], picks[j]) = (picks[j], picks[i]);
        }

        for (int i = 0; i < picks.Count; i++)
        {
            SkillOption pick = picks[i];

            if (nameTexts[i] != null) nameTexts[i].text = pick.skillName;

            // Category label + pollution line folded into the existing
            // description text so this doesn't need a new child Text
            // object on cards already built in the Editor.
            if (descTexts[i] != null)
                descTexts[i].text = "[" + pick.category.ToString().ToUpper() + "]\n" +
                                     pick.description +
                                     "\n\nPollution: " + pick.pollutionText;

            var cardImage = cardButtons[i].GetComponent<Image>();
            if (cardImage != null) cardImage.color = CategoryColor[pick.category];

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
