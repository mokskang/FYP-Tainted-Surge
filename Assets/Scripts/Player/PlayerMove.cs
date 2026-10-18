using UnityEngine;

public class PlayerMove : MonoBehaviour
{
    public float moveSpeed = 5f;

    private void Update()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        // "Up" and "right" on the screen, laid flat on the ground. They
        // follow the camera, which can be turned with Q / E (CameraFollow),
        // so W always walks toward the top of the screen.
        Camera cam = Camera.main;
        Vector3 right = cam != null ? Flat(cam.transform.right) : Vector3.right;
        Vector3 forward = cam != null ? Flat(cam.transform.forward) : Vector3.forward;

        Vector3 move = (right * h + forward * v).normalized;
        transform.position += move * moveSpeed * Time.deltaTime;
    }

    private static Vector3 Flat(Vector3 direction)
    {
        direction.y = 0f;
        return direction.normalized;
    }
}
