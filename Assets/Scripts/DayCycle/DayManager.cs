using Fusion;
using UnityEngine;

public enum DayPhase
{
    Morning,
    ActiveShift,
    Night
}

public class DayManager : NetworkBehaviour
{
    public static DayManager Instance { get; private set; }

    public float shiftDurationInSeconds = 300f;

    [Networked] public int CurrentDay { get; set; }
    [Networked] public DayPhase CurrentPhase { get; set; }
    [Networked] public TickTimer ShiftTimer { get; set; }

    [Networked] public int DailyOrdersCompleted { get; set; }
    [Networked] public int DailyOrdersFailed { get; set; }
    [Networked] public int DailyRevenue { get; set; }

    [Networked, Capacity(4)]
    public NetworkLinkedList<PlayerRef> StartShiftVotes => default;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Update()
    {
        if (Object == null || !Object.IsValid)
        {
            return;
        }

        if (CurrentPhase != DayPhase.Morning)
        {
            return;
        }

        bool startPressed = false;
        if (InputController.Instance != null)
        {
            startPressed = InputController.Instance.GetButtonDown(InputController.Input.STARTDAY);
        }
        else
        {
            startPressed = Input.GetKeyDown(KeyCode.T);
        }

        if (startPressed)
        {
            RPC_ToggleStartVote(Runner.LocalPlayer);
        }
    }

    public override void Spawned()
    {
        if (HasStateAuthority)
        {
            CurrentDay = 1;
            ResetDailyStats();
            ChangePhase(DayPhase.Morning);
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority)
        {
            return;
        }

        if (CurrentPhase == DayPhase.ActiveShift)
        {
            if (ShiftTimer.Expired(Runner))
            {
                ChangePhase(DayPhase.Night);
            }
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_ToggleStartVote(PlayerRef voter)
    {
        if (CurrentPhase != DayPhase.Morning)
        {
            return;
        }

        if (StartShiftVotes.Contains(voter))
        {
            StartShiftVotes.Remove(voter);
        }
        else
        {
            StartShiftVotes.Add(voter);
        }

        if (StartShiftVotes.Count >= GetActivePlayerCount())
        {
            StartShiftVotes.Clear();
            ChangePhase(DayPhase.ActiveShift);
        }
    }

    public int GetActivePlayerCount()
    {
        int count = 0;
        foreach (PlayerRef player in Runner.ActivePlayers)
        {
            count++;
        }
        return count;
    }

    public void ChangePhase(DayPhase newPhase)
    {
        if (!HasStateAuthority)
        {
            return;
        }

        CurrentPhase = newPhase;
        StartShiftVotes.Clear();

        if (CurrentPhase == DayPhase.ActiveShift)
        {
            ShiftTimer = TickTimer.CreateFromSeconds(Runner, shiftDurationInSeconds);
        }
        else
        {
            ShiftTimer = TickTimer.None;
        }
    }

    public void RegisterOrderCompleted(int earnedMoney)
    {
        if (!HasStateAuthority)
        {
            return;
        }

        DailyOrdersCompleted++;
        DailyRevenue += earnedMoney;
    }

    public void RegisterOrderFailed()
    {
        if (!HasStateAuthority)
        {
            return;
        }

        DailyOrdersFailed++;
    }

    public void StartNextDay()
    {
        if (!HasStateAuthority)
        {
            return;
        }

        CurrentDay++;
        ResetDailyStats();
        ChangePhase(DayPhase.Morning);
    }

    private void ResetDailyStats()
    {
        DailyOrdersCompleted = 0;
        DailyOrdersFailed = 0;
        DailyRevenue = 0;
        StartShiftVotes.Clear();
    }

    public void UI_StartActiveShift()
    {
        ChangePhase(DayPhase.ActiveShift);
    }

    public void UI_ChangePhaseByIndex(int phaseIndex)
    {
        ChangePhase((DayPhase)phaseIndex);
    }
}