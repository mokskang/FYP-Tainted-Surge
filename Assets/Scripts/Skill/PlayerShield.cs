using UnityEngine;

/// Purifying Shield: each shield blocks one hit completely. A used shield
/// recharges over RechargeTime (shorter every level), one at a time, up to
/// MaxShields (one more from Lv 3). PlayerHealth asks TryBlock before every
/// hit. The Lv 5 branches (set by SkillUpgradeUI) make a blocked hit blow
/// up, add a shield, or save the player from a killing blow.
public class PlayerShield : MonoBehaviour
{
    public int level;
    public float rechargeTime = 20f;
    [Tooltip("Recharge time is multiplied by (1 - this) every level after the first.")]
    public float rechargeCutPerLevel = 0.1f;
    public int baseShields = 1;
    [Tooltip("From this level the player holds one more shield.")]
    public int extraShieldLevel = 3;

    [Tooltip("Looping effect around the player while at least one shield is up (e.g. a see-through bubble).")]
    public GameObject shieldVfxPrefab;
    [Tooltip("One-shot burst when a shield takes a hit.")]
    public GameObject blockVfxPrefab;
    public GameObject burstVfxPrefab;
    public GameObject lastStandVfxPrefab;

    [Header("Lv 5 branch (set by the skill)")]
    // Energy Backlash: a shield taking a hit blasts the enemies around
    // the player for burstDamage (0 = off).
    public float burstDamage;
    public float burstRadius = 3f;
    // Energy Frame: one more shield.
    public int extraShields;
    // Energy Feedback: a hit that would kill the player is blocked and
    // they heal lastStandHeal of their max HP. It can only happen again
    // once every shield has recharged, and the next shield then takes
    // lastStandPenalty longer.
    public bool lastStand;
    public float lastStandHeal = 0.5f;
    public float lastStandPenalty = 0.2f;

    private GameObject shieldVfx;
    private bool started;
    private bool lastStandReady;
    private float rechargeFactor = 1f;

    public int Shields { get; private set; }
    /// How far the shield being recharged is, 0 to 1.
    public float RechargeProgress { get; private set; }
    public bool LastStandReady => lastStand && lastStandReady;

    public int MaxShields => level <= 0 ? 0 : baseShields + (level >= extraShieldLevel ? 1 : 0) + extraShields;
    public float RechargeTime => rechargeTime * Mathf.Pow(1f - rechargeCutPerLevel, Mathf.Max(0, level - 1)) * PlayerStats.CooldownOf(this);

    private void Update()
    {
        if (level <= 0) { ShowShield(false); return; }

        // The first pick comes with its shield already up.
        if (!started) { started = true; Shields = MaxShields; }

        if (Shields > MaxShields) Shields = MaxShields;
        if (Shields < MaxShields)
        {
            RechargeProgress += Time.deltaTime / (RechargeTime * rechargeFactor);
            if (RechargeProgress >= 1f)
            {
                RechargeProgress = 0f;
                rechargeFactor = 1f;
                Shields++;
            }
        }
        if (Shields >= MaxShields)
        {
            RechargeProgress = 0f;
            lastStandReady = true;
        }

        ShowShield(Shields > 0);
    }

    /// Called by PlayerHealth before a hit lands ('damage' after armour,
    /// 'hp' before the hit). True means the hit is stopped.
    public bool TryBlock(float damage, float hp, PlayerHealth health)
    {
        if (level <= 0) return false;

        if (Shields > 0)
        {
            Shields--;
            VfxSpawner.Spawn(blockVfxPrefab, transform.position, Quaternion.identity);
            if (burstDamage > 0f) Burst();
            if (Shields == 0) ShowShield(false);
            return true;
        }

        if (LastStandReady && damage >= hp)
        {
            lastStandReady = false;
            rechargeFactor = 1f + lastStandPenalty;
            health.Heal(health.maxHp * lastStandHeal);
            VfxSpawner.Spawn(lastStandVfxPrefab, transform.position, Quaternion.identity);
            return true;
        }
        return false;
    }

    private void Burst()
    {
        GameObject burstFx = VfxSpawner.Spawn(burstVfxPrefab, transform.position, Quaternion.identity);
        if (burstFx != null) burstFx.transform.localScale *= PlayerStats.AreaOf(this);
        foreach (var e in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            var chase = e.GetComponent<EnemyChase>();
            if (chase == null) continue;

            Vector3 offset = e.transform.position - transform.position;
            offset.y = 0f;
            if (offset.magnitude - chase.bodyRadius <= burstRadius * PlayerStats.AreaOf(this)) chase.TakeDamage(burstDamage);
        }
    }

    private void ShowShield(bool show)
    {
        if (shieldVfxPrefab == null) return;
        if (shieldVfx == null)
        {
            if (!show) return;
            shieldVfx = Instantiate(shieldVfxPrefab, transform.position, Quaternion.identity, transform);
        }
        if (shieldVfx.activeSelf != show) shieldVfx.SetActive(show);
    }
}
