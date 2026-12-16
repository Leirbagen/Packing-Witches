using System.Collections.Generic;
using Fusion;
using UnityEngine;

public class PackingTable : NetworkBehaviour, IInteractable
{
    [SerializeField] private TableSlot slot;
    [SerializeField] private PackingTableView view;

    [Header("Staging Area (Side of Box)")]
    [SerializeField] private Transform stagingOrigin;
    [SerializeField] private int stagingColumns = 2;
    [SerializeField] private float stagingSpacingX = 0.13f;
    [SerializeField] private float stagingSpacingZ = 0.13f;
    [SerializeField] private float stagingHeightOffset = 0.02f;
    [SerializeField] private LayerMask itemLayer;

    private readonly List<PackableItem> activePackingItems = new List<PackableItem>();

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
        if (localGrab == null || localGrab.IsHolding)
        {
            return string.Empty;
        }
        return "Press [E] to use the packing table";
    }

    public void OnInteract(PlayerRef interactor)
    {
        PlayerGrab localGrab = PlayerLookup.FindLocalGrab();
        if (localGrab == null || localGrab.IsHolding)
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
        if (sealing == null || playerInteractor == null)
        {
            return;
        }
        sealing.Begin(this, slot.FindBox(), playerInteractor.PlayerCamera);
    }

    public void RequestUnpackToStaging(BoxContainer box)
    {
        if (box != null && box.Object != null)
        {
            RPC_UnpackToStaging(box.Object);
        }
    }

    public void RequestRepackOnExit(BoxContainer box)
    {
        if (box != null && box.Object != null)
        {
            RPC_RepackOnExit(box.Object);
        }
    }

    public void RequestLockBoxContents(BoxContainer box)
    {
        if (box != null && box.Object != null)
        {
            RPC_LockBoxContents(box.Object);
        }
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

        box.PlaceOnTable(slot.Position, slot.Rotation);
        playerGrab.RequestDrop();
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_UnpackToStaging(NetworkObject boxObj)
    {
        if (boxObj == null || !boxObj.TryGetComponent(out BoxContainer box))
        {
            return;
        }

        box.PlaceOnTable(slot.Position, slot.Rotation);

        if (box.ContentsLocked)
        {
            return;
        }

        BoxLid lid = box.GetComponent<BoxLid>();
        if (lid != null && lid.IsSealed)
        {
            return;
        }

        if (lid != null && lid.IsClosed)
        {
            lid.RequestOpen();
        }

        activePackingItems.Clear();
        box.RefreshContents();
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_RepackOnExit(NetworkObject boxObj)
    {
        if (boxObj == null || !boxObj.TryGetComponent(out BoxContainer box))
        {
            activePackingItems.Clear();
            return;
        }

        BoxLid lid = box.GetComponent<BoxLid>();
        if ((lid != null && lid.IsSealed) || box.ContentsLocked)
        {
            activePackingItems.Clear();
            return;
        }

        List<PackableItem> itemsToRelease = new List<PackableItem>();
        HashSet<PackableItem> seen = new HashSet<PackableItem>();

        for (int i = 0; i < activePackingItems.Count; i++)
        {
            PackableItem item = activePackingItems[i];
            if (item != null && item.Object != null && item.Object.IsValid && !seen.Contains(item))
            {
                seen.Add(item);
                itemsToRelease.Add(item);
            }
        }

        List<PackableItem> alreadyInside = box.CollectItemsInside();
        for (int i = 0; i < alreadyInside.Count; i++)
        {
            PackableItem item = alreadyInside[i];
            if (item != null && item.Object != null && item.Object.IsValid && !seen.Contains(item))
            {
                seen.Add(item);
                itemsToRelease.Add(item);
            }
        }

        activePackingItems.Clear();

        for (int i = 0; i < itemsToRelease.Count; i++)
        {
            PackableItem item = itemsToRelease[i];
            GrabbableObject grabbable = item.GetComponent<GrabbableObject>();
            if (grabbable != null && grabbable.IsGrabbed)
            {
                item.ExitPackingMode();
                continue;
            }

            RestoreNormalPhysics(item);
            item.ExitPackingMode();

            if (item.TryGetComponent(out Rigidbody rb) && !rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        box.RefreshContents();
    }

    private void RestoreNormalPhysics(PackableItem item)
    {
        if (item == null)
        {
            return;
        }

        if (item.TryGetComponent(out GrabbableObject grabbable))
        {
            grabbable.LockPhysics = false;
        }

        if (item.TryGetComponent(out Rigidbody rb))
        {
            if (rb.isKinematic)
            {
                rb.isKinematic = false;
                rb.useGravity = true;
            }
            rb.constraints = RigidbodyConstraints.None;
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_LockBoxContents(NetworkObject boxObj)
    {
        if (boxObj != null && boxObj.TryGetComponent(out BoxContainer box))
        {
            activePackingItems.Clear();
            box.PrepareForDelivery();
        }
    }
}
