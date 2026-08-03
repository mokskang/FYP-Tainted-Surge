using UnityEngine;

public class EnemyChase : MonoBehaviour
{
    public float moveSpeed = 3f;

    private Transform target;

    private void Start()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) target = player.transform;
    }

    private void Update()
    {
        if (target == null) return;

        Vector3 toTarget = target.position - transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.0001f) return;

        transform.position += toTarget.normalized * moveSpeed * Time.deltaTime;
    }
}
