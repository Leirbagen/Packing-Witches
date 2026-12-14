using Fusion;
using UnityEngine;

public class BoxLid : NetworkBehaviour
{
    public GameObject[] lids;
    public GameObject[] walls;
    public Transform tapeLine;
    public GameObject tapeStrip;
    public float tapeLength = 0.9f;
    [Networked, OnChangedRender(nameof(OnCloseChanged))]
    public NetworkBool IsClosed {get; set;}
    [Networked, OnChangedRender(nameof(OnSealChanged))]
    public NetworkBool IsSealed {get; set;}
    private Vector3 stripBaseScale;

    public override void Spawned()
    {
        stripBaseScale = tapeStrip.transform.localScale;
        ApplyClosed();
        ApplySealed();
    }

    private void OnCloseChanged()
    {
        ApplyClosed();
    }

    private void OnSealChanged()
    {
        ApplySealed();
    }

    private void ApplyClosed()
    {
        foreach (GameObject lid in lids)
        {
            if (lid != null)
            {
                lid.SetActive(IsClosed);
            }
        }
    }

    private void ApplySealed()
    {
        if(IsSealed)
        {
            SetLocalTapeProgress(1f);
        }
    }

    public void SetLocalTapeProgress(float fraction)
    {
        if(tapeStrip == null)
        {
            return;
        }
        if(stripBaseScale == Vector3.zero)
        {
            stripBaseScale = tapeStrip.transform.localScale;
        }
        tapeStrip.SetActive(fraction > 0f);
        Vector3 scale = stripBaseScale;
        scale.x = tapeLength * fraction;
        tapeStrip.transform.localScale = scale;

        Vector3 pos = tapeStrip.transform.localPosition;
        pos.x = -tapeLength * 0.5f + scale.x * 0.5f;
        tapeStrip.transform.localPosition = pos;
    }

    public void RequestClose()
    {
        RPC_Close();
    }

    public void RequestSeal()
    {
        RPC_Seal();
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_Close()
    {
        if(IsClosed)
        {
            return;
        }
        BoxContainer box = GetComponent<BoxContainer>();
        box.RefreshContents();
        IsClosed = true;
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_Seal()
    {
        if(IsClosed)
        {
            IsSealed = true;
        }
    }

    public void RequestRotateY(float degrees)
    {
        RPC_RotateY(degrees);
    }


    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_RotateY(float degrees)
    {
        if (IsSealed)
        {
            Debug.Log("Box sealed, can't rotate");
            return;
        }
        float currentYaw = transform.eulerAngles.y;
        float targetYaw = Mathf.Round((currentYaw + degrees) / 90f) * 90f;
        Quaternion targetRotation = Quaternion.Euler(0f, targetYaw, 0f);
        BoxContainer box = GetComponent<BoxContainer>();
        if (box != null && box.IsPlacedOnTable)
        {
            box.UpdateTableRotation(targetRotation);
        }
        else if (TryGetComponent(out Rigidbody rb))
        {
            rb.rotation = targetRotation;
        }
        else
        {
            transform.rotation = targetRotation;
        }
        if (TryGetComponent(out NetworkTransform networkTransform))
        {
            networkTransform.Teleport(transform.position, targetRotation);
        }
        Debug.Log("Rotated" + targetYaw);
    }


    public void RequestOpen()
    {
        RPC_Open();
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_Open()
    {
        if (IsClosed && !IsSealed)
        {
            IsClosed = false;
        }
    }

    public void UpdateWallVisibility(Camera cam)
    {
        if (cam == null || walls == null || walls.Length == 0)
        {
            ShowAllWalls();
            return;
        }
        Vector3 center = transform.position;
        Vector3 toCamera = cam.transform.position - center;
        toCamera.y = 0f;
        if (toCamera.sqrMagnitude < 0.0001f)
        {
            ShowAllWalls();
            return;
        }
        toCamera.Normalize();
        Vector3 cameraRight = cam.transform.right;
        cameraRight.y = 0f;
        cameraRight.Normalize();
        int frontIndex = -1;
        float bestFrontDot = -Mathf.Infinity;
        for (int i = 0; i < walls.Length; i++)
        {
            if (walls[i] == null)
            {
                continue;
            }
            Vector3 direction = walls[i].transform.position - center;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
            {
                continue;
            }
            direction.Normalize();
            float dot = Vector3.Dot(direction, toCamera);
            if (dot > bestFrontDot)
            {
                bestFrontDot = dot;
                frontIndex = i;
            }
        }
        int rightIndex = -1;
        float bestRightDot = -Mathf.Infinity;
        for (int i = 0; i < walls.Length; i++)
        {
            if (walls[i] == null || i == frontIndex)
            {
                continue;
            }
            Vector3 direction = walls[i].transform.position - center;
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.0001f)
            {
                continue;
            }
            direction.Normalize();
            float dot = Vector3.Dot(direction, cameraRight);
            if (dot > bestRightDot)
            {
                bestRightDot = dot;
                rightIndex = i;
            }
        }
        for (int i = 0; i < walls.Length; i++)
        {
            if (walls[i] == null)
            {
                continue;
            }
            bool visible = i != frontIndex && i != rightIndex;
            SetWallRenderers(walls[i], visible);
        }
    }

    public void ShowAllWalls()
    {
        if (walls == null)
        {
            return;
        }
        foreach (GameObject wall in walls)
        {
            SetWallRenderers(wall, true);
        }
    }

    private void SetWallRenderers(GameObject wall, bool visible)
    {
        if (wall == null)
        {
            return;
        }
        Renderer[] renderers = wall.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer renderer in renderers)
        {
            renderer.enabled = visible;
        }
    }
}
