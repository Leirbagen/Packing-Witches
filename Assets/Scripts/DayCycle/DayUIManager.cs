using TMPro;
using UnityEngine;

public class DayUIManager : MonoBehaviour
{
    public TextMeshProUGUI statusText;

    private void Update()
    {
        if (statusText == null || DayManager.Instance == null || DayManager.Instance.Object == null || !DayManager.Instance.Object.IsValid)
        {
            return;
        }

        int currentDay = DayManager.Instance.CurrentDay;
        DayPhase currentPhase = DayManager.Instance.CurrentPhase;

        if (currentPhase == DayPhase.Morning)
        {
            statusText.text = $"DAY {currentDay} - MORNING\n";
            statusText.color = Color.cyan;
        }
        else if (currentPhase == DayPhase.ActiveShift)
        {
            float? remainingTime = DayManager.Instance.ShiftTimer.RemainingTime(DayManager.Instance.Runner);
            if (remainingTime.HasValue)
            {
                int minutes = Mathf.FloorToInt(remainingTime.Value / 60f);
                int seconds = Mathf.FloorToInt(remainingTime.Value % 60f);

                statusText.text = $"DAY {currentDay} - ACTIVE TURN\n{minutes:00}:{seconds:00}";

                if (remainingTime.Value < 30f)
                {
                    statusText.color = Color.red;
                }
                else
                {
                    statusText.color = Color.yellow;
                }
            }
        }
        else if (currentPhase == DayPhase.Night)
        {
            statusText.text = $"DAY {currentDay} - NIGHT\n(Closed)";
            statusText.color = Color.gray;
        }
    }
}