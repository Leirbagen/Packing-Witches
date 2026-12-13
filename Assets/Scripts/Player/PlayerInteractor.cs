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

    [Header("Idle Prompts")]
    [SerializeField] private string startShiftLabel = "Start Shift";

    private readonly List<ActionPromptEntry> startShiftPrompts = new List<ActionPromptEntry>();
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

        startShiftPrompts.Clear();
        startShiftPrompts.Add(new ActionPromptEntry
        {
            enabled = true,
            action = RealInputAction.StartDay,
            label = startShiftLabel
        });
    }

    private void Update()
    {
        if (Object == null || !Object.IsValid || !HasInputAuthority)
        {
            return;
        }

        if (ShopTerminal.IsOpen || BoxSealing.IsActive || CandleMolderUI.IsOpen || InputController.Instance == null)
        {
            ClearFocus(false);
            return;
        }

        bool grabPressed = InputController.Instance.GetButtonDown(InputController.Input.GRAB);
        bool dropPressed = InputController.Instance.GetButtonDown(InputController.Input.DROP);
        bool interactPressed = InputController.Instance.GetButtonDown(InputController.Input.INTERACT);
        bool altInteractPressed = InputController.Instance.GetButtonDown(InputController.Input.ALTINTERACT);
        bool restPressed = InputController.Instance.GetButtonDown(InputController.Input.REST);

        if (dropPressed && playerGrab != null && playerGrab.IsHolding)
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
            IInteractable[] interactables = validHit.collider.GetComponentsInParent<IInteractable>();
            IInteractable primaryInteractable = null;
            IInteractable altInteractable = null;

            for (int i = 0; i < interactables.Length; i++)
            {
                IInteractable candidate = interactables[i];
                if (candidate == null)
                {
                    continue;
                }

                if (candidate is MachineUpgrade || candidate is StampPrinter)
                {
                    if (altInteractable == null)
                    {
                        altInteractable = candidate;
                    }
                }
                else if (primaryInteractable == null)
                {
                    primaryInteractable = candidate;
                }
            }

            currentInteractable = primaryInteractable;
            if (currentInteractable == null)
            {
                currentInteractable = altInteractable;
            }

            GrabbableObject grabbable = validHit.collider.GetComponentInParent<GrabbableObject>();

            UpdateFocusUI(validHit.collider.gameObject, grabbable, currentInteractable);

            if (altInteractable != null && altInteractPressed)
            {
                altInteractable.OnInteract(Runner.LocalPlayer);
                return;
            }

            if (primaryInteractable != null)
            {
                string prompt = primaryInteractable.GetInteractionPrompt();
                if (!string.IsNullOrEmpty(prompt))
                {
                    bool isRestZone = primaryInteractable is RestZone;

                    if (isRestZone && restPressed)
                    {
                        primaryInteractable.OnInteract(Runner.LocalPlayer);
                        return;
                    }
                    else if (!isRestZone && interactPressed)
                    {
                        primaryInteractable.OnInteract(Runner.LocalPlayer);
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
            ClearFocus(true);
        }
    }

    private bool ShouldShowStartShiftPrompt()
    {
        if (DayManager.Instance == null || DayManager.Instance.Object == null || !DayManager.Instance.Object.IsValid)
        {
            return false;
        }

        return DayManager.Instance.CurrentPhase == DayPhase.Morning;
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

        bool hasLookTarget = lookPromptsComponent != null
            || (grabbable != null && !grabbable.IsGrabbed)
            || (interactable != null && !string.IsNullOrEmpty(interactable.GetInteractionPrompt()));

        if (ActionPromptsHUD.Instance != null)
        {
            List<ActionPromptEntry> lookList = null;
            if (lookPromptsComponent != null)
            {
                lookList = lookPromptsComponent.onLookPrompts;
            }
            else if (!hasLookTarget && ShouldShowStartShiftPrompt())
            {
                lookList = startShiftPrompts;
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

    private void ClearFocus(bool allowIdlePrompt)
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
            List<ActionPromptEntry> idleLookList = null;
            if (allowIdlePrompt && ShouldShowStartShiftPrompt())
            {
                idleLookList = startShiftPrompts;
            }

            if (isHolding)
            {
                ObjectPrompts heldPromptsComponent = playerGrab.HeldObject.GetComponentInParent<ObjectPrompts>();
                List<ActionPromptEntry> holdList = null;
                if (heldPromptsComponent != null)
                {
                    holdList = heldPromptsComponent.onHoldPrompts;
                }
                ActionPromptsHUD.Instance.SetPrompts(idleLookList, holdList);
            }
            else if (idleLookList != null)
            {
                ActionPromptsHUD.Instance.SetPrompts(idleLookList, null);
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