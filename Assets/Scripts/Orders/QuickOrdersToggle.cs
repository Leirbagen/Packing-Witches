using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class QuickOrdersToggle : MonoBehaviour
{
    [SerializeField] private GameObject ordersPanel;
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private float scrollSpeed = 60f;

    private void Awake()
    {
        if (ordersPanel != null)
        {
            if (scrollRect == null)
            {
                scrollRect = ordersPanel.GetComponentInChildren<ScrollRect>(true);
            }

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
            bool shouldOpen = !ordersPanel.activeSelf;
            ordersPanel.SetActive(shouldOpen);

            if (shouldOpen && scrollRect != null && scrollRect.content != null)
            {
                Canvas.ForceUpdateCanvases();
                scrollRect.StopMovement();
                Vector2 pos = scrollRect.content.anchoredPosition;
                pos.y = 0f;
                scrollRect.content.anchoredPosition = pos;
            }
        }

        if (ordersPanel.activeSelf)
        {
            HandleMouseWheelScroll();
        }
    }

    private void HandleMouseWheelScroll()
    {
        if (scrollRect == null || scrollRect.content == null || scrollRect.viewport == null)
        {
            return;
        }

        float scrollDelta = GetScrollDelta();
        if (Mathf.Approximately(scrollDelta, 0f))
        {
            return;
        }

        float contentHeight = scrollRect.content.rect.height;
        float viewportHeight = scrollRect.viewport.rect.height;
        float maxScroll = Mathf.Max(0f, contentHeight - viewportHeight);

        scrollRect.StopMovement();
        Vector2 pos = scrollRect.content.anchoredPosition;
        pos.y = Mathf.Clamp(pos.y - (scrollDelta * scrollSpeed), 0f, maxScroll);
        scrollRect.content.anchoredPosition = pos;
    }

    private float GetScrollDelta()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            float rawY = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(rawY) > 10f)
            {
                return rawY / 120f;
            }
            return rawY;
        }
        return 0f;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return UnityEngine.Input.mouseScrollDelta.y;
#else
        return 0f;
#endif
    }
}