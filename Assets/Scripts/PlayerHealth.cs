using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerHealth : MonoBehaviour
{
    public float maxHp = 100f;

    private float hp;
    private bool isDead;

    private void Start()
    {
        hp = maxHp;
    }

    private void Update()
    {
        // Kept alive (not disabled) after death specifically so this can
        // still listen for the restart key.
        if (isDead && Input.GetKeyDown(KeyCode.R))
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void TakeDamage(float amount)
    {
        if (isDead) return;

        hp -= amount;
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
