using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [System.Serializable]
    public class EnemyType
    {
        public string name;
        // The pollution meter this family grows out of: the higher that
        // meter, the more often they spawn, the tougher they are and the
        // more of them come out elite.
        public PollutionType pollutionType;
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

    // How strongly pollution feeds back into the fight (spawn rate, enemy
    // health/damage, elite chance). 0 switches the effect off, 1 is the
    // default tuning, higher is harsher.
    public float pollutionDifficulty = 1f;

    // Hard cap on live enemies so a heavily polluted late game can't pile
    // up hundreds of them.
    public int maxEnemies = 120;

    // Pollution boss health = bossHp + bossHpPerKill * bosses already beaten,
    // then scaled up by how polluted that meter is.
    public float bossHp = 800f;
    public float bossHpPerKill = 400f;

    // When a boss appears it swallows every enemy still on the field: this
    // share of each one's remaining health is added to the boss, up to
    // bossAbsorbCap times the boss's own base health (so a crowded screen
    // can't make it unkillable).
    public float bossAbsorbFraction = 0.6f;
    public float bossAbsorbCap = 1.2f;

    // Left empty in the Inspector, this fills with the defaults below on
    // Awake so existing scene setups don't need to configure it by hand.
    public EnemyType[] enemyTypes;

    // A meter below this level changes nothing about the fight; the effect
    // ramps up linearly from here to 100.
    private const float PollutionFloor = 20f;

    // Elites start appearing once their meter passes EliteStartsAt.
    private const float EliteStartsAt = 60f;
    private const float MaxEliteChance = 0.45f;
    private const float EliteScaleMult = 1.35f;
    private const float EliteHpMult = 2.5f;
    private const float EliteDamageMult = 1.5f;
    private const float EliteXpMult = 3f;

    private const float BossMinScale = 2.5f;
    private const float BossScaleMult = 2.2f;
    private const float BossXp = 40f;

    private float timer;
    private float runTime;

    public float RunTime => runTime;

    private void Awake()
    {
        if (enemyTypes == null || enemyTypes.Length == 0)
        {
            // One family per pollution meter, tinted with that meter's HUD
            // colour so an enemy's colour tells you which bar feeds it.
            enemyTypes = new EnemyType[]
            {
                new EnemyType { name = "Grunt",   pollutionType = PollutionType.Waste, hpMult = 1f,   speedMult = 1f,   damageMult = 1f,   scale = 1f,   color = PollutionPalette.ColorOf(PollutionType.Waste) },
                new EnemyType { name = "Runner",  pollutionType = PollutionType.Air,   hpMult = 0.5f, speedMult = 1.8f, damageMult = 0.7f, scale = 0.7f, color = PollutionPalette.ColorOf(PollutionType.Air) },
                new EnemyType { name = "Brute",   pollutionType = PollutionType.Water, hpMult = 3f,   speedMult = 0.6f, damageMult = 2f,   scale = 1.6f, color = PollutionPalette.ColorOf(PollutionType.Water) },
                new EnemyType { name = "Crawler", pollutionType = PollutionType.Soil,  hpMult = 2f,   speedMult = 0.8f, damageMult = 1.2f, scale = 1.3f, color = PollutionPalette.ColorOf(PollutionType.Soil) },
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
        interval *= PollutionIntervalFactor();
        timer = Mathf.Max(minSpawnInterval * 0.5f, interval);

        // A pollution boss is the whole encounter: regular waves hold off
        // until it is dead.
        var pollution = PollutionManager.Instance;
        if (pollution != null && pollution.BossActive) return;

        SpawnEnemy();
    }

    // ---------- pollution -> difficulty ----------

    /// 1 at the start, down to ~0.55 when everything is fully polluted:
    /// dirtier world, faster waves.
    private float PollutionIntervalFactor()
    {
        var pollution = PollutionManager.Instance;
        if (pollution == null) return 1f;

        float factor = 1f - 0.45f * pollutionDifficulty * Mathf.InverseLerp(PollutionFloor, 100f, pollution.Average);
        return Mathf.Max(0.2f, factor);
    }

    /// 1 up to ~2: health and damage multiplier for a family, driven mostly
    /// by its own meter and partly by overall pollution.
    private float PollutionScale(PollutionType type)
    {
        var pollution = PollutionManager.Instance;
        if (pollution == null) return 1f;

        float own = Mathf.InverseLerp(PollutionFloor, 100f, pollution.Get(type));
        float overall = Mathf.InverseLerp(PollutionFloor, 100f, pollution.Average);
        return 1f + pollutionDifficulty * (0.6f * own + 0.4f * overall);
    }

    private float EliteChance(PollutionType type)
    {
        var pollution = PollutionManager.Instance;
        if (pollution == null || pollutionDifficulty <= 0f) return 0f;

        return Mathf.Clamp((pollution.Get(type) - EliteStartsAt) / 60f, 0f, MaxEliteChance);
    }

    /// Weighted pick: each family's weight is 10 + its meter, so with all
    /// meters low the mix is roughly even and a polluted meter floods the
    /// field with its own enemies.
    private EnemyType PickType()
    {
        var pollution = PollutionManager.Instance;
        if (pollution == null || pollutionDifficulty <= 0f)
            return enemyTypes[Random.Range(0, enemyTypes.Length)];

        float total = 0f;
        for (int i = 0; i < enemyTypes.Length; i++)
            total += 10f + pollution.Get(enemyTypes[i].pollutionType);

        float roll = Random.value * total;
        for (int i = 0; i < enemyTypes.Length; i++)
        {
            roll -= 10f + pollution.Get(enemyTypes[i].pollutionType);
            if (roll <= 0f) return enemyTypes[i];
        }
        return enemyTypes[enemyTypes.Length - 1];
    }

    // ---------- spawning ----------

    private void SpawnEnemy()
    {
        if (GameObject.FindGameObjectsWithTag("Enemy").Length >= maxEnemies) return;

        EnemyType t = PickType();
        bool elite = Random.value < EliteChance(t.pollutionType);
        Spawn(t, elite, false, spawnDistance);
    }

    /// Called by PollutionManager when a meter hits critical. The boss is a
    /// big, slow, knockback-proof version of the enemy family tied to that
    /// meter. 'distance' is how far from the player it appears; 'absorbedHp'
    /// and 'absorbedCount' describe the enemies it is swallowing (the
    /// manager removes them) and feed its health and XP reward.
    public EnemyChase SpawnBoss(PollutionType type, float distance, float absorbedHp, int absorbedCount)
    {
        if (player == null || enemyTypes == null || enemyTypes.Length == 0) return null;

        EnemyType t = enemyTypes[0];
        for (int i = 0; i < enemyTypes.Length; i++)
        {
            if (enemyTypes[i].pollutionType == type)
            {
                t = enemyTypes[i];
                break;
            }
        }
        return Spawn(t, false, true, distance, absorbedHp, absorbedCount);
    }

    private EnemyChase Spawn(EnemyType t, bool elite, bool boss, float distance,
                             float absorbedHp = 0f, int absorbedCount = 0)
    {
        float scale = t.scale;
        if (boss) scale = Mathf.Max(BossMinScale, t.scale * BossScaleMult);
        else if (elite) scale *= EliteScaleMult;

        float angle = Random.Range(0f, Mathf.PI * 2f);
        Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
        Vector3 spawnPos = player.position + offset;
        spawnPos.y = Mathf.Max(1f, scale * 0.5f);

        GameObject enemy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        enemy.name = boss ? "Boss_" + t.pollutionType : "Enemy";
        enemy.tag = "Enemy";
        enemy.transform.position = spawnPos;
        enemy.transform.localScale = Vector3.one * scale;

        // Elites and bosses are their family colour washed toward white.
        Color color = t.color;
        if (boss) color = Color.Lerp(color, Color.white, 0.35f);
        else if (elite) color = Color.Lerp(color, Color.white, 0.3f);

        var rend = enemy.GetComponent<Renderer>();
        if (rend != null) rend.material.color = color;

        float difficulty = Mathf.Min(1f + runTime * difficultyPerSecond, maxDifficultyScale);
        float pollutionScale = PollutionScale(t.pollutionType);

        var chase = enemy.AddComponent<EnemyChase>();
        float baseDamage = chase.contactDamage;

        float hp = chase.maxHp * t.hpMult * difficulty * pollutionScale;
        float damage = baseDamage * t.damageMult * difficulty * pollutionScale;
        float speed = enemySpeed * t.speedMult * Mathf.Min(difficulty, 2f);
        float xp = chase.xpValue * t.hpMult; // tankier enemies are worth more

        if (elite)
        {
            hp *= EliteHpMult;
            damage *= EliteDamageMult;
            xp *= EliteXpMult;
            speed *= 0.92f;
        }

        if (boss)
        {
            var pollution = PollutionManager.Instance;
            int bossesBeaten = pollution != null ? pollution.BossKills : 0;

            // Boss health ignores the run-time difficulty ramp - it is
            // tuned as its own fight, then made harder by pollution.
            float baseBossHp = (bossHp + bossHpPerKill * bossesBeaten) * pollutionScale;

            // Plus a share of everything it swallowed, capped.
            float absorbed = Mathf.Min(absorbedHp * bossAbsorbFraction, baseBossHp * bossAbsorbCap);
            hp = baseBossHp + absorbed;

            damage = baseDamage * 2f * t.damageMult * Mathf.Min(difficulty, 3f);
            speed = enemySpeed * t.speedMult * 0.8f;
            xp = BossXp + 2f * absorbedCount;

            // Knockback-proof, and no stagger either - otherwise a steady
            // stream of hits would pin it in place.
            chase.knockbackForce = 0f;
            chase.knockbackDuration = 0f;
        }

        chase.maxHp = hp;
        chase.contactDamage = damage;
        chase.moveSpeed = speed;
        chase.xpValue = xp;
        chase.bodyRadius *= scale;
        // Reach grows with the family's own scale as before; any extra size
        // from being elite / a boss only adds the extra sphere radius.
        chase.contactRange = chase.contactRange * t.scale + (scale - t.scale) * 0.5f;

        return chase;
    }
}
