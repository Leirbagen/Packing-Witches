using Fusion;
using UnityEngine;

public class DirtSpawner : NetworkBehaviour
{
    [SerializeField] private NetworkPrefabRef dirtPrefab;
    [SerializeField] private Vector3 areaExtents = new Vector3(5f, 0f, 5f);
    [SerializeField] private LayerMask floorLayer;
    [SerializeField] private float minSeconds = 20f;
    [SerializeField] private float maxSeconds = 45f;
    [SerializeField] private int maxSpots = 8;
    [SerializeField] private bool onlyDuringShift = true;
    [Networked]
    private TickTimer nextSpawnTimer { get; set; }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || !dirtPrefab.IsValid)
        {
            return;
        }
        if (onlyDuringShift)
        {
            if (DayManager.Instance == null || DayManager.Instance.CurrentPhase != DayPhase.ActiveShift)
            {
                nextSpawnTimer = TickTimer.None;
                return;
            }
        }
        if (!nextSpawnTimer.IsRunning)
        {
            ScheduleNext();
            return;
        }
        if (nextSpawnTimer.Expired(Runner))
        {
            SpawnDirt();
            ScheduleNext();
        }
    }

    private void ScheduleNext()
    {
        nextSpawnTimer = TickTimer.CreateFromSeconds(Runner, Random.Range(minSeconds, maxSeconds));
    }

    private void SpawnDirt()
    {
        if (DirtSpot.Active.Count >= maxSpots)
        {
            return;
        }
        Vector3 local = new Vector3(Random.Range(-areaExtents.x, areaExtents.x), 0f, Random.Range(-areaExtents.z, areaExtents.z));
        Vector3 origin = transform.TransformPoint(local) + Vector3.up * 3f;

        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 10f, floorLayer, QueryTriggerInteraction.Ignore))
        {
            return;
        }
        Quaternion rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        Runner.Spawn(dirtPrefab, hit.point + hit.normal * 0.01f, rotation);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.6f, 0.4f, 0.1f, 0.4f);
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        Gizmos.DrawCube(Vector3.zero, new Vector3(areaExtents.x * 2f, 0.05f, areaExtents.z * 2f));
    }
}
