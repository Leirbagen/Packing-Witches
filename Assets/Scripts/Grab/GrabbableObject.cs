using Fusion;
using System.Collections.Generic;
using UnityEngine;

public class GrabbableObject : NetworkBehaviour, IInteractable, IPromptProvider
{
    protected Rigidbody rb;

    [Networked] public NetworkBool IsGrabbed { get; set; }
    [Networked] public NetworkObject CurrentHolder { get; set; }
    [SerializeField] private Vector3 holdPositionOffset;
    [SerializeField] private Vector3 holdRotationOffset;

    public bool LockPhysics { get; set; }

    protected virtual void Awake()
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
        if (Object == null || !Object.IsValid || IsGrabbed)
        {
            return false;
        }

        if (TryGetComponent(out PackableItem packable))
        {
            if (packable.CarrierBox != null || packable.IsInPackingMode)
            {
                return false;
            }
        }

        return true;
    }

    public string GetInteractionPrompt()
    {
        if (Object == null || !Object.IsValid || IsGrabbed)
        {
            return string.Empty;
        }

        if (TryGetComponent(out PackableItem packable))
        {
            if (packable.CarrierBox != null || packable.IsInPackingMode)
            {
                return string.Empty;
            }
        }

        return "Left Click to grab";
    }

    public void FillDefaultPrompts(List<ActionPromptEntry> lookPrompts, List<ActionPromptEntry> holdPrompts)
    {
        lookPrompts.Add(new ActionPromptEntry
        {
            enabled = true,
            action = RealInputAction.Grab,
            label = "Grab"
        });

        holdPrompts.Add(new ActionPromptEntry
        {
            enabled = true,
            action = RealInputAction.Drop,
            label = "Drop"
        });
    }

    public void OnInteract(PlayerRef interactor)
    {
        if (Object == null || !Object.IsValid || IsGrabbed)
        {
            return;
        }

        if (TryGetComponent(out PackableItem packable))
        {
            if (packable.CarrierBox != null || packable.IsInPackingMode)
            {
                return;
            }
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
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.WakeUp();
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || rb == null)
        {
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

        bool holderIsValid = IsGrabbed && CurrentHolder != null && CurrentHolder.IsValid;
        PlayerGrab grabber = null;

        if (holderIsValid)
        {
            grabber = CurrentHolder.GetComponent<PlayerGrab>();
            if (grabber == null || !grabber.IsHolding || grabber.HeldObject != this)
            {
                holderIsValid = false;
            }
        }

        if (IsGrabbed && !holderIsValid)
        {
            IsGrabbed = false;
            CurrentHolder = null;
            ResetPhysicsOnDrop();
            return;
        }

        bool wasKinematic = rb.isKinematic;
        rb.isKinematic = holderIsValid;
        rb.useGravity = !holderIsValid;

        if (wasKinematic && !holderIsValid)
        {
            rb.WakeUp();
        }

        if (holderIsValid)
        {
            UpdateHoldTransform(grabber);
        }
    }

    public override void Render()
    {
        if (!IsGrabbed || CurrentHolder == null || !CurrentHolder.IsValid)
        {
            return;
        }

        PlayerGrab grabber = CurrentHolder.GetComponent<PlayerGrab>();
        UpdateHoldTransform(grabber);
    }

    private void UpdateHoldTransform(PlayerGrab grabber)
    {
        if (grabber == null || grabber.handPoint == null)
        {
            return;
        }

        transform.SetPositionAndRotation(
            grabber.handPoint.TransformPoint(holdPositionOffset),
            grabber.handPoint.rotation * Quaternion.Euler(holdRotationOffset)
        );
    }
}