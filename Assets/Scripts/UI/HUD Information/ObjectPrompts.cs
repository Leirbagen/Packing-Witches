using System.Collections.Generic;
using UnityEngine;

public class ObjectPrompts : MonoBehaviour
{
    [Header("Aiming")]
    public List<ActionPromptEntry> onLookPrompts = new List<ActionPromptEntry>();

    [Header("Holding")]
    public List<ActionPromptEntry> onHoldPrompts = new List<ActionPromptEntry>();

    private void Reset()
    {
        DetectRealActions();
    }

    [ContextMenu("Detect actions")]
    public void DetectRealActions()
    {
        onLookPrompts.Clear();
        onHoldPrompts.Clear();

        IPromptProvider[] providers = GetComponents<IPromptProvider>();
        for (int i = 0; i < providers.Length; i++)
        {
            providers[i].FillDefaultPrompts(onLookPrompts, onHoldPrompts);
        }
    }
}