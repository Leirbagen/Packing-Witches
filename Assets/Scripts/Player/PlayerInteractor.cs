using Fusion;
using System.Collections.Generic;
using UnityEngine;

public class PlayerInteractor : NetworkBehaviour
{
    public Transform cameraTransform;
    public Camera PlayerCamera
    {
        get
        {
            if (cameraTransform == null)
            {
                return null;
            }
            Camera camera = cameraTransform.GetComponent<Camera>();
            if (camera != null)
            {
                return camera;
            }
            camera = cameraTransform.GetComponentInChildren<Camera>();
            if (camera != null)
            {
                return camera;
            }
            return null;
        }
    }
    public float interactionDistance = 3f;
    public LayerMask interactableLayer;

    private IInteractable currentInteractable;
    private PlayerGrab playerGrab;
    private WorldPromptUI currentGrabbablePrompt;

    private void Awake()
    {
        playerGrab = GetComponentInParent<PlayerGrab>();
        if (playerGrab == null)
        {
            playerGrab = GetComponentInChildren<PlayerGrab>();
        }
    }

    private void Update()
    {
        if (Object == null || !Object.IsValid || !HasInputAuthority)
        {
            return;
        }

        if (ShopTerminal.IsOpen || BoxSealing.IsActive || CandleMolderUI.IsOpen || InputController.Instance == null)
        {
            ClearFocus();
            return;
        }

        bool grabPressed = InputController.Instance.GetButtonDown(InputController.Input.GRAB);
        bool packPressed = InputController.Instance.GetButtonDown(InputController.Input.PACK);
        bool restPressed = InputController.Instance.GetButtonDown(InputController.Input.REST);

        if (grabPressed && playerGrab != null && playerGrab.IsHolding)
        {
            playerGrab.RequestDrop();
            return;
        }

        Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);
        RaycastHit[] hits = Physics.RaycastAll(ray, interactionDistance, interactableLayer);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        RaycastHit validHit = default;
        bool hasValidHit = false;

        foreach (RaycastHit hit in hits)
        {
            if (playerGrab != null && playerGrab.IsHolding && playerGrab.HeldObject != null)
            {
                if (hit.collider.transform.IsChildOf(playerGrab.HeldObject.transform) || hit.collider.gameObject == playerGrab.HeldObject.gameObject)
                {
                    continue;
                }
            }

            if (hit.collider.transform.IsChildOf(transform.root))
            {
                continue;
            }

            validHit = hit;
            hasValidHit = true;
            break;
        }

        if (hasValidHit)
        {
            currentInteractable = validHit.collider.GetComponentInParent<IInteractable>();
            GrabbableObject grabbable = validHit.collider.GetComponentInParent<GrabbableObject>();

            UpdateFocusUI(validHit.collider.gameObject, grabbable, currentInteractable);

            if (currentInteractable != null)
            {
                string prompt = currentInteractable.GetInteractionPrompt();
                if (!string.IsNullOrEmpty(prompt))
                {
                    bool isRestZone = currentInteractable is RestZone;
                    bool usesPackKey = currentInteractable is BoxContainer
                        || currentInteractable is CraftingTable
                        || currentInteractable is CatController
                        || currentInteractable is CatBowl
                        || currentInteractable is RecordingCamera
                        || currentInteractable is StampPrinter
                        || currentInteractable is PotionDispenserSlot
                        || currentInteractable is PackingTable
                        || currentInteractable is CandleMolder;

                    if (isRestZone && restPressed)
                    {
                        currentInteractable.OnInteract(Runner.LocalPlayer);
                        return;
                    }
                    else if (usesPackKey && packPressed)
                    {
                        currentInteractable.OnInteract(Runner.LocalPlayer);
                        return;
                    }
                    else if (!isRestZone && !usesPackKey && grabPressed)
                    {
                        currentInteractable.OnInteract(Runner.LocalPlayer);
                        return;
                    }
                }
            }

            if (playerGrab != null && !playerGrab.IsHolding && grabbable != null && grabPressed)
            {
                playerGrab.RequestGrab(grabbable);
            }
        }
        else
        {
            ClearFocus();
        }
    }

    private void UpdateFocusUI(GameObject hitObject, GrabbableObject grabbable, IInteractable interactable)
    {
        bool isHolding = playerGrab != null && playerGrab.IsHolding && playerGrab.HeldObject != null;

        ObjectPrompts lookPromptsComponent = null;
        ObjectPrompts heldPromptsComponent = null;

        if (isHolding)
        {
            heldPromptsComponent = playerGrab.HeldObject.GetComponentInParent<ObjectPrompts>();
        }
        else
        {
            lookPromptsComponent = hitObject.GetComponentInParent<ObjectPrompts>();
        }

        WorldPromptUI nextPrompt = null;
        if (!isHolding && grabbable != null && !grabbable.IsGrabbed && lookPromptsComponent == null)
        {
            nextPrompt = grabbable.GetComponentInChildren<WorldPromptUI>(true);
        }

        if (currentGrabbablePrompt != nextPrompt)
        {
            if (currentGrabbablePrompt != null)
            {
                currentGrabbablePrompt.gameObject.SetActive(false);
            }

            currentGrabbablePrompt = nextPrompt;

            if (currentGrabbablePrompt != null)
            {
                currentGrabbablePrompt.gameObject.SetActive(true);
            }
        }

        if (ActionPromptsHUD.Instance != null)
        {
            List<ActionPromptEntry> lookList = null;
            if (lookPromptsComponent != null)
            {
                lookList = lookPromptsComponent.onLookPrompts;
            }

            List<ActionPromptEntry> holdList = null;
            if (heldPromptsComponent != null)
            {
                holdList = heldPromptsComponent.onHoldPrompts;
            }

            ActionPromptsHUD.Instance.SetPrompts(lookList, holdList);
        }

        if (TargetUI.Instance == null)
        {
            return;
        }

        if (isHolding)
        {
            string heldName = GetDisplayName(playerGrab.HeldObject.gameObject);

            if (interactable is PotionDispenserSlot slot)
            {
                string prompt = slot.GetInteractionPrompt();
                if (!string.IsNullOrEmpty(prompt))
                {
                    TargetUI.Instance.SetHeldTarget($"{heldName}\n{prompt}", TargetType.Interactable);
                    return;
                }
            }

            bool canInteractWithHit = interactable != null && !string.IsNullOrEmpty(interactable.GetInteractionPrompt());
            TargetType crosshairType = TargetType.None;
            if (canInteractWithHit)
            {
                crosshairType = TargetType.Interactable;
            }

            TargetUI.Instance.SetHeldTarget(heldName, crosshairType);
            return;
        }

        if (grabbable != null && !grabbable.IsGrabbed)
        {
            TargetUI.Instance.SetTarget(GetDisplayName(grabbable.gameObject), TargetType.Grabbable);
        }
        else if (interactable is PotionDispenserSlot slot && !string.IsNullOrEmpty(slot.GetInteractionPrompt()))
        {
            TargetUI.Instance.SetTarget(slot.GetInteractionPrompt(), TargetType.Interactable);
        }
        else if (interactable != null && !string.IsNullOrEmpty(interactable.GetInteractionPrompt()))
        {
            TargetUI.Instance.SetTarget(GetDisplayName(hitObject), TargetType.Interactable);
        }
        else
        {
            TargetUI.Instance.ClearTarget();
        }
    }

    private string GetDisplayName(GameObject target)
    {
        PotionDispenser dispenser = target.GetComponentInParent<PotionDispenser>();
        if (dispenser != null)
        {
            return dispenser.stationName;
        }

        PackableItem item = target.GetComponentInParent<PackableItem>();
        if (item != null && item.productData != null && !string.IsNullOrEmpty(item.productData.productName))
        {
            return item.productData.productName;
        }

        CraftingTable table = target.GetComponentInParent<CraftingTable>();
        if (table != null && !string.IsNullOrEmpty(table.stationName))
        {
            return table.stationName;
        }

        MachineBreakdown machine = target.GetComponentInParent<MachineBreakdown>();
        if (machine != null && !string.IsNullOrEmpty(machine.machineName))
        {
            return machine.machineName;
        }

        return target.transform.root.name.Replace("(Clone)", "").Trim();
    }

    private void ClearFocus()
    {
        currentInteractable = null;

        if (currentGrabbablePrompt != null)
        {
            currentGrabbablePrompt.gameObject.SetActive(false);
            currentGrabbablePrompt = null;
        }

        bool isHolding = playerGrab != null && playerGrab.IsHolding && playerGrab.HeldObject != null;

        if (ActionPromptsHUD.Instance != null)
        {
            if (isHolding)
            {
                ObjectPrompts heldPromptsComponent = playerGrab.HeldObject.GetComponentInParent<ObjectPrompts>();
                List<ActionPromptEntry> holdList = null;
                if (heldPromptsComponent != null)
                {
                    holdList = heldPromptsComponent.onHoldPrompts;
                }
                ActionPromptsHUD.Instance.SetPrompts(null, holdList);
            }
            else
            {
                ActionPromptsHUD.Instance.ClearPrompts();
            }
        }

        if (TargetUI.Instance == null)
        {
            return;
        }

        if (isHolding)
        {
            TargetUI.Instance.SetHeldTarget(GetDisplayName(playerGrab.HeldObject.gameObject), TargetType.None);
        }
        else
        {
            TargetUI.Instance.ClearTarget();
        }
    }
}