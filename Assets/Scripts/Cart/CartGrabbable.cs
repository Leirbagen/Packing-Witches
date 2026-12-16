using Fusion;
using UnityEngine;

public class CartGrabbable : GrabbableObject
{
    [Header("Movement")]
    [SerializeField] private float holdDistance = 1.5f;
    [SerializeField] private float followGain = 12f;
    [SerializeField] private float maxSpeed = 8f;
    [SerializeField] private float maxAcceleration = 35f;
    [SerializeField] private float turnGain = 8f;
    [SerializeField] private float maxTurnSpeed = 4f;

    [Networked] private Vector3 TargetPosition { get; set; }
    [Networked] private float TargetYaw { get; set; }
    [Networked] private NetworkBool HasTarget { get; set; }

    private bool isNetworkSpawned;

    public bool IsNetworkReady => Object != null && Object.IsValid && isNetworkSpawned;

    public override void Spawned()
    {
        base.Spawned();
        isNetworkSpawned = true;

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
        isNetworkSpawned = false;
        base.Despawned(runner, hasState);
    }

    public override void FixedUpdateNetwork()
    {
        if (!IsNetworkReady || rb == null)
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
            if (HasStateAuthority)
            {
                IsGrabbed = false;
                CurrentHolder = null;
                HasTarget = false;
            }

            return;
        }

        if (!holderValid)
        {
            if (HasStateAuthority)
            {
                HasTarget = false;
            }

            return;
        }

        if (!HasStateAuthority)
        {
            rb.isKinematic = true;
            rb.useGravity = false;

            if (CurrentHolder.InputAuthority == Runner.LocalPlayer)
            {
                SendTarget(grabber.transform);
            }

            return;
        }

        rb.isKinematic = false;
        rb.useGravity = true;

        if (CurrentHolder.InputAuthority == Runner.LocalPlayer)
        {
            UpdateTargetLocal(grabber.transform);
        }

        if (HasTarget)
        {
            DriveTowardsTarget();
        }
    }

    private void ComputeTarget(Transform player, out Vector3 targetPosition, out float targetYaw)
    {
        Vector3 forward = player.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude < 0.001f)
        {
            forward = Vector3.forward;
        }

        forward.Normalize();
        targetPosition = player.position + forward * holdDistance;
        targetYaw = player.eulerAngles.y;
    }

    private void UpdateTargetLocal(Transform player)
    {
        ComputeTarget(player, out Vector3 targetPosition, out float targetYaw);
        TargetPosition = targetPosition;
        TargetYaw = targetYaw;
        HasTarget = true;
    }

    private void SendTarget(Transform player)
    {
        ComputeTarget(player, out Vector3 targetPosition, out float targetYaw);
        RPC_UpdateTarget(targetPosition, targetYaw);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority, Channel = RpcChannel.Unreliable)]
    private void RPC_UpdateTarget(Vector3 position, float yaw, RpcInfo info = default)
    {
        if (!IsNetworkReady || !IsGrabbed || CurrentHolder == null || !CurrentHolder.IsValid)
        {
            return;
        }

        if (CurrentHolder.InputAuthority != info.Source)
        {
            return;
        }

        TargetPosition = position;
        TargetYaw = yaw;
        HasTarget = true;
    }

    private void DriveTowardsTarget()
    {
        Vector3 toTarget = TargetPosition - rb.position;
        toTarget.y = 0f;

        Vector3 desiredVelocity = Vector3.ClampMagnitude(toTarget * followGain, maxSpeed);

        Vector3 currentVelocity = rb.linearVelocity;
        Vector3 currentHorizontal = new Vector3(currentVelocity.x, 0f, currentVelocity.z);

        Vector3 newVelocity = Vector3.MoveTowards(
            currentHorizontal,
            desiredVelocity,
            maxAcceleration * Runner.DeltaTime
        );

        rb.linearVelocity = new Vector3(
            newVelocity.x,
            currentVelocity.y,
            newVelocity.z
        );

        float yawDifference = Mathf.DeltaAngle(rb.rotation.eulerAngles.y, TargetYaw);

        float angularVelocity = Mathf.Clamp(
            yawDifference * Mathf.Deg2Rad * turnGain,
            -maxTurnSpeed,
            maxTurnSpeed
        );

        rb.angularVelocity = new Vector3(0f, angularVelocity, 0f);
    }

    public override void Render()
    {
    }
}