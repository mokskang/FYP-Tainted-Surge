using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    public Transform player;
    public float spawnInterval = 2f;
    public float spawnDistance = 15f;
    public float enemySpeed = 3f;

    private float timer;

    private void Update()
    {
        if (player == null) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = spawnInterval;

        SpawnEnemy();
    }

    private void SpawnEnemy()
    {
        float angle = Random.Range(0f, Mathf.PI * 2f);
        Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * spawnDistance;
        Vector3 spawnPos = player.position + offset;
        spawnPos.y = 1f;

        GameObject enemy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        enemy.name = "Enemy";
        enemy.tag = "Enemy";
        enemy.transform.position = spawnPos;

        var chase = enemy.AddComponent<EnemyChase>();
        chase.moveSpeed = enemySpeed;
    }
}
