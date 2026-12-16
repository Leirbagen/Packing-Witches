using System.Collections.Generic;
using Fusion;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PushCart : NetworkBehaviour
{
    [SerializeField] private BoxCollider containmentBounds;
    [SerializeField] private LayerMask objectLayers = ~0;
    [SerializeField] private float objectPadding = 0.04f;
    [SerializeField] private float maxLinearSpeed = 6f;
    [SerializeField] private float maxAngularSpeed = 8f;
    [SerializeField] private float positionTolerance = 0.015f;
    [SerializeField] private float freeTime = 1f;
    [SerializeField] private float detectionInterval = 0.1f;
    private Rigidbody cartRb;
    private readonly HashSet<Rigidbody> containedObjects = new HashSet<Rigidbody>();
    private readonly List<Rigidbody> objectsToRemove = new List<Rigidbody>();
    private readonly Dictionary<Rigidbody, float> freeUntil = new Dictionary<Rigidbody, float>();
    private float detectionTimer;

    private void Awake()
    {
        cartRb = GetComponent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        if (containmentBounds == null || Object == null || !Object.IsValid || !HasStateAuthority)
        {
            return;
        }

        detectionTimer += Time.fixedDeltaTime;
        if (detectionTimer >= detectionInterval)
        {
            detectionTimer = 0f;
            DetectObjects();
        }

        ProtectObjects();
    }

    private void DetectObjects()
    {
        Vector3 center = containmentBounds.transform.TransformPoint(containmentBounds.center);
        Vector3 scale = containmentBounds.transform.lossyScale;
        Vector3 halfExtents = new Vector3(
            containmentBounds.size.x * 0.5f * Mathf.Abs(scale.x),
            containmentBounds.size.y * 0.5f * Mathf.Abs(scale.y),
            containmentBounds.size.z * 0.5f * Mathf.Abs(scale.z));

        Collider[] detected = Physics.OverlapBox(center, halfExtents, containmentBounds.transform.rotation, objectLayers, QueryTriggerInteraction.Ignore);

        foreach (Collider col in detected)
        {
            if (col == null)
            {
                continue;
            }

            Rigidbody objectRb = col.attachedRigidbody;
            if (objectRb == null || objectRb == cartRb || objectRb.isKinematic)
            {
                continue;
            }

            float until;
            if (freeUntil.TryGetValue(objectRb, out until) && Time.time < until)
            {
                continue;
            }

            GrabbableObject grabbable = objectRb.GetComponentInParent<GrabbableObject>();
            if (grabbable != null && grabbable.IsGrabbed)
            {
                continue;
            }
            Vector3 local = containmentBounds.transform.InverseTransformPoint(objectRb.worldCenterOfMass) - containmentBounds.center;
            if (local.y > containmentBounds.size.y * 0.5f)
            {
                continue;
            }

            containedObjects.Add(objectRb);
        }
    }

    private void ProtectObjects()
    {
        objectsToRemove.Clear();
        foreach (Rigidbody objectRb in containedObjects)
        {
            if (objectRb == null)
            {
                objectsToRemove.Add(objectRb);
                continue;
            }
            GrabbableObject grabbable = objectRb.GetComponentInParent<GrabbableObject>();
            if (grabbable != null && grabbable.IsGrabbed)
            {
                objectsToRemove.Add(objectRb);
                continue;
            }

            if (objectRb.isKinematic)
            {
                continue;
            }

            NetworkObject itemNetwork = objectRb.GetComponentInParent<NetworkObject>();
            if (itemNetwork != null && itemNetwork.IsValid && !itemNetwork.HasStateAuthority)
            {
                continue;
            }

            Vector3 local = containmentBounds.transform.InverseTransformPoint(objectRb.worldCenterOfMass) - containmentBounds.center;
            if (local.y > containmentBounds.size.y * 0.5f)
            {
                freeUntil[objectRb] = Time.time + freeTime;
                objectsToRemove.Add(objectRb);
                continue;
            }

            ProtectVelocity(objectRb);
            ProtectPosition(objectRb, local);
        }

        foreach (Rigidbody objectRb in objectsToRemove)
        {
            containedObjects.Remove(objectRb);
        }
    }

    private void ProtectVelocity(Rigidbody objectRb)
    {
        Vector3 velocity = objectRb.linearVelocity;
        if (velocity.sqrMagnitude > maxLinearSpeed * maxLinearSpeed)
        {
            objectRb.linearVelocity = Vector3.ClampMagnitude(velocity, maxLinearSpeed);
        }

        Vector3 angular = objectRb.angularVelocity;
        if (angular.sqrMagnitude > maxAngularSpeed * maxAngularSpeed)
        {
            objectRb.angularVelocity = Vector3.ClampMagnitude(angular, maxAngularSpeed);
        }
    }

    private void ProtectPosition(Rigidbody objectRb, Vector3 localPosition)
    {
        Transform boundsTransform = containmentBounds.transform;
        Vector3 localExtents = GetObjectLocalExtents(objectRb);
        Vector3 halfSize = containmentBounds.size * 0.5f;
        float limitX = Mathf.Max(0.01f, halfSize.x - localExtents.x - objectPadding);
        float limitZ = Mathf.Max(0.01f, halfSize.z - localExtents.z - objectPadding);
        float floorY = -Mathf.Max(0.01f, halfSize.y - localExtents.y - objectPadding);
        Vector3 corrected = new Vector3(Mathf.Clamp(localPosition.x, -limitX, limitX), localPosition.y, Mathf.Clamp(localPosition.z, -limitZ, limitZ));
        Vector3 correction = corrected - localPosition;
        if (correction.sqrMagnitude < positionTolerance * positionTolerance)
        {
            return;
        }

        objectRb.position += boundsTransform.TransformVector(correction);
        Vector3 localVelocity = boundsTransform.InverseTransformDirection(objectRb.linearVelocity);
        if (Mathf.Abs(localPosition.x) > limitX && Mathf.Sign(localVelocity.x) == Mathf.Sign(localPosition.x))
        {
            localVelocity.x = 0f;
        }
        if (Mathf.Abs(localPosition.z) > limitZ && Mathf.Sign(localVelocity.z) == Mathf.Sign(localPosition.z))
        {
            localVelocity.z = 0f;
        }
        objectRb.linearVelocity = boundsTransform.TransformDirection(localVelocity);
        objectRb.WakeUp();
    }

    private Vector3 GetObjectLocalExtents(Rigidbody objectRb)
    {
        Collider[] colliders = objectRb.GetComponentsInChildren<Collider>();
        Vector3 maxExtents = Vector3.zero;
        Transform t = containmentBounds.transform;
        foreach (Collider col in colliders)
        {
            if (col == null || col.isTrigger || !col.enabled)
            {
                continue;
            }
            Vector3 e = col.bounds.extents;
            Vector3 localExtents = new Vector3(
                Mathf.Abs(t.right.x) * e.x + Mathf.Abs(t.right.y) * e.y + Mathf.Abs(t.right.z) * e.z,
                Mathf.Abs(t.up.x) * e.x + Mathf.Abs(t.up.y) * e.y + Mathf.Abs(t.up.z) * e.z,
                Mathf.Abs(t.forward.x) * e.x + Mathf.Abs(t.forward.y) * e.y + Mathf.Abs(t.forward.z) * e.z);

            maxExtents = Vector3.Max(maxExtents, localExtents);
        }
        return maxExtents;
    }

    private void OnDrawGizmosSelected()
    {
        if (containmentBounds == null)
        {
            return;
        }
        Gizmos.color = Color.green;
        Gizmos.matrix = containmentBounds.transform.localToWorldMatrix;
        Gizmos.DrawWireCube(containmentBounds.center, containmentBounds.size);
    }
}