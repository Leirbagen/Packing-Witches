using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[System.Serializable]
public class ItemDragger
{
    [SerializeField] private LayerMask itemLayer;
    [SerializeField] private float sendInterval = 0.04f;
    [SerializeField] private float liftAboveBox = 0.08f;
    [SerializeField] private float verticalMoveSpeed = 0.5f;

    [SerializeField] private KeyCode rotateHorizontalKey = KeyCode.Q;
    [SerializeField] private KeyCode rotateVerticalKey = KeyCode.E;

    [SerializeField] private KeyCode raiseKey = KeyCode.R;
    [SerializeField] private KeyCode lowerKey = KeyCode.F;
    [SerializeField] private float minHeightOffset = -0.25f;
    [SerializeField] private float maxHeightOffset = 0.8f;

    [ColorUsage(true, true)]
    [SerializeField] private Color hoverGlowColor = Color.yellow;

    [SerializeField] private PlacementIndicator placementIndicator = new PlacementIndicator();

    private readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>();
    private MaterialPropertyBlock highlightBlock;
    private float heightOffset;
    private PackableItem dragged;
    private PackableItem hovered;
    private PackableItem highlightedItem;
    private PackableItem trackedRotItem;
    private Quaternion trackedRotation;
    private float planeY;
    private float timer;

    public bool IsDragging
    {
        get { return dragged != null; }
    }

    public void Reset()
    {
        SetHighlightedItem(null);
        placementIndicator.Hide();
        dragged = null;
        hovered = null;
        trackedRotItem = null;
        timer = 0f;
        heightOffset = 0f;
    }

    public void Tick(Camera cam, BoxContainer box, PackingControlsUI controlsUI = null)
    {
        if (cam == null || box == null)
        {
            SetHighlightedItem(null);
            placementIndicator.Hide();
            return;
        }

        if (dragged == null)
        {
            placementIndicator.Hide();
            UpdateHover(cam, box);
            SetHighlightedItem(hovered);

            if (hovered != null)
            {
                HandleRotationInput(cam, box, hovered);
            }

            if (Input.GetMouseButtonDown(0) && hovered != null)
            {
                StartDrag(hovered, box);
            }
            return;
        }

        SetHighlightedItem(null);

        HandleRotationInput(cam, box, dragged);

        if (Input.GetKey(raiseKey))
        {
            heightOffset += verticalMoveSpeed * Time.deltaTime;
        }
        if (Input.GetKey(lowerKey))
        {
            heightOffset -= verticalMoveSpeed * Time.deltaTime;
        }
        heightOffset = Mathf.Clamp(heightOffset, minHeightOffset, maxHeightOffset);

        placementIndicator.Tick(dragged, box);

        if (Input.GetMouseButtonDown(1))
        {
            if (placementIndicator.IsValidPlacement)
            {
                Release(box);
                return;
            }

            if (placementIndicator.IsBoxFull && controlsUI != null)
            {
                controlsUI.ShowBoxFullNotice(box);
            }
        }

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        Plane plane = new Plane(Vector3.up, new Vector3(0f, planeY, 0f));
        float enter;
        if (!plane.Raycast(ray, out enter))
        {
            return;
        }

        Vector3 target = ray.GetPoint(enter);
        target.y = planeY + heightOffset;

        timer += Time.deltaTime;
        if (timer >= sendInterval)
        {
            timer = 0f;
            box.RequestDragMove(dragged.Object, target, trackedRotation);
        }
    }

    private void UpdateHover(Camera cam, BoxContainer box)
    {
        if (IsPointerOverInteractiveUI())
        {
            hovered = null;
            return;
        }

        LayerMask effectiveMask = itemLayer;
        if (effectiveMask.value == 0)
        {
            effectiveMask = box.itemLayer;
        }
        if (effectiveMask.value == 0)
        {
            effectiveMask = Physics.DefaultRaycastLayers;
        }

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 15f, effectiveMask, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            PackableItem item = hits[i].collider.GetComponentInParent<PackableItem>();
            if (item == null || item.CarrierBox != null)
            {
                continue;
            }

            GrabbableObject grabbable = item.GetComponent<GrabbableObject>();
            if (grabbable != null && grabbable.IsGrabbed)
            {
                continue;
            }

            hovered = item;
            return;
        }

        hovered = null;
    }

    private void StartDrag(PackableItem item, BoxContainer box)
    {
        SetHighlightedItem(null);
        dragged = item;

        float snappedBoxYaw = Mathf.Round(box.transform.eulerAngles.y / 90f) * 90f;
        Quaternion uprightRotation = Quaternion.Euler(0f, snappedBoxYaw, 0f);

        trackedRotItem = item;
        trackedRotation = uprightRotation;
        box.RequestDragStart(item.Object, uprightRotation);

        if (box.contentZone != null)
        {
            planeY = box.contentZone.bounds.max.y + liftAboveBox;
        }
        else
        {
            planeY = item.transform.position.y + liftAboveBox;
        }

        heightOffset = 0f;
        timer = sendInterval;
        placementIndicator.Tick(dragged, box);
    }

    private void HandleRotationInput(Camera cam, BoxContainer box, PackableItem targetItem)
    {
        if (targetItem == null || targetItem.Object == null)
        {
            return;
        }

        bool horizontalPressed = Input.GetKeyDown(rotateHorizontalKey);
        bool verticalPressed = Input.GetKeyDown(rotateVerticalKey);

        if (!horizontalPressed && !verticalPressed)
        {
            return;
        }

        if (trackedRotItem != targetItem)
        {
            trackedRotItem = targetItem;
            trackedRotation = targetItem.transform.rotation;
        }

        if (horizontalPressed)
        {
            trackedRotation = Quaternion.AngleAxis(90f, Vector3.up) * trackedRotation;
        }

        if (verticalPressed)
        {
            Vector3 horizontalAxis = GetCameraCardinalRight(cam);
            trackedRotation = Quaternion.AngleAxis(90f, horizontalAxis) * trackedRotation;
        }

        box.RequestRotateItem(targetItem.Object, trackedRotation);
    }

    private Vector3 GetCameraCardinalRight(Camera cam)
    {
        Vector3 right = cam.transform.right;
        right.y = 0f;

        if (right.sqrMagnitude < 0.0001f)
        {
            return Vector3.right;
        }

        right.Normalize();

        if (Mathf.Abs(right.x) >= Mathf.Abs(right.z))
        {
            if (right.x >= 0f)
            {
                return Vector3.right;
            }
            return Vector3.left;
        }

        if (right.z >= 0f)
        {
            return Vector3.forward;
        }
        return Vector3.back;
    }

    private void SetHighlightedItem(PackableItem item)
    {
        if (highlightedItem == item)
        {
            return;
        }

        if (highlightedItem != null)
        {
            ApplyYellowHighlight(highlightedItem, false);
        }

        highlightedItem = item;

        if (highlightedItem != null)
        {
            ApplyYellowHighlight(highlightedItem, true);
        }
    }

    private void ApplyYellowHighlight(PackableItem item, bool active)
    {
        if (item == null)
        {
            return;
        }

        if (highlightBlock == null)
        {
            highlightBlock = new MaterialPropertyBlock();
        }

        Renderer[] renderers = item.GetComponentsInChildren<Renderer>(true);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer rend = renderers[i];
            if (rend == null || rend.GetComponentInParent<WorldPromptUI>() != null)
            {
                continue;
            }

            Material[] materials = rend.sharedMaterials;

            if (!active)
            {
                for (int m = 0; m < materials.Length; m++)
                {
                    rend.SetPropertyBlock(null, m);
                }
                rend.SetPropertyBlock(null);
                continue;
            }

            for (int m = 0; m < materials.Length; m++)
            {
                Material mat = materials[m];
                if (mat == null || !mat.HasProperty("_EmissionColor"))
                {
                    continue;
                }

                if (!mat.IsKeywordEnabled("_EMISSION"))
                {
                    mat.SetColor("_EmissionColor", Color.black);
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }

                highlightBlock.Clear();
                highlightBlock.SetColor("_EmissionColor", hoverGlowColor);
                rend.SetPropertyBlock(highlightBlock, m);
            }
        }
    }

    private bool IsPointerOverInteractiveUI()
    {
        if (EventSystem.current == null)
        {
            return false;
        }

        PointerEventData pointerData = new PointerEventData(EventSystem.current);
        pointerData.position = Input.mousePosition;

        uiRaycastResults.Clear();
        EventSystem.current.RaycastAll(pointerData, uiRaycastResults);

        for (int i = 0; i < uiRaycastResults.Count; i++)
        {
            GameObject hitGo = uiRaycastResults[i].gameObject;
            if (hitGo != null && hitGo.GetComponentInParent<Selectable>() != null)
            {
                return true;
            }
        }

        return false;
    }

    public void Release(BoxContainer box)
    {
        placementIndicator.Hide();
        if (dragged != null && box != null)
        {
            box.RequestDragEnd(dragged.Object);
        }
        dragged = null;
        trackedRotItem = null;
    }
}