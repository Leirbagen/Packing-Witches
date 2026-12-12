using UnityEngine;

public class PackingTableView : MonoBehaviour
{
    public Camera topCamera;
    public GameObject tapeObject;
    public GameObject panel;
    public LayerMask tapeLayer;

    [Header("Gameplay HUD to Hide")]
    [SerializeField] private GameObject[] hudObjectsToHide;

    public void Show()
    {
        topCamera.gameObject.SetActive(true);
        topCamera.enabled = true;

        SetGameplayHudVisible(false);

        if (panel != null)
        {
            panel.SetActive(true);
        }
        if (tapeObject != null)
        {
            tapeObject.SetActive(true);
        }
    }

    public void Hide()
    {
        topCamera.enabled = false;
        topCamera.gameObject.SetActive(false);

        SetGameplayHudVisible(true);

        if (panel != null)
        {
            panel.SetActive(false);
        }
        if (tapeObject != null)
        {
            tapeObject.SetActive(false);
        }
    }

    private void SetGameplayHudVisible(bool visible)
    {
        if (hudObjectsToHide == null)
        {
            return;
        }

        for (int i = 0; i < hudObjectsToHide.Length; i++)
        {
            if (hudObjectsToHide[i] != null)
            {
                hudObjectsToHide[i].SetActive(visible);
            }
        }
    }

    public void OnCloseButton()
    {
        if (BoxSealing.Current != null)
        {
            BoxSealing.Current.ToggleBox();
        }
    }

    public void OnExitButton()
    {
        if (BoxSealing.Current != null)
        {
            BoxSealing.Current.End();
        }
    }
}