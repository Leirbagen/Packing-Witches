using UnityEngine;

public class QuickOrdersToggle : MonoBehaviour
{
    [SerializeField] private GameObject ordersPanel;

    private void Awake()
    {
        if (ordersPanel != null)
        {
            ordersPanel.SetActive(false);
        }
    }

    private void Update()
    {
        if (ordersPanel == null || InputController.Instance == null)
        {
            return;
        }

        if (ShopTerminal.IsOpen || BoxSealing.IsActive || CandleMolderUI.IsOpen)
        {
            if (ordersPanel.activeSelf)
            {
                ordersPanel.SetActive(false);
            }
            return;
        }

        if (InputController.Instance.GetButtonDown(InputController.Input.ORDERS))
        {
            ordersPanel.SetActive(!ordersPanel.activeSelf);
        }
    }
}