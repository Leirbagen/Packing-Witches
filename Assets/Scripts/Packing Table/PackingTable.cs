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

        if (stagingOrigin == null)
        {
            return;
        }

        List<PackableItem> itemsInside = box.CollectItemsInside();
        if (itemsInside.Count == 0)
        {
            return;
        }

        int cols = Mathf.Max(1, stagingColumns);
        int slotIndex = 0;

        for (int i = 0; i < itemsInside.Count; i++)
        {
            PackableItem item = itemsInside[i];
            if (item == null)
            {
                continue;
            }

            activePackingItems.Add(item);
            Vector3 targetPos = FindFreeStagingPosition(cols, ref slotIndex);
            item.PlaceAtStagingPoint(targetPos, stagingOrigin.rotation);

            if (item.TryGetComponent(out GrabbableObject itemGrabbable))
            {
                itemGrabbable.LockPhysics = true;
            }

            if (item.TryGetComponent(out Rigidbody itemRb))
            {
                if (!itemRb.isKinematic)
                {
                    itemRb.linearVelocity = Vector3.zero;
                    itemRb.angularVelocity = Vector3.zero;
                }
                itemRb.isKinematic = true;
                itemRb.useGravity = false;
                itemRb.constraints = RigidbodyConstraints.FreezeRotation;
            }

            slotIndex++;
        }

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

        List<PackableItem> itemsToReturn = new List<PackableItem>();
        HashSet<PackableItem> seen = new HashSet<PackableItem>();

        for (int i = 0; i < activePackingItems.Count; i++)
        {
            PackableItem item = activePackingItems[i];
            if (item != null && item.Object != null && item.Object.IsValid && !seen.Contains(item))
            {
                seen.Add(item);
                itemsToReturn.Add(item);
            }
        }

        List<PackableItem> alreadyInside = box.CollectItemsInside();
        for (int i = 0; i < alreadyInside.Count; i++)
        {
            PackableItem item = alreadyInside[i];
            if (item != null && item.Object != null && item.Object.IsValid && !seen.Contains(item))
            {
                seen.Add(item);
                itemsToReturn.Add(item);
            }
        }

        activePackingItems.Clear();

        if (box.contentZone == null)
        {
            for (int i = 0; i < itemsToReturn.Count; i++)
            {
                PackableItem item = itemsToReturn[i];
                GrabbableObject grabbable = item.GetComponent<GrabbableObject>();
                if (grabbable == null || !grabbable.IsGrabbed)
                {
                    RestoreNormalPhysics(item);
                }
                item.ExitPackingMode();
            }
            box.RefreshContents();
            return;
        }

        Bounds zoneBounds = box.contentZone.bounds;
        int packSlotIndex = 0;

        for (int i = 0; i < itemsToReturn.Count; i++)
        {
            PackableItem item = itemsToReturn[i];
            GrabbableObject grabbable = item.GetComponent<GrabbableObject>();
            if (grabbable != null && grabbable.IsGrabbed)
            {
                item.ExitPackingMode();
                continue;
            }

            RestoreNormalPhysics(item);

            if (zoneBounds.Contains(item.transform.position))
            {
                item.ExitPackingMode();
                if (item.TryGetComponent(out Rigidbody rb) && !rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
            else
            {
                Vector3 insidePos = GetInteriorBoxSlot(box.contentZone, packSlotIndex);
                item.PlaceInsideBox(insidePos, box.transform.rotation);
                packSlotIndex++;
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

    private Vector3 GetInteriorBoxSlot(BoxCollider zone, int index)
    {
        int col = index % 2;
        int row = (index / 2) % 2;
        int layer = index / 4;

        float normX = -0.5f;
        if (col == 1)
        {
            normX = 0.5f;
        }

        float normZ = -0.5f;
        if (row == 1)
        {
            normZ = 0.5f;
        }

        float usableX = zone.size.x * 0.5f;
        float usableZ = zone.size.z * 0.5f;

        float localX = zone.center.x + (normX * usableX);
        float localZ = zone.center.z + (normZ * usableZ);
        float localY = zone.center.y - (zone.size.y * 0.1f) + (layer * (zone.size.y * 0.35f));

        return zone.transform.TransformPoint(new Vector3(localX, localY, localZ));
    }

    private Vector3 FindFreeStagingPosition(int cols, ref int slotIndex)
    {
        for (int attempt = 0; attempt < 40; attempt++)
        {
            int col = slotIndex % cols;
            int row = slotIndex / cols;

            Vector3 localOffset = new Vector3(
                col * stagingSpacingX,
                stagingHeightOffset,
                -row * stagingSpacingZ
            );

            Vector3 worldPos = stagingOrigin.TransformPoint(localOffset);

            if (!Physics.CheckSphere(worldPos, 0.05f, itemLayer, QueryTriggerInteraction.Ignore))
            {
                return worldPos;
            }

            slotIndex++;
        }

        int fallbackCol = slotIndex % cols;
        int fallbackRow = slotIndex / cols;
        Vector3 fallbackOffset = new Vector3(
            fallbackCol * stagingSpacingX,
            stagingHeightOffset,
            -fallbackRow * stagingSpacingZ
        );
        return stagingOrigin.TransformPoint(fallbackOffset);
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