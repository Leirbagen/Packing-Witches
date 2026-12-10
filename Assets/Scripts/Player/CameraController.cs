using UnityEngine;

[DefaultExecutionOrder(1000)]
public class CameraController : MonoBehaviour
{
    private Transform playerBody;
    private Transform cameraAnchor;

    public void SetTarget(Transform body, Transform anchor)
    {
        playerBody = body;
        cameraAnchor = anchor;

        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    private void LateUpdate()
    {
        if (playerBody == null || cameraAnchor == null || BasicSpawner.Instance == null)
        {
            return;
        }

        Vector2 look = BasicSpawner.Instance.CurrentCameraLook;
        Quaternion yawOnly = Quaternion.Euler(0f, look.x, 0f);

        transform.position = playerBody.position + (yawOnly * cameraAnchor.localPosition);
        transform.rotation = Quaternion.Euler(look.y, look.x, 0f);
    }
}