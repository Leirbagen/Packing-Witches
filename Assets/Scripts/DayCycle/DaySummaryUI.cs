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
            EnsureCursorUnlocked();

            if (DayManager.Instance.HasStateAuthority)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                {
                    OnNextDayClicked();
                }
            }
        }
    }

    private void OpenSummary()
    {
        isShowing = true;
        CloseActiveStationViews();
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
            summaryPanel.transform.SetAsLastSibling();
        }

        if (InputController.Instance != null)
        {
            InputController.Instance.ChangeGameMode(InputMode.Menu);
        }

        EnsureCursorUnlocked();
    }

    private void CloseActiveStationViews()
    {
        if (BoxSealing.IsActive && BoxSealing.Current != null)
        {
            BoxSealing.Current.End();
        }

        RecordingCamera[] cameras = FindObjectsByType<RecordingCamera>(FindObjectsSortMode.None);
        for (int i = 0; i < cameras.Length; i++)
        {
            if (cameras[i] != null)
            {
                cameras[i].ForceCancelRecording();
            }
        }
    }

    private void EnsureCursorUnlocked()
    {
        if (Cursor.lockState != CursorLockMode.None)
        {
            Cursor.lockState = CursorLockMode.None;
        }
        if (!Cursor.visible)
        {
            Cursor.visible = true;
        }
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

        bool anyModalOpen = ShopTerminal.IsOpen || BoxSealing.IsActive || CandleMolderUI.IsOpen;
        if (!anyModalOpen)
        {
            if (InputController.Instance != null)
            {
                InputController.Instance.ChangeGameMode(InputMode.Gameplay);
            }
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