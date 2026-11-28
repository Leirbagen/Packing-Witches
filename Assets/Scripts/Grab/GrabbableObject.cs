using Fusion;
using UnityEngine;

public class GrabbableObject : NetworkBehaviour, IInteractable
{
    private Rigidbody rb;

    [Networked] public NetworkBool IsGrabbed { get; set; }
    [Networked] public NetworkObject CurrentHolder { get; set; }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    public override void Spawned()
    {
        if (rb != null && !HasStateAuthority)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }
    }

    public bool CanInteract(PlayerInteractor interactor)
    {
        if (Object == null || !Object.IsValid)
        {
            return false;
        }

        return !IsGrabbed;
    }

    public string GetInteractionPrompt()
    {
        if (Object == null || !Object.IsValid || IsGrabbed)
        {
            return string.Empty;
        }

        return "Press E to grab";
    }

    public void OnInteract(PlayerRef interactor)
    {
        if (Object == null || !Object.IsValid || IsGrabbed)
        {
            return;
        }

        PlayerGrab grab = null;

        if (Runner.TryGetPlayerObject(interactor, out NetworkObject playerObj))
        {
            grab = playerObj.GetComponent<PlayerGrab>();
        }

        if (grab == null)
        {
            foreach (PlayerGrab g in FindObjectsByType<PlayerGrab>(FindObjectsSortMode.None))
            {
                if (g.Object != null && g.Object.InputAuthority == interactor)
                {
                    grab = g;
                    break;
                }
            }
        }

        if (grab == null)
        {
            Debug.LogError("[Grab] PlayerGrab not found: " + interactor);
            return;
        }

        grab.RequestGrab(this);
    }

    public void ResetPhysicsOnDrop()
    {
        if (!HasStateAuthority || rb == null)
        {
            return;
        }

        rb.isKinematic = false;
        rb.useGravity = true;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || rb == null)
        {
            return;
        }

        bool held = IsGrabbed && CurrentHolder != null;

        rb.isKinematic = held;
        rb.useGravity = !held;

        if (held)
        {
            PlayerGrab grabber = CurrentHolder.GetComponent<PlayerGrab>();
            if (grabber != null && grabber.handPoint != null)
            {
                transform.SetPositionAndRotation(grabber.handPoint.position, grabber.handPoint.rotation);
            }
        }
    }

    public override void Render()
    {
        if (!IsGrabbed || CurrentHolder == null)
        {
            return;
        }

        PlayerGrab grabber = CurrentHolder.GetComponent<PlayerGrab>();
        if (grabber != null && grabber.handPoint != null)
        {
            transform.SetPositionAndRotation(grabber.handPoint.position, grabber.handPoint.rotation);
        }
    }
}