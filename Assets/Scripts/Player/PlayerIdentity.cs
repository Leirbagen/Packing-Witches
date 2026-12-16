using Fusion;
using TMPro;
using UnityEngine;

[System.Serializable]
public class PlayerPalette
{
    public Color labelColor = Color.white;
    public Color[] partColors;
    public Color[] shiftPartColors;
}

public class PlayerIdentity : NetworkBehaviour
{
    public Renderer[] playerRenderers;
    public Renderer[] shiftRenderers;
    public TMP_Text nameLabel;

    public PlayerPalette[] playerPalettes = new PlayerPalette[4];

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

        for (int candidate = 0; candidate < playerPalettes.Length; candidate++)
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
        int paletteIdx = index % playerPalettes.Length;
        PlayerPalette palette = playerPalettes[paletteIdx];

        nameLabel.text = $"Player {index + 1}";
        nameLabel.color = palette.labelColor;

        if (index == 0)
        {
            return;
        }

        ApplyColorsToRenderers(playerRenderers, palette.partColors);

        Color[] colorsForShift = palette.partColors;
        if (palette.shiftPartColors != null && palette.shiftPartColors.Length > 0)
        {
            colorsForShift = palette.shiftPartColors;
        }

        ApplyColorsToRenderers(shiftRenderers, colorsForShift);
    }

    private void ApplyColorsToRenderers(Renderer[] renderers, Color[] colors)
    {
        if (renderers == null || colors == null)
        {
            return;
        }

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && i < colors.Length)
            {
                renderers[i].material.color = colors[i];
            }
        }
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
