using UnityEngine;

public class PlayerXP : MonoBehaviour
{
    public int level = 1;
    public float xp;
    public float xpToNextLevel = 10f;
    public float xpGrowthPerLevel = 1.4f;
    public SkillUpgradeUI skillUpgradeUI;
    public float xpGainMultiplier = 1f;

    public float XpRatio => xpToNextLevel > 0f ? xp / xpToNextLevel : 0f;

    public void AddXp(float amount)
    {
        xp += amount * xpGainMultiplier;
        while (xp >= xpToNextLevel)
        {
            xp -= xpToNextLevel;
            level++;
            xpToNextLevel *= xpGrowthPerLevel;
            OnLevelUp();
        }
    }

    private void OnLevelUp()
    {
        Debug.Log("Level up! Now level " + level);
        if (skillUpgradeUI != null) skillUpgradeUI.OnPlayerLevelUp();
    }
}
