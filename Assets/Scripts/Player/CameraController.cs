using UnityEngine;

[DefaultExecutionOrder(1000)]
public class CameraController : MonoBehaviour
{
    [SerializeField] private float positionSmoothSpeed = 35f;
    [SerializeField] private float teleportSnapDistance = 2f;

    private Transform playerBody;
    private Transform cameraAnchor;
    private Vector3 smoothedBodyPosition;
    private bool hasTarget;

    public void SetTarget(Transform body, Transform anchor)
    {
        playerBody = body;
        cameraAnchor = anchor;

        if (playerBody != null)
        {
            smoothedBodyPosition = playerBody.position;
            hasTarget = true;
        }

        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    private void LateUpdate()
    {
        if (!hasTarget || playerBody == null || cameraAnchor == null || BasicSpawner.Instance == null)
        {
            return;
        }

        Vector2 look = BasicSpawner.Instance.CurrentCameraLook;
        Quaternion yawOnly = Quaternion.Euler(0f, look.x, 0f);

        float distance = Vector3.Distance(smoothedBodyPosition, playerBody.position);
        if (distance > teleportSnapDistance)
        {
            smoothedBodyPosition = playerBody.position;
        }
        else
        {
            float blend = 1f - Mathf.Exp(-positionSmoothSpeed * Time.deltaTime);
            smoothedBodyPosition = Vector3.Lerp(smoothedBodyPosition, playerBody.position, blend);
        }

        transform.position = smoothedBodyPosition + (yawOnly * cameraAnchor.localPosition);
        transform.rotation = Quaternion.Euler(look.y, look.x, 0f);
    }
}