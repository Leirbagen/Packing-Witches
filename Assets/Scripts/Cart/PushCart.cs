
using System.Collections.Generic;
using Fusion;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class PushCart : NetworkBehaviour
{
    [SerializeField] private BoxCollider containmentBounds;
    [SerializeField] private LayerMask objectLayers = ~0;
    [SerializeField] private float objectPadding = 0.04f;
    [SerializeField] private float maxLinearSpeed = 5f;
    [SerializeField] private float maxAngularSpeed = 8f;
    [SerializeField] private float positionTolerance = 0.015f;

    [Header("Deteccion")]
    [SerializeField] private float detectionInterval = 0.1f;

    private Rigidbody cartRb;
    private readonly HashSet<Rigidbody> containedObjects = new HashSet<Rigidbody>();
    private readonly List<Rigidbody> objectsToRemove = new List<Rigidbody>();

    private float detectionTimer;

    private void Awake()
    {
        cartRb = GetComponent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        if (containmentBounds == null)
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
            containmentBounds.size.z * 0.5f * Mathf.Abs(scale.z)
        );

        Collider[] detected = Physics.OverlapBox(
            center,
            halfExtents,
            containmentBounds.transform.rotation,
            objectLayers,
            QueryTriggerInteraction.Ignore
        );

        foreach (Collider col in detected)
        {
            if (col == null)
            {
                continue;
            }

            Rigidbody objectRb = col.attachedRigidbody;

            if (objectRb == null)
            {
                continue;
            }

            if (objectRb == cartRb)
            {
                continue;
            }

            if (objectRb.isKinematic)
            {
                continue;
            }

            GrabbableObject grabbable = objectRb.GetComponentInParent<GrabbableObject>();

            if (grabbable != null)
            {
                if (grabbable.IsGrabbed)
                {
                    continue;
                }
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

            if (grabbable != null)
            {
                if (grabbable.IsGrabbed)
                {
                    objectsToRemove.Add(objectRb);
                    continue;
                }
            }

            if (objectRb.isKinematic)
            {
                continue;
            }

            NetworkObject itemNetwork = objectRb.GetComponentInParent<NetworkObject>();

            if (itemNetwork != null)
            {
                if (itemNetwork.IsValid)
                {
                    if (!itemNetwork.HasStateAuthority)
                    {
                        continue;
                    }
                }
            }
            else
            {
                if (Object != null && Object.IsValid)
                {
                    if (!HasStateAuthority)
                    {
                        continue;
                    }
                }
            }

            ProtectVelocity(objectRb);
            ProtectPosition(objectRb);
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

        Vector3 angularVelocity = objectRb.angularVelocity;

        if (angularVelocity.sqrMagnitude > maxAngularSpeed * maxAngularSpeed)
        {
            objectRb.angularVelocity = Vector3.ClampMagnitude(angularVelocity, maxAngularSpeed);
        }
    }

    private void ProtectPosition(Rigidbody objectRb)
    {
        Transform boundsTransform = containmentBounds.transform;

        Vector3 localPosition = boundsTransform.InverseTransformPoint(objectRb.worldCenterOfMass);

        Vector3 localExtents = GetObjectLocalExtents(objectRb);

        Vector3 halfSize = containmentBounds.size * 0.5f;

        Vector3 limits = new Vector3(
            Mathf.Max(0.01f, halfSize.x - localExtents.x - objectPadding),
            Mathf.Max(0.01f, halfSize.y - localExtents.y - objectPadding),
            Mathf.Max(0.01f, halfSize.z - localExtents.z - objectPadding)
        );

        Vector3 correctedPosition = new Vector3(
            Mathf.Clamp(localPosition.x, -limits.x, limits.x),
            Mathf.Clamp(localPosition.y, -limits.y, limits.y),
            Mathf.Clamp(localPosition.z, -limits.z, limits.z)
        );

        Vector3 correction = correctedPosition - localPosition;

        if (correction.sqrMagnitude < positionTolerance * positionTolerance)
        {
            return;
        }

        Vector3 worldCorrection = boundsTransform.TransformVector(correction);

        objectRb.position += worldCorrection;

        Vector3 localVelocity = boundsTransform.InverseTransformDirection(objectRb.linearVelocity);

        if (Mathf.Abs(localPosition.x) > limits.x)
        {
            if (Mathf.Sign(localVelocity.x) == Mathf.Sign(localPosition.x))
            {
                localVelocity.x = 0f;
            }
        }

        if (Mathf.Abs(localPosition.y) > limits.y)
        {
            if (Mathf.Sign(localVelocity.y) == Mathf.Sign(localPosition.y))
            {
                localVelocity.y = 0f;
            }
        }

        if (Mathf.Abs(localPosition.z) > limits.z)
        {
            if (Mathf.Sign(localVelocity.z) == Mathf.Sign(localPosition.z))
            {
                localVelocity.z = 0f;
            }
        }

        objectRb.linearVelocity = boundsTransform.TransformDirection(localVelocity);
        objectRb.WakeUp();
    }

    private Vector3 GetObjectLocalExtents(Rigidbody objectRb)
    {
        Collider[] colliders = objectRb.GetComponentsInChildren<Collider>();

        Vector3 maxExtents = Vector3.zero;

        Transform boundsTransform = containmentBounds.transform;

        foreach (Collider col in colliders)
        {
            if (col == null)
            {
                continue;
            }

            if (col.isTrigger)
            {
                continue;
            }

            if (!col.enabled)
            {
                continue;
            }

            Vector3 extents = col.bounds.extents;

            Vector3 localExtents = new Vector3(
                Mathf.Abs(Vector3.Dot(boundsTransform.right, Vector3.right)) * extents.x +
                Mathf.Abs(Vector3.Dot(boundsTransform.right, Vector3.up)) * extents.y +
                Mathf.Abs(Vector3.Dot(boundsTransform.right, Vector3.forward)) * extents.z,

                Mathf.Abs(Vector3.Dot(boundsTransform.up, Vector3.right)) * extents.x +
                Mathf.Abs(Vector3.Dot(boundsTransform.up, Vector3.up)) * extents.y +
                Mathf.Abs(Vector3.Dot(boundsTransform.up, Vector3.forward)) * extents.z,

                Mathf.Abs(Vector3.Dot(boundsTransform.forward, Vector3.right)) * extents.x +
                Mathf.Abs(Vector3.Dot(boundsTransform.forward, Vector3.up)) * extents.y +
                Mathf.Abs(Vector3.Dot(boundsTransform.forward, Vector3.forward)) * extents.z
            );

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
