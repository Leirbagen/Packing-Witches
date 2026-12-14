using TMPro;
using Fusion;
using UnityEngine;

public class BoxSpawner : NetworkBehaviour
{
    public string boxName = "Box";
    public NetworkPrefabRef boxPrefab;
    [SerializeField] private TMP_Text signText;
    [SerializeField] private string signLabel = "";

    private void Awake()
    {
        if (signText == null)
        {
            return;
        }
        if (string.IsNullOrEmpty(signLabel))
        {
            signText.text = boxName;
        }
        else
        {
            signText.text = signLabel;
        }
    }

    public void RequestSpawn(PackingTable table)
    {
        if (table == null)
        {
            return;
        }
        RPC_SpawnBox(table.Object);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_SpawnBox(NetworkObject tableObject)
    {
        if (!boxPrefab.IsValid || tableObject == null)
        {
            return;
        }
        if (!tableObject.TryGetComponent(out PackingTable table))
        {
            return;
        }
        if (table.Slot.FindBox() != null)
        {
            return;
        }
        Runner.Spawn(boxPrefab, table.Slot.Position, table.Slot.Rotation);
    }
}