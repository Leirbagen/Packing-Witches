using Fusion;
using UnityEngine;

[DefaultExecutionOrder(1000)]
public class CameraController : NetworkBehaviour
{
    public Transform playerBody;

    public override void Spawned()
    {
        if (HasInputAuthority)
        {
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
        }
    }

    public override void Render()
    {
        ApplyCameraLook();
    }

    private void LateUpdate()
    {
        ApplyCameraLook();
    }

    private void ApplyCameraLook()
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

        if (playerBody != null)
        {
            playerBody.rotation = Quaternion.Euler(0f, look.x, 0f);
        }

        transform.localRotation = Quaternion.Euler(look.y, 0f, 0f);
    }
}