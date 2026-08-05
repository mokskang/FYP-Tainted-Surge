using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    public Transform player;
    public float spawnInterval = 2f;
    public float minSpawnInterval = 0.5f;
    public float spawnDistance = 15f;
    public float enemySpeed = 3f;

    // How much harder the run gets per second survived, and a cap so it
    // doesn't spiral into an unplayable bullet-hell.
    public float difficultyPerSecond = 0.02f;
    public float maxDifficultyScale = 5f;

    private float timer;
    private float runTime;

    private void Update()
    {
        if (player == null) return;

        runTime += Time.deltaTime;

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        float interval = Mathf.Max(minSpawnInterval, spawnInterval - runTime * 0.01f);
        timer = interval;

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

        float scale = Mathf.Min(1f + runTime * difficultyPerSecond, maxDifficultyScale);

        var chase = enemy.AddComponent<EnemyChase>();
        chase.moveSpeed = enemySpeed * Mathf.Min(scale, 2f);
        chase.maxHp *= scale;
        chase.contactDamage *= scale;
    }
}
