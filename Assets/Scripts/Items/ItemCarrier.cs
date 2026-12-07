using UnityEngine;

/// An enemy that is carrying an item: a golden mark turns over its head, gold points of light rise from it, and a
/// golden line is drawn round it - and when it is killed the item is left where it fell. (ItemSystem decides which
/// enemies carry one.)
public class ItemCarrier : MonoBehaviour
{
    public static int Alive { get; private set; }

    private static readonly Color Gold = new Color(1f, 0.82f, 0.3f);

    private EnemyChase chase;
    private Transform mark;
    private Material markLook;
    private float age, owed, headHeight;
    private bool dropped;

    public static ItemCarrier Mark(EnemyChase enemy)
    {
        if (enemy == null || enemy.GetComponent<ItemCarrier>() != null) return null;
        var carrier = enemy.gameObject.AddComponent<ItemCarrier>();
        carrier.chase = enemy;
        enemy.onKilled += carrier.Drop;
        return carrier;
    }

    private void OnEnable() { Alive++; }
    private void OnDisable() { Alive = Mathf.Max(0, Alive - 1); }

    private void Start()
    {
        headHeight = (chase != null ? chase.bodyRadius * 2f : 1.6f) + 1.3f;

        // The mark: a golden diamond, lit by nothing but itself, turning over the head. Its own object (not a
        // child): it keeps its size and stands upright whatever the enemy's size and lean.
        GameObject diamond = Primitives.Create(PrimitiveType.Cube);
        diamond.name = "ItemMark";
        Destroy(diamond.GetComponent<Collider>());
        diamond.transform.localScale = Vector3.one * 0.55f;
        var rend = diamond.GetComponent<Renderer>();
        Material plain = Resources.Load<Material>("LoadingUnlit");
        if (plain != null)
        {
            markLook = new Material(plain) { name = "ItemMark" };
            markLook.SetTexture("_BaseMap", null);
            markLook.SetColor("_BaseColor", Gold);
            markLook.renderQueue = BossFx.OverAmbience;
            rend.sharedMaterial = markLook;
        }
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        mark = diamond.transform;

        OutlineHull.Add(gameObject, Gold * 1.4f, 0.0035f);
    }

    private void LateUpdate()
    {
        age += Time.deltaTime;
        Vector3 over = transform.position + Vector3.up * (headHeight + Mathf.Sin(age * 3f) * 0.18f);
        if (mark != null)
        {
            mark.position = over;
            // (standing on a corner, turning)
            mark.rotation = Quaternion.Euler(0f, age * 140f, 0f) * Quaternion.Euler(54.7f, 0f, 45f);
        }

        owed += 7f * Time.deltaTime;
        while (owed >= 1f)
        {
            owed -= 1f;
            Twinkles.Emit(over + Random.insideUnitSphere * 0.5f, Vector3.up * Random.Range(0.5f, 1.6f) + Random.insideUnitSphere * 0.4f,
                          Random.Range(0.3f, 0.6f), Random.Range(0.5f, 0.9f), Color.Lerp(Gold, Color.white, Random.value * 0.5f));
        }
    }

    private void Drop()
    {
        if (dropped) return;
        dropped = true;
        if (ItemSystem.Instance != null) ItemSystem.Instance.DropFromCarrier(transform.position);
    }

    private void OnDestroy()
    {
        if (mark != null) Destroy(mark.gameObject);
        if (markLook != null) Destroy(markLook);
    }
}
