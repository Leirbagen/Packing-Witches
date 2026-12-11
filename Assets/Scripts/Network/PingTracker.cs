using Fusion;
using UnityEngine;

public class PingTracker : NetworkBehaviour
{
    public static PingTracker Instance { get; private set; }
    [SerializeField] private float updateInterval = 1f;
    [Networked, Capacity(8)]
    private NetworkDictionary<int, int> Pings => default;
    private float timer;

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

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority)
        {
            return;
        }

        timer += Runner.DeltaTime;
        if (timer < updateInterval)
        {
            return;
        }
        timer = 0f;

        foreach (PlayerRef player in Runner.ActivePlayers)
        {
            int ms = 0;
            if (player != Runner.LocalPlayer)
            {
                ms = Mathf.RoundToInt((float)Runner.GetPlayerRtt(player) * 1000f);
            }
            Pings.Set(player.RawEncoded, ms);
        }
    }

    public int GetPing(PlayerRef player)
    {
        if (Object == null || !Object.IsValid)
        {
            return -1;
        }
        if (Pings.TryGet(player.RawEncoded, out int ms))
        {
            return ms;
        }
        return -1;
    }
}