using UnityEngine;
using UnityEngine.EventSystems;

public class BoxSealing : MonoBehaviour
{
    public static bool IsActive { get; private set; }
    public static BoxSealing Current { get; private set; }
    [SerializeField] private Camera playerCamera;
    [SerializeField] private int binCount = 20;
    [SerializeField] private float lineTolerance = 0.12f;
    [SerializeField] private float requiredFraction = 0.95f;
    [SerializeField] private float orbitSpeed = 200f;
    [SerializeField] private float zoomSpeed = 1f;
    [SerializeField] private float minPitch = 15f;
    [SerializeField] private float maxPitch = 85f;
    [SerializeField] private float minDistance = 0.6f;
    [SerializeField] private float maxDistance = 2.5f;
    [SerializeField] private float minHeightAboveTable = 0.15f;
    [SerializeField] private float pivotHeight = 0.2f;
    [SerializeField] private float boxRotateSpeed = 90f;
    private Vector3 pivot;
    private float yaw;
    private float pitch;
    private float distance;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private float pendingRotation;
    private float rotationSendTimer;
    private PackingTable table;
    private BoxContainer box;
    private BoxLid lid;
    private bool taping;
    private bool[] bins;
    private int covered;
    private int lastIndex;

    public void Begin(PackingTable packingTable, BoxContainer target)
    {
        if (IsActive || packingTable == null || target == null || packingTable.topCamera == null)
        {
            return;
        }
        BoxLid targetLid = target.GetComponent<BoxLid>();
        table = packingTable;
        box = target;
        lid = targetLid;
        bins = new bool[binCount];
        covered = 0;
        lastIndex = -1;
        taping = false;
        IsActive = true;
        Current = this;
        SetWorldPromptsVisible(false);

        playerCamera.enabled = false;
        table.topCamera.gameObject.SetActive(true);
        table.topCamera.enabled = true;
        Transform camTransform = table.topCamera.transform;
        startPosition = camTransform.position;
        startRotation = camTransform.rotation;
        pivot = table.slot.position + Vector3.up * pivotHeight;
        Vector3 offset = startPosition - pivot;
        distance = Mathf.Clamp(offset.magnitude, minDistance, maxDistance);
        pitch = maxPitch;
        yaw = camTransform.eulerAngles.y + 180f;
        pendingRotation = 0f;
        rotationSendTimer = 0f;
        if (table.panel != null)
        {
            table.panel.SetActive(true);
        }
        if (table.tapeObject != null)
        {
            table.tapeObject.SetActive(true);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        InputController.Instance.ChangeGameMode(InputMode.Menu);
    }

    public void CloseBox()
    {
        if (box != null && lid != null && !lid.IsClosed)
        {
            lid.RequestClose();
        }
    }

    private void Update()
    {
        if (!IsActive)
        {
            return;
        }
        bool sealedBox = lid != null && lid.IsSealed;
        if (sealedBox)
        {
            UpdateOrbit();
            UpdateBoxRotation();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            End();
            return;
        }

        if (!taping)
        {
            if (Input.GetMouseButtonDown(0))
            {
                bool lidReady = lid != null && lid.IsClosed && !lid.IsSealed;
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                Ray pickRay = table.topCamera.ScreenPointToRay(Input.mousePosition);
                bool hitTape = Physics.Raycast(pickRay, out RaycastHit hit, 10f, table.tapeLayer);

                if (!lidReady || overUi)
                {
                    return;
                }

                if (hitTape)
                {
                    taping = true;
                    lid.SetLocalTapeProgress((float)covered / binCount);
                }
            }
            return;
        }

        if (!Input.GetMouseButton(0))
        {
            lastIndex = -1;
            return;
        }

        if (lid == null || lid.tapeLine == null)
        {
            return;
        }

        Ray ray = table.topCamera.ScreenPointToRay(Input.mousePosition);
        Plane plane = new Plane(lid.tapeLine.up, lid.tapeLine.position);
        float enter;
        if (!plane.Raycast(ray, out enter))
        {
            return;
        }

        Vector3 local = lid.tapeLine.InverseTransformPoint(ray.GetPoint(enter));
        if (Mathf.Abs(local.z) > lineTolerance)
        {
            lastIndex = -1;
            return;
        }

        float t = (local.x + lid.tapeLength * 0.5f) / lid.tapeLength;
        if (t < 0f || t > 1f)
        {
            lastIndex = -1;
            return;
        }

        int index = Mathf.Clamp((int)(t * binCount), 0, binCount - 1);

        int from = index;
        int to = index;
        if (lastIndex != -1)
        {
            from = Mathf.Min(lastIndex, index);
            to = Mathf.Max(lastIndex, index);
        }

        for (int i = from; i <= to; i++)
        {
            if (!bins[i])
            {
                bins[i] = true;
                covered++;
            }
        }
        lastIndex = index;

        float fraction = (float)covered / binCount;
        lid.SetLocalTapeProgress(fraction);
        Debug.Log($"Tape progress: {fraction:P0} ({covered}/{binCount})");

        if (fraction >= requiredFraction)
        {
            Debug.Log("Box sealed, ready for delivery");
            lid.RequestSeal();
            taping = false;
        }
    }

    private void UpdateOrbit()
    {
        if (Input.GetMouseButton(1))
        {
            yaw += Input.GetAxis("Mouse X") * orbitSpeed * Time.deltaTime;
            pitch -= Input.GetAxis("Mouse Y") * orbitSpeed * Time.deltaTime;
        }

        distance -= Input.mouseScrollDelta.y * zoomSpeed * 0.1f;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        distance = Mathf.Clamp(distance, minDistance, maxDistance);

        Vector3 direction = Quaternion.Euler(0f, yaw, 0f) * (Quaternion.Euler(-pitch, 0f, 0f) * Vector3.forward);
        Vector3 position = pivot + direction * distance;
        float minY = table.slot.position.y + minHeightAboveTable;
        if (position.y < minY)
        {
            position.y = minY;
        }

        Transform camTransform = table.topCamera.transform;
        camTransform.position = position;
        camTransform.rotation = Quaternion.LookRotation(pivot - position, Vector3.up);
    }

    private void UpdateBoxRotation()
    {
        if (lid == null)
        {
            return;
        }

        float input = 0f;
        if (Input.GetKey(KeyCode.E))
        {
            input = 1f;
        }
        if (Input.GetKey(KeyCode.Q))
        {
            input = -1f;
        }
        pendingRotation += input * boxRotateSpeed * Time.deltaTime;
        rotationSendTimer += Time.deltaTime;
        if (rotationSendTimer >= 0.05f && Mathf.Abs(pendingRotation) > 0.01f)
        {
            lid.RequestRotateY(pendingRotation);
            pendingRotation = 0f;
            rotationSendTimer = 0f;
        }
    }

    public void End()
    {
        if (!IsActive)
        {
            return;
        }

        if (table != null)
        {
            if (table.topCamera != null)
            {
                table.topCamera.enabled = false;
                table.topCamera.gameObject.SetActive(false);
            }
            if (table.panel != null)
            {
                table.panel.SetActive(false);
            }
            if (table.tapeObject != null)
            {
                table.tapeObject.SetActive(false);
            }
        }

        if (lid != null && !lid.IsSealed)
        {
            lid.SetLocalTapeProgress(0f);
        }
        if (table != null && table.topCamera != null)
        {
            table.topCamera.transform.SetPositionAndRotation(startPosition, startRotation);
        }
        playerCamera.enabled = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        InputController.Instance.ChangeGameMode(InputMode.Gameplay);

        IsActive = false;
        Current = null;
        taping = false;
        box = null;
        lid = null;
        table = null;
    }

    private void SetWorldPromptsVisible(bool visible)
    {
        foreach (WorldPromptUI prompt in FindObjectsByType<WorldPromptUI>(FindObjectsSortMode.None))
        {
            if (prompt.visualContainer != null)
            {
                prompt.visualContainer.SetActive(visible);
            }
        }
    }
}