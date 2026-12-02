using Fusion;
using UnityEngine;

public class PackingTable : NetworkBehaviour, IInteractable
{
    public Transform slot;
    [SerializeField] private float detectRadius = 0.5f;
    [SerializeField] private LayerMask boxLayer;
    public Camera topCamera;
    public GameObject tapeObject;
    public GameObject panel;
    public LayerMask tapeLayer;


    public string GetInteractionPrompt()
    {
        PlayerGrab localGrab = FindLocalPlayerGrab();
        if (localGrab == null)
        {
            return string.Empty;
        }

        BoxContainer onTable = FindBoxOnTable();

        if (localGrab.IsHolding && localGrab.HeldObject != null)
        {
            if (localGrab.HeldObject.TryGetComponent(out BoxContainer held) && onTable == null)
            {
                return "Press [F] to place the box on the table";
            }
            return string.Empty;
        }

        if (onTable != null)
        {
            return "Press [F] to pack the box";
        }
        return string.Empty;
    }

    public void OnInteract(PlayerRef interactor)
    {
        PlayerGrab localGrab = FindLocalPlayerGrab();
        if (localGrab == null)
        {
            return;
        }
        if (localGrab.IsHolding && localGrab.HeldObject != null)
        {
            if (localGrab.HeldObject.TryGetComponent(out BoxContainer held))
            {
                RPC_PlaceBox(interactor);
            }
            return;
        }

        BoxContainer box = FindBoxOnTable();
        if (box == null)
        {
            return;
        }

        BoxSealing sealing = localGrab.GetComponentInParent<BoxSealing>();
        if (sealing != null)
        {
            sealing.Begin(this, box);
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_PlaceBox(PlayerRef interactor)
    {
        if (slot == null || FindBoxOnTable() != null)
        {
            return;
        }

        PlayerGrab playerGrab = FindPlayerGrab(interactor);
        if (playerGrab == null || !playerGrab.IsHolding || playerGrab.HeldObject == null)
        {
            return;
        }
        if (!playerGrab.HeldObject.TryGetComponent(out BoxContainer box))
        {
            return;
        }
        playerGrab.RequestDrop();

        box.transform.SetPositionAndRotation(slot.position, slot.rotation);
        if (box.TryGetComponent(out Rigidbody rb))
        {
            rb.position = slot.position;
            rb.rotation = slot.rotation;
        }
    }

    public BoxContainer FindBoxOnTable()
    {
        if (slot == null)
        {
            return null;
        }

        Collider[] hits = Physics.OverlapSphere(slot.position, detectRadius, boxLayer, QueryTriggerInteraction.Collide);
        foreach (Collider hit in hits)
        {
            BoxContainer box = hit.GetComponentInParent<BoxContainer>();
            if (box == null)
            {
                continue;
            }

            GrabbableObject grabbable = box.GetComponent<GrabbableObject>();
            if (grabbable != null && grabbable.IsGrabbed)
            {
                continue;
            }
            return box;
        }
        return null;
    }

    public void OnCloseButton()
    {
        if (BoxSealing.Current != null)
        {
            BoxSealing.Current.CloseBox();
        }
    }

    public void OnExitButton()
    {
        if (BoxSealing.Current != null)
        {
            BoxSealing.Current.End();
        }
    }

    private PlayerGrab FindPlayerGrab(PlayerRef playerRef)
    {
        NetworkObject playerObj = Runner.GetPlayerObject(playerRef);
        if (playerObj != null && playerObj.TryGetComponent(out PlayerGrab playerGrab))
        {
            return playerGrab;
        }
        foreach (var grabber in FindObjectsByType<PlayerGrab>(FindObjectsSortMode.None))
        {
            if (grabber.Object != null && grabber.Object.InputAuthority == playerRef)
            {
                return grabber;
            }
        }
        return null;
    }

    private PlayerGrab FindLocalPlayerGrab()
    {
        foreach (var grabber in FindObjectsByType<PlayerGrab>(FindObjectsSortMode.None))
        {
            if (grabber.Object != null && grabber.Object.HasInputAuthority)
            {
                return grabber;
            }
        }
        return null;
    }
}
