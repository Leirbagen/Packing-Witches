using Fusion;
using UnityEngine;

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

        if (playerBody != null)
        {
            playerBody.rotation = Quaternion.Euler(0f, look.x, 0f);
        }

        transform.localRotation = Quaternion.Euler(look.y, 0f, 0f);
    }
}