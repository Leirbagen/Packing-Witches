using Fusion;
using UnityEngine;

public class PackableItem : NetworkBehaviour
{
    [Header("Product Reference")]
    public ProductData productData;

    [Header("Simulated Wobble")]
    public float wobblePositionStrength = 0.008f;
    public float wobbleMaxOffset = 0.03f;
    public float wobbleTiltStrength = 6f;
    public float wobbleSmoothSpeed = 12f;
    [Range(0.1f, 0.35f)] public float clampMarginXZ = 0.22f;
    [Range(0.1f, 0.4f)] public float clampMarginY = 0.28f;

    [Networked, OnChangedRender(nameof(OnAttachmentChanged))]
    public NetworkObject CarrierBox { get; set; }
    [Networked] public Vector3 CarriedLocalPos { get; set; }
    [Networked] public Quaternion CarriedLocalRot { get; set; }

    [Networked, OnChangedRender(nameof(OnAttachmentChanged))]
    public NetworkObject TransportBox { get; set; }
    [Networked] public Vector3 TransportLocalPos { get; set; }
    [Networked] public Quaternion TransportLocalRot { get; set; }

    [Networked, OnChangedRender(nameof(OnAttachmentChanged))]
    public NetworkBool IsInPackingMode { get; set; }

    private Rigidbody rb;
    private Collider[] colliders;

    private Vector3 lastTrackedBoxPos;
    private bool hasTrackedBox;
    private Vector3 currentWobbleOffset;
    private Quaternion currentWobbleRot = Quaternion.identity;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        colliders = GetComponentsInChildren<Collider>(true);
    }

    public override void Spawned()
    {
        ApplyPhysicsState();
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority)
        {
            return;
        }

        if (CarrierBox != null)
        {
            FollowBox(CarrierBox, CarriedLocalPos, CarriedLocalRot);
        }
        else if (TransportBox != null)
        {
            FollowBox(TransportBox, TransportLocalPos, TransportLocalRot);
        }
    }

    private void LateUpdate()
    {
        if (Object == null || !Object.IsValid)
        {
            return;
        }

        if (CarrierBox != null)
        {
            FollowBox(CarrierBox, CarriedLocalPos, CarriedLocalRot);
            return;
        }

        if (TransportBox != null)
        {
            FollowBoxWithWobble(TransportBox, TransportLocalPos, TransportLocalRot);
        }
    }

    private void FollowBox(NetworkObject box, Vector3 localPos, Quaternion localRot)
    {
        Vector3 targetPos = box.transform.TransformPoint(localPos);
        Quaternion targetRot = box.transform.rotation * localRot;

        transform.SetPositionAndRotation(targetPos, targetRot);

        if (rb != null)
        {
            rb.position = targetPos;
            rb.rotation = targetRot;
        }
    }

    private void FollowBoxWithWobble(NetworkObject box, Vector3 baseLocalPos, Quaternion baseLocalRot)
    {
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);

        if (!hasTrackedBox)
        {
            lastTrackedBoxPos = box.transform.position;
            hasTrackedBox = true;
        }

        Vector3 worldVel = (box.transform.position - lastTrackedBoxPos) / dt;
        Vector3 localVel = box.transform.InverseTransformDirection(worldVel);
        lastTrackedBoxPos = box.transform.position;

        Vector3 targetOffset = new Vector3(-localVel.x, 0f, -localVel.z) * wobblePositionStrength;
        targetOffset = Vector3.ClampMagnitude(targetOffset, wobbleMaxOffset);

        float tiltX = Mathf.Clamp(localVel.z * wobbleTiltStrength * 0.25f, -12f, 12f);
        float tiltZ = Mathf.Clamp(-localVel.x * wobbleTiltStrength * 0.25f, -12f, 12f);
        Quaternion targetWobbleRot = Quaternion.Euler(tiltX, 0f, tiltZ);

        currentWobbleOffset = Vector3.Lerp(currentWobbleOffset, targetOffset, dt * wobbleSmoothSpeed);
        currentWobbleRot = Quaternion.Slerp(currentWobbleRot, targetWobbleRot, dt * wobbleSmoothSpeed);

        Vector3 finalLocalPos = ClampLocalPosInsideBox(box, baseLocalPos + currentWobbleOffset);
        Quaternion finalLocalRot = currentWobbleRot * baseLocalRot;

        FollowBox(box, finalLocalPos, finalLocalRot);
    }

    private void OnAttachmentChanged()
    {
        bool shouldShowPrompt = CarrierBox == null && !IsInPackingMode;
        WorldPromptUI[] prompts = GetComponentsInChildren<WorldPromptUI>(true);
        foreach (WorldPromptUI prompt in prompts)
        {
            prompt.gameObject.SetActive(shouldShowPrompt);
        }

        hasTrackedBox = false;
        currentWobbleOffset = Vector3.zero;
        currentWobbleRot = Quaternion.identity;

        ApplyPhysicsState();
    }

    private void ApplyPhysicsState()
    {
        bool isPacked = CarrierBox != null;
        bool isAttached = isPacked || TransportBox != null;

        if (colliders != null)
        {
            foreach (Collider col in colliders)
            {
                if (col != null)
                {
                    col.enabled = !isAttached;
                }
            }
        }

        if (rb == null)
        {
            return;
        }

        if (isAttached)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.constraints = RigidbodyConstraints.None;
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.detectCollisions = !isPacked;
            return;
        }

        rb.detectCollisions = true;

        if (IsInPackingMode)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.angularVelocity = Vector3.zero;
            return;
        }

        rb.constraints = RigidbodyConstraints.None;

        GrabbableObject grabbable = GetComponent<GrabbableObject>();
        if (grabbable != null && grabbable.IsGrabbed)
        {
            return;
        }

        rb.isKinematic = false;
        rb.useGravity = true;
        rb.WakeUp();
    }

    private Vector3 ClampLocalPosInsideBox(NetworkObject box, Vector3 localPos)
    {
        BoxContainer container = box.GetComponent<BoxContainer>();
        if (container == null || container.contentZone == null)
        {
            return localPos;
        }

        BoxCollider zone = container.contentZone;
        float halfX = zone.size.x * clampMarginXZ;
        float halfZ = zone.size.z * clampMarginXZ;

        float minY = zone.center.y - (zone.size.y * 0.18f);
        float maxY = zone.center.y + (zone.size.y * clampMarginY);

        return new Vector3(
            Mathf.Clamp(localPos.x, zone.center.x - halfX, zone.center.x + halfX),
            Mathf.Clamp(localPos.y, minY, maxY),
            Mathf.Clamp(localPos.z, zone.center.z - halfZ, zone.center.z + halfZ)
        );
    }

    public void MoveWithTransportBox(NetworkObject box, Vector3 targetBoxPos, Quaternion targetBoxRot)
    {
        if (!HasStateAuthority || box == null)
        {
            return;
        }

        Vector3 localPos = box.transform.InverseTransformPoint(transform.position);
        localPos = ClampLocalPosInsideBox(box, localPos);
        Quaternion localRot = Quaternion.Inverse(box.transform.rotation) * transform.rotation;

        TransportLocalPos = localPos;
        TransportLocalRot = localRot;

        Vector3 worldPos = targetBoxPos + (targetBoxRot * localPos);
        Quaternion worldRot = targetBoxRot * localRot;

        transform.SetPositionAndRotation(worldPos, worldRot);
        if (rb != null)
        {
            rb.position = worldPos;
            rb.rotation = worldRot;
        }
    }

    public void PlaceAtStagingPoint(Vector3 worldPos, Quaternion worldRot)
    {
        if (!HasStateAuthority)
        {
            return;
        }

        TransportBox = null;
        CarrierBox = null;
        IsInPackingMode = true;

        transform.SetPositionAndRotation(worldPos, worldRot);

        if (rb != null)
        {
            rb.position = worldPos;
            rb.rotation = worldRot;
            rb.detectCollisions = true;
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.WakeUp();
        }

        if (TryGetComponent(out NetworkTransform netTransform))
        {
            netTransform.Teleport(worldPos, worldRot);
        }

        ApplyPhysicsState();
    }

    public void ExitPackingMode()
    {
        if (!HasStateAuthority)
        {
            return;
        }

        IsInPackingMode = false;
        ApplyPhysicsState();
    }

    public void PlaceInsideBox(Vector3 worldPos, Quaternion worldRot)
    {
        if (!HasStateAuthority)
        {
            return;
        }

        TransportBox = null;
        CarrierBox = null;
        IsInPackingMode = false;

        transform.SetPositionAndRotation(worldPos, worldRot);

        if (rb != null)
        {
            rb.position = worldPos;
            rb.rotation = worldRot;
            rb.detectCollisions = true;
            rb.constraints = RigidbodyConstraints.None;
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.WakeUp();
        }

        if (TryGetComponent(out NetworkTransform netTransform))
        {
            netTransform.Teleport(worldPos, worldRot);
        }

        ApplyPhysicsState();
    }

    public void StartCarry(NetworkObject box)
    {
        if (!HasStateAuthority || box == null || rb == null || CarrierBox != null)
        {
            return;
        }

        IsInPackingMode = false;
        TransportBox = null;
        Vector3 localPos = box.transform.InverseTransformPoint(transform.position);
        CarriedLocalPos = ClampLocalPosInsideBox(box, localPos);
        CarriedLocalRot = Quaternion.Inverse(box.transform.rotation) * transform.rotation;
        CarrierBox = box;

        ApplyPhysicsState();
    }

    public void StopCarry()
    {
        if (!HasStateAuthority || rb == null)
        {
            return;
        }

        CarrierBox = null;
        ApplyPhysicsState();
    }

    public void StartTransport(NetworkObject box)
    {
        if (!HasStateAuthority || box == null || rb == null)
        {
            return;
        }

        if (CarrierBox != null || TransportBox != null)
        {
            return;
        }

        IsInPackingMode = false;
        Vector3 localPos = box.transform.InverseTransformPoint(transform.position);
        TransportLocalPos = ClampLocalPosInsideBox(box, localPos);
        TransportLocalRot = Quaternion.Inverse(box.transform.rotation) * transform.rotation;
        TransportBox = box;

        hasTrackedBox = false;
        currentWobbleOffset = Vector3.zero;
        currentWobbleRot = Quaternion.identity;

        ApplyPhysicsState();
    }

    public void StopTransport()
    {
        if (!HasStateAuthority || rb == null)
        {
            return;
        }

        NetworkObject previousBox = TransportBox;
        TransportBox = null;

        Vector3 inheritedVelocity = Vector3.zero;
        if (previousBox != null)
        {
            Vector3 safePos = transform.position + (previousBox.transform.up * 0.03f);
            transform.position = safePos;
            rb.position = safePos;

            if (previousBox.TryGetComponent(out Rigidbody boxRb))
            {
                inheritedVelocity = boxRb.linearVelocity;
            }
        }

        ApplyPhysicsState();

        if (!rb.isKinematic)
        {
            rb.linearVelocity = inheritedVelocity;
            rb.angularVelocity = Vector3.zero;
        }
    }

    public void EjectFromBox(Vector3 exitWorldPos, Vector3 ejectImpulse)
    {
        if (!HasStateAuthority || rb == null)
        {
            return;
        }

        IsInPackingMode = false;
        TransportBox = null;

        transform.position = exitWorldPos;
        rb.position = exitWorldPos;

        ApplyPhysicsState();

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.AddForce(ejectImpulse, ForceMode.Impulse);
        rb.AddTorque(Random.insideUnitSphere * 2f, ForceMode.Impulse);
    }
}