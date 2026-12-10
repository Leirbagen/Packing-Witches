using Fusion;
using UnityEngine;

public class CameraController : NetworkBehaviour
{
    public Transform playerBody;
    private Vector3 initialLocalOffset;

    private void Awake()
    {
        initialLocalOffset = transform.localPosition;
    }

    public override void Spawned()
    {
        if (HasInputAuthority)
        {
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
        }
    }

    private void LateUpdate()
    {
        if (Object == null || !Object.IsValid || !HasInputAuthority)
        {
            return;
        }

        if (BasicSpawner.Instance == null)
        {
            return;
        }

        Vector2 look = BasicSpawner.Instance.CurrentCameraLook;
        transform.rotation = Quaternion.Euler(look.y, look.x, 0f);

        if (playerBody != null)
        {
            Quaternion yawOnly = Quaternion.Euler(0f, look.x, 0f);
            transform.position = playerBody.position + (yawOnly * initialLocalOffset);
        }
    }
}