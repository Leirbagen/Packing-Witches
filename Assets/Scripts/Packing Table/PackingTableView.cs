using UnityEngine;

public class PackingTableView : MonoBehaviour
{
    public Camera topCamera;
    public GameObject tapeObject;
    public GameObject panel;
    public LayerMask tapeLayer;

    public void Show()
    {
        topCamera.gameObject.SetActive(true);
        topCamera.enabled = true;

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

        if (panel != null)
        {
            panel.SetActive(false);
        }
        if (tapeObject != null)
        {
            tapeObject.SetActive(false);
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
