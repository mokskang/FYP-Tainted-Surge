using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Transform target;

    private Vector3 offset;

    private void Start()
    {
        if (target != null) offset = transform.position - target.position;
    }

    // LateUpdate runs after Update, so the camera reads the player's
    // position for this frame only after PlayerMove has already moved it.
    private void LateUpdate()
    {
        if (target == null) return;
        transform.position = target.position + offset;
    }
}
