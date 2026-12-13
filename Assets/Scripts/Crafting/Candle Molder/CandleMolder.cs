using System;
using Fusion;
using UnityEngine;

public enum CandleColor
{
    Black,
    Red,
    White
}

[Serializable]
public struct CandleRecipeOption
{
    public ProductData moldProduct;
    public CandleColor color;
    public ProductData resultProduct;
    public NetworkPrefabRef resultCandlePrefab;
    public float coolTime;
}

[Serializable]
public struct MoldVisualOption
{
    public ProductData moldProduct;
    public GameObject visualPrefab;
}

public class CandleMolder : NetworkBehaviour, IInteractable
{
    [Header("Configuration")]
    public string stationName = "Candle Molder";
    public ProductData rawWaxProduct;
    public int chargesPerWaxBlock = 1;
    public CandleRecipeOption[] candleOptions;
    public MoldVisualOption[] moldVisuals;

    [Header("Visuals")]
    public Transform outputPoint;
    public Transform moldVisualPoint;
    public WorldPromptUI worldPrompt;

    [Networked] public int WaxCharges { get; set; }
    [Networked] public int LoadedMoldId { get; set; } = -1;
    [Networked] public NetworkBool IsProcessing { get; set; }
    [Networked] private int ProcessingRecipeIndex { get; set; } = -1;
    [Networked] public TickTimer ProcessTimer { get; set; }

    private MachineBreakdown breakdown;
    private MachineUpgrade upgrade;
    private GameObject currentMoldVisualInstance;
    private int currentVisualMoldId = -1;

    private void Awake()
    {
        breakdown = GetComponent<MachineBreakdown>();
        upgrade = GetComponent<MachineUpgrade>();
    }

    public override void Spawned()
    {
        if (HasStateAuthority)
        {
            WaxCharges = 0;
            LoadedMoldId = -1;
            IsProcessing = false;
            ProcessingRecipeIndex = -1;
        }
    }

    private bool IsMachineBroken()
    {
        return breakdown != null && breakdown.Object != null && breakdown.Object.IsValid && breakdown.IsBroken;
    }

    public string GetLoadedMoldName()
    {
        if (LoadedMoldId == -1) return "None";

        for (int i = 0; i < candleOptions.Length; i++)
        {
            if (candleOptions[i].moldProduct != null && candleOptions[i].moldProduct.id == LoadedMoldId)
            {
                return candleOptions[i].moldProduct.productName;
            }
        }

        return "Unknown Mold";
    }

    public ProductData GetResultProductForColor(CandleColor color)
    {
        int index = FindRecipeIndex(LoadedMoldId, color);
        if (index >= 0)
        {
            return candleOptions[index].resultProduct;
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
            return $"{stationName} cooling... {remaining:F1}s{upgradeLine}";
        }

        if (WaxCharges > 0 && LoadedMoldId != -1)
        {
            return $"{stationName}\nWax: {WaxCharges} | Mold: {GetLoadedMoldName()}\n[E] Select Color{upgradeLine}";
        }

        string waxStatus = "Wax: Needed";
        if (WaxCharges > 0)
        {
            waxStatus = $"Wax: {WaxCharges}";
        }

        string moldStatus = "Mold: Needed";
        if (LoadedMoldId != -1)
        {
            moldStatus = $"Mold: {GetLoadedMoldName()}";
        }

        return $"{stationName}\n{waxStatus} | {moldStatus}\n[E] Place Wax or Mold{upgradeLine}";
    }

    public void OnInteract(PlayerRef interactor)
    {
        if (Object == null || !Object.IsValid || IsMachineBroken() || IsProcessing) return;

        PlayerGrab localGrab = FindPlayerGrab(interactor);
        bool isHoldingItem = localGrab != null && localGrab.IsHolding && localGrab.HeldObject != null;

        if (!isHoldingItem)
        {
            if (WaxCharges > 0 && LoadedMoldId != -1)
            {
                if (CandleMolderUI.Instance != null)
                {
                    CandleMolderUI.Instance.Open(this);
                }
            }
            else if (worldPrompt != null)
            {
                worldPrompt.ShowTemporaryMessage("<color=#FFA500>Load Raw Wax and a Mold first!</color>");
            }
            return;
        }

        RPC_TryLoadItem(interactor);
    }

    public void RequestCraftWithColor(CandleColor selectedColor)
    {
        if (Object == null || !Object.IsValid || IsMachineBroken() || IsProcessing) return;
        RPC_StartMolding((int)selectedColor);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_TryLoadItem(PlayerRef interactor)
    {
        if (IsMachineBroken() || IsProcessing) return;

        PlayerGrab playerGrab = FindPlayerGrab(interactor);
        if (playerGrab == null || !playerGrab.IsHolding || playerGrab.HeldObject == null) return;

        PackableItem heldItem = playerGrab.HeldObject.GetComponent<PackableItem>();
        if (heldItem == null || heldItem.productData == null) return;

        int itemId = heldItem.productData.id;

        if (rawWaxProduct != null && itemId == rawWaxProduct.id)
        {
            WaxCharges += chargesPerWaxBlock;
            ConsumeHeldObject(playerGrab);
            RPC_BroadcastMessage($"<color=#00FFFF>Loaded Raw Wax (Charges: {WaxCharges})</color>");
            return;
        }

        if (IsValidMold(itemId))
        {
            if (LoadedMoldId != -1)
            {
                RPC_BroadcastMessage("<color=#FFA500>Mold already placed!</color>");
                return;
            }

            LoadedMoldId = itemId;
            ConsumeHeldObject(playerGrab);
            RPC_BroadcastMessage($"<color=#00FFFF>Placed {heldItem.productData.productName}</color>");
            return;
        }

        RPC_BroadcastMessage("<color=#FFA500>Use Raw Wax or a Candle Mold</color>");
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_StartMolding(int colorIndex)
    {
        if (IsMachineBroken() || IsProcessing || WaxCharges <= 0 || LoadedMoldId == -1) return;

        CandleColor chosenColor = (CandleColor)colorIndex;
        int recipeIndex = FindRecipeIndex(LoadedMoldId, chosenColor);

        if (recipeIndex < 0)
        {
            RPC_BroadcastMessage($"<color=#FF4444>No recipe for this mold + {chosenColor}!</color>");
            return;
        }

        WaxCharges -= 1;

        float finalTime = candleOptions[recipeIndex].coolTime;
        if (upgrade != null && upgrade.Object != null && upgrade.Object.IsValid)
        {
            finalTime *= upgrade.GetProcessTimeMultiplier();
        }

        ProcessingRecipeIndex = recipeIndex;
        IsProcessing = true;
        ProcessTimer = TickTimer.CreateFromSeconds(Runner, finalTime);
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || IsMachineBroken()) return;

        if (IsProcessing && ProcessTimer.Expired(Runner))
        {
            IsProcessing = false;
            LoadedMoldId = -1;

            if (ProcessingRecipeIndex >= 0 && ProcessingRecipeIndex < candleOptions.Length)
            {
                NetworkPrefabRef prefab = candleOptions[ProcessingRecipeIndex].resultCandlePrefab;
                if (prefab.IsValid)
                {
                    Runner.Spawn(prefab, outputPoint.position, outputPoint.rotation);

                    string finalName = candleOptions[ProcessingRecipeIndex].resultProduct != null
                        ? candleOptions[ProcessingRecipeIndex].resultProduct.productName
                        : "Candle";

                    RPC_BroadcastMessage($"<color=#44FF44>{finalName} ready!</color>");
                }
            }

            ProcessingRecipeIndex = -1;
        }
    }

    public override void Render()
    {
        if (Object == null || !Object.IsValid || moldVisualPoint == null) return;

        if (LoadedMoldId != currentVisualMoldId)
        {
            currentVisualMoldId = LoadedMoldId;

            if (currentMoldVisualInstance != null)
            {
                Destroy(currentMoldVisualInstance);
                currentMoldVisualInstance = null;
            }

            if (currentVisualMoldId != -1)
            {
                GameObject prefab = FindMoldVisualPrefab(currentVisualMoldId);
                if (prefab != null)
                {
                    currentMoldVisualInstance = Instantiate(prefab, moldVisualPoint.position, moldVisualPoint.rotation, moldVisualPoint);
                }
            }
        }
    }

    private GameObject FindMoldVisualPrefab(int moldId)
    {
        if (moldVisuals == null) return null;

        for (int i = 0; i < moldVisuals.Length; i++)
        {
            if (moldVisuals[i].moldProduct != null && moldVisuals[i].moldProduct.id == moldId)
            {
                return moldVisuals[i].visualPrefab;
            }
        }
        return null;
    }

    private bool IsValidMold(int productId)
    {
        for (int i = 0; i < candleOptions.Length; i++)
        {
            if (candleOptions[i].moldProduct != null && candleOptions[i].moldProduct.id == productId)
            {
                return true;
            }
        }
        return false;
    }

    private int FindRecipeIndex(int moldId, CandleColor color)
    {
        for (int i = 0; i < candleOptions.Length; i++)
        {
            if (candleOptions[i].moldProduct != null &&
                candleOptions[i].moldProduct.id == moldId &&
                candleOptions[i].color == color)
            {
                return i;
            }
        }
        return -1;
    }

    private void ConsumeHeldObject(PlayerGrab playerGrab)
    {
        GrabbableObject itemToDestroy = playerGrab.HeldObject;
        playerGrab.RequestDrop();
        Runner.Despawn(itemToDestroy.Object);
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

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_BroadcastMessage(string msg)
    {
        if (worldPrompt != null)
        {
            worldPrompt.ShowTemporaryMessage(msg);
        }
    }
}