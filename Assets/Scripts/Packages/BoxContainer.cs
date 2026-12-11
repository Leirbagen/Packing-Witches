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

    public string GetInteractionPrompt()
    {
        PlayerGrab localGrab = FindLocalPlayerGrab();

        if (localGrab != null && localGrab.IsHolding && localGrab.HeldObject != null)
        {
            if (localGrab.HeldObject.TryGetComponent(out Stamp stamp))
            {
                if (!HasStamp && !stamp.IsAttached)
                {
                    return $"Press [F] to put label ({stamp.Content}) on {boxName}";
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
        Transform anchor = stampAnchor != null ? stampAnchor : transform;
        stamp.AttachToBox(anchor, Object);
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority)
        {
            return;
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

        Vector3 pushDir = moveDelta.sqrMagnitude > 0.0001f
            ? -moveDelta.normalized
            : new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized;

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
        if (!HasStateAuthority || ContentsLocked)
        {
            return;
        }
        RefreshContents(0.25f);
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

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_DragMove(NetworkObject item, Vector3 target)
    {
        if (item == null || contentZone == null || ContentsLocked)
        {
            return;
        }
        BoxLid lid = GetComponent<BoxLid>();
        if (lid != null && lid.IsClosed)
        {
            return;
        }
        Bounds b = contentZone.bounds;
        if (draggedRb == null || draggedRb.gameObject != item.gameObject)
        {
            if (!item.TryGetComponent(out PackableItem packable) || !item.TryGetComponent(out Rigidbody rb))
            {
                return;
            }
            if (rb.isKinematic || !b.Contains(item.transform.position))
            {
                return;
            }
            GrabbableObject grabbable = item.GetComponent<GrabbableObject>();
            if (grabbable != null && grabbable.IsGrabbed)
            {
                return;
            }
            draggedRb = rb;
        }

        target.x = Mathf.Clamp(target.x, b.min.x, b.max.x);
        target.y = Mathf.Clamp(target.y, b.min.y, b.max.y);
        target.z = Mathf.Clamp(target.z, b.min.z, b.max.z);
        dragTarget = target;
        lastDragTime = Time.time;
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_DragEnd(NetworkObject item)
    {
        if (draggedRb != null && item != null && draggedRb.gameObject == item.gameObject)
        {
            draggedRb.linearVelocity = draggedRb.linearVelocity * 0.2f;
            draggedRb = null;
        }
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
        Vector3 toTarget = dragTarget - draggedRb.position;
        draggedRb.linearVelocity = Vector3.ClampMagnitude(toTarget * dragGain, maxDragSpeed);
        draggedRb.angularVelocity = Vector3.zero;
    }
}