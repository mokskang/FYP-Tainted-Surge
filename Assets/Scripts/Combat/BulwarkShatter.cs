using UnityEngine;

/// The Tainted Bulwark breaking: the ball flares and swells as it goes, and its skin flies apart in glowing
/// pieces that tumble, fall and shrink away, among a burst of twinkling points.
public class BulwarkShatter : MonoBehaviour
{
    private const int Pieces = 46;
    private const float FlashSeconds = 0.4f, PieceSeconds = 1f, Gravity = 13f;

    private Transform flash;
    private Material flashLook, pieceLook;
    private float radius, age;
    private readonly Transform[] pieces = new Transform[Pieces];
    private readonly Vector3[] speeds = new Vector3[Pieces];
    private readonly Vector3[] spins = new Vector3[Pieces];
    private readonly float[] sizes = new float[Pieces];
    private readonly float[] lives = new float[Pieces];

    public static void Spawn(Vector3 centre, float radius, Color colour)
    {
        var go = new GameObject("BulwarkShatter");
        go.transform.position = centre;
        var shatter = go.AddComponent<BulwarkShatter>();
        shatter.radius = radius;
        shatter.Build(colour);
        AudioManager.Play("ShieldBlock", 1f, 0.05f);
        AudioManager.Play("EnergyBurst", 0.6f, 0.1f);
    }

    private void Build(Color colour)
    {
        // The ball itself, for a moment: all alight and swelling.
        Material shield = Resources.Load<Material>("EnergyShield");
        if (shield != null)
        {
            GameObject ball = Primitives.Create(PrimitiveType.Sphere);
            ball.name = "Flash";
            Destroy(ball.GetComponent<Collider>());
            ball.transform.SetParent(transform, false);
            ball.transform.localScale = Vector3.one * (radius * 2f);
            flashLook = new Material(shield);
            flashLook.SetColor("_Color", colour);
            flashLook.SetFloat("_Hit", 1f);
            flashLook.SetFloat("_Charges", 0f);
            var rend = ball.GetComponent<Renderer>();
            rend.sharedMaterial = flashLook;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            flash = ball.transform;
        }

        // Its skin in pieces: flat glowing plates thrown outward from where they were on the ball.
        Material glow = Resources.Load<Material>("ShardTrail");
        if (glow != null)
        {
            pieceLook = new Material(glow);
            Color c = colour * 0.9f; c.a = 1f;
            pieceLook.SetColor("_Color", c);
        }
        Color pale = Color.Lerp(colour, Color.white, 0.5f);
        for (int i = 0; i < Pieces; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            if (dir.y < -0.25f) dir.y = -dir.y;   // (little of it is under the ground)
            Vector3 at = transform.position + dir * radius;

            if (pieceLook != null)
            {
                GameObject plate = Primitives.Create(PrimitiveType.Quad);
                plate.name = "Piece";
                Destroy(plate.GetComponent<Collider>());
                plate.transform.SetParent(transform, true);
                plate.transform.position = at;
                plate.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                sizes[i] = radius * Random.Range(0.1f, 0.22f);
                plate.transform.localScale = Vector3.one * sizes[i];
                var rend = plate.GetComponent<Renderer>();
                rend.sharedMaterial = pieceLook;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
                pieces[i] = plate.transform;
            }
            speeds[i] = dir * Random.Range(5f, 13f) + Vector3.up * Random.Range(1f, 5f);
            spins[i] = Random.insideUnitSphere * 540f;
            lives[i] = Random.Range(0.55f, PieceSeconds);

            for (int k = 0; k < 2; k++)
                Twinkles.Emit(at, dir * Random.Range(3f, 11f) + Vector3.up * Random.Range(0f, 3f),
                              Random.Range(0.5f, 1.2f), Random.Range(0.4f, 0.9f), Color.Lerp(colour, pale, Random.value));
        }
    }

    private void Update()
    {
        age += Time.deltaTime;

        if (flash != null)
        {
            float u = Mathf.Clamp01(age / FlashSeconds);
            flash.localScale = Vector3.one * (radius * 2f * Mathf.Lerp(1f, 1.28f, u));
            if (flashLook != null) { flashLook.SetFloat("_Alpha", 1f - u * u); flashLook.SetFloat("_Hit", 1f - u); }
            if (u >= 1f) { Destroy(flash.gameObject); flash = null; }
        }

        for (int i = 0; i < Pieces; i++)
        {
            Transform p = pieces[i];
            if (p == null) continue;
            float u = age / lives[i];
            if (u >= 1f) { Destroy(p.gameObject); pieces[i] = null; continue; }
            speeds[i] += Vector3.down * Gravity * Time.deltaTime;
            p.position += speeds[i] * Time.deltaTime;
            p.Rotate(spins[i] * Time.deltaTime, Space.Self);
            p.localScale = Vector3.one * (sizes[i] * (1f - u * u));
        }

        if (age >= PieceSeconds + 0.1f) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (flashLook != null) Destroy(flashLook);
        if (pieceLook != null) Destroy(pieceLook);
    }
}
