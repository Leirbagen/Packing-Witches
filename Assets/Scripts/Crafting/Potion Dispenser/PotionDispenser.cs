using System;
using Fusion;
using UnityEngine;

[Serializable]
public struct PotionTankOption
{
    public string potionName;
    public ProductData gallonProduct;
    public NetworkPrefabRef resultPotionPrefab;
    public Color liquidColor;
    public float fillTime;
}

public class PotionDispenser : NetworkBehaviour, IInteractable
{
    [Header("Configuration")]
    public string stationName = "Potion Dispenser";
    public ProductData emptyBottleProduct;
    public PotionTankOption[] potionOptions;
    public int chargesPerGallon = 5;
    public int[] slotsPerLevel = new int[] { 2, 3, 4 };

    [Header("Slot Colors")]
    public Color lockedSlotColor = Color.black;
    public Color emptySlotColor = Color.white;

    [Header("Visuals & Positions")]
    public Transform[] fillPoints;
    public Transform outputPoint;
    public GameObject fillingBottleVisual;
    public Renderer[] tankLiquidRenderers;
    public WorldPromptUI worldPrompt;

    [Networked, Capacity(4)] public NetworkArray<int> SlotPotionIndices => default;
    [Networked, Capacity(4)] public NetworkArray<int> SlotCharges => default;
    [Networked] public NetworkBool IsProcessing { get; set; }
    [Networked] public int ProcessingSlotIndex { get; set; }
    [Networked] private int ProcessingPotionIndex { get; set; }
    [Networked] public TickTimer ProcessTimer { get; set; }

    private MachineBreakdown breakdown;
    private MachineUpgrade upgrade;

    private void Awake()
    {
        breakdown = GetComponent<MachineBreakdown>();
        upgrade = GetComponent<MachineUpgrade>();
        fillingBottleVisual.SetActive(false);
    }

    public override void Spawned()
    {
        if (HasStateAuthority)
        {
            for (int i = 0; i < SlotPotionIndices.Length; i++)
            {
                SlotPotionIndices.Set(i, -1);
                SlotCharges.Set(i, 0);
            }
        }
    }

    private int GetUnlockedSlotCount()
    {
        int levelIndex = 0;
        if (upgrade != null && upgrade.Object != null && upgrade.Object.IsValid)
        {
            levelIndex = Mathf.Clamp(upgrade.CurrentLevel - 1, 0, slotsPerLevel.Length - 1);
        }

        return Mathf.Min(slotsPerLevel[levelIndex], SlotPotionIndices.Length);
    }

    private bool IsMachineBroken()
    {
        return breakdown != null && breakdown.Object != null && breakdown.Object.IsValid && breakdown.IsBroken;
    }

    public string GetSlotPrompt(int slotIndex)
    {
        if (Object == null || !Object.IsValid)
        {
            return string.Empty;
        }

        if (IsMachineBroken())
        {
            return breakdown.GetBrokenPrompt();
        }

        string upgradeLine = string.Empty;
        if (upgrade != null)
        {
            string prompt = upgrade.GetUpgradePrompt();
            if (!string.IsNullOrEmpty(prompt))
            {
                upgradeLine = "\n" + prompt;
            }
        }

        if (IsProcessing)
        {
            float remaining = 0f;
            float? timerValue = ProcessTimer.RemainingTime(Runner);
            if (timerValue.HasValue)
            {
                remaining = timerValue.Value;
            }

            return $"{stationName} filling... {remaining:F1}s{upgradeLine}";
        }

        int unlockedSlots = GetUnlockedSlotCount();
        if (slotIndex >= unlockedSlots)
        {
            return $"Slot {slotIndex + 1} [LOCKED - Upgrade machine]{upgradeLine}";
        }

        int potionIdx = SlotPotionIndices[slotIndex];
        int charges = SlotCharges[slotIndex];

        if (potionIdx >= 0 && potionIdx < potionOptions.Length && charges > 0)
        {
            return $"Slot {slotIndex + 1}: {potionOptions[potionIdx].potionName} ({charges} left)\n" +
                   "Hold Empty Bottle + [F] to fill" + upgradeLine;
        }

        return $"Slot {slotIndex + 1}: Empty\nHold Gallon + [F] to load" + upgradeLine;
    }

    public void InteractWithSlot(PlayerRef interactor, int slotIndex)
    {
        if (Object == null || !Object.IsValid || IsMachineBroken() || IsProcessing)
        {
            return;
        }

        RPC_InteractWithSlot(interactor, slotIndex);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_InteractWithSlot(PlayerRef interactor, int slotIndex)
    {
        if (IsMachineBroken() || IsProcessing)
        {
            return;
        }

        if (slotIndex < 0 || slotIndex >= GetUnlockedSlotCount())
        {
            RPC_BroadcastMessage("<color=#FF4444>Slot locked! Upgrade machine first.</color>");
            return;
        }

        PlayerGrab playerGrab = FindPlayerGrab(interactor);
        if (playerGrab == null || !playerGrab.IsHolding || playerGrab.HeldObject == null)
        {
            return;
        }

        PackableItem heldItem = playerGrab.HeldObject.GetComponent<PackableItem>();
        if (heldItem == null || heldItem.productData == null)
        {
            return;
        }

        if (heldItem.productData.id == emptyBottleProduct.id)
        {
            TryStartFilling(playerGrab, slotIndex);
            return;
        }

        int gallonOptionIndex = FindGallonOptionIndex(heldItem.productData.id);
        if (gallonOptionIndex >= 0)
        {
            TryLoadGallon(playerGrab, slotIndex, gallonOptionIndex);
            return;
        }

        RPC_BroadcastMessage("<color=#FFA500>Use a Potion Gallon or an Empty Bottle</color>");
    }

    private void TryLoadGallon(PlayerGrab playerGrab, int slotIndex, int optionIndex)
    {
        int currentPotion = SlotPotionIndices[slotIndex];
        int currentCharges = SlotCharges[slotIndex];

        if (currentPotion != -1 && currentCharges > 0 && currentPotion != optionIndex)
        {
            RPC_BroadcastMessage("<color=#FF4444>This slot already has a different potion!</color>");
            return;
        }

        SlotPotionIndices.Set(slotIndex, optionIndex);
        SlotCharges.Set(slotIndex, currentCharges + chargesPerGallon);

        ConsumeHeldObject(playerGrab);
        RPC_BroadcastMessage($"<color=#00FFFF>Loaded {potionOptions[optionIndex].potionName} in Slot {slotIndex + 1}</color>");
    }

    private void TryStartFilling(PlayerGrab playerGrab, int slotIndex)
    {
        int potionIndex = SlotPotionIndices[slotIndex];
        int charges = SlotCharges[slotIndex];

        if (potionIndex < 0 || charges <= 0)
        {
            RPC_BroadcastMessage("<color=#FF4444>This slot is empty! Load a gallon first.</color>");
            return;
        }

        ConsumeHeldObject(playerGrab);

        int remainingCharges = charges - 1;
        SlotCharges.Set(slotIndex, remainingCharges);
        if (remainingCharges <= 0)
        {
            SlotPotionIndices.Set(slotIndex, -1);
        }

        float finalTime = potionOptions[potionIndex].fillTime;
        if (upgrade != null && upgrade.Object != null && upgrade.Object.IsValid)
        {
            finalTime = finalTime * upgrade.GetProcessTimeMultiplier();
        }

        ProcessingSlotIndex = slotIndex;
        ProcessingPotionIndex = potionIndex;
        IsProcessing = true;
        ProcessTimer = TickTimer.CreateFromSeconds(Runner, finalTime);
    }

    private void ConsumeHeldObject(PlayerGrab playerGrab)
    {
        GrabbableObject itemToDestroy = playerGrab.HeldObject;
        playerGrab.RequestDrop();
        Runner.Despawn(itemToDestroy.Object);
    }

    private int FindGallonOptionIndex(int productId)
    {
        for (int i = 0; i < potionOptions.Length; i++)
        {
            if (potionOptions[i].gallonProduct.id == productId)
            {
                return i;
            }
        }

        return -1;
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || IsMachineBroken())
        {
            return;
        }

        if (IsProcessing && ProcessTimer.Expired(Runner))
        {
            IsProcessing = false;

            if (ProcessingPotionIndex >= 0 && ProcessingPotionIndex < potionOptions.Length)
            {
                NetworkPrefabRef prefab = potionOptions[ProcessingPotionIndex].resultPotionPrefab;
                if (prefab.IsValid)
                {
                    Runner.Spawn(prefab, outputPoint.position, outputPoint.rotation);
                    RPC_BroadcastMessage("<color=#44FF44>Potion ready!</color>");
                }
            }
        }
    }

    public override void Render()
    {
        if (Object == null || !Object.IsValid)
        {
            return;
        }

        if (IsProcessing)
        {
            Transform targetFillPoint = fillPoints[ProcessingSlotIndex];
            fillingBottleVisual.transform.SetPositionAndRotation(targetFillPoint.position, targetFillPoint.rotation);
            if (!fillingBottleVisual.activeSelf)
            {
                fillingBottleVisual.SetActive(true);
            }
        }
        else if (fillingBottleVisual.activeSelf)
        {
            fillingBottleVisual.SetActive(false);
        }

        int unlockedSlots = GetUnlockedSlotCount();
        for (int i = 0; i < tankLiquidRenderers.Length; i++)
        {
            if (i >= unlockedSlots)
            {
                tankLiquidRenderers[i].material.color = lockedSlotColor;
            }
            else if (SlotPotionIndices[i] >= 0 && SlotCharges[i] > 0)
            {
                tankLiquidRenderers[i].material.color = potionOptions[SlotPotionIndices[i]].liquidColor;
            }
            else
            {
                tankLiquidRenderers[i].material.color = emptySlotColor;
            }
        }
    }

    private PlayerGrab FindPlayerGrab(PlayerRef playerRef)
    {
        NetworkObject playerObj = Runner.GetPlayerObject(playerRef);
        if (playerObj != null && playerObj.TryGetComponent(out PlayerGrab playerGrab))
        {
            return playerGrab;
        }

        foreach (PlayerGrab grabber in FindObjectsByType<PlayerGrab>(FindObjectsSortMode.None))
        {
            if (grabber.Object != null && grabber.Object.InputAuthority == playerRef)
            {
                return grabber;
            }
        }

        return null;
    }
    public string GetInteractionPrompt()
    {
        if (Object == null || !Object.IsValid)
        {
            return string.Empty;
        }

        if (IsMachineBroken())
        {
            return breakdown.GetBrokenPrompt();
        }

        string upgradeLine = string.Empty;
        if (upgrade != null)
        {
            string prompt = upgrade.GetUpgradePrompt();
            if (!string.IsNullOrEmpty(prompt))
            {
                upgradeLine = "\n" + prompt;
            }
        }

        if (IsProcessing)
        {
            float remaining = 0f;
            float? timerValue = ProcessTimer.RemainingTime(Runner);
            if (timerValue.HasValue)
            {
                remaining = timerValue.Value;
            }

            return $"{stationName} filling... {remaining:F1}s{upgradeLine}";
        }

        return $"{stationName}{upgradeLine}";
    }

    public void OnInteract(PlayerRef interactor)
    {
        // on potion dispenser slot
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_BroadcastMessage(string msg)
    {
        worldPrompt.ShowTemporaryMessage(msg);
    }
}