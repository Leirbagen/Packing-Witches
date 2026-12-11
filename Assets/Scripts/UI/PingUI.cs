using System.Text;
using Fusion;
using TMPro;
using UnityEngine;

public class PingUI : MonoBehaviour
{
    [SerializeField] private TMP_Text pingText;
    [SerializeField] private float refreshInterval = 0.5f;

    private float timer;

    private void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f)
        {
            return;
        }
        timer = refreshInterval;
        NetworkRunner runner = FindFirstObjectByType<NetworkRunner>();
        if (runner == null || PingTracker.Instance == null)
        {
            pingText.text = "";
            return;
        }

        StringBuilder sb = new StringBuilder();
        foreach (PlayerRef player in runner.ActivePlayers)
        {
            int ms = PingTracker.Instance.GetPing(player);
            string label = "Player " + player.PlayerId;
            if (player == runner.LocalPlayer)
            {
                label += " (you)";
            }
            sb.AppendLine(label + ": " + ColorFor(ms));
        }
        pingText.text = sb.ToString();
    }

    private string ColorFor(int ms)
    {
        if (ms < 0)
        {
            return "--";
        }
        string color = "#44FF44";
        if (ms > 150)
        {
            color = "#FF4444";
        }
        else if (ms > 80)
        {
            color = "#FFA500";
        }
        return "<color=" + color + ">" + ms + " ms</color>";
    }
}