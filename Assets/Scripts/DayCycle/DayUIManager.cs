using TMPro;
using UnityEngine;

public class DayUIManager : MonoBehaviour
{
    public TextMeshProUGUI statusText;
    public TextMeshProUGUI voteStatusText;

    private void Update()
    {
        if (statusText == null || DayManager.Instance == null || DayManager.Instance.Object == null || !DayManager.Instance.Object.IsValid)
        {
            return;
        }

        DayManager dm = DayManager.Instance;
        int currentDay = dm.CurrentDay;
        DayPhase currentPhase = dm.CurrentPhase;

        if (currentPhase == DayPhase.Morning)
        {
            statusText.text = $"DAY {currentDay} - MORNING\n";
            statusText.color = Color.cyan;
        }
        else if (currentPhase == DayPhase.ActiveShift)
        {
            float? remainingTime = dm.ShiftTimer.RemainingTime(dm.Runner);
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

        UpdateVoteUI(dm);
    }

    private void UpdateVoteUI(DayManager dm)
    {
        if (voteStatusText == null)
        {
            return;
        }

        int votes = dm.StartShiftVotes.Count;
        int totalPlayers = dm.GetActivePlayerCount();

        if (dm.CurrentPhase == DayPhase.Morning && votes > 0 && totalPlayers > 1)
        {
            bool localVoted = dm.StartShiftVotes.Contains(dm.Runner.LocalPlayer);
            if (localVoted)
            {
                voteStatusText.text = $"Waiting for players to start shift ({votes}/{totalPlayers}) - Press C to cancel";
            }
            else
            {
                voteStatusText.text = $"Vote to start shift ({votes}/{totalPlayers}) - Press C to agree";
            }

            voteStatusText.gameObject.SetActive(true);
        }
        else
        {
            voteStatusText.gameObject.SetActive(false);
        }
    }
}