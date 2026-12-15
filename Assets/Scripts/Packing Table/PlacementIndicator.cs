using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class PlacementIndicator
{
    [SerializeField] private Material customMaterial;
    [SerializeField] private Color validColor = Color.green;
    [SerializeField] private Color invalidColor = Color.red;

    [SerializeField] private LayerMask surfaceLayer;
    [SerializeField] private LayerMask extraBlockedLayers;
    [SerializeField] private float maxCastDistance = 2.5f;
    [SerializeField] private float wallTolerance = 0.006f;
    [SerializeField] private float maxDropBelowBoxFloor = 0.25f;
    [SerializeField] private bool onlyAllowInsideBox = false;
    [SerializeField] private bool logInvalidReason = false;

    private readonly List<Collider> wallColliders = new List<Collider>();
    private GameObject cubeObject;
    private MeshRenderer cubeRenderer;
    private Material runtimeMaterial;
    private string lastLoggedReason = string.Empty;

    public bool IsValidPlacement { get; private set; }
    public bool IsBoxFull { get; private set; }
    public string LastInvalidReason { get; private set; }

    public void Tick(PackableItem draggedItem, BoxContainer box)
    {
        if (draggedItem == null || box == null)
        {
            Hide();
            return;
        }

        if (!TryGetItemWorldBounds(draggedItem.transform, out Bounds itemBounds))
        {
            Hide();
            return;
        }

        EnsureCubeObject();
        CollectBoxStructure(box, out Collider floorCollider, out float boxFloorY, out float wallMidY);

        bool foundSurface = TryFindLandingY(draggedItem, itemBounds, wallColliders, out float landingY);
        if (!foundSurface)
        {
            landingY = boxFloorY;
        }

        Vector3 cubeCenter = new Vector3(
            itemBounds.center.x,
            landingY + itemBounds.extents.y,
            itemBounds.center.z
        );

        cubeObject.transform.SetPositionAndRotation(cubeCenter, Quaternion.identity);
        cubeObject.transform.localScale = itemBounds.size;

        string reason = ValidatePlacement(
            draggedItem,
            box,
            itemBounds,
            landingY,
            foundSurface,
            boxFloorY,
            wallMidY
        );

        LastInvalidReason = reason;
        IsValidPlacement = string.IsNullOrEmpty(reason);

        if (logInvalidReason && reason != lastLoggedReason)
        {
            lastLoggedReason = reason;
            if (!string.IsNullOrEmpty(reason))
            {
                Debug.Log($"[PlacementIndicator] Rojo: {reason}");
            }
        }

        ApplyColor(IsValidPlacement);

        if (!cubeObject.activeSelf)
        {
            cubeObject.SetActive(true);
        }
    }

    public void Hide()
    {
        IsValidPlacement = false;
        IsBoxFull = false;
        LastInvalidReason = string.Empty;
        lastLoggedReason = string.Empty;
        if (cubeObject != null && cubeObject.activeSelf)
        {
            cubeObject.SetActive(false);
        }
    }

    public void Dispose()
    {
        if (cubeObject != null)
        {
            Object.Destroy(cubeObject);
            cubeObject = null;
        }
        if (runtimeMaterial != null)
        {
            Object.Destroy(runtimeMaterial);
            runtimeMaterial = null;
        }
    }

    private void CollectBoxStructure(BoxContainer box, out Collider floorCollider, out float boxFloorY, out float wallMidY)
    {
        wallColliders.Clear();
        floorCollider = box.floorCollider;
        boxFloorY = box.transform.position.y;
        wallMidY = boxFloorY + 0.1f;

        Collider[] allBoxCols = box.GetComponentsInChildren<Collider>(false);
        List<Collider> solidCols = new List<Collider>();

        for (int i = 0; i < allBoxCols.Length; i++)
        {
            Collider col = allBoxCols[i];
            if (col == null || !col.enabled || col.isTrigger)
            {
                continue;
            }
            if (col.GetComponentInParent<PackableItem>() != null)
            {
                continue;
            }
            if (col.GetComponentInParent<WorldPromptUI>() != null)
            {
                continue;
            }
            solidCols.Add(col);
        }

        if (solidCols.Count == 0)
        {
            if (box.contentZone != null)
            {
                boxFloorY = box.contentZone.bounds.min.y;
                wallMidY = box.contentZone.bounds.center.y;
            }
            return;
        }

        if (floorCollider == null)
        {
            float lowestTopY = float.MaxValue;
            for (int i = 0; i < solidCols.Count; i++)
            {
                float topY = solidCols[i].bounds.max.y;
                if (topY < lowestTopY)
                {
                    lowestTopY = topY;
                    floorCollider = solidCols[i];
                }
            }
        }

        if (floorCollider != null)
        {
            boxFloorY = floorCollider.bounds.max.y;
        }
        else if (box.contentZone != null)
        {
            boxFloorY = box.contentZone.bounds.min.y;
        }

        float wallMinY = float.MaxValue;
        float wallMaxY = float.MinValue;

        for (int i = 0; i < solidCols.Count; i++)
        {
            Collider col = solidCols[i];
            if (col == floorCollider)
            {
                continue;
            }

            if (box.floorCollider == null && col.bounds.max.y <= boxFloorY + 0.025f)
            {
                continue;
            }

            wallColliders.Add(col);
            if (col.bounds.min.y < wallMinY)
            {
                wallMinY = col.bounds.min.y;
            }
            if (col.bounds.max.y > wallMaxY)
            {
                wallMaxY = col.bounds.max.y;
            }
        }

        if (wallColliders.Count > 0)
        {
            wallMidY = (wallMinY + wallMaxY) * 0.5f;
        }
        else if (box.contentZone != null)
        {
            wallMidY = box.contentZone.bounds.center.y;
        }
    }

    private bool TryFindLandingY(PackableItem draggedItem, Bounds itemBounds, List<Collider> wallsToIgnore, out float landingY)
    {
        LayerMask effectiveMask = surfaceLayer;
        if (effectiveMask.value == 0)
        {
            effectiveMask = Physics.DefaultRaycastLayers;
        }

        Vector3 castOrigin = new Vector3(itemBounds.center.x, itemBounds.max.y, itemBounds.center.z);
        Vector3 halfExtents = new Vector3(
            Mathf.Max(0.005f, itemBounds.extents.x - 0.008f),
            0.005f,
            Mathf.Max(0.005f, itemBounds.extents.z - 0.008f)
        );

        RaycastHit[] hits = Physics.BoxCastAll(
            castOrigin,
            halfExtents,
            Vector3.down,
            Quaternion.identity,
            maxCastDistance,
            effectiveMask,
            QueryTriggerInteraction.Ignore
        );
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            Collider hitCol = hits[i].collider;
            if (hitCol == null || hitCol.transform.IsChildOf(draggedItem.transform))
            {
                continue;
            }
            if (hitCol.GetComponentInParent<WorldPromptUI>() != null)
            {
                continue;
            }
            if (wallsToIgnore.Contains(hitCol))
            {
                continue;
            }

            if (hits[i].distance <= 0.0001f)
            {
                landingY = hitCol.bounds.max.y;
                return true;
            }

            landingY = hits[i].point.y;
            return true;
        }

        landingY = 0f;
        return false;
    }

    private string ValidatePlacement(
        PackableItem draggedItem,
        BoxContainer box,
        Bounds itemBounds,
        float landingY,
        bool foundSurface,
        float boxFloorY,
        float wallMidY)
    {
        IsBoxFull = false;

        if (!foundSurface || landingY < boxFloorY - maxDropBelowBoxFloor)
        {
            return "Sin superficie valida debajo";
        }

        if (IsOverlappingBoxZone(box, itemBounds) && box.IsFull(draggedItem))
        {
            IsBoxFull = true;
            return "Box is full";
        }

        if (onlyAllowInsideBox && box.contentZone != null)
        {
            Vector3 localCenter = box.contentZone.transform.InverseTransformPoint(itemBounds.center);
            Vector3 delta = localCenter - box.contentZone.center;
            Vector3 half = box.contentZone.size * 0.5f;
            if (Mathf.Abs(delta.x) > half.x || Mathf.Abs(delta.z) > half.z)
            {
                return "Fuera de la caja";
            }
        }

        if (wallColliders.Count > 0)
        {
            float checkMinY = Mathf.Min(landingY + 0.005f, wallMidY - 0.01f);
            float checkMaxY = Mathf.Max(landingY + itemBounds.size.y - 0.005f, wallMidY + 0.01f);
            float checkHeight = Mathf.Max(0.01f, checkMaxY - checkMinY);

            Vector3 wallCheckCenter = new Vector3(
                itemBounds.center.x,
                (checkMinY + checkMaxY) * 0.5f,
                itemBounds.center.z
            );
            Vector3 wallCheckHalf = new Vector3(
                Mathf.Max(0.004f, itemBounds.extents.x - wallTolerance),
                checkHeight * 0.5f,
                Mathf.Max(0.004f, itemBounds.extents.z - wallTolerance)
            );

            Collider[] wallHits = Physics.OverlapBox(
                wallCheckCenter,
                wallCheckHalf,
                Quaternion.identity,
                ~0,
                QueryTriggerInteraction.Ignore
            );

            for (int i = 0; i < wallHits.Length; i++)
            {
                if (wallColliders.Contains(wallHits[i]))
                {
                    return $"Choca con pared de la caja ({wallHits[i].name})";
                }
            }
        }

        if (extraBlockedLayers.value != 0)
        {
            Vector3 blockedCenter = new Vector3(
                itemBounds.center.x,
                landingY + itemBounds.extents.y,
                itemBounds.center.z
            );
            Vector3 blockedHalf = new Vector3(
                Mathf.Max(0.004f, itemBounds.extents.x - wallTolerance),
                Mathf.Max(0.004f, itemBounds.extents.y - wallTolerance),
                Mathf.Max(0.004f, itemBounds.extents.z - wallTolerance)
            );

            Collider[] blockedHits = Physics.OverlapBox(
                blockedCenter,
                blockedHalf,
                Quaternion.identity,
                extraBlockedLayers,
                QueryTriggerInteraction.Ignore
            );

            for (int i = 0; i < blockedHits.Length; i++)
            {
                Collider col = blockedHits[i];
                if (col == null || col.transform.IsChildOf(draggedItem.transform))
                {
                    continue;
                }
                return $"Bloqueado por {col.name}";
            }
        }

        return string.Empty;
    }

    private bool IsOverlappingBoxZone(BoxContainer box, Bounds itemBounds)
    {
        if (box == null || box.contentZone == null)
        {
            return false;
        }

        BoxCollider zone = box.contentZone;
        Vector3 half = zone.size * 0.5f;
        float y = itemBounds.center.y;

        Vector3[] samplePoints = new Vector3[5];
        samplePoints[0] = itemBounds.center;
        samplePoints[1] = new Vector3(itemBounds.min.x, y, itemBounds.min.z);
        samplePoints[2] = new Vector3(itemBounds.min.x, y, itemBounds.max.z);
        samplePoints[3] = new Vector3(itemBounds.max.x, y, itemBounds.max.z);
        samplePoints[4] = new Vector3(itemBounds.max.x, y, itemBounds.min.z);

        for (int i = 0; i < samplePoints.Length; i++)
        {
            Vector3 local = zone.transform.InverseTransformPoint(samplePoints[i]);
            Vector3 delta = local - zone.center;
            if (Mathf.Abs(delta.x) <= half.x && Mathf.Abs(delta.z) <= half.z)
            {
                return true;
            }
        }

        return false;
    }

    private bool TryGetItemWorldBounds(Transform root, out Bounds combined)
    {
        combined = new Bounds(root.position, Vector3.zero);
        Collider[] cols = root.GetComponentsInChildren<Collider>(false);
        bool hasBounds = false;

        for (int i = 0; i < cols.Length; i++)
        {
            Collider col = cols[i];
            if (col == null || !col.enabled || col.isTrigger)
            {
                continue;
            }
            if (col.GetComponentInParent<WorldPromptUI>() != null)
            {
                continue;
            }

            if (!hasBounds)
            {
                combined = col.bounds;
                hasBounds = true;
            }
            else
            {
                combined.Encapsulate(col.bounds);
            }
        }

        return hasBounds;
    }

    private void EnsureCubeObject()
    {
        if (cubeObject != null)
        {
            return;
        }

        cubeObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cubeObject.name = "PlacementSpaceCube";

        Collider primitiveCollider = cubeObject.GetComponent<Collider>();
        if (primitiveCollider != null)
        {
            Object.Destroy(primitiveCollider);
        }

        cubeRenderer = cubeObject.GetComponent<MeshRenderer>();

        if (customMaterial != null)
        {
            runtimeMaterial = new Material(customMaterial);
        }
        else
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }
            runtimeMaterial = new Material(shader);
        }

        cubeRenderer.sharedMaterial = runtimeMaterial;
        cubeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        cubeRenderer.receiveShadows = false;
        ApplyColor(true);
    }

    private void ApplyColor(bool isValid)
    {
        if (runtimeMaterial == null)
        {
            return;
        }

        Color targetColor = invalidColor;
        if (isValid)
        {
            targetColor = validColor;
        }

        if (runtimeMaterial.HasProperty("_BaseColor"))
        {
            runtimeMaterial.SetColor("_BaseColor", targetColor);
        }
        if (runtimeMaterial.HasProperty("_Color"))
        {
            runtimeMaterial.SetColor("_Color", targetColor);
        }
        runtimeMaterial.color = targetColor;
    }
}