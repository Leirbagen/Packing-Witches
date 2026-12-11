using UnityEngine;
using UnityEngine.EventSystems;

[System.Serializable]
public class ItemDragger
{
    [SerializeField] private LayerMask itemLayer;
    [SerializeField] private float sendInterval = 0.04f;
    [SerializeField] private float edgeMargin = 0.05f;
    [SerializeField] private float liftAboveFloor = 0.25f;
    [SerializeField] private float verticalMoveSpeed = 0.5f;
    [SerializeField] private KeyCode raiseKey = KeyCode.R;
    [SerializeField] private KeyCode lowerKey = KeyCode.F;
    [SerializeField] private float minHeightOffset = 0f;
    [SerializeField] private float maxHeightOffset = 1.5f;
    private float heightOffset;
    private PackableItem dragged;
    private float planeY;
    private float timer;

    public void Reset()
    {
        dragged = null;
        timer = 0f;
        heightOffset = 0f;
    }

    public void Tick(Camera cam, BoxContainer box)
    {
        if (box == null || box.contentZone == null)
        {
            return;
        }
        if (dragged == null)
        {
            if (Input.GetMouseButtonDown(0))
            {
                TryPick(cam, box);
            }
            return;
        }
        if (!Input.GetMouseButton(0))
        {
            Release(box);
            return;
        }
        if (Input.GetKey(raiseKey))
        {
            heightOffset += verticalMoveSpeed * Time.deltaTime;
        }
        if (Input.GetKey(lowerKey))
        {
            heightOffset -= verticalMoveSpeed * Time.deltaTime;
        }
        heightOffset = Mathf.Clamp(heightOffset, minHeightOffset, maxHeightOffset);
        Bounds b = box.contentZone.bounds;
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        Plane plane = new Plane(Vector3.up, new Vector3(0f, planeY, 0f));
        float enter;
        if (!plane.Raycast(ray, out enter))
        {
            return;
        }
        Vector3 target = ray.GetPoint(enter);
        target.y = planeY + heightOffset;
        target.x = Mathf.Clamp(target.x, b.min.x + edgeMargin, b.max.x - edgeMargin);
        target.z = Mathf.Clamp(target.z, b.min.z + edgeMargin, b.max.z - edgeMargin);
        timer += Time.deltaTime;
        if (timer >= sendInterval)
        {
            timer = 0f;
            box.RequestDragMove(dragged.Object, target);
        }
    }

    private void TryPick(Camera cam, BoxContainer box)
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 10f, itemLayer);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        Bounds bounds = box.contentZone.bounds;

        foreach (RaycastHit hit in hits)
        {
            PackableItem item = hit.collider.GetComponentInParent<PackableItem>();
            if (item == null)
            {
                continue;
            }
            if (!bounds.Contains(item.transform.position))
            {
                continue;
            }
            dragged = item;
            planeY = Mathf.Min(bounds.max.y - edgeMargin, bounds.min.y + liftAboveFloor);
            heightOffset = 0f;
            timer = sendInterval;
            return;
        }
    }

    public void Release(BoxContainer box)
    {
        if (dragged != null && box != null)
        {
            box.RequestDragEnd(dragged.Object);
        }
        dragged = null;
    }
}