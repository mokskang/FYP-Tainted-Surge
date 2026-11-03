using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerHealth : MonoBehaviour
{
    public float maxHp = 100f;
    public float invincibleDuration = 0.6f;
    public float regenPerSecond;
    public float damageReduction;
    public float maxDamageReduction = 0.6f;

    private float hp;
    private bool isDead;
    private float invincibleTimer;

    public float Hp => hp;
    public float HpRatio => maxHp > 0f ? hp / maxHp : 0f;
    public bool IsDead => isDead;

    private void Start()
    {
        hp = maxHp;
    }

    private void Update()
    {
        invincibleTimer -= Time.deltaTime;

        if (!isDead && regenPerSecond > 0f)
            hp = Mathf.Min(maxHp, hp + regenPerSecond * Time.deltaTime);

        // Kept alive (not disabled) after death specifically so this can
        // still listen for the restart key.
        if (isDead && Input.GetKeyDown(KeyCode.R))
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void ApplyMaxHpBonus(float amount)
    {
        maxHp += amount;
        hp = Mathf.Min(maxHp, hp + amount);
    }

    public void ApplyDamageReduction(float amount)
    {
        damageReduction = Mathf.Min(maxDamageReduction, damageReduction + amount);
    }

    public void Heal(float amount)
    {
        if (!isDead) hp = Mathf.Min(maxHp, hp + amount);
    }

    /// Nothing can hurt the player for the next 'seconds' (e.g. while they
    /// drop into the level's exit).
    public void GrantInvincibility(float seconds)
    {
        invincibleTimer = Mathf.Max(invincibleTimer, seconds);
    }

    public void TakeDamage(float amount)
    {
        if (isDead || invincibleTimer > 0f) return;

        // A dodged hit misses completely (and gives no invincibility).
        var stats = GetComponent<PlayerStats>();
        if (stats != null && stats.RollDodge()) return;

        float damage = amount * (1f - damageReduction);
        invincibleTimer = invincibleDuration;

        // Purifying Shield gets the first say: a blocked hit does nothing.
        var shield = GetComponent<PlayerShield>();
        if (shield != null && shield.TryBlock(damage, hp, this)) return;

        hp -= damage;
        Debug.Log("Player HP: " + hp);
        if (hp <= 0f) Die();
    }

    private void Die()
    {
        isDead = true;
        Debug.Log("Player died. Press R to restart.");

        var move = GetComponent<PlayerMove>();
        if (move != null) move.enabled = false;

        var shoot = GetComponent<PlayerShoot>();
        if (shoot != null) shoot.enabled = false;
    }
}
