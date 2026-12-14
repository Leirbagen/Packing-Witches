using UnityEngine;

public class PackingTableView : MonoBehaviour
{
    public Camera topCamera;
    public Camera sideCamera;
    public GameObject tapeObject;
    public GameObject panel;
    public LayerMask tapeLayer;
    public LayerMask shelfLayer;
    public PackingControlsUI controlsUI;

    [Header("Gameplay HUD to Hide")]
    [SerializeField] private GameObject[] hudObjectsToHide;
    private bool sideActive;
    public bool isSideActive
    {
        get { return sideActive && sideCamera != null; }
    }
    public Camera ActiveCamera
    {
        get
        {
            if (sideActive && sideCamera != null)
            {
                return sideCamera;
            }
            return topCamera;
        }
    }

    private void Awake()
    {
        sideActive = false;
        ApplyCameras(false);
        if (panel != null)
        {
            panel.SetActive(false);
        }
        if (tapeObject != null)
        {
            tapeObject.SetActive(true);
        }
    }

    public void Show()
    {
        sideActive = false;
        ApplyCameras(true);
        SetGameplayHudVisible(false);

        if (panel != null)
        {
            panel.SetActive(true);
        }
        if (tapeObject != null)
        {
            tapeObject.SetActive(true);
        }
        if (controlsUI != null)
        {
            controlsUI.ResetState();
        }
    }

    public void Hide()
    {
        ApplyCameras(false);
        SetGameplayHudVisible(true);

        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    public void ToggleView()
    {
        if (sideCamera == null)
        {
            return;
        }
        sideActive = !sideActive;
        ApplyCameras(true);
    }

    private void ApplyCameras(bool visible)
    {
        bool topOn = visible && !sideActive;
        bool sideOn = visible && sideActive;

        topCamera.gameObject.SetActive(topOn);
        topCamera.enabled = topOn;

        if (sideCamera != null)
        {
            sideCamera.gameObject.SetActive(sideOn);
            sideCamera.enabled = sideOn;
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

    public void OnChangeViewButton()
    {
        ToggleView();
    }
}