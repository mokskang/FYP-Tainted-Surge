using UnityEngine;

/// Stats every skill shares, on the Player: shorter cooldowns, bigger areas
/// and a chance to dodge hits. Skills read them through CooldownOf / AreaOf
/// (a Player without this component plays as if all were at their start
/// values), PlayerHealth rolls the dodge, and the pause screen shows them.
public class PlayerStats : MonoBehaviour
{
    [Tooltip("Skill cooldowns are this much shorter (0.2 = 20% shorter). The auto-shot uses fire rate instead.")]
    public float cooldownReduction;
    public float maxCooldownReduction = 0.6f;
    [Tooltip("Skill areas and ranges are multiplied by this (1.2 = 20% bigger).")]
    public float areaMultiplier = 1f;
    [Tooltip("Chance (0-1) that a hit misses the player completely.")]
    public float dodgeChance;
    public float maxDodgeChance = 0.6f;

    /// Fired when a hit is dodged (e.g. for a "Dodge" pop-up later).
    public event System.Action Dodged;

    public float CooldownMultiplier => 1f - Mathf.Clamp(cooldownReduction, 0f, maxCooldownReduction);
    public float Area => Mathf.Max(0.1f, areaMultiplier);
    public float Dodge => Mathf.Clamp(dodgeChance, 0f, maxDodgeChance);

    /// The Player's stats, added if it has none yet.
    public static PlayerStats For(GameObject player)
    {
        if (player == null) return null;
        var stats = player.GetComponent<PlayerStats>();
        return stats != null ? stats : player.AddComponent<PlayerStats>();
    }

    /// Multiply a skill's cooldown by this (1 when the Player has no stats).
    public static float CooldownOf(Component skill)
    {
        var stats = skill != null ? skill.GetComponent<PlayerStats>() : null;
        return stats != null ? stats.CooldownMultiplier : 1f;
    }

    /// Multiply a skill's area or range by this (1 when the Player has no stats).
    public static float AreaOf(Component skill)
    {
        var stats = skill != null ? skill.GetComponent<PlayerStats>() : null;
        return stats != null ? stats.Area : 1f;
    }

    /// Rolls the dodge for one hit.
    public bool RollDodge()
    {
        if (Dodge <= 0f || Random.value >= Dodge) return false;
        Dodged?.Invoke();
        return true;
    }
}
