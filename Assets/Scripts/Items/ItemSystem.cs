using System.Collections.Generic;
using UnityEngine;

/// The items: passive extras the player picks up from fallen elites (a
/// chance) and pollution bosses (always). Each item is owned at most once;
/// a pickup gives one the player doesn't have yet, at random, and some cost
/// pollution like a Fast skill. The pause screen's Items page lists the ones
/// owned.
///
/// Drop the ItemSystem prefab into a level for the pickup's glow and the
/// Fuel Bottle's flames; a level without one gets a plain one at start.
/// It finds the player itself.
public class ItemSystem : MonoBehaviour
{
    /// How rare an item is: what its card looks like, and how often it is dealt.
    public enum Tier { Common, Rare, Top, Developer }

    public static readonly Color CommonColour = new Color(0.72f, 0.75f, 0.78f);
    public static readonly Color RareColour = new Color(1f, 0.82f, 0.3f);
    public static readonly Color TopColour = new Color(1f, 0.25f, 0.85f);

    /// The colour of a tier (the developer's item has every colour: this is the one that turns with 'clock').
    public static Color ColourOf(Tier tier, float clock = 0f)
    {
        switch (tier)
        {
            case Tier.Rare: return RareColour;
            case Tier.Top: return TopColour;
            case Tier.Developer: return Color.HSVToRGB(Mathf.Repeat(clock * 0.25f, 1f), 0.65f, 1f);
            default: return CommonColour;
        }
    }

    public static string NameOf(Tier tier)
    {
        return tier == Tier.Developer ? "DEVELOPER" : tier.ToString().ToUpper();
    }

    [Tooltip("How likely each tier is to be dealt, beside a common item's 1.")]
    public float rareWeight = 0.5f;
    public float topWeight = 0.25f;
    public float developerWeight = 0.1f;

    private float WeightOf(Item item)
    {
        switch (item.tier)
        {
            case Tier.Rare: return Mathf.Max(0f, rareWeight);
            case Tier.Top: return Mathf.Max(0f, topWeight);
            case Tier.Developer: return Mathf.Max(0f, developerWeight);
            default: return 1f;
        }
    }

    public class Item
    {
        public string name;
        public Tier tier = Tier.Common;
        public string description;
        /// What it does, a thing to a line: what the player gains by it, and what it costs them.
        public string[] gains = new string[0], losses = new string[0];
        public PollutionChange[] pollution;
        public System.Action apply;

        public const string GainColour = "#4FE3E3", LossColour = "#FF6B6B";

        /// The lines above for a card or a list: gains in cyan, then losses in red, each on a line of its own.
        public string Lines
        {
            get
            {
                if (gains.Length == 0 && losses.Length == 0) return description;
                var sb = new System.Text.StringBuilder();
                foreach (string g in gains) sb.Append(sb.Length > 0 ? "\n" : "").Append("<color=").Append(GainColour).Append('>').Append(g).Append("</color>");
                foreach (string l in losses) sb.Append(sb.Length > 0 ? "\n" : "").Append("<color=").Append(LossColour).Append('>').Append(l).Append("</color>");
                return sb.ToString();
            }
        }
        public string pollutionText => PollutionChange.Describe(pollution);
    }

    public static ItemSystem Instance { get; private set; }

    [Tooltip("Chance an elite drops an item when it dies (0-1). Pollution bosses always drop one.")]
    [Range(0f, 1f)] public float eliteDropChance = 0f;   // (elites drop nothing now: an item comes every few levels instead - PlayerXP)
    [Tooltip("The item lying on the ground, waiting to be picked up; its own size is kept. Empty: a small golden box.")]
    public GameObject pickupPrefab;
    [Tooltip("A glow on the ground under it (stays still while the item bobs).")]
    public GameObject pickupGlowVfx;
    [Tooltip("How close the player has to come to pick an item up.")]
    public float pickupRadius = 1.8f;

    [Header("Enemies carrying an item (a golden mark over their head; kill them and it drops)")]
    [Tooltip("Chance (0-1) that an enemy carries an item when it appears, right after the last one that did.")]
    [Range(0f, 1f)] public float carrierChance = 0.05f;
    [Tooltip("...and that chance grows by this much for every minute that passes without one.")]
    public float carrierChancePerMinute = 0.05f;
    [Tooltip("An elite is this many times as likely to.")]
    public float eliteCarrierTimes = 3f;
    [Tooltip("No new carrier while this many are still alive.")]
    public int carriersAtOnce = 1;

    [Header("Chests (they appear in the level now and then; walk up to one to open it)")]
    [Tooltip("The chest's model. Empty: a plain golden box.")]
    public GameObject chestPrefab;
    [Tooltip("Every Chest Roll Every seconds a chest may appear: this is the chance (0-1) right after the last one...")]
    [Range(0f, 1f)] public float chestChance = 0.05f;
    [Tooltip("...growing by this much for every minute that passes without one.")]
    public float chestChancePerMinute = 0.1f;
    public float chestRollEvery = 10f;
    [Tooltip("A chest appears between these distances from the player, in metres.")]
    public Vector2 chestDistance = new Vector2(22f, 38f);
    public float chestOpenRadius = 2.6f;
    [Tooltip("No new chest while this many are still standing unopened.")]
    public int chestsAtOnce = 2;

    private float sinceCarrier, sinceChest, chestRoll;

    /// An enemy has just appeared: does it carry an item? (Called by the spawner for each one.)
    public bool RollCarrier(bool elite)
    {
        if (EndingSequence.Active || ItemCarrier.Alive >= Mathf.Max(1, carriersAtOnce)) return false;
        float chance = (carrierChance + carrierChancePerMinute * sinceCarrier / 60f) * (elite ? Mathf.Max(1f, eliteCarrierTimes) : 1f);
        if (Random.value >= chance) return false;
        sinceCarrier = 0f;
        return true;
    }

    /// 'count' different items, at random (fewer if there are fewer): what an item card offers.
    public Item[] Deal(int count)
    {
        var left = new List<Item>(items);
        var dealt = new List<Item>();
        while (dealt.Count < count && left.Count > 0)
        {
            // (rarer items come up less often: each has its tier's share of the draw)
            float total = 0f;
            foreach (Item each in left) total += WeightOf(each);
            float roll = Random.value * total;
            int i = 0;
            for (; i < left.Count - 1; i++)
            {
                roll -= WeightOf(left[i]);
                if (roll <= 0f) break;
            }
            dealt.Add(left[i]);
            left.RemoveAt(i);
        }
        return dealt.ToArray();
    }

    private void Update()
    {
        sinceCarrier += Time.deltaTime;
        sinceChest += Time.deltaTime;
        chestRoll -= Time.deltaTime;
        if (chestRoll > 0f) return;
        chestRoll = Mathf.Max(1f, chestRollEvery);

        if (EndingSequence.Active || ItemChest.Standing >= Mathf.Max(1, chestsAtOnce) || Player() == null) return;
        var story = StoryDirector.Instance;
        if (story != null && story.InCutscene) return;
        if (HandBoss.Instance != null || FindObjectOfType<VoidScene>() != null) return;   // (not in the void)
        var pollution = PollutionManager.Instance;
        if (pollution != null && pollution.BossActive) return;                              // (the player is shut in the arena)
        if (Random.value >= chestChance + chestChancePerMinute * sinceChest / 60f) return;

        // A free spot on the ground somewhere round the player.
        Transform p = Player().transform;
        float ground = PlayerMove.FeetY(p);
        for (int tries = 0; tries < 30; tries++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float distance = Random.Range(Mathf.Min(chestDistance.x, chestDistance.y), Mathf.Max(chestDistance.x, chestDistance.y));
            var spot = new Vector3(p.position.x + Mathf.Cos(angle) * distance, ground, p.position.z + Mathf.Sin(angle) * distance);
            if (Physics.CheckSphere(spot + Vector3.up * 1.2f, 1f, ~0, QueryTriggerInteraction.Ignore)) continue;   // something stands there
            if (!Physics.Raycast(spot + Vector3.up * 3f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore)) continue;   // no ground under it
            if (!WalkableGround.Reachable(spot, p.position, 1.2f)) continue;   // in a river, or where the player cannot walk to
            ItemChest.Create(spot, chestPrefab, chestOpenRadius);
            sinceChest = 0f;
            return;
        }
    }

    [System.Serializable]
    public class ItemPicture
    {
        [Tooltip("The item's name, as in the list (\"Fuel Bottle\").")]
        public string item;
        public Texture2D picture;
    }

    [Header("Pictures")]
    [Tooltip("Each item's picture: shown on the item lying on the ground and on the pause screen.")]
    public ItemPicture[] pictures;
    [Tooltip("How tall an item's picture is as it lies waiting to be picked up, in metres.")]
    public float pickupPictureSize = 1.7f;

    [Header("Fuel Bottle")]
    [Tooltip("The burning patch a bottle leaves, built for Fire Radius.")]
    public GameObject fireVfxPrefab;
    [Tooltip("The bottle while it flies (empty: a small sphere).")]
    public GameObject bottlePrefab;
    [Tooltip("The flying bottle's size, x the size it has in its prefab.")]
    public float bottleScale = 0.5f;

    private readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

    /// An item's picture (null when it has none). Its longer side is one unit long.
    public Sprite PictureOf(string itemName)
    {
        Sprite made;
        if (sprites.TryGetValue(itemName, out made)) return made;
        made = null;
        if (pictures != null)
            foreach (ItemPicture p in pictures)
                if (p != null && p.picture != null && p.item == itemName)
                {
                    Texture2D t = p.picture;
                    made = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f), Mathf.Max(t.width, t.height));
                    made.name = itemName;
                    break;
                }
        sprites[itemName] = made;
        return made;
    }

    private readonly List<Item> owned = new List<Item>();
    private Item[] items;
    private GameObject player;

    public Item[] AllItems => items;
    /// Each item the player has, once, in the order they first got it (Count says how many of it).
    public IReadOnlyList<Item> Owned => owned;
    /// Items stack, so there is always another to be had.
    public bool AllOwned => false;

    private readonly Dictionary<Item, int> counts = new Dictionary<Item, int>();
    /// How many of 'item' the player has.
    public int Count(Item item)
    {
        int n;
        return item != null && counts.TryGetValue(item, out n) ? n : 0;
    }

    private static PollutionChange P(PollutionType t, float a) => new PollutionChange(t, a);

    private void Awake()
    {
        Instance = this;
        items = new Item[]
        {
            new Item { name = "Vacuum Cleaner", description = "All damage +7%.", pollution = new[] { P(PollutionType.Air, 5) },
                       apply = () => { var st = Stats(); if (st != null) st.damageBonus += 0.07f; } },
            new Item { name = "Fuel Bottle", description = "Every 5 s, throws a fuel bottle at an enemy: the spot burns for 3 s, 20 damage a second. Each one more: 20% more often.",
                       pollution = new[] { P(PollutionType.Air, 2), P(PollutionType.Waste, 1) },
                       apply = () =>
                       {
                           var p = Player(); if (p == null) return;
                           var t = p.GetComponent<FuelBottleThrower>();
                           if (t != null) { t.interval *= 0.8f; return; }   // another of it: bottles 20% more often
                           t = p.AddComponent<FuelBottleThrower>(); t.fireVfxPrefab = fireVfxPrefab; t.bottlePrefab = bottlePrefab; t.bottleScale = bottleScale;
                       } },
            new Item { name = "Face Mask", description = "Pollution creeps up 5% slower.", pollution = new PollutionChange[0],
                       apply = () => { if (PollutionManager.Instance != null) PollutionManager.Instance.riseRateMultiplier *= 0.95f; } },
            new Item { name = "Antibiotics", description = "Damage taken -5%.", pollution = new PollutionChange[0],
                       apply = () => { var h = Health(); if (h != null) h.ApplyDamageReduction(0.05f); } },
            new Item { name = "Adrenaline", description = "Invincibility after a hit lasts 20% longer. Max HP -10.", pollution = new PollutionChange[0],
                       apply = () => { var h = Health(); if (h != null) { h.invincibleDuration *= 1.2f; h.ApplyMaxHpBonus(-10f); } } },
            new Item { name = "Energy Drink", description = "Heal 0.3% of max HP every second.", pollution = new PollutionChange[0],
                       apply = () => { var h = Health(); if (h != null) h.regenPercentPerSecond += 0.003f; } },
            new Item { name = "Sample Tube", description = "5% fewer enemies.", pollution = new[] { P(PollutionType.Air, 1), P(PollutionType.Water, 1), P(PollutionType.Waste, 1), P(PollutionType.Soil, 1) },
                       apply = () => { var sp = FindObjectOfType<EnemySpawner>(); if (sp != null) sp.spawnRateMultiplier *= 0.95f; } },
            new Item { name = "Glue Trap", description = "Enemies move 5% slower.", pollution = new[] { P(PollutionType.Soil, 1) },
                       apply = () => { var st = Stats(); if (st != null) st.enemySlow += 0.05f; } },
            new Item { name = "Eco Poster", description = "Gems give +20% XP.", pollution = new PollutionChange[0],
                       apply = () => { var xp = Player() != null ? Player().GetComponent<PlayerXP>() : null; if (xp != null) xp.gemXpMultiplier += 0.2f; } },

            new Item { name = "Disinfectant", description = "Enemies above 70% health take +15% damage.", pollution = new PollutionChange[0],
                       apply = () => { var st = Stats(); if (st != null) st.bonusVsFresh += 0.15f; } },
            new Item { name = "Trash Bag", description = "Max HP -5. Every hit deals 3 more damage.", pollution = new[] { P(PollutionType.Waste, 3) },
                       apply = () => { var h = Health(); if (h != null) h.ApplyMaxHpBonus(-5f); var st = Stats(); if (st != null) st.flatDamage += 3f; } },
            new Item { name = "Rusty Nail", description = "Critical chance +5%: a critical hit deals 1.5x damage.", pollution = new PollutionChange[0],
                       apply = () => { var st = Stats(); if (st != null) st.critChance += 0.05f; } },
            new Item { name = "Megaphone", description = "5% more enemies. All damage +10%.", pollution = new PollutionChange[0],
                       apply = () => { var sp = FindObjectOfType<EnemySpawner>(); if (sp != null) sp.spawnRateMultiplier *= 1.05f; var st = Stats(); if (st != null) st.damageBonus += 0.1f; } },
            new Item { name = "Petri Dish", description = "35% more gems appear.", pollution = new[] { P(PollutionType.Air, 1), P(PollutionType.Water, 1), P(PollutionType.Waste, 1), P(PollutionType.Soil, 1) },
                       apply = () => { var gems = FindObjectOfType<ExpCrystalSpawner>(); if (gems != null) gems.countMultiplier *= 1.35f; } },
            new Item { name = "Old Sneakers", description = "Move speed +5%.", pollution = new PollutionChange[0],
                       apply = () => { var move = Player() != null ? Player().GetComponent<PlayerMove>() : null; if (move != null) move.moveSpeed *= 1.05f; } },
            new Item { name = "Used Battery", description = "Skill cooldowns -5%.", pollution = new PollutionChange[0],
                       apply = () => { var st = Stats(); if (st != null) st.cooldownReduction += 0.05f; } },
            new Item { name = "Spray Can", description = "Skill areas +5%.", pollution = new PollutionChange[0],
                       apply = () => { var st = Stats(); if (st != null) st.areaMultiplier += 0.05f; } },
            new Item { name = "Withered Flower", description = "Experience gained +10%. All damage -1%.", pollution = new[] { P(PollutionType.Soil, 3) },
                       apply = () => { var xp = Player() != null ? Player().GetComponent<PlayerXP>() : null; if (xp != null) xp.xpGainMultiplier += 0.1f; var st = Stats(); if (st != null) st.damageBonus -= 0.01f; } },
            new Item { name = "Cactus", description = "Damage taken +5%.", pollution = new[] { P(PollutionType.Water, -4), P(PollutionType.Soil, -4) },
                       apply = () => { var h = Health(); if (h != null) h.ApplyDamageReduction(-0.05f); } },
            new Item { name = "Banana Peel", description = "Dodge chance +5%.", pollution = new PollutionChange[0],
                       apply = () => { var st = Stats(); if (st != null) st.dodgeChance += 0.05f; } },
            new Item { name = "Mok's Rotten Egg", description = "10% more enemies, and they deal +10% damage. Experience gained +50%.", pollution = new PollutionChange[0],
                       apply = () =>
                       {
                           var sp = FindObjectOfType<EnemySpawner>();
                           if (sp != null) { sp.spawnRateMultiplier *= 1.1f; sp.enemyDamageMultiplier *= 1.1f; }
                           var xp = Player() != null ? Player().GetComponent<PlayerXP>() : null;
                           if (xp != null) xp.xpGainMultiplier += 0.5f;
                       } },

            new Item { name = "Tissue", description = "All damage +3%. Every other Tissue you hold makes each of them worth 1% more.", pollution = new[] { P(PollutionType.Waste, 2) },
                       // n of them are each worth 3% + 1% for each of the others: n x (n + 2)% together, so the n-th adds (2n + 1)%.
                       apply = () => { var st = Stats(); if (st != null) st.damageBonus += 0.01f * (2 * Mathf.Max(1, CountOf("Tissue")) + 1); } },
            new Item { name = "Expired Perfume", description = "5% fewer enemies. Damage taken +2%.", pollution = new[] { P(PollutionType.Water, 2) },
                       apply = () => { var sp = FindObjectOfType<EnemySpawner>(); if (sp != null) sp.spawnRateMultiplier *= 0.95f; var h = Health(); if (h != null) h.ApplyDamageReduction(-0.02f); } },
            new Item { name = "Wine Glass", description = "Experience gained +15%. Damage taken +3%.", pollution = new PollutionChange[0],
                       apply = () => { var xp = Player() != null ? Player().GetComponent<PlayerXP>() : null; if (xp != null) xp.xpGainMultiplier += 0.15f; var h = Health(); if (h != null) h.ApplyDamageReduction(-0.03f); } },
            new Item { name = "Spring", description = "Move speed +20%. Every 30 s it loses 2%, down to +8%.", pollution = new[] { P(PollutionType.Waste, 1) },
                       apply = () => { var fx = ItemEffects.For(Player()); if (fx != null) fx.AddSpring(); } },
            new Item { name = "Small Hammer", description = "Critical hits deal +5% more (x1.5 becomes x1.55).", pollution = new PollutionChange[0],
                       apply = () => { var st = Stats(); if (st != null) st.critMultiplier += 0.05f; } },
            new Item { name = "Sledgehammer", description = "Critical chance +7%, critical hits deal +10% more. Move speed -8%, skill cooldowns +5%.", pollution = new PollutionChange[0],
                       apply = () =>
                       {
                           var st = Stats();
                           if (st != null) { st.critChance += 0.07f; st.critMultiplier += 0.1f; st.cooldownReduction -= 0.05f; }
                           var move = Player() != null ? Player().GetComponent<PlayerMove>() : null;
                           if (move != null) move.moveSpeed *= 0.92f;
                       } },
            new Item { name = "Power Bank", description = "Skill cooldowns -8%.", pollution = new[] { P(PollutionType.Soil, 2), P(PollutionType.Waste, 2) },
                       apply = () => { var st = Stats(); if (st != null) st.cooldownReduction += 0.08f; } },
            new Item { name = "Deodorant", description = "5% fewer enemies. Every hit deals 2 less damage.", pollution = new[] { P(PollutionType.Air, -3) },
                       apply = () => { var sp = FindObjectOfType<EnemySpawner>(); if (sp != null) sp.spawnRateMultiplier *= 0.95f; var st = Stats(); if (st != null) st.flatDamage -= 2f; } },
            new Item { name = "Mercury", description = "Skill areas +8%.", pollution = new[] { P(PollutionType.Water, 3), P(PollutionType.Soil, 1) },
                       apply = () => { var st = Stats(); if (st != null) st.areaMultiplier += 0.08f; } },
            new Item { name = "Thermometer", description = "While the four pollution meters add up to more than 200: all damage +7%. Otherwise: damage taken -5%.", pollution = new PollutionChange[0],
                       apply = () => { var fx = ItemEffects.For(Player()); if (fx != null) fx.AddThermometer(); } },
        };

        // The rarer ones (every other is common).
        Rank(Tier.Rare, "Sledgehammer", "Disinfectant", "Wine Glass");
        Rank(Tier.Top, "Spring", "Tissue", "Thermometer");
        Rank(Tier.Developer, "Mok's Rotten Egg");

        // What each one says of itself on a card: gains (cyan) and losses (red), a line each.
        Say("Vacuum Cleaner", new[] { "All damage +7%" }, new string[0]);
        Say("Fuel Bottle", new[] { "Every 5 s a fuel bottle is thrown", "It burns 3 s for 20 damage a second", "Each one more: 20% more often" }, new string[0]);
        Say("Face Mask", new[] { "Pollution rises 5% slower" }, new string[0]);
        Say("Antibiotics", new[] { "Damage taken -5%" }, new string[0]);
        Say("Adrenaline", new[] { "Invincibility after a hit +20%" }, new[] { "Max HP -10" });
        Say("Energy Drink", new[] { "Heal 0.3% of max HP a second" }, new string[0]);
        Say("Sample Tube", new[] { "Enemies -5%" }, new string[0]);
        Say("Glue Trap", new[] { "Enemies move 5% slower" }, new string[0]);
        Say("Eco Poster", new[] { "Gems give +20% experience" }, new string[0]);
        Say("Disinfectant", new[] { "+15% damage to enemies above 70% health" }, new string[0]);
        Say("Trash Bag", new[] { "Every hit deals +3 damage" }, new[] { "Max HP -5" });
        Say("Rusty Nail", new[] { "Critical chance +5%" }, new string[0]);
        Say("Megaphone", new[] { "All damage +10%" }, new[] { "Enemies +5%" });
        Say("Petri Dish", new[] { "Gems +35%" }, new string[0]);
        Say("Old Sneakers", new[] { "Move speed +5%" }, new string[0]);
        Say("Used Battery", new[] { "Skill cooldowns -5%" }, new string[0]);
        Say("Spray Can", new[] { "Skill areas +5%" }, new string[0]);
        Say("Withered Flower", new[] { "Experience +10%" }, new[] { "All damage -1%" });
        Say("Cactus", new string[0], new[] { "Damage taken +5%" });
        Say("Banana Peel", new[] { "Dodge chance +5%" }, new string[0]);
        Say("Mok's Rotten Egg", new[] { "Experience +50%" }, new[] { "Enemies +10%", "Enemy damage +10%" });
        Say("Tissue", new[] { "All damage +3%", "+1% more for every other Tissue held" }, new string[0]);
        Say("Expired Perfume", new[] { "Enemies -5%" }, new[] { "Damage taken +2%" });
        Say("Wine Glass", new[] { "Experience +15%" }, new[] { "Damage taken +3%" });
        Say("Spring", new[] { "Move speed +20%" }, new[] { "Loses 2% every 30 s, down to +8%" });
        Say("Small Hammer", new[] { "Critical damage +5%" }, new string[0]);
        Say("Sledgehammer", new[] { "Critical chance +7%", "Critical damage +10%" }, new[] { "Move speed -8%", "Skill cooldowns +5%" });
        Say("Power Bank", new[] { "Skill cooldowns -8%" }, new string[0]);
        Say("Deodorant", new[] { "Enemies -5%" }, new[] { "Every hit deals -2 damage" });
        Say("Mercury", new[] { "Skill areas +8%" }, new string[0]);
        Say("Thermometer", new[] { "Pollution total above 200: all damage +7%", "Otherwise: damage taken -5%" }, new string[0]);
    }

    private void Rank(Tier tier, params string[] itemNames)
    {
        foreach (string itemName in itemNames)
        {
            bool found = false;
            foreach (Item i in items) if (i.name == itemName) { i.tier = tier; found = true; }
            if (!found) Debug.LogWarning("ItemSystem: no item called '" + itemName + "' to rank.");
        }
    }

    private void Say(string itemName, string[] gains, string[] losses)
    {
        foreach (Item i in items)
        {
            if (i.name != itemName) continue;
            i.gains = gains;
            i.losses = losses;
            var all = new List<string>(gains);
            all.AddRange(losses);
            i.description = string.Join(". ", all.ToArray()) + ".";
            return;
        }
        Debug.LogWarning("ItemSystem: no item called '" + itemName + "' to describe.");
    }

    [Tooltip("An item-carrying enemy leaves a chest where it falls (off: the plain pickup, as a boss leaves).")]
    public bool carriersLeaveChests = true;

    /// The item-carrying enemy fell at 'at': what it carried is left there (a chest to open, like any other).
    public void DropFromCarrier(Vector3 at)
    {
        // (one that flew may have fallen over a river, or over a roof: what it leaves lands on the nearest ground the player can walk to)
        if (Player() != null) at = WalkableGround.Nearest(at, Player().transform.position);
        if (!carriersLeaveChests) { DropAt(at, true); return; }
        if (Player() != null) at.y = PlayerMove.FeetY(Player().transform);   // on the floor, even under one that flew
        ItemChest.Create(at, chestPrefab, chestOpenRadius, false);
    }

    /// Levels without one of their own still get items (a plain golden box,
    /// no glow; the Fuel Bottle's fire an orange disc). Called by SystemsBootstrap.
    public static void EnsureExists()
    {
        if (Instance != null || FindObjectOfType<ItemSystem>() != null) return;
        new GameObject("ItemSystem").AddComponent<ItemSystem>();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private GameObject Player()
    {
        if (player == null) player = GameObject.FindGameObjectWithTag("Player");
        return player;
    }
    private PlayerStats Stats() => PlayerStats.For(Player());
    private PlayerHealth Health() => Player() != null ? Player().GetComponent<PlayerHealth>() : null;

    public bool Has(string itemName) => owned.Exists(i => i.name == itemName);

    /// How many of the item called 'itemName' the player has (while one is being granted, that one is counted).
    public int CountOf(string itemName)
    {
        foreach (Item i in items) if (i.name == itemName) return Count(i);
        return 0;
    }

    [Tooltip("How many times, on each item card, the player may turn the item down for another one (R on the card).")]
    public int itemSwaps = 1;

    /// Any item other than 'not', at random - owned already or not: items stack. (Null only if there is no other.)
    public Item AnotherUnowned(Item not)
    {
        var left = new List<Item>();
        foreach (var i in items) if (i != not) left.Add(i);
        return left.Count > 0 ? left[Random.Range(0, left.Count)] : null;
    }

    /// Any item, at random - owned already or not: items stack.
    public Item RandomUnowned()
    {
        return items != null && items.Length > 0 ? items[Random.Range(0, items.Length)] : null;
    }

    /// The player gets 'item': its effect and its pollution, again each time they get another of it (the effects
    /// add up). (What it is, is shown by ItemRewardCard.)
    public void Grant(Item item)
    {
        if (item == null) return;
        if (!owned.Contains(item)) owned.Add(item);
        counts[item] = Count(item) + 1;
        item.apply?.Invoke();
        var pollution = PollutionManager.Instance;
        if (pollution != null) pollution.Apply(item.pollution);
    }

    // ---- testing (while playing: right-click the component's title in the Inspector) ----

    [ContextMenu("Test: give Fuel Bottle")]
    private void TestGiveFuelBottle()
    {
        foreach (Item i in items) if (i.name == "Fuel Bottle") Grant(i);
    }

    [ContextMenu("Test: give every item")]
    private void TestGiveAll()
    {
        foreach (Item i in items) Grant(i);
    }

    [ContextMenu("Test: drop an item by the player")]
    private void TestDrop()
    {
        if (Player() != null) DropAt(Player().transform.position + Vector3.forward * 4f, true);
    }

    /// An elite fell at 'at': maybe an item. A boss: always (while any are left).
    public void DropAt(Vector3 at, bool always)
    {
        if (AllOwned) return;
        if (!always && Random.value >= eliteDropChance) return;
        if (Player() != null) at.y = PlayerMove.FeetY(Player().transform); // on the floor, even under a flying boss
        // (which item it is, is chosen from three when it is picked up: it lies there as the plain pickup)
        ItemPickup.Create(at, pickupPrefab, pickupGlowVfx, pickupRadius, null, pickupPictureSize);
    }
}
