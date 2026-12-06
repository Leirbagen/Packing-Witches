using Fusion;
using UnityEngine;

public class PotionDispenserSlot : MonoBehaviour, IInteractable
{
    public PotionDispenser dispenser;
    public int slotIndex;

    public string GetInteractionPrompt()
    {
        return dispenser.GetSlotPrompt(slotIndex);
    }

    public void OnInteract(PlayerRef interactor)
    {
        dispenser.InteractWithSlot(interactor, slotIndex);
    }
}