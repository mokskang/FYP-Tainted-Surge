using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [System.Serializable]
    public class EnemyType
    {
        public string name;
        public float hpMult = 1f;
        public float speedMult = 1f;
        public float damageMult = 1f;
        public float scale = 1f;
        public Color color = Color.white;
    }

    public Transform player;
    public float spawnInterval = 2f;
    public float minSpawnInterval = 0.5f;
    public float spawnDistance = 15f;
    public float enemySpeed = 3f;

    // How much harder the run gets per second survived, and a cap so it
    // doesn't spiral into an unplayable bullet-hell.
    public float difficultyPerSecond = 0.02f;
    public float maxDifficultyScale = 5f;

    // Left empty in the Inspector, this fills with the defaults below on
    // Awake so existing scene setups don't need to configure it by hand.
    public EnemyType[] enemyTypes;

    private float timer;
    private float runTime;

    public float RunTime => runTime;

    private void Awake()
    {
        if (enemyTypes == null || enemyTypes.Length == 0)
        {
            enemyTypes = new EnemyType[]
            {
                new EnemyType { name = "Grunt",  hpMult = 1f,   speedMult = 1f,   damageMult = 1f,   scale = 1f,   color = new Color(0.8f, 0.2f, 0.2f) },
                new EnemyType { name = "Runner", hpMult = 0.5f, speedMult = 1.8f, damageMult = 0.7f, scale = 0.7f, color = new Color(1f, 0.9f, 0.2f) },
                new EnemyType { name = "Brute",  hpMult = 3f,   speedMult = 0.6f, damageMult = 2f,   scale = 1.6f, color = new Color(0.4f, 0.1f, 0.5f) },
            };
        }
    }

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

        EnemyType t = enemyTypes[Random.Range(0, enemyTypes.Length)];
        enemy.transform.localScale = Vector3.one * t.scale;

        var rend = enemy.GetComponent<Renderer>();
        if (rend != null) rend.material.color = t.color;

        float difficulty = Mathf.Min(1f + runTime * difficultyPerSecond, maxDifficultyScale);

        var chase = enemy.AddComponent<EnemyChase>();
        chase.moveSpeed = enemySpeed * t.speedMult * Mathf.Min(difficulty, 2f);
        chase.maxHp *= t.hpMult * difficulty;
        chase.contactDamage *= t.damageMult * difficulty;
        chase.bodyRadius *= t.scale;
        chase.contactRange *= t.scale;
        chase.xpValue *= t.hpMult; // tankier enemies are worth more
    }
}
