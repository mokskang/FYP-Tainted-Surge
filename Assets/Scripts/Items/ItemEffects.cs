using System.Collections.Generic;
using UnityEngine;

/// The items whose effect changes as the level goes on, kept up to date on the player:
///  - Spring: move speed +20% at first; every 30 s that falls by 2% (4% a minute), 12% in all: down to +8% after
///    three minutes. Each spring has its own clock.
///  - Thermometer: while the four meters add up to more than 200, all damage +7%; otherwise damage taken -5%
///    (for each thermometer held).
public class ItemEffects : MonoBehaviour
{
    public const float SpringStart = 0.20f, SpringStep = 0.02f, SpringEvery = 30f, SpringFloor = 0.08f;
    public const float ThermometerLine = 200f, ThermometerAttack = 0.07f, ThermometerDefence = 0.05f;

    private readonly List<float> springAges = new List<float>();
    private float speedApplied = 1f;
    private int thermometers;
    private float attackApplied, defenceApplied;
    private PlayerMove move;
    private PlayerHealth health;

    public static ItemEffects For(GameObject player)
    {
        if (player == null) return null;
        var effects = player.GetComponent<ItemEffects>();
        return effects != null ? effects : player.AddComponent<ItemEffects>();
    }

    public void AddSpring() { springAges.Add(0f); Apply(); }
    public void AddThermometer() { thermometers++; Apply(); }

    private void Update()
    {
        for (int i = 0; i < springAges.Count; i++) springAges[i] += Time.deltaTime;
        Apply();
    }

    private void Apply()
    {
        // The springs: what they add now, in place of what they added a moment ago.
        if (move == null) move = GetComponent<PlayerMove>();
        float speed = 1f;
        foreach (float age in springAges)
            speed *= 1f + Mathf.Max(SpringFloor, SpringStart - SpringStep * Mathf.Floor(age / SpringEvery));
        if (move != null && !Mathf.Approximately(speed, speedApplied))
        {
            move.moveSpeed *= speed / speedApplied;
            speedApplied = speed;
        }

        // The thermometers: attack while the world is hot, defence while it is not.
        if (thermometers <= 0) return;
        var pollution = PollutionManager.Instance;
        float sum = 0f;
        if (pollution != null)
            for (int i = 0; i < PollutionManager.TypeCount; i++) sum += pollution.Get((PollutionType)i);
        bool hot = sum > ThermometerLine;
        float attack = hot ? ThermometerAttack * thermometers : 0f;
        float defence = hot ? 0f : ThermometerDefence * thermometers;
        if (!Mathf.Approximately(attack, attackApplied))
        {
            PlayerStats stats = PlayerStats.For(gameObject);
            if (stats != null) stats.damageBonus += attack - attackApplied;
            attackApplied = attack;
        }
        if (!Mathf.Approximately(defence, defenceApplied))
        {
            if (health == null) health = GetComponent<PlayerHealth>();
            if (health != null) health.ApplyDamageReduction(defence - defenceApplied);
            defenceApplied = defence;
        }
    }
}
