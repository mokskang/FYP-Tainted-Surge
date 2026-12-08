using UnityEngine;

/// A chest standing in the level (ItemSystem puts them there, now and then): a beam of gold light stands over it
/// so that it is seen from far off, and an arrow at the screen's edge shows the way to it (ChestPointer). Walk up
/// to it and it opens - three items to choose from.
public class ItemChest : MonoBehaviour
{
    public static int Standing { get; private set; }
    /// Every chest standing in the level now (ChestPointer shows the way to the nearest).
    public static readonly System.Collections.Generic.List<ItemChest> All = new System.Collections.Generic.List<ItemChest>();

    public float openRadius = 2.6f;
    public float beamHeight = 14f;

    private static readonly Color Gold = new Color(1f, 0.82f, 0.3f);

    private Transform player;
    private Material beamLook, boxLook;
    private float age, owed;

    /// 'counted' false: it is not one of the chests the level puts out by itself (an enemy left it), and does not
    /// hold the next of those back.
    public static ItemChest Create(Vector3 at, GameObject modelPrefab, float openRadius, bool counted = true)
    {
        var go = new GameObject("ItemChest");
        go.transform.position = at;
        go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        var chest = go.AddComponent<ItemChest>();
        chest.openRadius = openRadius;
        chest.counted = counted;
        if (counted) Standing++;
        ChestPointer.EnsureExists();

        if (modelPrefab != null)
        {
            // The model: at its own size and turn, standing here.
            // (wherever the prefab happened to be standing when it was made is not kept: it stands on this spot,
            //  its lowest point on the ground, whatever its own pivot is)
            GameObject model = Instantiate(modelPrefab, go.transform);
            model.transform.localPosition = Vector3.zero;
            foreach (Collider c in model.GetComponentsInChildren<Collider>()) c.enabled = false;   // (nothing bumps into it)
            bool any = false;
            var bounds = new Bounds(at, Vector3.zero);
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
            {
                if (!any) bounds = r.bounds; else bounds.Encapsulate(r.bounds);
                any = true;
            }
            if (any) model.transform.position += new Vector3(at.x - bounds.center.x, at.y - bounds.min.y, at.z - bounds.center.z);
        }
        else
        {
            // Until there is a model: a plain golden box.
            GameObject box = Primitives.Create(PrimitiveType.Cube);
            box.name = "Box";
            Destroy(box.GetComponent<Collider>());
            box.transform.SetParent(go.transform, false);
            box.transform.localPosition = Vector3.up * 0.5f;
            box.transform.localScale = new Vector3(1.3f, 1f, 0.9f);
            Material plain = Resources.Load<Material>("LoadingUnlit");
            if (plain != null)
            {
                chest.boxLook = new Material(plain) { name = "ItemChest" };
                chest.boxLook.SetTexture("_BaseMap", null);
                chest.boxLook.SetColor("_BaseColor", Gold * 0.85f);
                box.GetComponent<Renderer>().sharedMaterial = chest.boxLook;
            }
        }

        // The beam over it.
        Material glow = Resources.Load<Material>("ShardTrail");
        if (glow != null)
        {
            var beam = new GameObject("Beam").AddComponent<LineRenderer>();
            beam.transform.SetParent(go.transform, false);
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.SetPosition(0, at + Vector3.up * 0.3f);
            beam.SetPosition(1, at + Vector3.up * chest.beamHeight);
            beam.alignment = LineAlignment.View;
            beam.startWidth = 0.9f;
            beam.endWidth = 0.15f;
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.receiveShadows = false;
            chest.beamLook = new Material(glow);
            beam.sharedMaterial = chest.beamLook;
        }
        return chest;
    }

    private bool counted;
    private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    private void OnDisable() { All.Remove(this); if (counted) Standing = Mathf.Max(0, Standing - 1); }

    private void Update()
    {
        age += Time.deltaTime;
        if (beamLook != null)
        {
            Color c = Gold * (0.35f + 0.12f * Mathf.Sin(age * 3f));
            c.a = 1f;
            beamLook.SetColor("_Color", c);
        }
        owed += 5f * Time.deltaTime;
        while (owed >= 1f)
        {
            owed -= 1f;
            Twinkles.Emit(transform.position + new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.4f, 1.6f), Random.Range(-0.8f, 0.8f)),
                          Vector3.up * Random.Range(0.6f, 1.8f), Random.Range(0.3f, 0.6f), Random.Range(0.6f, 1.1f), Color.Lerp(Gold, Color.white, Random.value * 0.5f));
        }

        if (player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            player = p.transform;
        }
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        if (d.magnitude > openRadius) return;

        // Opened.
        for (int i = 0; i < 30; i++)
            Twinkles.Emit(transform.position + Vector3.up * 0.8f, Random.onUnitSphere * Random.Range(2f, 7f) + Vector3.up * 2f,
                          Random.Range(0.4f, 0.9f), Random.Range(0.5f, 1f), Color.Lerp(Gold, Color.white, Random.value * 0.5f));
        ItemRewardCard.Show(null, "Chest opened");
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (beamLook != null) Destroy(beamLook);
        if (boxLook != null) Destroy(boxLook);
    }
}
