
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

    public override void Spawned()
    {
        base.Spawned();

        Debug.Log($"[CartGrabbable] Spawned | LocalPlayer: {Runner.LocalPlayer} | StateAuthority: {HasStateAuthority} | InputAuthority: {Object.InputAuthority}");

        if (HasStateAuthority && rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (rb == null)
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
                Debug.LogWarning("[CartGrabbable] El host detectó que el jugador que tenía el carrito ya no es válido.");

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

        if (CurrentHolder.InputAuthority == Runner.LocalPlayer)
        {
            SendTarget(grabber.transform);
        }

        if (!HasStateAuthority)
        {
            return;
        }

        rb.isKinematic = false;
        rb.useGravity = true;

        if (HasTarget)
        {
            DriveTowardsTarget();
        }
    }

    private void SendTarget(Transform player)
    {
        Vector3 forward = player.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude < 0.001f)
        {
            forward = Vector3.forward;
        }

        forward.Normalize();

        Vector3 targetPosition = player.position + forward * holdDistance;
        float targetYaw = player.eulerAngles.y;

        if (HasStateAuthority)
        {
            TargetPosition = targetPosition;
            TargetYaw = targetYaw;
            HasTarget = true;

            Debug.Log($"[CartGrabbable] HOST ACTUALIZÓ TARGET LOCAL | Posición: {targetPosition} | Yaw: {targetYaw}");
        }
        else
        {
            Debug.Log($"[CartGrabbable] CLIENTE ENVIANDO TARGET | Jugador: {Runner.LocalPlayer} | Posición: {targetPosition} | Yaw: {targetYaw}");

            RPC_UpdateTarget(targetPosition, targetYaw);
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority, Channel = RpcChannel.Unreliable)]
    private void RPC_UpdateTarget(Vector3 position, float yaw, RpcInfo info = default)
    {
        Debug.Log($"[CartGrabbable] HOST RECIBIÓ RPC | Remitente: {info.Source} | Posición: {position} | Yaw: {yaw}");

        if (!IsGrabbed || CurrentHolder == null || !CurrentHolder.IsValid)
        {
            Debug.LogWarning("[CartGrabbable] RPC RECHAZADO: el carrito no está agarrado o no tiene holder válido.");
            return;
        }

        if (CurrentHolder.InputAuthority != info.Source)
        {
            Debug.LogWarning($"[CartGrabbable] RPC RECHAZADO: el remitente {info.Source} no coincide con el holder {CurrentHolder.InputAuthority}.");
            return;
        }

        TargetPosition = position;
        TargetYaw = yaw;
        HasTarget = true;

        Debug.Log("[CartGrabbable] HOST ACEPTÓ EL TARGET DEL CLIENTE.");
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

        Debug.Log($"[CartGrabbable] HOST MOVIENDO CARRO | Posición actual: {rb.position} | Objetivo: {TargetPosition} | Distancia: {toTarget.magnitude:F2}");
    }

    public override void Render()
    {
    }
}
