using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DaySummaryUI : MonoBehaviour
{
    public GameObject summaryPanel;
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI ordersCompletedText;
    public TextMeshProUGUI ordersFailedText;
    public TextMeshProUGUI revenueText;
    public TextMeshProUGUI waitingHostText;
    public Button nextDayButton;

    private bool isShowing;

    private void Awake()
    {
        if (summaryPanel != null)
        {
            summaryPanel.SetActive(false);
        }

        if (nextDayButton != null)
        {
            nextDayButton.onClick.AddListener(OnNextDayClicked);
        }
    }

    private void Update()
    {
        if (DayManager.Instance == null || DayManager.Instance.Object == null || !DayManager.Instance.Object.IsValid)
        {
            return;
        }

        bool shouldShow = DayManager.Instance.CurrentPhase == DayPhase.Night;

        if (shouldShow && !isShowing)
        {
            OpenSummary();
        }
        else if (!shouldShow && isShowing)
        {
            CloseSummary();
        }
        else if (isShowing)
        {
            RefreshSummaryTexts();
        }
    }

    private void OpenSummary()
    {
        isShowing = true;
        RefreshSummaryTexts();

        bool isHost = DayManager.Instance.HasStateAuthority;

        if (nextDayButton != null)
        {
            nextDayButton.gameObject.SetActive(isHost);
        }

        if (waitingHostText != null)
        {
            waitingHostText.gameObject.SetActive(!isHost);
        }

        if (summaryPanel != null)
        {
            summaryPanel.SetActive(true);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void RefreshSummaryTexts()
    {
        DayManager dm = DayManager.Instance;

        if (titleText != null)
        {
            titleText.text = $"DAY {dm.CurrentDay} SUMMARY";
        }

        if (ordersCompletedText != null)
        {
            ordersCompletedText.text = $"Orders Completed: {dm.DailyOrdersCompleted}";
        }

        if (ordersFailedText != null)
        {
            ordersFailedText.text = $"Orders Failed: {dm.DailyOrdersFailed}";
        }

        if (revenueText != null)
        {
            revenueText.text = $"Total Earned: ${dm.DailyRevenue}";
        }
    }

    private void CloseSummary()
    {
        isShowing = false;

        if (summaryPanel != null)
        {
            summaryPanel.SetActive(false);
        }

        if (!ShopTerminal.IsOpen)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void OnNextDayClicked()
    {
        if (DayManager.Instance != null && DayManager.Instance.HasStateAuthority)
        {
            DayManager.Instance.StartNextDay();
        }
    }
}