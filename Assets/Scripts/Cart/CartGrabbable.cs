using Fusion;
using UnityEngine;

public class CartGrabbable : GrabbableObject
{
    [SerializeField] private float distanceInFront = 2.4f;
    [SerializeField] private float deadZone = 0.1f;
    [SerializeField] private float followSpeed = 14f;
    [SerializeField] private float damping = 9f;
    [SerializeField] private float maxSpeed = 8f;
    [SerializeField] private float maxAcceleration = 45f;
    [SerializeField] private float turnSpeed = 14f;
    [SerializeField] private float maxAngularSpeed = 8f;
    [Networked] private Vector3 DesiredTargetPosition { get; set; }
    [Networked] private float DesiredTargetYaw { get; set; }
    [Networked] private NetworkBool HasDesiredTarget { get; set; }
    private bool isSpawned;
    public bool IsReadyForNetwork => Object != null && Object.IsValid && isSpawned;

    public override void Spawned()
    {
        base.Spawned();
        isSpawned = true;

        if (rb != null)
        {
            if (HasStateAuthority)
            {
                rb.isKinematic = false;
                rb.useGravity = true;
            }
            else
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
        }
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        isSpawned = false;
        base.Despawned(runner, hasState);
    }

    private bool IsPlayerGrabReady(PlayerGrab grab)
    {
        return grab != null && grab.Object != null && grab.Object.IsValid;
    }

    private PlayerGrab FindLocalGrabberHoldingThis()
    {
        if (Runner == null || !IsReadyForNetwork)
        {
            return null;
        }

        if (CurrentHolder != null && CurrentHolder.IsValid)
        {
            PlayerGrab holderGrab = CurrentHolder.GetComponent<PlayerGrab>();
            if (IsPlayerGrabReady(holderGrab) &&
                holderGrab.Object.InputAuthority == Runner.LocalPlayer &&
                holderGrab.IsHolding &&
                holderGrab.HeldObject == this)
            {
                return holderGrab;
            }
        }

        foreach (PlayerGrab grab in FindObjectsByType<PlayerGrab>(FindObjectsSortMode.None))
        {
            if (!IsPlayerGrabReady(grab))
            {
                continue;
            }

            if (grab.Object.InputAuthority == Runner.LocalPlayer &&
                grab.IsHolding &&
                grab.HeldObject == this)
            {
                return grab;
            }
        }

        return null;
    }

    public override void FixedUpdateNetwork()
    {
        if (!IsReadyForNetwork || rb == null)
        {
            return;
        }

        PlayerGrab localGrabber = FindLocalGrabberHoldingThis();
        bool hasAnyValidHolder = IsGrabbed && CurrentHolder != null && CurrentHolder.IsValid;

        if (localGrabber != null)
        {
            ComputeCenteredFrontTarget(localGrabber, out Vector3 targetPos, out float targetYaw);

            if (HasStateAuthority)
            {
                DesiredTargetPosition = targetPos;
                DesiredTargetYaw = targetYaw;
                HasDesiredTarget = true;
            }
            else
            {
                RPC_SetCartTarget(targetPos, targetYaw);
            }
        }
        else if (!hasAnyValidHolder && HasStateAuthority)
        {
            HasDesiredTarget = false;
        }

        if (!HasStateAuthority)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
            return;
        }

        if (LockPhysics)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
            rb.useGravity = false;
            return;
        }
        rb.isKinematic = false;
        rb.useGravity = true;
        if (HasDesiredTarget)
        {
            DriveCartToCenter();
        }
    }

    public override void Render()
    {
    }

    private void ComputeCenteredFrontTarget(PlayerGrab grabber, out Vector3 targetPos, out float targetYaw)
    {
        Camera cam = Camera.main;
        Vector3 centerForward = cam != null ? cam.transform.forward : grabber.transform.forward;
        centerForward.y = 0f;

        if (centerForward.sqrMagnitude < 0.0001f)
        {
            centerForward = Vector3.forward;
        }
        centerForward.Normalize();

        Vector3 origin = grabber != null ? grabber.transform.position : rb.position;
        targetPos = new Vector3(origin.x, rb.position.y, origin.z) + centerForward * distanceInFront;
        targetYaw = Quaternion.LookRotation(centerForward, Vector3.up).eulerAngles.y;
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority, Channel = RpcChannel.Unreliable)]
    private void RPC_SetCartTarget(Vector3 position, float yaw, RpcInfo info = default)
    {
        if (!IsReadyForNetwork)
        {
            return;
        }

        if (CurrentHolder != null && CurrentHolder.IsValid &&
            CurrentHolder.InputAuthority != PlayerRef.None &&
            CurrentHolder.InputAuthority != info.Source)
        {
            return;
        }

        DesiredTargetPosition = position;
        DesiredTargetYaw = yaw;
        HasDesiredTarget = true;
    }

    private void DriveCartToCenter()
    {
        Vector3 currentVel = rb.linearVelocity;
        Vector3 currentHorizVel = new Vector3(currentVel.x, 0f, currentVel.z);

        Vector3 toTarget = DesiredTargetPosition - rb.position;
        toTarget.y = 0f;

        Vector3 desiredHorizVel = Vector3.zero;
        if (toTarget.magnitude > deadZone)
        {
            desiredHorizVel = (toTarget * followSpeed) - (currentHorizVel * damping);
            desiredHorizVel = Vector3.ClampMagnitude(desiredHorizVel, maxSpeed);
        }

        Vector3 nextHorizVel = Vector3.MoveTowards(
            currentHorizVel,
            desiredHorizVel,
            maxAcceleration * Runner.DeltaTime
        );

        rb.linearVelocity = new Vector3(nextHorizVel.x, currentVel.y, nextHorizVel.z);

        float yawDiffRad = Mathf.DeltaAngle(rb.rotation.eulerAngles.y, DesiredTargetYaw) * Mathf.Deg2Rad;
        float desiredAngVelY = Mathf.Clamp(yawDiffRad * turnSpeed, -maxAngularSpeed, maxAngularSpeed);

        rb.angularVelocity = new Vector3(0f, desiredAngVelY, 0f);
    }
}