using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ActionPromptsHUD : MonoBehaviour
{
    public static ActionPromptsHUD Instance { get; private set; }

    [Serializable]
    public struct ActionSpriteMapping
    {
        public RealInputAction action;
        public Sprite sprite;
    }

    [Header("UI")]
    [SerializeField] private Transform rowsContainer;
    [SerializeField] private GameObject rowPrefab;

    [Header("Action Sprites")]
    [SerializeField] private List<ActionSpriteMapping> actionSprites = new List<ActionSpriteMapping>();

    private readonly List<GameObject> spawnedRows = new List<GameObject>();
    private readonly List<ActionPromptEntry> activeBuffer = new List<ActionPromptEntry>();
    private readonly List<ActionPromptEntry> displayedEntries = new List<ActionPromptEntry>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public void SetPrompts(List<ActionPromptEntry> lookPrompts, List<ActionPromptEntry> holdPrompts)
    {
        activeBuffer.Clear();

        if (lookPrompts != null)
        {
            for (int i = 0; i < lookPrompts.Count; i++)
            {
                if (lookPrompts[i].enabled)
                {
                    activeBuffer.Add(lookPrompts[i]);
                }
            }
        }

        if (holdPrompts != null)
        {
            for (int i = 0; i < holdPrompts.Count; i++)
            {
                if (holdPrompts[i].enabled)
                {
                    activeBuffer.Add(holdPrompts[i]);
                }
            }
        }

        if (activeBuffer.Count == 0)
        {
            ClearPrompts();
            return;
        }

        if (IsSameAsDisplayed(activeBuffer))
        {
            return;
        }

        displayedEntries.Clear();
        for (int i = 0; i < activeBuffer.Count; i++)
        {
            displayedEntries.Add(activeBuffer[i]);
        }

        RebuildRows();
    }

    public void ClearPrompts()
    {
        if (displayedEntries.Count == 0 && spawnedRows.Count == 0)
        {
            return;
        }

        displayedEntries.Clear();

        for (int i = 0; i < spawnedRows.Count; i++)
        {
            if (spawnedRows[i] != null)
            {
                Destroy(spawnedRows[i]);
            }
        }

        spawnedRows.Clear();
    }

    private bool IsSameAsDisplayed(List<ActionPromptEntry> candidate)
    {
        if (candidate.Count != displayedEntries.Count)
        {
            return false;
        }

        for (int i = 0; i < candidate.Count; i++)
        {
            if (candidate[i].action != displayedEntries[i].action || candidate[i].label != displayedEntries[i].label)
            {
                return false;
            }
        }

        return true;
    }

    private void RebuildRows()
    {
        for (int i = 0; i < spawnedRows.Count; i++)
        {
            if (spawnedRows[i] != null)
            {
                Destroy(spawnedRows[i]);
            }
        }

        spawnedRows.Clear();

        for (int i = 0; i < displayedEntries.Count; i++)
        {
            GameObject row = Instantiate(rowPrefab, rowsContainer);
            spawnedRows.Add(row);

            Image iconImage = row.GetComponentInChildren<Image>();
            if (iconImage != null)
            {
                iconImage.sprite = GetSpriteForAction(displayedEntries[i].action);
            }

            TextMeshProUGUI labelText = row.GetComponentInChildren<TextMeshProUGUI>();
            if (labelText != null)
            {
                labelText.text = displayedEntries[i].label;
            }
        }
    }

    private Sprite GetSpriteForAction(RealInputAction action)
    {
        for (int i = 0; i < actionSprites.Count; i++)
        {
            if (actionSprites[i].action == action)
            {
                return actionSprites[i].sprite;
            }
        }

        return null;
    }
}