using Fusion;
using UnityEngine;

public class CartGrabbable : GrabbableObject
{
    [SerializeField] private float holdDistance = 1.5f;
    [SerializeField] private float followGain = 6f;
    [SerializeField] private float maxSpeed = 4f;
    [SerializeField] private float maxAcceleration = 12f;
    [SerializeField] private float turnGain = 4f;
    [SerializeField] private float maxTurnSpeed = 2.5f;
    [SerializeField] private float breakDistance = 3f;
    private Collider[] cartColliders;
    private NetworkObject ignoredHolder;
    private CharacterController ignoredController;

    protected override void Awake()
    {
        base.Awake();
        cartColliders = GetComponentsInChildren<Collider>(true);
    }

    public override void Spawned()
    {
        base.Spawned();
        if (HasStateAuthority && rb != null)
        {
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || rb == null)
        {
            return;
        }
        bool holderValid = IsGrabbed && CurrentHolder != null && CurrentHolder.IsValid;
        PlayerGrab grabber = null;
        if (holderValid)
        {
            grabber = CurrentHolder.GetComponent<PlayerGrab>();
            if (grabber == null || !grabber.IsHolding || grabber.HeldObject != this)
            {
                holderValid = false;
            }
        }
        if (IsGrabbed && !holderValid)
        {
            IsGrabbed = false;
            CurrentHolder = null;
        }
        rb.isKinematic = false;
        rb.useGravity = true;
        if (!holderValid)
        {
            return;
        }
        DriveTowardsHolder(CurrentHolder.transform, grabber);
    }

    private void DriveTowardsHolder(Transform player, PlayerGrab grabber)
    {
        Vector3 forward = player.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f)
        {
            forward = Vector3.forward;
        }
        forward.Normalize();
        Vector3 target = player.position + forward * holdDistance;
        Vector3 toTarget = target - rb.position;
        toTarget.y = 0f;
        if (toTarget.magnitude > breakDistance)
        {
            grabber.RequestDrop();
            return;
        }
        Vector3 desired = Vector3.ClampMagnitude(toTarget * followGain, maxSpeed);
        Vector3 current = rb.linearVelocity;
        Vector3 flat = new Vector3(current.x, 0f, current.z);
        Vector3 newFlat = Vector3.MoveTowards(flat, desired, maxAcceleration * Runner.DeltaTime);
        rb.linearVelocity = new Vector3(newFlat.x, current.y, newFlat.z);
        float yawDelta = Mathf.DeltaAngle(rb.rotation.eulerAngles.y, player.eulerAngles.y);
        float angular = Mathf.Clamp(yawDelta * Mathf.Deg2Rad * turnGain, -maxTurnSpeed, maxTurnSpeed);
        rb.angularVelocity = new Vector3(0f, angular, 0f);
    }

    public override void Render()
    {
        UpdateIgnoredHolder();
    }

    private void UpdateIgnoredHolder()
    {
        NetworkObject holder = null;
        if (IsGrabbed && CurrentHolder != null && CurrentHolder.IsValid)
        {
            holder = CurrentHolder;
        }
        if (holder == ignoredHolder)
        {
            return;
        }
        if (ignoredController != null)
        {
            SetIgnore(ignoredController, false);
        }
        //ignoredHolder = holder;
        ignoredController = null;
        if (holder != null)
        {
            ignoredController = holder.GetComponentInChildren<CharacterController>();
            if (ignoredController != null)
            {
                SetIgnore(ignoredController, true);
            }
        }
    }

    private void SetIgnore(Collider playerCollider, bool ignore)
    {
        for (int i = 0; i < cartColliders.Length; i++)
        {
            if (cartColliders[i] != null)
            {
                Physics.IgnoreCollision(playerCollider, cartColliders[i], ignore);
            }
        }
    }
}