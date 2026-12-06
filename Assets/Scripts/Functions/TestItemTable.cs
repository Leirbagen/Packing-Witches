using Fusion;
using UnityEngine;

public class TestItemTable : NetworkBehaviour
{
    [Header("Items")]
    public NetworkPrefabRef[] itemPrefabs;

    [Header("Auto Layout")]
    public float spacing = 0.6f;
    public float heightOffset = 0.6f;
    public bool alignAlongZ = false;

    [Header("Respawn Settings")]
    public float respawnDistance = 0.4f;
    public float respawnDelay = 1f;

    private NetworkObject[] spawnedItems;
    private float[] respawnTimers;

    public override void Spawned()
    {
        if (!HasStateAuthority)
        {
            return;
        }

        spawnedItems = new NetworkObject[itemPrefabs.Length];
        respawnTimers = new float[itemPrefabs.Length];

        for (int i = 0; i < itemPrefabs.Length; i++)
        {
            SpawnItemAt(i);
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || spawnedItems == null)
        {
            return;
        }

        for (int i = 0; i < itemPrefabs.Length; i++)
        {
            Vector3 slotPos = GetSlotWorldPosition(i);

            if (spawnedItems[i] != null && spawnedItems[i].IsValid)
            {
                float distance = Vector3.Distance(spawnedItems[i].transform.position, slotPos);
                if (distance > respawnDistance)
                {
                    spawnedItems[i] = null;
                    respawnTimers[i] = 0f;
                }
            }
            else
            {
                respawnTimers[i] += Runner.DeltaTime;
                if (respawnTimers[i] >= respawnDelay)
                {
                    SpawnItemAt(i);
                }
            }
        }
    }

    private void SpawnItemAt(int index)
    {
        if (!itemPrefabs[index].IsValid)
        {
            return;
        }

        Vector3 spawnPos = GetSlotWorldPosition(index);
        spawnedItems[index] = Runner.Spawn(itemPrefabs[index], spawnPos, transform.rotation);
        respawnTimers[index] = 0f;
    }

    private Vector3 GetSlotWorldPosition(int index)
    {
        float totalLength = (itemPrefabs.Length - 1) * spacing;
        float offset = (index * spacing) - (totalLength * 0.5f);

        Vector3 direction = transform.right;
        if (alignAlongZ)
        {
            direction = transform.forward;
        }

        return transform.position + (direction * offset) + (Vector3.up * heightOffset);
    }

    private void OnDrawGizmosSelected()
    {
        if (itemPrefabs == null || itemPrefabs.Length == 0)
        {
            return;
        }

        Gizmos.color = Color.yellow;
        for (int i = 0; i < itemPrefabs.Length; i++)
        {
            Gizmos.DrawWireSphere(GetSlotWorldPosition(i), 0.12f);
        }
    }
}