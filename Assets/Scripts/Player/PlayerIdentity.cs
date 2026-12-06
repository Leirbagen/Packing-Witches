using Fusion;
using TMPro;
using UnityEngine;

public class PlayerIdentity : NetworkBehaviour
{
    public Renderer[] playerRenderers;
    public TMP_Text nameLabel;

    public Color[] playerColors = new Color[]
    {
        Color.red,
        Color.blue, 
        Color.green, 
        Color.yellow  
    };

    [Networked] public int PlayerIndex { get; set; } = -1;

    private int lastAppliedIndex = -1;

    public override void Spawned()
    {
        if (HasStateAuthority)
        {
            PlayerIndex = GetAvailablePlayerIndex();
        }

        if (HasInputAuthority)
        {
            nameLabel.gameObject.SetActive(false);
        }
    }

    private int GetAvailablePlayerIndex()
    {
        PlayerIdentity[] allPlayers = FindObjectsByType<PlayerIdentity>(FindObjectsSortMode.None);

        for (int candidate = 0; candidate < playerColors.Length; candidate++)
        {
            bool isTaken = false;
            for (int i = 0; i < allPlayers.Length; i++)
            {
                if (allPlayers[i] != this && allPlayers[i].PlayerIndex == candidate)
                {
                    isTaken = true;
                    break;
                }
            }

            if (!isTaken)
            {
                return candidate;
            }
        }

        return 0;
    }

    public override void Render()
    {
        if (PlayerIndex < 0 || PlayerIndex == lastAppliedIndex)
        {
            return;
        }

        ApplyIdentity(PlayerIndex);
        lastAppliedIndex = PlayerIndex;
    }

    private void ApplyIdentity(int index)
    {
        int colorIdx = index % playerColors.Length;
        Color assignedColor = playerColors[colorIdx];

        for (int i = 0; i < playerRenderers.Length; i++)
        {
            playerRenderers[i].material.color = assignedColor;
        }

        nameLabel.text = $"Player {index + 1}";
        nameLabel.color = assignedColor;
    }

    private void LateUpdate()
    {
        if (!nameLabel.gameObject.activeSelf || Camera.main == null)
        {
            return;
        }

        nameLabel.transform.rotation = Camera.main.transform.rotation;
    }
}