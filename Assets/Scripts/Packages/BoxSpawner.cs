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
    Debug.Log($"[BoxSpawner] RPC recibido. StateAuthority: {Object.HasStateAuthority}");

    if (!boxPrefab.IsValid)
    {
        Debug.LogError("[BoxSpawner] boxPrefab no es válido.");
        return;
    }

    if (tableObject == null)
    {
        Debug.LogError("[BoxSpawner] tableObject es null.");
        return;
    }

    if (!tableObject.TryGetComponent(out PackingTable table))
    {
        Debug.LogError("[BoxSpawner] No se encontró PackingTable.");
        return;
    }

    if (table.Slot == null)
    {
        Debug.LogError("[BoxSpawner] Slot es null.");
        return;
    }

    if (table.Slot.FindBox() != null)
    {
        Debug.Log("[BoxSpawner] El slot ya contiene una caja.");
        return;
    }

    NetworkObject spawnedBox = Runner.Spawn(
        boxPrefab,
        table.Slot.Position,
        table.Slot.Rotation
    );

    if (spawnedBox == null)
    {
        Debug.LogError("[BoxSpawner] Runner.Spawn devolvió null.");
        return;
    }

    Debug.Log($"[BoxSpawner] Caja creada: {spawnedBox.name}");
}
}