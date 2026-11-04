using System.Collections.Generic;
using UnityEngine;

/// Land Mine: every dropEvery seconds a mine is laid at the player's feet,
/// up to maxMines waiting at once. Mines stay until an enemy sets them
/// off. Damage and blast radius grow with the level; the Lv 5 branches
/// (set by SkillUpgradeUI) change the mines.
public class PlayerMineDropper : MonoBehaviour
{
    public int level;
    public float dropEvery = 2f;
    public int maxMines = 3;

    public float baseDamage = 18f;
    public float damagePerLevel = 6f;
    public float baseRadius = 3f;
    public float radiusPerLevel = 0.3f;
    [Tooltip("How close (metres from an enemy's body) sets a mine off.")]
    public float triggerRadius = 1.5f;

    public GameObject explosionVfxPrefab;
    [Tooltip("Nuclear Blast's explosion (the mushroom cloud), built for a blast of Nuclear Vfx Radius and scaled to the real one. Empty: the usual explosion.")]
    public GameObject nuclearVfxPrefab;
    public float nuclearVfxRadius = 21f;
    [Tooltip("Kept on Nuclear Blast's radiation area while it lasts (haze, rising radiation signs), built for the same radius.")]
    public GameObject radiationVfxPrefab;
    [Tooltip("Purifying Mine's explosion (the usual one in greens), same size as the usual one. Empty: the usual explosion.")]
    public GameObject purifyVfxPrefab;
    public GameObject mineModelPrefab; // falls back to a plain cube if left empty
    public float mineScale = 0.4f;
    // Fixes imported models whose own forward/up axes don't line up with
    // Unity's convention - tune in the Inspector, no need to touch code.
    public Vector3 modelRotationOffset;

    [Header("Lv 5 branch (set by the skill)")]
    public int mineCapChange;               // Nuclear Blast: -2
    public float dropEveryMultiplier = 1f;  // Nuclear Blast: 2 (half as often)
    public float mineSizeMultiplier = 1f;   // Nuclear Blast: 2 (model and trigger area)
    public float blastDamageMultiplier = 1f;
    public float blastRadiusMultiplier = 1f;
    public float radiationSeconds;          // Nuclear Blast: radiation after the blast
    public float stunSeconds;               // Purifying Mine: blasts stun

    // Radiation hurts this share of the blast damage every 0.5 s.
    private const float RadiationShare = 0.2f;

    private float timer;
    private readonly List<GameObject> mines = new List<GameObject>();

    public int MaxMines => Mathf.Max(1, maxMines + mineCapChange);
    public float BlastDamage => (baseDamage + (level - 1) * damagePerLevel) * blastDamageMultiplier;
    public float BlastRadius => (baseRadius + (level - 1) * radiusPerLevel) * blastRadiusMultiplier * PlayerStats.AreaOf(this);

    private void Update()
    {
        if (level <= 0) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = dropEvery * dropEveryMultiplier * PlayerStats.CooldownOf(this);

        mines.RemoveAll(m => m == null); // set off since
        if (mines.Count < MaxMines) DropMine();
    }

    private void DropMine()
    {
        // On the ground at the player's feet, not at their middle.
        Vector3 pos = new Vector3(transform.position.x, PlayerMove.FeetY(transform), transform.position.z);

        GameObject go;
        if (mineModelPrefab != null)
        {
            go = Object.Instantiate(mineModelPrefab, pos, Quaternion.Euler(modelRotationOffset));
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var rend = go.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(0.9f, 0.6f, 0.1f);
        }

        go.name = "Mine";
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * (mineScale * mineSizeMultiplier);

        // Mine.cs only ever checks distances, never physics collisions, so
        // the model doesn't need a Collider for gameplay to work.
        var mine = go.AddComponent<Mine>();
        mine.damage = BlastDamage;
        mine.explosionRadius = BlastRadius;
        mine.triggerRadius = triggerRadius * mineSizeMultiplier;
        mine.explosionVfxPrefab = explosionVfxPrefab;
        mine.vfxScale = BlastRadius / baseRadius;
        if (radiationSeconds > 0f && nuclearVfxPrefab != null && nuclearVfxRadius > 0f)
        {
            mine.explosionVfxPrefab = nuclearVfxPrefab;
            mine.vfxScale = BlastRadius / nuclearVfxRadius;
        }
        else if (stunSeconds > 0f && purifyVfxPrefab != null)
        {
            mine.explosionVfxPrefab = purifyVfxPrefab;
        }
        mine.radiationVfxPrefab = radiationVfxPrefab;
        mine.radiationVfxRadius = nuclearVfxRadius;
        mine.stunSeconds = stunSeconds;
        mine.radiationSeconds = radiationSeconds;
        mine.radiationDamagePerTick = BlastDamage * RadiationShare;
        mines.Add(go);
    }
}
