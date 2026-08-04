using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    public float maxHp = 100f;

    private float hp;

    private void Start()
    {
        hp = maxHp;
    }

    public void TakeDamage(float amount)
    {
        hp -= amount;
        Debug.Log("Player HP: " + hp);
        if (hp <= 0f) Die();
    }

    private void Die()
    {
        Debug.Log("Player died");
        gameObject.SetActive(false);
    }
}
