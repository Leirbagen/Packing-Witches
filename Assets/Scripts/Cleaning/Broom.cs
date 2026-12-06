using Fusion;
using UnityEngine;

public class Broom : NetworkBehaviour
{
    [SerializeField] private float range = 3f;
    [SerializeField] private float radius = 0.5f;
    [SerializeField] private float cleanInterval = 0.25f;
    [SerializeField] private LayerMask dirtLayer;
    private GrabbableObject grabbable;
    private float timer;

    private void Awake()
    {
        grabbable = GetComponent<GrabbableObject>();
    }

    private void Update()
    {
        if (Object == null || !Object.IsValid)
        {
            return;
        }
        if (!grabbable.IsGrabbed || grabbable.CurrentHolder == null)
        {
            return;
        }
        if (!grabbable.CurrentHolder.HasInputAuthority)
        {
            return;
        }
        if (ShopTerminal.IsOpen || BoxSealing.IsActive)
        {
            return;
        }
        if (!Input.GetMouseButton(0))
        {
            timer = 0f;
            return;
        }
        timer -= Time.deltaTime;
        if (timer > 0f)
        {
            return;
        }
        timer = cleanInterval;
        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        if (!Physics.SphereCast(ray, radius, out RaycastHit hit, range, dirtLayer, QueryTriggerInteraction.Collide))
        {
            return;
        }
        DirtSpot spot = hit.collider.GetComponentInParent<DirtSpot>();
        if (spot != null)
        {
            RPC_Clean(spot.Object);
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_Clean(NetworkObject dirt)
    {
        if (dirt == null)
        {
            return;
        }
        if (!dirt.TryGetComponent(out DirtSpot spot))
        {
            return;
        }
        if (Vector3.Distance(transform.position, dirt.transform.position) > range + 2f)
        {
            return;
        }
        spot.Clean();
    }
}
