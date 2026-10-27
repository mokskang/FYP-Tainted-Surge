using UnityEngine;

public class PlayerXP : MonoBehaviour
{
    public int level = 1;
    public float xp;

    // XP needed for each level-up: firstLevelXp for the first one, then
    // xpIncreasePerLevel more for every level after it (10, 40, 70, 100...).
    // Growing by a fixed amount keeps level-ups coming at a steady pace as
    // the waves get bigger; growing by a percentage (the old x1.4) gave a
    // burst of level-ups at the start and almost none late in a run.
    [Tooltip("XP needed to go from level 1 to level 2.")]
    public float firstLevelXp = 10f;

    [Tooltip("How much more XP each following level needs than the one before.")]
    public float xpIncreasePerLevel = 30f;

    public SkillUpgradeUI skillUpgradeUI;
    public float xpGainMultiplier = 1f;

    [Tooltip("Exp gems within this distance fly to the player.")]
    public float pickupRadius = 3f;

    /// XP needed to go from the current level to the next one.
    public float XpToNextLevel => XpNeededAt(level);

    public float XpRatio => xp / XpToNextLevel;

    /// XP needed to level up from 'fromLevel' to the one after it (never
    /// less than 1, so a bad Inspector value can't level up forever).
    public float XpNeededAt(int fromLevel)
    {
        return Mathf.Max(1f, firstLevelXp + xpIncreasePerLevel * (fromLevel - 1));
    }

    public void AddXp(float amount)
    {
        xp += amount * xpGainMultiplier;
        while (xp >= XpToNextLevel)
        {
            xp -= XpToNextLevel;
            level++;
            OnLevelUp();
        }
    }

    private void OnLevelUp()
    {
        Debug.Log("Level up! Now level " + level);
        if (skillUpgradeUI != null) skillUpgradeUI.OnPlayerLevelUp();
    }
}
