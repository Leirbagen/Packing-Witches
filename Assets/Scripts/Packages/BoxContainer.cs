using System.Collections.Generic;
using Fusion;
using UnityEngine;

public enum BoxSize
{
    Small = 0,
    Medium = 1,
    Large = 2
}

public class BoxContainer : NetworkBehaviour, IInteractable
{
    [Header("Box Configuration")]
    public string boxName = "Small Box";
    public BoxSize size = BoxSize.Small;

    [Networked, Capacity(20)]
    public NetworkLinkedList<int> PackedItemIDs => default;
    [Networked] public NetworkBool HasStamp { get; set; }
    [Networked] public int StampDestinationId { get; set; } = -1;
    [Networked] public NetworkBool ContentsLocked { get; set; }
    [Networked] public NetworkString<_64> StampContent { get; set; }
    [Networked, OnChangedRender(nameof(OnPlacedOnTableChanged))]
    public NetworkBool IsPlacedOnTable { get; set; }
    [Networked] public Vector3 TableSlotPos { get; set; }
    [Networked] public Quaternion TableSlotRot { get; set; }

    [Header("Content Detection")]
    public BoxCollider contentZone;
    public LayerMask itemLayer;
    public int checkEveryTicks = 10;
    public Transform stampAnchor;

    [Header("Transport Instability (Open Box)")]
    public float safeSpeedThreshold = 6.5f;
    public float safeTurnSpeedThreshold = 240f;
    public float instabilityBuildRate = 0.85f;
    public float instabilityDecayRate = 1.2f;
    public float ejectCooldownSeconds = 0.7f;
    public float ejectUpForce = 2.6f;
    public float ejectOutForce = 1.6f;

    private List<PackableItem> carried = new List<PackableItem>();
    private bool isTransporting;
    private Vector3 lastBoxPos;
    private Vector3 lastBoxForward;
    private float instability;
    private float ejectCooldown;
    [SerializeField] private float dragGain = 15f;
    [SerializeField] private float maxDragSpeed = 6f;
    [SerializeField] private float dragTimeout = 0.5f;
    private Rigidbody draggedRb;
    private Vector3 dragTarget;
    private float lastDragTime;

    public override void Spawned()
    {
        ApplyTableStaticState();
    }

    private void OnPlacedOnTableChanged()
    {
        ApplyTableStaticState();
    }

    private void ApplyTableStaticState()
    {
        if (TryGetComponent(out GrabbableObject grabbable))
        {
            grabbable.LockPhysics = IsPlacedOnTable;
        }

        if (!IsPlacedOnTable)
        {
            return;
        }

        transform.SetPositionAndRotation(TableSlotPos, TableSlotRot);

        if (TryGetComponent(out Rigidbody rb))
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.position = TableSlotPos;
            rb.rotation = TableSlotRot;
        }
    }

    public void PlaceOnTable(Vector3 targetPos, Quaternion targetRot)
    {
        if (!HasStateAuthority)
        {
            return;
        }

        if (!ContentsLocked)
        {
            if (!isTransporting)
            {
                RefreshContents(0f);
            }

            foreach (PackableItem item in carried)
            {
                if (item != null)
                {
                    item.MoveWithTransportBox(Object, targetPos, targetRot);
                }
            }
        }

        TableSlotPos = targetPos;
        TableSlotRot = targetRot;
        IsPlacedOnTable = true;

        transform.SetPositionAndRotation(targetPos, targetRot);

        if (TryGetComponent(out Rigidbody rb))
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.position = targetPos;
            rb.rotation = targetRot;
        }

        if (TryGetComponent(out NetworkTransform netTransform))
        {
            netTransform.Teleport(targetPos, targetRot);
        }

        ApplyTableStaticState();
    }

    public List<PackableItem> CollectItemsInside()
    {
        List<PackableItem> result = new List<PackableItem>();
        if (contentZone == null)
        {
            return result;
        }

        Vector3 center = contentZone.transform.TransformPoint(contentZone.center);
        Vector3 halfExtents = Vector3.Scale(contentZone.size, contentZone.transform.lossyScale) * 0.5f;
        Collider[] hits = Physics.OverlapBox(center, halfExtents, contentZone.transform.rotation, itemLayer, QueryTriggerInteraction.Collide);

        HashSet<PackableItem> seen = new HashSet<PackableItem>();
        foreach (Collider hit in hits)
        {
            PackableItem item = hit.GetComponentInParent<PackableItem>();
            if (item == null || seen.Contains(item))
            {
                continue;
            }

            GrabbableObject grabbable = item.GetComponent<GrabbableObject>();
            if (grabbable != null && grabbable.IsGrabbed)
            {
                continue;
            }

            seen.Add(item);
            result.Add(item);
        }

        return result;
    }

    public string GetInteractionPrompt()
    {
        PlayerGrab localGrab = FindLocalPlayerGrab();

        if (localGrab != null && localGrab.IsHolding && localGrab.HeldObject != null)
        {
            if (localGrab.HeldObject.TryGetComponent(out Stamp stamp))
            {
                if (!HasStamp && !stamp.IsAttached)
                {
                    return $"Press [E] to put label ({stamp.Content}) on {boxName}";
                }
            }
        }
        return string.Empty;
    }

    public void OnInteract(PlayerRef interactor)
    {
        RPC_TryUseHeldItem(interactor);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_TryUseHeldItem(PlayerRef interactor)
    {
        PlayerGrab playerGrab = FindPlayerGrab(interactor);
        if (playerGrab == null || !playerGrab.IsHolding || playerGrab.HeldObject == null)
        {
            return;
        }
        if (playerGrab.HeldObject.TryGetComponent(out Stamp stamp))
        {
            TryAttachStamp(playerGrab, stamp);
        }
    }

    private void TryAttachStamp(PlayerGrab playerGrab, Stamp stamp)
    {
        if (HasStamp || stamp.IsAttached)
        {
            return;
        }
        playerGrab.RequestDrop();
        HasStamp = true;
        StampContent = stamp.Content;

        Transform anchor = transform;
        if (stampAnchor != null)
        {
            anchor = stampAnchor;
        }

        stamp.AttachToBox(anchor, Object);
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority)
        {
            return;
        }

        if (IsPlacedOnTable)
        {
            ApplyTableStaticState();
        }

        ApplyDrag();
        if (ContentsLocked)
        {
            return;
        }
        BoxLid lid = GetComponent<BoxLid>();
        bool isClosed = lid != null && lid.IsClosed;

        if (isTransporting && !isClosed)
        {
            UpdateTransportInstability();
        }

        if (isClosed || contentZone == null)
        {
            return;
        }

        if (Runner.Tick % Mathf.Max(1, checkEveryTicks) != 0)
        {
            return;
        }

        RefreshContents();
    }

    public override void Render()
    {
        if (IsPlacedOnTable)
        {
            transform.SetPositionAndRotation(TableSlotPos, TableSlotRot);
        }
    }

    private void UpdateTransportInstability()
    {
        float dt = Runner.DeltaTime;
        if (dt <= 0f)
        {
            return;
        }

        Vector3 currentPos = transform.position;
        Vector3 currentForward = transform.forward;

        Vector3 horizontalDelta = currentPos - lastBoxPos;
        horizontalDelta.y = 0f;
        float speed = horizontalDelta.magnitude / dt;

        float turnAngle = Vector3.Angle(lastBoxForward, currentForward);
        float turnSpeed = turnAngle / dt;

        lastBoxPos = currentPos;
        lastBoxForward = currentForward;

        if (ejectCooldown > 0f)
        {
            ejectCooldown -= dt;
        }

        if (carried.Count == 0)
        {
            instability = 0f;
            return;
        }

        if (speed > safeSpeedThreshold || turnSpeed > safeTurnSpeedThreshold)
        {
            instability = Mathf.Min(1f, instability + instabilityBuildRate * dt);
        }
        else
        {
            instability = Mathf.Max(0f, instability - instabilityDecayRate * dt);
        }

        if (instability >= 1f && ejectCooldown <= 0f)
        {
            EjectRandomCarriedItem(horizontalDelta);
        }
    }

    private void EjectRandomCarriedItem(Vector3 moveDelta)
    {
        carried.RemoveAll(item => item == null || item.TransportBox != Object);
        if (carried.Count == 0)
        {
            instability = 0f;
            return;
        }

        int index = Random.Range(0, carried.Count);
        PackableItem itemToEject = carried[index];
        carried.RemoveAt(index);

        Vector3 exitPos = transform.position + Vector3.up * 0.45f;
        if (contentZone != null)
        {
            Vector3 topLocal = contentZone.center + Vector3.up * (contentZone.size.y * 0.6f);
            exitPos = contentZone.transform.TransformPoint(topLocal);
        }

        Vector3 pushDir = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized;
        if (moveDelta.sqrMagnitude > 0.0001f)
        {
            pushDir = -moveDelta.normalized;
        }

        Vector3 impulse = (Vector3.up * ejectUpForce) + (pushDir * ejectOutForce);
        itemToEject.EjectFromBox(exitPos, impulse);

        instability = 0.35f;
        ejectCooldown = ejectCooldownSeconds;
        RefreshContents();
    }

    public void RefreshContents(float extraHeight = 0f)
    {
        if (!HasStateAuthority || contentZone == null || ContentsLocked)
        {
            return;
        }

        Vector3 localCenter = contentZone.center + Vector3.up * (extraHeight * 0.5f);
        Vector3 localSize = contentZone.size + Vector3.up * extraHeight;

        Vector3 center = contentZone.transform.TransformPoint(localCenter);
        Vector3 halfExtents = Vector3.Scale(localSize, contentZone.transform.lossyScale) * 0.5f;
        Collider[] hits = Physics.OverlapBox(center, halfExtents, contentZone.transform.rotation, itemLayer, QueryTriggerInteraction.Collide);

        HashSet<PackableItem> found = new HashSet<PackableItem>();
        List<int> ids = new List<int>();

        foreach (Collider hit in hits)
        {
            PackableItem item = hit.GetComponentInParent<PackableItem>();
            if (item == null || item.productData == null)
            {
                continue;
            }
            if (found.Contains(item))
            {
                continue;
            }

            GrabbableObject grabbable = item.GetComponent<GrabbableObject>();
            if (grabbable != null && grabbable.IsGrabbed)
            {
                continue;
            }

            found.Add(item);
            ids.Add(item.productData.id);
        }

        if (isTransporting)
        {
            foreach (PackableItem item in carried)
            {
                if (item != null && item.TransportBox == Object && item.productData != null && !found.Contains(item))
                {
                    found.Add(item);
                    ids.Add(item.productData.id);
                }
            }
        }

        ids.Sort();

        if (!isTransporting)
        {
            carried.Clear();
            foreach (PackableItem item in found)
            {
                carried.Add(item);
            }
        }

        if (SameContents(ids))
        {
            return;
        }

        PackedItemIDs.Clear();
        foreach (int id in ids)
        {
            if (PackedItemIDs.Count >= PackedItemIDs.Capacity)
            {
                break;
            }
            PackedItemIDs.Add(id);
        }
    }

    public void PrepareForDelivery()
    {
        if (!HasStateAuthority || ContentsLocked)
        {
            return;
        }
        RefreshContents();
        foreach (PackableItem item in carried)
        {
            if (item != null)
            {
                item.StartCarry(Object);
            }
        }
        ContentsLocked = true;
    }

    private bool SameContents(List<int> ids)
    {
        if (ids.Count != PackedItemIDs.Count)
        {
            return false;
        }
        for (int i = 0; i < ids.Count; i++)
        {
            if (PackedItemIDs[i] != ids[i])
            {
                return false;
            }
        }
        return true;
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

    public void BeginTransport()
    {
        if (!HasStateAuthority)
        {
            return;
        }

        IsPlacedOnTable = false;
        if (TryGetComponent(out GrabbableObject grabbable))
        {
            grabbable.LockPhysics = false;
        }

        if (ContentsLocked)
        {
            return;
        }

        RefreshContents(0f);
        isTransporting = true;
        instability = 0f;
        ejectCooldown = 0.35f;
        lastBoxPos = transform.position;
        lastBoxForward = transform.forward;
        foreach (PackableItem item in carried)
        {
            if (item == null)
            {
                continue;
            }
            item.StartTransport(Object);
        }
    }

    public void EndTransport()
    {
        if (!HasStateAuthority)
        {
            return;
        }

        isTransporting = false;
        instability = 0f;

        foreach (PackableItem item in carried)
        {
            if (item == null)
            {
                continue;
            }
            item.StopTransport();
        }
    }

    public void RequestDragMove(NetworkObject item, Vector3 target)
    {
        RPC_DragMove(item, target);
    }

    public void RequestDragEnd(NetworkObject item)
    {
        RPC_DragEnd(item);
    }

    public void RequestRotateItem(NetworkObject item, Quaternion targetRotation)
    {
        RPC_RotateItem(item, targetRotation);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_DragMove(NetworkObject item, Vector3 target)
    {
        if (item == null || ContentsLocked)
        {
            return;
        }

        BoxLid lid = GetComponent<BoxLid>();
        if (lid != null && lid.IsClosed)
        {
            return;
        }

        if (draggedRb == null || draggedRb.gameObject != item.gameObject)
        {
            if (!item.TryGetComponent(out PackableItem packable) || !item.TryGetComponent(out Rigidbody rb))
            {
                return;
            }
            if (packable.CarrierBox != null || rb.isKinematic)
            {
                return;
            }
            GrabbableObject grabbable = item.GetComponent<GrabbableObject>();
            if (grabbable != null && grabbable.IsGrabbed)
            {
                return;
            }

            packable.IsInPackingMode = true;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.angularVelocity = Vector3.zero;
            draggedRb = rb;
        }

        dragTarget = target;
        lastDragTime = Time.time;
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_DragEnd(NetworkObject item)
    {
        if (draggedRb != null && item != null && draggedRb.gameObject == item.gameObject)
        {
            if (!draggedRb.isKinematic)
            {
                draggedRb.linearVelocity = draggedRb.linearVelocity * 0.15f;
                draggedRb.angularVelocity = Vector3.zero;
            }
            draggedRb = null;
        }
    }
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_RotateItem(NetworkObject item, Quaternion targetRotation)
    {
        if (item == null || ContentsLocked)
        {
            return;
        }

        BoxLid lid = GetComponent<BoxLid>();
        if (lid != null && lid.IsClosed)
        {
            return;
        }

        if (!item.TryGetComponent(out PackableItem packable) || !item.TryGetComponent(out Rigidbody rb))
        {
            return;
        }

        if (packable.CarrierBox != null || rb.isKinematic)
        {
            return;
        }

        GrabbableObject grabbable = item.GetComponent<GrabbableObject>();
        if (grabbable != null && grabbable.IsGrabbed)
        {
            return;
        }

        packable.IsInPackingMode = true;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.angularVelocity = Vector3.zero;

        Vector3 centerBefore = GetItemWorldCenter(item.transform);
        item.transform.rotation = targetRotation;
        Physics.SyncTransforms();
        Vector3 centerAfter = GetItemWorldCenter(item.transform);
        Vector3 centerCorrection = centerBefore - centerAfter;

        if (draggedRb != rb)
        {
            Vector3 adjustedPos = rb.position + centerCorrection + (Vector3.up * 0.02f);
            item.transform.SetPositionAndRotation(adjustedPos, targetRotation);
            rb.position = adjustedPos;
            rb.rotation = targetRotation;
            rb.WakeUp();
        }
        else
        {
            Vector3 adjustedPos = rb.position + centerCorrection;
            item.transform.SetPositionAndRotation(adjustedPos, targetRotation);
            rb.position = adjustedPos;
            rb.rotation = targetRotation;
            dragTarget += centerCorrection;
        }
    }

    private Vector3 GetItemWorldCenter(Transform root)
    {
        Collider[] cols = root.GetComponentsInChildren<Collider>(false);
        bool hasBounds = false;
        Bounds combined = new Bounds(root.position, Vector3.zero);

        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] == null || cols[i].isTrigger)
            {
                continue;
            }

            if (!hasBounds)
            {
                combined = cols[i].bounds;
                hasBounds = true;
            }
            else
            {
                combined.Encapsulate(cols[i].bounds);
            }
        }

        if (hasBounds)
        {
            return combined.center;
        }

        return root.position;
    }

    private void ApplyDrag()
    {
        if (draggedRb == null)
        {
            return;
        }
        BoxLid lid = GetComponent<BoxLid>();
        bool closed = lid != null && lid.IsClosed;
        bool timedOut = Time.time - lastDragTime > dragTimeout;
        if (closed || ContentsLocked || timedOut || draggedRb.isKinematic)
        {
            draggedRb = null;
            return;
        }
        draggedRb.constraints = RigidbodyConstraints.FreezeRotation;
        Vector3 toTarget = dragTarget - draggedRb.position;
        draggedRb.linearVelocity = Vector3.ClampMagnitude(toTarget * dragGain, maxDragSpeed);
        draggedRb.angularVelocity = Vector3.zero;
    }

    public void UpdateTableRotation(Quaternion newRotation)
    {
        if (!HasStateAuthority || !IsPlacedOnTable)
        {
            return;
        }

        Quaternion deltaRot = newRotation * Quaternion.Inverse(TableSlotRot);
        Vector3 pivot = transform.position;

        if (!ContentsLocked)
        {
            List<PackableItem> itemsInside = CollectItemsInside();
            for (int i = 0; i < itemsInside.Count; i++)
            {
                PackableItem item = itemsInside[i];
                if (item == null || item.CarrierBox != null || item.TransportBox != null)
                {
                    continue;
                }

                Vector3 offset = item.transform.position - pivot;
                Vector3 rotatedPos = pivot + (deltaRot * offset);
                Quaternion rotatedRot = deltaRot * item.transform.rotation;

                item.transform.SetPositionAndRotation(rotatedPos, rotatedRot);
                if (item.TryGetComponent(out Rigidbody itemRb))
                {
                    itemRb.position = rotatedPos;
                    itemRb.rotation = rotatedRot;
                }
            }
        }

        TableSlotRot = newRotation;
        transform.rotation = newRotation;

        if (TryGetComponent(out Rigidbody rb))
        {
            rb.rotation = newRotation;
        }
    }
}