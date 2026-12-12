using UnityEngine;

public class TableSlot : MonoBehaviour
{
    [SerializeField] private float detectRadius = 0.5f;
    [SerializeField] private LayerMask boxLayer;

    public Vector3 Position
    {
        get { return transform.position; }
    }

    public Quaternion Rotation
    {
        get { return transform.rotation; }
    }

    public BoxContainer FindBox()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, detectRadius, boxLayer, QueryTriggerInteraction.Collide);
        foreach (Collider hit in hits)
        {
            BoxContainer box = hit.GetComponentInParent<BoxContainer>();
            if (box == null)
            {
                continue;
            }

            GrabbableObject grabbable = box.GetComponent<GrabbableObject>();
            if (grabbable != null && grabbable.IsGrabbed)
            {
                continue;
            }
            return box;
        }
        return null;
    }

    public void Place(BoxContainer box)
    {
        box.transform.SetPositionAndRotation(transform.position, transform.rotation);
        if (box.TryGetComponent(out Rigidbody rb))
        {
            rb.position = transform.position;
            rb.rotation = transform.rotation;
        }
    }
}