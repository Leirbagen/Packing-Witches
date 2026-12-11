using Fusion;
using UnityEngine;

public class PackingTable : NetworkBehaviour, IInteractable
{
    [SerializeField] private TableSlot slot;
    [SerializeField] private PackingTableView view;

    public TableSlot Slot
    {
        get { return slot; }
    }

    public PackingTableView View
    {
        get { return view; }
    }

    public string GetInteractionPrompt()
    {
        PlayerGrab localGrab = PlayerLookup.FindLocalGrab();
        if (localGrab == null)
        {
            return string.Empty;
        }

        BoxContainer onTable = slot.FindBox();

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
        PlayerGrab localGrab = PlayerLookup.FindLocalGrab();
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
        BoxContainer box = slot.FindBox();
        if (box == null)
        {
            return;
        }
        BoxSealing sealing = localGrab.GetComponentInParent<BoxSealing>();
        if (sealing == null)
        {
            sealing = localGrab.GetComponentInChildren<BoxSealing>();
        }
        PlayerInteractor playerInteractor = localGrab.GetComponentInParent<PlayerInteractor>();
        if (playerInteractor == null)
        {
            playerInteractor = localGrab.GetComponentInChildren<PlayerInteractor>();
        }
        Camera playerCamera = playerInteractor.PlayerCamera;
        sealing.Begin(this, box, playerCamera);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_PlaceBox(PlayerRef interactor)
    {
        if (slot.FindBox() != null)
        {
            return;
        }
        PlayerGrab playerGrab = PlayerLookup.FindGrab(Runner, interactor);
        if (playerGrab == null || !playerGrab.IsHolding || playerGrab.HeldObject == null)
        {
            return;
        }
        if (!playerGrab.HeldObject.TryGetComponent(out BoxContainer box))
        {
            return;
        }
        playerGrab.RequestDrop();
        slot.Place(box);
    }
}
